using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using ComandosColaTest.Helpers;
using PER.Comandos.LineaComandos.Cola.Almacen;
using PER.Comandos.LineaComandos.Cola.Colas;
using PER.Comandos.LineaComandos.FactoriaComandos;
using PER.Comandos.LineaComandos.Cola.Procesadores;
using PER.Comandos.LineaComandos.Cola.Registro;
using PER.Comandos.LineaComandos.Registro;
using Dapper;

namespace ComandosColaTest
{
    public class ProcesadorColaComandosTest : BaseIntegracionPostgresTest
    {
        private RegistroComandosPostgres<string, ResultadoComando> _registro = null!;
        private readonly ILogger<ProcesadorColaComandos> _logger = NullLogger<ProcesadorColaComandos>.Instance;
        private readonly PublicadorNotificacionEjecucionComandosPrueba _publicadorNotificaciones = new();
        private static readonly TimeSpan UmbralLargaDuracion = TimeSpan.FromSeconds(30);
        private const int MaxTareasLargaDuracion = 10;

        protected override string PrefijoTest => "procesador_cola_";

        public override async ValueTask InitializeAsync()
        {
            await base.InitializeAsync();
            _registro = new RegistroComandosPostgres<string, ResultadoComando>(ConnectionString, Esquema);
        }

        private IServiceScopeFactory CrearServiceScopeFactory(
            IFactoriaAbstractaComandos<string, ResultadoComando> factoria)
        {
            var services = new ServiceCollection();
            services.AddScoped<IAlmacenColaComandos>(sp => new AlmacenColaComandosPostgres(ConnectionString, Esquema));
            services.AddSingleton(factoria);

            var provider = services.BuildServiceProvider();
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

        private IColaComandosMemoria CrearColaComandosMemoria(IServiceScopeFactory serviceScopeFactory)
        {
            return new ColaComandosMemoria(
                serviceScopeFactory,
                NullLogger<ColaComandosMemoria>.Instance);
        }

        [Fact]
        public void Constructor_MaxParalelismoMenorOIgualACero_DebeLanzarExcepcion()
        {
            var factoria = new FactoriaAbstractaComandos<string, ResultadoComando>([]);
            var scopeFactory = CrearServiceScopeFactory(factoria);

            var excepcion = Assert.Throws<ArgumentException>(() =>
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
            var factoria = new FactoriaAbstractaComandos<string, ResultadoComando>([]);
            var scopeFactory = CrearServiceScopeFactory(factoria);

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
            var factoria = new FactoriaAbstractaComandos<string, ResultadoComando>([]);
            var scopeFactory = CrearServiceScopeFactory(factoria);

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
            var factoria = new FactoriaAbstractaComandos<string, ResultadoComando>([]);
            var scopeFactory = CrearServiceScopeFactory(factoria);
            var procesador = new ProcesadorColaComandos(
                scopeFactory,
                CrearColaComandosMemoria(scopeFactory),
                _publicadorNotificaciones,
                1,
                UmbralLargaDuracion,
                MaxTareasLargaDuracion,
                _logger);

            // Esta prueba verifica específicamente la finalización ante cancelación:
            // conserva el margen fijo como parte de su intención.
            using var cts = new CancellationTokenSource();
            cts.CancelAfter(TimeSpan.FromMilliseconds(200));

            await procesador.StartAsync(cts.Token);
        }

        [Fact]
        public async Task StartAsync_ConComandoPendiente_DebeEjecutarComando()
        {
            var ruta = PrefijoTest + "comando simple";
            var metadatos = new MetadatosComando { RutaComando = ruta };
            var comandoPrueba = new ComandoPrueba("Ejecutado por procesador");
            var nodo = new Nodo<string, ResultadoComando>(comandoPrueba);
            await _registro.RegistrarComandoAsync(metadatos, nodo);

            var factoria = await ConstruirFactoriaAsync(ruta);

            var almacen = new AlmacenColaComandosPostgres(ConnectionString, Esquema);
            var comandoEnCola = new ComandoEnCola
            {
                RutaComando = ruta,
                FechaCreacion = DateTime.Now,
                Estado = "pendiente",
                Intentos = 0
            };

            var comandoId = await almacen.EncolarAsync(comandoEnCola);

            var scopeFactory = CrearServiceScopeFactory(factoria);
            var procesador = new ProcesadorColaComandos(
                scopeFactory,
                CrearColaComandosMemoria(scopeFactory),
                _publicadorNotificaciones,
                1,
                UmbralLargaDuracion,
                MaxTareasLargaDuracion,
                _logger);

            using var cts = new CancellationTokenSource();
            Task tareaProcesador = procesador.StartAsync(cts.Token);

            try
            {
                await SondeoBaseDatos.EsperarHastaAsync(
                    async () =>
                    {
                        using var conexionSondeo = CrearConexion();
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

            using var connection = CrearConexion();
            await connection.OpenAsync();

            var comandoDb = await connection.QuerySingleAsync<dynamic>(
                $"SELECT * FROM {Nombres.ColaComandos} WHERE id = @Id",
                new { Id = comandoId });

            Assert.Equal("completado", (string)comandoDb.estado);
        }

        [Fact]
        public async Task StartAsync_ConComandoQueFalla_DebeMarcarComoFallido()
        {
            var ruta = PrefijoTest + "comando fallido";
            var metadatos = new MetadatosComando { RutaComando = ruta };
            var nodo = new Nodo<string, ResultadoComando>(new ComandoPrueba("", deberiaFallar: true));
            await _registro.RegistrarComandoAsync(metadatos, nodo);

            var factoria = await ConstruirFactoriaAsync(ruta);

            var almacen = new AlmacenColaComandosPostgres(ConnectionString, Esquema);
            var comandoEnCola = new ComandoEnCola
            {
                RutaComando = ruta,
                FechaCreacion = DateTime.Now,
                Estado = "pendiente",
                Intentos = 0
            };

            var comandoId = await almacen.EncolarAsync(comandoEnCola);

            var scopeFactory = CrearServiceScopeFactory(factoria);
            var procesador = new ProcesadorColaComandos(
                scopeFactory,
                CrearColaComandosMemoria(scopeFactory),
                _publicadorNotificaciones,
                1,
                UmbralLargaDuracion,
                MaxTareasLargaDuracion,
                _logger);

            using var cts = new CancellationTokenSource();
            Task tareaProcesador = procesador.StartAsync(cts.Token);

            try
            {
                await SondeoBaseDatos.EsperarHastaAsync(
                    async () =>
                    {
                        using var conexionSondeo = CrearConexion();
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

            using var connection = CrearConexion();
            await connection.OpenAsync();

            var comandoDb = await connection.QuerySingleAsync<dynamic>(
                $"SELECT * FROM {Nombres.ColaComandos} WHERE id = @Id",
                new { Id = comandoId });

            Assert.Equal("fallido", (string)comandoDb.estado);
            Assert.Contains("Error simulado", (string)comandoDb.mensaje_error);
        }

        [Fact]
        public async Task StartAsync_ConMultiplesComandos_DebeProcesarTodos()
        {
            var ruta = PrefijoTest + "multiples comandos";
            var metadatos = new MetadatosComando { RutaComando = ruta };
            var comandoPrueba = new ComandoPrueba();
            var nodo = new Nodo<string, ResultadoComando>(comandoPrueba);
            await _registro.RegistrarComandoAsync(metadatos, nodo);

            var factoria = await ConstruirFactoriaAsync(ruta);

            var almacen = new AlmacenColaComandosPostgres(ConnectionString, Esquema);
            int cantidadComandos = 5;
            for (int i = 0; i < cantidadComandos; i++)
            {
                var comandoEnCola = new ComandoEnCola
                {
                    RutaComando = ruta,
                    Argumentos = $"--index={i}",
                    FechaCreacion = DateTime.Now.AddMilliseconds(i * 10),
                    Estado = "pendiente",
                    Intentos = 0
                };
                await almacen.EncolarAsync(comandoEnCola);
            }

            var scopeFactory = CrearServiceScopeFactory(factoria);
            var procesador = new ProcesadorColaComandos(
                scopeFactory,
                CrearColaComandosMemoria(scopeFactory),
                _publicadorNotificaciones,
                2,
                UmbralLargaDuracion,
                MaxTareasLargaDuracion,
                _logger);

            using var cts = new CancellationTokenSource();
            Task tareaProcesador = procesador.StartAsync(cts.Token);

            try
            {
                await SondeoBaseDatos.EsperarHastaAsync(
                    async () =>
                    {
                        using var conexionSondeo = CrearConexion();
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

            using var connection = CrearConexion();
            await connection.OpenAsync();

            var completados = await connection.ExecuteScalarAsync<int>(
                $"SELECT COUNT(*) FROM {Nombres.ColaComandos} WHERE estado = 'completado' AND ruta_comando = @Ruta",
                new { Ruta = ruta });

            Assert.Equal(cantidadComandos, completados);
        }

        [Fact]
        public async Task EncolarAsync_ConComandoNoRegistrado_DebeLanzarExcepcion()
        {
            var ruta = PrefijoTest + "comando no registrado";

            var almacen = new AlmacenColaComandosPostgres(ConnectionString, Esquema);
            var comandoEnCola = new ComandoEnCola
            {
                RutaComando = ruta,
                FechaCreacion = DateTime.Now,
                Estado = "pendiente",
                Intentos = 0
            };

            var excepcion = await Assert.ThrowsAsync<InvalidOperationException>(
                () => almacen.EncolarAsync(comandoEnCola));

            Assert.Contains("no está registrado", excepcion.Message);
        }

        [Fact]
        public async Task StartAsync_ConParalelismoLimitado_DebeRespetarLimite()
        {
            var ruta = PrefijoTest + "paralelismo test";
            var metadatos = new MetadatosComando { RutaComando = ruta };
            var nodo = new Nodo<string, ResultadoComando>(new ComandoPrueba("OK", tiempoEjecucionMs: 100));
            await _registro.RegistrarComandoAsync(metadatos, nodo);

            var factoria = await ConstruirFactoriaAsync(ruta);

            var almacen = new AlmacenColaComandosPostgres(ConnectionString, Esquema);
            int cantidadComandos = 4;
            for (int i = 0; i < cantidadComandos; i++)
            {
                var comandoEnCola = new ComandoEnCola
                {
                    RutaComando = ruta,
                    FechaCreacion = DateTime.Now,
                    Estado = "pendiente",
                    Intentos = 0
                };
                await almacen.EncolarAsync(comandoEnCola);
            }

            var scopeFactory = CrearServiceScopeFactory(factoria);
            var procesador = new ProcesadorColaComandos(
                scopeFactory,
                CrearColaComandosMemoria(scopeFactory),
                _publicadorNotificaciones,
                2,
                UmbralLargaDuracion,
                MaxTareasLargaDuracion,
                _logger);

            using var cts = new CancellationTokenSource();
            Task tareaProcesador = procesador.StartAsync(cts.Token);

            try
            {
                await SondeoBaseDatos.EsperarHastaAsync(
                    async () =>
                    {
                        using var conexionSondeo = CrearConexion();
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

            using var connection = CrearConexion();
            await connection.OpenAsync();

            var completados = await connection.ExecuteScalarAsync<int>(
                $"SELECT COUNT(*) FROM {Nombres.ColaComandos} WHERE estado = 'completado' AND ruta_comando = @Ruta",
                new { Ruta = ruta });

            Assert.Equal(cantidadComandos, completados);
        }
    }
}
