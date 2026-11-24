using System.Linq.Expressions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using PER.Comandos.LineaComandos.Cola.BaseDatos;
using PER.Comandos.LineaComandos.BuilderComando;
using PER.Comandos.LineaComandos.BuilderInicializador;
using PER.Comandos.LineaComandos.Cola.Almacen;
using PER.Comandos.LineaComandos.Cola.Colas;
using PER.Comandos.LineaComandos.Cola.Notificaciones;
using PER.Comandos.LineaComandos.Cola.Procesadores;
using PER.Comandos.LineaComandos.Cola.Registro;
using PER.Comandos.LineaComandos.Cola.Resultados;
using PER.Comandos.LineaComandos.EventDriven.Bus;
using PER.Comandos.LineaComandos.EventDriven.Colas;
using PER.Comandos.LineaComandos.EventDriven.Manejador;
using PER.Comandos.LineaComandos.EventDriven.Outbox;
using PER.Comandos.LineaComandos.EventDriven.Registro;
using PER.Comandos.LineaComandos.EventDriven.Servicio;
using PER.Comandos.LineaComandos.FactoriaComandos;
using PER.Comandos.LineaComandos.Registro;

namespace PER.Comandos.LineaComandos.Builder
{
    public class LineaComandoBuilder
    {
        private readonly IServiceCollection _services;
        private string? _connectionString;
        private string? _esquemaBaseDatos;
        private string? _rutaResultadosComandos;

        internal int MaxParalelismoCola { get; private set; } = 4;
        internal TimeSpan UmbralComandoLargaDuracion { get; private set; } = TimeSpan.FromSeconds(30);
        internal int MaxTareasLargaDuracion { get; private set; } = 10;
        internal TimeSpan IntervaloLatido { get; private set; } = TimeSpan.FromMinutes(1);
        internal TimeSpan? TiempoMaximoEjecucion { get; private set; }
        internal TimeSpan MargenCancelacion { get; private set; } = TimeSpan.FromSeconds(30);

        public string ConnectionString => _connectionString ?? "";
        public string EsquemaBaseDatos => _esquemaBaseDatos ?? EsquemaPredeterminado();
        internal string? RutaResultadosComandos => _rutaResultadosComandos;
        public IServiceCollection Services => _services;
        public List<Func<IServiceProvider, LineaComandoBuilder, CancellationToken, Task>> InicializadoresExternos { get; } = new();

        public const int NONE = 0;
        public const int POSTGRESQL = 1;
        public const int SQLSERVER = 2;
        public const int SQLITE = 3;

        public int TipoBaseDatos { get; private set; }

        public LineaComandoBuilder(IServiceCollection services)
        {
            _services = services ?? throw new ArgumentNullException(nameof(services));
            TipoBaseDatos = NONE;
        }

        public LineaComandoBuilder UsePostgresql(string connectionString)
        {
            TipoBaseDatos = POSTGRESQL;
            _connectionString = connectionString;
            _esquemaBaseDatos ??= "public";
            return this;
        }

        public LineaComandoBuilder UsePostgresql(string connectionString, string esquema)
        {
            return UsePostgresql(connectionString)
                .SetEsquemaBaseDatos(esquema);
        }

        public LineaComandoBuilder UseSqlServer(string connectionString)
        {
            TipoBaseDatos = SQLSERVER;
            _connectionString = connectionString;
            _esquemaBaseDatos ??= "dbo";
            return this;
        }

        public LineaComandoBuilder UseSqlServer(string connectionString, string esquema)
        {
            return UseSqlServer(connectionString)
                .SetEsquemaBaseDatos(esquema);
        }

        public LineaComandoBuilder UseSqlite(string connectionString)
        {
            TipoBaseDatos = SQLITE;
            _connectionString = connectionString;
            return this;
        }

        public LineaComandoBuilder SetEsquemaBaseDatos(string esquema)
        {
            _esquemaBaseDatos = NombresBaseDatos.NormalizarEsquema(esquema, EsquemaPredeterminado());
            return this;
        }

        public LineaComandoBuilder SetRutaResultadosComandos(string rutaBase)
        {
            if (string.IsNullOrWhiteSpace(rutaBase))
                throw new ArgumentException("La ruta base de resultados de comandos no puede estar vacía.", nameof(rutaBase));

            _rutaResultadosComandos = rutaBase;
            return this;
        }

        public LineaComandoBuilder AgregarInicializadorExterno(Func<IServiceProvider, LineaComandoBuilder, CancellationToken, Task> inicializador)
        {
            InicializadoresExternos.Add(inicializador ?? throw new ArgumentNullException(nameof(inicializador)));
            return this;
        }

        public LineaComandoBuilder SetMaxParalelismoCola(int max)
        {
            MaxParalelismoCola = max;
            return this;
        }

        public LineaComandoBuilder SetUmbralComandoLargaDuracion(TimeSpan umbral)
        {
            if (umbral <= TimeSpan.Zero)
                throw new ArgumentOutOfRangeException(nameof(umbral), "El umbral de larga duración debe ser mayor que cero.");

            UmbralComandoLargaDuracion = umbral;
            return this;
        }

        public LineaComandoBuilder SetMaxTareasLargaDuracion(int max)
        {
            if (max <= 0)
                throw new ArgumentOutOfRangeException(nameof(max), "El máximo de tareas de larga duración debe ser mayor que cero.");

            MaxTareasLargaDuracion = max;
            return this;
        }

        public LineaComandoBuilder SetIntervaloLatido(TimeSpan intervalo)
        {
            if (intervalo <= TimeSpan.Zero)
                throw new ArgumentOutOfRangeException(nameof(intervalo), "El intervalo de latido debe ser mayor que cero.");

            IntervaloLatido = intervalo;
            return this;
        }

        /// <summary>Null quita el límite. Un [TiempoMaximoEjecucion] en el comando tiene prioridad.</summary>
        public LineaComandoBuilder SetTiempoMaximoEjecucion(TimeSpan? tiempoMaximo)
        {
            if (tiempoMaximo is TimeSpan valor && valor <= TimeSpan.Zero)
                throw new ArgumentOutOfRangeException(nameof(tiempoMaximo), "El tiempo máximo de ejecución debe ser mayor que cero.");

            TiempoMaximoEjecucion = tiempoMaximo;
            return this;
        }

        public LineaComandoBuilder SetMargenCancelacion(TimeSpan margen)
        {
            if (margen < TimeSpan.Zero)
                throw new ArgumentOutOfRangeException(nameof(margen), "El margen de cancelación no puede ser negativo.");

            MargenCancelacion = margen;
            return this;
        }

        public void Build()
        {
            if (TipoBaseDatos == NONE)
                throw new ArgumentException("Debe elegir una base de datos");

            if (string.IsNullOrEmpty(_connectionString))
                throw new ArgumentException("Cadena de conexión debe estar definida");

            _services.AddSingleton(this);

            if (TipoBaseDatos == POSTGRESQL)
            {
                _services.AddTransient<IAlmacenColaComandos>(sp => new AlmacenColaComandosPostgres(_connectionString, EsquemaBaseDatos));
                _services.AddSingleton<IRegistroComandos<string, ResultadoComando>>(sp => new RegistroComandosPostgres<string, ResultadoComando>(_connectionString, EsquemaBaseDatos));
                _services.AddTransient<IRegistroManejadores>(sp => new RegistroManejadoresPostgres(_connectionString, EsquemaBaseDatos));
                _services.AddTransient<IColaEventos>(sp => new ColaEventosPostgres(_connectionString, EsquemaBaseDatos));
                _services.AddSingleton<IRegistroTiposEvento>(sp => new RegistroTiposEventoPostgres(_connectionString, EsquemaBaseDatos));
            }
            else if (TipoBaseDatos == SQLSERVER)
            {
                _services.AddTransient<IAlmacenColaComandos>(sp => new AlmacenColaComandosSqlServer(_connectionString, EsquemaBaseDatos));
                _services.AddSingleton<IRegistroComandos<string, ResultadoComando>>(sp => new RegistroComandosSqlServer<string, ResultadoComando>(_connectionString, EsquemaBaseDatos));
                _services.AddTransient<IRegistroManejadores>(sp => new RegistroManejadoresSqlServer(_connectionString, EsquemaBaseDatos));
                _services.AddTransient<IColaEventos>(sp => new ColaEventosSqlServer(_connectionString, EsquemaBaseDatos));
                _services.AddSingleton<IRegistroTiposEvento>(sp => new RegistroTiposEventoSqlServer(_connectionString, EsquemaBaseDatos));
            }

              _services.AddSingleton<BusNotificacionEventosEnMemoria>();
              _services.AddSingleton<IBusNotificacionEventos>(
                  sp => sp.GetRequiredService<BusNotificacionEventosEnMemoria>());
              _services.AddSingleton<IPublicadorNotificacionEventos>(
                  sp => sp.GetRequiredService<BusNotificacionEventosEnMemoria>());
              _services.AddSingleton<BusNotificacionEjecucionComandosEnMemoria>();
              _services.AddSingleton<IBusNotificacionEjecucionComandos>(
                  sp => sp.GetRequiredService<BusNotificacionEjecucionComandosEnMemoria>());
              _services.AddSingleton<IPublicadorNotificacionEjecucionComandos>(
                  sp => sp.GetRequiredService<BusNotificacionEjecucionComandosEnMemoria>());
              _services.AddTransient<IRegistrarEventoBuilder>(sp => new RegistrarEventoBuilder(sp));
              _services.AddSingleton<IColaComandosMemoria, ColaComandosMemoria>();
              _services.AddSingleton(new OpcionesResultadosComandos { RutaBase = RutaResultadosComandos });
              _services.AddSingleton<IAlmacenamientoPayloadResultadoComando, AlmacenamientoPayloadResultadoComando>();
              _services.AddSingleton<
                  IRegistroProcesadoresSerializacionResultadosComando,
                  RegistroProcesadoresSerializacionResultadosComando>();
              _services.AddTransient<IResultadosComandos, ResultadosComandos>();
              _services.AddSingleton<IColaEventosMemoria, ColaEventosMemoria>();
              _services.AddSingleton<CoordinadorTareasProgramadas>();
              _services.AddSingleton<IPlanificadorTareasProgramadas>(
                  sp => sp.GetRequiredService<CoordinadorTareasProgramadas>());
              _services.AddHostedService<ServicioTareasProgramadas>();
              _services.AddSingleton<FactoriaAbstractaComandos<string, ResultadoComando>>();
              _services.AddSingleton<IFactoriaAbstractaComandos<string, ResultadoComando>>(
                  sp => sp.GetRequiredService<FactoriaAbstractaComandos<string, ResultadoComando>>());

              _services.AddSingleton(sp =>
                  new ProcesadorColaComandos(
                      sp.GetRequiredService<IServiceScopeFactory>(),
                      sp.GetRequiredService<IColaComandosMemoria>(),
                      sp.GetRequiredService<IPublicadorNotificacionEjecucionComandos>(),
                      MaxParalelismoCola,
                      UmbralComandoLargaDuracion,
                      MaxTareasLargaDuracion,
                      sp.GetRequiredService<ILogger<ProcesadorColaComandos>>(),
                      new OpcionesProcesadorColaComandos
                      {
                          IntervaloLatido = IntervaloLatido,
                          TiempoMaximoEjecucion = TiempoMaximoEjecucion,
                          MargenCancelacion = MargenCancelacion
                      }));

            _services.AddHostedService<ServicioColaComandos>();
            _services.AddScoped<ProcesadorEventos>();
            _services.AddHostedService<ServicioProcesadorEventos>();
        }

        private string EsquemaPredeterminado()
        {
            return TipoBaseDatos == SQLSERVER ? "dbo" : "public";
        }
    }
}
