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

        long idLineaActual = solicitud.Solicitud.IDLineaConversacion;
        bool hayContextoCompactable = solicitud.MetadataEntradasContextoIA.Any(entrada =>
            EsDeLineaActual(entrada, idLineaActual)
            && (!entrada.IDProcesamientoInternoMensaje.HasValue
                || !idsActuales.Contains(entrada.IDProcesamientoInternoMensaje.Value)));
        if (!hayContextoCompactable)
        {
            return false;
        }

        List<(MetadataEntradaContextoIA Entrada, int IndiceOriginal)> entradasLineaActual = [];
        List<(MetadataEntradaContextoIA Entrada, MetadataEntradaContextoIA? Ancla)> entradasPrestadas = [];
        MetadataEntradaContextoIA? ultimaAnclaLineaActual = null;
        for (int indice = 0; indice < solicitud.MetadataEntradasContextoIA.Count; indice++)
        {
            MetadataEntradaContextoIA entrada = solicitud.MetadataEntradasContextoIA[indice];
            if (EsDeLineaActual(entrada, idLineaActual))
            {
                entradasLineaActual.Add((entrada, indice));
                ultimaAnclaLineaActual = entrada;
            }
            else
            {
                entradasPrestadas.Add((entrada, ultimaAnclaLineaActual));
            }
        }

        entradasLineaActual = entradasLineaActual
            .OrderBy(item => item.Entrada.Orden)
            .ThenBy(item => item.Entrada.ID)
            .ThenBy(item => item.IndiceOriginal)
            .ToList();

        Dictionary<MetadataEntradaContextoIA, int> posicionOrdenadaPorEntrada =
            new(ReferenceEqualityComparer.Instance);
        for (int indice = 0; indice < entradasLineaActual.Count; indice++)
        {
            posicionOrdenadaPorEntrada[entradasLineaActual[indice].Entrada] = indice;
        }

        int indiceUltimaMedicion = -1;
        long tokensBase = 0;
        for (int indice = entradasLineaActual.Count - 1; indice >= 0; indice--)
        {
            MetadataEntradaContextoIA entrada = entradasLineaActual[indice].Entrada;
            InformacionTecnicaLlamadaIAContexto? informacion = entrada.InformacionTecnicaLlamadaIA;
            if (informacion is null)
            {
                continue;
            }

            if (solicitud.CompactacionContextoInicial is not null
                && solicitud.CompactacionContextoInicial.FechaCreacion != default)
            {
                DateTime fechaReferencia = entrada.FechaCreacion != default
                    ? entrada.FechaCreacion
                    : entrada.FechaEntrada;
                if (fechaReferencia != default
                    && fechaReferencia < solicitud.CompactacionContextoInicial.FechaCreacion)
                {
                    continue;
                }
            }

            long tokensBaseMedidos = informacion.TotalTokens is > 0
                ? informacion.TotalTokens.Value
                : (informacion.PromptTokens is > 0 ? informacion.PromptTokens.Value : 0L);
            if (string.Equals(informacion.Adaptador, "OpenCodeAgenteAdaptador", StringComparison.Ordinal)
                && informacion.CachedTokens is > 0)
            {
                tokensBaseMedidos += informacion.CachedTokens.Value;
            }

            if (tokensBaseMedidos > 0)
            {
                indiceUltimaMedicion = indice;
                tokensBase = tokensBaseMedidos;
                break;
            }
        }

        long caracteresNuevos = 0;
        for (int indice = indiceUltimaMedicion + 1; indice < entradasLineaActual.Count; indice++)
        {
            caracteresNuevos += entradasLineaActual[indice].Entrada.Contenido?.Length ?? 0;
        }

        foreach ((MetadataEntradaContextoIA entrada, MetadataEntradaContextoIA? ancla) in entradasPrestadas)
        {
            bool ocurrioDespues = indiceUltimaMedicion < 0
                || ancla is null
                || posicionOrdenadaPorEntrada[ancla] > indiceUltimaMedicion;
            if (ocurrioDespues)
            {
                caracteresNuevos += entrada.Contenido?.Length ?? 0;
            }
        }

        long estimacion = tokensBase + (caracteresNuevos / CaracteresPorTokenConservador);
        tokensEstimados = (int)Math.Min(int.MaxValue, estimacion);
        return tokensEstimados >= umbralTokens.Value;
    }

    private static bool EsDeLineaActual(
        MetadataEntradaContextoIA entrada,
        long idLineaActual)
    {
        return idLineaActual <= 0
            || entrada.IDLineaConversacion <= 0
            || entrada.IDLineaConversacion == idLineaActual;
    }
}
