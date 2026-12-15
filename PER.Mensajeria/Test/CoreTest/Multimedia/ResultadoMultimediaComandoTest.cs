using System.Globalization;
using System.Reflection;
using PER.Mensajeria.Core.Comandos;
using PER.Mensajeria.Core.Multimedia;

namespace CoreTest.Multimedia;

public class ResultadoMultimediaComandoTest
{
    private static ElementoMultimedia CrearUnidad(
        string identificador,
        string mime,
        string clave,
        string proveedor = "s3")
    {
        return new ElementoMultimedia
        {
            Identificador = identificador,
            TipoContenido = TipoContenidoMultimedia.DesdeMime(mime),
            Referencia = new ReferenciaMultimedia
            {
                Proveedor = proveedor,
                Clave = clave
            }
        };
    }

    [Fact]
    public void ResultadoTextoComando_DebeImplementarInterfazYConservarTexto()
    {
        ResultadoTextoComando resultado = new("pedido #42");

        Assert.IsAssignableFrom<IResultadoComandoContexto>(resultado);
        Assert.Equal("pedido #42", resultado.Texto);

        ResultadoTextoComando resultadoNulo = new(null!);

        Assert.IsAssignableFrom<IResultadoComandoContexto>(resultadoNulo);
        Assert.Equal(string.Empty, resultadoNulo.Texto);
    }

    [Fact]
    public void DesdeElemento_DebeCrearResultadoConUnaUnidadEImplementarContrato()
    {
        ElementoMultimedia unidad1 = CrearUnidad("SKU-1", "image/jpeg", "p/1.jpg");
        DateTimeOffset vigenteHasta = DateTimeOffset.Parse("2026-12-31T23:59:59Z", CultureInfo.InvariantCulture);

        ResultadoMultimediaComando resultado = ResultadoMultimediaComando.DesdeElemento(
            unidad1,
            texto: "Foto",
            vigenteHasta: vigenteHasta);

        Assert.IsAssignableFrom<IResultadoComandoContexto>(resultado);
        Assert.Equal("Foto", resultado.Texto);
        Assert.Equal(vigenteHasta, resultado.VigenteHasta);

        ElementoMultimedia elemento = Assert.Single(resultado.Elementos);
        Assert.Same(unidad1, elemento);

        Exception? excepcion = Record.Exception(() => resultado.Validar());
        Assert.Null(excepcion);
    }

    [Fact]
    public void DesdeElementos_DebeCrearResultadoConListaEImplementarContrato()
    {
        ElementoMultimedia unidad1 = CrearUnidad("SKU-1", "image/jpeg", "p/1.jpg");
        ElementoMultimedia unidad2 = CrearUnidad("SKU-2", "application/pdf", "p/2.pdf");
        DateTimeOffset vigenteHasta = DateTimeOffset.Parse("2026-12-31T23:59:59Z", CultureInfo.InvariantCulture);

        ResultadoMultimediaComando resultado = ResultadoMultimediaComando.DesdeElementos(
            [unidad1, unidad2],
            texto: "Catálogo",
            vigenteHasta: vigenteHasta);

        Assert.IsAssignableFrom<IResultadoComandoContexto>(resultado);
        Assert.Equal("Catálogo", resultado.Texto);
        Assert.Equal(vigenteHasta, resultado.VigenteHasta);
        Assert.Equal(2, resultado.Elementos.Count);
        Assert.Equal("SKU-1", resultado.Elementos[0].Identificador);
        Assert.Equal("SKU-2", resultado.Elementos[1].Identificador);
        Assert.Same(unidad1, resultado.Elementos[0]);
        Assert.Same(unidad2, resultado.Elementos[1]);

        Exception? excepcion = Record.Exception(() => resultado.Validar());
        Assert.Null(excepcion);
    }

    [Fact]
    public void DesdeElemento_ElementoNulo_DebeLanzarArgumentNullException()
    {
        Assert.Throws<ArgumentNullException>(() => ResultadoMultimediaComando.DesdeElemento(null!));
    }

    [Fact]
    public void DesdeElementos_ListaNula_DebeLanzarArgumentNullException()
    {
        Assert.Throws<ArgumentNullException>(() => ResultadoMultimediaComando.DesdeElementos(null!));
    }

    [Fact]
    public void Validar_ConElementoNuloEnLista_DebeLanzarArgumentException()
    {
        ElementoMultimedia unidad1 = CrearUnidad("SKU-1", "image/jpeg", "p/1.jpg");
        ResultadoMultimediaComando resultado = ResultadoMultimediaComando.DesdeElementos([unidad1, null!]);

        Assert.Throws<ArgumentException>(() => resultado.Validar());
    }

    [Fact]
    public void Validar_ConIdentificadorDuplicado_DebeLanzarArgumentException()
    {
        ElementoMultimedia unidad1 = CrearUnidad("SKU-1", "image/jpeg", "p/1.jpg");
        ElementoMultimedia unidad1DuplicadaConMismoId = CrearUnidad("SKU-1", "application/pdf", "p/2.pdf");
        ResultadoMultimediaComando resultado = ResultadoMultimediaComando.DesdeElementos(
            [unidad1, unidad1DuplicadaConMismoId]);

        Assert.Throws<ArgumentException>(() => resultado.Validar());
    }

    [Fact]
    public void Forma2_TiposRespuestaYMensajeMultimedia_NoDebenExistirEnCore()
    {
        Assembly ensambladoCore = typeof(ResultadoMultimediaComando).Assembly;

        Assert.Null(ensambladoCore.GetType("PER.Mensajeria.Core.Multimedia.RespuestaMultimediaComando"));
        Assert.Null(ensambladoCore.GetType("PER.Mensajeria.Core.Multimedia.MensajeMultimediaComando"));
    }
}
