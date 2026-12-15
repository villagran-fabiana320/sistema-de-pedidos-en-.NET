using System.Text.Json;
using TiendaNorte.Contracts;

namespace Logistica.Service;

public record AnularEnvioDatos(string EnvioId);

public class AnularEnvioHandler(
    IEnviosRepository repositorio,
    IRespuestaPublisher publicador,
    ILogger<AnularEnvioHandler> logger)
{
    private static readonly JsonSerializerOptions Opciones = new(JsonSerializerDefaults.Web);

    public async Task ManejarAsync(Sobre sobre, CancellationToken ct = default)
    {
        var datos = JsonSerializer.Deserialize<AnularEnvioDatos>(sobre.Datos.GetRawText(), Opciones)!;

        await using (var tx = await repositorio.IniciarAsync(ct))
        {
            if (await tx.MensajeProcesadoAsync(sobre.MessageId, ct)) return;

            var estado = await tx.LeerEstadoBloqueandoAsync(datos.EnvioId, ct);

            if (estado == "Programado")
                await tx.AnularEnvioAsync(datos.EnvioId, ct);   // libera el cupo
            else
                logger.LogWarning("Envío {EnvioId} inexistente o ya anulado: no se modifica nada.",
                    datos.EnvioId);

            await tx.MarcarMensajeProcesadoAsync(sobre.MessageId, ct);
            await tx.CommitAsync(ct);
        }

        // Las compensaciones siempre terminan bien: se publica en todos los casos
        await publicador.PublicarAsync("EnvioAnulado", sobre.SagaId, sobre.PedidoId,
            new { envioId = datos.EnvioId }, ct);
    }
}