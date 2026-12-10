namespace Pedidos.Domain;

public class Pedido
{
    private readonly List<EventoPedido> _eventosNuevos = new();
    private readonly List<ItemPedido> _items = new();

    public Guid Id { get; private set; }
    public string ClienteId { get; private set; } = "";
    public DireccionEnvio? DireccionEnvio { get; private set; }
    public EstadoPedido Estado { get; private set; }
    public int Version { get; private set; }
    public Guid? SagaId { get; private set; }
    public string? CodigoAutorizacion { get; private set; }
    public string? CodigoSeguimiento { get; private set; }
    public DateOnly? FechaEstimadaEntrega { get; private set; }
    public string? MotivoRechazo { get; private set; }

    public IReadOnlyList<ItemPedido> Items => _items;
    public IReadOnlyList<EventoPedido> EventosNuevos => _eventosNuevos;

    public decimal Subtotal => _items.Sum(i => i.Subtotal);
    public decimal Descuento => Subtotal > 100000m ? Subtotal * 0.10m : 0m;
    public decimal Total => Subtotal - Descuento;

    private Pedido() { }

    // ---------- Crear un pedido nuevo ----------
    public static Pedido Crear(Guid pedidoId, string clienteId, DireccionEnvio direccion)
    {
        var pedido = new Pedido();
        pedido.Registrar(new PedidoCreado(pedidoId, 1, DateTime.UtcNow, clienteId, direccion));
        return pedido;
    }

    // ---------- Reconstruir un pedido desde sus eventos ----------
    public static Pedido Rehidratar(IEnumerable<EventoPedido> eventos)
    {
        var pedido = new Pedido();
        foreach (var evento in eventos.OrderBy(e => e.Version))
            pedido.Aplicar(evento);
        return pedido;
    }

    // ---------- Comandos (las cosas que se le pueden pedir al pedido) ----------
    public void AgregarItem(string productoId, int cantidad, decimal precioUnitario)
    {
        if (Estado != EstadoPedido.Borrador)
            throw new EstadoInvalidoException(
                $"Solo se pueden agregar ítems a un pedido en estado Borrador. Estado actual: {Estado}.");

        if (cantidad < 1 || cantidad > 10)
            throw new ReglaNegocioException("La cantidad de cada ítem debe estar entre 1 y 10.");

        if (precioUnitario <= 0)
            throw new ReglaNegocioException("El precio unitario debe ser mayor a 0.");

        var yaPedido = _items.Where(i => i.ProductoId == productoId).Sum(i => i.Cantidad);
        if (yaPedido + cantidad > 10)
            throw new ReglaNegocioException(
                $"La suma de cantidades del producto {productoId} no puede superar 10.");

        Registrar(new ItemAgregado(Id, Version + 1, DateTime.UtcNow, productoId, cantidad, precioUnitario));
    }

    public void SolicitarConfirmacion(Guid sagaId)
    {
        if (Estado != EstadoPedido.Borrador)
            throw new EstadoInvalidoException(
                $"Solo se puede confirmar un pedido en estado Borrador. Estado actual: {Estado}.");

        if (_items.Count == 0)
            throw new ReglaNegocioException("No se puede confirmar un pedido sin ítems.");

        Registrar(new ConfirmacionSolicitada(Id, Version + 1, DateTime.UtcNow, sagaId));
    }

    public void Confirmar(string codigoAutorizacion, string codigoSeguimiento, DateOnly fechaEstimadaEntrega)
    {
        if (Estado != EstadoPedido.PendienteConfirmacion)
            throw new EstadoInvalidoException(
                $"Solo se puede confirmar un pedido PendienteConfirmacion. Estado actual: {Estado}.");

        Registrar(new PedidoConfirmado(Id, Version + 1, DateTime.UtcNow,
            codigoAutorizacion, codigoSeguimiento, fechaEstimadaEntrega));
    }

    public void Rechazar(string motivo)
    {
        if (Estado != EstadoPedido.PendienteConfirmacion)
            throw new EstadoInvalidoException(
                $"Solo se puede rechazar un pedido PendienteConfirmacion. Estado actual: {Estado}.");

        Registrar(new PedidoRechazado(Id, Version + 1, DateTime.UtcNow, motivo));
    }

    // ---------- Apply: cómo cada evento cambia el estado ----------
    private void Apply(PedidoCreado e)
    {
        Id = e.PedidoId;
        ClienteId = e.ClienteId;
        DireccionEnvio = e.DireccionEnvio;
        Estado = EstadoPedido.Borrador;
        Version = e.Version;
    }

    private void Apply(ItemAgregado e)
    {
        _items.Add(new ItemPedido(e.ProductoId, e.Cantidad, e.PrecioUnitario));
        Version = e.Version;
    }

    private void Apply(ConfirmacionSolicitada e)
    {
        SagaId = e.SagaId;
        Estado = EstadoPedido.PendienteConfirmacion;
        Version = e.Version;
    }

    private void Apply(PedidoConfirmado e)
    {
        CodigoAutorizacion = e.CodigoAutorizacion;
        CodigoSeguimiento = e.CodigoSeguimiento;
        FechaEstimadaEntrega = e.FechaEstimadaEntrega;
        Estado = EstadoPedido.Confirmado;
        Version = e.Version;
    }

    private void Apply(PedidoRechazado e)
    {
        MotivoRechazo = e.Motivo;
        Estado = EstadoPedido.Rechazado;
        Version = e.Version;
    }

    // ---------- Ayudantes internos ----------
    private void Aplicar(EventoPedido evento)
    {
        switch (evento)
        {
            case PedidoCreado e: Apply(e); break;
            case ItemAgregado e: Apply(e); break;
            case ConfirmacionSolicitada e: Apply(e); break;
            case PedidoConfirmado e: Apply(e); break;
            case PedidoRechazado e: Apply(e); break;
            default: throw new InvalidOperationException($"Evento desconocido: {evento.GetType().Name}");
        }
    }

    // Aplica el evento Y lo anota como "nuevo" para que luego se guarde en la base
    private void Registrar(EventoPedido evento)
    {
        Aplicar(evento);
        _eventosNuevos.Add(evento);
    }
}