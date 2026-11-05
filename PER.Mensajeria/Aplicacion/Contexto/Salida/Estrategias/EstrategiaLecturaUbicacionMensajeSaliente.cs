using System.Text.Json;
using PER.Mensajeria.Aplicacion.Contexto;
using PER.Mensajeria.Core.Constante;

namespace PER.Mensajeria.Aplicacion.Contexto.Salida.Estrategias;

/// <summary>
/// Protocolo de las ubicaciones. Acepta el formato nuevo
/// (<c>latitud</c>/<c>longitud</c>/<c>nombre</c>/<c>direccion</c>) y el actual
/// (<c>contenido</c> con un JSON <c>latitude</c>/<c>longitude</c>/<c>name</c>/<c>address</c>).
/// Siempre guarda en <see cref="MensajeSalienteContexto.Contenido"/> el JSON que
/// espera el adaptador de Infobip.
/// </summary>
public sealed class EstrategiaLecturaUbicacionMensajeSaliente :
    IEstrategiaLecturaMensajeSaliente
{
    private const double LatitudMinima = -90;
    private const double LatitudMaxima = 90;
    private const double LongitudMinima = -180;
    private const double LongitudMaxima = 180;

    public string TipoMensaje => TipoMensajeConstante.Ubicacion;

    public string DescripcionProtocolo =>
        "{\"tipoMensaje\":\"ubicacion\",\"latitud\":4.71,"
        + "\"longitud\":-74.07,\"nombre\":\"Oficina\",\"direccion\":\"Calle 1\"}. "
        + "'latitud' debe estar entre -90 y 90 y 'longitud' entre -180 y 180. "
        + "'nombre' y 'direccion' son opcionales.";

    public ResultadoLecturaMensajeSaliente Leer(JsonElement mensaje)
    {
        List<string> errores = [];
        double latitud = 0;
        double longitud = 0;
        string? nombre;
        string? direccion;

        bool formatoNuevo =
            mensaje.ValueKind == JsonValueKind.Object
            && (mensaje.TryGetProperty("latitud", out _)
                || mensaje.TryGetProperty("longitud", out _));

        if (formatoNuevo)
        {
            nombre = JsonMensajeSaliente.LeerTexto(mensaje, "nombre");
            direccion = JsonMensajeSaliente.LeerTexto(mensaje, "direccion");

            if (JsonMensajeSaliente.TryLeerNumero(mensaje, "latitud", out double valorLatitud))
            {
                latitud = valorLatitud;
            }
            else
            {
                errores.Add("El campo 'latitud' es obligatorio y debe ser un numero.");
            }

            if (JsonMensajeSaliente.TryLeerNumero(mensaje, "longitud", out double valorLongitud))
            {
                longitud = valorLongitud;
            }
            else
            {
                errores.Add("El campo 'longitud' es obligatorio y debe ser un numero.");
            }
        }
        else if (!LeerFormatoActual(mensaje, out latitud, out longitud, out nombre, out direccion, errores))
        {
            return ResultadoLecturaMensajeSaliente.Invalido(errores);
        }

        if (latitud is < LatitudMinima or > LatitudMaxima)
        {
            errores.Add(
                $"La latitud debe estar entre {LatitudMinima} y {LatitudMaxima}.");
        }

        if (longitud is < LongitudMinima or > LongitudMaxima)
        {
            errores.Add(
                $"La longitud debe estar entre {LongitudMinima} y {LongitudMaxima}.");
        }

        if (errores.Count > 0)
        {
            return ResultadoLecturaMensajeSaliente.Invalido(errores);
        }

        string contenido = JsonSerializer.Serialize(new
        {
            latitude = latitud,
            longitude = longitud,
            name = nombre,
            address = direccion
        });

        return ResultadoLecturaMensajeSaliente.Valido(new MensajeSalienteContexto
        {
            TipoMensaje = TipoMensaje,
            Contenido = contenido,
            FechaMensaje = DateTime.Now
        });
    }

    private static bool LeerFormatoActual(
        JsonElement mensaje,
        out double latitud,
        out double longitud,
        out string? nombre,
        out string? direccion,
        List<string> errores)
    {
        latitud = 0;
        longitud = 0;
        nombre = null;
        direccion = null;

        string? contenido = JsonMensajeSaliente.LeerTexto(mensaje, "contenido");
        if (string.IsNullOrWhiteSpace(contenido))
        {
            errores.Add(
                "El campo 'latitud' es obligatorio y debe ser un numero; "
                + "tambien se acepta 'contenido' con el JSON de la ubicacion.");
            return false;
        }

        JsonElement ubicacion;
        try
        {
            using JsonDocument documento = JsonDocument.Parse(contenido);
            ubicacion = documento.RootElement.Clone();
        }
        catch (JsonException)
        {
            errores.Add("El campo 'contenido' de la ubicacion no es JSON valido.");
            return false;
        }

        if (ubicacion.ValueKind != JsonValueKind.Object)
        {
            errores.Add("El campo 'contenido' de la ubicacion debe ser un objeto JSON.");
            return false;
        }

        const StringComparison comparacion = StringComparison.OrdinalIgnoreCase;
        nombre = JsonMensajeSaliente.LeerTextoDeObjeto(
            ubicacion,
            "name",
            comparacion);
        direccion = JsonMensajeSaliente.LeerTextoDeObjeto(
            ubicacion,
            "address",
            comparacion);

        if (JsonMensajeSaliente.TryLeerNumeroDeObjeto(
            ubicacion,
            "latitude",
            comparacion,
            out double valorLatitud))
        {
            latitud = valorLatitud;
        }
        else
        {
            errores.Add("El campo 'latitude' de la ubicacion es obligatorio y debe ser un numero.");
        }

        if (JsonMensajeSaliente.TryLeerNumeroDeObjeto(
            ubicacion,
            "longitude",
            comparacion,
            out double valorLongitud))
        {
            longitud = valorLongitud;
        }
        else
        {
            errores.Add("El campo 'longitude' de la ubicacion es obligatorio y debe ser un numero.");
        }

        return errores.Count == 0;
    }
}
