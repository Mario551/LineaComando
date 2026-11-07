using AplicacionTest.Infraestructura;
using PER.Mensajeria.Aplicacion.EnvioVentana;

namespace AplicacionTest;

public class RegistroPlantillaFueraDeVentanaServicioTest
{
    [Fact]
    public void Registro_YaEnviada_ComparaEnHoraLocal()
    {
        DateTimeOffset marcaUtc = new(2026, 11, 5, 15, 0, 0, TimeSpan.Zero);
        TimeZoneInfo zonaMenosCinco = TimeZoneInfo.CreateCustomTimeZone(
            "UTC-05-prueba",
            TimeSpan.FromHours(-5),
            "UTC-05 de prueba",
            "UTC-05 de prueba");
        TimeProviderInmediatoPrueba reloj = new(marcaUtc, zonaMenosCinco);
        RegistroPlantillaFueraDeVentanaServicio registro = new(reloj);

        registro.MarcarEnviada(idConversacion: 42);

        Assert.False(registro.YaEnviada(
            idConversacion: 42,
            fechaUltimoMensajeEntrante: new DateTime(
                2026,
                11,
                5,
                11,
                0,
                0,
                DateTimeKind.Unspecified)));
        Assert.True(registro.YaEnviada(
            idConversacion: 42,
            fechaUltimoMensajeEntrante: new DateTime(
                2026,
                11,
                5,
                9,
                0,
                0,
                DateTimeKind.Unspecified)));
    }
}
