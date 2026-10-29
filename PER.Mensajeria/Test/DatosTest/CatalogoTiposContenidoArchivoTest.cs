using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using PER.Mensajeria.Datos.Migraciones;
using PER.Mensajeria.Entidad.Catalogos;
using PER.Mensajeria.Entidad.DAO;

namespace DatosTest;

public class CatalogoTiposContenidoArchivoTest
{
    public static TheoryData<MotorBaseDatosMigracion> Motores => new()
    {
        MotorBaseDatosMigracion.PostgreSql,
        MotorBaseDatosMigracion.SqlServer
    };

    [Theory]
    [MemberData(nameof(Motores))]
    public void Catalogo_DebeCoincidirConHasData(MotorBaseDatosMigracion motor)
    {
        using DbContext contexto = CrearContexto(motor);
        IEntityType? entidad = contexto
            .GetService<IDesignTimeModel>()
            .Model
            .FindEntityType(typeof(DAOTipoContenidoArchivo));

        Assert.NotNull(entidad);

        List<(string Mime, string Descripcion)> filas = entidad
            .GetSeedData()
            .Select(LeerFila)
            .OrderBy(fila => fila.Mime, StringComparer.Ordinal)
            .ToList();
        List<(string Mime, string Descripcion)> esperadas = CatalogoTiposContenidoArchivo
            .Tipos
            .Select(tipo => (tipo.Mime, tipo.Descripcion))
            .OrderBy(tipo => tipo.Mime, StringComparer.Ordinal)
            .ToList();

        Assert.Equal(esperadas, filas);
    }

    [Fact]
    public void Catalogo_FilasExistentes_DebenConservarIdYDescripcion()
    {
        Dictionary<string, string> existentes = new()
        {
            ["image/jpeg"] = "Imagen JPEG",
            ["image/png"] = "Imagen PNG",
            ["audio/ogg"] = "Audio OGG",
            ["audio/mpeg"] = "Audio MPEG",
            ["video/mp4"] = "Video MP4",
            ["application/pdf"] = "Documento PDF"
        };

        foreach ((string mime, string descripcion) in existentes)
        {
            TipoContenidoArchivo fila = Assert.Single(
                CatalogoTiposContenidoArchivo.Tipos,
                tipo => tipo.Mime == mime);

            Assert.Equal(descripcion, fila.Descripcion);
            Assert.True(CatalogoTiposContenidoArchivo.Contiene(mime));
        }
    }

    private static (string Mime, string Descripcion) LeerFila(object fila)
    {
        if (fila is DAOTipoContenidoArchivo tipo)
        {
            return (tipo.ID, tipo.Descripcion);
        }

        if (fila is IDictionary<string, object?> valores)
        {
            return (
                ObtenerValor(valores, nameof(DAOTipoContenidoArchivo.ID)),
                ObtenerValor(valores, nameof(DAOTipoContenidoArchivo.Descripcion)));
        }

        throw new InvalidOperationException(
            $"No se pudo leer la fila sembrada de tipo {fila.GetType().FullName}.");
    }

    private static string ObtenerValor(IDictionary<string, object?> valores, string propiedad)
    {
        KeyValuePair<string, object?> valor = valores.First(par =>
            string.Equals(par.Key, propiedad, StringComparison.OrdinalIgnoreCase));
        return Convert.ToString(valor.Value, System.Globalization.CultureInfo.InvariantCulture)
            ?? string.Empty;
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
