using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Pedidos.Domain;

namespace Pedidos.Api;

public class ManejadorDeErrores : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(
        HttpContext contexto, Exception excepcion, CancellationToken ct)
    {
        var (status, tipo, titulo) = excepcion switch
        {
            NoEncontradoException => (404, "no-encontrado", "Recurso no encontrado"),
            EstadoInvalidoException => (409, "estado-invalido", "Operación no permitida"),
            ConcurrenciaException => (409, "conflicto-de-version", "Conflicto de versión"),
            ReglaNegocioException => (422, "regla-de-negocio", "Regla de negocio violada"),
            _ => (0, "", "")
        };

        if (status == 0) return false;

        var problema = new ProblemDetails
        {
            Type = $"https://tiendanorte/errores/{tipo}",
            Title = titulo,
            Status = status,
            Detail = excepcion.Message
        };

        contexto.Response.StatusCode = status;
        await contexto.Response.WriteAsJsonAsync(
            problema, options: null, contentType: "application/problem+json", cancellationToken: ct);
        return true;
    }
}