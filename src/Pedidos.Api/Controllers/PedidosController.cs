using Microsoft.AspNetCore.Mvc;
using Pedidos.Domain;
using CasoAgregarItem = Pedidos.Application.AgregarItem;
using CasoCrearPedido = Pedidos.Application.CrearPedido;
using CasoObtenerEventos = Pedidos.Application.ObtenerEventos;
using CasoObtenerPedido = Pedidos.Application.ObtenerPedido;

namespace Pedidos.Api.Controllers;

[ApiController]
[Route("api/pedidos")]
public class PedidosController(
    CasoCrearPedido crearPedido,
    CasoAgregarItem agregarItem,
    CasoObtenerPedido obtenerPedido,
    CasoObtenerEventos obtenerEventos) : ControllerBase
{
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

    [HttpPost("{pedidoId:guid}/items")]
    public async Task<ActionResult<PedidoResponse>> AgregarItem(
        Guid pedidoId, [FromBody] AgregarItemRequest request, CancellationToken ct)
    {
        var pedido = await agregarItem.EjecutarAsync(
            pedidoId, request.ProductoId!, request.Cantidad, request.PrecioUnitario, ct);
        return Ok(pedido.ToResponse());
    }

    [HttpGet("{pedidoId:guid}")]
    public async Task<ActionResult<PedidoResponse>> Obtener(Guid pedidoId, CancellationToken ct)
    {
        var pedido = await obtenerPedido.EjecutarAsync(pedidoId, ct);
        return Ok(pedido.ToResponse());
    }

    [HttpGet("{pedidoId:guid}/eventos")]
    public async Task<IActionResult> ObtenerEventos(Guid pedidoId, CancellationToken ct)
    {
        var filas = await obtenerEventos.EjecutarAsync(pedidoId, ct);
        return Ok(filas);
    }
}