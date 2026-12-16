using Microsoft.AspNetCore.Mvc;
using Pedidos.Domain;
using CasoAgregarItem = Pedidos.Application.AgregarItem;
using CasoConfirmarPedido = Pedidos.Application.ConfirmarPedido;
using CasoCrearPedido = Pedidos.Application.CrearPedido;
using CasoObtenerEventos = Pedidos.Application.ObtenerEventos;
using CasoObtenerPedido = Pedidos.Application.ObtenerPedido;
using TarjetaApp = Pedidos.Application.TarjetaDatos;

namespace Pedidos.Api.Controllers;

[ApiController]
[Route("api/pedidos")]
public class PedidosController(
    CasoCrearPedido crearPedido,
    CasoAgregarItem agregarItem,
    CasoConfirmarPedido confirmarPedido,
    CasoObtenerPedido obtenerPedido,
    CasoObtenerEventos obtenerEventos) : ControllerBase
{
    // 1. Crear pedido
    [HttpPost]
    public async Task<IActionResult> Crear([FromBody] CrearPedidoRequest request, CancellationToken ct)
    {
        var d = request.DireccionEnvio!;
        var direccion = new DireccionEnvio(d.Calle!, d.Numero!, d.Ciudad!, d.CodigoPostal!);

        var pedido = await crearPedido.EjecutarAsync(request.ClienteId!, direccion, ct);

        return CreatedAtAction(
            nameof(Obtener),
            new { pedidoId = pedido.Id },
            new { pedidoId = pedido.Id, estado = pedido.Estado.ToString(), version = pedido.Version });
    }

    // 2. Agregar ítem
    [HttpPost("{pedidoId:guid}/items")]
    public async Task<ActionResult<PedidoResponse>> AgregarItem(
        Guid pedidoId, [FromBody] AgregarItemRequest request, CancellationToken ct)
    {
        var pedido = await agregarItem.EjecutarAsync(
            pedidoId, request.ProductoId!, request.Cantidad, request.PrecioUnitario, ct);
        return Ok(pedido.ToResponse());
    }

    // 3. Confirmar pedido: inicia la saga y responde 202 sin esperar el resultado
    [HttpPost("{pedidoId:guid}/confirmar")]
    public async Task<IActionResult> Confirmar(
        Guid pedidoId, [FromBody] ConfirmarPedidoRequest request, CancellationToken ct)
    {
        // La fecha preferida es opcional: si viene, debe ser AAAA-MM-DD y posterior a hoy
        DateOnly? fecha = null;
        if (!string.IsNullOrWhiteSpace(request.FechaEnvioPreferida))
        {
            if (!DateOnly.TryParseExact(request.FechaEnvioPreferida, "yyyy-MM-dd", out var f))
                ModelState.AddModelError(nameof(request.FechaEnvioPreferida),
                    "La fecha debe tener formato AAAA-MM-DD.");
            else if (f <= DateOnly.FromDateTime(DateTime.UtcNow))
                ModelState.AddModelError(nameof(request.FechaEnvioPreferida),
                    "La fecha debe ser posterior a hoy.");
            else
                fecha = f;

            if (!ModelState.IsValid) return ValidationProblem(ModelState);   // 400
        }

        var t = request.Tarjeta!;
        var resultado = await confirmarPedido.EjecutarAsync(
            pedidoId, new TarjetaApp(t.Numero!, t.Titular!, t.Vencimiento!), fecha, ct);

        return AcceptedAtAction(
            actionName: "Obtener",
            controllerName: "Sagas",
            routeValues: new { sagaId = resultado.SagaId },
            value: new { pedidoId = resultado.PedidoId, sagaId = resultado.SagaId, estado = resultado.Estado });
    }

    // 4. Consultar pedido
    [HttpGet("{pedidoId:guid}")]
    public async Task<ActionResult<PedidoResponse>> Obtener(Guid pedidoId, CancellationToken ct)
    {
        var pedido = await obtenerPedido.EjecutarAsync(pedidoId, ct);
        return Ok(pedido.ToResponse());
    }

    // 5. Consultar eventos
    [HttpGet("{pedidoId:guid}/eventos")]
    public async Task<IActionResult> ObtenerEventos(Guid pedidoId, CancellationToken ct)
    {
        var filas = await obtenerEventos.EjecutarAsync(pedidoId, ct);
        return Ok(filas);
    }
}