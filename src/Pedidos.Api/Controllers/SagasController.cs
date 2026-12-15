using Microsoft.AspNetCore.Mvc;
using CasoObtenerSaga = Pedidos.Application.ObtenerSaga;

namespace Pedidos.Api.Controllers;

[ApiController]
[Route("api/sagas")]
public class SagasController(CasoObtenerSaga obtenerSaga) : ControllerBase
{
    // 6. Consultar saga
    [HttpGet("{sagaId:guid}")]
    public async Task<ActionResult<SagaResponse>> Obtener(Guid sagaId, CancellationToken ct)
    {
        var saga = await obtenerSaga.EjecutarAsync(sagaId, ct);
        return Ok(saga.ToResponse());
    }
}