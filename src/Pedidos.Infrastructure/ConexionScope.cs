using Npgsql;

namespace Pedidos.Infrastructure;

public sealed class ConexionScope : IAsyncDisposable
{
    private readonly bool _propia;

    public ConexionScope(NpgsqlConnection conexion, NpgsqlTransaction? transaccion, bool propia)
    {
        Conexion = conexion;
        Transaccion = transaccion;
        _propia = propia;
    }

    public NpgsqlConnection Conexion { get; }
    public NpgsqlTransaction? Transaccion { get; }

    public ValueTask DisposeAsync() =>
        _propia ? Conexion.DisposeAsync() : ValueTask.CompletedTask;
}