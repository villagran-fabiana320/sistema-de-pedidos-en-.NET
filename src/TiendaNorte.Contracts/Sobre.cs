using System.Text.Json;

namespace TiendaNorte.Contracts;

// El "sobre" que usan TODOS los mensajes (comandos y eventos).
// Lo propio de cada mensaje va dentro de "Datos".
public record Sobre(
    Guid MessageId,
    Guid SagaId,
    Guid PedidoId,
    string Tipo,
    DateTime FechaUtc,
    JsonElement Datos);