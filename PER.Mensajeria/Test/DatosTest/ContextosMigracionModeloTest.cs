using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.Migrations.Operations;
using PER.Mensajeria.Datos.Contexto;
using PER.Mensajeria.Datos.Infobip.Migraciones;
using PER.Mensajeria.Datos.Migraciones;

namespace DatosTest;

public class ContextosMigracionModeloTest
{
    public static TheoryData<MotorBaseDatosMigracion> Motores => new()
    {
        MotorBaseDatosMigracion.PostgreSql,
        MotorBaseDatosMigracion.SqlServer
    };

    [Theory]
    [MemberData(nameof(Motores))]
    public void ContextoMigracionMensajeria_NoDebeContenerTablasInfobip(
        MotorBaseDatosMigracion motor)
    {
        using ContextoMigracionMensajeria contexto = CrearContextoMensajeria(motor, null);
        IRelationalModel modelo = ObtenerModeloRelacional(contexto);

        Assert.DoesNotContain(
            modelo.Tables,
            tabla => tabla.Name.EndsWith("_infobip", StringComparison.OrdinalIgnoreCase));
    }

    [Theory]
    [MemberData(nameof(Motores))]
    public void ContextoMigracionInfobip_DebeExcluirTablasDelNucleo(
        MotorBaseDatosMigracion motor)
    {
        using ContextoMigracionInfobip contexto = CrearContextoInfobip(motor, null);
        IRelationalModel modelo = ObtenerModeloRelacional(contexto);
        IMigrationsModelDiffer diferenciador = contexto.GetService<IMigrationsModelDiffer>();

        IReadOnlyList<MigrationOperation> operaciones = diferenciador.GetDifferences(null, modelo);
        List<CreateTableOperation> tablasCreadas = operaciones.OfType<CreateTableOperation>().ToList();
        List<AddForeignKeyOperation> llavesForaneas = operaciones
            .OfType<AddForeignKeyOperation>()
            .Concat(tablasCreadas.SelectMany(tabla => tabla.ForeignKeys))
            .ToList();

        Assert.NotEmpty(tablasCreadas);
        Assert.All(
            tablasCreadas,
            tabla => Assert.EndsWith("_infobip", tabla.Name, StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(
            tablasCreadas,
            tabla => tabla.Name.Equals("per_mensajes", StringComparison.OrdinalIgnoreCase)
                || tabla.Name.Equals("per_envios_mensaje", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(
            llavesForaneas,
            llave => llave.PrincipalTable.Equals("per_mensajes", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(
            llavesForaneas,
            llave => llave.PrincipalTable.Equals("per_envios_mensaje", StringComparison.OrdinalIgnoreCase));
    }

    [Theory]
    [MemberData(nameof(Motores))]
    public void ContextoMigracionMensajeria_ModeloDebeCoincidirConMensajeriaContextoDB(
        MotorBaseDatosMigracion motor)
    {
        using ContextoMigracionMensajeria contextoMigracion = CrearContextoMensajeria(motor, null);
        using MensajeriaContextoDB contextoAplicacion = CrearContextoAplicacion(motor);

        IRelationalModel modeloMigracion = ObtenerModeloRelacional(contextoMigracion);
        IRelationalModel modeloAplicacion = contextoAplicacion.Model.GetRelationalModel();

        List<ITable> tablasEsperadas = modeloAplicacion.Tables
            .Where(tabla => !tabla.Name.EndsWith("_infobip", StringComparison.OrdinalIgnoreCase))
            .OrderBy(tabla => tabla.Name)
            .ToList();
        List<ITable> tablasActuales = modeloMigracion.Tables
            .OrderBy(tabla => tabla.Name)
            .ToList();

        Assert.Equal(
            tablasEsperadas.Select(tabla => tabla.Name),
            tablasActuales.Select(tabla => tabla.Name));

        foreach (ITable esperada in tablasEsperadas)
        {
            ITable actual = tablasActuales.Single(tabla => tabla.Name == esperada.Name);
            Assert.Equal(esperada.Schema, actual.Schema);
            AssertColumnas(esperada, actual);
            AssertIndices(esperada, actual);
            AssertLlavesForaneas(esperada, actual);
        }
    }

    [Theory]
    [MemberData(nameof(Motores))]
    public void ModeloCachePorEsquema_EsquemasDistintos_DebenTenerModelosDistintos(
        MotorBaseDatosMigracion motor)
    {
        // Mismas opciones (misma tabla de historial) para que la unica diferencia sea
        // el esquema del contexto; asi se comprueba la clave de cache y no el proveedor.
        using ContextoMigracionMensajeria contextoA = CrearContextoMismaConfiguracion(motor, "esquema_a");
        using ContextoMigracionMensajeria contextoB = CrearContextoMismaConfiguracion(motor, "esquema_b");

        Assert.Equal("esquema_a", contextoA.Model.GetDefaultSchema());
        Assert.Equal("esquema_b", contextoB.Model.GetDefaultSchema());
    }

    private static void AssertColumnas(ITable esperada, ITable actual)
    {
        Assert.Equal(
            esperada.Columns.OrderBy(columna => columna.Name)
                .Select(columna => (
                    columna.Name,
                    columna.StoreType,
                    columna.IsNullable,
                    columna.MaxLength)),
            actual.Columns.OrderBy(columna => columna.Name)
                .Select(columna => (
                    columna.Name,
                    columna.StoreType,
                    columna.IsNullable,
                    columna.MaxLength)));
    }

    private static void AssertIndices(ITable esperada, ITable actual)
    {
        Assert.Equal(
            esperada.Indexes.OrderBy(indice => indice.Name)
                .Select(indice => (
                    indice.Name,
                    indice.IsUnique,
                    indice.Filter,
                    string.Join(",", indice.Columns.Select(columna => columna.Name)))),
            actual.Indexes.OrderBy(indice => indice.Name)
                .Select(indice => (
                    indice.Name,
                    indice.IsUnique,
                    indice.Filter,
                    string.Join(",", indice.Columns.Select(columna => columna.Name)))));
    }

    private static void AssertLlavesForaneas(ITable esperada, ITable actual)
    {
        Assert.Equal(
            esperada.ForeignKeyConstraints.OrderBy(llave => llave.Name)
                .Select(llave => (
                    llave.Name,
                    llave.PrincipalTable.Name,
                    llave.OnDeleteAction,
                    string.Join(",", llave.Columns.Select(columna => columna.Name)),
                    string.Join(",", llave.PrincipalColumns.Select(columna => columna.Name)))),
            actual.ForeignKeyConstraints.OrderBy(llave => llave.Name)
                .Select(llave => (
                    llave.Name,
                    llave.PrincipalTable.Name,
                    llave.OnDeleteAction,
                    string.Join(",", llave.Columns.Select(columna => columna.Name)),
                    string.Join(",", llave.PrincipalColumns.Select(columna => columna.Name)))));
    }

    private static IRelationalModel ObtenerModeloRelacional(DbContext contexto)
    {
        return contexto.GetService<IDesignTimeModel>().Model.GetRelationalModel();
    }

    private static ContextoMigracionMensajeria CrearContextoMensajeria(
        MotorBaseDatosMigracion motor,
        string? esquema)
    {
        if (motor == MotorBaseDatosMigracion.PostgreSql)
        {
            DbContextOptionsBuilder<ContextoMigracionMensajeriaPostgreSql> builder = new();
            OpcionesContextoMigracion.Configurar(
                builder,
                motor,
                "Host=localhost;Database=per_mensajeria_migraciones",
                esquema,
                OpcionesContextoMigracion.TablaHistorialMensajeria);
            return new ContextoMigracionMensajeriaPostgreSql(builder.Options, esquema);
        }

        DbContextOptionsBuilder<ContextoMigracionMensajeriaSqlServer> builderSqlServer = new();
        OpcionesContextoMigracion.Configurar(
            builderSqlServer,
            motor,
            "Server=localhost",
            esquema,
            OpcionesContextoMigracion.TablaHistorialMensajeria);
        return new ContextoMigracionMensajeriaSqlServer(builderSqlServer.Options, esquema);
    }

    private static ContextoMigracionInfobip CrearContextoInfobip(
        MotorBaseDatosMigracion motor,
        string? esquema)
    {
        if (motor == MotorBaseDatosMigracion.PostgreSql)
        {
            DbContextOptionsBuilder<ContextoMigracionInfobipPostgreSql> builder = new();
            OpcionesContextoMigracion.Configurar(
                builder,
                motor,
                "Host=localhost;Database=per_mensajeria_migraciones",
                esquema,
                OpcionesContextoMigracion.TablaHistorialInfobip);
            return new ContextoMigracionInfobipPostgreSql(builder.Options, esquema);
        }

        DbContextOptionsBuilder<ContextoMigracionInfobipSqlServer> builderSqlServer = new();
        OpcionesContextoMigracion.Configurar(
            builderSqlServer,
            motor,
            "Server=localhost",
            esquema,
            OpcionesContextoMigracion.TablaHistorialInfobip);
        return new ContextoMigracionInfobipSqlServer(builderSqlServer.Options, esquema);
    }

    private static ContextoMigracionMensajeria CrearContextoMismaConfiguracion(
        MotorBaseDatosMigracion motor,
        string? esquema)
    {
        if (motor == MotorBaseDatosMigracion.PostgreSql)
        {
            DbContextOptionsBuilder<ContextoMigracionMensajeriaPostgreSql> builder = new();
            OpcionesContextoMigracion.Configurar(
                builder,
                motor,
                "Host=localhost;Database=per_mensajeria_migraciones",
                null,
                OpcionesContextoMigracion.TablaHistorialMensajeria);
            return new ContextoMigracionMensajeriaPostgreSql(builder.Options, esquema);
        }

        DbContextOptionsBuilder<ContextoMigracionMensajeriaSqlServer> builderSqlServer = new();
        OpcionesContextoMigracion.Configurar(
            builderSqlServer,
            motor,
            "Server=localhost",
            null,
            OpcionesContextoMigracion.TablaHistorialMensajeria);
        return new ContextoMigracionMensajeriaSqlServer(builderSqlServer.Options, esquema);
    }

    private static MensajeriaContextoDB CrearContextoAplicacion(MotorBaseDatosMigracion motor)
    {
        // Se usa un tipo derivado para que la cache de modelos (que por defecto usa el
        // tipo de contexto) no comparta el modelo de otras pruebas que aplican esquema.
        DbContextOptions<MensajeriaContextoDB> opciones = motor == MotorBaseDatosMigracion.PostgreSql
            ? new DbContextOptionsBuilder<MensajeriaContextoDB>()
                .UseNpgsql("Host=localhost;Database=per_mensajeria_migraciones")
                .Options
            : new DbContextOptionsBuilder<MensajeriaContextoDB>()
                .UseSqlServer("Server=localhost")
                .Options;
        return new MensajeriaContextoDBModeloPrueba(opciones);
    }

    private sealed class MensajeriaContextoDBModeloPrueba : MensajeriaContextoDB
    {
        public MensajeriaContextoDBModeloPrueba(DbContextOptions<MensajeriaContextoDB> options)
            : base(options)
        {
        }
    }
}
