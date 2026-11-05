namespace PER.Mensajeria.Aplicacion.Contexto.IntencionOpenRouter;

public class ConfiguracionMiniMaxOpenRouter : ConfiguracionModeloOpenRouter
{
    public ConfiguracionMiniMaxOpenRouter(string promptAgente)
        : base(promptAgente, "minimax/minimax-m3", "minimax", 1_000_000)
    {
        // OpenRouter declara texto, imagen y video como entrada de MiniMax M3.
        Capacidades.Imagen = true;
        Capacidades.Video = true;
    }
}
