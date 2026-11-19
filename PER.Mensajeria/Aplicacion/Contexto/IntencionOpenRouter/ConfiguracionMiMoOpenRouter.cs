namespace PER.Mensajeria.Aplicacion.Contexto.IntencionOpenRouter;

public class ConfiguracionMiMoOpenRouter : ConfiguracionModeloOpenRouter
{
    public ConfiguracionMiMoOpenRouter(string promptAgente)
        : base(promptAgente, "xiaomi/mimo-v2.6-flash", "xiaomi", 1_048_576)
    {
        // OpenRouter declara texto, imagen, audio y video para MiMo V2.6 Flash; no documentos.
        Capacidades.Imagen = true;
        Capacidades.Audio = true;
        Capacidades.Video = true;

        // Con response_format=json_object Xiaomi devuelve la tool en content y no como tool_calls.
        EnviarFormatoRespuestaJsonConHerramientas = false;
    }
}
