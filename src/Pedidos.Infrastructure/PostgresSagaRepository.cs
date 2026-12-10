using System.Text.Json;
using Npgsql;
using NpgsqlTypes;
using Pedidos.Application;

namespace Pedidos.Infrastructure;

public class PostgresSagaRepository : ISagaRepository
{
    private static readonly JsonSerializerOptions Opciones = new(JsonSerializerDefaults.Web);

    private readonly PostgresUnitOfWork _uow;

    public PostgresSagaRepository(PostgresUnitOfWork uow) => _uow = uow;

    private static NpgsqlParameter Jsonb(string nombre, string? json) =>
        new(nombre, NpgsqlDbType.Jsonb) { Value = (object?)json ?? DBNull.Value };

    // ---------- Crear la saga (solo la fila principal; los pasos se agregan aparte) ----------
    public async Task CrearAsync(SagaConfirmacion saga, CancellationToken ct = default)
    {
        const string sql = @"
            INSERT INTO pedidos.sagas
                (saga_id, pedido_id, estado, paso_actual, datos, error, fecha_creacion, fecha_actualizacion)
            VALUES
                (@id, @pedido, @estado, @paso, @datos, @error, @creacion, @actualizacion)";

        await using var scope = await _uow.AbrirAsync(ct);
        await using var cmd = new NpgsqlCommand(sql, scope.Conexion, scope.Transaccion);
        cmd.Parameters.AddWithValue("id", saga.SagaId);
        cmd.Parameters.AddWithValue("pedido", saga.PedidoId);
        cmd.Parameters.AddWithValue("estado", saga.Estado);
        cmd.Parameters.AddWithValue("paso", saga.PasoActual);
        cmd.Parameters.Add(Jsonb("datos", JsonSerializer.Serialize(saga.Datos, Opciones)));
        cmd.Parameters.AddWithValue("error", (object?)saga.Error ?? DBNull.Value);
        cmd.Parameters.AddWithValue("creacion", saga.FechaCreacion);
        cmd.Parameters.AddWithValue("actualizacion", saga.FechaActualizacion);
        await cmd.ExecuteNonQueryAsync(ct);
    }

    // ---------- Leer la saga con todos sus pasos ----------
    public async Task<SagaConfirmacion?> ObtenerAsync(Guid sagaId, CancellationToken ct = default)
    {
        const string sqlSaga = @"
            SELECT pedido_id, estado, paso_actual, datos, error, fecha_creacion, fecha_actualizacion
            FROM pedidos.sagas
            WHERE saga_id = @id";

        const string sqlPasos = @"
            SELECT nombre, estado, motivo, resultado, fecha_utc
            FROM pedidos.saga_pasos
            WHERE saga_id = @id
            ORDER BY id";

        await using var scope = await _uow.AbrirAsync(ct);

        SagaConfirmacion saga;

        await using (var cmd = new NpgsqlCommand(sqlSaga, scope.Conexion, scope.Transaccion))
        {
            cmd.Parameters.AddWithValue("id", sagaId);
            await using var reader = await cmd.ExecuteReaderAsync(ct);
            if (!await reader.ReadAsync(ct)) return null;

            saga = new SagaConfirmacion
            {
                SagaId = sagaId,
                PedidoId = reader.GetGuid(0),
                Estado = reader.GetString(1),
                PasoActual = reader.GetString(2),
                Datos = JsonSerializer.Deserialize<SagaDatos>(reader.GetString(3), Opciones) ?? new SagaDatos(),
                Error = reader.IsDBNull(4) ? null : reader.GetString(4),
                FechaCreacion = reader.GetDateTime(5),
                FechaActualizacion = reader.GetDateTime(6)
            };
        }

        await using (var cmd = new NpgsqlCommand(sqlPasos, scope.Conexion, scope.Transaccion))
        {
            cmd.Parameters.AddWithValue("id", sagaId);
            await using var reader = await cmd.ExecuteReaderAsync(ct);
            while (await reader.ReadAsync(ct))
            {
                JsonElement? resultado = null;
                if (!reader.IsDBNull(3))
                {
                    using var doc = JsonDocument.Parse(reader.GetString(3));
                    resultado = doc.RootElement.Clone();
                }

                saga.Pasos.Add(new PasoSaga
                {
                    Nombre = reader.GetString(0),
                    Estado = reader.GetString(1),
                    Motivo = reader.IsDBNull(2) ? null : reader.GetString(2),
                    Resultado = resultado,
                    FechaUtc = reader.GetDateTime(4)
                });
            }
        }

        return saga;
    }

    // ---------- Actualizar la fila principal de la saga ----------
    public async Task ActualizarAsync(SagaConfirmacion saga, CancellationToken ct = default)
    {
        const string sql = @"
            UPDATE pedidos.sagas
            SET estado = @estado,
                paso_actual = @paso,
                datos = @datos,
                error = @error,
                fecha_actualizacion = @actualizacion
            WHERE saga_id = @id";

        await using var scope = await _uow.AbrirAsync(ct);
        await using var cmd = new NpgsqlCommand(sql, scope.Conexion, scope.Transaccion);
        cmd.Parameters.AddWithValue("id", saga.SagaId);
        cmd.Parameters.AddWithValue("estado", saga.Estado);
        cmd.Parameters.AddWithValue("paso", saga.PasoActual);
        cmd.Parameters.Add(Jsonb("datos", JsonSerializer.Serialize(saga.Datos, Opciones)));
        cmd.Parameters.AddWithValue("error", (object?)saga.Error ?? DBNull.Value);
        cmd.Parameters.AddWithValue("actualizacion", DateTime.UtcNow);
        await cmd.ExecuteNonQueryAsync(ct);
    }

    // ---------- Agregar un paso nuevo al historial ----------
    public async Task AgregarPasoAsync(Guid sagaId, PasoSaga paso, CancellationToken ct = default)
    {
        const string sql = @"
            INSERT INTO pedidos.saga_pasos (saga_id, nombre, estado, motivo, resultado, fecha_utc)
            VALUES (@saga, @nombre, @estado, @motivo, @resultado, @fecha)";

        await using var scope = await _uow.AbrirAsync(ct);
        await using var cmd = new NpgsqlCommand(sql, scope.Conexion, scope.Transaccion);
        cmd.Parameters.AddWithValue("saga", sagaId);
        cmd.Parameters.AddWithValue("nombre", paso.Nombre);
        cmd.Parameters.AddWithValue("estado", paso.Estado);
        cmd.Parameters.AddWithValue("motivo", (object?)paso.Motivo ?? DBNull.Value);
        cmd.Parameters.Add(Jsonb("resultado", paso.Resultado?.GetRawText()));
        cmd.Parameters.AddWithValue("fecha", paso.FechaUtc);
        await cmd.ExecuteNonQueryAsync(ct);
    }

    // ---------- Cambiar el último paso con ese nombre (de Pendiente a Completado o Fallido) ----------
    public async Task ActualizarPasoAsync(Guid sagaId, string nombre, string estado,
        string? motivo, JsonElement? resultado, CancellationToken ct = default)
    {
        const string sql = @"
            UPDATE pedidos.saga_pasos
            SET estado = @estado, motivo = @motivo, resultado = @resultado, fecha_utc = @fecha
            WHERE id = (
                SELECT id FROM pedidos.saga_pasos
                WHERE saga_id = @saga AND nombre = @nombre
                ORDER BY id DESC
                LIMIT 1)";

        await using var scope = await _uow.AbrirAsync(ct);
        await using var cmd = new NpgsqlCommand(sql, scope.Conexion, scope.Transaccion);
        cmd.Parameters.AddWithValue("saga", sagaId);
        cmd.Parameters.AddWithValue("nombre", nombre);
        cmd.Parameters.AddWithValue("estado", estado);
        cmd.Parameters.AddWithValue("motivo", (object?)motivo ?? DBNull.Value);
        cmd.Parameters.Add(Jsonb("resultado", resultado?.GetRawText()));
        cmd.Parameters.AddWithValue("fecha", DateTime.UtcNow);
        await cmd.ExecuteNonQueryAsync(ct);
    }

    // ---------- Idempotencia: ¿ya procesé este mensaje? ----------
    public async Task<bool> MensajeProcesadoAsync(Guid messageId, CancellationToken ct = default)
    {
        const string sql = "SELECT 1 FROM pedidos.mensajes_procesados WHERE message_id = @id";

        await using var scope = await _uow.AbrirAsync(ct);
        await using var cmd = new NpgsqlCommand(sql, scope.Conexion, scope.Transaccion);
        cmd.Parameters.AddWithValue("id", messageId);
        return await cmd.ExecuteScalarAsync(ct) is not null;
    }

    public async Task MarcarMensajeProcesadoAsync(Guid messageId, CancellationToken ct = default)
    {
        const string sql = @"
            INSERT INTO pedidos.mensajes_procesados (message_id, fecha_utc)
            VALUES (@id, @fecha)
            ON CONFLICT (message_id) DO NOTHING";

        await using var scope = await _uow.AbrirAsync(ct);
        await using var cmd = new NpgsqlCommand(sql, scope.Conexion, scope.Transaccion);
        cmd.Parameters.AddWithValue("id", messageId);
        cmd.Parameters.AddWithValue("fecha", DateTime.UtcNow);
        await cmd.ExecuteNonQueryAsync(ct);
    }
}