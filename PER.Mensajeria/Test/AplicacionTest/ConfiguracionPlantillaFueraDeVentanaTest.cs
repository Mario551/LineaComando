using PER.Mensajeria.Aplicacion.EnvioVentana;

namespace AplicacionTest;

public class ConfiguracionPlantillaFueraDeVentanaTest
{
    [Fact]
    public void Plantilla_MarcadoresSinSaltosDeLinea()
    {
        ConfiguracionPlantillaFueraDeVentana configuracion = new()
        {
            NombrePlantilla = "test_whatsapp_template_es",
            Idioma = "es",
            Marcadores = _ =>
            [
                "Mario\nPérez",
                " linea uno\r\nlínea dos "
            ]
        };

        IReadOnlyList<string> marcadores = configuracion.ObtenerMarcadores(
            new ContextoPlantillaFueraDeVentana(
                "Mario",
                "573001112233",
                "texto",
                "mensaje original"));

        Assert.Equal(
            new[] { "Mario Pérez", "linea uno línea dos" },
            marcadores);
    }
}
