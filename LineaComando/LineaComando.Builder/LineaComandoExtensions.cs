using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using PER.Comandos.LineaComandos.BuilderComando;
using PER.Comandos.LineaComandos.BuilderInicializador;
using PER.Comandos.LineaComandos.Cola.Almacen;
using PER.Comandos.LineaComandos.EventDriven.Registro;
using PER.Comandos.LineaComandos.FactoriaComandos;
using PER.Comandos.LineaComandos.Migraciones;
using PER.Comandos.LineaComandos.Registro;

namespace PER.Comandos.LineaComandos.Builder
{
    public static class LineaComandoExtensions
    {
        public static LineaComandoBuilder AddLineaComando(this IServiceCollection services)
        {
            return new LineaComandoBuilder(services);
        }

        public static IServiceCollection AddLineaComando(
            this IServiceCollection services,
            string nombreFactoria,
            Func<IServiceProvider, IBuilderInicializador, CancellationToken, Task> configuracionLineaComandos)
        {
            ArgumentNullException.ThrowIfNull(services);
            ArgumentNullException.ThrowIfNull(configuracionLineaComandos);

            FactoriaComandos<string, ResultadoComando> factoria = new(nombreFactoria);
            services.AddSingleton<IFactoriaComandos<string, ResultadoComando>>(factoria);
            services.AddSingleton(new ConfiguracionFactoriaComandos(nombreFactoria, configuracionLineaComandos));

            return services;
        }

        public static async Task InicializarLineaComandoAsync(
            this IServiceProvider services,
            CancellationToken token = default)
        {
            var builder = services.GetRequiredService<LineaComandoBuilder>();

            await VerificarMigracionesAsync(builder, token);

            foreach (Func<IServiceProvider, LineaComandoBuilder, CancellationToken, Task> inicializadorExterno in builder.InicializadoresExternos)
            {
                await inicializadorExterno(services, builder, token);
            }

            var registroComandos = services.GetRequiredService<IRegistroComandos<string, ResultadoComando>>();
            var factoriaComandos = services.GetRequiredService<IFactoriaAbstractaComandos<string, ResultadoComando>>();
            IEnumerable<ConfiguracionFactoriaComandos> configuraciones =
                services.GetServices<ConfiguracionFactoriaComandos>();

            foreach (ConfiguracionFactoriaComandos configuracion in configuraciones)
            {
                await configuracion.Configurar(
                    services,
                    new BuilderInicializador.BuilderInicializador(services, configuracion.Nombre),
                    token);
            }

            await registroComandos.ConstruirFactoriaAsync(factoriaComandos, token);
        }

        private static async Task VerificarMigracionesAsync(
            LineaComandoBuilder builder,
            CancellationToken token)
        {
            MotorBaseDatosLineaComando? motor = builder.TipoBaseDatos switch
            {
                LineaComandoBuilder.POSTGRESQL => MotorBaseDatosLineaComando.PostgreSql,
                LineaComandoBuilder.SQLSERVER => MotorBaseDatosLineaComando.SqlServer,
                _ => null
            };

            if (motor is null)
                return;

            var migrador = new MigradorLineaComando(
                motor.Value,
                builder.ConnectionString,
                builder.EsquemaBaseDatos);

            IReadOnlyList<string> pendientes = await migrador.ObtenerPendientesAsync(token);

            if (pendientes.Count == 0)
                return;

            string nombres = string.Join(", ", pendientes.Select(ObtenerNombreScript));
            string proveedor = motor == MotorBaseDatosLineaComando.PostgreSql ? "postgresql" : "sqlserver";

            throw new InvalidOperationException(
                $"Faltan migraciones en el esquema '{builder.EsquemaBaseDatos}' (lineacomando: {nombres})." +
                Environment.NewLine +
                $"Aplícalas antes de arrancar: PER_CONEXION=\"...\" ./migrar.sh --proveedor {proveedor} --esquema-lineacomando {builder.EsquemaBaseDatos}");
        }

        private static string ObtenerNombreScript(string recurso)
        {
            string[] partes = recurso.Split('.');
            return partes.Length >= 2 ? partes[^2] : recurso;
        }
    }
}
