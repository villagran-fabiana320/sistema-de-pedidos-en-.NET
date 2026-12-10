using System.Text.Json;
using Pedidos.Domain;

namespace Pedidos.Application;

// Una fila tal como está guardada en la base (se usa para mostrar los eventos en el endpoint 5)
public record FilaEvento(int Version, string Tipo, DateTime FechaUtc, JsonElement Datos);

// El "enchufe": la aplicación lo usa sin saber que detrás hay PostgreSQL
public interface IEventStore
{
    // Guarda eventos nuevos. Si la versión no coincide, lanza ConcurrenciaException (409)
    Task GuardarAsync(Guid pedidoId, int versionEsperada,
        IEnumerable<EventoPedido> eventosNuevos, CancellationToken ct = default);

    // Lee los eventos de un pedido ya convertidos a records (para rehidratar)
    Task<IReadOnlyList<EventoPedido>> LeerAsync(Guid pedidoId, CancellationToken ct = default);

    // Lee las filas tal cual están guardadas (para el endpoint de eventos)
    Task<IReadOnlyList<FilaEvento>> LeerFilasAsync(Guid pedidoId, CancellationToken ct = default);
}