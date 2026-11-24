using System.Globalization;
using Microsoft.EntityFrameworkCore;
using PER.Mensajeria.Aplicacion.Notificacion;
using PER.Mensajeria.Core.Constante;
using PER.Mensajeria.Core.Notificacion;
using PER.Mensajeria.Datos.UnitOfWork;
using PER.Mensajeria.Entidad.Infobip.DAO;

namespace PER.Mensajeria.Aplicacion.Infobip.InformeEntrega;

/// <summary>Aplica un informe ya guardado y enlazado; los cambios de estado son condicionales y nunca retroceden.</summary>
public sealed class AplicacionInformeEntregaInfobip
{
    private const int CodigoVentanaCerrada = 7010;

    private static readonly string[] EstadosQueAvanzanAEntregado =
    [
        EstadoEnvioMensajeConstante.Pendiente,
        EstadoEnvioMensajeConstante.Enviado
    ];

    private static readonly string[] EstadosQueNoPasanANoEntregado =
    [
        EstadoEnvioMensajeConstante.Leido,
        EstadoEnvioMensajeConstante.Entregado,
        EstadoEnvioMensajeConstante.NoEntregado
    ];

    private static readonly HashSet<string> GruposNoEntregado = new(StringComparer.OrdinalIgnoreCase)
    {
        "UNDELIVERABLE",
        "REJECTED",
        "EXPIRED"
    };

    private readonly IUnitOfWork unitOfWork;
    private readonly IRegistroNotificacionAdministrador registroNotificacion;

    public AplicacionInformeEntregaInfobip(
        IUnitOfWork unitOfWork,
        IRegistroNotificacionAdministrador registroNotificacion)
    {
        this.unitOfWork = unitOfWork;
        this.registroNotificacion = registroNotificacion;
    }

    public async Task<ResultadoAplicacionInformeEntregaInfobip> AplicarAsync(
        DAOInformeEntregaInfobip informe,
        DAOIntentoEnvioMensajeInfobip intento,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(informe);
        ArgumentNullException.ThrowIfNull(intento);
        long idEnvio = intento.IDEnvioMensaje;
        bool pasoANoEntregado = false;

        if (string.Equals(informe.GrupoEstadoInfobip, "DELIVERED", StringComparison.OrdinalIgnoreCase))
        {
            await unitOfWork.EnvioMensajeRepositorio.Get()
                .Where(envio => envio.ID == idEnvio
                    && EstadosQueAvanzanAEntregado.Contains(envio.IDEstadoEnvioMensaje))
                .ExecuteUpdateAsync(
                    actualizacion => actualizacion
                        .SetProperty(envio => envio.IDEstadoEnvioMensaje, EstadoEnvioMensajeConstante.Entregado)
                        .SetProperty(envio => envio.Error, (string?)null),
                    cancellationToken);
        }
        else if (GruposNoEntregado.Contains(informe.GrupoEstadoInfobip))
        {
            string error = CrearTextoError(informe);
            int actualizados = await unitOfWork.EnvioMensajeRepositorio.Get()
                .Where(envio => envio.ID == idEnvio
                    && !EstadosQueNoPasanANoEntregado.Contains(envio.IDEstadoEnvioMensaje))
                .ExecuteUpdateAsync(
                    actualizacion => actualizacion
                        .SetProperty(envio => envio.IDEstadoEnvioMensaje, EstadoEnvioMensajeConstante.NoEntregado)
                        .SetProperty(envio => envio.Error, error),
                    cancellationToken);
            pasoANoEntregado = actualizados > 0;
        }

        var envioActual = await unitOfWork.EnvioMensajeRepositorio.GetNoTracking()
            .Where(envio => envio.ID == idEnvio)
            .Select(envio => new { envio.ID, envio.IDMensaje, envio.IDEstadoEnvioMensaje })
            .SingleOrDefaultAsync(cancellationToken);

        if (pasoANoEntregado && envioActual is not null)
        {
            await RegistrarNotificacionNoEntregadoAsync(
                informe,
                intento,
                envioActual.ID,
                envioActual.IDMensaje,
                cancellationToken);
        }

        return new ResultadoAplicacionInformeEntregaInfobip(
            envioActual?.IDEstadoEnvioMensaje,
            pasoANoEntregado);
    }

    private async Task RegistrarNotificacionNoEntregadoAsync(
        DAOInformeEntregaInfobip informe,
        DAOIntentoEnvioMensajeInfobip intento,
        long idEnvio,
        long idMensaje,
        CancellationToken cancellationToken)
    {
        var mensaje = await unitOfWork.MensajeRepositorio.GetNoTracking()
            .Where(mensajeActual => mensajeActual.ID == idMensaje)
            .Select(mensajeActual => new { mensajeActual.IDLineaConversacion, mensajeActual.TelefonoDestino })
            .SingleOrDefaultAsync(cancellationToken);
        long? idConversacion = null;

        if (mensaje is not null)
        {
            idConversacion = await unitOfWork.LineaConversacionRepositorio.GetNoTracking()
                .Where(linea => linea.ID == mensaje.IDLineaConversacion)
                .Select(linea => (long?)linea.IDConversacion)
                .SingleOrDefaultAsync(cancellationToken);
        }

        string destinatario = NuloSiVacio(informe.Destinatario)
            ?? mensaje?.TelefonoDestino
            ?? intento.MessageIDInfobip
            ?? string.Empty;
        List<DatoNotificacionAdministrador> datos = [];
        AgregarDato(datos, "id_mensaje", idMensaje.ToString(CultureInfo.InvariantCulture));
        AgregarDato(datos, "id_conversacion", idConversacion?.ToString(CultureInfo.InvariantCulture));
        AgregarDato(datos, "id_envio_mensaje", idEnvio.ToString(CultureInfo.InvariantCulture));
        AgregarDato(datos, "message_id_infobip", NuloSiVacio(informe.MessageIDInfobip) ?? intento.MessageIDInfobip);
        AgregarDato(datos, "destinatario", destinatario);
        AgregarDato(datos, "estado_infobip", informe.EstadoInfobip);
        AgregarDato(datos, "grupo_estado_infobip", informe.GrupoEstadoInfobip);
        AgregarDato(datos, "id_error_infobip", informe.IDErrorInfobip?.ToString(CultureInfo.InvariantCulture));
        AgregarDato(datos, "error_infobip", informe.ErrorInfobip);
        AgregarDato(datos, "descripcion_error_infobip", informe.DescripcionErrorInfobip);
        AgregarDato(
            datos,
            "error_permanente",
            informe.ErrorPermanente is bool permanente
                ? (permanente ? "true" : "false")
                : null);
        AgregarDato(datos, "enviado_en", informe.EnviadoEn?.ToString("O", CultureInfo.InvariantCulture));
        AgregarDato(datos, "finalizado_en", informe.FinalizadoEn?.ToString("O", CultureInfo.InvariantCulture));
        AgregarDato(datos, "callback_data", informe.CallbackData);

        await registroNotificacion.RegistrarAsync(
            new SolicitudRegistroNotificacionAdministrador
            {
                Tipo = TipoNotificacionAdministradorConstante.MensajeNoEntregado,
                Resumen = CrearResumen(informe, destinatario),
                IDConversacion = idConversacion,
                IDMensaje = idMensaje,
                FechaCreacion = informe.FechaRecepcion,
                Datos = datos
            },
            cancellationToken);
    }

    private static string CrearTextoError(DAOInformeEntregaInfobip informe)
    {
        string nombre = NuloSiVacio(informe.ErrorInfobip) ?? NuloSiVacio(informe.EstadoInfobip) ?? "ERROR";
        string descripcion = NuloSiVacio(informe.DescripcionErrorInfobip)
            ?? NuloSiVacio(informe.DescripcionEstadoInfobip)
            ?? string.Empty;
        string codigo = (informe.IDErrorInfobip ?? informe.IDEstadoInfobip)
            .ToString(CultureInfo.InvariantCulture);

        return string.IsNullOrWhiteSpace(descripcion)
            ? $"{nombre} ({codigo})"
            : $"{nombre} ({codigo}): {descripcion}";
    }

    private static string CrearResumen(DAOInformeEntregaInfobip informe, string destinatario)
    {
        if (informe.IDErrorInfobip == CodigoVentanaCerrada)
        {
            return $"Mensaje no entregado a {destinatario}: fuera de la ventana de 24 h "
                + "(7010 EC_NO_SESSION)";
        }

        string nombre = NuloSiVacio(informe.ErrorInfobip) ?? NuloSiVacio(informe.EstadoInfobip) ?? "ERROR";
        string codigo = (informe.IDErrorInfobip ?? informe.IDEstadoInfobip)
            .ToString(CultureInfo.InvariantCulture);
        return $"Mensaje no entregado a {destinatario}: {nombre} ({codigo})";
    }

    private static void AgregarDato(
        List<DatoNotificacionAdministrador> datos,
        string clave,
        string? valor)
    {
        if (!string.IsNullOrWhiteSpace(valor))
        {
            datos.Add(new DatoNotificacionAdministrador(clave, valor));
        }
    }

    private static string? NuloSiVacio(string? valor)
    {
        return string.IsNullOrWhiteSpace(valor) ? null : valor;
    }
}

public sealed record ResultadoAplicacionInformeEntregaInfobip(
    string? EstadoEnvio,
    bool PasoANoEntregado);
