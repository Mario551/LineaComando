namespace PER.Mensajeria.Aplicacion.Contexto.IntencionOpenRouter;

public class ConfiguracionMiMoOpenRouter : ConfiguracionModeloOpenRouter
{
    public ConfiguracionMiMoOpenRouter(string promptAgente)
        : base(promptAgente, "xiaomi/mimo-v2.6-flash", "xiaomi", 1_048_576)
    {
        // OpenRouter declara texto, imagen, audio y video como entrada de
        // MiMo V2.6 Flash; no admite documentos.
        Capacidades.Imagen = true;
        Capacidades.Audio = true;
        Capacidades.Video = true;

        // Con response_format=json_object el proveedor Xiaomi devuelve la tool
        // como JSON dentro de content y no como tool_calls nativas, por lo que
        // las solicitudes con tools no fijan el formato de respuesta.
        EnviarFormatoRespuestaJsonConHerramientas = false;
    }
}
