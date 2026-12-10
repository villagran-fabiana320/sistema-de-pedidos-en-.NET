using Pedidos.Domain;

namespace Pedidos.Application;

public class CrearPedido(IEventStore eventStore)
{
    public async Task<Pedido> EjecutarAsync(
        string clienteId, DireccionEnvio direccion, CancellationToken ct = default)
    {
        var pedido = Pedido.Crear(Guid.NewGuid(), clienteId, direccion);

        // Pedido nuevo: la versión esperada es 0 (todavía no hay eventos guardados)
        await eventStore.GuardarAsync(pedido.Id, 0, pedido.EventosNuevos, ct);

        return pedido;
    }
}