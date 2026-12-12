namespace Inventario.Service;

public record ItemCantidad(string ProductoId, int Cantidad);
public record ReservaLeida(string Estado, IReadOnlyList<ItemCantidad> Items);

// El "enchufe": los handlers lo usan sin saber que detrás hay PostgreSQL
public interface IInventarioRepository
{
    Task<ITransaccionInventario> IniciarAsync(CancellationToken ct = default);
}

// Una transacción abierta: o se guarda todo junto (CommitAsync), o nada
public interface ITransaccionInventario : IAsyncDisposable
{
    // Idempotencia
    Task<bool> MensajeProcesadoAsync(Guid messageId, CancellationToken ct = default);
    Task MarcarMensajeProcesadoAsync(Guid messageId, CancellationToken ct = default);

    // Para reservar
    Task<Dictionary<string, int>> LeerStockBloqueandoAsync(
        IEnumerable<string> productoIds, CancellationToken ct = default);
    Task<string> CrearReservaAsync(
        Guid pedidoId, Guid sagaId, IReadOnlyList<ItemCantidad> items, CancellationToken ct = default);

    // Para liberar
    Task<ReservaLeida?> LeerReservaBloqueandoAsync(string reservaId, CancellationToken ct = default);
    Task LiberarReservaAsync(
        string reservaId, IReadOnlyList<ItemCantidad> items, CancellationToken ct = default);

    Task CommitAsync(CancellationToken ct = default);
}