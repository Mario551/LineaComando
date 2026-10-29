namespace PER.Mensajeria.Datos.Migraciones;

/// <summary>
/// Listas de tablas que crean los inicializadores actuales. Se copian aqui para que
/// sigan disponibles cuando esos inicializadores desaparezcan y para que el repositorio
/// de historial pueda detectar una base creada antes de las migraciones.
/// </summary>
public static class TablasEsperadasMensajeria
{
    public static readonly IReadOnlyList<string> Nucleo =
    [
        "per_canales_comunicacion",
        "per_tipos_participante_conversacion",
        "per_tipos_mensaje",
        "per_direcciones_mensaje",
        "per_tipos_contenido_archivo",
        "per_tipos_procesamiento_interno_mensaje",
        "per_estados_procesamiento_interno_mensaje",
        "per_estados_envio_mensaje",
        "per_roles_contexto_ia",
        "per_tipos_entrada_contexto_ia",
        "per_estados_ejecucion_comando_contexto",
        "per_cuentas_canal",
        "per_participantes_conversacion",
        "per_conversaciones",
        "per_conversaciones_participantes",
        "per_lineas_conversacion",
        "per_mensajes",
        "per_archivos_mensaje",
        "per_procesamientos_internos_mensaje",
        "per_informacion_tecnica_llamadas_ia_linea_conversacion",
        "per_metadata_entradas_contexto_ia",
        "per_ejecuciones_comando_contexto",
        "per_compactaciones_contexto_conversacion",
        "per_envios_mensaje"
    ];

    public static readonly IReadOnlyList<string> Infobip =
    [
        "per_webhook_receipts_infobip",
        "per_inbound_messages_infobip",
        "per_message_types_infobip",
        "per_message_contexts_infobip",
        "per_message_referrals_infobip",
        "per_text_messages_infobip",
        "per_location_messages_infobip",
        "per_image_messages_infobip",
        "per_document_messages_infobip",
        "per_audio_messages_infobip",
        "per_video_messages_infobip",
        "per_voice_messages_infobip",
        "per_contact_messages_infobip",
        "per_infected_content_messages_infobip",
        "per_button_messages_infobip",
        "per_sticker_messages_infobip",
        "per_interactive_button_reply_messages_infobip",
        "per_interactive_list_reply_messages_infobip",
        "per_flow_reply_messages_infobip",
        "per_payment_confirmation_messages_infobip",
        "per_call_permission_reply_messages_infobip",
        "per_in_thread_authentication_reply_messages_infobip",
        "per_order_messages_infobip",
        "per_reaction_messages_infobip",
        "per_unsupported_messages_infobip",
        "per_shared_contacts_infobip",
        "per_contact_addresses_infobip",
        "per_contact_emails_infobip",
        "per_contact_phones_infobip",
        "per_contact_urls_infobip",
        "per_order_product_items_infobip",
        "per_flow_response_nodes_infobip",
        "per_estados_procesamiento_mensaje_entrante_infobip",
        "per_procesamientos_mensaje_entrante_infobip",
        "per_estados_intento_envio_mensaje_infobip",
        "per_intentos_envio_mensaje_infobip"
    ];

    public static IReadOnlyList<string> Obtener(ComponenteMigracion componente)
    {
        return componente == ComponenteMigracion.Infobip ? Infobip : Nucleo;
    }
}
