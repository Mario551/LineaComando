namespace PER.Mensajeria.Entidad.Catalogos;

public static class RolContextoIAConstante
{
    public const string Sistema = "system";
    public const string Usuario = "user";
    public const string Asistente = "assistant";
    public const string Herramienta = "tool";

    public static IReadOnlyList<string> Todos { get; } = [Sistema, Usuario, Asistente, Herramienta];
}
