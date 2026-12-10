using Pedidos.Domain;

namespace Pedidos.Application;

public class AgregarItem(IEventStore eventStore)
{
    public async Task<Pedido> EjecutarAsync(
        Guid pedidoId, string productoId, int cantidad, decimal precioUnitario,
        CancellationToken ct = default)
    {
        var eventos = await eventStore.LeerAsync(pedidoId, ct);      // 404 si no existe
        var pedido = Pedido.Rehidratar(eventos);
        var versionLeida = pedido.Version;

        pedido.AgregarItem(productoId, cantidad, precioUnitario);   // reglas del dominio

        await eventStore.GuardarAsync(pedidoId, versionLeida, pedido.EventosNuevos, ct);

        return pedido;
    }
}