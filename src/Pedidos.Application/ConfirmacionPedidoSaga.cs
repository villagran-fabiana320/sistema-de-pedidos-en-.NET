using System.Text.Json;
using Pedidos.Domain;
using TiendaNorte.Contracts;

namespace Pedidos.Application;

// Decide el siguiente paso de la saga ante cada evento recibido
public class ConfirmacionPedidoSaga(
    ISagaRepository sagas,
    IEventStore eventStore,
    IUnitOfWork unidadDeTrabajo,
    IMessagePublisher publicador)
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public async Task ManejarAsync(Sobre evento, CancellationToken ct = default)
    {
        // Mensajes que no corresponden a ninguna saga conocida
        var saga = await sagas.ObtenerAsync(evento.SagaId, ct);
        if (saga is null) return;

        var datos = evento.Datos;
        Sobre? comando = null;
        string? colaDestino = null;
        Action<Pedido>? accionPedido = null;

        switch (evento.Tipo)
        {
            // ---------- Reservar stock ----------
            case "StockReservado":
                saga.Datos.ReservaId = Texto(datos, "reservaId");
                saga.PasoActual = "Cobrar";
                await CerrarPasoAsync(saga, "ReservarStock", "Completado", null,
                    new { reservaId = saga.Datos.ReservaId }, ct);
                await NuevoPasoAsync(saga, "Cobrar", ct);

                colaDestino = "pagos.comandos";
                comando = NuevoComando(saga, "Cobrar", new
                {
                    monto = saga.Datos.Total,
                    tarjeta = saga.Datos.Tarjeta
                });
                break;

            case "StockRechazado":
                var motivoStock = Texto(datos, "motivo");
                saga.Estado = "Fallida";
                saga.Error = motivoStock;
                await CerrarPasoAsync(saga, "ReservarStock", "Fallido", motivoStock, null, ct);
                accionPedido = p => p.Rechazar(motivoStock!);
                break;

            // ---------- Cobrar ----------
            case "PagoAprobado":
                saga.Datos.Tarjeta = null;                        // la tarjeta se borra
                saga.Datos.PagoId = Texto(datos, "pagoId");
                saga.Datos.CodigoAutorizacion = Texto(datos, "codigoAutorizacion");
                saga.PasoActual = "ProgramarEnvio";
                await CerrarPasoAsync(saga, "Cobrar", "Completado", null,
                    new { pagoId = saga.Datos.PagoId }, ct);
                await NuevoPasoAsync(saga, "ProgramarEnvio", ct);

                colaDestino = "logistica.comandos";
                comando = NuevoComando(saga, "ProgramarEnvio", new
                {
                    direccion = saga.Datos.Direccion,
                    fechaPreferida = saga.Datos.FechaEnvioPreferida
                });
                break;

            case "PagoRechazado":
                saga.Datos.Tarjeta = null;                        // la tarjeta se borra
                var motivoPago = Texto(datos, "motivo");
                saga.Estado = "Compensando";
                saga.Error = motivoPago;
                saga.PasoActual = "LiberarStock";
                await CerrarPasoAsync(saga, "Cobrar", "Fallido", motivoPago, null, ct);
                await NuevoPasoAsync(saga, "LiberarStock", ct);

                colaDestino = "inventario.comandos";
                comando = NuevoComando(saga, "LiberarStock", new { reservaId = saga.Datos.ReservaId });
                break;

            // ---------- Programar envío ----------
            case "EnvioProgramado":
                saga.Estado = "Completada";
                var seguimiento = Texto(datos, "codigoSeguimiento")!;
                var entrega = DateOnly.Parse(Texto(datos, "fechaEstimadaEntrega")!);
                await CerrarPasoAsync(saga, "ProgramarEnvio", "Completado", null,
                    new { envioId = Texto(datos, "envioId") }, ct);
                var codigoAutorizacion = saga.Datos.CodigoAutorizacion ?? "";
                accionPedido = p => p.Confirmar(codigoAutorizacion, seguimiento, entrega);
                break;

            case "EnvioRechazado":
                var motivoEnvio = Texto(datos, "motivo");
                saga.Estado = "Compensando";
                saga.Error = motivoEnvio;
                saga.PasoActual = "Reembolsar";
                await CerrarPasoAsync(saga, "ProgramarEnvio", "Fallido", motivoEnvio, null, ct);
                await NuevoPasoAsync(saga, "Reembolsar", ct);

                colaDestino = "pagos.comandos";
                comando = NuevoComando(saga, "Reembolsar", new { pagoId = saga.Datos.PagoId });
                break;

            // ---------- Compensaciones ----------
            case "PagoReembolsado":
                saga.PasoActual = "LiberarStock";
                await CerrarPasoAsync(saga, "Reembolsar", "Completado", null, null, ct);
                await NuevoPasoAsync(saga, "LiberarStock", ct);

                colaDestino = "inventario.comandos";
                comando = NuevoComando(saga, "LiberarStock", new { reservaId = saga.Datos.ReservaId });
                break;

            case "StockLiberado":
                saga.Estado = "Compensada";
                await CerrarPasoAsync(saga, "LiberarStock", "Completado", null, null, ct);
                var motivoFinal = saga.Error ?? "DESCONOCIDO";
                accionPedido = p => p.Rechazar(motivoFinal);
                break;

            default:
                return;   // evento desconocido: se ignora
        }

        saga.FechaActualizacion = DateTime.UtcNow;
        await sagas.ActualizarAsync(saga, ct);

        // Si corresponde, se actualiza el pedido y se guarda su evento
        if (accionPedido is not null)
        {
            var eventos = await eventStore.LeerAsync(saga.PedidoId, ct);
            var pedido = Pedido.Rehidratar(eventos);
            var versionLeida = pedido.Version;
            accionPedido(pedido);
            await eventStore.GuardarAsync(saga.PedidoId, versionLeida, pedido.EventosNuevos, ct);
        }

        await sagas.MarcarMensajeProcesadoAsync(evento.MessageId, ct);
        await unidadDeTrabajo.CommitAsync(ct);

        // Recién DESPUÉS del commit se publica el comando siguiente
        if (comando is not null && colaDestino is not null)
            await publicador.PublicarAsync(colaDestino, comando, ct);
    }

    // ---------- Ayudantes ----------
    private static string? Texto(JsonElement datos, string campo) =>
        datos.ValueKind == JsonValueKind.Object && datos.TryGetProperty(campo, out var v)
            && v.ValueKind != JsonValueKind.Null
            ? v.ToString()
            : null;

    private static Sobre NuevoComando(SagaConfirmacion saga, string tipo, object datos) => new(
        Guid.NewGuid(), saga.SagaId, saga.PedidoId, tipo, DateTime.UtcNow,
        JsonSerializer.SerializeToElement(datos, Json));

    private Task CerrarPasoAsync(SagaConfirmacion saga, string nombre, string estado,
        string? motivo, object? resultado, CancellationToken ct) =>
        sagas.ActualizarPasoAsync(saga.SagaId, nombre, estado, motivo,
            resultado is null ? null : JsonSerializer.SerializeToElement(resultado, Json), ct);

    private Task NuevoPasoAsync(SagaConfirmacion saga, string nombre, CancellationToken ct) =>
        sagas.AgregarPasoAsync(saga.SagaId, new PasoSaga { Nombre = nombre, Estado = "Pendiente" }, ct);
}