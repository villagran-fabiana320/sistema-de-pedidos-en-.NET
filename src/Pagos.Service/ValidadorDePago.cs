namespace Pagos.Service;

public record TarjetaDatos(string? Numero, string? Titular, string? Vencimiento);

// Un rechazo: el motivo, y opcionalmente un detalle o el límite
public record Rechazo(string Motivo, string? Detalle = null, decimal? Limite = null);

// Recibe el reloj (TimeProvider) para que las pruebas puedan fijar la fecha de "hoy"
public class ValidadorDePago(TimeProvider reloj)
{
    public const decimal LimiteMonto = 500000m;

    // Devuelve null si el pago es válido, o el PRIMER motivo de rechazo que corresponda
    public Rechazo? Validar(decimal monto, TarjetaDatos? tarjeta)
    {
        // Regla 1: datos inválidos
        if (monto <= 0)
            return new Rechazo("DATOS_INVALIDOS", "El monto debe ser mayor a 0");

        var numero = tarjeta?.Numero ?? "";
        if (numero.Length != 16 || !numero.All(char.IsDigit))
            return new Rechazo("DATOS_INVALIDOS", "El número de tarjeta debe tener 16 dígitos");

        if (!VencimientoValido(tarjeta?.Vencimiento, out var detalle))
            return new Rechazo("DATOS_INVALIDOS", detalle);

        // Regla 2: tarjeta terminada en 0000
        if (numero.EndsWith("0000"))
            return new Rechazo("TARJETA_RECHAZADA");

        // Regla 3: monto mayor a $500.000
        if (monto > LimiteMonto)
            return new Rechazo("MONTO_EXCEDIDO", Limite: LimiteMonto);

        return null;
    }

    // El vencimiento viene como "MM/AA" (por ejemplo "12/28")
    private bool VencimientoValido(string? vencimiento, out string detalle)
    {
        detalle = "";
        var partes = (vencimiento ?? "").Split('/');

        if (partes.Length != 2
            || partes[1].Length != 2
            || !int.TryParse(partes[0], out var mes)
            || !int.TryParse(partes[1], out var anio2)
            || mes < 1 || mes > 12)
        {
            detalle = "Formato de vencimiento inválido (debe ser MM/AA)";
            return false;
        }

        var anio = 2000 + anio2;
        var hoy = reloj.GetUtcNow();

        // La tarjeta vale hasta el fin del mes indicado
        if (anio < hoy.Year || (anio == hoy.Year && mes < hoy.Month))
        {
            detalle = "Tarjeta vencida";
            return false;
        }

        return true;
    }
}