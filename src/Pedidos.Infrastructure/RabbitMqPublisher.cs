using System.Text.Json;
using Pedidos.Application;
using RabbitMQ.Client;
using TiendaNorte.Contracts;

namespace Pedidos.Infrastructure;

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

// Implementa el puerto IMessagePublisher con RabbitMQ.Client
public sealed class RabbitMqPublisher(RabbitMqOpciones opciones)
    : IMessagePublisher, IAsyncDisposable
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    private static readonly string[] Colas =
    [
        "inventario.comandos", "pagos.comandos", "logistica.comandos", "pedidos.respuestas"
    ];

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

            _conexion = await opciones.CrearFabrica().CreateConnectionAsync(ct);
            _canal = await _conexion.CreateChannelAsync(cancellationToken: ct);

            await _canal.ExchangeDeclareAsync("tiendanorte", ExchangeType.Direct,
                durable: true, cancellationToken: ct);

            // Declaro las 4 colas (durables): así, si un servicio está apagado,
            // el mensaje espera en su cola hasta que vuelva (escenario E5)
            foreach (var cola in Colas)
            {
                await _canal.QueueDeclareAsync(cola, durable: true, exclusive: false,
                    autoDelete: false, cancellationToken: ct);
                await _canal.QueueBindAsync(cola, "tiendanorte", cola, cancellationToken: ct);
            }

            return _canal;
        }
        finally
        {
            _candado.Release();
        }
    }

    public async Task PublicarAsync(string cola, Sobre mensaje, CancellationToken ct = default)
    {
        var canal = await ObtenerCanalAsync(ct);

        var cuerpo = JsonSerializer.SerializeToUtf8Bytes(mensaje, Json);
        var propiedades = new BasicProperties { Persistent = true, ContentType = "application/json" };

        // El exchange es "tiendanorte" y la routing key es el nombre de la cola
        await canal.BasicPublishAsync("tiendanorte", cola,
            mandatory: false, basicProperties: propiedades, body: cuerpo, cancellationToken: ct);
    }

    public async ValueTask DisposeAsync()
    {
        if (_canal is not null) await _canal.DisposeAsync();
        if (_conexion is not null) await _conexion.DisposeAsync();
    }
}