using Npgsql;

namespace Logistica.Service;

public class EnviosRepository(string cadenaConexion) : IEnviosRepository
{
    public async Task<ITransaccionEnvios> IniciarAsync(CancellationToken ct = default)
    {
        var conexion = new NpgsqlConnection(cadenaConexion);
        await conexion.OpenAsync(ct);
        var transaccion = await conexion.BeginTransactionAsync(ct);
        return new TransaccionEnvios(conexion, transaccion);
    }
}

public class TransaccionEnvios(NpgsqlConnection conexion, NpgsqlTransaction transaccion)
    : ITransaccionEnvios
{
    private NpgsqlCommand Comando(string sql) => new(sql, conexion, transaccion);

    public async Task<bool> MensajeProcesadoAsync(Guid messageId, CancellationToken ct = default)
    {
        await using var cmd = Comando(
            "SELECT 1 FROM logistica.mensajes_procesados WHERE message_id = @id");
        cmd.Parameters.AddWithValue("id", messageId);
        return await cmd.ExecuteScalarAsync(ct) is not null;
    }

    public async Task MarcarMensajeProcesadoAsync(Guid messageId, CancellationToken ct = default)
    {
        await using var cmd = Comando(@"
            INSERT INTO logistica.mensajes_procesados (message_id, fecha_utc)
            VALUES (@id, now())
            ON CONFLICT (message_id) DO NOTHING");
        cmd.Parameters.AddWithValue("id", messageId);
        await cmd.ExecuteNonQueryAsync(ct);
    }

    // Cuenta solo los envíos Programado de esa fecha (los Anulados liberan el cupo)
    public async Task<int> ContarProgramadosAsync(DateOnly fecha, CancellationToken ct = default)
    {
        await using var cmd = Comando(@"
            SELECT COUNT(*)
            FROM logistica.envios
            WHERE fecha_despacho = @fecha AND estado = 'Programado'");
        cmd.Parameters.AddWithValue("fecha", fecha);
        return Convert.ToInt32(await cmd.ExecuteScalarAsync(ct));
    }

    public async Task<EnvioCreado> CrearEnvioAsync(
        Guid pedidoId, Guid sagaId, DireccionDatos direccion,
        DateOnly fechaDespacho, DateOnly fechaEstimadaEntrega, CancellationToken ct = default)
    {
        // Un solo número de la secuencia da los dos ids: E-000031 y TN-000031
        long numero;
        await using (var cmd = Comando("SELECT nextval('logistica.seq_envios')"))
        {
            numero = (long)(await cmd.ExecuteScalarAsync(ct))!;
        }

        var envioId = $"E-{numero:D6}";
        var codigoSeguimiento = $"TN-{numero:D6}";

        await using (var cmd = Comando(@"
            INSERT INTO logistica.envios
                (envio_id, pedido_id, saga_id, estado, calle, numero, ciudad, codigo_postal,
                 fecha_despacho, fecha_estimada_entrega, codigo_seguimiento, fecha_utc)
            VALUES
                (@id, @pedido, @saga, 'Programado', @calle, @num, @ciudad, @cp,
                 @despacho, @entrega, @seguimiento, now())"))
        {
            cmd.Parameters.AddWithValue("id", envioId);
            cmd.Parameters.AddWithValue("pedido", pedidoId);
            cmd.Parameters.AddWithValue("saga", sagaId);
            cmd.Parameters.AddWithValue("calle", direccion.Calle!);
            cmd.Parameters.AddWithValue("num", direccion.Numero!);
            cmd.Parameters.AddWithValue("ciudad", direccion.Ciudad!);
            cmd.Parameters.AddWithValue("cp", direccion.CodigoPostal!);
            cmd.Parameters.AddWithValue("despacho", fechaDespacho);
            cmd.Parameters.AddWithValue("entrega", fechaEstimadaEntrega);
            cmd.Parameters.AddWithValue("seguimiento", codigoSeguimiento);
            await cmd.ExecuteNonQueryAsync(ct);
        }

        return new EnvioCreado(envioId, codigoSeguimiento);
    }

    // Lee el estado del envío y lo BLOQUEA hasta el commit (FOR UPDATE)
    public async Task<string?> LeerEstadoBloqueandoAsync(string envioId, CancellationToken ct = default)
    {
        await using var cmd = Comando(
            "SELECT estado FROM logistica.envios WHERE envio_id = @id FOR UPDATE");
        cmd.Parameters.AddWithValue("id", envioId);
        return await cmd.ExecuteScalarAsync(ct) as string;
    }

    public async Task AnularEnvioAsync(string envioId, CancellationToken ct = default)
    {
        await using var cmd = Comando(
            "UPDATE logistica.envios SET estado = 'Anulado' WHERE envio_id = @id");
        cmd.Parameters.AddWithValue("id", envioId);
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