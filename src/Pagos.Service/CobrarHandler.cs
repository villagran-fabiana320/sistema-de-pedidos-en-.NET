using System.Text.Json;
using TiendaNorte.Contracts;

namespace Pagos.Service;

public record CobrarDatos(decimal Monto, TarjetaDatos? Tarjeta);

public class CobrarHandler(
    IPagosRepository repositorio,
    IRespuestaPublisher publicador,
    ValidadorDePago validador)
{
    private static readonly JsonSerializerOptions Opciones = new(JsonSerializerDefaults.Web);
    private const string Alfabeto = "ABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789";

    public async Task ManejarAsync(Sobre sobre, CancellationToken ct = default)
    {
        var datos = JsonSerializer.Deserialize<CobrarDatos>(sobre.Datos.GetRawText(), Opciones)!;

        string tipoRespuesta;
        object datosRespuesta;

        await using (var tx = await repositorio.IniciarAsync(ct))
        {
            // 1) Idempotencia: si ya lo procesé, no hago nada
            if (await tx.MensajeProcesadoAsync(sobre.MessageId, ct)) return;

            // 2) Aplico las reglas de rechazo
            var rechazo = validador.Validar(datos.Monto, datos.Tarjeta);

            // Solo guardo los últimos 4 dígitos, nunca el número completo
            var numero = datos.Tarjeta?.Numero;
            var ultimos4 = numero is { Length: >= 4 } ? numero[^4..] : null;

            if (rechazo is not null)
            {
                var pagoId = await tx.RegistrarCobroAsync(
                    sobre.PedidoId, sobre.SagaId, datos.Monto, "Rechazado", rechazo.Motivo,
                    ultimos4, datos.Tarjeta?.Titular, null, ct);

                tipoRespuesta = "PagoRechazado";
                datosRespuesta = new
                {
                    pagoId,
                    motivo = rechazo.Motivo,
                    detalle = rechazo.Detalle,
                    limite = rechazo.Limite
                };
            }
            else
            {
                // 3) Todo bien: código de autorización de 6 caracteres al azar
                var codigo = new string(Enumerable.Range(0, 6)
                    .Select(_ => Alfabeto[Random.Shared.Next(Alfabeto.Length)]).ToArray());

                var pagoId = await tx.RegistrarCobroAsync(
                    sobre.PedidoId, sobre.SagaId, datos.Monto, "Aprobado", null,
                    ultimos4, datos.Tarjeta?.Titular, codigo, ct);

                tipoRespuesta = "PagoAprobado";
                datosRespuesta = new { pagoId, monto = datos.Monto, codigoAutorizacion = codigo };
            }

            await tx.MarcarMensajeProcesadoAsync(sobre.MessageId, ct);
            await tx.CommitAsync(ct);
        }

        // 4) Recién DESPUÉS del commit se publica la respuesta
        await publicador.PublicarAsync(tipoRespuesta, sobre.SagaId, sobre.PedidoId, datosRespuesta, ct);
    }
}