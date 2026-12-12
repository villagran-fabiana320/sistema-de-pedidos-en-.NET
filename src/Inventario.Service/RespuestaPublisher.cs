using System.Text.Json;
using Microsoft.Extensions.Options;
using RabbitMQ.Client;

namespace Inventario.Service;

// Los datos de conexión (vienen de appsettings.json)
public class RabbitMqOpciones
{
    public string Host { get; set; } = "localhost";
    public int Port { get; set; } = 5672;
    public string User { get; set; } = "guest";
    public string Password { get; set; } = "guest";

    public ConnectionFactory CrearFabrica() => new()
    {
        HostName = Host,
        Port = Port,
        UserName = User,
        Password = Password
    };
}

// Manda las respuestas al buzón "pedidos.respuestas"
public sealed class RespuestaPublisher(IOptions<RabbitMqOpciones> opciones)
    : IRespuestaPublisher, IAsyncDisposable
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    private IConnection? _conexion;
    private IChannel? _canal;
    private readonly SemaphoreSlim _candado = new(1, 1);

    private async Task<IChannel> ObtenerCanalAsync(CancellationToken ct)
    {
        if (_canal is { IsOpen: true }) return _canal;

        await _candado.WaitAsync(ct);
        try
        {
            if (_canal is { IsOpen: true }) return _canal;

            _conexion = await opciones.Value.CrearFabrica().CreateConnectionAsync(ct);
            _canal = await _conexion.CreateChannelAsync(cancellationToken: ct);

            // Declaro todo lo que necesito (si ya existe, no pasa nada)
            await _canal.ExchangeDeclareAsync("tiendanorte", ExchangeType.Direct,
                durable: true, cancellationToken: ct);
            await _canal.QueueDeclareAsync("pedidos.respuestas",
                durable: true, exclusive: false, autoDelete: false, cancellationToken: ct);
            await _canal.QueueBindAsync("pedidos.respuestas", "tiendanorte",
                "pedidos.respuestas", cancellationToken: ct);

            return _canal;
        }
        finally
        {
            _candado.Release();
        }
    }

    public async Task PublicarAsync(string tipo, Guid sagaId, Guid pedidoId, object datos,
        CancellationToken ct = default)
    {
        var canal = await ObtenerCanalAsync(ct);

        // El "sobre" común: copia sagaId y pedidoId, y genera un messageId nuevo
        var sobre = new
        {
            messageId = Guid.NewGuid(),
            sagaId,
            pedidoId,
            tipo,
            fechaUtc = DateTime.UtcNow,
            datos
        };

        var cuerpo = JsonSerializer.SerializeToUtf8Bytes(sobre, Json);
        var propiedades = new BasicProperties { Persistent = true, ContentType = "application/json" };

        await canal.BasicPublishAsync("tiendanorte", "pedidos.respuestas",
            mandatory: false, basicProperties: propiedades, body: cuerpo, cancellationToken: ct);
    }

    public async ValueTask DisposeAsync()
    {
        if (_canal is not null) await _canal.DisposeAsync();
        if (_conexion is not null) await _conexion.DisposeAsync();
    }
}