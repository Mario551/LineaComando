using System.Text.Json;
using AplicacionTest.Infraestructura;
using Microsoft.EntityFrameworkCore;
using PER.Comandos.Tipos.Resultado;
using PER.Mensajeria.Core.Comandos;
using PER.Mensajeria.Aplicacion.Contexto;
using PER.Mensajeria.Aplicacion.Contexto.EjecucionComando;
using PER.Mensajeria.Aplicacion.Contexto.Multimedia;
using PER.Mensajeria.Core.Multimedia;
using PER.Mensajeria.Datos.Contexto;
using PER.Mensajeria.Entidad.DAO;
using PER.Mensajeria.Entidad.DTO;

namespace AplicacionTest;

public class Fase3AuditoriaRemediacionTest
{
    private const string ClaveSecreta = "tenants/99/secreto.pdf";
    private const string IdentificadorPrivado = "SKU-PRIV";

    [Fact]
    public void EstrategiaMultimedia_SinProveedorPredeterminado_NoDebeExponerClaveEnError()
    {
        RegistroProveedoresUrlMultimedia registroVacio = new();
        EstrategiaResultadoMultimediaComando estrategia = new(
            new ConfiguracionMultimediaComando(),
            registroVacio);
        ResultadoMultimediaComando multimedia = ResultadoMultimediaComando.DesdeElemento(
            new ElementoMultimedia
            {
                Identificador = IdentificadorPrivado,
                TipoContenido = TipoContenidoMultimedia.DocumentoPdf,
                Referencia = new ReferenciaMultimedia
                {
                    Proveedor = null,
                    Clave = ClaveSecreta
                }
            });

        Resultado<PlanProcesamientoResultadoComando> resultado = estrategia.Procesar(multimedia);

        Assert.False(resultado.Ok);
        Assert.Null(resultado.Res);
        Assert.NotNull(resultado.Error);
        Assert.DoesNotContain(ClaveSecreta, resultado.Error.Mensaje, StringComparison.Ordinal);
        Assert.Contains(IdentificadorPrivado, resultado.Error.Mensaje, StringComparison.Ordinal);
    }

    [Fact]
    public void EstrategiaMultimedia_ProveedorInexistente_NoDebeExponerClaveEnError()
    {
        RegistroProveedoresUrlMultimedia registro = new();
        registro.Registrar("catalogo");
        EstrategiaResultadoMultimediaComando estrategia = new(
            new ConfiguracionMultimediaComando(),
            registro);
        ResultadoMultimediaComando multimedia = ResultadoMultimediaComando.DesdeElemento(
            new ElementoMultimedia
            {
                Identificador = IdentificadorPrivado,
                TipoContenido = TipoContenidoMultimedia.DocumentoPdf,
                Referencia = new ReferenciaMultimedia
                {
                    Proveedor = "bucket-inexistente",
                    Clave = ClaveSecreta
                }
            });

        Resultado<PlanProcesamientoResultadoComando> resultado = estrategia.Procesar(multimedia);

        Assert.False(resultado.Ok);
        Assert.Null(resultado.Res);
        Assert.NotNull(resultado.Error);
        Assert.DoesNotContain(ClaveSecreta, resultado.Error.Mensaje, StringComparison.Ordinal);
        Assert.Contains(IdentificadorPrivado, resultado.Error.Mensaje, StringComparison.Ordinal);
        Assert.Contains("bucket-inexistente", resultado.Error.Mensaje, StringComparison.Ordinal);
    }

    [Theory]
    [MemberData(nameof(BaseDatosPrueba.Motores), MemberType = typeof(BaseDatosPrueba))]
    public async Task EjecucionComando_ProveedorMultimediaInvalido_NoDebePersistirClaveEnContenidoEntrada(
        MotorBaseDatosPrueba motor)
    {
        await using BaseDatosPrueba baseDatos = await BaseDatosPrueba.CrearAsync(motor);
        ContextoEjecucionPrueba contextoPrueba = await CrearContextoPruebaAsync(baseDatos);
        RegistroProveedoresUrlMultimedia registro = new();
        registro.Registrar("catalogo");
        ResultadoMultimediaComando multimedia = ResultadoMultimediaComando.DesdeElemento(
            new ElementoMultimedia
            {
                Identificador = IdentificadorPrivado,
                TipoContenido = TipoContenidoMultimedia.DocumentoPdf,
                Referencia = new ReferenciaMultimedia
                {
                    Proveedor = "bucket-inexistente",
                    Clave = ClaveSecreta
                }
            });
        EjecutorComandoContextoServicioFake ejecutor = new(
            Resultado<IResultadoComandoContexto>.Exito(multimedia));
        EjecucionComandoContextoAplicacion aplicacion = new(
            contextoPrueba.UnitOfWorkFactory,
            ejecutor,
            contextoPrueba.RegistrarContextoIAAplicacion,
            [
                new EstrategiaResultadoTextoComando(),
                new EstrategiaResultadoMultimediaComando(
                    new ConfiguracionMultimediaComando(),
                    registro)
            ]);

        ResultadoEjecucionComandoContexto? resultado = await aplicacion.ReanudarActivaAsync(
            contextoPrueba.Solicitud,
            [contextoPrueba.Comando],
            CancellationToken.None);

        Assert.NotNull(resultado);
        Assert.False(resultado.Resultado.Ok);
        Assert.NotNull(resultado.MetadataEntradaResultado);

        await using MensajeriaContextoDB contexto = baseDatos.CrearContexto();
        DAOMetadataEntradaContextoIA entrada = await contexto.MetadataEntradasContextoIA
            .AsNoTracking()
            .SingleAsync(entradaActual => entradaActual.ID == resultado.MetadataEntradaResultado.ID);
        Assert.DoesNotContain(ClaveSecreta, entrada.Contenido, StringComparison.Ordinal);
        Assert.Contains(IdentificadorPrivado, entrada.Contenido, StringComparison.Ordinal);

        DAOEjecucionComandoContexto ejecucionPersistida = await contexto.EjecucionesComandoContexto
            .AsNoTracking()
            .SingleAsync(ejecucionActual => ejecucionActual.ID == contextoPrueba.Ejecucion.ID);
        Assert.False(ejecucionPersistida.Activa);
        Assert.Equal(EstadosEjecucionComandoContexto.Fallida, ejecucionPersistida.IDEstadoEjecucionComandoContexto);
        Assert.DoesNotContain(ClaveSecreta, ejecucionPersistida.Error ?? string.Empty, StringComparison.Ordinal);
        Assert.Equal(0, await contexto.ElementosMultimediaContexto.AsNoTracking().CountAsync());
    }

    [Theory]
    [InlineData("SKU-1", "sku-1")]
    [InlineData("SKU-1", "SKU-1 ")]
    [InlineData("SKU-1", " SKU-1")]
    [InlineData("SKU-1", " sku-1 ")]
    public void EstrategiaMultimedia_IdentificadoresDuplicadosNormalizados_DebeFallarSinExponerClave(
        string primerIdentificador,
        string segundoIdentificador)
    {
        RegistroProveedoresUrlMultimedia registro = new();
        registro.Registrar("catalogo");
        EstrategiaResultadoMultimediaComando estrategia = new(
            new ConfiguracionMultimediaComando(),
            registro);
        ResultadoMultimediaComando multimedia = new()
        {
            Elementos =
            [
                new ElementoMultimedia
                {
                    Identificador = primerIdentificador,
                    TipoContenido = TipoContenidoMultimedia.ImagenJpeg,
                    Referencia = new ReferenciaMultimedia
                    {
                        Proveedor = "catalogo",
                        Clave = "tenants/99/duplicado-1.jpg"
                    }
                },
                new ElementoMultimedia
                {
                    Identificador = segundoIdentificador,
                    TipoContenido = TipoContenidoMultimedia.ImagenJpeg,
                    Referencia = new ReferenciaMultimedia
                    {
                        Proveedor = "catalogo",
                        Clave = "tenants/99/duplicado-2.jpg"
                    }
                }
            ]
        };

        Resultado<PlanProcesamientoResultadoComando> resultado = estrategia.Procesar(multimedia);

        Assert.False(resultado.Ok);
        Assert.Null(resultado.Res);
        Assert.NotNull(resultado.Error);
        Assert.False(string.IsNullOrWhiteSpace(resultado.Error.Mensaje));
        Assert.DoesNotContain("tenants/99/duplicado", resultado.Error.Mensaje, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("Identificador")]
    [InlineData("Proveedor")]
    [InlineData("Clave")]
    [InlineData("NombreArchivo")]
    [InlineData("Pie")]
    public void EstrategiaMultimedia_CampoExcedeLongitudMaximaColumna_DebeFallarSinExponerClave(
        string campoExcedido)
    {
        RegistroProveedoresUrlMultimedia registro = new();
        string proveedor = campoExcedido == "Proveedor"
            ? new string('p', 65)
            : "catalogo";
        registro.Registrar(proveedor);

        string clave = campoExcedido == "Clave"
            ? "tenants/99/" + new string('k', 1025 - "tenants/99/".Length)
            : ClaveSecreta;

        ElementoMultimedia elemento = new()
        {
            Identificador = campoExcedido == "Identificador" ? new string('I', 129) : "SKU-1",
            TipoContenido = TipoContenidoMultimedia.DocumentoPdf,
            Referencia = new ReferenciaMultimedia
            {
                Proveedor = proveedor,
                Clave = clave
            },
            NombreArchivo = campoExcedido == "NombreArchivo"
                ? new string('n', 509) + ".pdf"
                : "documento.pdf",
            Pie = campoExcedido == "Pie" ? new string('c', 1025) : "Pie valido"
        };

        EstrategiaResultadoMultimediaComando estrategia = new(
            new ConfiguracionMultimediaComando(),
            registro);

        Resultado<PlanProcesamientoResultadoComando> resultado = estrategia.Procesar(
            ResultadoMultimediaComando.DesdeElemento(elemento));

        Assert.False(resultado.Ok);
        Assert.Null(resultado.Res);
        Assert.NotNull(resultado.Error);
        Assert.False(string.IsNullOrWhiteSpace(resultado.Error.Mensaje));
        Assert.DoesNotContain("tenants/99/", resultado.Error.Mensaje, StringComparison.Ordinal);
        Assert.DoesNotContain(clave, resultado.Error.Mensaje, StringComparison.Ordinal);
    }

    [Fact]
    public void EjecucionComandoContextoAplicacion_EstrategiasVacias_DebeLanzarArgumentException()
    {
        UnitOfWorkFactoryPrueba unitOfWorkFactory = new(
            () => throw new InvalidOperationException("No debe abrir conexion al construir."));
        RegistrarContextoIAAplicacion registrar = new(unitOfWorkFactory);
        EjecutorComandoContextoServicioFake ejecutor = new(
            Resultado<IResultadoComandoContexto>.Exito(new ResultadoTextoComando("ok")));

        Assert.Throws<ArgumentException>(() => new EjecucionComandoContextoAplicacion(
            unitOfWorkFactory,
            ejecutor,
            registrar,
            estrategias: []));
    }

    [Fact]
    public void EjecucionComandoContextoAplicacion_EstrategiaNulaEnColeccion_DebeLanzarArgumentException()
    {
        UnitOfWorkFactoryPrueba unitOfWorkFactory = new(
            () => throw new InvalidOperationException("No debe abrir conexion al construir."));
        RegistrarContextoIAAplicacion registrar = new(unitOfWorkFactory);
        EjecutorComandoContextoServicioFake ejecutor = new(
            Resultado<IResultadoComandoContexto>.Exito(new ResultadoTextoComando("ok")));

        Assert.Throws<ArgumentException>(() => new EjecucionComandoContextoAplicacion(
            unitOfWorkFactory,
            ejecutor,
            registrar,
            estrategias: [new EstrategiaResultadoTextoComando(), null!]));
    }

    [Theory]
    [MemberData(nameof(BaseDatosPrueba.Motores), MemberType = typeof(BaseDatosPrueba))]
    public async Task RegistrarMetadataResultadoComandoAsync_EjecucionYaFinalizada_DebeLanzarInvalidOperationYNoInsertarFilas(
        MotorBaseDatosPrueba motor)
    {
        await using BaseDatosPrueba baseDatos = await BaseDatosPrueba.CrearAsync(motor);
        ContextoEjecucionPrueba contextoPrueba = await CrearContextoPruebaAsync(baseDatos);

        PlanProcesamientoResultadoComando primerPlan = new()
        {
            ContenidoParaIA = "Primer resultado multimedia [SKU-1]",
            ElementosMultimedia =
            [
                new ElementoMultimediaContexto
                {
                    Orden = 1,
                    Identificador = "SKU-1",
                    TipoMensaje = TipoContenidoMultimedia.ImagenJpeg.TipoMensaje,
                    Mime = TipoContenidoMultimedia.ImagenJpeg.Mime,
                    Extension = TipoContenidoMultimedia.ImagenJpeg.Extension,
                    Proveedor = "catalogo",
                    Clave = "catalogo/sku-1.jpg",
                    NombreArchivo = "sku-1.jpg"
                }
            ]
        };

        MetadataEntradaContextoIA primeraEntrada = await contextoPrueba.RegistrarContextoIAAplicacion
            .RegistrarMetadataResultadoComandoAsync(
                contextoPrueba.Ejecucion.ID,
                new SolicitudRegistrarMetadataEntradaContextoIA
                {
                    IDLineaConversacion = contextoPrueba.Solicitud.IDLineaConversacion,
                    IDMensaje = contextoPrueba.Solicitud.IDMensaje,
                    IDProcesamientoInternoMensaje = contextoPrueba.Solicitud.IDProcesamientoInternoMensaje,
                    IDRolContextoIA = "tool",
                    IDTipoEntradaContextoIA = "resultado_comando",
                    Contenido = primerPlan.ContenidoParaIA,
                    ToolCallID = contextoPrueba.Ejecucion.ToolCallID,
                    FechaEntrada = DateTime.Now
                },
                Resultado<IResultadoComandoContexto>.Exito(new ResultadoTextoComando("primer resultado")),
                primerPlan,
                CancellationToken.None);

        PlanProcesamientoResultadoComando segundoPlan = new()
        {
            ContenidoParaIA = "Segundo resultado multimedia [SKU-2]",
            ElementosMultimedia =
            [
                new ElementoMultimediaContexto
                {
                    Orden = 1,
                    Identificador = "SKU-2",
                    TipoMensaje = TipoContenidoMultimedia.ImagenJpeg.TipoMensaje,
                    Mime = TipoContenidoMultimedia.ImagenJpeg.Mime,
                    Extension = TipoContenidoMultimedia.ImagenJpeg.Extension,
                    Proveedor = "catalogo",
                    Clave = "catalogo/sku-2.jpg",
                    NombreArchivo = "sku-2.jpg"
                }
            ]
        };

        await Assert.ThrowsAsync<InvalidOperationException>(() => contextoPrueba.RegistrarContextoIAAplicacion
            .RegistrarMetadataResultadoComandoAsync(
                contextoPrueba.Ejecucion.ID,
                new SolicitudRegistrarMetadataEntradaContextoIA
                {
                    IDLineaConversacion = contextoPrueba.Solicitud.IDLineaConversacion,
                    IDMensaje = contextoPrueba.Solicitud.IDMensaje,
                    IDProcesamientoInternoMensaje = contextoPrueba.Solicitud.IDProcesamientoInternoMensaje,
                    IDRolContextoIA = "tool",
                    IDTipoEntradaContextoIA = "resultado_comando",
                    Contenido = segundoPlan.ContenidoParaIA,
                    ToolCallID = contextoPrueba.Ejecucion.ToolCallID,
                    FechaEntrada = DateTime.Now
                },
                Resultado<IResultadoComandoContexto>.Exito(new ResultadoTextoComando("segundo resultado")),
                segundoPlan,
                CancellationToken.None));

        await using MensajeriaContextoDB contexto = baseDatos.CrearContexto();
        List<DAOMetadataEntradaContextoIA> entradasResultado = await contexto.MetadataEntradasContextoIA
            .AsNoTracking()
            .Where(entrada => entrada.IDLineaConversacion == contextoPrueba.Solicitud.IDLineaConversacion
                && entrada.IDTipoEntradaContextoIA == "resultado_comando")
            .ToListAsync();
        DAOMetadataEntradaContextoIA unicaEntradaResultado = Assert.Single(entradasResultado);
        Assert.Equal(primeraEntrada.ID, unicaEntradaResultado.ID);

        List<DAOElementoMultimediaContexto> elementos = await contexto.ElementosMultimediaContexto
            .AsNoTracking()
            .ToListAsync();
        DAOElementoMultimediaContexto unicoElemento = Assert.Single(elementos);
        Assert.Equal("SKU-1", unicoElemento.Identificador);
        Assert.Equal(primeraEntrada.ID, unicoElemento.IDMetadataEntradaContextoIA);

        DAOEjecucionComandoContexto ejecucionPersistida = await contexto.EjecucionesComandoContexto
            .AsNoTracking()
            .SingleAsync(ejecucionActual => ejecucionActual.ID == contextoPrueba.Ejecucion.ID);
        Assert.False(ejecucionPersistida.Activa);
        Assert.Equal(EstadosEjecucionComandoContexto.Completada, ejecucionPersistida.IDEstadoEjecucionComandoContexto);
        Assert.Equal(primeraEntrada.ID, ejecucionPersistida.IDMetadataEntradaResultadoContextoIA);
    }

    private static async Task<ContextoEjecucionPrueba> CrearContextoPruebaAsync(
        BaseDatosPrueba baseDatos)
    {
        (DAOMensaje mensaje, DAOProcesamientoInternoMensaje procesamiento) =
            await baseDatos.CrearMensajeEntradaPendienteAsync();
        UnitOfWorkFactoryPrueba unitOfWorkFactory = new(baseDatos);
        RegistrarContextoIAAplicacion registrar = new(unitOfWorkFactory);
        await using MensajeriaContextoDB contexto = baseDatos.CrearContexto();
        DAOLineaConversacion linea = await contexto.LineasConversacion.AsNoTracking()
            .SingleAsync(lineaActual => lineaActual.ID == mensaje.IDLineaConversacion);
        SolicitudContextoConversacion solicitud = new()
        {
            IDProcesamientoInternoMensaje = procesamiento.ID,
            IDMensaje = mensaje.ID,
            IDConversacion = linea.IDConversacion,
            IDLineaConversacion = linea.ID,
            Contenido = mensaje.Contenido,
            FechaMensaje = mensaje.FechaMensaje
        };

        await registrar.RegistrarMetadataEntradaAsync(
            new SolicitudRegistrarMetadataEntradaContextoIA
            {
                IDLineaConversacion = linea.ID,
                IDMensaje = mensaje.ID,
                IDProcesamientoInternoMensaje = procesamiento.ID,
                IDRolContextoIA = "user",
                IDTipoEntradaContextoIA = "mensaje_entrada",
                Contenido = mensaje.Contenido,
                FechaEntrada = mensaje.FechaMensaje
            },
            CancellationToken.None);

        ResultadoRegistrarDecisionContextoIA registro = await registrar.RegistrarDecisionAsync(
            solicitud,
            new InformacionTecnicaLlamadaIAContexto
            {
                Proveedor = "fake",
                Modelo = "fake",
                Adaptador = "fake",
                Iteracion = 1,
                AccionDecidida = nameof(AccionContextoTipo.Comando),
                Content = "catalogo consultar"
            },
            new SolicitudRegistrarMetadataEntradaContextoIA
            {
                IDLineaConversacion = linea.ID,
                IDMensaje = mensaje.ID,
                IDProcesamientoInternoMensaje = procesamiento.ID,
                IDRolContextoIA = "assistant",
                IDTipoEntradaContextoIA = "decision_comando",
                Contenido = "catalogo consultar",
                ToolCallID = "tool-auditoria",
                FechaEntrada = DateTime.Now
            },
            new SolicitudPrepararEjecucionComandoContexto
            {
                ProveedorEjecucion = "fake",
                CodigoComando = "catalogo consultar",
                ParametrosJson = JsonSerializer.Serialize(new Dictionary<string, string>
                {
                    ["codigo"] = "SKU-PRIV"
                })
            },
            CancellationToken.None);
        EjecucionComandoContexto ejecucion = Assert.IsType<EjecucionComandoContexto>(registro.EjecucionComando);

        return new ContextoEjecucionPrueba(
            unitOfWorkFactory,
            registrar,
            solicitud,
            ejecucion,
            new ComandoContexto
            {
                Codigo = "catalogo consultar",
                Descripcion = "Consulta catalogo",
                Autorizado = true
            });
    }

    private sealed record ContextoEjecucionPrueba(
        UnitOfWorkFactoryPrueba UnitOfWorkFactory,
        RegistrarContextoIAAplicacion RegistrarContextoIAAplicacion,
        SolicitudContextoConversacion Solicitud,
        EjecucionComandoContexto Ejecucion,
        ComandoContexto Comando);

    private sealed class EjecutorComandoContextoServicioFake : IEjecutorComandoContextoServicio
    {
        private readonly Resultado<IResultadoComandoContexto> resultado;

        public EjecutorComandoContextoServicioFake(Resultado<IResultadoComandoContexto> resultado)
        {
            this.resultado = resultado;
        }

        public string Proveedor => "fake";

        public Task<ReferenciaEjecucionComandoContexto> EncolarAsync(
            SolicitudEjecutarComandoContexto solicitud,
            CancellationToken cancellationToken)
        {
            return Task.FromResult(new ReferenciaEjecucionComandoContexto
            {
                Proveedor = Proveedor,
                IdentificadorExterno = "comando-auditoria-1"
            });
        }

        public Task<ConsultaEjecucionComandoContexto> ConsultarAsync(
            ReferenciaEjecucionComandoContexto referencia,
            CancellationToken cancellationToken)
        {
            return Task.FromResult(new ConsultaEjecucionComandoContexto
            {
                Estado = EstadoEjecucionComandoExternaContextoTipo.Pendiente
            });
        }

        public Task<Resultado<IResultadoComandoContexto>> EsperarResultadoAsync(
            ReferenciaEjecucionComandoContexto referencia,
            CancellationToken cancellationToken)
        {
            return Task.FromResult(resultado);
        }

        public Task AbandonarAsync(
            ReferenciaEjecucionComandoContexto referencia,
            string motivo,
            CancellationToken cancellationToken)
        {
            return Task.CompletedTask;
        }
    }
}
