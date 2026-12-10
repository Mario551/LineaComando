namespace PER.Mensajeria.API.Infobip;

public class ConfiguracionClienteInfobip
{
    public ConfiguracionClienteInfobip(Uri servidor, string apiKey)
    {
        Servidor = servidor;
        ApiKey = apiKey;
    }

    public Uri Servidor { get; }
    public string ApiKey { get; }
    public TimeSpan Timeout { get; set; } = TimeSpan.FromSeconds(30);

    public void Validar()
    {
        Validar(Environment.GetEnvironmentVariable);
    }

    public void Validar(Func<string, string?> obtenerVariableEntorno)
    {
        ArgumentNullException.ThrowIfNull(obtenerVariableEntorno);

        if (Servidor is null || !Servidor.IsAbsoluteUri)
        {
            throw new ArgumentException(
                "El servidor Infobip debe ser una URI HTTPS absoluta.",
                nameof(Servidor));
        }

        if (Servidor.Scheme == Uri.UriSchemeHttp)
        {
            string? entorno = obtenerVariableEntorno("ASPNETCORE_ENVIRONMENT");
            if (string.IsNullOrWhiteSpace(entorno))
            {
                entorno = obtenerVariableEntorno("DOTNET_ENVIRONMENT");
            }

            if (!string.Equals(entorno, "Development", StringComparison.OrdinalIgnoreCase))
            {
                throw new ArgumentException(
                    "El servidor Infobip debe usar HTTPS fuera del entorno Development.",
                    nameof(Servidor));
            }
        }
        else if (Servidor.Scheme != Uri.UriSchemeHttps)
        {
            throw new ArgumentException(
                "El servidor Infobip debe ser una URI HTTPS absoluta.",
                nameof(Servidor));
        }

        ArgumentException.ThrowIfNullOrWhiteSpace(ApiKey);

        if (Timeout <= TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(
                nameof(Timeout),
                "El timeout de Infobip debe ser mayor que cero.");
        }
    }
}
