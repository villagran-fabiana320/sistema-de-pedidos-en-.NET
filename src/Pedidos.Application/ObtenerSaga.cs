using Pedidos.Domain;

namespace Pedidos.Application;

public class ObtenerSaga(ISagaRepository sagas)
{
    public async Task<SagaConfirmacion> EjecutarAsync(Guid sagaId, CancellationToken ct = default)
    {
        var saga = await sagas.ObtenerAsync(sagaId, ct);
        return saga ?? throw new NoEncontradoException($"No existe la saga {sagaId}.");   // 404
    }
}