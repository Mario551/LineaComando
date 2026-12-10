using System.Text;

namespace PER.Comandos.LineaComandos.Cola.Resultados
{
    public sealed class AlmacenamientoPayloadResultadoComando : IAlmacenamientoPayloadResultadoComando
    {
        private readonly OpcionesResultadosComandos _opciones;

        public AlmacenamientoPayloadResultadoComando(OpcionesResultadosComandos opciones)
        {
            _opciones = opciones ?? throw new ArgumentNullException(nameof(opciones));
        }

        public async Task<PayloadResultadoComando?> GuardarAsync(
            long comandoId,
            PayloadResultadoComando payload,
            CancellationToken token = default)
        {
            if (payload is null)
                throw new ArgumentNullException(nameof(payload));

            if (payload.Contenido is null)
                return null;

            int tamanoBytes = Encoding.UTF8.GetByteCount(payload.Contenido);
            if (tamanoBytes <= OpcionesResultadosComandos.TamanoMaximoPayloadBytes)
            {
                return new PayloadResultadoComando
                {
                    Tipo = payload.Tipo,
                    Version = payload.Version,
                    Formato = payload.Formato,
                    Contenido = payload.Contenido
                };
            }

            string rutaBase = ObtenerRutaBase();
            string rutaRelativa = CrearRutaRelativa(comandoId, payload);
            string rutaCompleta = CrearRutaCompleta(rutaBase, rutaRelativa);
            string? directorio = Path.GetDirectoryName(rutaCompleta);

            if (!string.IsNullOrWhiteSpace(directorio))
                Directory.CreateDirectory(directorio);

            await File.WriteAllTextAsync(rutaCompleta, payload.Contenido, Encoding.UTF8, token);

            return new PayloadResultadoComando
            {
                Tipo = payload.Tipo,
                Version = payload.Version,
                Formato = payload.Formato,
                RutaPayload = rutaRelativa
            };
        }

        private static string CrearRutaRelativa(long comandoId, PayloadResultadoComando payload)
        {
            string tipo = ValidarYSanitizarSegmento(payload.Tipo);
            string version = $"v{payload.Version}";
            string archivo = $"{comandoId}.{Guid.NewGuid():N}.payload";

            return $"{tipo}/{version}/{archivo}";
        }

        private static string ValidarYSanitizarSegmento(string? valor)
        {
            if (string.IsNullOrWhiteSpace(valor))
                return "resultado";

            string recortado = valor.Trim();

            if (recortado is "." or ".."
                || recortado.Contains("..", StringComparison.Ordinal)
                || recortado.Contains('/', StringComparison.Ordinal)
                || recortado.Contains('\\', StringComparison.Ordinal)
                || recortado.StartsWith('.')
                || recortado.EndsWith('.'))
            {
                throw new InvalidOperationException(
                    "El tipo del payload de resultado contiene caracteres o segmentos de ruta no permitidos.");
            }

            char[] caracteres = recortado
                .Select(c => char.IsLetterOrDigit(c) || c == '_' || c == '-' || c == '.' ? c : '_')
                .ToArray();

            string segmento = new string(caracteres);

            return string.IsNullOrWhiteSpace(segmento) ? "resultado" : segmento;
        }

        public async Task<string?> LeerContenidoAsync(
            PayloadResultadoComando payload,
            CancellationToken token = default)
        {
            if (payload is null)
                throw new ArgumentNullException(nameof(payload));

            if (payload.Contenido is not null)
                return payload.Contenido;

            if (string.IsNullOrWhiteSpace(payload.RutaPayload))
                return null;

            string rutaCompleta = CrearRutaCompleta(ObtenerRutaBase(), payload.RutaPayload);

            return await File.ReadAllTextAsync(rutaCompleta, Encoding.UTF8, token);
        }

        private string ObtenerRutaBase()
        {
            if (string.IsNullOrWhiteSpace(_opciones.RutaBase))
                throw new InvalidOperationException("Debe configurar la ruta base de resultados de comandos para payloads mayores a 256KB.");

            return Path.GetFullPath(_opciones.RutaBase);
        }

        private static string CrearRutaCompleta(string rutaBase, string rutaRelativa)
        {
            if (string.IsNullOrWhiteSpace(rutaRelativa))
                throw new InvalidOperationException("La ruta del payload de resultado no puede estar vacía.");

            string relativaNormalizada = rutaRelativa
                .Replace('\\', Path.DirectorySeparatorChar)
                .Replace('/', Path.DirectorySeparatorChar);

            if (Path.IsPathRooted(relativaNormalizada))
                throw new InvalidOperationException(
                    "La ruta del payload de resultado debe ser relativa a la ruta base configurada.");

            string rutaBaseCanonica = Path.GetFullPath(rutaBase);
            string prefijoBase = rutaBaseCanonica.EndsWith(Path.DirectorySeparatorChar)
                ? rutaBaseCanonica
                : rutaBaseCanonica + Path.DirectorySeparatorChar;

            string rutaCompleta = Path.GetFullPath(Path.Combine(rutaBaseCanonica, relativaNormalizada));
            StringComparison comparacion = OperatingSystem.IsWindows()
                ? StringComparison.OrdinalIgnoreCase
                : StringComparison.Ordinal;

            if (!rutaCompleta.StartsWith(prefijoBase, comparacion))
                throw new InvalidOperationException(
                    "La ruta del payload de resultado queda fuera de la ruta base configurada.");

            return rutaCompleta;
        }
    }
}
