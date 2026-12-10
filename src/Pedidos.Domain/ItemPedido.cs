namespace Pedidos.Domain;

public record ItemPedido(string ProductoId, int Cantidad, decimal PrecioUnitario)
{
    public decimal Subtotal => Cantidad * PrecioUnitario;
}