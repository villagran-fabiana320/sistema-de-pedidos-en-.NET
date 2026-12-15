namespace Logistica.Service;

public record DireccionDatos(string? Calle, string? Numero, string? Ciudad, string? CodigoPostal);
public record EnvioCreado(string EnvioId, string CodigoSeguimiento);

public interface IEnviosRepository
{
    Task<ITransaccionEnvios> IniciarAsync(CancellationToken ct = default);
}

// Una transacción abierta: o se guarda todo junto (CommitAsync), o nada
public interface ITransaccionEnvios : IAsyncDisposable
{
    // Idempotencia
    Task<bool> MensajeProcesadoAsync(Guid messageId, CancellationToken ct = default);
    Task MarcarMensajeProcesadoAsync(Guid messageId, CancellationToken ct = default);

    // Para programar
    Task<int> ContarProgramadosAsync(DateOnly fecha, CancellationToken ct = default);
    Task<EnvioCreado> CrearEnvioAsync(
        Guid pedidoId, Guid sagaId, DireccionDatos direccion,
        DateOnly fechaDespacho, DateOnly fechaEstimadaEntrega, CancellationToken ct = default);

    // Para anular
    Task<string?> LeerEstadoBloqueandoAsync(string envioId, CancellationToken ct = default);
    Task AnularEnvioAsync(string envioId, CancellationToken ct = default);

    Task CommitAsync(CancellationToken ct = default);
}