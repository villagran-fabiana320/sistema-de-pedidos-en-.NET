namespace Inventario.Service;

// El "enchufe" para responderle a Pedidos (después lo conectamos a RabbitMQ)
public interface IRespuestaPublisher
{
    Task PublicarAsync(string tipo, Guid sagaId, Guid pedidoId, object datos,
        CancellationToken ct = default);
}