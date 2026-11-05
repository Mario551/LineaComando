using System.Text.Json;
using PER.Mensajeria.Aplicacion.Contexto;
using PER.Mensajeria.Entidad.DAO;
using PER.Mensajeria.Entidad.DTO;
using Xunit;
using static BuilderTest.Infraestructura.IntegracionCompletaMensajeriaLineaComandoEscenarioPrueba;

namespace BuilderTest.Infraestructura;

/// <summary>
/// Comprobaciones comunes del flujo completo de mensajeria con un modelo real.
/// Se valida el resultado (lo que queremos), no el camino exacto: el modelo decide
/// cuantos pasos da y el limite de iteraciones actua como tope de seguridad.
/// </summary>
internal static class ValidacionFlujoCompletoMensajeriaPrueba
{
    /// <summary>
    /// Tope de seguridad del contexto conversacional: el modelo decide cuantos pasos
    /// da; si los supera, el orquestador corta y la prueba falla.
    /// </summary>
    internal const int LimiteIteracionesPrueba = 8;

    private const string RolUsuario = "user";
    private const string RolAsistente = "assistant";
    private const string RolHerramienta = "tool";
    private const string TipoEntradaMensajeEntrada = "mensaje_entrada";
    private const string TipoEntradaRespuestaFinal = "respuesta_final";
    private const string PrefijoDecision = "decision_";
    private const string PrefijoResultado = "resultado_";
    private const string TipoResultadoComando = "resultado_comando";
    private const string TipoResultadoConsultaMensajesLineaAnterior = "resultado_consulta_mensajes_linea_anterior";
    private const string PrimerFiltro = "primer_filtro";
    private const string SegundoFiltro = "segundo_filtro";

    internal static void ValidarFlujoComun(
        DTORegistrarMensajeEntranteRespuesta respuestaEntrada,
        CicloAnteriorPrueba cicloAnterior,
        ResultadoFlujoCompletoPrueba resultado,
        ComunicacionMensajeriaIntegracionPrueba comunicacion,
        RegistroIntegracionMensajeriaPrueba registro,
        int limiteIteraciones,
        string? modeloEsperado,
        string adaptadorEsperado,
        Action<DAOInformacionTecnicaLlamadaIALineaConversacion> validarLlamada)
    {
        Assert.True(respuestaEntrada.Registrado);
        Assert.Equal(
            "procesado",
            resultado.Procesamiento.IDEstadoProcesamientoInternoMensaje);
        Assert.NotNull(resultado.Procesamiento.FechaProcesado);
        Assert.Null(resultado.Procesamiento.Error);
        Assert.Equal(2, resultado.MensajesEntrada.Count);
        Assert.Contains(
            resultado.MensajesEntrada,
            mensaje => mensaje.ID == cicloAnterior.IDMensaje);
        Assert.Contains(
            resultado.MensajesEntrada,
            mensaje => mensaje.ID != cicloAnterior.IDMensaje
                && mensaje.Contenido?.Contains(Pedido) == true);

        ValidarLlamadasAlModelo(
            resultado.InformacionTecnicaLlamadasIA,
            limiteIteraciones,
            modeloEsperado,
            adaptadorEsperado,
            validarLlamada);
        ValidarRespuestaEnviada(resultado, comunicacion);
        ValidarEjecucionesComando(resultado, registro);

        List<DAOMetadataEntradaContextoIA> entradas = resultado
            .MetadataEntradasContextoIA
            .OrderBy(entrada => entrada.Orden)
            .ToList();
        ValidarEntradasContexto(entradas);
        ValidarConsultaLineaAnterior(entradas, cicloAnterior);
        ValidarFiltros(registro);
    }

    private static void ValidarLlamadasAlModelo(
        List<DAOInformacionTecnicaLlamadaIALineaConversacion> llamadasRegistradas,
        int limiteIteraciones,
        string? modeloEsperado,
        string adaptadorEsperado,
        Action<DAOInformacionTecnicaLlamadaIALineaConversacion> validarLlamada)
    {
        List<DAOInformacionTecnicaLlamadaIALineaConversacion> llamadas = llamadasRegistradas
            .OrderBy(llamada => llamada.Iteracion)
            .ThenBy(llamada => llamada.ID)
            .ToList();

        Assert.InRange(llamadas.Count, 1, limiteIteraciones);
        Assert.All(
            llamadas,
            llamada =>
            {
                if (modeloEsperado is null)
                {
                    Assert.False(string.IsNullOrWhiteSpace(llamada.Modelo));
                }
                else
                {
                    Assert.Equal(modeloEsperado, llamada.Modelo);
                }

                Assert.Equal(adaptadorEsperado, llamada.Adaptador);
                validarLlamada(llamada);
            });

        // La ultima llamada es la respuesta final y ninguna anterior lo es: el flujo
        // no termino por el limite de iteraciones ni respondio antes de tiempo.
        Assert.Equal(
            nameof(AccionContextoTipo.Responder),
            llamadas[^1].AccionDecidida);
        Assert.DoesNotContain(
            llamadas.Take(llamadas.Count - 1),
            llamada => llamada.AccionDecidida
                == nameof(AccionContextoTipo.Responder));
    }

    private static void ValidarRespuestaEnviada(
        ResultadoFlujoCompletoPrueba resultado,
        ComunicacionMensajeriaIntegracionPrueba comunicacion)
    {
        DAOMensaje mensajeSalida = Assert.Single(resultado.MensajesSalida);
        DAOEnvioMensaje envio = Assert.Single(resultado.Envios);
        Assert.Equal("enviado", envio.IDEstadoEnvioMensaje);
        Assert.Contains(
            comunicacion.MensajesEnviados,
            mensaje => mensaje.IDEnvioMensaje == envio.ID);

        string contenido = mensajeSalida.Contenido ?? string.Empty;
        Assert.Contains(Pedido, contenido);
        Assert.Contains(
            EstadoPedido,
            contenido,
            StringComparison.OrdinalIgnoreCase);
        Assert.Contains(
            PreferenciaAnterior,
            contenido,
            StringComparison.OrdinalIgnoreCase);
    }

    private static void ValidarEjecucionesComando(
        ResultadoFlujoCompletoPrueba resultado,
        RegistroIntegracionMensajeriaPrueba registro)
    {
        Assert.NotEmpty(resultado.EjecucionesComandoContexto);
        Assert.All(
            resultado.EjecucionesComandoContexto,
            ejecucion =>
            {
                Assert.Equal(CodigoComando, ejecucion.CodigoComando);
                Assert.Equal(
                    "completada",
                    ejecucion.IDEstadoEjecucionComandoContexto);
                Assert.False(ejecucion.Activa);
                Assert.False(
                    string.IsNullOrWhiteSpace(
                        ejecucion.IdentificadorExterno));
                Assert.Contains(Pedido, ejecucion.ParametrosJson);
            });
        Assert.Contains(
            registro.ComandosEjecutados,
            comando => comando.Pedido == Pedido
                && comando.Estado == EstadoPedido);
        Assert.Contains("comando_ejecutado", registro.Operaciones);
    }

    private static void ValidarEntradasContexto(
        List<DAOMetadataEntradaContextoIA> entradas)
    {
        Assert.NotEmpty(entradas);
        Assert.Equal(RolUsuario, entradas[0].IDRolContextoIA);
        Assert.Equal(
            TipoEntradaMensajeEntrada,
            entradas[0].IDTipoEntradaContextoIA);

        DAOMetadataEntradaContextoIA ultima = entradas[^1];
        Assert.Equal(RolAsistente, ultima.IDRolContextoIA);
        Assert.Equal(TipoEntradaRespuestaFinal, ultima.IDTipoEntradaContextoIA);

        Assert.Equal(
            Enumerable.Range(1, entradas.Count),
            entradas.Select(entrada => entrada.Orden));

        Assert.All(
            entradas.Where(entrada => entrada.IDRolContextoIA == RolAsistente),
            entrada => Assert.NotNull(entrada.IDInformacionTecnicaLlamadaIA));
        Assert.All(
            entradas,
            entrada => Assert.NotEqual(default, entrada.FechaEntrada));

        // Entre el mensaje de entrada y la respuesta final, cada decision del
        // asistente va seguida de su resultado de herramienta con el mismo ToolCallID.
        List<DAOMetadataEntradaContextoIA> intermedias = entradas
            .Skip(1)
            .Take(entradas.Count - 2)
            .ToList();
        Assert.True(
            intermedias.Count % 2 == 0,
            $"Las entradas intermedias deben ser pares decision/resultado; hay {intermedias.Count}.");
        for (int indice = 0; indice < intermedias.Count; indice += 2)
        {
            DAOMetadataEntradaContextoIA decision = intermedias[indice];
            DAOMetadataEntradaContextoIA resultado = intermedias[indice + 1];

            Assert.Equal(RolAsistente, decision.IDRolContextoIA);
            Assert.StartsWith(PrefijoDecision, decision.IDTipoEntradaContextoIA);
            Assert.Equal(RolHerramienta, resultado.IDRolContextoIA);
            Assert.Equal(
                PrefijoResultado + decision.IDTipoEntradaContextoIA[PrefijoDecision.Length..],
                resultado.IDTipoEntradaContextoIA);
            Assert.False(string.IsNullOrWhiteSpace(decision.ToolCallID));
            Assert.Equal(decision.ToolCallID, resultado.ToolCallID);
        }

        Assert.Contains(
            entradas,
            entrada => entrada.IDTipoEntradaContextoIA == "decision_comando");
        int indiceResultadoComando = entradas.FindIndex(
            entrada => entrada.IDTipoEntradaContextoIA == TipoResultadoComando);
        Assert.True(
            indiceResultadoComando >= 0,
            "El comando de prueba debe haberse ejecutado al menos una vez.");
        Assert.True(
            indiceResultadoComando < entradas.Count - 1,
            "El comando de prueba debe haberse ejecutado antes de que el modelo respondiera.");
    }

    private static void ValidarConsultaLineaAnterior(
        List<DAOMetadataEntradaContextoIA> entradas,
        CicloAnteriorPrueba cicloAnterior)
    {
        List<DAOMetadataEntradaContextoIA> resultadosConsulta = entradas
            .Where(entrada => entrada.IDTipoEntradaContextoIA
                == TipoResultadoConsultaMensajesLineaAnterior)
            .ToList();
        Assert.NotEmpty(resultadosConsulta);

        bool algunaCargada = false;
        foreach (DAOMetadataEntradaContextoIA resultado in resultadosConsulta)
        {
            Assert.False(string.IsNullOrWhiteSpace(resultado.Contenido));
            using JsonDocument documento = JsonDocument.Parse(resultado.Contenido!);
            JsonElement raiz = documento.RootElement;
            if (raiz.GetProperty("estado").GetString() != "cargada")
            {
                continue;
            }

            algunaCargada = true;
            Assert.Equal(
                cicloAnterior.IDLineaConversacion,
                raiz.GetProperty("idLineaConversacion").GetInt64());
            Assert.Equal(
                cicloAnterior.IDProcesamientoInternoMensaje,
                raiz.GetProperty("idProcesamientoInternoMensaje").GetInt64());
            Assert.Equal(
                2,
                raiz.GetProperty("cantidadEntradas").GetInt32());
        }

        Assert.True(
            algunaCargada,
            "Alguna consulta de la linea anterior debe devolver estado cargada.");
    }

    private static void ValidarFiltros(RegistroIntegracionMensajeriaPrueba registro)
    {
        List<IGrouping<int, RegistroFiltroPrueba>> filtrosPorIteracion = registro
            .Filtros
            .GroupBy(filtro => filtro.Iteracion)
            .OrderBy(grupo => grupo.Key)
            .ToList();

        Assert.NotEmpty(filtrosPorIteracion);
        Assert.Equal(1, filtrosPorIteracion[0].Key);
        Assert.All(
            filtrosPorIteracion,
            grupo => Assert.Equal(
                [PrimerFiltro, SegundoFiltro],
                grupo.Select(filtro => filtro.Nombre).ToList()));
    }
}
