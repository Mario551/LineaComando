using Microsoft.Extensions.DependencyInjection;
using PER.Comandos.LineaComandos.Builder;
using PER.Mensajeria.Builder.Multimedia;
using PER.Mensajeria.Datos.Esquema;

namespace PER.Mensajeria.Builder;

public static class MensajeriaBuilderExtension
{
    public static LineaComandoBuilder AgregarMensajeria(
        this LineaComandoBuilder lineaComandoBuilder,
        Action<IMensajeriaBuilder> configurar)
    {
        MensajeriaBuilder builder = new(lineaComandoBuilder.Services);

        // El host decide primero; la herencia de LineaComando solo rellena el hueco.
        configurar(builder);

        if (builder.BaseDatosConfigurada)
        {
            ValidarMismoMotor(lineaComandoBuilder, builder);
        }
        else
        {
            HeredarBaseDatosLineaComando(lineaComandoBuilder, builder);
        }

        lineaComandoBuilder.AgregarInicializadorExterno(async (proveedor, _, cancellationToken) =>
        {
            VerificacionArranqueMultimedia.Verificar(proveedor);
            await proveedor.GetRequiredService<IInicializadorEsquemaMensajeria>()
                .InicializarAsync(cancellationToken);
        });

        return lineaComandoBuilder;
    }

    public static IServiceCollection AgregarMensajeria(
        this IServiceCollection servicios,
        Action<IMensajeriaBuilder> configurar)
    {
        MensajeriaBuilder builder = new(servicios);
        configurar(builder);
        return servicios;
    }

    private static void HeredarBaseDatosLineaComando(
        LineaComandoBuilder lineaComandoBuilder,
        MensajeriaBuilder builder)
    {
        if (lineaComandoBuilder.TipoBaseDatos == LineaComandoBuilder.POSTGRESQL)
        {
            builder.UsarPostgreSQL(
                lineaComandoBuilder.ConnectionString,
                lineaComandoBuilder.EsquemaBaseDatos);
            return;
        }

        if (lineaComandoBuilder.TipoBaseDatos == LineaComandoBuilder.SQLSERVER)
        {
            builder.UsarSqlServer(
                lineaComandoBuilder.ConnectionString,
                lineaComandoBuilder.EsquemaBaseDatos);
            return;
        }

        throw new NotSupportedException("PER.Mensajeria soporta PostgreSQL y SQL Server en esta etapa.");
    }

    private static void ValidarMismoMotor(
        LineaComandoBuilder lineaComandoBuilder,
        MensajeriaBuilder builder)
    {
        if (lineaComandoBuilder.TipoBaseDatos == LineaComandoBuilder.NONE)
        {
            return;
        }

        int motorMensajeria = builder.ProveedorBaseDatos == ProveedorBaseDatosMensajeria.PostgreSql
            ? LineaComandoBuilder.POSTGRESQL
            : LineaComandoBuilder.SQLSERVER;

        if (lineaComandoBuilder.TipoBaseDatos != motorMensajeria)
        {
            throw new InvalidOperationException(
                "LineaComando y Mensajeria deben usar el mismo motor de base de datos: "
                + $"LineaComando usa {DescribirMotor(lineaComandoBuilder.TipoBaseDatos)} y "
                + $"Mensajeria usa {DescribirMotor(motorMensajeria)}. El despliegue (migrar.sh) "
                + "aplica un unico --proveedor a ambos.");
        }
    }

    private static string DescribirMotor(int tipoBaseDatos)
    {
        return tipoBaseDatos switch
        {
            LineaComandoBuilder.POSTGRESQL => "PostgreSQL",
            LineaComandoBuilder.SQLSERVER => "SQL Server",
            LineaComandoBuilder.SQLITE => "SQLite",
            _ => "ninguno"
        };
    }
}
