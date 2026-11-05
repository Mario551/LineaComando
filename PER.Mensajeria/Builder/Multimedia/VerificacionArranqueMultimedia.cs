using Microsoft.Extensions.DependencyInjection;
using PER.Comandos.LineaComandos.Cola.Resultados;
using PER.Mensajeria.Core.Multimedia;

namespace PER.Mensajeria.Builder.Multimedia;

/// <summary>
/// Verificacion de arranque de la multimedia de comandos: si algun comando
/// registra <see cref="ProcesadorResultadoMultimediaComando"/>, el host debe haber
/// registrado al menos un proveedor de URL multimedia.
/// </summary>
public static class VerificacionArranqueMultimedia
{
    /// <summary>Mensaje de error que se muestra cuando falta el proveedor.</summary>
    public const string MensajeSinProveedor =
        "Hay comandos que devuelven multimedia (ProcesadorResultadoMultimediaComando) "
        + "pero no se registro ningun proveedor de URL multimedia. Registra al menos uno "
        + "con AgregarProveedorUrlMultimedia(...) al configurar PER.Mensajeria.";

    /// <summary>
    /// Lanza si hay comandos multimedia y no hay proveedores de URL registrados.
    /// </summary>
    public static void Verificar(IServiceProvider proveedor)
    {
        ArgumentNullException.ThrowIfNull(proveedor);

        IRegistroProcesadoresSerializacionResultadosComando? procesadores =
            proveedor.GetService<IRegistroProcesadoresSerializacionResultadosComando>();
        bool hayComandosMultimedia = procesadores?.ObtenerPorTipoVersion(
            ProcesadorResultadoMultimediaComando.TipoResultado,
            ProcesadorResultadoMultimediaComando.VersionResultado) is not null;

        if (!hayComandosMultimedia)
        {
            return;
        }

        IRegistroProveedoresUrlMultimedia? proveedores =
            proveedor.GetService<IRegistroProveedoresUrlMultimedia>();
        if (proveedores is not null && proveedores.Nombres.Count > 0)
        {
            return;
        }

        throw new InvalidOperationException(MensajeSinProveedor);
    }
}
