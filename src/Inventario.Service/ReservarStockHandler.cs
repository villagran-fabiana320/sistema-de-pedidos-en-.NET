using System.Text.Json;
using TiendaNorte.Contracts;

namespace Inventario.Service;

public record ReservarStockDatos(List<ItemCantidad> Items);

public class ReservarStockHandler(
    IInventarioRepository repositorio,
    IRespuestaPublisher publicador)
{
    private static readonly JsonSerializerOptions Opciones = new(JsonSerializerDefaults.Web);

    public async Task ManejarAsync(Sobre sobre, CancellationToken ct = default)
    {
        var datos = JsonSerializer.Deserialize<ReservarStockDatos>(sobre.Datos.GetRawText(), Opciones)!;

        // Si el mismo producto viene repetido, se suman las cantidades
        var pedidos = datos.Items
            .GroupBy(i => i.ProductoId)
            .Select(g => new ItemCantidad(g.Key, g.Sum(i => i.Cantidad)))
            .ToList();

        string tipoRespuesta;
        object datosRespuesta;

        await using (var tx = await repositorio.IniciarAsync(ct))
        {
            // 1) Idempotencia: si ya lo procesé, no hago nada
            if (await tx.MensajeProcesadoAsync(sobre.MessageId, ct)) return;

            // 2) Leo el stock y lo bloqueo mientras decido
            var stock = await tx.LeerStockBloqueandoAsync(pedidos.Select(p => p.ProductoId), ct);

            // 3) Reviso TODOS los ítems antes de tocar nada
            var rechazo = Revisar(pedidos, stock);

            if (rechazo is not null)
            {
                tipoRespuesta = "StockRechazado";
                datosRespuesta = rechazo;
            }
            else
            {
                var reservaId = await tx.CrearReservaAsync(sobre.PedidoId, sobre.SagaId, pedidos, ct);
                tipoRespuesta = "StockReservado";
                datosRespuesta = new { reservaId, items = pedidos };
            }

            await tx.MarcarMensajeProcesadoAsync(sobre.MessageId, ct);
            await tx.CommitAsync(ct);
        }

        // 4) Recién DESPUÉS del commit se publica la respuesta
        await publicador.PublicarAsync(tipoRespuesta, sobre.SagaId, sobre.PedidoId, datosRespuesta, ct);
    }

    private static object? Revisar(List<ItemCantidad> pedidos, Dictionary<string, int> stock)
    {
        foreach (var p in pedidos)
        {
            if (!stock.TryGetValue(p.ProductoId, out var disponible))
                return new { motivo = "PRODUCTO_INEXISTENTE", productoId = p.ProductoId };

            if (disponible < p.Cantidad)
                return new
                {
                    motivo = "STOCK_INSUFICIENTE",
                    productoId = p.ProductoId,
                    solicitado = p.Cantidad,
                    disponible
                };
        }
        return null;
    }
}