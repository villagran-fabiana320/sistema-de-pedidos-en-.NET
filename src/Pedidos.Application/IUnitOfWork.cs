namespace Pedidos.Application;

// Agrupa varias escrituras en una sola transacción: o se guarda todo, o nada.
public interface IUnitOfWork : IAsyncDisposable
{
    Task BeginAsync(CancellationToken ct = default);
    Task CommitAsync(CancellationToken ct = default);
    Task RollbackAsync(CancellationToken ct = default);
}