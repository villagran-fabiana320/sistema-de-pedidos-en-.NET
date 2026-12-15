using System.Text.Json;
using Microsoft.Extensions.Options;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;
using TiendaNorte.Contracts;

namespace Logistica.Service;

// Escucha el buzón "logistica.comandos" y le pasa cada mensaje al handler que corresponde
public class LogisticaComandosConsumer(
    IOptions<RabbitMqOpciones> opciones,
    ProgramarEnvioHandler programar,
    AnularEnvioHandler anular,
    ILogger<LogisticaComandosConsumer> logger) : BackgroundService
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        // Si RabbitMQ todavía no arrancó, reintenta cada 3 segundos
        IConnection conexion;
        while (true)
        {
            try
            {
                conexion = await opciones.Value.CrearFabrica().CreateConnectionAsync(ct);
                break;
            }
            catch (Exception ex) when (!ct.IsCancellationRequested)
            {
                logger.LogWarning("No se pudo conectar a RabbitMQ ({Mensaje}). Reintentando...", ex.Message);
                await Task.Delay(3000, ct);
            }
        }

        await using var _ = conexion;
        await using var canal = await conexion.CreateChannelAsync(cancellationToken: ct);

        await canal.ExchangeDeclareAsync("tiendanorte", ExchangeType.Direct,
            durable: true, cancellationToken: ct);
        await canal.QueueDeclareAsync("logistica.comandos",
            durable: true, exclusive: false, autoDelete: false, cancellationToken: ct);
        await canal.QueueBindAsync("logistica.comandos", "tiendanorte",
            "logistica.comandos", cancellationToken: ct);

        // Un mensaje por vez: así dos envíos simultáneos no superan el cupo
        await canal.BasicQosAsync(0, 1, false, ct);

        var consumidor = new AsyncEventingBasicConsumer(canal);
        consumidor.ReceivedAsync += async (_, ea) =>
        {
            try
            {
                Sobre? sobre;
                try
                {
                    sobre = JsonSerializer.Deserialize<Sobre>(ea.Body.Span, Json);
                }
                catch (JsonException)
                {
                    sobre = null;
                }

                if (sobre is null)
                {
                    // Mensaje mal formado: se registra y se descarta
                    logger.LogWarning("Mensaje con JSON inválido: se descarta.");
                    await canal.BasicAckAsync(ea.DeliveryTag, false, ct);
                    return;
                }

                switch (sobre.Tipo)
                {
                    case "ProgramarEnvio":
                        await programar.ManejarAsync(sobre, ct);
                        break;
                    case "AnularEnvio":
                        await anular.ManejarAsync(sobre, ct);
                        break;
                    default:
                        logger.LogWarning("Tipo de mensaje desconocido: {Tipo}. Se descarta.", sobre.Tipo);
                        break;
                }

                // Solo después de procesar y guardar en la base
                await canal.BasicAckAsync(ea.DeliveryTag, false, ct);
            }
            catch (Exception ex)
            {
                // Error técnico: el mensaje vuelve a la cola para reintentar
                logger.LogError(ex, "Error técnico procesando el mensaje. Se reencola.");
                await canal.BasicNackAsync(ea.DeliveryTag, false, requeue: true, ct);
            }
        };

        // ack manual (autoAck: false)
        await canal.BasicConsumeAsync("logistica.comandos", autoAck: false,
            consumer: consumidor, cancellationToken: ct);

        try
        {
            await Task.Delay(Timeout.Infinite, ct);
        }
        catch (OperationCanceledException)
        {
            // Se está apagando el servicio
        }
    }
}