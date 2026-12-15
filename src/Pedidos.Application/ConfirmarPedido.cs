using System.Text.Json;
using Pedidos.Domain;
using TiendaNorte.Contracts;

namespace Pedidos.Application;

public record ConfirmarResultado(Guid PedidoId, Guid SagaId, string Estado);

public class ConfirmarPedido(
    IEventStore eventStore,
    ISagaRepository sagas,
    IUnitOfWork unidadDeTrabajo,
    IMessagePublisher publicador)
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public async Task<ConfirmarResultado> EjecutarAsync(
        Guid pedidoId, TarjetaDatos tarjeta, DateOnly? fechaEnvioPreferida,
        CancellationToken ct = default)
    {
        // 1) Leer y reconstruir el pedido (404 si no existe)
        var eventos = await eventStore.LeerAsync(pedidoId, ct);
        var pedido = Pedido.Rehidratar(eventos);
        var versionLeida = pedido.Version;

        // 2) El dominio decide (409 si no está en Borrador, 422 si no tiene ítems)
        var sagaId = Guid.NewGuid();
        pedido.SolicitarConfirmacion(sagaId);

        // 3) Armar la saga con todo lo que va a necesitar
        var saga = new SagaConfirmacion
        {
            SagaId = sagaId,
            PedidoId = pedidoId,
            Estado = "EnCurso",
            PasoActual = "ReservarStock",
            Datos = new SagaDatos
            {
                Tarjeta = tarjeta,
                Items = pedido.Items.Select(i => new ItemSaga(i.ProductoId, i.Cantidad)).ToList(),
                Total = pedido.Total,
                Direccion = pedido.DireccionEnvio,
                FechaEnvioPreferida = fechaEnvioPreferida
            }
        };

        // 4) Todo en UNA transacción: el evento, la saga y su primer paso
        await unidadDeTrabajo.BeginAsync(ct);
        try
        {
            await eventStore.GuardarAsync(pedidoId, versionLeida, pedido.EventosNuevos, ct);
            await sagas.CrearAsync(saga, ct);
            await sagas.AgregarPasoAsync(sagaId,
                new PasoSaga { Nombre = "ReservarStock", Estado = "Pendiente" }, ct);
            await unidadDeTrabajo.CommitAsync(ct);
        }
        catch
        {
            await unidadDeTrabajo.RollbackAsync(ct);
            throw;
        }

        // 5) Recién DESPUÉS del commit se publica el primer comando
        var comando = new Sobre(
            Guid.NewGuid(), sagaId, pedidoId, "ReservarStock", DateTime.UtcNow,
            JsonSerializer.SerializeToElement(new { items = saga.Datos.Items }, Json));
        await publicador.PublicarAsync("inventario.comandos", comando, ct);

        return new ConfirmarResultado(pedidoId, sagaId, "PendienteConfirmacion");
    }
}