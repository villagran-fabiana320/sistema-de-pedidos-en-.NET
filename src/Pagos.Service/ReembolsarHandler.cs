using System.Text.Json;
using TiendaNorte.Contracts;

namespace Pagos.Service;

public record ReembolsarDatos(string PagoId);

public class ReembolsarHandler(
    IPagosRepository repositorio,
    IRespuestaPublisher publicador,
    ILogger<ReembolsarHandler> logger)
{
    private static readonly JsonSerializerOptions Opciones = new(JsonSerializerDefaults.Web);

    public async Task ManejarAsync(Sobre sobre, CancellationToken ct = default)
    {
        var datos = JsonSerializer.Deserialize<ReembolsarDatos>(sobre.Datos.GetRawText(), Opciones)!;

        decimal monto = 0;

        await using (var tx = await repositorio.IniciarAsync(ct))
        {
            if (await tx.MensajeProcesadoAsync(sobre.MessageId, ct)) return;

            var pago = await tx.LeerPagoBloqueandoAsync(datos.PagoId, ct);

            if (pago is null || pago.Estado == "Rechazado")
            {
                // Nada que reembolsar: no cambia nada y el evento lleva monto 0
                logger.LogWarning("Pago {PagoId} inexistente o rechazado: no hay nada que reembolsar.",
                    datos.PagoId);
            }
            else if (pago.Estado == "Reembolsado")
            {
                // Ya estaba reembolsado: no cambia nada, el evento lleva el mismo monto
                monto = pago.Monto;
            }
            else
            {
                // Estaba Aprobado: se reembolsa
                await tx.MarcarReembolsadoAsync(datos.PagoId, ct);
                monto = pago.Monto;
            }

            await tx.MarcarMensajeProcesadoAsync(sobre.MessageId, ct);
            await tx.CommitAsync(ct);
        }

        // Las compensaciones siempre terminan bien: se publica en los 3 casos
        await publicador.PublicarAsync("PagoReembolsado", sobre.SagaId, sobre.PedidoId,
            new { pagoId = datos.PagoId, monto }, ct);
    }
}