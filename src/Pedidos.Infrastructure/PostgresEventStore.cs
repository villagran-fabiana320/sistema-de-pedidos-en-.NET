using System.Text.Json;
using Npgsql;
using NpgsqlTypes;
using Pedidos.Application;
using Pedidos.Domain;

namespace Pedidos.Infrastructure;

public class PostgresEventStore : IEventStore
{
    private static readonly JsonSerializerOptions Opciones = new(JsonSerializerDefaults.Web);

    private static readonly Dictionary<string, Type> Tipos = new()
    {
        [nameof(PedidoCreado)] = typeof(PedidoCreado),
        [nameof(ItemAgregado)] = typeof(ItemAgregado),
        [nameof(ConfirmacionSolicitada)] = typeof(ConfirmacionSolicitada),
        [nameof(PedidoConfirmado)] = typeof(PedidoConfirmado),
        [nameof(PedidoRechazado)] = typeof(PedidoRechazado),
    };

    private readonly PostgresUnitOfWork _uow;

    public PostgresEventStore(PostgresUnitOfWork uow) => _uow = uow;

    public async Task GuardarAsync(Guid pedidoId, int versionEsperada,
        IEnumerable<EventoPedido> eventosNuevos, CancellationToken ct = default)
    {
        var lista = eventosNuevos.ToList();
        if (lista.Count == 0) return;

        if (lista[0].Version != versionEsperada + 1)
            throw new ConcurrenciaException("Conflicto de versión al guardar los eventos del pedido.");

        await using var scope = await _uow.AbrirAsync(ct);

        foreach (var evento in lista)
        {
            const string sql = @"
                INSERT INTO pedidos.eventos (stream_id, version, tipo_evento, datos, fecha_utc)
                VALUES (@stream, @version, @tipo, @datos, @fecha)";

            await using var cmd = new NpgsqlCommand(sql, scope.Conexion, scope.Transaccion);
            cmd.Parameters.AddWithValue("stream", pedidoId);
            cmd.Parameters.AddWithValue("version", evento.Version);
            cmd.Parameters.AddWithValue("tipo", evento.GetType().Name);
            cmd.Parameters.Add(new NpgsqlParameter("datos", NpgsqlDbType.Jsonb)
            {
                Value = JsonSerializer.Serialize(evento, evento.GetType(), Opciones)
            });
            cmd.Parameters.AddWithValue("fecha", evento.FechaUtc);

            try
            {
                await cmd.ExecuteNonQueryAsync(ct);
            }
            catch (PostgresException ex) when (ex.SqlState == "23505")
            {
                throw new ConcurrenciaException("Conflicto de versión al guardar los eventos del pedido.");
            }
        }
    }

    public async Task<IReadOnlyList<EventoPedido>> LeerAsync(Guid pedidoId, CancellationToken ct = default)
    {
        const string sql = @"
            SELECT version, tipo_evento, datos
            FROM pedidos.eventos
            WHERE stream_id = @stream
            ORDER BY version";

        await using var scope = await _uow.AbrirAsync(ct);
        await using var cmd = new NpgsqlCommand(sql, scope.Conexion, scope.Transaccion);
        cmd.Parameters.AddWithValue("stream", pedidoId);

        var eventos = new List<EventoPedido>();
        await using var reader = await cmd.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
        {
            var tipo = reader.GetString(1);
            var json = reader.GetString(2);

            if (!Tipos.TryGetValue(tipo, out var clase))
                throw new InvalidOperationException($"Tipo de evento desconocido: {tipo}");

            eventos.Add((EventoPedido)JsonSerializer.Deserialize(json, clase, Opciones)!);
        }

        if (eventos.Count == 0)
            throw new NoEncontradoException($"No existe el pedido {pedidoId}.");

        return eventos;
    }

    public async Task<IReadOnlyList<FilaEvento>> LeerFilasAsync(Guid pedidoId, CancellationToken ct = default)
    {
        const string sql = @"
            SELECT version, tipo_evento, fecha_utc, datos
            FROM pedidos.eventos
            WHERE stream_id = @stream
            ORDER BY version";

        await using var scope = await _uow.AbrirAsync(ct);
        await using var cmd = new NpgsqlCommand(sql, scope.Conexion, scope.Transaccion);
        cmd.Parameters.AddWithValue("stream", pedidoId);

        var filas = new List<FilaEvento>();
        await using var reader = await cmd.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
        {
            using var documento = JsonDocument.Parse(reader.GetString(3));
            filas.Add(new FilaEvento(
                reader.GetInt32(0),
                reader.GetString(1),
                reader.GetDateTime(2),
                documento.RootElement.Clone()));
        }

        if (filas.Count == 0)
            throw new NoEncontradoException($"No existe el pedido {pedidoId}.");

        return filas;
    }
}