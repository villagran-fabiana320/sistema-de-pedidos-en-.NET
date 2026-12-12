using System.Text.Json;
using TiendaNorte.Contracts;

namespace Inventario.Service;

public record LiberarStockDatos(string ReservaId);

public class LiberarStockHandler(
    IInventarioRepository repositorio,
    IRespuestaPublisher publicador,
    ILogger<LiberarStockHandler> logger)
{
    private static readonly JsonSerializerOptions Opciones = new(JsonSerializerDefaults.Web);

    public async Task ManejarAsync(Sobre sobre, CancellationToken ct = default)
    {
        var datos = JsonSerializer.Deserialize<LiberarStockDatos>(sobre.Datos.GetRawText(), Opciones)!;

        await using (var tx = await repositorio.IniciarAsync(ct))
        {
            if (await tx.MensajeProcesadoAsync(sobre.MessageId, ct)) return;

            var reserva = await tx.LeerReservaBloqueandoAsync(datos.ReservaId, ct);

            if (reserva is not null && reserva.Estado == "Activa")
                await tx.LiberarReservaAsync(datos.ReservaId, reserva.Items.ToList(), ct);
            else
                logger.LogWarning(
                    "Reserva {ReservaId} inexistente o ya liberada: no se modifica el stock.",
                    datos.ReservaId);

            await tx.MarcarMensajeProcesadoAsync(sobre.MessageId, ct);
            await tx.CommitAsync(ct);
        }

        // Las compensaciones siempre terminan bien: se publica en los 3 casos
        await publicador.PublicarAsync("StockLiberado", sobre.SagaId, sobre.PedidoId,
            new { reservaId = datos.ReservaId }, ct);
    }
}