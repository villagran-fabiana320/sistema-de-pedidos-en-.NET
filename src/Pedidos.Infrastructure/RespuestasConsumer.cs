using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Pedidos.Application;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;
using TiendaNorte.Contracts;

namespace Pedidos.Infrastructure;

// Escucha el buzón "pedidos.respuestas" y le pasa cada evento a la saga
public class RespuestasConsumer(
    RabbitMqOpciones opciones,
    IServiceScopeFactory fabricaDeScopes,
    ILogger<RespuestasConsumer> logger) : BackgroundService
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
                conexion = await opciones.CrearFabrica().CreateConnectionAsync(ct);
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
        await canal.QueueDeclareAsync("pedidos.respuestas",
            durable: true, exclusive: false, autoDelete: false, cancellationToken: ct);
        await canal.QueueBindAsync("pedidos.respuestas", "tiendanorte",
            "pedidos.respuestas", cancellationToken: ct);

        // Un mensaje por vez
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

                // Cada mensaje se procesa en su propio "scope": su propia conexión y transacción
                await using (var scope = fabricaDeScopes.CreateAsyncScope())
                {
                    var sagas = scope.ServiceProvider.GetRequiredService<ISagaRepository>();
                    var unidad = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
                    var saga = scope.ServiceProvider.GetRequiredService<ConfirmacionPedidoSaga>();

                    await unidad.BeginAsync(ct);
                    try
                    {
                        // Idempotencia: si el messageId ya se procesó, no se repite
                        if (await sagas.MensajeProcesadoAsync(sobre.MessageId, ct))
                        {
                            await unidad.RollbackAsync(ct);
                        }
                        else
                        {
                            await saga.ManejarAsync(sobre, ct);   // hace el commit adentro
                        }
                    }
                    catch
                    {
                        await unidad.RollbackAsync(ct);
                        throw;
                    }
                }

                // Solo después de procesar y guardar en la base
                await canal.BasicAckAsync(ea.DeliveryTag, false, ct);
            }
            catch (Exception ex)
            {
                // Error técnico: el mensaje vuelve a la cola para reintentar
                logger.LogError(ex, "Error técnico procesando la respuesta. Se reencola.");
                await canal.BasicNackAsync(ea.DeliveryTag, false, requeue: true, ct);
            }
        };

        // ack manual (autoAck: false)
        await canal.BasicConsumeAsync("pedidos.respuestas", autoAck: false,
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