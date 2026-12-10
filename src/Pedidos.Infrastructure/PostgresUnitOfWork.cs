using Npgsql;
using Pedidos.Application;

namespace Pedidos.Infrastructure;

public class PostgresUnitOfWork : IUnitOfWork
{
    private readonly string _cadenaConexion;
    private NpgsqlConnection? _conexion;
    private NpgsqlTransaction? _transaccion;

    public PostgresUnitOfWork(string cadenaConexion) => _cadenaConexion = cadenaConexion;

    public async Task BeginAsync(CancellationToken ct = default)
    {
        _conexion = new NpgsqlConnection(_cadenaConexion);
        await _conexion.OpenAsync(ct);
        _transaccion = await _conexion.BeginTransactionAsync(ct);
    }

    public async Task CommitAsync(CancellationToken ct = default)
    {
        if (_transaccion is null) return;
        await _transaccion.CommitAsync(ct);
        await LiberarAsync();
    }

    public async Task RollbackAsync(CancellationToken ct = default)
    {
        if (_transaccion is null) return;
        await _transaccion.RollbackAsync(ct);
        await LiberarAsync();
    }

    public async Task<ConexionScope> AbrirAsync(CancellationToken ct = default)
    {
        if (_conexion is not null && _transaccion is not null)
            return new ConexionScope(_conexion, _transaccion, propia: false);

        var nueva = new NpgsqlConnection(_cadenaConexion);
        await nueva.OpenAsync(ct);
        return new ConexionScope(nueva, null, propia: true);
    }

    private async Task LiberarAsync()
    {
        if (_transaccion is not null) await _transaccion.DisposeAsync();
        if (_conexion is not null) await _conexion.DisposeAsync();
        _transaccion = null;
        _conexion = null;
    }

    public async ValueTask DisposeAsync() => await LiberarAsync();
}