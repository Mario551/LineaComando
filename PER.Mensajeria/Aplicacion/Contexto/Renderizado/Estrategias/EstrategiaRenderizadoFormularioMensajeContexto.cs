using PER.Mensajeria.Core.Constante;
using PER.Mensajeria.Entidad.DTO;

namespace PER.Mensajeria.Aplicacion.Contexto.Renderizado.Estrategias;

/// <summary>
/// Aplana los campos de un formulario como <c>ruta = valor</c>.
/// </summary>
public sealed class EstrategiaRenderizadoFormularioMensajeContexto :
    IEstrategiaRenderizadoMensajeContexto
{
    private const string ValorVacio = "(vacío)";

    public IReadOnlyCollection<string> TiposMensaje { get; } = [TipoMensajeConstante.Formulario];

    public string? Renderizar(MensajeEntranteContexto mensaje)
    {
        List<string> campos = mensaje.CamposFormulario
            .OrderBy(campo => campo.Orden)
            .Select(DescribirCampo)
            .ToList();

        return campos.Count == 0
            ? "Envió el formulario"
            : $"Envió el formulario: {string.Join("; ", campos)}";
    }

    private static string DescribirCampo(DTOCampoFormularioMensaje campo)
    {
        string valor = string.IsNullOrEmpty(campo.Valor) ? ValorVacio : campo.Valor;
        return $"{campo.Ruta} = {valor}";
    }
}
