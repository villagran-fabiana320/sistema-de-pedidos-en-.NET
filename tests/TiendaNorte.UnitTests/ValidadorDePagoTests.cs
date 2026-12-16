using Pagos.Service;

namespace TiendaNorte.UnitTests;

public class ValidadorDePagoTests
{
    // Reloj falso: siempre es el 15 de diciembre de 2026
    private sealed class RelojFijo : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() =>
            new(2026, 12, 15, 12, 0, 0, TimeSpan.Zero);
    }

    private static ValidadorDePago Crear() => new(new RelojFijo());

    private static TarjetaDatos TarjetaBuena() =>
        new("4111111111111111", "Juan Perez", "12/28");

    [Fact]
    public void Pago_valido_no_devuelve_rechazo()
    {
        Assert.Null(Crear().Validar(90000m, TarjetaBuena()));
    }

    [Fact]
    public void Tarjeta_terminada_en_0000_se_rechaza()
    {
        var tarjeta = TarjetaBuena() with { Numero = "4111111111110000" };
        var rechazo = Crear().Validar(90000m, tarjeta);
        Assert.Equal("TARJETA_RECHAZADA", rechazo!.Motivo);
    }

    [Fact]
    public void Monto_mayor_a_500000_se_rechaza_con_limite()
    {
        var rechazo = Crear().Validar(500001m, TarjetaBuena());
        Assert.Equal("MONTO_EXCEDIDO", rechazo!.Motivo);
        Assert.Equal(500000m, rechazo.Limite);
    }

    [Fact]
    public void Monto_exacto_de_500000_es_valido()
    {
        Assert.Null(Crear().Validar(500000m, TarjetaBuena()));
    }

    [Theory]
    [InlineData("411111111111111")]    // 15 dígitos
    [InlineData("41111111111111AB")]   // con letras
    public void Numero_de_tarjeta_invalido_da_DATOS_INVALIDOS(string numero)
    {
        var tarjeta = TarjetaBuena() with { Numero = numero };
        var rechazo = Crear().Validar(90000m, tarjeta);
        Assert.Equal("DATOS_INVALIDOS", rechazo!.Motivo);
    }

    [Fact]
    public void Tarjeta_vencida_da_DATOS_INVALIDOS()
    {
        var tarjeta = TarjetaBuena() with { Vencimiento = "11/26" };   // mes anterior a hoy
        var rechazo = Crear().Validar(90000m, tarjeta);
        Assert.Equal("DATOS_INVALIDOS", rechazo!.Motivo);
    }

    [Fact]
    public void Monto_cero_da_DATOS_INVALIDOS()
    {
        var rechazo = Crear().Validar(0m, TarjetaBuena());
        Assert.Equal("DATOS_INVALIDOS", rechazo!.Motivo);
    }

    [Fact]
    public void Datos_invalidos_se_evalua_antes_que_tarjeta_rechazada()
    {
        // tarjeta 0000 pero vencida: manda DATOS_INVALIDOS (es la regla 1)
        var tarjeta = new TarjetaDatos("4111111111110000", "Juan Perez", "01/20");
        var rechazo = Crear().Validar(90000m, tarjeta);
        Assert.Equal("DATOS_INVALIDOS", rechazo!.Motivo);
    }
}