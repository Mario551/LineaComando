using AplicacionTest.Infraestructura;
using PER.Mensajeria.Aplicacion.EnvioVentana;

namespace AplicacionTest;

public class RegistroPlantillaFueraDeVentanaServicioTest
{
    [Fact]
    public void Registro_YaEnviada_ComparaEnUtc()
    {
        DateTimeOffset marcaUtc = new(2026, 11, 5, 10, 0, 0, TimeSpan.Zero);
        TimeProviderInmediatoPrueba reloj = new(marcaUtc);
        RegistroPlantillaFueraDeVentanaServicio registro = new(reloj);

        registro.MarcarEnviada(idConversacion: 42);

        Assert.False(registro.YaEnviada(
            idConversacion: 42,
            fechaUltimoMensajeEntrante: marcaUtc.AddHours(1).UtcDateTime));
    }
}
