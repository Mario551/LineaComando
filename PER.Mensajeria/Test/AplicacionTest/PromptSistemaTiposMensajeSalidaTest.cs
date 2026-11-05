using System.Text.Json;
using AplicacionTest.Infraestructura;
using PER.Mensajeria.Aplicacion.Contexto;
using PER.Mensajeria.Aplicacion.Contexto.IntencionOpenCode;
using PER.Mensajeria.Aplicacion.Contexto.IntencionOpenRouter;
using PER.Mensajeria.Aplicacion.Contexto.Salida;
using PER.Mensajeria.Aplicacion.Contexto.Salida.Estrategias;
using PER.Mensajeria.Entidad.DTO.IntencionOpenRouter;

namespace AplicacionTest;

public class PromptSistemaTiposMensajeSalidaTest
{
    private const string PromptAgentePrueba =
        "Eres un agente de prueba especializado en pedidos.";

    [Fact]
    public void PromptSistema_OpenRouter_DebeListarSoloTiposDisponibles()
    {
        ConfiguracionTiposMensajeSalida configuracion = new()
        {
            Desactivados = new HashSet<string>(StringComparer.Ordinal) { "contacto" }
        };
        MiniMaxOpenRouterAdaptador adaptador = CrearAdaptadorOpenRouter(
            LectorMensajesSalientesPrueba.Crear(configuracion));

        DTOOpenRouterSolicitudChat solicitud =
            adaptador.CrearSolicitudDecision(new SolicitudIntencionContexto());
        string prompt = solicitud.Mensajes[0].Contenido ?? string.Empty;

        Assert.Contains(GeneradorProtocoloTiposMensajeSalida.Titulo, prompt);
        Assert.Contains("- texto:", prompt);
        Assert.Contains("- ubicacion:", prompt);
        Assert.Contains("- botones:", prompt);
        Assert.Contains("- lista:", prompt);
        Assert.DoesNotContain("- contacto:", prompt);
    }

    [Fact]
    public void PromptSistema_OpenCode_DebeListarSoloTiposDisponibles()
    {
        ConfiguracionTiposMensajeSalida configuracion = new()
        {
            Desactivados = new HashSet<string>(StringComparer.Ordinal) { "contacto" }
        };
        OpenCodeAgenteAdaptador adaptador = CrearAdaptadorOpenCode(
            LectorMensajesSalientesPrueba.Crear(configuracion));

        string prompt = adaptador
            .CrearSolicitudDecision(new SolicitudIntencionContexto())
            .Sistema ?? string.Empty;

        Assert.Contains(GeneradorProtocoloTiposMensajeSalida.Titulo, prompt);
        Assert.Contains("- texto:", prompt);
        Assert.Contains("- ubicacion:", prompt);
        Assert.Contains("- botones:", prompt);
        Assert.Contains("- lista:", prompt);
        Assert.DoesNotContain("- contacto:", prompt);
    }

    [Fact]
    public void PromptSistema_EstrategiaDelHost_DebeAparecer()
    {
        LectorMensajesSalientes lector = new(
        [
            new EstrategiaLecturaTextoMensajeSaliente(),
            new EstrategiaLecturaEncuestaPrueba()
        ]);
        MiniMaxOpenRouterAdaptador adaptador = CrearAdaptadorOpenRouter(lector);

        DTOOpenRouterSolicitudChat solicitud =
            adaptador.CrearSolicitudDecision(new SolicitudIntencionContexto());
        string prompt = solicitud.Mensajes[0].Contenido ?? string.Empty;

        Assert.Contains("- encuesta_prueba:", prompt);
        Assert.Contains("pregunta", prompt);
    }

    [Theory]
    [InlineData("texto")]
    [InlineData("ubicacion")]
    [InlineData("botones")]
    [InlineData("lista")]
    [InlineData("contacto")]
    public void DescripcionProtocolo_EjemploDeCadaTipo_DebePasarLaValidacion(
        string tipo)
    {
        LectorMensajesSalientes lector = LectorMensajesSalientesPrueba.Crear();
        string descripcion = DescripcionDe(lector, tipo);
        string ejemplo = ExtraerPrimerObjetoJson(descripcion);
        string respuesta = "{\"accion\":\"responder\",\"mensajes\":[" + ejemplo + "]}";

        using JsonDocument documento = JsonDocument.Parse(respuesta);
        ResultadoLecturaMensajesSalientes lectura = lector.Leer(documento.RootElement);

        Assert.True(lectura.Exitoso, string.Join(" ", lectura.Errores));
        MensajeSalienteContexto mensaje = Assert.Single(lectura.Mensajes);
        Assert.Equal(tipo, mensaje.TipoMensaje);
    }

    [Fact]
    public void PromptSistema_OrdenEstable()
    {
        LectorMensajesSalientes lector = LectorMensajesSalientesPrueba.Crear();
        MiniMaxOpenRouterAdaptador adaptadorOpenRouter =
            CrearAdaptadorOpenRouter(lector);
        OpenCodeAgenteAdaptador adaptadorOpenCode = CrearAdaptadorOpenCode(lector);

        string primerPromptOpenRouter = adaptadorOpenRouter
            .CrearSolicitudDecision(new SolicitudIntencionContexto())
            .Mensajes[0]
            .Contenido ?? string.Empty;
        string segundoPromptOpenRouter = adaptadorOpenRouter
            .CrearSolicitudDecision(new SolicitudIntencionContexto())
            .Mensajes[0]
            .Contenido ?? string.Empty;
        string primerPromptOpenCode = adaptadorOpenCode
            .CrearSolicitudDecision(new SolicitudIntencionContexto())
            .Sistema ?? string.Empty;
        string segundoPromptOpenCode = adaptadorOpenCode
            .CrearSolicitudDecision(new SolicitudIntencionContexto())
            .Sistema ?? string.Empty;

        Assert.Equal(primerPromptOpenRouter, segundoPromptOpenRouter);
        Assert.Equal(primerPromptOpenCode, segundoPromptOpenCode);
        Assert.Contains("- texto:", primerPromptOpenRouter);
        Assert.Contains("- texto:", primerPromptOpenCode);
    }

    private static string DescripcionDe(
        LectorMensajesSalientes lector,
        string tipo)
    {
        string[] tipos = lector.TiposDisponibles.ToArray();
        string[] descripciones = lector.DescripcionesProtocolo.ToArray();
        int indice = Array.IndexOf(tipos, tipo);
        Assert.True(indice >= 0, $"El lector no expone el tipo '{tipo}'.");
        return descripciones[indice];
    }

    private static string ExtraerPrimerObjetoJson(string descripcion)
    {
        int inicio = descripcion.IndexOf('{');
        Assert.True(inicio >= 0, "La descripcion no contiene un ejemplo JSON.");

        int profundidad = 0;
        bool enCadena = false;
        bool escapado = false;
        for (int indice = inicio; indice < descripcion.Length; indice++)
        {
            char caracter = descripcion[indice];
            if (enCadena)
            {
                if (escapado)
                {
                    escapado = false;
                }
                else if (caracter == '\\')
                {
                    escapado = true;
                }
                else if (caracter == '"')
                {
                    enCadena = false;
                }

                continue;
            }

            if (caracter == '"')
            {
                enCadena = true;
            }
            else if (caracter == '{')
            {
                profundidad++;
            }
            else if (caracter == '}')
            {
                profundidad--;
                if (profundidad == 0)
                {
                    return descripcion[inicio..(indice + 1)];
                }
            }
        }

        throw new InvalidOperationException(
            "La descripcion no contiene un objeto JSON completo.");
    }

    private static MiniMaxOpenRouterAdaptador CrearAdaptadorOpenRouter(
        ILectorMensajesSalientes lector)
    {
        return new MiniMaxOpenRouterAdaptador(
            new ConfiguracionMiniMaxOpenRouter(PromptAgentePrueba),
            lector);
    }

    private static OpenCodeAgenteAdaptador CrearAdaptadorOpenCode(
        ILectorMensajesSalientes lector)
    {
        return new OpenCodeAgenteAdaptador(
            new ConfiguracionIntencionOpenCode(
                PromptAgentePrueba,
                "mensajeria-contexto"),
            lector);
    }

    private sealed class EstrategiaLecturaEncuestaPrueba :
        IEstrategiaLecturaMensajeSaliente
    {
        public string TipoMensaje => "encuesta_prueba";

        public string DescripcionProtocolo =>
            "{\"tipoMensaje\":\"encuesta_prueba\",\"pregunta\":\"...\"}. "
            + "'pregunta' es obligatoria.";

        public ResultadoLecturaMensajeSaliente Leer(JsonElement mensaje)
        {
            return ResultadoLecturaMensajeSaliente.Valido(new MensajeSalienteContexto
            {
                TipoMensaje = TipoMensaje,
                Contenido = "encuesta",
                FechaMensaje = DateTime.Now
            });
        }
    }
}
