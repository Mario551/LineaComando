using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using PER.Mensajeria.Aplicacion.Contexto;
using PER.Mensajeria.Aplicacion.Contexto.IntencionOpenCode;
using PER.Mensajeria.Builder;

namespace BuilderTest;

public class Fase6AuditoriaBuilderTest
{
    private const string PromptAgentePrueba =
        "Eres un agente de prueba para mensajeria.";

    [Fact]
    public void UsarIntencionOpenCode_ServidorConUserInfo_DebeLanzarInvalidOperation()
    {
        ServiceCollection servicios = new();
        servicios.AddLogging();
        ContextoMensajeriaBuilder builder = new(servicios);

        Assert.Throws<InvalidOperationException>(() =>
            builder.UsarIntencionOpenCode(
                PromptAgentePrueba,
                "mensajeria-contexto",
                configuracion =>
                {
                    configuracion.Servidor =
                        new Uri("http://usuario:secreto@opencode:4096");
                    configuracion.AutenticacionBasica =
                        new ConfiguracionAutenticacionBasicaOpenCode(
                            "opencode",
                            "clave-secreta");
                }));
    }
}
