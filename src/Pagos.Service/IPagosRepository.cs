namespace Pagos.Service;

public record PagoLeido(string Estado, decimal Monto);

public interface IPagosRepository
{
    Task<ITransaccionPagos> IniciarAsync(CancellationToken ct = default);
}

// Una transacción abierta: o se guarda todo junto (CommitAsync), o nada
public interface ITransaccionPagos : IAsyncDisposable
{
    // Idempotencia
    Task<bool> MensajeProcesadoAsync(Guid messageId, CancellationToken ct = default);
    Task MarcarMensajeProcesadoAsync(Guid messageId, CancellationToken ct = default);

    // Para cobrar: registra el intento (Aprobado o Rechazado) y devuelve el pagoId
    Task<string> RegistrarCobroAsync(
        Guid pedidoId, Guid sagaId, decimal monto, string estado, string? motivo,
        string? tarjetaUltimos4, string? titular, string? codigoAutorizacion,
        CancellationToken ct = default);

    // Para reembolsar
    Task<PagoLeido?> LeerPagoBloqueandoAsync(string pagoId, CancellationToken ct = default);
    Task MarcarReembolsadoAsync(string pagoId, CancellationToken ct = default);

    Task CommitAsync(CancellationToken ct = default);
}