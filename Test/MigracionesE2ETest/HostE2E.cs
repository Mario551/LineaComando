using Microsoft.Extensions.DependencyInjection;
using PER.Comandos.LineaComandos.Builder;
using PER.Mensajeria.Builder;

namespace MigracionesE2ETest;

/// <summary>
/// Monta un host como el de producción: LineaComando con Mensajería e Infobip
/// registrados, usando el esquema indicado. No arranca hosted services.
/// </summary>
internal static class HostE2E
{
    public static async Task InicializarAsync(
        MotorE2E motor,
        string cadenaConexion,
        string esquema)
    {
        ServiceCollection servicios = new();
        LineaComandoBuilder lineaComandoBuilder = servicios.AddLineaComando();

        if (motor == MotorE2E.PostgreSql)
        {
            lineaComandoBuilder.UsePostgresql(cadenaConexion, esquema);
        }
        else
        {
            lineaComandoBuilder.UseSqlServer(cadenaConexion, esquema);
        }

        lineaComandoBuilder.AgregarMensajeria(
            mensajeria => mensajeria.AgregarWorkerMensajeriaEntradaInfobip());
        lineaComandoBuilder.Build();

        await using ServiceProvider proveedor = servicios.BuildServiceProvider();
        await proveedor.InicializarLineaComandoAsync(
            TestContext.Current.CancellationToken);
    }
}
