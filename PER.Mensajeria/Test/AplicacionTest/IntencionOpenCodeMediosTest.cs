using AplicacionTest.Infraestructura;
using PER.Mensajeria.Aplicacion.Contexto;
using PER.Mensajeria.Aplicacion.Contexto.IntencionOpenCode;
using PER.Mensajeria.Core.Constante;
using PER.Mensajeria.Entidad.DTO.IntencionOpenCode;

namespace AplicacionTest;

/// <summary>
/// Pruebas del formato de partes de OpenCode. El repositorio solo tenia partes
/// de texto; el formato <c>file</c> sigue el contrato indicado para el envio de
/// mensajes de OpenCode: type, mime, url (data URL) y filename.
/// </summary>
public class IntencionOpenCodeMediosTest
{
    [Fact]
    public void OpenCode_PartesFile()
    {
        byte[] contenido = [4, 5, 6, 7];
        ConfiguracionIntencionOpenCode configuracion = new("Prompt de prueba", "agente-prueba");
        configuracion.Capacidades.Imagen = true;
        OpenCodeAgenteAdaptador adaptador = new(
            configuracion,
            LectorMensajesSalientesPrueba.Crear());

        DTOOpenCodeMensajeSolicitud solicitud = adaptador.CrearSolicitudDecision(
            CrearSolicitud(contenido));

        Assert.Equal(2, solicitud.Partes.Count);
        Assert.Equal("text", solicitud.Partes[0].Tipo);
        Assert.NotNull(solicitud.Partes[0].Texto);
        Assert.Equal("file", solicitud.Partes[1].Tipo);
        Assert.Equal("image/png", solicitud.Partes[1].Mime);
        Assert.Equal(
            $"data:image/png;base64,{Convert.ToBase64String(contenido)}",
            solicitud.Partes[1].Url);
        Assert.Equal("foto.png", solicitud.Partes[1].NombreArchivo);
        Assert.Equal(string.Empty, solicitud.Partes[1].Texto);
    }

    [Fact]
    public void OpenCode_SinCapacidadImagen_NoDebeAdjuntarParteFile()
    {
        OpenCodeAgenteAdaptador adaptador = new(
            new ConfiguracionIntencionOpenCode("Prompt de prueba", "agente-prueba"),
            LectorMensajesSalientesPrueba.Crear());

        DTOOpenCodeMensajeSolicitud solicitud = adaptador.CrearSolicitudDecision(
            CrearSolicitud([1, 2, 3]));

        Assert.Single(solicitud.Partes);
        Assert.Equal("text", solicitud.Partes[0].Tipo);
    }

    private static SolicitudIntencionContexto CrearSolicitud(byte[] contenido)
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
                TipoMensaje = "imagen",
                FechaMensaje = new DateTime(2026, 11, 5, 10, 0, 0),
                MensajesEntrantes =
                [
                    new MensajeEntranteContexto
                    {
                        IDProcesamientoInternoMensaje = 1,
                        IDMensaje = 10,
                        TipoMensaje = "imagen",
                        FechaMensaje = new DateTime(2026, 11, 5, 10, 0, 0),
                        Archivos =
                        [
                            new ArchivoMensajeContexto
                            {
                                IDArchivoMensaje = 100,
                                NombreArchivo = "foto.png",
                                TipoContenido = "image/png",
                                TamanoBytes = contenido.LongLength,
                                UbicacionArchivo = "almacen/foto.png",
                                ProveedorAlmacenamiento = "disco",
                                EstadoPreparacion = EstadoPreparacionArchivoConstante.EnMemoria,
                                Contenido = contenido
                            }
                        ]
                    }
                ]
            },
            Iteracion = 1,
            MetadataEntradasContextoIA =
            [
                new MetadataEntradaContextoIA
                {
                    ID = 1,
                    IDMensaje = 10,
                    IDProcesamientoInternoMensaje = 1,
                    Orden = 1,
                    IDRolContextoIA = "user",
                    IDTipoEntradaContextoIA = "mensaje_entrada",
                    Contenido = "Mira la foto",
                    FechaEntrada = new DateTime(2026, 11, 5, 10, 0, 0)
                }
            ]
        };
    }
}
