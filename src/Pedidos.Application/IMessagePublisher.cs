using TiendaNorte.Contracts;

namespace Pedidos.Application;

public interface IMessagePublisher
{
    // "cola" es el nombre del buzón: inventario.comandos, pagos.comandos, logistica.comandos
    Task PublicarAsync(string cola, Sobre mensaje, CancellationToken ct = default);
}