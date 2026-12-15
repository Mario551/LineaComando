namespace PER.Mensajeria.Aplicacion.Contexto;

public static class CalculadorUmbralVentanaContexto
{
    public const double PorcentajeAutomaticoPorDefecto = 0.80;

    public static bool DebeCompactarAntesDeDecidir(
        SolicitudIntencionContexto solicitud,
        int? umbralTokens,
        out int tokensEstimados)
    {
        tokensEstimados = 0;
        return false;
    }
}
