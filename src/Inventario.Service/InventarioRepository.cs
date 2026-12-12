using Npgsql;

namespace Inventario.Service;

public class InventarioRepository(string cadenaConexion) : IInventarioRepository
{
    public async Task<ITransaccionInventario> IniciarAsync(CancellationToken ct = default)
    {
        var conexion = new NpgsqlConnection(cadenaConexion);
        await conexion.OpenAsync(ct);
        var transaccion = await conexion.BeginTransactionAsync(ct);
        return new TransaccionInventario(conexion, transaccion);
    }
}

public class TransaccionInventario(NpgsqlConnection conexion, NpgsqlTransaction transaccion)
    : ITransaccionInventario
{
    private NpgsqlCommand Comando(string sql) => new(sql, conexion, transaccion);

    public async Task<bool> MensajeProcesadoAsync(Guid messageId, CancellationToken ct = default)
    {
        await using var cmd = Comando(
            "SELECT 1 FROM inventario.mensajes_procesados WHERE message_id = @id");
        cmd.Parameters.AddWithValue("id", messageId);
        return await cmd.ExecuteScalarAsync(ct) is not null;
    }

    public async Task MarcarMensajeProcesadoAsync(Guid messageId, CancellationToken ct = default)
    {
        await using var cmd = Comando(@"
            INSERT INTO inventario.mensajes_procesados (message_id, fecha_utc)
            VALUES (@id, now())
            ON CONFLICT (message_id) DO NOTHING");
        cmd.Parameters.AddWithValue("id", messageId);
        await cmd.ExecuteNonQueryAsync(ct);
    }

    // Lee el stock y BLOQUEA esas filas hasta el commit (FOR UPDATE),
    // para que nadie más lo cambie mientras decidimos.
    public async Task<Dictionary<string, int>> LeerStockBloqueandoAsync(
        IEnumerable<string> productoIds, CancellationToken ct = default)
    {
        var stock = new Dictionary<string, int>();
        await using var cmd = Comando(@"
            SELECT producto_id, stock_disponible
            FROM inventario.productos
            WHERE producto_id = ANY(@ids)
            FOR UPDATE");
        cmd.Parameters.AddWithValue("ids", productoIds.Distinct().ToArray());

        await using var reader = await cmd.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
            stock[reader.GetString(0)] = reader.GetInt32(1);
        return stock;
    }

    public async Task<string> CrearReservaAsync(
        Guid pedidoId, Guid sagaId, IReadOnlyList<ItemCantidad> items, CancellationToken ct = default)
    {
        // 1) Genera el id con la secuencia: R-000001, R-000002...
        string reservaId;
        await using (var cmd = Comando(
            "SELECT 'R-' || lpad(nextval('inventario.seq_reservas')::text, 6, '0')"))
        {
            reservaId = (string)(await cmd.ExecuteScalarAsync(ct))!;
        }

        // 2) Crea la reserva como Activa
        await using (var cmd = Comando(@"
            INSERT INTO inventario.reservas (reserva_id, pedido_id, saga_id, estado, fecha_utc)
            VALUES (@r, @p, @s, 'Activa', now())"))
        {
            cmd.Parameters.AddWithValue("r", reservaId);
            cmd.Parameters.AddWithValue("p", pedidoId);
            cmd.Parameters.AddWithValue("s", sagaId);
            await cmd.ExecuteNonQueryAsync(ct);
        }

        // 3) Por cada producto: descuenta el stock y anota el ítem de la reserva
        foreach (var item in items)
        {
            await using (var cmd = Comando(@"
                UPDATE inventario.productos
                SET stock_disponible = stock_disponible - @c
                WHERE producto_id = @p"))
            {
                cmd.Parameters.AddWithValue("c", item.Cantidad);
                cmd.Parameters.AddWithValue("p", item.ProductoId);
                await cmd.ExecuteNonQueryAsync(ct);
            }

            await using (var cmd = Comando(@"
                INSERT INTO inventario.reserva_items (reserva_id, producto_id, cantidad)
                VALUES (@r, @p, @c)"))
            {
                cmd.Parameters.AddWithValue("r", reservaId);
                cmd.Parameters.AddWithValue("p", item.ProductoId);
                cmd.Parameters.AddWithValue("c", item.Cantidad);
                await cmd.ExecuteNonQueryAsync(ct);
            }
        }

        return reservaId;
    }

    public async Task<ReservaLeida?> LeerReservaBloqueandoAsync(
        string reservaId, CancellationToken ct = default)
    {
        string estado;
        await using (var cmd = Comando(
            "SELECT estado FROM inventario.reservas WHERE reserva_id = @id FOR UPDATE"))
        {
            cmd.Parameters.AddWithValue("id", reservaId);
            var resultado = await cmd.ExecuteScalarAsync(ct);
            if (resultado is null) return null;
            estado = (string)resultado;
        }

        var items = new List<ItemCantidad>();
        await using (var cmd = Comando(
            "SELECT producto_id, cantidad FROM inventario.reserva_items WHERE reserva_id = @id"))
        {
            cmd.Parameters.AddWithValue("id", reservaId);
            await using var reader = await cmd.ExecuteReaderAsync(ct);
            while (await reader.ReadAsync(ct))
                items.Add(new ItemCantidad(reader.GetString(0), reader.GetInt32(1)));
        }

        return new ReservaLeida(estado, items);
    }

    public async Task LiberarReservaAsync(
        string reservaId, IReadOnlyList<ItemCantidad> items, CancellationToken ct = default)
    {
        // Devuelve las unidades al stock
        foreach (var item in items)
        {
            await using var cmd = Comando(@"
                UPDATE inventario.productos
                SET stock_disponible = stock_disponible + @c
                WHERE producto_id = @p");
            cmd.Parameters.AddWithValue("c", item.Cantidad);
            cmd.Parameters.AddWithValue("p", item.ProductoId);
            await cmd.ExecuteNonQueryAsync(ct);
        }

        // Marca la reserva como Liberada
        await using var marcar = Comando(
            "UPDATE inventario.reservas SET estado = 'Liberada' WHERE reserva_id = @id");
        marcar.Parameters.AddWithValue("id", reservaId);
        await marcar.ExecuteNonQueryAsync(ct);
    }

    public async Task CommitAsync(CancellationToken ct = default) =>
        await transaccion.CommitAsync(ct);

    // Si no se hizo commit, al cerrar la transacción se deshace sola (rollback)
    public async ValueTask DisposeAsync()
    {
        await transaccion.DisposeAsync();
        await conexion.DisposeAsync();
    }
}