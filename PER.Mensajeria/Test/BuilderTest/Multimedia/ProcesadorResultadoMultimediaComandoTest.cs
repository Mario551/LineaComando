using PER.Mensajeria.Builder.Multimedia;
using PER.Mensajeria.Core.Multimedia;

namespace BuilderTest.Multimedia;

public class ProcesadorResultadoMultimediaComandoTest
{
    private readonly ProcesadorResultadoMultimediaComando procesador = new();

    [Theory]
    [InlineData(FormaResultadoMultimedia.Texto)]
    [InlineData(FormaResultadoMultimedia.Resultado)]
    [InlineData(FormaResultadoMultimedia.Respuesta)]
    public async Task ProcesadorMultimedia_IdaYVuelta(FormaResultadoMultimedia forma)
    {
        object salida = forma switch
        {
            FormaResultadoMultimedia.Texto => "Catálogo disponible.",
            FormaResultadoMultimedia.Resultado => CrearResultado(),
            FormaResultadoMultimedia.Respuesta => CrearRespuesta(),
            _ => throw new ArgumentOutOfRangeException(nameof(forma))
        };

        string? contenido = await procesador.SerializarAsync(salida);
        object? recuperado = await procesador.DeserializarAsync(contenido);

        switch (forma)
        {
            case FormaResultadoMultimedia.Texto:
                Assert.Equal(salida, Assert.IsType<string>(recuperado));
                break;

            case FormaResultadoMultimedia.Resultado:
                AssertResultadoIgual(
                    Assert.IsType<ResultadoMultimediaComando>(salida),
                    Assert.IsType<ResultadoMultimediaComando>(recuperado));
                break;

            case FormaResultadoMultimedia.Respuesta:
                AssertRespuestaIgual(
                    Assert.IsType<RespuestaMultimediaComando>(salida),
                    Assert.IsType<RespuestaMultimediaComando>(recuperado));
                break;
        }
    }

    [Fact]
    public async Task ProcesadorMultimedia_SobreTieneClaseEsquemaYTiposPorMime()
    {
        string? contenido = await procesador.SerializarAsync(CrearResultado());

        using System.Text.Json.JsonDocument documento =
            System.Text.Json.JsonDocument.Parse(contenido!);
        System.Text.Json.JsonElement raiz = documento.RootElement;

        Assert.Equal("resultado", raiz.GetProperty("clase").GetString());
        Assert.Equal(1, raiz.GetProperty("esquema").GetInt32());
        Assert.Equal(
            TipoContenidoMultimedia.ImagenJpeg.Mime,
            raiz.GetProperty("datos")
                .GetProperty("elementos")[0]
                .GetProperty("tipoContenido")
                .GetString());
    }

    [Theory]
    [InlineData("""{"clase":"otra","esquema":1,"datos":{}}""", "clase")]
    [InlineData("""{"clase":"texto","esquema":2,"datos":"hola"}""", "esquema")]
    public async Task ProcesadorMultimedia_SobreDesconocido_DebeLanzar(
        string contenido,
        string fragmentoEsperado)
    {
        InvalidOperationException excepcion = await Assert.ThrowsAsync<InvalidOperationException>(
            () => procesador.DeserializarAsync(contenido));

        Assert.Contains(fragmentoEsperado, excepcion.Message);
    }

    [Fact]
    public async Task ProcesadorMultimedia_SobreSinDatosDeTexto_DebeLanzar()
    {
        const string contenido = """{"clase":"texto","esquema":1,"datos":{}}""";

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => procesador.DeserializarAsync(contenido));
    }

    private static ResultadoMultimediaComando CrearResultado()
    {
        return new ResultadoMultimediaComando
        {
            Texto = "Elige una imagen del catálogo.",
            VigenteHasta = new DateTimeOffset(2026, 12, 31, 23, 59, 0, TimeSpan.FromHours(-5)),
            Elementos =
            [
                new ElementoMultimedia
                {
                    Identificador = "foto-001",
                    TipoContenido = TipoContenidoMultimedia.ImagenJpeg,
                    Referencia = new ReferenciaMultimedia
                    {
                        Proveedor = "almacen",
                        Clave = "catalogo/2026/foto-001"
                    },
                    NombreArchivo = "foto-001.jpg",
                    TamanoBytes = 12345,
                    Descripcion = "Foto del producto principal.",
                    Pie = "Foto de referencia"
                },
                new ElementoMultimedia
                {
                    Identificador = "catalogo-2026",
                    TipoContenido = TipoContenidoMultimedia.DocumentoPdf,
                    Referencia = new ReferenciaMultimedia
                    {
                        Clave = "catalogo/2026/catalogo.pdf"
                    },
                    NombreArchivo = "catalogo.pdf",
                    TamanoBytes = 987654,
                    Descripcion = "Catálogo completo en PDF."
                }
            ]
        };
    }

    private static RespuestaMultimediaComando CrearRespuesta()
    {
        return new RespuestaMultimediaComando
        {
            ResumenParaIA = "Se enviaron el catálogo y una foto del producto.",
            Mensajes =
            [
                new MensajeMultimediaComando
                {
                    Texto = "Aquí tienes el catálogo."
                },
                new MensajeMultimediaComando
                {
                    Elemento = new ElementoMultimedia
                    {
                        Identificador = "catalogo-2026",
                        TipoContenido = TipoContenidoMultimedia.DocumentoPdf,
                        Referencia = new ReferenciaMultimedia
                        {
                            Proveedor = "almacen",
                            Clave = "catalogo/2026/catalogo.pdf"
                        },
                        NombreArchivo = "catalogo.pdf",
                        TamanoBytes = 987654,
                        Descripcion = "Catálogo completo en PDF.",
                        Pie = "Catálogo vigente"
                    }
                }
            ]
        };
    }

    private static void AssertResultadoIgual(
        ResultadoMultimediaComando esperado,
        ResultadoMultimediaComando actual)
    {
        Assert.Equal(esperado.Texto, actual.Texto);
        Assert.Equal(esperado.VigenteHasta, actual.VigenteHasta);
        Assert.Equal(esperado.Elementos.Count, actual.Elementos.Count);

        for (int indice = 0; indice < esperado.Elementos.Count; indice++)
        {
            AssertElementoIgual(esperado.Elementos[indice], actual.Elementos[indice]);
        }
    }

    private static void AssertRespuestaIgual(
        RespuestaMultimediaComando esperado,
        RespuestaMultimediaComando actual)
    {
        Assert.Equal(esperado.ResumenParaIA, actual.ResumenParaIA);
        Assert.Equal(esperado.Mensajes.Count, actual.Mensajes.Count);

        for (int indice = 0; indice < esperado.Mensajes.Count; indice++)
        {
            Assert.Equal(esperado.Mensajes[indice].Texto, actual.Mensajes[indice].Texto);

            if (esperado.Mensajes[indice].Elemento is null)
            {
                Assert.Null(actual.Mensajes[indice].Elemento);
                continue;
            }

            AssertElementoIgual(
                esperado.Mensajes[indice].Elemento!,
                Assert.IsType<ElementoMultimedia>(actual.Mensajes[indice].Elemento));
        }
    }

    private static void AssertElementoIgual(ElementoMultimedia esperado, ElementoMultimedia actual)
    {
        Assert.Equal(esperado.Identificador, actual.Identificador);
        Assert.Equal(esperado.TipoContenido, actual.TipoContenido);
        Assert.Equal(esperado.Referencia.Proveedor, actual.Referencia.Proveedor);
        Assert.Equal(esperado.Referencia.Clave, actual.Referencia.Clave);
        Assert.Equal(esperado.NombreArchivo, actual.NombreArchivo);
        Assert.Equal(esperado.TamanoBytes, actual.TamanoBytes);
        Assert.Equal(esperado.Descripcion, actual.Descripcion);
        Assert.Equal(esperado.Pie, actual.Pie);
    }

    public enum FormaResultadoMultimedia
    {
        Texto,
        Resultado,
        Respuesta
    }
}
