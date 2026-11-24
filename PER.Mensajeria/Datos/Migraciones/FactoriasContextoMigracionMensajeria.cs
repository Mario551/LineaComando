using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace PER.Mensajeria.Datos.Migraciones;

public sealed class ContextoMigracionMensajeriaPostgreSqlFactory
    : IDesignTimeDbContextFactory<ContextoMigracionMensajeriaPostgreSql>
{
    public ContextoMigracionMensajeriaPostgreSql CreateDbContext(string[] args)
    {
        string? esquema = OpcionesContextoMigracion.LeerEsquema(args);
        DbContextOptionsBuilder<ContextoMigracionMensajeriaPostgreSql> builder = new();
        OpcionesContextoMigracion.Configurar(
            builder,
            MotorBaseDatosMigracion.PostgreSql,
            OpcionesContextoMigracion.CadenaConexionDesdeEntorno(OpcionesContextoMigracion.CadenaConexionRellenoPostgreSql),
            esquema,
            OpcionesContextoMigracion.TablaHistorialMensajeria);
        return new ContextoMigracionMensajeriaPostgreSql(builder.Options, esquema);
    }
}

public sealed class ContextoMigracionMensajeriaSqlServerFactory
    : IDesignTimeDbContextFactory<ContextoMigracionMensajeriaSqlServer>
{
    public ContextoMigracionMensajeriaSqlServer CreateDbContext(string[] args)
    {
        string? esquema = OpcionesContextoMigracion.LeerEsquema(args);
        DbContextOptionsBuilder<ContextoMigracionMensajeriaSqlServer> builder = new();
        OpcionesContextoMigracion.Configurar(
            builder,
            MotorBaseDatosMigracion.SqlServer,
            OpcionesContextoMigracion.CadenaConexionDesdeEntorno(OpcionesContextoMigracion.CadenaConexionRellenoSqlServer),
            esquema,
            OpcionesContextoMigracion.TablaHistorialMensajeria);
        return new ContextoMigracionMensajeriaSqlServer(builder.Options, esquema);
    }
}
