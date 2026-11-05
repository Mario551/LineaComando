using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using PER.Mensajeria.Core.Multimedia;
using PER.Mensajeria.Datos.Migraciones;
using PER.Mensajeria.Entidad.DAO;

namespace DatosTest.Multimedia;

public class TipoContenidoMultimediaCatalogoTest
{
    public static TheoryData<MotorBaseDatosMigracion> Motores => new()
    {
        MotorBaseDatosMigracion.PostgreSql,
        MotorBaseDatosMigracion.SqlServer
    };

    [Theory]
    [MemberData(nameof(Motores))]
    public void TipoContenidoMultimedia_Todos_DebenEstarEnElCatalogo(MotorBaseDatosMigracion motor)
    {
        using DbContext contexto = CrearContexto(motor);
        IEntityType? entidad = contexto
            .GetService<IDesignTimeModel>()
            .Model
            .FindEntityType(typeof(DAOTipoContenidoArchivo));

        Assert.NotNull(entidad);

        HashSet<string> idsSembrados = new(
            entidad
                .GetSeedData()
                .Select(LeerID)
                .Where(id => !string.IsNullOrWhiteSpace(id)),
            StringComparer.OrdinalIgnoreCase);

        foreach (TipoContenidoMultimedia tipo in TipoContenidoMultimedia.Todos)
        {
            Assert.Contains(tipo.Mime, idsSembrados);
        }
    }

    private static string LeerID(object fila)
    {
        if (fila is DAOTipoContenidoArchivo tipo)
        {
            return tipo.ID;
        }

        if (fila is IDictionary<string, object?> valores)
        {
            KeyValuePair<string, object?> valor = valores.First(par =>
                string.Equals(par.Key, nameof(DAOTipoContenidoArchivo.ID), StringComparison.OrdinalIgnoreCase));
            return Convert.ToString(valor.Value, System.Globalization.CultureInfo.InvariantCulture)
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
