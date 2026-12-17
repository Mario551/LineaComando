namespace PER.Mensajeria.Entidad.Catalogos;

public static class TipoEntradaContextoIAConstante
{
    public const string MensajeEntrada = "mensaje_entrada";
    public const string DecisionComando = "decision_comando";
    public const string DecisionConsultaMensajesLineaAnterior = "decision_consulta_mensajes_linea_anterior";
    public const string DecisionVerArchivo = "decision_ver_archivo";
    public const string RespuestaFinal = "respuesta_final";
    public const string NoResponder = "no_responder";
    public const string ErrorIntencion = "error_intencion";
    public const string ResultadoComando = "resultado_comando";
    public const string ResultadoConsultaMensajesLineaAnterior = "resultado_consulta_mensajes_linea_anterior";
    public const string ResultadoVerArchivo = "resultado_ver_archivo";
    public const string ResultadoValidacionSalida = "resultado_validacion_salida";
    public const string LimiteVentana = "limite_ventana";

    public static IReadOnlyList<string> Todos { get; } =
    [
        MensajeEntrada,
        DecisionComando,
        DecisionConsultaMensajesLineaAnterior,
        DecisionVerArchivo,
        RespuestaFinal,
        NoResponder,
        ErrorIntencion,
        ResultadoComando,
        ResultadoConsultaMensajesLineaAnterior,
        ResultadoVerArchivo,
        ResultadoValidacionSalida,
        LimiteVentana
    ];
}
