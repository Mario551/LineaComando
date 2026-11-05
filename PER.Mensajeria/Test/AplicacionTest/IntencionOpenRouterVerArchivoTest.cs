using System.Net;
using System.Text.Json;
using AplicacionTest.Fakes;
using AplicacionTest.Infraestructura;
using PER.Mensajeria.Aplicacion.Archivos;
using PER.Mensajeria.Aplicacion.Contexto;
using PER.Mensajeria.Aplicacion.Contexto.IntencionOpenRouter;
using PER.Mensajeria.Core.Constante;
using PER.Mensajeria.Entidad.DTO.IntencionOpenRouter;

namespace AplicacionTest;

/// <summary>
/// Pruebas de la herramienta contexto_ver_archivo de OpenRouter: se ofrece solo
/// cuando el modelo admite medios y hay almacenamiento, se interpreta y el medio
/// vuelve a viajar en un mensaje user despues del mensaje tool.
/// </summary>
public class IntencionOpenRouterVerArchivoTest
{
    private const string PromptAgentePrueba = "Eres un agente de prueba.";
    private const string NombreHerramienta = "contexto_ver_archivo";

    [Theory]
    [InlineData(true, true, true)]
    [InlineData(true, false, false)]
    [InlineData(false, true, false)]
    public void OpenRouter_HerramientaVerArchivo_SoloConAlmacenamientoYCapacidad(
        bool hayAlmacenamiento,
        bool admiteMedios,
        bool esperada)
    {
        ConfiguracionMiMoOpenRouter configuracion = new(PromptAgentePrueba);
        configuracion.Capacidades.Imagen = admiteMedios;
        configuracion.Capacidades.Audio = admiteMedios;
        configuracion.Capacidades.Video = admiteMedios;
        MiMoOpenRouterAdaptador adaptador = new(
            configuracion,
            LectorMensajesSalientesPrueba.Crear(),
            almacenamientos: hayAlmacenamiento
                ? [new AlmacenamientoArchivosFalso()]
                : []);

        DTOOpenRouterSolicitudChat peticion = adaptador.CrearSolicitudDecision(
            CrearSolicitud());

        bool presente = peticion.Herramientas!.Any(
            herramienta => herramienta.Funcion.Nombre == NombreHerramienta);
        Assert.Equal(esperada, presente);
    }

    [Fact]
    public void OpenRouter_VerArchivo_DebeInterpretarse()
    {
        MiMoOpenRouterAdaptador adaptador = CrearAdaptador();

        ResultadoIntencionContexto resultado = adaptador.InterpretarDecision(
            CrearSolicitud(),
            CrearRespuestaTool(
                "call-ver-1",
                NombreHerramienta,
                "{\"idArchivo\":123}"));

        Assert.Equal(AccionContextoTipo.VerArchivo, resultado.TipoAccion);
        Assert.Equal(123, resultado.IDArchivo);
        Assert.Equal("call-ver-1", resultado.ToolCallID);
        Assert.Contains("idArchivo", resultado.ContenidoDecision);
    }

    [Fact]
    public void OpenRouter_HistorialConVerArchivo_DebeAdjuntarElMedio()
    {
        byte[] contenido = [1, 2, 3, 4, 5];
        MiMoOpenRouterAdaptador adaptador = CrearAdaptador();
        SolicitudIntencionContexto solicitud = CrearSolicitud();
        solicitud.MetadataEntradasContextoIA =
        [
            CrearEntrada(1, "user", "mensaje_entrada", "Mira el archivo"),
            new MetadataEntradaContextoIA
            {
                ID = 2,
                IDLineaConversacion = 4,
                IDMensaje = 10,
                IDProcesamientoInternoMensaje = 1,
                Orden = 2,
                IDRolContextoIA = "assistant",
                IDTipoEntradaContextoIA = "decision_ver_archivo",
                Contenido = "{\"accion\":\"ver_archivo\",\"idArchivo\":123}",
                ToolCallID = "call-ver-1",
                FechaEntrada = new DateTime(2026, 11, 5, 10, 2, 0)
            },
            new MetadataEntradaContextoIA
            {
                ID = 3,
                IDLineaConversacion = 4,
                IDMensaje = 10,
                IDProcesamientoInternoMensaje = 1,
                IDArchivoMensaje = 123,
                Orden = 3,
                IDRolContextoIA = "tool",
                IDTipoEntradaContextoIA = "resultado_ver_archivo",
                Contenido = "Archivo 123 (imagen png) adjunto.",
                ToolCallID = "call-ver-1",
                FechaEntrada = new DateTime(2026, 11, 5, 10, 3, 0),
                Archivo = new ArchivoMensajeContexto
                {
                    IDArchivoMensaje = 123,
                    NombreArchivo = "foto.png",
                    TipoContenido = "image/png",
                    TamanoBytes = contenido.LongLength,
                    UbicacionArchivo = "almacen/foto.png",
                    ProveedorAlmacenamiento = "disco",
                    EstadoPreparacion = EstadoPreparacionArchivoConstante.Preparado,
                    Contenido = contenido
                }
            }
        ];

        DTOOpenRouterSolicitudChat peticion = adaptador.CrearSolicitudDecision(solicitud);

        int posicionTool = peticion.Mensajes.FindIndex(mensaje => mensaje.Rol == "tool");
        Assert.True(posicionTool >= 0);
        DTOOpenRouterMensaje mensajeTool = peticion.Mensajes[posicionTool];
        Assert.Equal("call-ver-1", mensajeTool.IDLlamadaHerramienta);
        Assert.Contains("Archivo 123", mensajeTool.Contenido?.Texto);

        DTOOpenRouterMensaje mensajeUsuario = peticion.Mensajes[posicionTool + 1];
        Assert.Equal("user", mensajeUsuario.Rol);
        List<DTOOpenRouterParteContenido> partes = mensajeUsuario.Contenido!.Partes!;
        Assert.Equal("text", partes[0].Tipo);
        Assert.Equal("Archivo 123 solicitado con ver_archivo", partes[0].Texto);
        Assert.Equal("image_url", partes[1].Tipo);
        Assert.Equal(
            $"data:image/png;base64,{Convert.ToBase64String(contenido)}",
            partes[1].ImagenUrl!.Url);
    }

    [Fact]
    public void OpenRouter_HistorialConVerArchivoPersistido_NoDebeAdjuntarElMedio()
    {
        MiMoOpenRouterAdaptador adaptador = CrearAdaptador();
        SolicitudIntencionContexto solicitud = CrearSolicitud();
        solicitud.MetadataEntradasContextoIA =
        [
            CrearEntrada(1, "user", "mensaje_entrada", "Mira el archivo"),
            new MetadataEntradaContextoIA
            {
                ID = 2,
                IDLineaConversacion = 4,
                IDMensaje = 10,
                IDProcesamientoInternoMensaje = 1,
                Orden = 2,
                IDRolContextoIA = "assistant",
                IDTipoEntradaContextoIA = "decision_ver_archivo",
                Contenido = "{\"accion\":\"ver_archivo\",\"idArchivo\":123}",
                ToolCallID = "call-ver-1",
                FechaEntrada = new DateTime(2026, 11, 5, 10, 2, 0)
            },
            new MetadataEntradaContextoIA
            {
                ID = 3,
                IDLineaConversacion = 4,
                IDMensaje = 10,
                IDProcesamientoInternoMensaje = 1,
                IDArchivoMensaje = 123,
                Orden = 3,
                IDRolContextoIA = "tool",
                IDTipoEntradaContextoIA = "resultado_ver_archivo",
                Contenido = "Archivo 123 (imagen png) adjunto.",
                ToolCallID = "call-ver-1",
                FechaEntrada = new DateTime(2026, 11, 5, 10, 3, 0)
            }
        ];

        DTOOpenRouterSolicitudChat peticion = adaptador.CrearSolicitudDecision(solicitud);

        Assert.Single(peticion.Mensajes, mensaje => mensaje.Rol == "tool");
        Assert.Single(peticion.Mensajes, mensaje => mensaje.Rol == "user");
    }

    private static MiMoOpenRouterAdaptador CrearAdaptador()
    {
        return new MiMoOpenRouterAdaptador(
            new ConfiguracionMiMoOpenRouter(PromptAgentePrueba),
            LectorMensajesSalientesPrueba.Crear(),
            almacenamientos: [new AlmacenamientoArchivosFalso()]);
    }

    private static SolicitudIntencionContexto CrearSolicitud()
    {
        return new SolicitudIntencionContexto
        {
            Solicitud = new SolicitudContextoConversacion
            {
                IDProcesamientoInternoMensaje = 1,
                IDsProcesamientosInternosMensaje = [1],
                IDMensaje = 10,
                IDConversacion = 3,
                IDLineaConversacion = 4,
                IDCuentaCanal = 5,
                TipoMensaje = "texto",
                Contenido = "Mira el archivo",
                FechaMensaje = new DateTime(2026, 11, 5, 10, 0, 0)
            },
            Iteracion = 1,
            MetadataEntradasContextoIA =
            [
                CrearEntrada(1, "user", "mensaje_entrada", "Mira el archivo")
            ]
        };
    }

    private static MetadataEntradaContextoIA CrearEntrada(
        int orden,
        string rol,
        string tipo,
        string contenido)
    {
        return new MetadataEntradaContextoIA
        {
            ID = orden,
            IDLineaConversacion = 4,
            IDMensaje = 10,
            IDProcesamientoInternoMensaje = 1,
            Orden = orden,
            IDRolContextoIA = rol,
            IDTipoEntradaContextoIA = tipo,
            Contenido = contenido,
            FechaEntrada = new DateTime(2026, 11, 5, 10, orden, 0)
        };
    }

    private static ResultadoOpenRouterCliente CrearRespuestaTool(
        string id,
        string nombre,
        string argumentos)
    {
        DTOOpenRouterRespuestaChat respuesta = new()
        {
            Modelo = "xiaomi/mimo-v2.6-flash",
            Proveedor = "Xiaomi",
            Elecciones =
            [
                new DTOOpenRouterEleccion
                {
                    RazonFinalizacion = "tool_calls",
                    RazonFinalizacionNativa = "tool_calls",
                    Mensaje = new DTOOpenRouterMensaje
                    {
                        Rol = "assistant",
                        LlamadasHerramientas =
                        [
                            new DTOOpenRouterLlamadaHerramienta
                            {
                                ID = id,
                                Funcion = new DTOOpenRouterFuncion
                                {
                                    Nombre = nombre,
                                    Argumentos = argumentos
                                }
                            }
                        ]
                    }
                }
            ]
        };

        return ResultadoOpenRouterCliente.Exito(
            HttpStatusCode.OK,
            respuesta,
            "{\"request\":true}",
            JsonSerializer.Serialize(respuesta));
    }
}
