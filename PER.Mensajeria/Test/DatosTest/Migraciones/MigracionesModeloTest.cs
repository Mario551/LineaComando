using System.Collections;
using System.Reflection;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.Migrations.Operations;
using PER.Mensajeria.Datos.Infobip.Migraciones;
using PER.Mensajeria.Datos.Migraciones;

namespace DatosTest.Migraciones;

public class MigracionesModeloTest
{
    public static TheoryData<MotorBaseDatosMigracion, string> Contextos => new()
    {
        { MotorBaseDatosMigracion.PostgreSql, "Mensajeria" },
        { MotorBaseDatosMigracion.SqlServer, "Mensajeria" },
        { MotorBaseDatosMigracion.PostgreSql, "Infobip" },
        { MotorBaseDatosMigracion.SqlServer, "Infobip" }
    };

    [Theory]
    [MemberData(nameof(Contextos))]
    public void Modelo_NoDebeTenerCambiosPendientes(
        MotorBaseDatosMigracion motor,
        string componente)
    {
        using DbContext contexto = CrearContexto(motor, componente, null);

        Assert.False(
            contexto.Database.HasPendingModelChanges(),
            $"El modelo de {componente}/{motor} tiene cambios sin migracion.");
    }

    [Theory]
    [MemberData(nameof(Contextos))]
    public void Migraciones_NoDebenLlevarEsquemaEscrito(
        MotorBaseDatosMigracion motor,
        string componente)
    {
        using DbContext contexto = CrearContexto(motor, componente, null);
        IMigrationsAssembly ensamblado = contexto.GetService<IMigrationsAssembly>();
        int migraciones = 0;

        foreach (TypeInfo tipo in ensamblado.Migrations.Values)
        {
            if (Activator.CreateInstance(tipo.AsType()) is not Migration migracion)
            {
                Assert.Fail($"No se pudo crear la migracion {tipo.FullName}.");
                continue;
            }

            migraciones++;
            AssertSinEsquema(migracion.UpOperations, tipo.Name);
            AssertSinEsquema(migracion.DownOperations, tipo.Name);
        }

        ComponenteMigracion componenteMigracion = componente == "Mensajeria"
            ? ComponenteMigracion.Mensajeria
            : ComponenteMigracion.Infobip;
        int esperadas = new MigradorMensajeria()
            .ObtenerMigraciones(motor, componenteMigracion)
            .Count;
        Assert.Equal(esperadas, migraciones);
    }

    private static void AssertSinEsquema(
        IEnumerable<MigrationOperation> operaciones,
        string nombreMigracion)
    {
        foreach (MigrationOperation operacion in operaciones)
        {
            Assert.False(
                operacion is EnsureSchemaOperation,
                $"La migracion {nombreMigracion} crea el esquema explicitamente.");

            foreach (string? esquema in ObtenerEsquemas(operacion))
            {
                Assert.True(
                    string.IsNullOrWhiteSpace(esquema),
                    $"La migracion {nombreMigracion} escribe el esquema '{esquema}'.");
            }
        }
    }

    private static IEnumerable<string?> ObtenerEsquemas(MigrationOperation operacion)
    {
        foreach (PropertyInfo propiedad in operacion.GetType().GetProperties(BindingFlags.Public | BindingFlags.Instance))
        {
            if (propiedad.GetIndexParameters().Length > 0)
            {
                continue;
            }

            object? valor;
            try
            {
                valor = propiedad.GetValue(operacion);
            }
            catch (TargetInvocationException)
            {
                continue;
            }

            if (valor is string texto
                && propiedad.Name is "Schema" or "PrincipalSchema" or "NewSchema" or "OldSchema")
            {
                yield return texto;
                continue;
            }

            if (valor is MigrationOperation anidada)
            {
                foreach (string? esquema in ObtenerEsquemas(anidada))
                {
                    yield return esquema;
                }

                continue;
            }

            if (valor is IEnumerable coleccion and not string)
            {
                foreach (object? elemento in coleccion)
                {
                    if (elemento is MigrationOperation operacionAnidada)
                    {
                        foreach (string? esquema in ObtenerEsquemas(operacionAnidada))
                        {
                            yield return esquema;
                        }
                    }
                }
            }
        }
    }

    private static DbContext CrearContexto(
        MotorBaseDatosMigracion motor,
        string componente,
        string? esquema)
    {
        if (componente == "Infobip")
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

        DbContextOptionsBuilder<ContextoMigracionMensajeriaSqlServer> builderMensajeria = new();
        OpcionesContextoMigracion.Configurar(
            builderMensajeria,
            motor,
            "Server=localhost",
            esquema,
            OpcionesContextoMigracion.TablaHistorialMensajeria);
        return new ContextoMigracionMensajeriaSqlServer(builderMensajeria.Options, esquema);
    }
}
