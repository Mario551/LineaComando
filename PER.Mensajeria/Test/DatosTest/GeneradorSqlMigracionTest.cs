using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.Migrations.Operations;
using PER.Mensajeria.Datos.Migraciones;

namespace DatosTest;

public class GeneradorSqlMigracionTest
{
    public static TheoryData<MotorBaseDatosMigracion> Motores => new()
    {
        MotorBaseDatosMigracion.PostgreSql,
        MotorBaseDatosMigracion.SqlServer
    };

    [Theory]
    [MemberData(nameof(Motores))]
    public void GeneradorSqlMigracion_ConEsquema_DebeCalificarTodasLasOperaciones(
        MotorBaseDatosMigracion motor)
    {
        const string esquema = "esquema_prueba";

        using ContextoMigracionMensajeria contexto = CrearContexto(motor, esquema);
        IMigrationsSqlGenerator generador = contexto.GetService<IMigrationsSqlGenerator>();
        IReadOnlyList<MigrationCommand> comandos = generador.Generate(
            CrearOperaciones(),
            contexto.Model);

        string sql = Unir(comandos);

        Assert.Contains(Calificado(motor, esquema, "per_principal"), sql);
        Assert.Contains(Calificado(motor, esquema, "per_hija"), sql);
        Assert.Contains(Calificado(motor, esquema, "per_tercera"), sql);
        Assert.Contains(Calificado(motor, esquema, "per_cuarta"), sql);
        Assert.Contains(Calificado(motor, esquema, "per_secuencia"), sql);
        Assert.Contains($"REFERENCES {Calificado(motor, esquema, "per_principal")}", sql);
        Assert.Contains(EsquemaCreado(motor, esquema), sql);
    }

    [Theory]
    [MemberData(nameof(Motores))]
    public void GeneradorSqlMigracion_SinEsquema_NoDebeCambiarOperaciones(
        MotorBaseDatosMigracion motor)
    {
        using ContextoMigracionMensajeria contextoMigracion = CrearContexto(motor, null);
        IMigrationsSqlGenerator generadorMigracion = contextoMigracion.GetService<IMigrationsSqlGenerator>();

        using ContextoMigracionMensajeria contextoBase = CrearContextoSinReemplazos(motor);
        IMigrationsSqlGenerator generadorBase = contextoBase.GetService<IMigrationsSqlGenerator>();

        string sqlMigracion = Unir(generadorMigracion.Generate(CrearOperaciones(), contextoMigracion.Model));
        string sqlBase = Unir(generadorBase.Generate(CrearOperaciones(), contextoBase.Model));

        Assert.Equal(sqlBase, sqlMigracion);
    }

    [Theory]
    [MemberData(nameof(Motores))]
    public void GeneradorSqlMigracion_DosEsquemasMismoProceso_NoDebenMezclarse(
        MotorBaseDatosMigracion motor)
    {
        const string esquemaA = "esquema_a";
        const string esquemaB = "esquema_b";
        IReadOnlyList<MigrationOperation> operaciones = CrearOperaciones();

        using ContextoMigracionMensajeria contextoA = CrearContexto(motor, esquemaA);
        string sqlA = Unir(contextoA.GetService<IMigrationsSqlGenerator>()
            .Generate(operaciones, contextoA.Model));

        using ContextoMigracionMensajeria contextoB = CrearContexto(motor, esquemaB);
        string sqlB = Unir(contextoB.GetService<IMigrationsSqlGenerator>()
            .Generate(operaciones, contextoB.Model));

        Assert.Contains(Calificado(motor, esquemaA, "per_principal"), sqlA);
        Assert.Contains(Calificado(motor, esquemaB, "per_principal"), sqlB);
        Assert.DoesNotContain(Calificado(motor, esquemaA, "per_principal"), sqlB);
        Assert.DoesNotContain(esquemaA, sqlB);
    }

    private static ContextoMigracionMensajeria CrearContexto(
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

    private static ContextoMigracionMensajeria CrearContextoSinReemplazos(
        MotorBaseDatosMigracion motor)
    {
        if (motor == MotorBaseDatosMigracion.PostgreSql)
        {
            DbContextOptions<ContextoMigracionMensajeriaPostgreSql> opciones =
                new DbContextOptionsBuilder<ContextoMigracionMensajeriaPostgreSql>()
                    .UseNpgsql("Host=localhost;Database=per_mensajeria_migraciones")
                    .Options;
            return new ContextoMigracionMensajeriaPostgreSql(opciones, null);
        }

        DbContextOptions<ContextoMigracionMensajeriaSqlServer> opcionesSqlServer =
            new DbContextOptionsBuilder<ContextoMigracionMensajeriaSqlServer>()
                .UseSqlServer("Server=localhost")
                .Options;
        return new ContextoMigracionMensajeriaSqlServer(opcionesSqlServer, null);
    }

    private static IReadOnlyList<MigrationOperation> CrearOperaciones()
    {
        CreateTableOperation tablaPrincipal = new()
        {
            Name = "per_principal",
            Columns =
            {
                new AddColumnOperation
                {
                    Name = "id",
                    ClrType = typeof(int),
                    IsNullable = false
                }
            },
            PrimaryKey = new AddPrimaryKeyOperation
            {
                Table = "per_principal",
                Name = "per_pk_principal",
                Columns = ["id"]
            }
        };

        CreateTableOperation tablaHija = new()
        {
            Name = "per_hija",
            Columns =
            {
                new AddColumnOperation
                {
                    Name = "id",
                    ClrType = typeof(int),
                    IsNullable = false
                },
                new AddColumnOperation
                {
                    Name = "id_principal",
                    ClrType = typeof(int),
                    IsNullable = false
                }
            },
            PrimaryKey = new AddPrimaryKeyOperation
            {
                Table = "per_hija",
                Name = "per_pk_hija",
                Columns = ["id"]
            },
            ForeignKeys =
            {
                new AddForeignKeyOperation
                {
                    Table = "per_hija",
                    Name = "per_fk_hija_principal",
                    Columns = ["id_principal"],
                    PrincipalTable = "per_principal",
                    PrincipalColumns = ["id"]
                }
            }
        };

        return
        [
            tablaPrincipal,
            tablaHija,
            new CreateIndexOperation
            {
                Table = "per_hija",
                Name = "per_ix_hija_principal",
                Columns = ["id_principal"]
            },
            new AddColumnOperation
            {
                Table = "per_tercera",
                Name = "descripcion",
                ClrType = typeof(string),
                IsNullable = true,
                MaxLength = 50
            },
            new AddForeignKeyOperation
            {
                Table = "per_cuarta",
                Name = "per_fk_cuarta_principal",
                Columns = ["id_principal"],
                PrincipalTable = "per_principal",
                PrincipalColumns = ["id"]
            },
            new InsertDataOperation
            {
                Table = "per_principal",
                Columns = ["id"],
                ColumnTypes = ["int"],
                Values = new object[,] { { 1 } }
            },
            new CreateSequenceOperation
            {
                Name = "per_secuencia",
                ClrType = typeof(long)
            }
        ];
    }

    private static string Calificado(MotorBaseDatosMigracion motor, string esquema, string tabla)
    {
        return motor == MotorBaseDatosMigracion.PostgreSql
            ? $"{esquema}.{tabla}"
            : $"[{esquema}].[{tabla}]";
    }

    private static string EsquemaCreado(MotorBaseDatosMigracion motor, string esquema)
    {
        return motor == MotorBaseDatosMigracion.PostgreSql
            ? $"CREATE SCHEMA {esquema}"
            : $"SCHEMA_ID(N'{esquema}')";
    }

    private static string Unir(IReadOnlyList<MigrationCommand> comandos)
    {
        return string.Join(Environment.NewLine, comandos.Select(comando => comando.CommandText));
    }
}
