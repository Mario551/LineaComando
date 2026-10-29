using PER.Mensajeria.Datos.Esquema;
using PER.Mensajeria.Datos.Migraciones;

namespace PER.Mensajeria.Datos.Infobip.Esquema;

/// <summary>
/// Modulo Infobip del arranque: no crea tablas, solo informa de las migraciones
/// de Infobip que faltan en el esquema.
/// </summary>
public sealed class InicializadorModuloEsquemaInfobip :
    IInicializadorModuloEsquemaMensajeria
{
    public string Nombre => "infobip";

    public Task<IReadOnlyList<string>> ObtenerPendientesAsync(
        ConfiguracionInicializacionEsquemaMensajeria configuracion,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(configuracion);
        configuracion.Validar();
        string esquema = configuracion.ObtenerEsquema();
        MigradorMensajeria migrador = new();

        return migrador.ObtenerPendientesAsync(
            configuracion.ObtenerMotorMigracion(),
            configuracion.CadenaConexion,
            esquema,
            ComponenteMigracion.Infobip,
            cancellationToken);
    }
}
