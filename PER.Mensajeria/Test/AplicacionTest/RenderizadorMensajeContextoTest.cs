using AplicacionTest.Infraestructura;
using PER.Mensajeria.Aplicacion.Contexto;
using PER.Mensajeria.Aplicacion.Contexto.Renderizado;
using PER.Mensajeria.Core.Constante;
using PER.Mensajeria.Entidad.DTO;

namespace AplicacionTest;

public class RenderizadorMensajeContextoTest
{
    [Theory]
    [InlineData(TipoMensajeConstante.Texto)]
    [InlineData(TipoMensajeConstante.Ubicacion)]
    [InlineData(TipoMensajeConstante.Imagen)]
    [InlineData(TipoMensajeConstante.Video)]
    [InlineData(TipoMensajeConstante.Audio)]
    [InlineData(TipoMensajeConstante.Documento)]
    [InlineData(TipoMensajeConstante.Sticker)]
    [InlineData(TipoMensajeConstante.Contacto)]
    [InlineData(TipoMensajeConstante.Reaccion)]
    [InlineData(TipoMensajeConstante.RespuestaInteractiva)]
    [InlineData(TipoMensajeConstante.Formulario)]
    [InlineData(TipoMensajeConstante.Pedido)]
    [InlineData(TipoMensajeConstante.ConfirmacionPago)]
    [InlineData(TipoMensajeConstante.PermisoLlamada)]
    [InlineData(TipoMensajeConstante.Autenticacion)]
    [InlineData(TipoMensajeConstante.NoSoportado)]
    public void Renderizar_PorTipo_DebeProducirTextoEsperado(string tipo)
    {
        (MensajeEntranteContexto mensaje, string esperado) = CrearCaso(tipo);

        string? texto = RenderizadorMensajeContextoPrueba.Crear().Renderizar(mensaje);

        Assert.Equal(esperado, texto);
    }

    [Theory]
    [InlineData(
        TipoMensajeConstante.Imagen,
        "mi recibo",
        123L,
        "image/jpeg",
        "recibo.jpg",
        "[imagen jpeg · archivo 123] Pie: «mi recibo»")]
    [InlineData(
        TipoMensajeConstante.Imagen,
        null,
        123L,
        "image/jpeg",
        "recibo.jpg",
        "[imagen jpeg · archivo 123]")]
    [InlineData(
        TipoMensajeConstante.Audio,
        null,
        124L,
        "audio/ogg",
        "nota.ogg",
        "[audio ogg · archivo 124]")]
    [InlineData(
        TipoMensajeConstante.Video,
        null,
        125L,
        "video/mp4",
        "clip.mp4",
        "[vídeo mp4 · archivo 125]")]
    [InlineData(
        TipoMensajeConstante.Documento,
        null,
        126L,
        "application/pdf",
        "factura.pdf",
        "[documento «factura.pdf» (pdf) · archivo 126]")]
    public void Renderizar_Medios(
        string tipo,
        string? contenido,
        long idArchivo,
        string tipoContenido,
        string nombreArchivo,
        string esperado)
    {
        MensajeEntranteContexto mensaje = new()
        {
            TipoMensaje = tipo,
            Contenido = contenido,
            Archivos = [CrearArchivo(idArchivo, nombreArchivo, tipoContenido)]
        };

        string? texto = RenderizadorMensajeContextoPrueba.Crear().Renderizar(mensaje);

        Assert.Equal(esperado, texto);
    }

    [Fact]
    public void Renderizar_DocumentoNoAdmitido_DebeIndicarlo()
    {
        MensajeEntranteContexto mensaje = new()
        {
            TipoMensaje = TipoMensajeConstante.Documento,
            Archivos = [CrearArchivo(126, "factura.pdf", "application/pdf")]
        };

        string? texto = RenderizadorMensajeContextoPrueba.Crear(new CapacidadesModeloIA
        {
            Imagen = true,
            Audio = true,
            Video = true,
            Documento = false
        }).Renderizar(mensaje);

        Assert.Equal(
            "[documento «factura.pdf» (pdf) · archivo 126] (no disponible para la IA)",
            texto);
    }

    [Fact]
    public void Renderizar_ImagenFallida_DebeIndicarNoDisponible()
    {
        ArchivoMensajeContexto archivo = CrearArchivo(123, "recibo.jpg", "image/jpeg");
        archivo.EstadoPreparacion = EstadoPreparacionArchivoConstante.Fallido;
        archivo.Contenido = null;
        MensajeEntranteContexto mensaje = new()
        {
            TipoMensaje = TipoMensajeConstante.Imagen,
            Contenido = "mi recibo",
            Archivos = [archivo]
        };

        string? texto = RenderizadorMensajeContextoPrueba.Crear().Renderizar(mensaje);

        Assert.Equal("[imagen no disponible] Pie: «mi recibo»", texto);
    }

    [Fact]
    public void Renderizar_VariosArchivos_DebeListarlosEnOrden()
    {
        MensajeEntranteContexto mensaje = new()
        {
            TipoMensaje = TipoMensajeConstante.Imagen,
            Archivos =
            [
                CrearArchivo(1, "primera.png", "image/png"),
                CrearArchivo(2, "segunda.jpg", "image/jpeg")
            ]
        };

        string? texto = RenderizadorMensajeContextoPrueba.Crear().Renderizar(mensaje);

        Assert.Equal("[imagen png · archivo 1] [imagen jpeg · archivo 2]", texto);
    }

    [Fact]
    public void Renderizar_Autenticacion_NoDebeIncluirHash()
    {
        MensajeEntranteContexto mensaje = new()
        {
            TipoMensaje = TipoMensajeConstante.Autenticacion,
            Autenticacion = new DTOAutenticacionMensaje
            {
                Estado = "success",
                HashPasskey = "hash-secreto-no-visible"
            }
        };

        string? texto = RenderizadorMensajeContextoPrueba.Crear().Renderizar(mensaje);

        Assert.Equal("Completó la autenticación (estado: success)", texto);
        Assert.DoesNotContain("hash-secreto-no-visible", texto);
    }

    [Fact]
    public void Renderizar_ConMensajeCitado_DebeAnteponerEnRespuestaA()
    {
        MensajeEntranteContexto mensaje = new()
        {
            TipoMensaje = TipoMensajeConstante.Texto,
            Contenido = "Claro que sí",
            IDMensajeReferido = 10,
            MensajeReferido = new MensajeReferidoContexto
            {
                IDMensaje = 10,
                TipoMensaje = TipoMensajeConstante.Texto,
                Contenido = "¿Tienes el pedido?",
                Direccion = DireccionMensajeConstante.Entrada
            }
        };

        string? texto = RenderizadorMensajeContextoPrueba.Crear().Renderizar(mensaje);

        Assert.Equal("En respuesta a: «¿Tienes el pedido?» — Claro que sí", texto);
    }

    [Fact]
    public void Renderizar_CitaLarga_DebeRecortarse()
    {
        string contenidoCitado = new('a', 500);
        MensajeEntranteContexto mensaje = new()
        {
            TipoMensaje = TipoMensajeConstante.Texto,
            Contenido = "respuesta",
            IDMensajeReferido = 10,
            MensajeReferido = new MensajeReferidoContexto
            {
                IDMensaje = 10,
                TipoMensaje = TipoMensajeConstante.Texto,
                Contenido = contenidoCitado,
                Direccion = DireccionMensajeConstante.Entrada
            }
        };

        string? texto = RenderizadorMensajeContextoPrueba.Crear().Renderizar(mensaje);

        Assert.Equal(
            $"En respuesta a: «{new string('a', 200)}…» — respuesta",
            texto);
    }

    [Fact]
    public void Renderizar_CitaDesconocida_NoDebeAnteponerCita()
    {
        MensajeEntranteContexto mensaje = new()
        {
            TipoMensaje = TipoMensajeConstante.Texto,
            Contenido = "respuesta",
            IdentificadorExternoMensajeReferido = "externo-desconocido",
            MensajeReferido = null
        };

        string? texto = RenderizadorMensajeContextoPrueba.Crear().Renderizar(mensaje);

        Assert.Equal("respuesta", texto);
    }

    [Fact]
    public void Renderizador_TipoSinEstrategia_DebeUsarContenido()
    {
        MensajeEntranteContexto mensaje = new()
        {
            TipoMensaje = "tipo_inventado",
            Contenido = "contenido tal cual"
        };

        string? texto = RenderizadorMensajeContextoPrueba.Crear().Renderizar(mensaje);

        Assert.Equal("contenido tal cual", texto);
    }

    [Fact]
    public void Renderizador_TipoDuplicado_DebeLanzarAlConstruir()
    {
        InvalidOperationException excepcion = Assert.Throws<InvalidOperationException>(
            () => new RenderizadorMensajeContexto(
            [
                new EstrategiaDuplicadaA(),
                new EstrategiaDuplicadaB()
            ]));

        Assert.Contains(nameof(EstrategiaDuplicadaA), excepcion.Message);
        Assert.Contains(nameof(EstrategiaDuplicadaB), excepcion.Message);
    }

    private static (MensajeEntranteContexto Mensaje, string Esperado) CrearCaso(string tipo)
    {
        return tipo switch
        {
            TipoMensajeConstante.Texto => (
                new MensajeEntranteContexto
                {
                    TipoMensaje = tipo,
                    Contenido = "Hola, necesito ayuda"
                },
                "Hola, necesito ayuda"),
            TipoMensajeConstante.Ubicacion => (
                new MensajeEntranteContexto
                {
                    TipoMensaje = tipo,
                    Contenido = "Latitud 4.6, longitud -74.1"
                },
                "Latitud 4.6, longitud -74.1"),
            TipoMensajeConstante.Imagen => (
                new MensajeEntranteContexto
                {
                    TipoMensaje = tipo,
                    Contenido = "mi recibo",
                    Archivos = [CrearArchivo(123, "recibo.jpg", "image/jpeg")]
                },
                "[imagen jpeg · archivo 123] Pie: «mi recibo»"),
            TipoMensajeConstante.Video => (
                new MensajeEntranteContexto
                {
                    TipoMensaje = tipo,
                    Archivos = [CrearArchivo(125, "clip.mp4", "video/mp4")]
                },
                "[vídeo mp4 · archivo 125]"),
            TipoMensajeConstante.Audio => (
                new MensajeEntranteContexto
                {
                    TipoMensaje = tipo,
                    Archivos = [CrearArchivo(124, "nota.ogg", "audio/ogg")]
                },
                "[audio ogg · archivo 124]"),
            TipoMensajeConstante.Documento => (
                new MensajeEntranteContexto
                {
                    TipoMensaje = tipo,
                    Archivos = [CrearArchivo(126, "factura.pdf", "application/pdf")]
                },
                "[documento «factura.pdf» (pdf) · archivo 126]"),
            TipoMensajeConstante.Sticker => (
                new MensajeEntranteContexto { TipoMensaje = tipo },
                "[Sticker]"),
            TipoMensajeConstante.Contacto => (
                new MensajeEntranteContexto
                {
                    TipoMensaje = tipo,
                    Contactos =
                    [
                        new DTOContactoMensaje
                        {
                            Orden = 1,
                            NombreFormateado = "Juan Pérez",
                            Datos =
                            [
                                new DTODatoContactoMensaje
                                {
                                    Tipo = TipoDatoContactoConstante.Telefono,
                                    Orden = 1,
                                    Etiqueta = "WORK",
                                    Valor = "+57 300 123 4567"
                                }
                            ],
                            Direcciones =
                            [
                                new DTODireccionContactoMensaje
                                {
                                    Orden = 1,
                                    Calle = "Cl 10 # 20-30",
                                    Ciudad = "Bogotá"
                                }
                            ]
                        }
                    ]
                },
                "Compartió el contacto: Juan Pérez · tel +57 300 123 4567 (WORK) · Cl 10 # 20-30, Bogotá"),
            TipoMensajeConstante.Reaccion => (
                new MensajeEntranteContexto
                {
                    TipoMensaje = tipo,
                    Contenido = "👍",
                    IDMensajeReferido = 10,
                    MensajeReferido = new MensajeReferidoContexto
                    {
                        IDMensaje = 10,
                        TipoMensaje = TipoMensajeConstante.Texto,
                        Contenido = "Tu pedido llega mañana",
                        Direccion = DireccionMensajeConstante.Salida
                    }
                },
                "Reaccionó 👍 a tu mensaje: «Tu pedido llega mañana»"),
            TipoMensajeConstante.RespuestaInteractiva => (
                new MensajeEntranteContexto
                {
                    TipoMensaje = tipo,
                    Contenido = "Sí",
                    RespuestaInteractiva = new DTORespuestaInteractivaMensaje
                    {
                        IdentificadorOpcion = "si",
                        TituloOpcion = "Sí"
                    },
                    IDMensajeReferido = 10,
                    MensajeReferido = new MensajeReferidoContexto
                    {
                        IDMensaje = 10,
                        TipoMensaje = TipoMensajeConstante.RespuestaInteractiva,
                        Contenido = "¿Confirmas la cita del martes?",
                        Direccion = DireccionMensajeConstante.Salida
                    }
                },
                "Eligió «Sí» (id: si) a la pregunta: «¿Confirmas la cita del martes?»"),
            TipoMensajeConstante.Formulario => (
                new MensajeEntranteContexto
                {
                    TipoMensaje = tipo,
                    CamposFormulario =
                    [
                        new DTOCampoFormularioMensaje { Orden = 1, Ruta = "nombre", Valor = "Ana" },
                        new DTOCampoFormularioMensaje { Orden = 2, Ruta = "ciudad", Valor = "Bogotá" }
                    ]
                },
                "Envió el formulario: nombre = Ana; ciudad = Bogotá"),
            TipoMensajeConstante.Pedido => (
                new MensajeEntranteContexto
                {
                    TipoMensaje = tipo,
                    Contenido = "para el sábado",
                    Pedido = new DTOPedidoMensaje
                    {
                        IdentificadorCatalogo = "C1",
                        Productos =
                        [
                            new DTOProductoPedidoMensaje
                            {
                                Orden = 1,
                                IdentificadorProducto = "SKU-123",
                                Cantidad = 2,
                                PrecioUnitario = 10500m,
                                Moneda = "COP"
                            },
                            new DTOProductoPedidoMensaje
                            {
                                Orden = 2,
                                IdentificadorProducto = "SKU-9",
                                Cantidad = 1,
                                PrecioUnitario = 4000m,
                                Moneda = "COP"
                            }
                        ]
                    }
                },
                "Envió un pedido del catálogo C1: 2 × SKU-123 (10.500 COP c/u); "
                    + "1 × SKU-9 (4.000 COP c/u). Nota: «para el sábado»"),
            TipoMensajeConstante.ConfirmacionPago => (
                new MensajeEntranteContexto
                {
                    TipoMensaje = tipo,
                    ConfirmacionPago = new DTOConfirmacionPagoMensaje
                    {
                        Referencia = "R-123",
                        Estado = "captured",
                        Importe = 25000m,
                        Moneda = "COP"
                    }
                },
                "Pago captured de 25.000 COP para la referencia R-123"),
            TipoMensajeConstante.PermisoLlamada => (
                new MensajeEntranteContexto
                {
                    TipoMensaje = tipo,
                    PermisoLlamada = new DTOPermisoLlamadaMensaje
                    {
                        Respuesta = "accept",
                        FechaExpiracion = new DateTime(2026, 10, 30, 18, 0, 0)
                    }
                },
                "Aceptó que le llamemos hasta 30/10 18:00"),
            TipoMensajeConstante.Autenticacion => (
                new MensajeEntranteContexto
                {
                    TipoMensaje = tipo,
                    Autenticacion = new DTOAutenticacionMensaje
                    {
                        Estado = "success",
                        HashPasskey = "hash-secreto-no-visible"
                    }
                },
                "Completó la autenticación (estado: success)"),
            TipoMensajeConstante.NoSoportado => (
                new MensajeEntranteContexto
                {
                    TipoMensaje = tipo,
                    Contenido = "tipo no soportado"
                },
                "tipo no soportado"),
            _ => throw new ArgumentOutOfRangeException(nameof(tipo), tipo, null)
        };
    }

    private static ArchivoMensajeContexto CrearArchivo(
        long idArchivo,
        string nombreArchivo,
        string tipoContenido)
    {
        return new ArchivoMensajeContexto
        {
            IDArchivoMensaje = idArchivo,
            NombreArchivo = nombreArchivo,
            TipoContenido = tipoContenido,
            EstadoPreparacion = EstadoPreparacionArchivoConstante.Preparado,
            Contenido = [1, 2, 3]
        };
    }

    private sealed class EstrategiaDuplicadaA : IEstrategiaRenderizadoMensajeContexto
    {
        public IReadOnlyCollection<string> TiposMensaje { get; } = [TipoMensajeConstante.Texto];

        public string? Renderizar(MensajeEntranteContexto mensaje)
        {
            return mensaje.Contenido;
        }
    }

    private sealed class EstrategiaDuplicadaB : IEstrategiaRenderizadoMensajeContexto
    {
        public IReadOnlyCollection<string> TiposMensaje { get; } = [TipoMensajeConstante.Texto];

        public string? Renderizar(MensajeEntranteContexto mensaje)
        {
            return mensaje.Contenido;
        }
    }
}
