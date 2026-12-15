using Npgsql;

namespace Pagos.Service;

// Los 2 endpoints GET: solo leen, no escriben nada ni publican mensajes
public static class ConsultasEndpoints
{
    private const string Columnas = @"
        pago_id, pedido_id, monto, estado, motivo,
        tarjeta_ultimos4, codigo_autorizacion, fecha_utc";

    public static void MapPagosConsultas(this WebApplication app, string cadena)
    {
        // GET /api/pagos/{pagoId}
        app.MapGet("/api/pagos/{pagoId}", async (string pagoId, CancellationToken ct) =>
        {
            await using var con = new NpgsqlConnection(cadena);
            await con.OpenAsync(ct);
            await using var cmd = new NpgsqlCommand(
                $"SELECT {Columnas} FROM pagos.pagos WHERE pago_id = @id", con);
            cmd.Parameters.AddWithValue("id", pagoId);

            await using var r = await cmd.ExecuteReaderAsync(ct);
            if (!await r.ReadAsync(ct))
                return Results.Problem(
                    type: "https://tiendanorte/errores/no-encontrado",
                    title: "Recurso no encontrado",
                    statusCode: 404,
                    detail: $"No existe el pago {pagoId}.");

            return Results.Ok(Pago(r));
        });

        // GET /api/pagos?pedidoId={id}  (del más reciente al más antiguo)
        app.MapGet("/api/pagos", async (Guid? pedidoId, CancellationToken ct) =>
        {
            if (pedidoId is null)
                return Results.Problem(
                    type: "https://tiendanorte/errores/solicitud-invalida",
                    title: "Solicitud inválida",
                    statusCode: 400,
                    detail: "Falta el parámetro pedidoId.");

            await using var con = new NpgsqlConnection(cadena);
            await con.OpenAsync(ct);
            await using var cmd = new NpgsqlCommand($@"
                SELECT {Columnas}
                FROM pagos.pagos
                WHERE pedido_id = @pedido
                ORDER BY fecha_utc DESC", con);
            cmd.Parameters.AddWithValue("pedido", pedidoId.Value);

            var lista = new List<object>();
            await using var r = await cmd.ExecuteReaderAsync(ct);
            while (await r.ReadAsync(ct))
                lista.Add(Pago(r));

            return Results.Ok(lista);   // lista vacía si no hay pagos
        });
    }

    private static object Pago(NpgsqlDataReader r) => new
    {
        pagoId = r.GetString(0),
        pedidoId = r.GetGuid(1),
        monto = r.GetDecimal(2),
        estado = r.GetString(3),
        motivo = r.IsDBNull(4) ? null : r.GetString(4),
        tarjetaUltimos4 = r.IsDBNull(5) ? null : r.GetString(5),
        codigoAutorizacion = r.IsDBNull(6) ? null : r.GetString(6),
        fechaUtc = r.GetDateTime(7)
    };
}