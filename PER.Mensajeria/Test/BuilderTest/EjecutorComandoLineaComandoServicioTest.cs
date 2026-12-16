using System.Runtime.CompilerServices;
using System.Text.Json;
using PER.Comandos.LineaComandos;
using PER.Comandos.LineaComandos.Cola.Almacen;
using PER.Comandos.LineaComandos.Cola.Colas;
using PER.Comandos.LineaComandos.Cola.Resultados;
using PER.Comandos.Tipos.Resultado;
using PER.Mensajeria.Aplicacion.Contexto;
using PER.Mensajeria.Builder.Contexto.EjecutorComandos.LineaComando;
using PER.Mensajeria.Core.Comandos;
using PER.Mensajeria.Core.Multimedia;

namespace BuilderTest;

public class EjecutorComandoLineaComandoServicioTest
{
    [Fact]
    public async Task EncolarAsync_ConProcesador_DebeRetornarComandoId()
    {
        ColaComandosMemoriaFake cola = new(41);
        RegistroProcesadoresSerializacionResultadosComandoFake registro = new(true);
        EjecutorComandoLineaComandoServicio servicio = CrearServicio(cola, new AlmacenColaComandosFake(), registro);

        ReferenciaEjecucionComandoContexto referencia = await servicio.EncolarAsync(
            CrearSolicitud(),
            CancellationToken.None);

        Assert.Equal("lineacomando", referencia.Proveedor);
        Assert.Equal("41", referencia.IdentificadorExterno);
        Assert.Equal(1, cola.Encolados);
    }

    [Fact]
    public async Task EncolarAsync_ParametrosDataYTelefono_DebeConstruirSolicitudCli()
    {
        const string data = """{ "mensaje": "O'Connor --modo", "ruta": "C:\\tmp", "unicode": "\u0041" }""";
        ColaComandosMemoriaFake cola = new(41);
        EjecutorComandoLineaComandoServicio servicio = CrearServicio(
            cola,
            new AlmacenColaComandosFake(),
            new RegistroProcesadoresSerializacionResultadosComandoFake(true));
        SolicitudEjecutarComandoContexto solicitud = CrearSolicitud(
            "3001234567",
            new Dictionary<string, string>
            {
                ["modo"] = "validar",
                ["data"] = data
            });

        await servicio.EncolarAsync(solicitud, CancellationToken.None);

        Assert.NotNull(cola.SolicitudRecibida);
        Assert.Equal("pedido consultar", cola.SolicitudRecibida!.RutaComando);
        Assert.Null(cola.SolicitudRecibida.DatosDeComando);
        ResultadoArgumentosLineaComando argumentos = ArgumentosLineaComando.Parsear(
            cola.SolicitudRecibida.Argumentos);
        Dictionary<string, string?> parametros = argumentos.Parametros.ToDictionary(
            parametro => parametro.Nombre,
            parametro => parametro.Valor,
            StringComparer.Ordinal);
        Assert.Equal("validar", parametros["--modo"]);
        Assert.Equal("3001234567", parametros["--identificador-propietario-contexto"]);
        Assert.Equal(data, argumentos.Data);
        Assert.DoesNotContain(argumentos.Parametros, parametro => parametro.Nombre == "--data");
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public async Task EncolarAsync_TelefonoVacio_DebeOmitirIdentificador(string? telefonoOrigen)
    {
        ColaComandosMemoriaFake cola = new(41);
        EjecutorComandoLineaComandoServicio servicio = CrearServicio(
            cola,
            new AlmacenColaComandosFake(),
            new RegistroProcesadoresSerializacionResultadosComandoFake(true));

        await servicio.EncolarAsync(
            CrearSolicitud(telefonoOrigen),
            CancellationToken.None);

        Assert.NotNull(cola.SolicitudRecibida);
        ResultadoArgumentosLineaComando argumentos = ArgumentosLineaComando.Parsear(
            cola.SolicitudRecibida!.Argumentos);
        Assert.DoesNotContain(
            argumentos.Parametros,
            parametro => parametro.Nombre == "--identificador-propietario-contexto");
    }

    [Theory]
    [InlineData("identificador-propietario-contexto")]
    [InlineData("--identificador-propietario-contexto")]
    public async Task EncolarAsync_IdentificadorProporcionadoPorIa_DebeFallarAntesDeEncolar(
        string nombreParametro)
    {
        ColaComandosMemoriaFake cola = new(41);
        EjecutorComandoLineaComandoServicio servicio = CrearServicio(
            cola,
            new AlmacenColaComandosFake(),
            new RegistroProcesadoresSerializacionResultadosComandoFake(true));
        SolicitudEjecutarComandoContexto solicitud = CrearSolicitud(
            parametros: new Dictionary<string, string>
            {
                [nombreParametro] = "telefono-no-confiable"
            });

        InvalidOperationException excepcion = await Assert.ThrowsAsync<InvalidOperationException>(
            () => servicio.EncolarAsync(solicitud, CancellationToken.None));

        Assert.Contains("no puede ser proporcionado", excepcion.Message);
        Assert.Equal(0, cola.Encolados);
        Assert.Null(cola.SolicitudRecibida);
    }

    [Fact]
    public async Task EncolarAsync_NombresEquivalentes_DebeFallarAntesDeEncolar()
    {
        ColaComandosMemoriaFake cola = new(41);
        EjecutorComandoLineaComandoServicio servicio = CrearServicio(
            cola,
            new AlmacenColaComandosFake(),
            new RegistroProcesadoresSerializacionResultadosComandoFake(true));
        SolicitudEjecutarComandoContexto solicitud = CrearSolicitud(
            parametros: new Dictionary<string, string>
            {
                ["pedido"] = "54013",
                ["--pedido"] = "54014"
            });

        InvalidOperationException excepcion = await Assert.ThrowsAsync<InvalidOperationException>(
            () => servicio.EncolarAsync(solicitud, CancellationToken.None));

        Assert.Contains("más de una vez", excepcion.Message);
        Assert.Equal(0, cola.Encolados);
        Assert.Null(cola.SolicitudRecibida);
    }

    [Fact]
    public async Task EncolarAsync_SinProcesadorResultado_DebeFallarAntesDeEncolar()
    {
        ColaComandosMemoriaFake cola = new(41);
        EjecutorComandoLineaComandoServicio servicio = CrearServicio(
            cola,
            new AlmacenColaComandosFake(),
            new RegistroProcesadoresSerializacionResultadosComandoFake(false));

        InvalidOperationException excepcion = await Assert.ThrowsAsync<InvalidOperationException>(
            () => servicio.EncolarAsync(CrearSolicitud(), CancellationToken.None));

        Assert.Contains("Resultado", excepcion.Message);
        Assert.Equal(0, cola.Encolados);
    }

    [Theory]
    [InlineData("pendiente", EstadoEjecucionComandoExternaContextoTipo.Pendiente)]
    [InlineData("procesando", EstadoEjecucionComandoExternaContextoTipo.Procesando)]
    [InlineData("completado", EstadoEjecucionComandoExternaContextoTipo.Completado)]
    [InlineData("fallido", EstadoEjecucionComandoExternaContextoTipo.Fallido)]
    public async Task ConsultarAsync_DebeMapearEstadoPersistido(
        string estado,
        EstadoEjecucionComandoExternaContextoTipo esperado)
    {
        AlmacenColaComandosFake almacen = new()
        {
            Persistido = new ResultadoComandoPersistido
            {
                ComandoId = 41,
                Estado = estado
            }
        };
        EjecutorComandoLineaComandoServicio servicio = CrearServicio(
            new ColaComandosMemoriaFake(41),
            almacen,
            new RegistroProcesadoresSerializacionResultadosComandoFake(true));

        ConsultaEjecucionComandoContexto consulta = await servicio.ConsultarAsync(
            CrearReferencia(),
            CancellationToken.None);

        Assert.Equal(esperado, consulta.Estado);
    }

    [Fact]
    public async Task EsperarResultadoAsync_CompletadoSinPayload_DebeRetornarErrorConfiguracion()
    {
        AlmacenColaComandosFake almacen = new()
        {
            Persistido = new ResultadoComandoPersistido
            {
                ComandoId = 41,
                Estado = "completado"
            }
        };
        EjecutorComandoLineaComandoServicio servicio = CrearServicio(
            new ColaComandosMemoriaFake(41),
            almacen,
            new RegistroProcesadoresSerializacionResultadosComandoFake(true));

        Resultado<IResultadoComandoContexto> resultado = await servicio.EsperarResultadoAsync(
            CrearReferencia(),
            CancellationToken.None);

        Assert.False(resultado.Ok);
        Assert.Contains("payload durable", resultado.Error?.Mensaje);
    }

    [Fact]
    public async Task AbandonarAsync_Procesando_DebeMarcarComandoFallido()
    {
        AlmacenColaComandosFake almacen = new()
        {
            Persistido = new ResultadoComandoPersistido
            {
                ComandoId = 41,
                Estado = "procesando"
            }
        };
        EjecutorComandoLineaComandoServicio servicio = CrearServicio(
            new ColaComandosMemoriaFake(41),
            almacen,
            new RegistroProcesadoresSerializacionResultadosComandoFake(true));

        await servicio.AbandonarAsync(CrearReferencia(), "reinicio", CancellationToken.None);

        Assert.Equal(41, almacen.IDAbandonado);
        Assert.Equal("reinicio", almacen.ResultadoAbandono?.MensajeError);
    }

    [Theory]
    [InlineData("texto")]
    [InlineData("resultado_texto")]
    [InlineData("multimedia")]
    public async Task EsperarResultado_PorTipoDeSalida(string tipo)
    {
        object salida = tipo switch
        {
            "texto" => "pedido encontrado",
            "resultado_texto" => new ResultadoTextoComando("pedido ok"),
            "multimedia" => ResultadoMultimediaComando.DesdeElemento(
                new ElementoMultimedia
                {
                    Identificador = "SKU-1",
                    TipoContenido = TipoContenidoMultimedia.ImagenJpeg,
                    Referencia = new ReferenciaMultimedia { Clave = "catalogo/sku-1" }
                },
                texto: "catalogo"),
            _ => throw new ArgumentOutOfRangeException(nameof(tipo))
        };
        AlmacenColaComandosFake almacen = new()
        {
            Persistido = new ResultadoComandoPersistido
            {
                ComandoId = 41,
                Estado = "completado",
                PayloadResultado = new PayloadResultadoComando()
            }
        };
        EjecutorComandoLineaComandoServicio servicio = CrearServicio(
            new ColaComandosMemoriaFake(41),
            almacen,
            new RegistroProcesadoresSerializacionResultadosComandoFake(true),
            ResultadoComando.Exito(salida));

        Resultado<IResultadoComandoContexto> resultado = await servicio.EsperarResultadoAsync(
            CrearReferencia(),
            CancellationToken.None);

        Assert.True(resultado.Ok);
        switch (tipo)
        {
            case "texto":
                Assert.Equal(
                    "pedido encontrado",
                    Assert.IsType<ResultadoTextoComando>(resultado.Res).Texto);
                break;
            case "resultado_texto":
                Assert.Equal(
                    "pedido ok",
                    Assert.IsType<ResultadoTextoComando>(resultado.Res).Texto);
                break;
            case "multimedia":
                ResultadoMultimediaComando multimedia =
                    Assert.IsType<ResultadoMultimediaComando>(resultado.Res);
                ElementoMultimedia elemento = Assert.Single(multimedia.Elementos);
                Assert.Equal("SKU-1", elemento.Identificador);
                break;
        }
    }

    [Fact]
    public async Task EsperarResultado_TipoNoImplementaInterfaz_DebeRetornarFallo()
    {
        object[] salidasInvalidas =
        [
            new Dictionary<string, string> { ["pedido"] = "54013" },
            new { Foo = 123 }
        ];

        foreach (object salidaInvalida in salidasInvalidas)
        {
            AlmacenColaComandosFake almacen = new()
            {
                Persistido = new ResultadoComandoPersistido
                {
                    ComandoId = 41,
                    Estado = "completado",
                    PayloadResultado = new PayloadResultadoComando()
                }
            };
            EjecutorComandoLineaComandoServicio servicio = CrearServicio(
                new ColaComandosMemoriaFake(41),
                almacen,
                new RegistroProcesadoresSerializacionResultadosComandoFake(true),
                ResultadoComando.Exito(salidaInvalida));

            Resultado<IResultadoComandoContexto> resultado = await servicio.EsperarResultadoAsync(
                CrearReferencia(),
                CancellationToken.None);

            Assert.False(resultado.Ok);
            Assert.Null(resultado.Res);
            Assert.Contains("IResultadoComandoContexto", resultado.Error?.Mensaje);
        }
    }

    [Fact]
    public async Task EsperarResultado_SalidaNulaEnMemoriaYRecuperacionDurable_DebeFallarSimetricamente()
    {
        AlmacenColaComandosFake almacenMemoria = new()
        {
            Persistido = new ResultadoComandoPersistido
            {
                ComandoId = 41,
                Estado = "pendiente"
            }
        };
        ColaComandosMemoriaFake colaMemoria = new(41)
        {
            ResultadoEsperado = ResultadoComando.Exito(null)
        };
        EjecutorComandoLineaComandoServicio servicioMemoria = CrearServicio(
            colaMemoria,
            almacenMemoria,
            new RegistroProcesadoresSerializacionResultadosComandoFake(true));

        Resultado<IResultadoComandoContexto> resultadoMemoria = await servicioMemoria.EsperarResultadoAsync(
            CrearReferencia(),
            CancellationToken.None);

        AlmacenColaComandosFake almacenDurable = new()
        {
            Persistido = new ResultadoComandoPersistido
            {
                ComandoId = 41,
                Estado = "completado",
                PayloadResultado = new PayloadResultadoComando()
            }
        };
        EjecutorComandoLineaComandoServicio servicioDurable = CrearServicio(
            new ColaComandosMemoriaFake(41),
            almacenDurable,
            new RegistroProcesadoresSerializacionResultadosComandoFake(true),
            ResultadoComando.Exito(null));

        Resultado<IResultadoComandoContexto> resultadoDurable = await servicioDurable.EsperarResultadoAsync(
            CrearReferencia(),
            CancellationToken.None);

        Assert.False(resultadoMemoria.Ok);
        Assert.Null(resultadoMemoria.Res);
        Assert.False(string.IsNullOrWhiteSpace(resultadoMemoria.Error?.Mensaje));

        Assert.False(resultadoDurable.Ok);
        Assert.Null(resultadoDurable.Res);
        Assert.False(string.IsNullOrWhiteSpace(resultadoDurable.Error?.Mensaje));

        Assert.Equal(resultadoMemoria.Error?.Mensaje, resultadoDurable.Error?.Mensaje);
    }

    private static EjecutorComandoLineaComandoServicio CrearServicio(
        ColaComandosMemoriaFake cola,
        AlmacenColaComandosFake almacen,
        RegistroProcesadoresSerializacionResultadosComandoFake registro,
        ResultadoComando? resultado = null)
    {
        return new EjecutorComandoLineaComandoServicio(
            cola,
            almacen,
            new ResultadosComandosFake { Resultado = resultado },
            registro);
    }

    private static SolicitudEjecutarComandoContexto CrearSolicitud(
        string? telefonoOrigen = null,
        IReadOnlyDictionary<string, string>? parametros = null)
    {
        IReadOnlyDictionary<string, string> parametrosSolicitud = parametros
            ?? new Dictionary<string, string>
            {
                ["pedido"] = "54013"
            };

        return new SolicitudEjecutarComandoContexto
        {
            Solicitud = new()
            {
                TelefonoOrigen = telefonoOrigen
            },
            Comando = new ComandoContexto
            {
                Codigo = "pedido consultar",
                Autorizado = true,
                Parametros = parametrosSolicitud.Keys.ToDictionary(
                    nombre => nombre,
                    nombre => $"Descripcion de {nombre}",
                    StringComparer.Ordinal)
            },
            Parametros = parametrosSolicitud
        };
    }

    private static ReferenciaEjecucionComandoContexto CrearReferencia()
    {
        return new ReferenciaEjecucionComandoContexto
        {
            Proveedor = "lineacomando",
            IdentificadorExterno = "41"
        };
    }

    private sealed class ColaComandosMemoriaFake : IColaComandosMemoria
    {
        private readonly long comandoId;

        public ColaComandosMemoriaFake(long comandoId)
        {
            this.comandoId = comandoId;
        }

        public int Encolados { get; private set; }
        public SolicitudComando? SolicitudRecibida { get; private set; }
        public ResultadoComando ResultadoEsperado { get; set; } = ResultadoComando.Exito("resultado");

        public Task CargarPendientesDesdeBaseDatosAsync(CancellationToken token = default)
        {
            return Task.CompletedTask;
        }

        public Task<ComandoEncolado> EncolarAsync(SolicitudComando solicitud, CancellationToken token = default)
        {
            Encolados++;
            SolicitudRecibida = solicitud;
            return Task.FromResult(new ComandoEncolado
            {
                ComandoId = comandoId,
                Resultado = Task.FromResult(ResultadoComando.Exito("resultado"))
            });
        }

        public Task<ComandoEncolado> EsperarComandoAsync(long id, CancellationToken token = default)
        {
            return Task.FromResult(new ComandoEncolado
            {
                ComandoId = id,
                Resultado = Task.FromResult(ResultadoEsperado)
            });
        }

        public async IAsyncEnumerable<ComandoEnCola> LeerAsync(
            [EnumeratorCancellation] CancellationToken token = default)
        {
            await Task.CompletedTask;
            yield break;
        }

        public void CompletarResultado(long id, ResultadoComando resultado)
        {
        }
    }

    private sealed class AlmacenColaComandosFake : IAlmacenColaComandos
    {
        public ResultadoComandoPersistido? Persistido { get; set; }
        public long? IDAbandonado { get; private set; }
        public ResultadoComando? ResultadoAbandono { get; private set; }

        public Task<long> EncolarAsync(ComandoEnCola comando, CancellationToken token = default)
        {
            return Task.FromResult(comando.Id);
        }

        public Task<IEnumerable<ComandoEnCola>> ObtenerComandosPendientesAsync(
            int tamanioLote = 50,
            CancellationToken token = default)
        {
            return Task.FromResult<IEnumerable<ComandoEnCola>>([]);
        }

        public Task<IEnumerable<ComandoEnCola>> MarcarComandosProcesandoAsync(
            long[] ids,
            CancellationToken token = default)
        {
            return Task.FromResult<IEnumerable<ComandoEnCola>>([]);
        }

        public Task<bool> MarcarComoProcesadoAsync(
            long comandoId,
            ResultadoComando resultado,
            CancellationToken token = default)
        {
            IDAbandonado = comandoId;
            ResultadoAbandono = resultado;
            return Task.FromResult(true);
        }

        public Task<bool> MarcarComoProcesadoAsync(
            long comandoId,
            ResultadoComando resultado,
            PayloadResultadoComando? payloadResultado,
            CancellationToken token = default)
        {
            return MarcarComoProcesadoAsync(comandoId, resultado, token);
        }

        public Task<ResultadoComandoPersistido?> ObtenerResultadoPersistidoAsync(
            long comandoId,
            CancellationToken token = default)
        {
            return Task.FromResult(Persistido);
        }

        public Task ActualizarFechaLeidoAsync(long[] ids, CancellationToken token = default)
        {
            return Task.CompletedTask;
        }

        public Task RenovarLatidoProcesamientoAsync(long[] ids, CancellationToken token = default)
        {
            return Task.CompletedTask;
        }

        public Task<IEnumerable<ComandoEnCola>> MarcarComandosInterrumpidosPorReinicioAsync(
            CancellationToken token = default)
        {
            return Task.FromResult<IEnumerable<ComandoEnCola>>([]);
        }
    }

    private sealed class ResultadosComandosFake : IResultadosComandos
    {
        public ResultadoComando? Resultado { get; set; } = ResultadoComando.Exito("resultado");

        public Task<ResultadoComando?> ObtenerResultadoAsync(long comandoId, CancellationToken token = default)
        {
            return Task.FromResult(Resultado);
        }
    }

    private sealed class RegistroProcesadoresSerializacionResultadosComandoFake
        : IRegistroProcesadoresSerializacionResultadosComando
    {
        private readonly IProcesadorResultadoComando? procesador;

        public RegistroProcesadoresSerializacionResultadosComandoFake(bool tieneProcesador)
        {
            procesador = tieneProcesador ? new ProcesadorResultadoComandoFake() : null;
        }

        public void Registrar(string rutaComando, IProcesadorResultadoComando procesadorResultado)
        {
        }

        public IProcesadorResultadoComando? ObtenerPorRutaComando(string rutaComando)
        {
            return procesador;
        }

        public IProcesadorResultadoComando? ObtenerPorTipoVersion(string tipo, int version)
        {
            return procesador;
        }
    }

    private sealed class ProcesadorResultadoComandoFake : IProcesadorResultadoComando
    {
        public string Tipo => "prueba";
        public int Version => 1;
        public string Formato => "json";

        public Task<string?> SerializarAsync(object? salida, CancellationToken token = default)
        {
            return Task.FromResult<string?>(salida?.ToString());
        }

        public Task<object?> DeserializarAsync(string? contenido, CancellationToken token = default)
        {
            return Task.FromResult<object?>(contenido);
        }
    }
}
