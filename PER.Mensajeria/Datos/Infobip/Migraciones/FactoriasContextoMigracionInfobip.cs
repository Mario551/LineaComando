using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using PER.Mensajeria.Datos.Migraciones;

namespace PER.Mensajeria.Datos.Infobip.Migraciones;

public sealed class ContextoMigracionInfobipPostgreSqlFactory
    : IDesignTimeDbContextFactory<ContextoMigracionInfobipPostgreSql>
{
    public ContextoMigracionInfobipPostgreSql CreateDbContext(string[] args)
    {
        string? esquema = OpcionesContextoMigracion.LeerEsquema(args);
        DbContextOptionsBuilder<ContextoMigracionInfobipPostgreSql> builder = new();
        OpcionesContextoMigracion.Configurar(
            builder,
            MotorBaseDatosMigracion.PostgreSql,
            OpcionesContextoMigracion.CadenaConexionRellenoPostgreSql,
            esquema,
            OpcionesContextoMigracion.TablaHistorialInfobip);
        return new ContextoMigracionInfobipPostgreSql(builder.Options, esquema);
    }
}

public sealed class ContextoMigracionInfobipSqlServerFactory
    : IDesignTimeDbContextFactory<ContextoMigracionInfobipSqlServer>
{
    public ContextoMigracionInfobipSqlServer CreateDbContext(string[] args)
    {
        string? esquema = OpcionesContextoMigracion.LeerEsquema(args);
        DbContextOptionsBuilder<ContextoMigracionInfobipSqlServer> builder = new();
        OpcionesContextoMigracion.Configurar(
            builder,
            MotorBaseDatosMigracion.SqlServer,
            OpcionesContextoMigracion.CadenaConexionRellenoSqlServer,
            esquema,
            OpcionesContextoMigracion.TablaHistorialInfobip);
        return new ContextoMigracionInfobipSqlServer(builder.Options, esquema);
    }
}
