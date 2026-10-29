using PER.Comandos.LineaComandos.Migraciones;

namespace MigracionesTest.V0;

/// <summary>
/// Fixture de pruebas v0: crea el esquema con los inicializadores originales, sin migraciones.
/// </summary>
internal static class CreadorBaseV0
{
    public static async Task CrearAsync(EntornoPrueba entorno)
    {
        if (entorno.Motor == MotorBaseDatosLineaComando.PostgreSql)
        {
            await new InicializadorEsquemaPostgresV0(entorno.CadenaConexion, entorno.Esquema)
                .InicializarAsync();

            await new InicializadorEsquemaEventDrivenPostgresV0(entorno.CadenaConexion, entorno.Esquema)
                .InicializarAsync();

            return;
        }

        await new InicializadorEsquemaSqlServerV0(entorno.CadenaConexion, entorno.Esquema)
            .InicializarAsync();

        await new InicializadorEsquemaEventDrivenSqlServerV0(entorno.CadenaConexion, entorno.Esquema)
            .InicializarAsync();
    }
}
