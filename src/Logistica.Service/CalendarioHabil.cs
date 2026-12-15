namespace Logistica.Service;

// Recibe el reloj (TimeProvider) para que las pruebas puedan fijar la fecha de "hoy"
public class CalendarioHabil(TimeProvider reloj)
{
    public const int DiasHabilesEntrega = 3;

    public static bool EsHabil(DateOnly fecha) =>
        fecha.DayOfWeek is not (DayOfWeek.Saturday or DayOfWeek.Sunday);

    public DateOnly Hoy() => DateOnly.FromDateTime(reloj.GetUtcNow().UtcDateTime);

    // Fecha de despacho:
    //  - si viene fecha preferida: esa (pero si cae sábado o domingo, devuelve null = inválida)
    //  - si no viene: el próximo día hábil (lunes a viernes) desde mañana
    public DateOnly? CalcularDespacho(DateOnly? fechaPreferida)
    {
        if (fechaPreferida is { } preferida)
            return EsHabil(preferida) ? preferida : null;

        var dia = Hoy().AddDays(1);
        while (!EsHabil(dia)) dia = dia.AddDays(1);
        return dia;
    }

    // Entrega estimada = despacho + 3 días hábiles
    public static DateOnly CalcularEntrega(DateOnly despacho)
    {
        var fecha = despacho;
        var restantes = DiasHabilesEntrega;
        while (restantes > 0)
        {
            fecha = fecha.AddDays(1);
            if (EsHabil(fecha)) restantes--;
        }
        return fecha;
    }
}