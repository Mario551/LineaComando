using AplicacionTest.Infraestructura;
using Microsoft.EntityFrameworkCore;
using PER.Mensajeria.Aplicacion.Contexto;
using PER.Mensajeria.Aplicacion.Contexto.EjecucionComando;
using PER.Mensajeria.Core.Constante;
using PER.Mensajeria.Datos.Contexto;
using PER.Mensajeria.Entidad.DAO;
using PER.Mensajeria.Entidad.DTO;

namespace AplicacionTest;

public class ContextoConversacionServicioRenderizadoBaseDatosTest
{
    [SkippableTheory]
    [MemberData(nameof(BaseDatosPrueba.Motores), MemberType = typeof(BaseDatosPrueba))]
    public async Task AsegurarMetadataEntradas_DebeRenderizarUnaSolaVez(
        MotorBaseDatosPrueba motor)
    {
        await using BaseDatosPrueba baseDatos = await BaseDatosPrueba.CrearAsync(motor);
        (DAOMensaje mensaje, DAOProcesamientoInternoMensaje procesamiento) =
            await baseDatos.CrearMensajeEntradaPendienteAsync();
        SolicitudContextoConversacion solicitud = CrearSolicitud(mensaje, procesamiento);
        solicitud.TipoMensaje = TipoMensajeConstante.Pedido;
        solicitud.Contenido = "para el sábado";
        solicitud.Pedido = CrearPedido();
        ContextoConversacionServicio servicio = CrearServicio(baseDatos);

        await servicio.ResolverAsync(solicitud, CancellationToken.None);
        await servicio.ResolverAsync(solicitud, CancellationToken.None);

        await using MensajeriaContextoDB contexto = baseDatos.CrearContexto();
        DAOMetadataEntradaContextoIA entrada = await contexto.MetadataEntradasContextoIA
            .AsNoTracking()
            .SingleAsync(entrada =>
                entrada.IDLineaConversacion == solicitud.IDLineaConversacion
                && entrada.IDTipoEntradaContextoIA == "mensaje_entrada");

        Assert.Equal(
            "Envió un pedido del catálogo C1: 2 × SKU-123 (10.500 COP c/u); "
                + "1 × SKU-9 (4.000 COP c/u). Nota: «para el sábado»",
            entrada.Contenido);
    }

    [SkippableTheory]
    [MemberData(nameof(BaseDatosPrueba.Motores), MemberType = typeof(BaseDatosPrueba))]
    public async Task AsegurarMetadataEntradas_MensajeConImagen_DebeGuardarIdArchivo(
        MotorBaseDatosPrueba motor)
    {
        await using BaseDatosPrueba baseDatos = await BaseDatosPrueba.CrearAsync(motor);
        (DAOMensaje mensaje, DAOProcesamientoInternoMensaje procesamiento) =
            await baseDatos.CrearMensajeEntradaPendienteAsync();
        SolicitudContextoConversacion solicitud = CrearSolicitud(mensaje, procesamiento);
        solicitud.TipoMensaje = TipoMensajeConstante.Imagen;
        solicitud.Contenido = "mi recibo";

        long idArchivo;
        await using (MensajeriaContextoDB contextoArchivo = baseDatos.CrearContexto())
        {
            DAOArchivoMensaje archivo = new()
            {
                IDMensaje = mensaje.ID,
                IDTipoContenidoArchivo = "image/jpeg",
                NombreArchivo = "recibo.jpg",
                TamanoBytes = 3,
                UbicacionArchivo = "almacen/recibo.jpg",
                ProveedorAlmacenamiento = "disco",
                IDEstadoPreparacionArchivo = EstadoPreparacionArchivoConstante.Preparado,
                FechaCreacion = DateTime.Now
            };
            contextoArchivo.ArchivosMensaje.Add(archivo);
            await contextoArchivo.SaveChangesAsync();
            idArchivo = archivo.ID;
        }

        solicitud.Archivos =
        [
            new ArchivoMensajeContexto
            {
                IDArchivoMensaje = idArchivo,
                NombreArchivo = "recibo.jpg",
                TipoContenido = "image/jpeg",
                TamanoBytes = 3,
                UbicacionArchivo = "almacen/recibo.jpg",
                ProveedorAlmacenamiento = "disco",
                EstadoPreparacion = EstadoPreparacionArchivoConstante.Preparado,
                Contenido = [1, 2, 3]
            }
        ];
        ContextoConversacionServicio servicio = CrearServicio(baseDatos);

        await servicio.ResolverAsync(solicitud, CancellationToken.None);

        await using MensajeriaContextoDB contexto = baseDatos.CrearContexto();
        DAOMetadataEntradaContextoIA entrada = await contexto.MetadataEntradasContextoIA
            .AsNoTracking()
            .SingleAsync(entrada =>
                entrada.IDLineaConversacion == solicitud.IDLineaConversacion
                && entrada.IDTipoEntradaContextoIA == "mensaje_entrada");

        Assert.Equal(idArchivo, entrada.IDArchivoMensaje);
        Assert.Equal(
            $"[imagen jpeg · archivo {idArchivo}] Pie: «mi recibo»",
            entrada.Contenido);
    }

    [SkippableTheory]
    [MemberData(nameof(BaseDatosPrueba.Motores), MemberType = typeof(BaseDatosPrueba))]
    public async Task AsegurarMetadataEntradas_SinMensajesEntrantes_DebeUsarDatosDeLaSolicitud(
        MotorBaseDatosPrueba motor)
    {
        await using BaseDatosPrueba baseDatos = await BaseDatosPrueba.CrearAsync(motor);
        (DAOMensaje mensaje, DAOProcesamientoInternoMensaje procesamiento) =
            await baseDatos.CrearMensajeEntradaPendienteAsync();
        SolicitudContextoConversacion solicitud = CrearSolicitud(mensaje, procesamiento);
        solicitud.TipoMensaje = TipoMensajeConstante.Contacto;
        solicitud.Contactos =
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
        ];
        ContextoConversacionServicio servicio = CrearServicio(baseDatos);

        await servicio.ResolverAsync(solicitud, CancellationToken.None);

        await using MensajeriaContextoDB contexto = baseDatos.CrearContexto();
        DAOMetadataEntradaContextoIA entrada = await contexto.MetadataEntradasContextoIA
            .AsNoTracking()
            .SingleAsync(entrada =>
                entrada.IDLineaConversacion == solicitud.IDLineaConversacion
                && entrada.IDTipoEntradaContextoIA == "mensaje_entrada");

        Assert.Equal(
            "Compartió el contacto: Juan Pérez · tel +57 300 123 4567 (WORK) "
                + "· Cl 10 # 20-30, Bogotá",
            entrada.Contenido);
    }

    private static ContextoConversacionServicio CrearServicio(BaseDatosPrueba baseDatos)
    {
        RegistrarContextoIAAplicacion registrar = new(new UnitOfWorkFactoryPrueba(baseDatos));

        return new ContextoConversacionServicio(
            [],
            new IntencionContextoFake(),
            new SinCatalogoComandosFake(),
            new SinEjecucionComandosFake(),
            new SinConsultaMensajesAnterioresFake(),
            registrar,
            RenderizadorMensajeContextoPrueba.Crear(),
            new SinCompactacionFake(),
            new ConfiguracionContextoConversacion());
    }

    private static SolicitudContextoConversacion CrearSolicitud(
        DAOMensaje mensaje,
        DAOProcesamientoInternoMensaje procesamiento)
    {
        return new SolicitudContextoConversacion
        {
            IDProcesamientoInternoMensaje = procesamiento.ID,
            IDsProcesamientosInternosMensaje = [procesamiento.ID],
            IDMensaje = mensaje.ID,
            IDLineaConversacion = mensaje.IDLineaConversacion,
            TipoMensaje = mensaje.IDTipoMensaje,
            TelefonoOrigen = mensaje.TelefonoOrigen,
            TelefonoDestino = mensaje.TelefonoDestino,
            Contenido = mensaje.Contenido,
            IdentificadorExternoMensaje = mensaje.IdentificadorExternoMensaje,
            FechaMensaje = mensaje.FechaMensaje
        };
    }

    private static DTOPedidoMensaje CrearPedido()
    {
        return new DTOPedidoMensaje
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
        };
    }

    private sealed class IntencionContextoFake : IIntencionContextoConversacionServicio
    {
        public Task<ResultadoIntencionContexto> DecidirAsync(
            SolicitudIntencionContexto solicitud,
            CancellationToken cancellationToken)
        {
            return Task.FromResult(ResultadoIntencionContexto.NoResponder(
                new InformacionTecnicaLlamadaIAContexto
                {
                    Proveedor = "fake",
                    Modelo = "fake",
                    Adaptador = "fake"
                },
                "no responder"));
        }

        public Task<ResultadoCompactacionIntencionContexto> CompactarAsync(
            SolicitudCompactacionIntencionContexto solicitud,
            CancellationToken cancellationToken)
        {
            throw new NotSupportedException();
        }
    }

    private sealed class SinCatalogoComandosFake : IProveedorCatalogoComandoContextoServicio
    {
        public Task<IReadOnlyList<ComandoContexto>> ObtenerAsync(
            SolicitudContextoConversacion solicitud,
            CancellationToken cancellationToken)
        {
            return Task.FromResult<IReadOnlyList<ComandoContexto>>([]);
        }
    }

    private sealed class SinEjecucionComandosFake : IEjecucionComandoContextoAplicacion
    {
        public string Proveedor => "fake";

        public Task<ResultadoEjecucionComandoContexto?> ReanudarActivaAsync(
            SolicitudContextoConversacion solicitud,
            IReadOnlyList<ComandoContexto> comandos,
            CancellationToken cancellationToken)
        {
            return Task.FromResult<ResultadoEjecucionComandoContexto?>(null);
        }

        public Task<ResultadoEjecucionComandoContexto> EjecutarAsync(
            SolicitudContextoConversacion solicitud,
            EjecucionComandoContexto ejecucion,
            ComandoContexto comando,
            IReadOnlyDictionary<string, string> parametros,
            CancellationToken cancellationToken)
        {
            throw new NotSupportedException();
        }
    }

    private sealed class SinConsultaMensajesAnterioresFake :
        IConsultaMensajesLineaConversacionAnteriorAplicacion
    {
        public Task<IReadOnlyList<MetadataEntradaContextoIA>> ObtenerCicloAsync(
            long idConversacion,
            long idLineaConversacionActual,
            int ciclosHaciaAtras,
            CancellationToken cancellationToken)
        {
            return Task.FromResult<IReadOnlyList<MetadataEntradaContextoIA>>([]);
        }

        public Task<IReadOnlyList<MetadataEntradaContextoIA>> ObtenerCicloReferenciadoAsync(
            long idConversacion,
            long idLineaConversacionActual,
            long idLineaConversacionOrigen,
            long idProcesamientoInternoMensaje,
            CancellationToken cancellationToken)
        {
            return Task.FromResult<IReadOnlyList<MetadataEntradaContextoIA>>([]);
        }
    }

    private sealed class SinCompactacionFake : ICompactacionContextoConversacionAplicacion
    {
        public Task<CompactacionContextoConversacion?> ObtenerInicialAsync(
            long idLineaConversacion,
            CancellationToken cancellationToken)
        {
            return Task.FromResult<CompactacionContextoConversacion?>(null);
        }
    }
}
