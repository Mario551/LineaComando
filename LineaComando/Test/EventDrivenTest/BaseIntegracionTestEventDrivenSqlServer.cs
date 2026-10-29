using Comun;
using Microsoft.Data.SqlClient;
using PER.Comandos.LineaComandos.Cola.BaseDatos;
using PER.Comandos.LineaComandos.Migraciones;

namespace EventDrivenTest
{
    public abstract class BaseIntegracionTestEventDrivenSqlServer : IAsyncLifetime
    {
        private EsquemaPrueba? _entorno;

        private EsquemaPrueba ObtenerEntorno() =>
            _entorno ?? throw new InvalidOperationException(
                "El esquema de prueba no se ha inicializado.");

        protected string ConnectionString => ObtenerEntorno().ConnectionString;
        protected string Esquema => ObtenerEntorno().Esquema;
        protected NombresBaseDatos Nombres => ObtenerEntorno().Nombres;

        protected abstract string PrefijoTest { get; }

        public virtual async ValueTask InitializeAsync()
        {
            Dapper.DefaultTypeMap.MatchNamesWithUnderscores = true;
            _entorno = await MigracionesPrueba.CrearAsync(
                MotorBaseDatosLineaComando.SqlServer,
                "ed");
        }

        public virtual async ValueTask DisposeAsync()
        {
            if (_entorno is not null)
                await _entorno.DisposeAsync();
        }

        protected SqlConnection CrearConexion()
        {
            return new SqlConnection(ConnectionString);
        }
    }
}
