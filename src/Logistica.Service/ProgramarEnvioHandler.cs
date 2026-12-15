using System.Text.Json;
using Microsoft.Extensions.Options;
using TiendaNorte.Contracts;

namespace Logistica.Service;

// El cupo máximo de envíos por día (se lee de appsettings.json, por defecto 3)
public class LogisticaOpciones
{
    public int CupoDiario { get; set; } = 3;
}

public record ProgramarEnvioDatos(DireccionDatos? Direccion, DateOnly? FechaPreferida);

public class ProgramarEnvioHandler(
    IEnviosRepository repositorio,
    IRespuestaPublisher publicador,
    CalendarioHabil calendario,
    IOptions<LogisticaOpciones> opciones)
{
    private static readonly JsonSerializerOptions Opciones = new(JsonSerializerDefaults.Web);

    public async Task ManejarAsync(Sobre sobre, CancellationToken ct = default)
    {
        var datos = JsonSerializer.Deserialize<ProgramarEnvioDatos>(sobre.Datos.GetRawText(), Opciones)!;
        var cupoDiario = opciones.Value.CupoDiario;

        string tipoRespuesta;
        object datosRespuesta;

        await using (var tx = await repositorio.IniciarAsync(ct))
        {
            // 1) Idempotencia: si ya lo procesé, no hago nada
            if (await tx.MensajeProcesadoAsync(sobre.MessageId, ct)) return;

            // 2) Regla: la dirección debe estar completa
            var faltante = CampoFaltante(datos.Direccion);
            if (faltante is not null)
            {
                tipoRespuesta = "EnvioRechazado";
                datosRespuesta = new { motivo = "DIRECCION_INVALIDA", detalle = $"Falta {faltante}" };
            }
            else
            {
                // 3) Regla: la fecha preferida no puede ser sábado ni domingo
                var despacho = calendario.CalcularDespacho(datos.FechaPreferida);
                if (despacho is null)
                {
                    tipoRespuesta = "EnvioRechazado";
                    datosRespuesta = new
                    {
                        motivo = "FECHA_INVALIDA",
                        fecha = datos.FechaPreferida!.Value.ToString("yyyy-MM-dd")
                    };
                }
                else
                {
                    // 4) Regla: debe haber cupo para esa fecha
                    var programados = await tx.ContarProgramadosAsync(despacho.Value, ct);
                    if (programados >= cupoDiario)
                    {
                        tipoRespuesta = "EnvioRechazado";
                        datosRespuesta = new
                        {
                            motivo = "SIN_CUPO",
                            fecha = despacho.Value.ToString("yyyy-MM-dd"),
                            cupoDiario
                        };
                    }
                    else
                    {
                        var entrega = CalendarioHabil.CalcularEntrega(despacho.Value);
                        var envio = await tx.CrearEnvioAsync(
                            sobre.PedidoId, sobre.SagaId, datos.Direccion!, despacho.Value, entrega, ct);

                        tipoRespuesta = "EnvioProgramado";
                        datosRespuesta = new
                        {
                            envioId = envio.EnvioId,
                            codigoSeguimiento = envio.CodigoSeguimiento,
                            fechaDespacho = despacho.Value.ToString("yyyy-MM-dd"),
                            fechaEstimadaEntrega = entrega.ToString("yyyy-MM-dd")
                        };
                    }
                }
            }

            await tx.MarcarMensajeProcesadoAsync(sobre.MessageId, ct);
            await tx.CommitAsync(ct);
        }

        // 5) Recién DESPUÉS del commit se publica la respuesta
        await publicador.PublicarAsync(tipoRespuesta, sobre.SagaId, sobre.PedidoId, datosRespuesta, ct);
    }

    // Devuelve el nombre del primer campo vacío, o null si la dirección está completa
    private static string? CampoFaltante(DireccionDatos? d)
    {
        if (d is null) return "direccion";
        if (string.IsNullOrWhiteSpace(d.Calle)) return "calle";
        if (string.IsNullOrWhiteSpace(d.Numero)) return "numero";
        if (string.IsNullOrWhiteSpace(d.Ciudad)) return "ciudad";
        if (string.IsNullOrWhiteSpace(d.CodigoPostal)) return "codigoPostal";
        return null;
    }
}