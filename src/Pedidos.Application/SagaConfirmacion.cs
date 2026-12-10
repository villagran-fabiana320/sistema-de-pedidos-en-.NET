using System.Text.Json;
using Pedidos.Domain;

namespace Pedidos.Application;

public record TarjetaDatos(string Numero, string Titular, string Vencimiento);
public record ItemSaga(string ProductoId, int Cantidad);

// Lo que la saga necesita recordar mientras avanza
public class SagaDatos
{
    public TarjetaDatos? Tarjeta { get; set; }          // se borra al recibir la respuesta de Pagos
    public List<ItemSaga> Items { get; set; } = new();
    public decimal Total { get; set; }
    public DireccionEnvio? Direccion { get; set; }
    public DateOnly? FechaEnvioPreferida { get; set; }
    public string? ReservaId { get; set; }
    public string? PagoId { get; set; }
    public string? CodigoAutorizacion { get; set; }
}

// Una línea del historial: ReservarStock, Cobrar, ProgramarEnvio, Reembolsar, LiberarStock
public class PasoSaga
{
    public string Nombre { get; set; } = "";
    public string Estado { get; set; } = "Pendiente";   // Pendiente, Completado, Fallido
    public string? Motivo { get; set; }
    public JsonElement? Resultado { get; set; }
    public DateTime FechaUtc { get; set; } = DateTime.UtcNow;
}

public class SagaConfirmacion
{
    public Guid SagaId { get; set; }
    public Guid PedidoId { get; set; }
    public string Estado { get; set; } = "EnCurso";     // EnCurso, Completada, Compensando, Compensada, Fallida
    public string PasoActual { get; set; } = "ReservarStock";
    public SagaDatos Datos { get; set; } = new();
    public string? Error { get; set; }
    public DateTime FechaCreacion { get; set; } = DateTime.UtcNow;
    public DateTime FechaActualizacion { get; set; } = DateTime.UtcNow;
    public List<PasoSaga> Pasos { get; set; } = new();
}