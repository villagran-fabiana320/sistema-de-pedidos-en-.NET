using System.ComponentModel.DataAnnotations;
using System.Text.Json;
using Pedidos.Application;

namespace Pedidos.Api;

public class TarjetaRequest
{
    [Required] public string? Numero { get; set; }
    [Required] public string? Titular { get; set; }
    [Required] public string? Vencimiento { get; set; }
}

public class ConfirmarPedidoRequest
{
    [Required] public TarjetaRequest? Tarjeta { get; set; }
    public string? FechaEnvioPreferida { get; set; }   // AAAA-MM-DD, posterior a hoy
}

public record PasoResponse(
    string Nombre, string Estado, DateTime FechaUtc, string? Motivo, JsonElement? Resultado);

public record SagaResponse(
    Guid SagaId, Guid PedidoId, string Estado, List<PasoResponse> Pasos, string? Error);

public static class SagaMapeo
{
    // Los datos de la tarjeta NO se devuelven nunca
    public static SagaResponse ToResponse(this SagaConfirmacion s) => new(
        s.SagaId,
        s.PedidoId,
        s.Estado,
        s.Pasos.Select(p => new PasoResponse(p.Nombre, p.Estado, p.FechaUtc, p.Motivo, p.Resultado)).ToList(),
        s.Error);
}