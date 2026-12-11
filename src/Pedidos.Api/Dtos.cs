using System.ComponentModel.DataAnnotations;
using Pedidos.Domain;

namespace Pedidos.Api;

public class DireccionEnvioRequest
{
    [Required] public string? Calle { get; set; }
    [Required] public string? Numero { get; set; }
    [Required] public string? Ciudad { get; set; }
    [Required] public string? CodigoPostal { get; set; }
}

public class CrearPedidoRequest
{
    [Required] public string? ClienteId { get; set; }
    [Required] public DireccionEnvioRequest? DireccionEnvio { get; set; }
}

public class AgregarItemRequest
{
    [Required] public string? ProductoId { get; set; }
    [Range(1, 10)] public int Cantidad { get; set; }
    [Range(0.01, double.MaxValue)] public decimal PrecioUnitario { get; set; }
}

public record ItemResponse(string ProductoId, int Cantidad, decimal PrecioUnitario, decimal Subtotal);

public record ConfirmacionResponse(
    string? CodigoAutorizacion, string? CodigoSeguimiento, DateOnly? FechaEstimadaEntrega);

public record PedidoResponse(
    Guid PedidoId,
    string ClienteId,
    string Estado,
    DireccionEnvio? DireccionEnvio,
    List<ItemResponse> Items,
    decimal Subtotal,
    decimal Descuento,
    decimal Total,
    int Version,
    ConfirmacionResponse? Confirmacion,
    string? MotivoRechazo);

public static class PedidoMapeo
{
    public static PedidoResponse ToResponse(this Pedido p) => new(
        p.Id,
        p.ClienteId,
        p.Estado.ToString(),
        p.DireccionEnvio,
        p.Items.Select(i => new ItemResponse(i.ProductoId, i.Cantidad, i.PrecioUnitario, i.Subtotal)).ToList(),
        p.Subtotal,
        p.Descuento,
        p.Total,
        p.Version,
        p.Estado == EstadoPedido.Confirmado
            ? new ConfirmacionResponse(p.CodigoAutorizacion, p.CodigoSeguimiento, p.FechaEstimadaEntrega)
            : null,
        p.Estado == EstadoPedido.Rechazado ? p.MotivoRechazo : null);
}