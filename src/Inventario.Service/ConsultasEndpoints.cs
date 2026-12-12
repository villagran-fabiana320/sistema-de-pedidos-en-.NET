using Npgsql;

namespace Inventario.Service;

// Los 3 endpoints GET: solo leen, no escriben nada ni publican mensajes
public static class ConsultasEndpoints
{
    public static void MapInventarioConsultas(this WebApplication app, string cadena)
    {
        // GET /api/productos
        app.MapGet("/api/productos", async (CancellationToken ct) =>
        {
            await using var con = new NpgsqlConnection(cadena);
            await con.OpenAsync(ct);
            await using var cmd = new NpgsqlCommand(@"
                SELECT producto_id, nombre, precio, stock_disponible
                FROM inventario.productos
                ORDER BY producto_id", con);

            var lista = new List<object>();
            await using var r = await cmd.ExecuteReaderAsync(ct);
            while (await r.ReadAsync(ct))
                lista.Add(Producto(r));

            return Results.Ok(lista);
        });

        // GET /api/productos/{productoId}
        app.MapGet("/api/productos/{productoId}", async (string productoId, CancellationToken ct) =>
        {
            await using var con = new NpgsqlConnection(cadena);
            await con.OpenAsync(ct);
            await using var cmd = new NpgsqlCommand(@"
                SELECT producto_id, nombre, precio, stock_disponible
                FROM inventario.productos
                WHERE producto_id = @id", con);
            cmd.Parameters.AddWithValue("id", productoId);

            await using var r = await cmd.ExecuteReaderAsync(ct);
            if (!await r.ReadAsync(ct))
                return NoEncontrado($"No existe el producto {productoId}.");

            return Results.Ok(Producto(r));
        });

        // GET /api/reservas/{reservaId}
        app.MapGet("/api/reservas/{reservaId}", async (string reservaId, CancellationToken ct) =>
        {
            await using var con = new NpgsqlConnection(cadena);
            await con.OpenAsync(ct);

            Guid pedidoId;
            string estado;
            DateTime fechaUtc;

            await using (var cmd = new NpgsqlCommand(@"
                SELECT pedido_id, estado, fecha_utc
                FROM inventario.reservas
                WHERE reserva_id = @id", con))
            {
                cmd.Parameters.AddWithValue("id", reservaId);
                await using var r = await cmd.ExecuteReaderAsync(ct);
                if (!await r.ReadAsync(ct))
                    return NoEncontrado($"No existe la reserva {reservaId}.");

                pedidoId = r.GetGuid(0);
                estado = r.GetString(1);
                fechaUtc = r.GetDateTime(2);
            }

            var items = new List<object>();
            await using (var cmd = new NpgsqlCommand(@"
                SELECT producto_id, cantidad
                FROM inventario.reserva_items
                WHERE reserva_id = @id", con))
            {
                cmd.Parameters.AddWithValue("id", reservaId);
                await using var r = await cmd.ExecuteReaderAsync(ct);
                while (await r.ReadAsync(ct))
                    items.Add(new { productoId = r.GetString(0), cantidad = r.GetInt32(1) });
            }

            return Results.Ok(new { reservaId, pedidoId, estado, items, fechaUtc });
        });
    }

    private static object Producto(NpgsqlDataReader r) => new
    {
        productoId = r.GetString(0),
        nombre = r.GetString(1),
        precio = r.GetDecimal(2),
        stockDisponible = r.GetInt32(3)
    };

    private static IResult NoEncontrado(string detalle) => Results.Problem(
        type: "https://tiendanorte/errores/no-encontrado",
        title: "Recurso no encontrado",
        statusCode: 404,
        detail: detalle);
}