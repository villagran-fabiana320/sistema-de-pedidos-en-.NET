using Microsoft.Extensions.Options;
using Npgsql;

namespace Logistica.Service;

// Los 2 endpoints GET: solo leen, no escriben nada ni publican mensajes
public static class ConsultasEndpoints
{
    private const string Columnas = @"
        envio_id, pedido_id, estado, codigo_seguimiento, fecha_despacho,
        fecha_estimada_entrega, calle, numero, ciudad, codigo_postal";

    public static void MapLogisticaConsultas(this WebApplication app, string cadena)
    {
        // GET /api/envios/{envioId}
        app.MapGet("/api/envios/{envioId}", async (string envioId, CancellationToken ct) =>
        {
            await using var con = new NpgsqlConnection(cadena);
            await con.OpenAsync(ct);
            await using var cmd = new NpgsqlCommand(
                $"SELECT {Columnas} FROM logistica.envios WHERE envio_id = @id", con);
            cmd.Parameters.AddWithValue("id", envioId);

            await using var r = await cmd.ExecuteReaderAsync(ct);
            if (!await r.ReadAsync(ct))
                return Results.Problem(
                    type: "https://tiendanorte/errores/no-encontrado",
                    title: "Recurso no encontrado",
                    statusCode: 404,
                    detail: $"No existe el envío {envioId}.");

            return Results.Ok(Envio(r));
        });

        // GET /api/envios?fecha=AAAA-MM-DD
        app.MapGet("/api/envios", async (string? fecha, IOptions<LogisticaOpciones> opciones,
            CancellationToken ct) =>
        {
            // 400 si la fecha no tiene el formato AAAA-MM-DD
            if (!DateOnly.TryParseExact(fecha, "yyyy-MM-dd", out var dia))
                return Results.Problem(
                    type: "https://tiendanorte/errores/solicitud-invalida",
                    title: "Solicitud inválida",
                    statusCode: 400,
                    detail: "La fecha debe tener formato AAAA-MM-DD.");

            await using var con = new NpgsqlConnection(cadena);
            await con.OpenAsync(ct);
            await using var cmd = new NpgsqlCommand($@"
                SELECT {Columnas}
                FROM logistica.envios
                WHERE fecha_despacho = @fecha AND estado = 'Programado'
                ORDER BY envio_id", con);
            cmd.Parameters.AddWithValue("fecha", dia);

            var envios = new List<object>();
            await using var r = await cmd.ExecuteReaderAsync(ct);
            while (await r.ReadAsync(ct))
                envios.Add(Envio(r));

            return Results.Ok(new
            {
                fecha = dia.ToString("yyyy-MM-dd"),
                cupoDiario = opciones.Value.CupoDiario,
                programados = envios.Count,
                envios
            });
        });
    }

    private static object Envio(NpgsqlDataReader r) => new
    {
        envioId = r.GetString(0),
        pedidoId = r.GetGuid(1),
        estado = r.GetString(2),
        codigoSeguimiento = r.IsDBNull(3) ? null : r.GetString(3),
        fechaDespacho = r.IsDBNull(4) ? null : r.GetFieldValue<DateOnly>(4).ToString("yyyy-MM-dd"),
        fechaEstimadaEntrega = r.IsDBNull(5) ? null : r.GetFieldValue<DateOnly>(5).ToString("yyyy-MM-dd"),
        direccion = new
        {
            calle = r.GetString(6),
            numero = r.GetString(7),
            ciudad = r.GetString(8),
            codigoPostal = r.GetString(9)
        }
    };
}