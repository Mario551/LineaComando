namespace PER.Mensajeria.Aplicacion.Contexto;

public static class CalculadorUmbralVentanaContexto
{
    public const double PorcentajeAutomaticoPorDefecto = 0.80;
    private const int CaracteresPorTokenConservador = 4;

    public static int CalcularUmbralPorDefecto(int limiteVentanaTokens)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(limiteVentanaTokens);
        return Math.Max(1, (int)(limiteVentanaTokens * PorcentajeAutomaticoPorDefecto));
    }

    public static bool DebeCompactarAntesDeDecidir(
        SolicitudIntencionContexto solicitud,
        int? umbralTokens,
        out int tokensEstimados)
    {
        ArgumentNullException.ThrowIfNull(solicitud);
        tokensEstimados = 0;
        if (!umbralTokens.HasValue || umbralTokens.Value <= 0)
        {
            return false;
        }

        HashSet<long> idsActuales = [];
        if (solicitud.Solicitud.IDProcesamientoInternoMensaje > 0)
        {
            idsActuales.Add(solicitud.Solicitud.IDProcesamientoInternoMensaje);
        }

        foreach (long id in solicitud.Solicitud.IDsProcesamientosInternosMensaje)
        {
            idsActuales.Add(id);
        }

        bool hayContextoCompactable = solicitud.CompactacionContextoInicial is not null
            || solicitud.MetadataEntradasContextoIA.Any(e =>
                !e.IDProcesamientoInternoMensaje.HasValue
                || !idsActuales.Contains(e.IDProcesamientoInternoMensaje.Value));
        if (!hayContextoCompactable)
        {
            return false;
        }

        IReadOnlyList<MetadataEntradaContextoIA> entradas = solicitud.MetadataEntradasContextoIA;
        int indiceUltimaMedicion = -1;
        long tokensBase = 0;
        for (int indice = entradas.Count - 1; indice >= 0; indice--)
        {
            InformacionTecnicaLlamadaIAContexto? informacion = entradas[indice].InformacionTecnicaLlamadaIA;
            if (informacion is null)
            {
                continue;
            }

            int? tokensMedidos = informacion.TotalTokens ?? informacion.PromptTokens;
            if (tokensMedidos is > 0)
            {
                indiceUltimaMedicion = indice;
                tokensBase = tokensMedidos.Value;
                break;
            }
        }

        long caracteresNuevos = 0;
        for (int indice = indiceUltimaMedicion + 1; indice < entradas.Count; indice++)
        {
            caracteresNuevos += entradas[indice].Contenido?.Length ?? 0;
        }

        long estimacion = tokensBase + (caracteresNuevos / CaracteresPorTokenConservador);
        tokensEstimados = (int)Math.Min(int.MaxValue, estimacion);
        return tokensEstimados >= umbralTokens.Value;
    }
}
