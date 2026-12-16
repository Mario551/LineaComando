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

public class EjecucionComandoContextoAplicacionTest
{
    public static IEnumerable<object[]> MotoresYEscenariosReintento
    {
        get
        {
            foreach (object[] motor in BaseDatosPrueba.Motores)
            {
                yield return [motor[0], "encolando"];
                yield return [motor[0], "procesando"];
                yield return [motor[0], "abandonando"];
                yield return [motor[0], "inexistente"];
            }
        }
    }

    public static IEnumerable<object[]> MotoresYEstadosRecuperables
    {
        get
        {
            foreach (object[] motor in BaseDatosPrueba.Motores)
            {
                yield return [motor[0], EstadoEjecucionComandoExternaContextoTipo.Pendiente];
                yield return [motor[0], EstadoEjecucionComandoExternaContextoTipo.Completado];
            }
        }
    }

    [SkippableTheory]
    [MemberData(nameof(BaseDatosPrueba.Motores), MemberType = typeof(BaseDatosPrueba))]
    public async Task ReanudarActivaAsync_Preparada_DebeEncolarYCompletar(
        MotorBaseDatosPrueba motor)
    {
        await using BaseDatosPrueba baseDatos = await BaseDatosPrueba.CrearAsync(motor);
        ContextoEjecucionPrueba contextoPrueba = await CrearContextoPruebaAsync(baseDatos);
        EjecutorComandoContextoServicioFake ejecutor = new(
            EstadoEjecucionComandoExternaContextoTipo.Pendiente,
            Resultado<IResultadoComandoContexto>.Exito(new ResultadoTextoComando("pedido encontrado")));
        EjecucionComandoContextoAplicacion aplicacion = CrearAplicacion(contextoPrueba, ejecutor);

        ResultadoEjecucionComandoContexto? resultado = await aplicacion.ReanudarActivaAsync(
            contextoPrueba.Solicitud,
            [contextoPrueba.Comando],
            CancellationToken.None);

        Assert.NotNull(resultado);
        Assert.True(resultado.Resultado.Ok);
        Assert.Equal(1, ejecutor.Encolados);
        Assert.Equal(1, ejecutor.Esperados);
        await AssertIntentosAsync(baseDatos, contextoPrueba.Solicitud.IDProcesamientoInternoMensaje, 1, "completada");
    }

    [SkippableTheory]
    [MemberData(nameof(MotoresYEstadosRecuperables))]
    public async Task ReanudarActivaAsync_EncoladaRecuperable_DebeEsperarMismoIdentificadorSinReencolar(
        MotorBaseDatosPrueba motor,
        EstadoEjecucionComandoExternaContextoTipo estadoExterno)
    {
        await using BaseDatosPrueba baseDatos = await BaseDatosPrueba.CrearAsync(motor);
        ContextoEjecucionPrueba contextoPrueba = await CrearContextoPruebaAsync(
            baseDatos,
            EstadosEjecucionComandoContexto.Encolada,
            "comando-existente");
        EjecutorComandoContextoServicioFake ejecutor = new(
            estadoExterno,
            Resultado<IResultadoComandoContexto>.Exito(new ResultadoTextoComando("resultado durable")));
        EjecucionComandoContextoAplicacion aplicacion = CrearAplicacion(contextoPrueba, ejecutor);

        ResultadoEjecucionComandoContexto? resultado = await aplicacion.ReanudarActivaAsync(
            contextoPrueba.Solicitud,
            [contextoPrueba.Comando],
            CancellationToken.None);

        Assert.NotNull(resultado);
        Assert.True(resultado.Resultado.Ok);
        Assert.Equal(0, ejecutor.Encolados);
        Assert.Equal(1, ejecutor.Esperados);
        Assert.Equal("comando-existente", Assert.Single(ejecutor.ReferenciasEsperadas));
        await AssertIntentosAsync(baseDatos, contextoPrueba.Solicitud.IDProcesamientoInternoMensaje, 1, "completada");
    }

    [SkippableTheory]
    [MemberData(nameof(BaseDatosPrueba.Motores), MemberType = typeof(BaseDatosPrueba))]
    public async Task ReanudarActivaAsync_ExternaFallida_DebeRegistrarToolYNoReencolar(
        MotorBaseDatosPrueba motor)
    {
        await using BaseDatosPrueba baseDatos = await BaseDatosPrueba.CrearAsync(motor);
        ContextoEjecucionPrueba contextoPrueba = await CrearContextoPruebaAsync(
            baseDatos,
            EstadosEjecucionComandoContexto.Encolada,
            "comando-fallido");
        EjecutorComandoContextoServicioFake ejecutor = new(
            EstadoEjecucionComandoExternaContextoTipo.Fallido,
            Resultado<IResultadoComandoContexto>.Fallo("fallo durable"));
        EjecucionComandoContextoAplicacion aplicacion = CrearAplicacion(contextoPrueba, ejecutor);

        ResultadoEjecucionComandoContexto? resultado = await aplicacion.ReanudarActivaAsync(
            contextoPrueba.Solicitud,
            [contextoPrueba.Comando],
            CancellationToken.None);

        Assert.NotNull(resultado);
        Assert.False(resultado.Resultado.Ok);
        Assert.Equal(0, ejecutor.Encolados);
        Assert.Equal(1, ejecutor.Esperados);
        await AssertIntentosAsync(baseDatos, contextoPrueba.Solicitud.IDProcesamientoInternoMensaje, 1, "fallida");
    }

    [SkippableTheory]
    [MemberData(nameof(MotoresYEscenariosReintento))]
    public async Task ReanudarActivaAsync_EjecucionNoContinuable_DebeCrearHijaYRelanzar(
        MotorBaseDatosPrueba motor,
        string escenario)
    {
        string estadoLocal = escenario switch
        {
            "encolando" => EstadosEjecucionComandoContexto.Encolando,
            "abandonando" => EstadosEjecucionComandoContexto.Abandonando,
            _ => EstadosEjecucionComandoContexto.Encolada
        };
        string? identificador = escenario == "encolando" ? null : "comando-anterior";
        EstadoEjecucionComandoExternaContextoTipo estadoExterno = escenario switch
        {
            "procesando" => EstadoEjecucionComandoExternaContextoTipo.Procesando,
            "inexistente" => EstadoEjecucionComandoExternaContextoTipo.Inexistente,
            _ => EstadoEjecucionComandoExternaContextoTipo.Pendiente
        };

        await using BaseDatosPrueba baseDatos = await BaseDatosPrueba.CrearAsync(motor);
        ContextoEjecucionPrueba contextoPrueba = await CrearContextoPruebaAsync(
            baseDatos,
            estadoLocal,
            identificador);
        EjecutorComandoContextoServicioFake ejecutor = new(
            estadoExterno,
            Resultado<IResultadoComandoContexto>.Exito(new ResultadoTextoComando("resultado reintentado")));
        EjecucionComandoContextoAplicacion aplicacion = CrearAplicacion(contextoPrueba, ejecutor);

        ResultadoEjecucionComandoContexto? resultado = await aplicacion.ReanudarActivaAsync(
            contextoPrueba.Solicitud,
            [contextoPrueba.Comando],
            CancellationToken.None);

        Assert.NotNull(resultado);
        Assert.True(resultado.Resultado.Ok);
        Assert.Equal(1, ejecutor.Encolados);
        Assert.Equal(1, ejecutor.Esperados);
        Assert.Equal(escenario is "procesando" or "abandonando" ? 1 : 0, ejecutor.Abandonados);

        await using MensajeriaContextoDB contexto = baseDatos.CrearContexto();
        List<DAOEjecucionComandoContexto> intentos = await contexto.EjecucionesComandoContexto
            .AsNoTracking()
            .Where(ejecucion => ejecucion.IDProcesamientoInternoMensaje == contextoPrueba.Solicitud.IDProcesamientoInternoMensaje)
            .OrderBy(ejecucion => ejecucion.NumeroIntento)
            .ToListAsync();
        Assert.Equal(2, intentos.Count);
        Assert.False(intentos[0].Activa);
        Assert.Equal(
            escenario is "procesando" or "abandonando" ? "abandonada" : "incierta",
            intentos[0].IDEstadoEjecucionComandoContexto);
        Assert.Equal(intentos[0].ID, intentos[1].IDEjecucionAnterior);
        Assert.Equal(2, intentos[1].NumeroIntento);
        Assert.Equal("completada", intentos[1].IDEstadoEjecucionComandoContexto);
        Assert.False(intentos[1].Activa);
        Assert.NotEqual(identificador, intentos[1].IdentificadorExterno);
    }

    [SkippableTheory]
    [MemberData(nameof(BaseDatosPrueba.Motores), MemberType = typeof(BaseDatosPrueba))]
    public async Task ReanudarActivaAsync_DebeDisponerUnitOfWorkAntesDeLlamadasExternas(
        MotorBaseDatosPrueba motor)
    {
        await using BaseDatosPrueba baseDatos = await BaseDatosPrueba.CrearAsync(motor);
        ContextoEjecucionPrueba contextoPrueba = await CrearContextoPruebaAsync(baseDatos);
        EjecutorComandoContextoServicioFake ejecutor = new(
            EstadoEjecucionComandoExternaContextoTipo.Pendiente,
            Resultado<IResultadoComandoContexto>.Exito(new ResultadoTextoComando("pedido encontrado")),
            () =>
            {
                Assert.True(contextoPrueba.UnitOfWorkFactory.AlcancesCreados > 0);
                Assert.Equal(0, contextoPrueba.UnitOfWorkFactory.AlcancesActivos);
                Assert.Equal(
                    contextoPrueba.UnitOfWorkFactory.AlcancesCreados,
                    contextoPrueba.UnitOfWorkFactory.AlcancesDispuestos);
            });
        EjecucionComandoContextoAplicacion aplicacion = CrearAplicacion(contextoPrueba, ejecutor);

        ResultadoEjecucionComandoContexto? resultado = await aplicacion.ReanudarActivaAsync(
            contextoPrueba.Solicitud,
            [contextoPrueba.Comando],
            CancellationToken.None);

        Assert.NotNull(resultado);
        Assert.True(resultado.Resultado.Ok);
        Assert.Equal(2, ejecutor.ValidacionesSinUnitOfWorkActivo);
        Assert.Equal(0, contextoPrueba.UnitOfWorkFactory.AlcancesActivos);
        Assert.Equal(
            contextoPrueba.UnitOfWorkFactory.AlcancesCreados,
            contextoPrueba.UnitOfWorkFactory.AlcancesDispuestos);
    }

    private static EjecucionComandoContextoAplicacion CrearAplicacion(
        ContextoEjecucionPrueba contextoPrueba,
        IEjecutorComandoContextoServicio ejecutor,
        IRegistroProveedoresUrlMultimedia? registroProveedoresUrlMultimedia = null,
        ConfiguracionMultimediaComando? configuracionMultimediaComando = null)
    {
        return new EjecucionComandoContextoAplicacion(
            contextoPrueba.UnitOfWorkFactory,
            ejecutor,
            contextoPrueba.RegistrarContextoIAAplicacion,
            [
                new EstrategiaResultadoTextoComando(),
                new EstrategiaResultadoMultimediaComando(
                    configuracionMultimediaComando,
                    registroProveedoresUrlMultimedia)
            ]);
    }

    public static IEnumerable<object[]> MotoresYErroresMultimedia
    {
        get
        {
            foreach (object[] motor in BaseDatosPrueba.Motores)
            {
                yield return [motor[0], "ids-repetidos"];
                yield return [motor[0], "proveedor-inexistente"];
                yield return [motor[0], "demasiados-elementos"];
            }
        }
    }

    [SkippableTheory]
    [MemberData(nameof(BaseDatosPrueba.Motores), MemberType = typeof(BaseDatosPrueba))]
    public async Task FinalizarComando_Multimedia_DebeGuardarContenidoLimpioYTablaHija(
        MotorBaseDatosPrueba motor)
    {
        await using BaseDatosPrueba baseDatos = await BaseDatosPrueba.CrearAsync(motor);
        ContextoEjecucionPrueba contextoPrueba = await CrearContextoPruebaAsync(baseDatos);
        RegistroProveedoresUrlMultimedia registro = new();
        registro.Registrar("catalogo");
        ResultadoMultimediaComando multimedia = CrearResultadoMultimedia(1);
        EjecutorComandoContextoServicioFake ejecutor = new(
            EstadoEjecucionComandoExternaContextoTipo.Pendiente,
            Resultado<IResultadoComandoContexto>.Exito(multimedia));
        EjecucionComandoContextoAplicacion aplicacion = CrearAplicacion(
            contextoPrueba,
            ejecutor,
            registro);

        ResultadoEjecucionComandoContexto? resultado = await aplicacion.ReanudarActivaAsync(
            contextoPrueba.Solicitud,
            [contextoPrueba.Comando],
            CancellationToken.None);

        Assert.NotNull(resultado);
        Assert.True(resultado.Resultado.Ok);

        await using MensajeriaContextoDB contexto = baseDatos.CrearContexto();
        DAOMetadataEntradaContextoIA entrada = await contexto.MetadataEntradasContextoIA
            .AsNoTracking()
            .SingleAsync(entradaActual => entradaActual.ID == resultado.MetadataEntradaResultado!.ID);
        Assert.Contains("SKU-1", entrada.Contenido);
        Assert.DoesNotContain("catalogo/sku-1", entrada.Contenido);
        Assert.DoesNotContain("http", entrada.Contenido);

        List<DAOElementoMultimediaContexto> elementos = await contexto.ElementosMultimediaContexto
            .AsNoTracking()
            .Where(elemento => elemento.IDMetadataEntradaContextoIA == entrada.ID)
            .ToListAsync();
        DAOElementoMultimediaContexto elementoPersistido = Assert.Single(elementos);
        Assert.Equal("SKU-1", elementoPersistido.Identificador);
        Assert.Equal("catalogo", elementoPersistido.Proveedor);
        Assert.Equal("catalogo/sku-1", elementoPersistido.Clave);
    }

    [SkippableTheory]
    [MemberData(nameof(MotoresYErroresMultimedia))]
    public async Task FinalizarComando_MultimediaInvalida_DebeFallar(
        MotorBaseDatosPrueba motor,
        string escenario)
    {
        await using BaseDatosPrueba baseDatos = await BaseDatosPrueba.CrearAsync(motor);
        ContextoEjecucionPrueba contextoPrueba = await CrearContextoPruebaAsync(baseDatos);
        RegistroProveedoresUrlMultimedia registro = new();
        registro.Registrar("catalogo");
        ConfiguracionMultimediaComando configuracion = new();
        ResultadoMultimediaComando multimedia = escenario switch
        {
            "ids-repetidos" => CrearResultadoConIdentificadores("SKU-1", "SKU-1"),
            "proveedor-inexistente" => CrearResultadoConProveedor("otro"),
            _ => CrearResultadoMultimedia(2)
        };
        if (escenario == "demasiados-elementos")
        {
            configuracion.MaximoElementosPorResultado = 1;
        }

        EjecutorComandoContextoServicioFake ejecutor = new(
            EstadoEjecucionComandoExternaContextoTipo.Pendiente,
            Resultado<IResultadoComandoContexto>.Exito(multimedia));
        EjecucionComandoContextoAplicacion aplicacion = CrearAplicacion(
            contextoPrueba,
            ejecutor,
            registro,
            configuracion);

        ResultadoEjecucionComandoContexto? resultado = await aplicacion.ReanudarActivaAsync(
            contextoPrueba.Solicitud,
            [contextoPrueba.Comando],
            CancellationToken.None);

        Assert.NotNull(resultado);
        Assert.False(resultado.Resultado.Ok);
        await AssertIntentosAsync(
            baseDatos,
            contextoPrueba.Solicitud.IDProcesamientoInternoMensaje,
            1,
            "fallida");

        await using MensajeriaContextoDB contexto = baseDatos.CrearContexto();
        Assert.Equal(0, await contexto.ElementosMultimediaContexto.AsNoTracking().CountAsync());
    }

    [Fact]
    public void EstrategiaMultimedia_ProveedorNulo_DebeResolverPredeterminadoYLimpiarVistaIA()
    {
        RegistroProveedoresUrlMultimedia registro = new();
        registro.Registrar("s3");
        EstrategiaResultadoMultimediaComando estrategia = new(
            new ConfiguracionMultimediaComando { MaximoElementosPorResultado = 2 },
            registro);
        ResultadoMultimediaComando multimedia = ResultadoMultimediaComando.DesdeElemento(
            new ElementoMultimedia
            {
                Identificador = "SKU-1",
                TipoContenido = TipoContenidoMultimedia.ImagenJpeg,
                Referencia = new ReferenciaMultimedia
                {
                    Proveedor = null,
                    Clave = "priv/camisa.jpg"
                },
                NombreArchivo = "camisa.jpg",
                Descripcion = "Camisa roja"
            });

        Resultado<PlanProcesamientoResultadoComando> resultado = estrategia.Procesar(multimedia);

        Assert.True(resultado.Ok);
        Assert.NotNull(resultado.Res);
        ElementoMultimediaContexto elemento = Assert.Single(resultado.Res.ElementosMultimedia);
        Assert.Equal("SKU-1", elemento.Identificador);
        Assert.Equal("s3", elemento.Proveedor);
        Assert.Equal("priv/camisa.jpg", elemento.Clave);
        Assert.Contains("[SKU-1]", resultado.Res.ContenidoParaIA);
        Assert.DoesNotContain("priv/camisa.jpg", resultado.Res.ContenidoParaIA);
        Assert.DoesNotContain("s3", resultado.Res.ContenidoParaIA);
        Assert.DoesNotContain("camisa.jpg", resultado.Res.ContenidoParaIA);
    }

    [Fact]
    public void EstrategiaMultimedia_ListaVaciaSinTexto_DebeDevolverMensajeLimpioSinJson()
    {
        RegistroProveedoresUrlMultimedia registro = new();
        registro.Registrar("s3");
        EstrategiaResultadoMultimediaComando estrategia = new(
            new ConfiguracionMultimediaComando { MaximoElementosPorResultado = 2 },
            registro);
        ResultadoMultimediaComando multimedia = new()
        {
            Texto = null,
            Elementos = []
        };

        Resultado<PlanProcesamientoResultadoComando> resultado = estrategia.Procesar(multimedia);

        Assert.True(resultado.Ok);
        Assert.NotNull(resultado.Res);
        Assert.Equal("Sin elementos multimedia disponibles.", resultado.Res.ContenidoParaIA);
        Assert.Empty(resultado.Res.ElementosMultimedia);
    }

    [Fact]
    public void EstrategiaMultimedia_ExcedeMaximoOProveedorInexistente_DebeFallarConMensajeClaro()
    {
        RegistroProveedoresUrlMultimedia registro = new();
        registro.Registrar("s3");
        EstrategiaResultadoMultimediaComando estrategia = new(
            new ConfiguracionMultimediaComando { MaximoElementosPorResultado = 2 },
            registro);

        Resultado<PlanProcesamientoResultadoComando> resultadoExceso =
            estrategia.Procesar(CrearResultadoMultimedia(3));
        Assert.False(resultadoExceso.Ok);
        Assert.Null(resultadoExceso.Res);
        Assert.NotNull(resultadoExceso.Error);
        Assert.Contains("3", resultadoExceso.Error.Mensaje);
        Assert.Contains("2", resultadoExceso.Error.Mensaje);

        Resultado<PlanProcesamientoResultadoComando> resultadoProveedor =
            estrategia.Procesar(CrearResultadoConProveedor("bucket-inexistente"));
        Assert.False(resultadoProveedor.Ok);
        Assert.Null(resultadoProveedor.Res);
        Assert.NotNull(resultadoProveedor.Error);
        Assert.Contains("bucket-inexistente", resultadoProveedor.Error.Mensaje);
    }

    private static ResultadoMultimediaComando CrearResultadoMultimedia(int cantidad)
    {
        return new ResultadoMultimediaComando
        {
            Texto = "Estos son los elementos disponibles.",
            VigenteHasta = DateTimeOffset.Now.AddHours(1),
            Elementos = Enumerable.Range(1, cantidad)
                .Select(indice => new ElementoMultimedia
                {
                    Identificador = $"SKU-{indice}",
                    TipoContenido = TipoContenidoMultimedia.ImagenJpeg,
                    Referencia = new ReferenciaMultimedia { Clave = $"catalogo/sku-{indice}" },
                    Descripcion = "Gafas negras de sol",
                    Pie = "Ref. 123"
                })
                .ToList()
        };
    }

    private static ResultadoMultimediaComando CrearResultadoConIdentificadores(
        params string[] identificadores)
    {
        return new ResultadoMultimediaComando
        {
            Elementos = identificadores
                .Select(identificador => new ElementoMultimedia
                {
                    Identificador = identificador,
                    TipoContenido = TipoContenidoMultimedia.ImagenJpeg,
                    Referencia = new ReferenciaMultimedia { Clave = "catalogo/sku" }
                })
                .ToList()
        };
    }

    private static ResultadoMultimediaComando CrearResultadoConProveedor(string proveedor)
    {
        return new ResultadoMultimediaComando
        {
            Elementos =
            [
                new ElementoMultimedia
                {
                    Identificador = "SKU-1",
                    TipoContenido = TipoContenidoMultimedia.ImagenJpeg,
                    Referencia = new ReferenciaMultimedia
                    {
                        Proveedor = proveedor,
                        Clave = "catalogo/sku-1"
                    }
                }
            ]
        };
    }

    private static async Task<ContextoEjecucionPrueba> CrearContextoPruebaAsync(
        BaseDatosPrueba baseDatos,
        string estado = EstadosEjecucionComandoContexto.Preparada,
        string? identificadorExterno = null)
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
            CrearInformacionTecnicaLlamadaIA(),
            new SolicitudRegistrarMetadataEntradaContextoIA
            {
                IDLineaConversacion = linea.ID,
                IDMensaje = mensaje.ID,
                IDProcesamientoInternoMensaje = procesamiento.ID,
                IDRolContextoIA = "assistant",
                IDTipoEntradaContextoIA = "decision_comando",
                Contenido = "pedido consultar",
                ToolCallID = "tool-prueba",
                FechaEntrada = DateTime.Now
            },
            new SolicitudPrepararEjecucionComandoContexto
            {
                ProveedorEjecucion = "fake",
                CodigoComando = "pedido consultar",
                ParametrosJson = JsonSerializer.Serialize(new Dictionary<string, string>
                {
                    ["pedido"] = "54013"
                })
            },
            CancellationToken.None);
        EjecucionComandoContexto ejecucion = Assert.IsType<EjecucionComandoContexto>(registro.EjecucionComando);

        if (estado != EstadosEjecucionComandoContexto.Preparada || identificadorExterno is not null)
        {
            DAOEjecucionComandoContexto dao = await contexto.EjecucionesComandoContexto
                .SingleAsync(ejecucionActual => ejecucionActual.ID == ejecucion.ID);
            dao.IDEstadoEjecucionComandoContexto = estado;
            dao.IdentificadorExterno = identificadorExterno;
            dao.FechaInicioEncolado = DateTime.Now;
            dao.FechaEncolado = identificadorExterno is null ? null : DateTime.Now;
            await contexto.SaveChangesAsync();
            contexto.Entry(dao).State = EntityState.Detached;
        }

        return new ContextoEjecucionPrueba(
            unitOfWorkFactory,
            registrar,
            solicitud,
            new ComandoContexto
            {
                Codigo = "pedido consultar",
                Descripcion = "Consulta pedido",
                Autorizado = true
            });
    }

    private static InformacionTecnicaLlamadaIAContexto CrearInformacionTecnicaLlamadaIA()
    {
        return new InformacionTecnicaLlamadaIAContexto
        {
            Proveedor = "fake",
            Modelo = "fake",
            Adaptador = "fake",
            Iteracion = 1,
            AccionDecidida = nameof(AccionContextoTipo.Comando),
            Content = "pedido consultar"
        };
    }

    private static async Task AssertIntentosAsync(
        BaseDatosPrueba baseDatos,
        long idProcesamiento,
        int cantidad,
        string estado)
    {
        await using MensajeriaContextoDB contexto = baseDatos.CrearContexto();
        List<DAOEjecucionComandoContexto> intentos = await contexto.EjecucionesComandoContexto
            .AsNoTracking()
            .Where(ejecucion => ejecucion.IDProcesamientoInternoMensaje == idProcesamiento)
            .ToListAsync();
        Assert.Equal(cantidad, intentos.Count);
        Assert.Equal(estado, intentos[^1].IDEstadoEjecucionComandoContexto);
        Assert.False(intentos[^1].Activa);
        Assert.NotNull(intentos[^1].IDMetadataEntradaResultadoContextoIA);
    }

    private sealed record ContextoEjecucionPrueba(
        UnitOfWorkFactoryPrueba UnitOfWorkFactory,
        RegistrarContextoIAAplicacion RegistrarContextoIAAplicacion,
        SolicitudContextoConversacion Solicitud,
        ComandoContexto Comando);

    private sealed class EjecutorComandoContextoServicioFake : IEjecutorComandoContextoServicio
    {
        private readonly EstadoEjecucionComandoExternaContextoTipo estadoConsulta;
        private readonly Resultado<IResultadoComandoContexto> resultado;
        private readonly Action? validarSinUnitOfWorkActivo;

        public EjecutorComandoContextoServicioFake(
            EstadoEjecucionComandoExternaContextoTipo estadoConsulta,
            Resultado<IResultadoComandoContexto> resultado,
            Action? validarSinUnitOfWorkActivo = null)
        {
            this.estadoConsulta = estadoConsulta;
            this.resultado = resultado;
            this.validarSinUnitOfWorkActivo = validarSinUnitOfWorkActivo;
        }

        public string Proveedor => "fake";
        public int Encolados { get; private set; }
        public int Esperados { get; private set; }
        public int Abandonados { get; private set; }
        public int ValidacionesSinUnitOfWorkActivo { get; private set; }
        public List<string> ReferenciasEsperadas { get; } = [];

        public Task<ReferenciaEjecucionComandoContexto> EncolarAsync(
            SolicitudEjecutarComandoContexto solicitud,
            CancellationToken cancellationToken)
        {
            ValidarSinUnitOfWorkActivo();
            Encolados++;
            return Task.FromResult(new ReferenciaEjecucionComandoContexto
            {
                Proveedor = Proveedor,
                IdentificadorExterno = $"comando-nuevo-{Encolados}"
            });
        }

        public Task<ConsultaEjecucionComandoContexto> ConsultarAsync(
            ReferenciaEjecucionComandoContexto referencia,
            CancellationToken cancellationToken)
        {
            ValidarSinUnitOfWorkActivo();
            return Task.FromResult(new ConsultaEjecucionComandoContexto
            {
                Estado = estadoConsulta,
                Error = estadoConsulta == EstadoEjecucionComandoExternaContextoTipo.Inexistente
                    ? "No existe"
                    : null
            });
        }

        public Task<Resultado<IResultadoComandoContexto>> EsperarResultadoAsync(
            ReferenciaEjecucionComandoContexto referencia,
            CancellationToken cancellationToken)
        {
            ValidarSinUnitOfWorkActivo();
            Esperados++;
            ReferenciasEsperadas.Add(referencia.IdentificadorExterno);
            return Task.FromResult(resultado);
        }

        public Task AbandonarAsync(
            ReferenciaEjecucionComandoContexto referencia,
            string motivo,
            CancellationToken cancellationToken)
        {
            ValidarSinUnitOfWorkActivo();
            Abandonados++;
            return Task.CompletedTask;
        }

        private void ValidarSinUnitOfWorkActivo()
        {
            if (validarSinUnitOfWorkActivo is null)
            {
                return;
            }

            validarSinUnitOfWorkActivo();
            ValidacionesSinUnitOfWorkActivo++;
        }
    }
}
