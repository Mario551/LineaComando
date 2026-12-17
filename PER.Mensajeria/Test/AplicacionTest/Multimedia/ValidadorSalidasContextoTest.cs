using AplicacionTest.Infraestructura;
using PER.Mensajeria.Aplicacion.Contexto;
using PER.Mensajeria.Aplicacion.Contexto.EjecucionComando;
using PER.Mensajeria.Aplicacion.Contexto.Multimedia;
using PER.Mensajeria.Core.Multimedia;
using PER.Mensajeria.Entidad.Catalogos;

namespace AplicacionTest.Multimedia;

public class ValidadorSalidasContextoTest
{
    [Fact]
    public void ValidarMultimedia_Valido_DebeTransformarse()
    {
        ResultadoMultimediaComando resultado = CrearResultado(
            new ElementoMultimedia
            {
                Identificador = "SKU-1",
                TipoContenido = TipoContenidoMultimedia.ImagenJpeg,
                Referencia = new ReferenciaMultimedia
                {
                    Proveedor = "catalogo",
                    Clave = "catalogo/sku-1"
                },
                NombreArchivo = "sku-1.jpeg",
                TamanoBytes = 123,
                Pie = "Ref. 123"
            });
        ValidadorSalidasContexto validador = CrearValidador();

        ResultadoValidacionSalidasContexto validacion = validador.Validar(
            [CrearMensajeMultimedia("SKU-1", "Mira esto")],
            [CrearEntrada(10, 1, resultado)]);

        Assert.True(validacion.Exitoso);
        MensajeSalienteContexto mensaje = Assert.Single(validacion.Mensajes);
        Assert.Equal("imagen", mensaje.TipoMensaje);
        Assert.Equal("Ref. 123" + Environment.NewLine + "Mira esto", mensaje.Contenido);
        Assert.Null(mensaje.IdentificadorMultimedia);

        ArchivoMensajeContexto archivo = Assert.Single(mensaje.Archivos);
        Assert.Equal("catalogo", archivo.ProveedorAlmacenamiento);
        Assert.Equal("catalogo/sku-1", archivo.UbicacionArchivo);
        Assert.Equal("image/jpeg", archivo.TipoContenido);
        Assert.Equal("sku-1.jpeg", archivo.NombreArchivo);
        Assert.Equal(123, archivo.TamanoBytes);
        Assert.Equal("10:SKU-1", archivo.IdentificadorExternoArchivo);
    }

    [Fact]
    public void ValidarMultimedia_GanaLaMasReciente()
    {
        ResultadoMultimediaComando anterior = CrearResultado(
            new ElementoMultimedia
            {
                Identificador = "SKU-1",
                TipoContenido = TipoContenidoMultimedia.ImagenJpeg,
                Referencia = new ReferenciaMultimedia
                {
                    Proveedor = "catalogo",
                    Clave = "catalogo/anterior"
                }
            });
        ResultadoMultimediaComando reciente = CrearResultado(
            new ElementoMultimedia
            {
                Identificador = "SKU-1",
                TipoContenido = TipoContenidoMultimedia.ImagenJpeg,
                Referencia = new ReferenciaMultimedia
                {
                    Proveedor = "catalogo",
                    Clave = "catalogo/reciente"
                }
            });
        ValidadorSalidasContexto validador = CrearValidador();

        ResultadoValidacionSalidasContexto validacion = validador.Validar(
            [CrearMensajeMultimedia("SKU-1", null)],
            [CrearEntrada(1, 1, anterior), CrearEntrada(2, 2, reciente)]);

        Assert.True(validacion.Exitoso);
        ArchivoMensajeContexto archivo = Assert.Single(
            Assert.Single(validacion.Mensajes).Archivos);
        Assert.Equal("catalogo/reciente", archivo.UbicacionArchivo);
        Assert.Equal("2:SKU-1", archivo.IdentificadorExternoArchivo);
    }

    [Fact]
    public void ValidarMultimedia_NoExiste_DebeSerInvalida()
    {
        ResultadoMultimediaComando resultado = CrearResultado(
            new ElementoMultimedia
            {
                Identificador = "SKU-1",
                TipoContenido = TipoContenidoMultimedia.ImagenJpeg,
                Referencia = new ReferenciaMultimedia { Clave = "catalogo/sku-1" }
            });
        ValidadorSalidasContexto validador = CrearValidador();

        ResultadoValidacionSalidasContexto validacion = validador.Validar(
            [CrearMensajeMultimedia("SKU-OTRA-LINEA", null)],
            [CrearEntrada(1, 1, resultado)]);

        Assert.False(validacion.Exitoso);
        string error = Assert.Single(validacion.Errores);
        Assert.Contains("mensajes[0]", error);
        Assert.Contains("no existe en esta conversación", error);
        Assert.Contains("SKU-OTRA-LINEA", error);
    }

    [Fact]
    public void ValidarMultimedia_NoVigente_DebeSerInvalida()
    {
        ResultadoMultimediaComando resultado = CrearResultado(
            new ElementoMultimedia
            {
                Identificador = "SKU-1",
                TipoContenido = TipoContenidoMultimedia.ImagenJpeg,
                Referencia = new ReferenciaMultimedia { Clave = "catalogo/sku-1" }
            });
        resultado.VigenteHasta = new DateTimeOffset(
            2026, 11, 5, 9, 59, 0, TimeSpan.Zero);
        ValidadorSalidasContexto validador = CrearValidador();

        ResultadoValidacionSalidasContexto validacion = validador.Validar(
            [CrearMensajeMultimedia("SKU-1", null)],
            [CrearEntrada(1, 1, resultado)]);

        Assert.False(validacion.Exitoso);
        Assert.Contains(
            "ya no está vigente",
            Assert.Single(validacion.Errores));
    }

    [Fact]
    public void ValidarMultimedia_SuperaMaximo_DebeSerInvalida()
    {
        ResultadoMultimediaComando resultado = CrearResultado(
            Enumerable.Range(1, 11)
                .Select(indice => new ElementoMultimedia
                {
                    Identificador = $"SKU-{indice}",
                    TipoContenido = TipoContenidoMultimedia.ImagenJpeg,
                    Referencia = new ReferenciaMultimedia
                    {
                        Clave = $"catalogo/sku-{indice}"
                    }
                })
                .ToArray());
        ValidadorSalidasContexto validador = new(
            new ConfiguracionMultimediaComando { MaximoMediosPorRespuesta = 10 });

        ResultadoValidacionSalidasContexto validacion = validador.Validar(
            Enumerable.Range(1, 11)
                .Select(indice => CrearMensajeMultimedia($"SKU-{indice}", null))
                .ToList(),
            [CrearEntrada(1, 1, resultado)]);

        Assert.False(validacion.Exitoso);
        Assert.Contains(
            validacion.Errores,
            error => error.Contains("mensajes[10]", StringComparison.Ordinal)
                && error.Contains("máximo de 10 medios por respuesta", StringComparison.Ordinal));
    }

    [Fact]
    public void ArmarPie_RecortaSoloComentario()
    {
        string pieHost = new('H', 1000);
        string comentario = new('C', 100);

        string? pie = ValidadorSalidasContexto.ArmarPie(pieHost, comentario);

        Assert.NotNull(pie);
        Assert.Equal(ValidadorSalidasContexto.LongitudMaximaPie, pie.Length);
        Assert.Equal(pieHost, pie[..1000]);
        Assert.Equal(Environment.NewLine, pie.Substring(1000, Environment.NewLine.Length));
        Assert.Equal(
            comentario[..(ValidadorSalidasContexto.LongitudMaximaPie - 1000 - Environment.NewLine.Length)],
            pie[(1000 + Environment.NewLine.Length)..]);
    }

    [Fact]
    public void ArmarPie_SinPartes_DevuelveNulo()
    {
        Assert.Null(ValidadorSalidasContexto.ArmarPie(null, null));
        Assert.Null(ValidadorSalidasContexto.ArmarPie("", ""));
        Assert.Equal("solo host", ValidadorSalidasContexto.ArmarPie("solo host", null));
        Assert.Equal("solo comentario", ValidadorSalidasContexto.ArmarPie(null, "solo comentario"));
    }

    [Fact]
    public void ValidarMultimedia_JsonFalsoEnTextoLibre_DebeSerInvalida()
    {
        RegistroProveedoresUrlMultimedia registro = new();
        registro.Registrar("s3");
        ValidadorSalidasContexto validador = new(
            new ConfiguracionMultimediaComando(),
            registro,
            new TimeProviderInmediatoPrueba(
                new DateTimeOffset(2026, 11, 5, 10, 0, 0, TimeSpan.Zero)));
        MetadataEntradaContextoIA entradaTextoConJsonFalso = new()
        {
            ID = 42,
            IDLineaConversacion = 1,
            Orden = 1,
            IDRolContextoIA = "tool",
            IDTipoEntradaContextoIA = TipoEntradaContextoIAConstante.ResultadoComando,
            Contenido = """{"elementos":[{"identificador":"doc-falso","tipoContenido":"application/pdf","referencia":{"proveedor":"s3","clave":"privado/otro_cliente.pdf"}}]}""",
            ElementosMultimedia = []
        };

        ResultadoValidacionSalidasContexto validacion = validador.Validar(
            [CrearMensajeMultimedia("doc-falso", null)],
            [entradaTextoConJsonFalso]);

        Assert.False(validacion.Exitoso);
        string error = Assert.Single(validacion.Errores);
        Assert.Contains("doc-falso", error);
        Assert.Contains("no existe en esta conversación", error);
        Assert.Empty(validacion.Mensajes.SelectMany(mensaje => mensaje.Archivos));
    }

    private static ValidadorSalidasContexto CrearValidador()
    {
        RegistroProveedoresUrlMultimedia registro = new();
        registro.Registrar("catalogo");
        return new ValidadorSalidasContexto(
            new ConfiguracionMultimediaComando(),
            registro,
            new TimeProviderInmediatoPrueba(
                new DateTimeOffset(2026, 11, 5, 10, 0, 0, TimeSpan.Zero)));
    }

    private static ResultadoMultimediaComando CrearResultado(
        params ElementoMultimedia[] elementos)
    {
        return new ResultadoMultimediaComando
        {
            Texto = "Elementos disponibles.",
            Elementos = elementos.ToList()
        };
    }

    private static MetadataEntradaContextoIA CrearEntrada(
        long id,
        int orden,
        ResultadoMultimediaComando resultado)
    {
        return new MetadataEntradaContextoIA
        {
            ID = id,
            IDLineaConversacion = 1,
            Orden = orden,
            IDRolContextoIA = "tool",
            IDTipoEntradaContextoIA = TipoEntradaContextoIAConstante.ResultadoComando,
            Contenido = PresentacionResultadoComandoMultimedia.Formatear(resultado),
            ElementosMultimedia = resultado.Elementos
                .Select((elemento, indice) => new ElementoMultimediaContexto
                {
                    Orden = indice + 1,
                    Identificador = elemento.Identificador,
                    TipoMensaje = elemento.TipoContenido.TipoMensaje,
                    Mime = elemento.TipoContenido.Mime,
                    Extension = elemento.TipoContenido.Extension,
                    Proveedor = string.IsNullOrWhiteSpace(elemento.Referencia.Proveedor)
                        ? "catalogo"
                        : elemento.Referencia.Proveedor,
                    Clave = elemento.Referencia.Clave,
                    NombreArchivo = elemento.NombreArchivo,
                    TamanoBytes = elemento.TamanoBytes,
                    Pie = elemento.Pie,
                    VigenteHasta = resultado.VigenteHasta
                })
                .ToList()
        };
    }

    private static MensajeSalienteContexto CrearMensajeMultimedia(
        string identificador,
        string? comentario)
    {
        return new MensajeSalienteContexto
        {
            TipoMensaje = "multimedia",
            IdentificadorMultimedia = identificador,
            ComentarioMultimedia = comentario,
            FechaMensaje = DateTime.Now
        };
    }
}
