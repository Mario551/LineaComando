using System.Net;
using System.Text.Json;
using AplicacionTest.Fakes;
using AplicacionTest.Infraestructura;
using PER.Mensajeria.Aplicacion.Contexto;
using PER.Mensajeria.Aplicacion.Contexto.IntencionOpenCode;
using PER.Mensajeria.Core.Constante;
using PER.Mensajeria.Entidad.DTO.IntencionOpenCode;

namespace AplicacionTest;

/// <summary>
/// Pruebas de la accion ver_archivo del protocolo JSON de OpenCode.
/// </summary>
public class IntencionOpenCodeVerArchivoTest
{
    [Fact]
    public void OpenCode_VerArchivo_DebeInterpretarse()
    {
        OpenCodeAgenteAdaptador adaptador = CrearAdaptador();

        ResultadoIntencionContexto resultado = adaptador.InterpretarDecision(
            CrearSolicitud(),
            CrearRespuestaExitosa(
                "{\"accion\":\"ver_archivo\",\"idArchivo\":5}",
                "msg-ver-1"));

        Assert.Equal(AccionContextoTipo.VerArchivo, resultado.TipoAccion);
        Assert.Equal(5, resultado.IDArchivo);
        Assert.Equal("msg-ver-1", resultado.ToolCallID);
        Assert.Contains("idArchivo", resultado.ContenidoDecision);
    }

    [Fact]
    public void OpenCode_HistorialConVerArchivo_DebeAdjuntarParteFile()
    {
        byte[] contenido = [4, 5, 6, 7];
        OpenCodeAgenteAdaptador adaptador = CrearAdaptador();
        SolicitudIntencionContexto solicitud = CrearSolicitud();
        solicitud.MetadataEntradasContextoIA =
        [
            solicitud.MetadataEntradasContextoIA[0],
            new MetadataEntradaContextoIA
            {
                ID = 2,
                IDLineaConversacion = 4,
                IDMensaje = 10,
                IDProcesamientoInternoMensaje = 1,
                IDArchivoMensaje = 123,
                Orden = 2,
                IDRolContextoIA = "tool",
                IDTipoEntradaContextoIA = "resultado_ver_archivo",
                Contenido = "Archivo 123 (imagen png) adjunto.",
                ToolCallID = "msg-ver-1",
                FechaEntrada = new DateTime(2026, 11, 5, 10, 2, 0),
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

        DTOOpenCodeMensajeSolicitud peticion = adaptador.CrearSolicitudDecision(solicitud);

        DTOOpenCodeParteEntrada parte = Assert.Single(
            peticion.Partes,
            parteActual => parteActual.Tipo == "file");
        Assert.Equal("image/png", parte.Mime);
        Assert.Equal(
            $"data:image/png;base64,{Convert.ToBase64String(contenido)}",
            parte.Url);
        Assert.Equal("foto.png", parte.NombreArchivo);
    }

    private static OpenCodeAgenteAdaptador CrearAdaptador()
    {
        ConfiguracionIntencionOpenCode configuracion = new(
            "Prompt de prueba",
            "agente-prueba");
        configuracion.Capacidades.Imagen = true;
        return new OpenCodeAgenteAdaptador(
            configuracion,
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
                new MetadataEntradaContextoIA
                {
                    ID = 1,
                    IDLineaConversacion = 4,
                    IDMensaje = 10,
                    IDProcesamientoInternoMensaje = 1,
                    Orden = 1,
                    IDRolContextoIA = "user",
                    IDTipoEntradaContextoIA = "mensaje_entrada",
                    Contenido = "Mira el archivo",
                    FechaEntrada = new DateTime(2026, 11, 5, 10, 0, 0)
                }
            ]
        };
    }

    private static ResultadoOpenCodeCliente<DTOOpenCodeRespuestaMensaje> CrearRespuestaExitosa(
        string contenido,
        string idMensaje)
    {
        DTOOpenCodeRespuestaMensaje respuesta = new()
        {
            Informacion = new DTOOpenCodeMensajeAsistente
            {
                ID = idMensaje,
                IDSesion = "sesion-1",
                Rol = "assistant",
                IDProveedor = "openrouter",
                IDModelo = "minimax/minimax-m3",
                RazonFinalizacion = "stop"
            },
            Partes =
            [
                new DTOOpenCodeParte
                {
                    ID = "text-1",
                    Tipo = "text",
                    Texto = contenido
                }
            ]
        };

        return ResultadoOpenCodeCliente<DTOOpenCodeRespuestaMensaje>.Exito(
            HttpStatusCode.OK,
            respuesta,
            "{\"request\":true}",
            JsonSerializer.Serialize(respuesta));
    }
}
