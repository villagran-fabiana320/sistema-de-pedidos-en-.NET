using System.Text.Json;

namespace Pedidos.Application;

public interface ISagaRepository
{
    Task CrearAsync(SagaConfirmacion saga, CancellationToken ct = default);
    Task<SagaConfirmacion?> ObtenerAsync(Guid sagaId, CancellationToken ct = default);
    Task ActualizarAsync(SagaConfirmacion saga, CancellationToken ct = default);

    Task AgregarPasoAsync(Guid sagaId, PasoSaga paso, CancellationToken ct = default);
    Task ActualizarPasoAsync(Guid sagaId, string nombre, string estado,
        string? motivo, JsonElement? resultado, CancellationToken ct = default);

    // Idempotencia: si el mensaje ya se procesó, no se repite
    Task<bool> MensajeProcesadoAsync(Guid messageId, CancellationToken ct = default);
    Task MarcarMensajeProcesadoAsync(Guid messageId, CancellationToken ct = default);
}