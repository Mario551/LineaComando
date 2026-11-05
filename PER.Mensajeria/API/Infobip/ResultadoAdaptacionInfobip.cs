using System.Text.Json;
using PER.Mensajeria.Entidad.Infobip.DTO;

namespace PER.Mensajeria.API.Infobip;

internal static class ResultadoAdaptacionInfobip
{
    public static DTOResultadoAdaptacionEnvioInfobip Exito<T>(
        string endpoint,
        T cuerpo)
    {
        return new DTOResultadoAdaptacionEnvioInfobip
        {
            Exitosa = true,
            Solicitud = new DTOInfobipSolicitudEnvio
            {
                Endpoint = endpoint,
                CuerpoJson = JsonSerializer.Serialize(cuerpo, InfobipSerializacion.Opciones)
            }
        };
    }

    public static DTOResultadoAdaptacionEnvioInfobip Fallo(string error)
    {
        return new DTOResultadoAdaptacionEnvioInfobip
        {
            Exitosa = false,
            Error = error
        };
    }
}
