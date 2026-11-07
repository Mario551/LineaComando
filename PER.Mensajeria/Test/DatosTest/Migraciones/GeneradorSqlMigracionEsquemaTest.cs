using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.Migrations.Operations;
using PER.Mensajeria.Datos.Infobip.Migraciones;
using PER.Mensajeria.Datos.Migraciones;

namespace DatosTest.Migraciones;

/// <summary>
/// Pruebas unitarias de la resolucion del marcador <see cref="SqlMigracion.MarcadorEsquema"/>
/// en los generadores SQL. No abren conexion: solo construyen los contextos de
/// migracion con la cadena de relleno y generan el SQL de una operacion literal.
/// </summary>
public class GeneradorSqlMigracionEsquemaTest
{
    private const string Esquema = "esquema_prueba";
    private const string Sql = "UPDATE {ESQUEMA}.per_mensajes SET contenido = contenido;";

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void GeneradorPostgreSql_ResuelveMarcadorSegunEsquema(bool conEsquema)
    {
        string? esquema = conEsquema ? Esquema : null;
        using ContextoMigracionInfobipPostgreSql contexto = CrearContextoPostgreSql(esquema);

        string generado = Generar(contexto, Sql);

        ComprobarSql(generado, conEsquema);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void GeneradorSqlServer_ResuelveMarcadorSegunEsquema(bool conEsquema)
    {
        string? esquema = conEsquema ? Esquema : null;
        using ContextoMigracionInfobipSqlServer contexto = CrearContextoSqlServer(esquema);

        string generado = Generar(contexto, Sql);

        ComprobarSql(generado, conEsquema);
    }

    [Fact]
    public void ResolverMarcador_SinPuntoPosterior_LanzaError()
    {
        Assert.Throws<InvalidOperationException>(
            () => SqlMigracion.ResolverMarcadorEsquema(
                "SELECT {ESQUEMA}",
                esquemaDelimitado: null));
    }

    private static void ComprobarSql(string generado, bool conEsquema)
    {
        // Cada proveedor decide si delimita los identificadores con comillas o
        // corchetes; para comparar se normaliza esa delimitacion.
        string normalizado = generado
            .Replace("\"", string.Empty, StringComparison.Ordinal)
            .Replace("[", string.Empty, StringComparison.Ordinal)
            .Replace("]", string.Empty, StringComparison.Ordinal);

        Assert.DoesNotContain(SqlMigracion.MarcadorEsquema, generado, StringComparison.Ordinal);
        Assert.Contains("per_mensajes", normalizado, StringComparison.Ordinal);

        if (conEsquema)
        {
            Assert.Contains(
                $"{Esquema}.per_mensajes",
                normalizado,
                StringComparison.Ordinal);
        }
        else
        {
            Assert.Contains("UPDATE per_mensajes", normalizado, StringComparison.Ordinal);
            Assert.DoesNotContain(
                $"{Esquema}.",
                normalizado,
                StringComparison.Ordinal);
        }
    }

    private static ContextoMigracionInfobipPostgreSql CrearContextoPostgreSql(string? esquema)
    {
        DbContextOptionsBuilder<ContextoMigracionInfobipPostgreSql> builder = new();
        OpcionesContextoMigracion.Configurar(
            builder,
            MotorBaseDatosMigracion.PostgreSql,
            OpcionesContextoMigracion.CadenaConexionRellenoPostgreSql,
            esquema,
            OpcionesContextoMigracion.TablaHistorialInfobip);
        return new ContextoMigracionInfobipPostgreSql(builder.Options, esquema);
    }

    private static ContextoMigracionInfobipSqlServer CrearContextoSqlServer(string? esquema)
    {
        DbContextOptionsBuilder<ContextoMigracionInfobipSqlServer> builder = new();
        OpcionesContextoMigracion.Configurar(
            builder,
            MotorBaseDatosMigracion.SqlServer,
            OpcionesContextoMigracion.CadenaConexionRellenoSqlServer,
            esquema,
            OpcionesContextoMigracion.TablaHistorialInfobip);
        return new ContextoMigracionInfobipSqlServer(builder.Options, esquema);
    }

    private static string Generar(DbContext contexto, string sql)
    {
        IMigrationsSqlGenerator generador = contexto.GetService<IMigrationsSqlGenerator>();
        IReadOnlyList<MigrationCommand> comandos = generador.Generate(
            [new SqlOperation { Sql = sql }]);
        return string.Concat(comandos.Select(comando => comando.CommandText));
    }
}
