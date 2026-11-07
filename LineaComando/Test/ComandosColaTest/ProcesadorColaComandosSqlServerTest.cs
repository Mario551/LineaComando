using Dapper;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using ComandosColaTest.Helpers;
using PER.Comandos.LineaComandos.Cola.Almacen;
using PER.Comandos.LineaComandos.Cola.Colas;
using PER.Comandos.LineaComandos.Cola.Notificaciones;
using PER.Comandos.LineaComandos.FactoriaComandos;
using PER.Comandos.LineaComandos.Cola.Procesadores;
using PER.Comandos.LineaComandos.Cola.Registro;
using PER.Comandos.LineaComandos.Registro;

namespace ComandosColaTest
{
    public class ProcesadorColaComandosSqlServerTest : BaseIntegracionSqlServerTest
    {
        private RegistroComandosSqlServer<string, ResultadoComando> _registro = null!;
        private readonly ILogger<ProcesadorColaComandos> _logger = NullLogger<ProcesadorColaComandos>.Instance;
        private readonly PublicadorNotificacionEjecucionComandosPrueba _publicadorNotificaciones = new();
        private static readonly TimeSpan UmbralLargaDuracion = TimeSpan.FromSeconds(30);
        private const int MaxTareasLargaDuracion = 10;

        protected override string PrefijoTest => "procesador_cola_sql_";

        public override async ValueTask InitializeAsync()
        {
            await base.InitializeAsync();
            _registro = new RegistroComandosSqlServer<string, ResultadoComando>(ConnectionString, Esquema);
        }

        private IServiceScopeFactory CrearServiceScopeFactory(
            IFactoriaAbstractaComandos<string, ResultadoComando> factoria)
        {
            ServiceCollection services = new ServiceCollection();
            services.AddScoped<IAlmacenColaComandos>(sp => new AlmacenColaComandosSqlServer(ConnectionString, Esquema));
            services.AddSingleton(factoria);

            ServiceProvider provider = services.BuildServiceProvider();
            return provider.GetRequiredService<IServiceScopeFactory>();
        }

        private async Task<IFactoriaAbstractaComandos<string, ResultadoComando>> ConstruirFactoriaAsync(
            string ruta)
        {
            string nombreFactoria = ruta.Split(' ', StringSplitOptions.RemoveEmptyEntries)[0];
            FactoriaAbstractaComandos<string, ResultadoComando> factoria = new(
                [new FactoriaComandos<string, ResultadoComando>(nombreFactoria)]);
            await _registro.ConstruirFactoriaAsync(factoria);
            return factoria;
        }

        private static IColaComandosMemoria CrearColaComandosMemoria(IServiceScopeFactory serviceScopeFactory)
        {
            return new ColaComandosMemoria(
                serviceScopeFactory,
                NullLogger<ColaComandosMemoria>.Instance);
        }

        [Fact]
        public void Constructor_MaxParalelismoMenorOIgualACero_DebeLanzarExcepcion()
        {
            IFactoriaAbstractaComandos<string, ResultadoComando> factoria =
                new FactoriaAbstractaComandos<string, ResultadoComando>([]);
            IServiceScopeFactory scopeFactory = CrearServiceScopeFactory(factoria);

            ArgumentException excepcion = Assert.Throws<ArgumentException>(() =>
                new ProcesadorColaComandos(
                    scopeFactory,
                    CrearColaComandosMemoria(scopeFactory),
                    _publicadorNotificaciones,
                    0,
                    UmbralLargaDuracion,
                    MaxTareasLargaDuracion,
                    _logger));

            Assert.Contains("máximo paralelismo", excepcion.Message.ToLower());
        }

        [Fact]
        public void Constructor_ColaComandosMemoriaNula_DebeLanzarExcepcion()
        {
            IFactoriaAbstractaComandos<string, ResultadoComando> factoria =
                new FactoriaAbstractaComandos<string, ResultadoComando>([]);
            IServiceScopeFactory scopeFactory = CrearServiceScopeFactory(factoria);

            Assert.Throws<ArgumentNullException>(() =>
                new ProcesadorColaComandos(
                    scopeFactory,
                    null!,
                    _publicadorNotificaciones,
                    1,
                    UmbralLargaDuracion,
                    MaxTareasLargaDuracion,
                    _logger));
        }

        [Fact]
        public void Constructor_ScopeFactoryNulo_DebeLanzarExcepcion()
        {
            IFactoriaAbstractaComandos<string, ResultadoComando> factoria =
                new FactoriaAbstractaComandos<string, ResultadoComando>([]);
            IServiceScopeFactory scopeFactory = CrearServiceScopeFactory(factoria);

            Assert.Throws<ArgumentNullException>(() =>
                new ProcesadorColaComandos(
                    null!,
                    CrearColaComandosMemoria(scopeFactory),
                    _publicadorNotificaciones,
                    1,
                    UmbralLargaDuracion,
                    MaxTareasLargaDuracion,
                    _logger));
        }

        [Fact]
        public async Task StartAsync_ConCancelacion_DebeTerminarCorrectamente()
        {
            IFactoriaAbstractaComandos<string, ResultadoComando> factoria =
                new FactoriaAbstractaComandos<string, ResultadoComando>([]);
            IServiceScopeFactory scopeFactory = CrearServiceScopeFactory(factoria);
            ProcesadorColaComandos procesador = new ProcesadorColaComandos(
                scopeFactory,
                CrearColaComandosMemoria(scopeFactory),
                _publicadorNotificaciones,
                1,
                UmbralLargaDuracion,
                MaxTareasLargaDuracion,
                _logger);

            // Esta prueba verifica específicamente la finalización ante cancelación:
            // conserva el margen fijo como parte de su intención.
            using CancellationTokenSource cts = new CancellationTokenSource();
            cts.CancelAfter(TimeSpan.FromMilliseconds(200));

            await procesador.StartAsync(cts.Token);
        }

        [Fact]
        public async Task StartAsync_ConComandoPendiente_DebeEjecutarComando()
        {
            string ruta = PrefijoTest + "comando simple";
            MetadatosComando metadatos = new MetadatosComando { RutaComando = ruta };
            ComandoPrueba comandoPrueba = new ComandoPrueba("Ejecutado por procesador");
            Nodo<string, ResultadoComando> nodo = new Nodo<string, ResultadoComando>(comandoPrueba);
            await _registro.RegistrarComandoAsync(metadatos, nodo);

            IFactoriaAbstractaComandos<string, ResultadoComando> factoria =
                await ConstruirFactoriaAsync(ruta);

            AlmacenColaComandosSqlServer almacen = new AlmacenColaComandosSqlServer(ConnectionString, Esquema);
            ComandoEnCola comandoEnCola = new ComandoEnCola
            {
                RutaComando = ruta,
                FechaCreacion = DateTime.Now,
                Estado = "pendiente",
                Intentos = 0
            };

            long comandoId = await almacen.EncolarAsync(comandoEnCola);

            IServiceScopeFactory scopeFactory = CrearServiceScopeFactory(factoria);
            ProcesadorColaComandos procesador = new ProcesadorColaComandos(
                scopeFactory,
                CrearColaComandosMemoria(scopeFactory),
                _publicadorNotificaciones,
                1,
                UmbralLargaDuracion,
                MaxTareasLargaDuracion,
                _logger);

            using CancellationTokenSource cts = new CancellationTokenSource();
            Task tareaProcesador = procesador.StartAsync(cts.Token);

            try
            {
                await SondeoBaseDatos.EsperarHastaAsync(
                    async () =>
                    {
                        using Microsoft.Data.SqlClient.SqlConnection conexionSondeo = CrearConexion();
                        await conexionSondeo.OpenAsync();

                        string? estado = await conexionSondeo.ExecuteScalarAsync<string>(
                            $"SELECT estado FROM {Nombres.ColaComandos} WHERE id = @Id",
                            new { Id = comandoId });

                        return estado == "completado";
                    },
                    $"que el comando {comandoId} figure como 'completado'");
            }
            finally
            {
                cts.Cancel();
                await tareaProcesador;
            }

            Assert.Equal(1, comandoPrueba.Ejecuciones);

            using Microsoft.Data.SqlClient.SqlConnection connection = CrearConexion();
            await connection.OpenAsync();

            dynamic comandoDb = await connection.QuerySingleAsync<dynamic>(
                $"SELECT * FROM {Nombres.ColaComandos} WHERE id = @Id",
                new { Id = comandoId });

            Assert.Equal("completado", (string)comandoDb.estado);
        }

        [Fact]
        public async Task StartAsync_ConComandoQueFalla_DebeMarcarComoFallido()
        {
            string ruta = PrefijoTest + "comando fallido";
            MetadatosComando metadatos = new MetadatosComando { RutaComando = ruta };
            Nodo<string, ResultadoComando> nodo = new Nodo<string, ResultadoComando>(new ComandoPrueba("", deberiaFallar: true));
            await _registro.RegistrarComandoAsync(metadatos, nodo);

            IFactoriaAbstractaComandos<string, ResultadoComando> factoria =
                await ConstruirFactoriaAsync(ruta);

            AlmacenColaComandosSqlServer almacen = new AlmacenColaComandosSqlServer(ConnectionString, Esquema);
            ComandoEnCola comandoEnCola = new ComandoEnCola
            {
                RutaComando = ruta,
                FechaCreacion = DateTime.Now,
                Estado = "pendiente",
                Intentos = 0
            };

            long comandoId = await almacen.EncolarAsync(comandoEnCola);

            IServiceScopeFactory scopeFactory = CrearServiceScopeFactory(factoria);
            ProcesadorColaComandos procesador = new ProcesadorColaComandos(
                scopeFactory,
                CrearColaComandosMemoria(scopeFactory),
                _publicadorNotificaciones,
                1,
                UmbralLargaDuracion,
                MaxTareasLargaDuracion,
                _logger);

            using CancellationTokenSource cts = new CancellationTokenSource();
            Task tareaProcesador = procesador.StartAsync(cts.Token);

            try
            {
                await SondeoBaseDatos.EsperarHastaAsync(
                    async () =>
                    {
                        using Microsoft.Data.SqlClient.SqlConnection conexionSondeo = CrearConexion();
                        await conexionSondeo.OpenAsync();

                        string? estado = await conexionSondeo.ExecuteScalarAsync<string>(
                            $"SELECT estado FROM {Nombres.ColaComandos} WHERE id = @Id",
                            new { Id = comandoId });

                        return estado == "fallido";
                    },
                    $"que el comando {comandoId} figure como 'fallido'");
            }
            finally
            {
                cts.Cancel();
                await tareaProcesador;
            }

            using Microsoft.Data.SqlClient.SqlConnection connection = CrearConexion();
            await connection.OpenAsync();

            dynamic comandoDb = await connection.QuerySingleAsync<dynamic>(
                $"SELECT * FROM {Nombres.ColaComandos} WHERE id = @Id",
                new { Id = comandoId });

            Assert.Equal("fallido", (string)comandoDb.estado);
            Assert.Contains("Error simulado", (string)comandoDb.mensaje_error);
        }

        [Fact]
        public async Task StartAsync_ConMultiplesComandos_DebeProcesarTodos()
        {
            string ruta = PrefijoTest + "multiples comandos";
            MetadatosComando metadatos = new MetadatosComando { RutaComando = ruta };
            ComandoPrueba comandoPrueba = new ComandoPrueba();
            Nodo<string, ResultadoComando> nodo = new Nodo<string, ResultadoComando>(comandoPrueba);
            await _registro.RegistrarComandoAsync(metadatos, nodo);

            IFactoriaAbstractaComandos<string, ResultadoComando> factoria =
                await ConstruirFactoriaAsync(ruta);

            AlmacenColaComandosSqlServer almacen = new AlmacenColaComandosSqlServer(ConnectionString, Esquema);
            int cantidadComandos = 5;
            for (int i = 0; i < cantidadComandos; i++)
            {
                ComandoEnCola comandoEnCola = new ComandoEnCola
                {
                    RutaComando = ruta,
                    Argumentos = $"--index={i}",
                    FechaCreacion = DateTime.Now.AddMilliseconds(i * 10),
                    Estado = "pendiente",
                    Intentos = 0
                };
                await almacen.EncolarAsync(comandoEnCola);
            }

            IServiceScopeFactory scopeFactory = CrearServiceScopeFactory(factoria);
            ProcesadorColaComandos procesador = new ProcesadorColaComandos(
                scopeFactory,
                CrearColaComandosMemoria(scopeFactory),
                _publicadorNotificaciones,
                2,
                UmbralLargaDuracion,
                MaxTareasLargaDuracion,
                _logger);

            using CancellationTokenSource cts = new CancellationTokenSource();
            Task tareaProcesador = procesador.StartAsync(cts.Token);

            try
            {
                await SondeoBaseDatos.EsperarHastaAsync(
                    async () =>
                    {
                        using Microsoft.Data.SqlClient.SqlConnection conexionSondeo = CrearConexion();
                        await conexionSondeo.OpenAsync();

                        int completadosSondeo = await conexionSondeo.ExecuteScalarAsync<int>(
                            $"SELECT COUNT(*) FROM {Nombres.ColaComandos} WHERE estado = 'completado' AND ruta_comando = @Ruta",
                            new { Ruta = ruta });

                        return completadosSondeo == cantidadComandos;
                    },
                    $"que los {cantidadComandos} comandos de '{ruta}' figuren como 'completado'");
            }
            finally
            {
                cts.Cancel();
                await tareaProcesador;
            }

            Assert.Equal(cantidadComandos, comandoPrueba.Ejecuciones);

            using Microsoft.Data.SqlClient.SqlConnection connection = CrearConexion();
            await connection.OpenAsync();

            int completados = await connection.ExecuteScalarAsync<int>(
                $"SELECT COUNT(*) FROM {Nombres.ColaComandos} WHERE estado = 'completado' AND ruta_comando = @Ruta",
                new { Ruta = ruta });

            Assert.Equal(cantidadComandos, completados);
        }

        [Fact]
        public async Task EncolarAsync_ConComandoNoRegistrado_DebeLanzarExcepcion()
        {
            string ruta = PrefijoTest + "comando no registrado";

            AlmacenColaComandosSqlServer almacen = new AlmacenColaComandosSqlServer(ConnectionString, Esquema);
            ComandoEnCola comandoEnCola = new ComandoEnCola
            {
                RutaComando = ruta,
                FechaCreacion = DateTime.Now,
                Estado = "pendiente",
                Intentos = 0
            };

            InvalidOperationException excepcion = await Assert.ThrowsAsync<InvalidOperationException>(
                () => almacen.EncolarAsync(comandoEnCola));

            Assert.Contains("no está registrado", excepcion.Message);
        }

        [Fact]
        public async Task StartAsync_ConParalelismoLimitado_DebeRespetarLimite()
        {
            string ruta = PrefijoTest + "paralelismo test";
            MetadatosComando metadatos = new MetadatosComando { RutaComando = ruta };
            Nodo<string, ResultadoComando> nodo = new Nodo<string, ResultadoComando>(new ComandoPrueba("OK", tiempoEjecucionMs: 100));
            await _registro.RegistrarComandoAsync(metadatos, nodo);

            IFactoriaAbstractaComandos<string, ResultadoComando> factoria =
                await ConstruirFactoriaAsync(ruta);

            AlmacenColaComandosSqlServer almacen = new AlmacenColaComandosSqlServer(ConnectionString, Esquema);
            int cantidadComandos = 4;
            for (int i = 0; i < cantidadComandos; i++)
            {
                ComandoEnCola comandoEnCola = new ComandoEnCola
                {
                    RutaComando = ruta,
                    FechaCreacion = DateTime.Now,
                    Estado = "pendiente",
                    Intentos = 0
                };
                await almacen.EncolarAsync(comandoEnCola);
            }

            IServiceScopeFactory scopeFactory = CrearServiceScopeFactory(factoria);
            ProcesadorColaComandos procesador = new ProcesadorColaComandos(
                scopeFactory,
                CrearColaComandosMemoria(scopeFactory),
                _publicadorNotificaciones,
                2,
                UmbralLargaDuracion,
                MaxTareasLargaDuracion,
                _logger);

            using CancellationTokenSource cts = new CancellationTokenSource();
            Task tareaProcesador = procesador.StartAsync(cts.Token);

            try
            {
                await SondeoBaseDatos.EsperarHastaAsync(
                    async () =>
                    {
                        using Microsoft.Data.SqlClient.SqlConnection conexionSondeo = CrearConexion();
                        await conexionSondeo.OpenAsync();

                        int completadosSondeo = await conexionSondeo.ExecuteScalarAsync<int>(
                            $"SELECT COUNT(*) FROM {Nombres.ColaComandos} WHERE estado = 'completado' AND ruta_comando = @Ruta",
                            new { Ruta = ruta });

                        return completadosSondeo == cantidadComandos;
                    },
                    $"que los {cantidadComandos} comandos de '{ruta}' figuren como 'completado'");
            }
            finally
            {
                cts.Cancel();
                await tareaProcesador;
            }

            using Microsoft.Data.SqlClient.SqlConnection connection = CrearConexion();
            await connection.OpenAsync();

            int completados = await connection.ExecuteScalarAsync<int>(
                $"SELECT COUNT(*) FROM {Nombres.ColaComandos} WHERE estado = 'completado' AND ruta_comando = @Ruta",
                new { Ruta = ruta });

            Assert.Equal(cantidadComandos, completados);
        }

        [Fact]
        public async Task StartAsync_ApagadoTrasEjecutar_DebeGuardarCompletadoYNoReejecutar()
        {
            var ruta = PrefijoTest + "apagado tras ejecutar";
            var comando = new ComandoPruebaConSenal();
            await _registro.RegistrarComandoAsync(
                new MetadatosComando { RutaComando = ruta },
                new Nodo<string, ResultadoComando>(comando), TestContext.Current.CancellationToken);

            var factoria = await ConstruirFactoriaAsync(ruta);
            var almacen = new AlmacenColaComandosSqlServer(ConnectionString, Esquema);
            long comandoId = await almacen.EncolarAsync(new ComandoEnCola
            {
                RutaComando = ruta,
                FechaCreacion = DateTime.Now,
                Estado = "pendiente",
                Intentos = 0
            }, TestContext.Current.CancellationToken);

            var scopeFactory = CrearServiceScopeFactory(factoria);
            var procesador = new ProcesadorColaComandos(
                scopeFactory,
                CrearColaComandosMemoria(scopeFactory),
                _publicadorNotificaciones,
                1,
                UmbralLargaDuracion,
                MaxTareasLargaDuracion,
                _logger,
                CrearOpcionesPrueba());

            using var cts = new CancellationTokenSource();
            Task tareaProcesador = procesador.StartAsync(cts.Token);

            try
            {
                await comando.EsperarEjecutadoAsync().WaitAsync(
                    TimeSpan.FromSeconds(10),
                    TestContext.Current.CancellationToken);

                cts.Cancel();
                comando.Continuar();

                await tareaProcesador.WaitAsync(
                    TimeSpan.FromSeconds(15),
                    TestContext.Current.CancellationToken);
            }
            finally
            {
                cts.Cancel();
            }

            await SondeoBaseDatos.EsperarHastaAsync(
                async () => await ObtenerEstadoAsync(comandoId) == "completado",
                $"que el comando {comandoId} figure como 'completado' tras el apagado");

            Assert.Equal(1, comando.Ejecuciones);

            using var segundoCts = new CancellationTokenSource();
            var colaSegunda = new ColaComandosMemoriaObservable(CrearColaComandosMemoria(scopeFactory));
            var segundoProcesador = new ProcesadorColaComandos(
                scopeFactory,
                colaSegunda,
                _publicadorNotificaciones,
                1,
                UmbralLargaDuracion,
                MaxTareasLargaDuracion,
                _logger,
                CrearOpcionesPrueba());

            Task tareaSegundoProcesador = segundoProcesador.StartAsync(segundoCts.Token);
            await colaSegunda.EsperarPendientesCargadosAsync().WaitAsync(
                TimeSpan.FromSeconds(10),
                TestContext.Current.CancellationToken);
            segundoCts.Cancel();
            await tareaSegundoProcesador.WaitAsync(
                TimeSpan.FromSeconds(15),
                TestContext.Current.CancellationToken);

            Assert.Equal(1, comando.Ejecuciones);
        }

        [Fact]
        public async Task StartAsync_ApagadoAMitad_DebeMarcarFallidoInterrumpido()
        {
            var ruta = PrefijoTest + "apagado a mitad";
            var comando = new ComandoPrueba("", tiempoEjecucionMs: 30_000);
            await _registro.RegistrarComandoAsync(
                new MetadatosComando { RutaComando = ruta },
                new Nodo<string, ResultadoComando>(comando), TestContext.Current.CancellationToken);

            var factoria = await ConstruirFactoriaAsync(ruta);
            var almacen = new AlmacenColaComandosSqlServer(ConnectionString, Esquema);
            long comandoId = await almacen.EncolarAsync(new ComandoEnCola
            {
                RutaComando = ruta,
                FechaCreacion = DateTime.Now,
                Estado = "pendiente",
                Intentos = 0
            }, TestContext.Current.CancellationToken);

            var scopeFactory = CrearServiceScopeFactory(factoria);
            var procesador = new ProcesadorColaComandos(
                scopeFactory,
                CrearColaComandosMemoria(scopeFactory),
                _publicadorNotificaciones,
                1,
                UmbralLargaDuracion,
                MaxTareasLargaDuracion,
                _logger,
                CrearOpcionesPrueba());

            using var cts = new CancellationTokenSource();
            Task tareaProcesador = procesador.StartAsync(cts.Token);

            await SondeoBaseDatos.EsperarHastaAsync(
                async () => await ObtenerEstadoAsync(comandoId) == "procesando",
                $"que el comando {comandoId} figure como 'procesando'");

            cts.Cancel();
            await tareaProcesador.WaitAsync(
                TimeSpan.FromSeconds(15),
                TestContext.Current.CancellationToken);

            await SondeoBaseDatos.EsperarHastaAsync(
                async () => await ObtenerEstadoAsync(comandoId) == "fallido",
                $"que el comando interrumpido {comandoId} figure como 'fallido'");

            var fila = await ObtenerComandoAsync(comandoId);
            Assert.Contains("Interrumpido por apagado del servicio", (string)fila.mensaje_error);
            Assert.Equal(1, (int)fila.intentos);
            Assert.Equal(1, comando.Ejecuciones);
            Assert.Contains(
                _publicadorNotificaciones.Notificaciones,
                notificacion => notificacion.ComandoId == comandoId
                    && notificacion.Tipo == NotificacionEjecucionComandoTipo.Interrumpida);
        }

        [Fact]
        public async Task StartAsync_ComandoLargo_DebeRenovarLatidoYNoSerAbandonadoPorOtroProcesador()
        {
            var ruta = PrefijoTest + "comando largo latido";
            var comando = new ComandoPrueba("", tiempoEjecucionMs: 2_500);
            await _registro.RegistrarComandoAsync(
                new MetadatosComando { RutaComando = ruta },
                new Nodo<string, ResultadoComando>(comando), TestContext.Current.CancellationToken);

            var factoria = await ConstruirFactoriaAsync(ruta);
            var almacen = new AlmacenColaComandosSqlServer(ConnectionString, Esquema);
            long comandoId = await almacen.EncolarAsync(new ComandoEnCola
            {
                RutaComando = ruta,
                FechaCreacion = DateTime.Now,
                Estado = "pendiente",
                Intentos = 0
            }, TestContext.Current.CancellationToken);

            var opciones = CrearOpcionesPrueba(
                plazo: TimeSpan.FromSeconds(1.5),
                intervaloLatido: TimeSpan.FromMilliseconds(100));
            var scopeFactory = CrearServiceScopeFactory(factoria);
            var procesador = new ProcesadorColaComandos(
                scopeFactory,
                CrearColaComandosMemoria(scopeFactory),
                _publicadorNotificaciones,
                1,
                UmbralLargaDuracion,
                MaxTareasLargaDuracion,
                _logger,
                opciones);

            using var cts = new CancellationTokenSource();
            Task tareaProcesador = procesador.StartAsync(cts.Token);

            try
            {
                await SondeoBaseDatos.EsperarHastaAsync(
                    async () => await ObtenerEstadoAsync(comandoId) == "procesando",
                    $"que el comando largo {comandoId} figure como 'procesando'");

                DateTime latidoAntiguo = await EnvejecerLatidoAsync(comandoId, minutos: 10);

                await SondeoBaseDatos.EsperarHastaAsync(
                    async () =>
                    {
                        DateTime? latidoActual = await ObtenerLatidoAsync(comandoId);
                        return latidoActual is not null && latidoActual > latidoAntiguo;
                    },
                    $"que el latido del comando {comandoId} se renueve");

                using var segundoCts = new CancellationTokenSource();
                var segundoProcesador = new ProcesadorColaComandos(
                    scopeFactory,
                    CrearColaComandosMemoria(scopeFactory),
                    _publicadorNotificaciones,
                    1,
                    UmbralLargaDuracion,
                    MaxTareasLargaDuracion,
                    _logger,
                    opciones);

                Task tareaSegundoProcesador = segundoProcesador.StartAsync(segundoCts.Token);

                await SondeoBaseDatos.EsperarHastaAsync(
                    async () => await ObtenerEstadoAsync(comandoId) == "completado",
                    $"que el comando largo {comandoId} figure como 'completado'");

                segundoCts.Cancel();
                await tareaSegundoProcesador.WaitAsync(
                    TimeSpan.FromSeconds(15),
                    TestContext.Current.CancellationToken);

                Assert.Equal(1, comando.Ejecuciones);
            }
            finally
            {
                cts.Cancel();
                await tareaProcesador.WaitAsync(
                    TimeSpan.FromSeconds(15),
                    TestContext.Current.CancellationToken);
            }
        }

        [Fact]
        public async Task StartAsync_ComandoAbandonadoAlArrancar_DebeMarcarFallidoYNoEjecutar()
        {
            var ruta = PrefijoTest + "abandonado al arrancar";
            var comando = new ComandoPrueba();
            await _registro.RegistrarComandoAsync(
                new MetadatosComando { RutaComando = ruta },
                new Nodo<string, ResultadoComando>(comando), TestContext.Current.CancellationToken);

            var factoria = await ConstruirFactoriaAsync(ruta);
            var almacen = new AlmacenColaComandosSqlServer(ConnectionString, Esquema);
            long comandoId = await almacen.EncolarAsync(new ComandoEnCola
            {
                RutaComando = ruta,
                FechaCreacion = DateTime.Now,
                Estado = "pendiente",
                Intentos = 0
            }, TestContext.Current.CancellationToken);
            await EstablecerProcesandoAsync(comandoId, minutosLatido: 10);

            var scopeFactory = CrearServiceScopeFactory(factoria);
            var procesador = new ProcesadorColaComandos(
                scopeFactory,
                CrearColaComandosMemoria(scopeFactory),
                _publicadorNotificaciones,
                1,
                UmbralLargaDuracion,
                MaxTareasLargaDuracion,
                _logger,
                CrearOpcionesPrueba(plazo: TimeSpan.FromSeconds(2)));

            using var cts = new CancellationTokenSource();
            Task tareaProcesador = procesador.StartAsync(cts.Token);

            try
            {
                await SondeoBaseDatos.EsperarHastaAsync(
                    async () => await ObtenerEstadoAsync(comandoId) == "fallido",
                    $"que el comando abandonado {comandoId} figure como 'fallido'");
            }
            finally
            {
                cts.Cancel();
                await tareaProcesador.WaitAsync(
                    TimeSpan.FromSeconds(15),
                    TestContext.Current.CancellationToken);
            }

            var fila = await ObtenerComandoAsync(comandoId);
            Assert.Contains("Abandonado", (string)fila.mensaje_error);
            Assert.Equal(1, (int)fila.intentos);
            Assert.Equal(0, comando.Ejecuciones);
            Assert.Contains(
                _publicadorNotificaciones.Notificaciones,
                notificacion => notificacion.ComandoId == comandoId
                    && notificacion.Tipo == NotificacionEjecucionComandoTipo.Fallida);
        }

        [Fact]
        public async Task StartAsync_ComandoProcesandoConLatidoReciente_DebeMarcarseFallidoEnComprobacionDiferida()
        {
            var ruta = PrefijoTest + "abandonado diferido";
            var comando = new ComandoPrueba();
            await _registro.RegistrarComandoAsync(
                new MetadatosComando { RutaComando = ruta },
                new Nodo<string, ResultadoComando>(comando), TestContext.Current.CancellationToken);

            var factoria = await ConstruirFactoriaAsync(ruta);
            var almacen = new AlmacenColaComandosSqlServer(ConnectionString, Esquema);
            long comandoId = await almacen.EncolarAsync(new ComandoEnCola
            {
                RutaComando = ruta,
                FechaCreacion = DateTime.Now,
                Estado = "pendiente",
                Intentos = 0
            }, TestContext.Current.CancellationToken);
            await EstablecerProcesandoAsync(comandoId, minutosLatido: 0);

            var scopeFactory = CrearServiceScopeFactory(factoria);
            var cola = new ColaComandosMemoriaObservable(CrearColaComandosMemoria(scopeFactory));
            var procesador = new ProcesadorColaComandos(
                scopeFactory,
                cola,
                _publicadorNotificaciones,
                1,
                UmbralLargaDuracion,
                MaxTareasLargaDuracion,
                _logger,
                CrearOpcionesPrueba(
                    plazo: TimeSpan.FromSeconds(1.5),
                    intervaloLatido: TimeSpan.FromSeconds(1)));

            using var cts = new CancellationTokenSource();
            Task tareaProcesador = procesador.StartAsync(cts.Token);

            try
            {
                await cola.EsperarPendientesCargadosAsync().WaitAsync(
                    TimeSpan.FromSeconds(10),
                    TestContext.Current.CancellationToken);

                // El reloj de SQL Server puede no avanzar en el entorno de pruebas:
                // se envejece el latido después del arranque para provocar el vencimiento.
                await EnvejecerLatidoAsync(comandoId, minutos: 10);

                await SondeoBaseDatos.EsperarHastaAsync(
                    async () => await ObtenerEstadoAsync(comandoId) == "fallido",
                    $"que el comando {comandoId} se marque abandonado en la comprobación diferida");
            }
            finally
            {
                cts.Cancel();
                await tareaProcesador.WaitAsync(
                    TimeSpan.FromSeconds(15),
                    TestContext.Current.CancellationToken);
            }

            var fila = await ObtenerComandoAsync(comandoId);
            Assert.Contains("Abandonado", (string)fila.mensaje_error);
            Assert.Equal(1, (int)fila.intentos);
            Assert.Equal(0, comando.Ejecuciones);
            Assert.Contains(
                _publicadorNotificaciones.Notificaciones,
                notificacion => notificacion.ComandoId == comandoId
                    && notificacion.Tipo == NotificacionEjecucionComandoTipo.Fallida);
        }

        private static OpcionesProcesadorColaComandos CrearOpcionesPrueba(
            TimeSpan? plazo = null,
            TimeSpan? intervaloLatido = null)
        {
            return new OpcionesProcesadorColaComandos
            {
                PlazoAbandono = plazo ?? TimeSpan.FromSeconds(2),
                IntervaloLatido = intervaloLatido ?? TimeSpan.FromMilliseconds(100),
                LimiteIntentoGuardado = TimeSpan.FromSeconds(2),
                MaxIntentosGuardado = 3,
                EsperaReintentoGuardado = TimeSpan.FromMilliseconds(20),
                MargenComprobacionDiferida = TimeSpan.FromMilliseconds(100)
            };
        }

        private async Task<DateTime> EnvejecerLatidoAsync(long comandoId, int minutos)
        {
            using var connection = CrearConexion();
            await connection.OpenAsync();

            return await connection.ExecuteScalarAsync<DateTime>(
                $@"
                UPDATE {Nombres.ColaComandos}
                SET latido_procesamiento_comando = DATEADD(MINUTE, -@Minutos, GETDATE())
                OUTPUT inserted.latido_procesamiento_comando
                WHERE id = @Id;",
                new { Id = comandoId, Minutos = minutos });
        }

        private async Task EstablecerProcesandoAsync(long comandoId, int minutosLatido)
        {
            using var connection = CrearConexion();
            await connection.OpenAsync();

            await connection.ExecuteAsync(
                $@"
                UPDATE {Nombres.ColaComandos}
                SET estado = 'procesando',
                    fecha_leido = DATEADD(MINUTE, -@Minutos, GETDATE()),
                    latido_procesamiento_comando = DATEADD(MINUTE, -@Minutos, GETDATE()),
                    intentos = 0
                WHERE id = @Id;",
                new { Id = comandoId, Minutos = minutosLatido });
        }

        private async Task<string?> ObtenerEstadoAsync(long comandoId)
        {
            using var connection = CrearConexion();
            await connection.OpenAsync();

            return await connection.ExecuteScalarAsync<string>(
                $"SELECT estado FROM {Nombres.ColaComandos} WHERE id = @Id",
                new { Id = comandoId });
        }

        private async Task<DateTime?> ObtenerLatidoAsync(long comandoId)
        {
            using var connection = CrearConexion();
            await connection.OpenAsync();

            return await connection.ExecuteScalarAsync<DateTime?>(
                $"SELECT latido_procesamiento_comando FROM {Nombres.ColaComandos} WHERE id = @Id",
                new { Id = comandoId });
        }

        private async Task<dynamic> ObtenerComandoAsync(long comandoId)
        {
            using var connection = CrearConexion();
            await connection.OpenAsync();

            return await connection.QuerySingleAsync<dynamic>(
                $"SELECT * FROM {Nombres.ColaComandos} WHERE id = @Id",
                new { Id = comandoId });
        }
    }
}
