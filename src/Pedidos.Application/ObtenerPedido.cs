using Pedidos.Domain;

namespace Pedidos.Application;

public class ObtenerPedido(IEventStore eventStore)
{
    public async Task<Pedido> EjecutarAsync(Guid pedidoId, CancellationToken ct = default)
    {
        var eventos = await eventStore.LeerAsync(pedidoId, ct);     // 404 si no existe
        return Pedido.Rehidratar(eventos);
    }
}