using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using PER.Mensajeria.Core.Constante;
using PER.Mensajeria.Datos.Migraciones;
using PER.Mensajeria.Entidad.DAO;

namespace DatosTest;

/// <summary>
/// El catalogo constante de tipos de mensaje debe coincidir con las filas que
/// siembra la configuracion del modelo de datos.
/// </summary>
public class CatalogoTiposMensajeTest
{
    public static TheoryData<MotorBaseDatosMigracion> Motores => new()
    {
        MotorBaseDatosMigracion.PostgreSql,
        MotorBaseDatosMigracion.SqlServer
    };

    [Theory]
    [MemberData(nameof(Motores))]
    public void TipoMensajeConstante_Todos_DebeCoincidirConElCatalogo(
        MotorBaseDatosMigracion motor)
    {
        using DbContext contexto = CrearContexto(motor);
        IEntityType? entidad = contexto
            .GetService<IDesignTimeModel>()
            .Model
            .FindEntityType(typeof(DAOTipoMensaje));

        Assert.NotNull(entidad);

        List<string> sembrados = entidad
            .GetSeedData()
            .Select(LeerId)
            .OrderBy(id => id, StringComparer.Ordinal)
            .ToList();
        List<string> constantes = TipoMensajeConstante.Todos
            .OrderBy(id => id, StringComparer.Ordinal)
            .ToList();

        Assert.Equal(constantes, sembrados);
    }

    private static string LeerId(object fila)
    {
        if (fila is DAOTipoMensaje tipo)
        {
            return tipo.ID;
        }

        if (fila is IDictionary<string, object?> valores)
        {
            KeyValuePair<string, object?> valor = valores.First(par =>
                string.Equals(
                    par.Key,
                    nameof(DAOTipoMensaje.ID),
                    StringComparison.OrdinalIgnoreCase));
            return Convert.ToString(
                    valor.Value,
                    System.Globalization.CultureInfo.InvariantCulture)
                ?? string.Empty;
        }

        throw new InvalidOperationException(
            $"No se pudo leer la fila sembrada de tipo {fila.GetType().FullName}.");
    }

    private static DbContext CrearContexto(MotorBaseDatosMigracion motor)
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
            return new ContextoMigracionMensajeriaPostgreSql(builder.Options, null);
        }

        DbContextOptionsBuilder<ContextoMigracionMensajeriaSqlServer> builderSqlServer = new();
        OpcionesContextoMigracion.Configurar(
            builderSqlServer,
            motor,
            "Server=localhost",
            null,
            OpcionesContextoMigracion.TablaHistorialMensajeria);
        return new ContextoMigracionMensajeriaSqlServer(builderSqlServer.Options, null);
    }
}
