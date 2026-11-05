using System.Globalization;
using PER.Mensajeria.Core.Constante;
using PER.Mensajeria.Entidad.DTO;
using PER.Mensajeria.Entidad.Infobip.DAO;

namespace PER.Mensajeria.Aplicacion.Infobip.Mapeo.Estrategias;

/// <summary>
/// Aplana la respuesta de un formulario Flow de Infobip en una fila por cada
/// valor hoja, conservando la ruta de claves e indices.
/// </summary>
public class ConversionFormularioInfobip : IEstrategiaConversionMensajeInfobip
{
    private const string TipoNodoObjeto = "OBJECT";
    private const string TipoNodoArreglo = "ARRAY";

    public IReadOnlyCollection<string> TiposInfobip { get; } = ["INTERACTIVE_FLOW_REPLY"];

    public ResultadoConversionMensajeEntranteInfobip Convertir(
        WebhookReceiptInfobip recepcion)
    {
        ArgumentNullException.ThrowIfNull(recepcion);
        InboundMessageInfobip mensaje = recepcion.InboundMessageInfobip;
        FlowReplyMessageInfobip? formulario = mensaje.FlowReplyMessageInfobip;
        if (formulario is null)
        {
            return ResultadoConversionMensajeEntranteInfobip.Fallo(
                "La recepcion INTERACTIVE_FLOW_REPLY no contiene su detalle persistido.");
        }

        IReadOnlyList<FlowResponseNodeInfobip> todos =
            formulario.FlowResponseNodesInfobip.ToList();
        List<DTOCampoFormularioMensaje> campos = [];

        foreach (FlowResponseNodeInfobip raiz in Ordenar(
            todos.Where(nodo => EsRaiz(nodo))))
        {
            Recorrer(raiz, string.Empty, todos, campos);
        }

        return ResultadoConversionMensajeEntranteInfobip.Exito(
            CreacionSolicitudMensajeEntranteInfobip.Crear(
                recepcion,
                TipoMensajeConstante.Formulario,
                formulario.Text,
                [],
                camposFormulario: campos));
    }

    private static bool EsRaiz(FlowResponseNodeInfobip nodo)
    {
        return nodo.Parent is null
            && nodo.RecordIdFlowResponseNodesInfobipParent is null;
    }

    private static void Recorrer(
        FlowResponseNodeInfobip nodo,
        string rutaPadre,
        IReadOnlyList<FlowResponseNodeInfobip> todos,
        List<DTOCampoFormularioMensaje> campos)
    {
        string ruta = ConstruirRuta(rutaPadre, nodo);

        if (nodo.NodeType is TipoNodoObjeto or TipoNodoArreglo)
        {
            foreach (FlowResponseNodeInfobip hijo in Ordenar(ObtenerHijos(nodo, todos)))
            {
                Recorrer(hijo, ruta, todos, campos);
            }

            return;
        }

        campos.Add(new DTOCampoFormularioMensaje
        {
            Orden = campos.Count + 1,
            Ruta = ruta,
            Valor = ObtenerValor(nodo)
        });
    }

    private static string ConstruirRuta(
        string rutaPadre,
        FlowResponseNodeInfobip nodo)
    {
        if (nodo.ElementIndex.HasValue)
        {
            return $"{rutaPadre}[{nodo.ElementIndex.Value.ToString(CultureInfo.InvariantCulture)}]";
        }

        if (string.IsNullOrWhiteSpace(nodo.Key))
        {
            return rutaPadre;
        }

        return string.IsNullOrWhiteSpace(rutaPadre)
            ? nodo.Key
            : $"{rutaPadre}.{nodo.Key}";
    }

    private static string? ObtenerValor(FlowResponseNodeInfobip nodo)
    {
        if (nodo.TextValue is not null)
        {
            return nodo.TextValue;
        }

        if (nodo.NumericValue.HasValue)
        {
            return nodo.NumericValue.Value.ToString(CultureInfo.InvariantCulture);
        }

        if (nodo.BooleanValue.HasValue)
        {
            return nodo.BooleanValue.Value ? "true" : "false";
        }

        return null;
    }

    /// <summary>
    /// Usa la navegacion <c>Children</c> cuando esta disponible y, si el agregado
    /// llega plano, reconstruye los hijos por el identificador del padre.
    /// </summary>
    private static IEnumerable<FlowResponseNodeInfobip> ObtenerHijos(
        FlowResponseNodeInfobip nodo,
        IReadOnlyList<FlowResponseNodeInfobip> todos)
    {
        if (nodo.Children.Count > 0)
        {
            return nodo.Children;
        }

        if (nodo.RecordId == 0)
        {
            return [];
        }

        return todos.Where(hijo =>
            hijo.RecordIdFlowResponseNodesInfobipParent == nodo.RecordId);
    }

    private static IEnumerable<FlowResponseNodeInfobip> Ordenar(
        IEnumerable<FlowResponseNodeInfobip> nodos)
    {
        return nodos
            .OrderBy(nodo => nodo.ElementIndex ?? int.MaxValue)
            .ThenBy(nodo => nodo.RecordId);
    }
}
