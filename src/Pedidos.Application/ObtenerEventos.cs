namespace Pedidos.Application;

public class ObtenerEventos(IEventStore eventStore)
{
    // Devuelve las filas tal cual están guardadas, sin reconstruir el pedido
    public Task<IReadOnlyList<FilaEvento>> EjecutarAsync(Guid pedidoId, CancellationToken ct = default) =>
        eventStore.LeerFilasAsync(pedidoId, ct);
}