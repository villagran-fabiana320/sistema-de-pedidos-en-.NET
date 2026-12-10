namespace Pedidos.Domain;

public record DireccionEnvio(string Calle, string Numero, string Ciudad, string CodigoPostal);

// Todo evento lleva: a qué pedido pertenece, su número de versión y cuándo ocurrió.
public abstract record EventoPedido(Guid PedidoId, int Version, DateTime FechaUtc);

public record PedidoCreado(
    Guid PedidoId, int Version, DateTime FechaUtc,
    string ClienteId, DireccionEnvio DireccionEnvio)
    : EventoPedido(PedidoId, Version, FechaUtc);

public record ItemAgregado(
    Guid PedidoId, int Version, DateTime FechaUtc,
    string ProductoId, int Cantidad, decimal PrecioUnitario)
    : EventoPedido(PedidoId, Version, FechaUtc);

public record ConfirmacionSolicitada(
    Guid PedidoId, int Version, DateTime FechaUtc,
    Guid SagaId)
    : EventoPedido(PedidoId, Version, FechaUtc);

public record PedidoConfirmado(
    Guid PedidoId, int Version, DateTime FechaUtc,
    string CodigoAutorizacion, string CodigoSeguimiento, DateOnly FechaEstimadaEntrega)
    : EventoPedido(PedidoId, Version, FechaUtc);

public record PedidoRechazado(
    Guid PedidoId, int Version, DateTime FechaUtc,
    string Motivo)
    : EventoPedido(PedidoId, Version, FechaUtc);
    