using Logistica.Service;

namespace TiendaNorte.UnitTests;

public class CalendarioHabilTests
{
    private sealed class RelojFijo(DateTimeOffset ahora) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => ahora;
    }

    // Martes 15 de diciembre de 2026
    private static CalendarioHabil Martes() =>
        new(new RelojFijo(new DateTimeOffset(2026, 12, 15, 12, 0, 0, TimeSpan.Zero)));

    // Viernes 18 de diciembre de 2026
    private static CalendarioHabil Viernes() =>
        new(new RelojFijo(new DateTimeOffset(2026, 12, 18, 12, 0, 0, TimeSpan.Zero)));

    [Fact]
    public void Fecha_preferida_en_dia_habil_se_respeta()
    {
        var despacho = Martes().CalcularDespacho(new DateOnly(2026, 12, 17));
        Assert.Equal(new DateOnly(2026, 12, 17), despacho);
    }

    [Fact]
    public void Fecha_preferida_en_fin_de_semana_es_invalida()
    {
        // 19 de diciembre de 2026 es sábado
        Assert.Null(Martes().CalcularDespacho(new DateOnly(2026, 12, 19)));
    }

    [Fact]
    public void Sin_fecha_preferida_despacha_el_proximo_dia_habil()
    {
        // hoy martes -> mañana miércoles 16
        Assert.Equal(new DateOnly(2026, 12, 16), Martes().CalcularDespacho(null));
    }

    [Fact]
    public void Sin_fecha_preferida_un_viernes_salta_al_lunes()
    {
        // hoy viernes 18 -> sábado y domingo no valen -> lunes 21
        Assert.Equal(new DateOnly(2026, 12, 21), Viernes().CalcularDespacho(null));
    }

    [Theory]
    [InlineData("2026-12-17", "2026-12-22")]   // jueves + 3 hábiles = martes
    [InlineData("2026-12-18", "2026-12-23")]   // viernes + 3 hábiles = miércoles
    public void Entrega_es_despacho_mas_3_dias_habiles(string despacho, string esperada)
    {
        var entrega = CalendarioHabil.CalcularEntrega(DateOnly.Parse(despacho));
        Assert.Equal(DateOnly.Parse(esperada), entrega);
    }
}