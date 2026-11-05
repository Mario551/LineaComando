using System.Text.Json;
using PER.Mensajeria.Aplicacion.Contexto;
using PER.Mensajeria.Aplicacion.Contexto.Multimedia;
using PER.Mensajeria.Aplicacion.Contexto.Salida;
using PER.Mensajeria.Aplicacion.Contexto.Salida.Estrategias;
using PER.Mensajeria.Core.Multimedia;

namespace AplicacionTest.Multimedia;

public class PresentacionMultimediaTest
{
    [Fact]
    public void PresentacionCompacta_SinReferencias()
    {
        ResultadoMultimediaComando resultado = new()
        {
            Texto = "Estos son los elementos disponibles.",
            VigenteHasta = new DateTimeOffset(2026, 11, 6, 12, 0, 0, TimeSpan.Zero),
            Elementos =
            [
                new ElementoMultimedia
                {
                    Identificador = "SKU-123-frontal",
                    TipoContenido = TipoContenidoMultimedia.ImagenJpeg,
                    Referencia = new ReferenciaMultimedia
                    {
                        Proveedor = "catalogo",
                        Clave = "catalogo/sku-123/frontal"
                    },
                    Descripcion = "Gafas negras de sol",
                    Pie = "Ref. 123"
                }
            ]
        };

        string compacto = PresentacionResultadoComandoMultimedia.Compactar(
            JsonSerializer.Serialize(resultado));

        Assert.Contains("Estos son los elementos disponibles.", compacto);
        Assert.Contains(
            "[SKU-123-frontal] imagen (jpeg) · Gafas negras de sol · Pie: «Ref. 123»",
            compacto);
        Assert.Contains("Vigente hasta:", compacto);
        Assert.DoesNotContain("catalogo", compacto);
        Assert.DoesNotContain("clave", compacto);
        Assert.DoesNotContain("http", compacto);
        Assert.DoesNotContain("referencia", compacto);
    }

    [Fact]
    public void PresentacionCompacta_TextoPlanoYForma2_SinCambios()
    {
        Assert.Equal(
            "pedido encontrado",
            PresentacionResultadoComandoMultimedia.Compactar("pedido encontrado"));

        RespuestaMultimediaComando respuesta = new()
        {
            ResumenParaIA = "Se enviaron dos mensajes."
        };
        string json = JsonSerializer.Serialize(respuesta);

        Assert.Equal(json, PresentacionResultadoComandoMultimedia.Compactar(json));
    }

    [Fact]
    public void LeerMultimedia_Forma()
    {
        EstrategiaLecturaMultimediaMensajeSaliente estrategia = new();

        using JsonDocument valido = JsonDocument.Parse(
            """{"tipoMensaje":"multimedia","idMultimedia":"SKU-123-frontal","contenido":"comentario"}""");
        ResultadoLecturaMensajeSaliente lecturaValida = estrategia.Leer(valido.RootElement);
        Assert.True(lecturaValida.Exitoso);
        Assert.Equal("multimedia", lecturaValida.Mensaje!.TipoMensaje);
        Assert.Equal("SKU-123-frontal", lecturaValida.Mensaje.IdentificadorMultimedia);
        Assert.Equal("comentario", lecturaValida.Mensaje.Contenido);

        using JsonDocument sinIdentificador = JsonDocument.Parse(
            """{"tipoMensaje":"multimedia","contenido":"comentario"}""");
        ResultadoLecturaMensajeSaliente lecturaSinIdentificador =
            estrategia.Leer(sinIdentificador.RootElement);
        Assert.False(lecturaSinIdentificador.Exitoso);
        Assert.Contains("idMultimedia", string.Join(" ", lecturaSinIdentificador.Errores));

        string comentarioLargo = new('x', EstrategiaLecturaMultimediaMensajeSaliente.LongitudMaximaComentario + 1);
        using JsonDocument comentarioExcesivo = JsonDocument.Parse(
            JsonSerializer.Serialize(new
            {
                tipoMensaje = "multimedia",
                idMultimedia = "SKU-1",
                contenido = comentarioLargo
            }));
        ResultadoLecturaMensajeSaliente lecturaComentarioExcesivo =
            estrategia.Leer(comentarioExcesivo.RootElement);
        Assert.False(lecturaComentarioExcesivo.Exitoso);
        Assert.Contains("1024", string.Join(" ", lecturaComentarioExcesivo.Errores));
    }

    [Fact]
    public void PromptSistema_Multimedia_SoloConProveedor()
    {
        LectorMensajesSalientes conMultimedia = new(
        [
            new EstrategiaLecturaTextoMensajeSaliente(),
            new EstrategiaLecturaMultimediaMensajeSaliente()
        ]);
        LectorMensajesSalientes sinMultimedia = new(
        [
            new EstrategiaLecturaTextoMensajeSaliente()
        ]);

        string promptCon = GeneradorProtocoloTiposMensajeSalida.Crear(conMultimedia);
        string promptSin = GeneradorProtocoloTiposMensajeSalida.Crear(sinMultimedia);

        Assert.Contains("multimedia", promptCon);
        Assert.DoesNotContain("multimedia", promptSin);
        Assert.Contains("multimedia", conMultimedia.TiposDisponibles);
        Assert.DoesNotContain("multimedia", sinMultimedia.TiposDisponibles);
    }
}
