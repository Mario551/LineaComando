using System.Globalization;
using PER.Mensajeria.Entidad.DTO;
using PER.Mensajeria.Entidad.Infobip.DAO;

namespace PER.Mensajeria.Aplicacion.Infobip.Mapeo.Estrategias;

/// <summary>
/// Conversion por defecto: produce un mensaje generico <c>no_soportado</c> con un
/// aviso legible y los datos del proveedor que necesita la notificacion al
/// administrador.
/// </summary>
public class ConversionNoSoportadoInfobip : IEstrategiaConversionMensajeInfobip
{
    public const string TipoMensaje = "no_soportado";
    public const string MotivoNoSoportadoPorWhatsApp = "no_soportado_por_whatsapp";
    public const string MotivoContenidoInfectado = "contenido_infectado";
    public const string MotivoSinEstrategia = "sin_estrategia";
    public const string MotivoTipoDesactivado = "tipo_desactivado";
    public const string AvisoNoSoportado =
        "[El usuario envi\u00f3 un mensaje de tipo UNSUPPORTED que no se puede procesar]";
    public const string AvisoContenidoInfectado =
        "[El usuario envi\u00f3 un contenido que fue bloqueado por contener malware]";

    public IReadOnlyCollection<string> TiposInfobip { get; } = ["UNSUPPORTED", "INFECTED_CONTENT"];

    public bool EsConversionPorDefecto => true;

    public ResultadoConversionMensajeEntranteInfobip Convertir(
        WebhookReceiptInfobip recepcion)
    {
        ArgumentNullException.ThrowIfNull(recepcion);
        InboundMessageInfobip mensaje = recepcion.InboundMessageInfobip;
        (string aviso, string motivo) = mensaje.Type switch
        {
            "UNSUPPORTED" => (AvisoNoSoportado, MotivoNoSoportadoPorWhatsApp),
            "INFECTED_CONTENT" => (AvisoContenidoInfectado, MotivoContenidoInfectado),
            _ => (
                $"[El usuario envi\u00f3 un mensaje de tipo {mensaje.Type} que no se puede procesar]",
                MotivoSinEstrategia)
        };

        return ResultadoConversionMensajeEntranteInfobip.Exito(
            CreacionSolicitudMensajeEntranteInfobip.Crear(
                recepcion,
                TipoMensaje,
                aviso,
                [],
                ConstruirDatosProveedor(recepcion, motivo)));
    }

    private static List<DTODatoProveedor> ConstruirDatosProveedor(
        WebhookReceiptInfobip recepcion,
        string motivo)
    {
        InboundMessageInfobip mensaje = recepcion.InboundMessageInfobip;
        List<DTODatoProveedor> datos = [];

        Agregar(datos, "proveedor", "infobip");
        Agregar(datos, "tipo_proveedor", mensaje.Type);
        Agregar(datos, "motivo", motivo);
        Agregar(datos, "nombre_remitente", recepcion.Name);
        Agregar(datos, "destinatario", recepcion.To);
        Agregar(
            datos,
            "id_recepcion_infobip",
            recepcion.RecordId.ToString(CultureInfo.InvariantCulture));
        Agregar(datos, "mensaje_citado", mensaje.MessageContextInfobip?.Id);

        if (mensaje.Type == "INFECTED_CONTENT")
        {
            Agregar(datos, "contenido.Malware", mensaje.InfectedContentMessageInfobip?.Malware);
        }

        MessageReferralInfobip? referral = mensaje.MessageReferralInfobip;
        if (referral is not null)
        {
            Agregar(datos, "referral.sourceType", referral.SourceType);
            Agregar(datos, "referral.sourceId", referral.SourceId);
            Agregar(datos, "referral.sourceUrl", referral.SourceUrl);
            Agregar(datos, "referral.headline", referral.Headline);
            Agregar(datos, "referral.body", referral.Body);
            Agregar(datos, "referral.type", referral.Type);
            Agregar(datos, "referral.url", referral.Url);
            Agregar(datos, "referral.ctwaClickId", referral.CtwaClickId);
        }

        return datos;
    }

    /// <summary>
    /// Convierte en <c>no_soportado</c> un mensaje cuyo tipo generico el host
    /// desactivo por configuracion. Conserva solo los datos del proveedor; los
    /// datos propios del tipo (pedido, contactos, etc.) se descartan.
    /// </summary>
    public static ResultadoConversionMensajeEntranteInfobip ConvertirTipoDesactivado(
        WebhookReceiptInfobip recepcion,
        string tipoGenerico)
    {
        ArgumentNullException.ThrowIfNull(recepcion);
        ArgumentException.ThrowIfNullOrWhiteSpace(tipoGenerico);

        InboundMessageInfobip mensaje = recepcion.InboundMessageInfobip;
        string aviso =
            $"[El usuario envi\u00f3 un mensaje de tipo {mensaje.Type} ({tipoGenerico}), "
            + "que est\u00e1 desactivado]";
        List<DTODatoProveedor> datos = ConstruirDatosProveedor(
            recepcion,
            MotivoTipoDesactivado);
        datos.Add(new DTODatoProveedor
        {
            Clave = "tipo_generico",
            Valor = tipoGenerico
        });

        return ResultadoConversionMensajeEntranteInfobip.Exito(
            CreacionSolicitudMensajeEntranteInfobip.Crear(
                recepcion,
                TipoMensaje,
                aviso,
                [],
                datos));
    }

    private static void Agregar(List<DTODatoProveedor> datos, string clave, string? valor)
    {
        if (string.IsNullOrWhiteSpace(valor))
        {
            return;
        }

        datos.Add(new DTODatoProveedor { Clave = clave, Valor = valor });
    }
}
