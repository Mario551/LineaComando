using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using PER.Mensajeria.Datos.Migraciones;
using PER.Mensajeria.Entidad.Catalogos;
using PER.Mensajeria.Entidad.DAO;

namespace DatosTest;

public class CatalogoContextoIATest
{
    public static TheoryData<MotorBaseDatosMigracion> Motores => new()
    {
        MotorBaseDatosMigracion.PostgreSql,
        MotorBaseDatosMigracion.SqlServer
    };

    [Theory]
    [MemberData(nameof(Motores))]
    public void RolesContextoIA_DebenCoincidirConHasData(MotorBaseDatosMigracion motor)
    {
        using DbContext contexto = CrearContexto(motor);
        IEntityType? entidad = contexto
            .GetService<IDesignTimeModel>()
            .Model
            .FindEntityType(typeof(DAORolContextoIA));

        Assert.NotNull(entidad);

        List<string> filas = entidad
            .GetSeedData()
            .Select(LeerID)
            .OrderBy(id => id, StringComparer.Ordinal)
            .ToList();
        List<string> esperadas = RolContextoIAConstante
            .Todos
            .OrderBy(id => id, StringComparer.Ordinal)
            .ToList();

        Assert.Equal(esperadas, filas);
    }

    [Theory]
    [MemberData(nameof(Motores))]
    public void TiposEntradaContextoIA_DebenCoincidirConHasData(MotorBaseDatosMigracion motor)
    {
        using DbContext contexto = CrearContexto(motor);
        IEntityType? entidad = contexto
            .GetService<IDesignTimeModel>()
            .Model
            .FindEntityType(typeof(DAOTipoEntradaContextoIA));

        Assert.NotNull(entidad);

        List<string> filas = entidad
            .GetSeedData()
            .Select(LeerID)
            .OrderBy(id => id, StringComparer.Ordinal)
            .ToList();
        List<string> esperadas = TipoEntradaContextoIAConstante
            .Todos
            .OrderBy(id => id, StringComparer.Ordinal)
            .ToList();

        Assert.Equal(esperadas, filas);
    }

    [Fact]
    public void Constantes_DebenConservarValoresLiterales()
    {
        Assert.Equal("system", RolContextoIAConstante.Sistema);
        Assert.Equal("user", RolContextoIAConstante.Usuario);
        Assert.Equal("assistant", RolContextoIAConstante.Asistente);
        Assert.Equal("tool", RolContextoIAConstante.Herramienta);

        Assert.Equal("mensaje_entrada", TipoEntradaContextoIAConstante.MensajeEntrada);
        Assert.Equal("decision_comando", TipoEntradaContextoIAConstante.DecisionComando);
        Assert.Equal("decision_consulta_mensajes_linea_anterior", TipoEntradaContextoIAConstante.DecisionConsultaMensajesLineaAnterior);
        Assert.Equal("decision_ver_archivo", TipoEntradaContextoIAConstante.DecisionVerArchivo);
        Assert.Equal("respuesta_final", TipoEntradaContextoIAConstante.RespuestaFinal);
        Assert.Equal("no_responder", TipoEntradaContextoIAConstante.NoResponder);
        Assert.Equal("error_intencion", TipoEntradaContextoIAConstante.ErrorIntencion);
        Assert.Equal("resultado_comando", TipoEntradaContextoIAConstante.ResultadoComando);
        Assert.Equal("resultado_consulta_mensajes_linea_anterior", TipoEntradaContextoIAConstante.ResultadoConsultaMensajesLineaAnterior);
        Assert.Equal("resultado_ver_archivo", TipoEntradaContextoIAConstante.ResultadoVerArchivo);
        Assert.Equal("resultado_validacion_salida", TipoEntradaContextoIAConstante.ResultadoValidacionSalida);
        Assert.Equal("limite_ventana", TipoEntradaContextoIAConstante.LimiteVentana);
    }

    private static string LeerID(object fila)
    {
        if (fila is DAORolContextoIA rol)
        {
            return rol.ID;
        }

        if (fila is DAOTipoEntradaContextoIA tipoEntrada)
        {
            return tipoEntrada.ID;
        }

        if (fila is IDictionary<string, object?> valores)
        {
            return ObtenerValor(valores, "ID");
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
