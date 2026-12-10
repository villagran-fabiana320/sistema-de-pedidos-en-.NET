using Pedidos.Domain;
using Xunit;

namespace TiendaNorte.UnitTests;

public class PedidoTests
{
    private static DireccionEnvio Direccion() =>
        new("Av. Mate de Luna", "1234", "San Miguel de Tucumán", "4000");

    private static Pedido NuevoPedido() =>
        Pedido.Crear(Guid.NewGuid(), "CLI-001", Direccion());

    [Fact]
    public void Crear_PedidoNuevo_GeneraEventoPedidoCreadoConLosDatosCorrectos()
    {
        var pedidoId = Guid.NewGuid();

        var pedido = Pedido.Crear(pedidoId, "CLI-001", Direccion());

        var evento = Assert.IsType<PedidoCreado>(Assert.Single(pedido.EventosNuevos));
        Assert.Equal(pedidoId, evento.PedidoId);
        Assert.Equal("CLI-001", evento.ClienteId);
        Assert.Equal(1, evento.Version);
        Assert.Equal(EstadoPedido.Borrador, pedido.Estado);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(11)]
    public void AgregarItem_CantidadFueraDeRango_LanzaReglaNegocioException(int cantidad)
    {
        var pedido = NuevoPedido();

        Assert.Throws<ReglaNegocioException>(() =>
            pedido.AgregarItem("P001", cantidad, 45000m));
    }

    [Fact]
    public void AgregarItem_PedidoConfirmado_LanzaEstadoInvalidoException()
    {
        var pedido = NuevoPedido();
        pedido.AgregarItem("P001", 1, 45000m);
        pedido.SolicitarConfirmacion(Guid.NewGuid());
        pedido.Confirmar("A7K29Q", "TN-000031", new DateOnly(2026, 12, 18));

        Assert.Throws<EstadoInvalidoException>(() =>
            pedido.AgregarItem("P002", 1, 18000m));
    }

    [Fact]
    public void Total_SubtotalMayorA100000_AplicaDescuentoDel10Porciento()
    {
        var pedido = NuevoPedido();

        pedido.AgregarItem("P001", 2, 60000m);

        Assert.Equal(120000m, pedido.Subtotal);
        Assert.Equal(12000m, pedido.Descuento);
        Assert.Equal(108000m, pedido.Total);
    }

    [Fact]
    public void Total_SubtotalExactamente100000_NoAplicaDescuento()
    {
        var pedido = NuevoPedido();

        pedido.AgregarItem("P001", 2, 50000m);

        Assert.Equal(0m, pedido.Descuento);
        Assert.Equal(100000m, pedido.Total);
    }

    [Fact]
    public void SolicitarConfirmacion_PedidoSinItems_LanzaReglaNegocioException()
    {
        var pedido = NuevoPedido();

        Assert.Throws<ReglaNegocioException>(() =>
            pedido.SolicitarConfirmacion(Guid.NewGuid()));
    }

    [Fact]
    public void Rehidratar_ListaDeEventos_DaElMismoEstadoQueEjecutarLosComandos()
    {
        var original = NuevoPedido();
        original.AgregarItem("P001", 2, 45000m);
        original.AgregarItem("P004", 1, 32000m);
        original.SolicitarConfirmacion(Guid.NewGuid());

        var reconstruido = Pedido.Rehidratar(original.EventosNuevos);

        Assert.Equal(original.Id, reconstruido.Id);
        Assert.Equal(original.Estado, reconstruido.Estado);
        Assert.Equal(original.Version, reconstruido.Version);
        Assert.Equal(original.Total, reconstruido.Total);
        Assert.Equal(original.Items.Count, reconstruido.Items.Count);
        Assert.Equal(original.SagaId, reconstruido.SagaId);
    }
}