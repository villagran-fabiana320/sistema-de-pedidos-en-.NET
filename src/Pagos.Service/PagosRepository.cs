using Npgsql;

namespace Pagos.Service;

public class PagosRepository(string cadenaConexion) : IPagosRepository
{
    public async Task<ITransaccionPagos> IniciarAsync(CancellationToken ct = default)
    {
        var conexion = new NpgsqlConnection(cadenaConexion);
        await conexion.OpenAsync(ct);
        var transaccion = await conexion.BeginTransactionAsync(ct);
        return new TransaccionPagos(conexion, transaccion);
    }
}

public class TransaccionPagos(NpgsqlConnection conexion, NpgsqlTransaction transaccion)
    : ITransaccionPagos
{
    private NpgsqlCommand Comando(string sql) => new(sql, conexion, transaccion);

    public async Task<bool> MensajeProcesadoAsync(Guid messageId, CancellationToken ct = default)
    {
        await using var cmd = Comando(
            "SELECT 1 FROM pagos.mensajes_procesados WHERE message_id = @id");
        cmd.Parameters.AddWithValue("id", messageId);
        return await cmd.ExecuteScalarAsync(ct) is not null;
    }

    public async Task MarcarMensajeProcesadoAsync(Guid messageId, CancellationToken ct = default)
    {
        await using var cmd = Comando(@"
            INSERT INTO pagos.mensajes_procesados (message_id, fecha_utc)
            VALUES (@id, now())
            ON CONFLICT (message_id) DO NOTHING");
        cmd.Parameters.AddWithValue("id", messageId);
        await cmd.ExecuteNonQueryAsync(ct);
    }

    public async Task<string> RegistrarCobroAsync(
        Guid pedidoId, Guid sagaId, decimal monto, string estado, string? motivo,
        string? tarjetaUltimos4, string? titular, string? codigoAutorizacion,
        CancellationToken ct = default)
    {
        // 1) Genera el id con la secuencia: PG-000001, PG-000002...
        string pagoId;
        await using (var cmd = Comando(
            "SELECT 'PG-' || lpad(nextval('pagos.seq_pagos')::text, 6, '0')"))
        {
            pagoId = (string)(await cmd.ExecuteScalarAsync(ct))!;
        }

        // 2) Guarda el intento. Se guardan solo los últimos 4 dígitos, NUNCA el número completo
        await using (var cmd = Comando(@"
            INSERT INTO pagos.pagos
                (pago_id, pedido_id, saga_id, monto, estado, motivo,
                 tarjeta_ultimos4, titular, codigo_autorizacion, fecha_utc)
            VALUES
                (@id, @pedido, @saga, @monto, @estado, @motivo,
                 @ult4, @titular, @cod, now())"))
        {
            cmd.Parameters.AddWithValue("id", pagoId);
            cmd.Parameters.AddWithValue("pedido", pedidoId);
            cmd.Parameters.AddWithValue("saga", sagaId);
            cmd.Parameters.AddWithValue("monto", monto);
            cmd.Parameters.AddWithValue("estado", estado);
            cmd.Parameters.AddWithValue("motivo", (object?)motivo ?? DBNull.Value);
            cmd.Parameters.AddWithValue("ult4", (object?)tarjetaUltimos4 ?? DBNull.Value);
            cmd.Parameters.AddWithValue("titular", (object?)titular ?? DBNull.Value);
            cmd.Parameters.AddWithValue("cod", (object?)codigoAutorizacion ?? DBNull.Value);
            await cmd.ExecuteNonQueryAsync(ct);
        }

        return pagoId;
    }

    // Lee el pago y lo BLOQUEA hasta el commit (FOR UPDATE)
    public async Task<PagoLeido?> LeerPagoBloqueandoAsync(string pagoId, CancellationToken ct = default)
    {
        await using var cmd = Comando(
            "SELECT estado, monto FROM pagos.pagos WHERE pago_id = @id FOR UPDATE");
        cmd.Parameters.AddWithValue("id", pagoId);

        await using var r = await cmd.ExecuteReaderAsync(ct);
        if (!await r.ReadAsync(ct)) return null;
        return new PagoLeido(r.GetString(0), r.GetDecimal(1));
    }

    public async Task MarcarReembolsadoAsync(string pagoId, CancellationToken ct = default)
    {
        await using var cmd = Comando(@"
            UPDATE pagos.pagos
            SET estado = 'Reembolsado', fecha_reembolso = now()
            WHERE pago_id = @id");
        cmd.Parameters.AddWithValue("id", pagoId);
        await cmd.ExecuteNonQueryAsync(ct);
    }

    public async Task CommitAsync(CancellationToken ct = default) =>
        await transaccion.CommitAsync(ct);

    // Si no se hizo commit, al cerrar se deshace sola (rollback)
    public async ValueTask DisposeAsync()
    {
        await transaccion.DisposeAsync();
        await conexion.DisposeAsync();
    }
}