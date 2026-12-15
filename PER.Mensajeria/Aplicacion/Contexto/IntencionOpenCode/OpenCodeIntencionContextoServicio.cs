using System.Text.Json;
using Microsoft.Extensions.Logging;
using PER.Mensajeria.Entidad.DTO.IntencionOpenCode;

namespace PER.Mensajeria.Aplicacion.Contexto.IntencionOpenCode;

public sealed class OpenCodeIntencionContextoServicio
    : IIntencionContextoConversacionServicio
{
    private const int MaximoLlamadasCompactacion = 32;
    private static readonly TimeSpan TiempoLimpiezaSesion =
        TimeSpan.FromSeconds(10);
    private static readonly TimeSpan TiempoAutodescubrimiento =
        TimeSpan.FromSeconds(10);

    private readonly IOpenCodeCliente cliente;
    private readonly IOpenCodeAgenteAdaptador adaptador;
    private readonly ILogger<OpenCodeIntencionContextoServicio> logger;
    private readonly ConfiguracionIntencionOpenCode? configuracion;
    private readonly ICacheVentanaAgenteOpenCode? cacheVentana;

    public OpenCodeIntencionContextoServicio(
        IOpenCodeCliente cliente,
        IOpenCodeAgenteAdaptador adaptador,
        ILogger<OpenCodeIntencionContextoServicio> logger,
        ConfiguracionIntencionOpenCode? configuracion = null,
        ICacheVentanaAgenteOpenCode? cacheVentana = null)
    {
        configuracion?.ValidarLimitesVentana();
        this.cliente = cliente;
        this.adaptador = adaptador;
        this.logger = logger;
        this.configuracion = configuracion;
        this.cacheVentana = cacheVentana;
    }

    public async Task<ResultadoIntencionContexto> DecidirAsync(
        SolicitudIntencionContexto solicitud,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(solicitud);

        try
        {
            int? umbralTokens =
                await ResolverUmbralCompactacionTokensAsync(
                    cancellationToken);
            if (CalculadorUmbralVentanaContexto.DebeCompactarAntesDeDecidir(
                solicitud,
                umbralTokens,
                out int tokensEstimados))
            {
                string motivo =
                    $"El contexto estimado ({tokensEstimados} tokens) alcanzo el umbral preventivo ({umbralTokens} tokens).";
                InformacionTecnicaLlamadaIAContexto informacionTecnica =
                    adaptador.CrearInformacionTecnicaError(
                        solicitud.Iteracion,
                        "LimiteVentana",
                        motivo);
                informacionTecnica.Error = null;
                string contenido = JsonSerializer.Serialize(
                    new
                    {
                        accion = "limite_ventana",
                        motivo,
                        tokensEstimados,
                        umbralTokens
                    });
                informacionTecnica.Content = contenido;
                return ResultadoIntencionContexto.LimiteVentanaAlcanzado(
                    informacionTecnica,
                    contenido,
                    DeteccionLimiteVentanaContextoTipo.Estimado);
            }

            ResultadoOpenCodeCliente<DTOOpenCodeRespuestaMensaje> resultado =
                await EjecutarEnSesionAsync(
                    $"PER.Mensajeria decision {solicitud.Solicitud.IDProcesamientoInternoMensaje} iteracion {solicitud.Iteracion}",
                    adaptador.CrearSolicitudDecision(solicitud),
                    cancellationToken);

            return adaptador.InterpretarDecision(
                solicitud,
                resultado);
        }
        catch (OperationCanceledException)
            when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception excepcion)
        {
            logger.LogError(
                excepcion,
                "Fallo la decision OpenCode. Iteracion={Iteracion}",
                solicitud.Iteracion);
            InformacionTecnicaLlamadaIAContexto informacionTecnica =
                adaptador.CrearInformacionTecnicaError(
                    solicitud.Iteracion,
                    "Error",
                    excepcion.Message);
            string contenido = JsonSerializer.Serialize(
                new
                {
                    accion = "error",
                    error = excepcion.Message
                });
            return ResultadoIntencionContexto.ConError(
                informacionTecnica,
                contenido,
                excepcion.Message);
        }
    }

    private async Task<int?> ResolverUmbralCompactacionTokensAsync(
        CancellationToken cancellationToken)
    {
        ConfiguracionIntencionOpenCode? configuracionActual = configuracion;
        if (configuracionActual is null)
        {
            return null;
        }

        if (configuracionActual.LimiteTokensCompactacion.HasValue)
        {
            return configuracionActual.LimiteTokensCompactacion.Value;
        }

        if (configuracionActual.LimiteVentanaTokens.HasValue)
        {
            return CalculadorUmbralVentanaContexto.CalcularUmbralPorDefecto(
                configuracionActual.LimiteVentanaTokens.Value);
        }

        if (cacheVentana is null)
        {
            return null;
        }

        string servidorClave = configuracionActual.Servidor?.GetComponents(
            UriComponents.SchemeAndServer | UriComponents.Path,
            UriFormat.Unescaped).TrimEnd('/') ?? string.Empty;
        string claveCache =
            $"{servidorClave}|{configuracionActual.NombreAgente.Trim()}";
        int? limite = await cacheVentana.ObtenerLimiteVentanaTokensAsync(
            claveCache,
            DescubrirLimiteVentanaAgenteAsync,
            cancellationToken);
        if (limite is > 0)
        {
            return CalculadorUmbralVentanaContexto.CalcularUmbralPorDefecto(
                limite.Value);
        }

        return null;
    }

    private async Task<int?> DescubrirLimiteVentanaAgenteAsync(
        CancellationToken cancellationToken)
    {
        if (configuracion is null)
        {
            return null;
        }

        ConfiguracionIntencionOpenCode configuracionActual = configuracion;
        try
        {
            using CancellationTokenSource cancelacionDescubrimiento =
                CancellationTokenSource.CreateLinkedTokenSource(
                    cancellationToken);
            cancelacionDescubrimiento.CancelAfter(TiempoAutodescubrimiento);
            CancellationToken tokenDescubrimiento =
                cancelacionDescubrimiento.Token;

            ResultadoOpenCodeCliente<List<DTOOpenCodeAgenteInfo>>
                resultadoAgentes =
                    await cliente.ObtenerAgentesAsync(tokenDescubrimiento);
            if (!resultadoAgentes.Exitoso
                || resultadoAgentes.Respuesta is null)
            {
                logger.LogWarning(
                    "No se pudo autodescubrir la ventana del agente OpenCode {Agente}: fallo al consultar agentes. Error={Error}",
                    configuracionActual.NombreAgente,
                    resultadoAgentes.Error);
                return null;
            }

            ResultadoOpenCodeCliente<DTOOpenCodeProveedoresInfo>
                resultadoProveedores =
                    await cliente.ObtenerProveedoresAsync(
                        tokenDescubrimiento);
            if (!resultadoProveedores.Exitoso
                || resultadoProveedores.Respuesta is null)
            {
                logger.LogWarning(
                    "No se pudo autodescubrir la ventana del agente OpenCode {Agente}: fallo al consultar proveedores. Error={Error}",
                    configuracionActual.NombreAgente,
                    resultadoProveedores.Error);
                return null;
            }

            DTOOpenCodeAgenteInfo? agente =
                resultadoAgentes.Respuesta.FirstOrDefault(elemento =>
                    string.Equals(
                        elemento.Nombre?.Trim(),
                        configuracionActual.NombreAgente.Trim(),
                        StringComparison.OrdinalIgnoreCase));
            if (agente?.Modelo is null
                || string.IsNullOrWhiteSpace(
                    agente.Modelo.ProveedorID))
            {
                logger.LogWarning(
                    "No se pudo autodescubrir la ventana del agente OpenCode {Agente}: el agente o su proveedor no estan configurados.",
                    configuracionActual.NombreAgente);
                return null;
            }

            string proveedorID = agente.Modelo.ProveedorID;
            string modeloID = agente.Modelo.ModeloID;
            DTOOpenCodeProveedoresInfo proveedores =
                resultadoProveedores.Respuesta;
            if (string.IsNullOrWhiteSpace(modeloID))
            {
                if (proveedores.Predeterminados is null)
                {
                    logger.LogWarning(
                        "No se pudo autodescubrir la ventana del agente OpenCode {Agente}: la respuesta de proveedores contiene predeterminados nulos.",
                        configuracionActual.NombreAgente);
                    return null;
                }

                if (proveedores.Predeterminados.TryGetValue(
                    proveedorID,
                    out string? predeterminado))
                {
                    modeloID = predeterminado ?? string.Empty;
                }
                else
                {
                    KeyValuePair<string, string> coincidencia =
                        proveedores.Predeterminados.FirstOrDefault(
                            par => string.Equals(
                                par.Key,
                                proveedorID,
                                StringComparison.OrdinalIgnoreCase));
                    if (!string.IsNullOrWhiteSpace(coincidencia.Key))
                    {
                        modeloID = coincidencia.Value;
                    }
                }
            }

            if (string.IsNullOrWhiteSpace(modeloID))
            {
                logger.LogWarning(
                    "No se pudo autodescubrir la ventana del agente OpenCode {Agente}: no se pudo resolver el modelo del proveedor {Proveedor}.",
                    configuracionActual.NombreAgente,
                    proveedorID);
                return null;
            }

            if (proveedores.Todos is null)
            {
                logger.LogWarning(
                    "No se pudo autodescubrir la ventana del agente OpenCode {Agente}: la respuesta de proveedores contiene la lista de proveedores nula.",
                    configuracionActual.NombreAgente);
                return null;
            }

            DTOOpenCodeProveedorInfo? proveedor =
                proveedores.Todos.FirstOrDefault(elemento =>
                    string.Equals(
                        elemento.ID,
                        proveedorID,
                        StringComparison.OrdinalIgnoreCase));
            if (proveedor is null)
            {
                logger.LogWarning(
                    "No se pudo autodescubrir la ventana del agente OpenCode {Agente}: no se encontro el proveedor {Proveedor}.",
                    configuracionActual.NombreAgente,
                    proveedorID);
                return null;
            }

            if (proveedor.Modelos is null)
            {
                logger.LogWarning(
                    "No se pudo autodescubrir la ventana del agente OpenCode {Agente}: el proveedor {Proveedor} contiene la lista de modelos nula.",
                    configuracionActual.NombreAgente,
                    proveedorID);
                return null;
            }

            if (!proveedor.Modelos.TryGetValue(
                modeloID,
                out DTOOpenCodeModeloProveedorInfo? modelo))
            {
                KeyValuePair<string, DTOOpenCodeModeloProveedorInfo>
                    coincidenciaModelo =
                        proveedor.Modelos.FirstOrDefault(par =>
                            string.Equals(
                                par.Key,
                                modeloID,
                                StringComparison.OrdinalIgnoreCase));
                if (string.IsNullOrWhiteSpace(coincidenciaModelo.Key))
                {
                    logger.LogWarning(
                        "No se pudo autodescubrir la ventana del agente OpenCode {Agente}: no se encontro el modelo {Modelo} del proveedor {Proveedor}.",
                        configuracionActual.NombreAgente,
                        modeloID,
                        proveedorID);
                    return null;
                }

                modelo = coincidenciaModelo.Value;
            }

            int? contexto = modelo?.Limite?.Contexto;
            if (contexto is not > 0)
            {
                logger.LogWarning(
                    "No se pudo autodescubrir la ventana del agente OpenCode {Agente}: el modelo {Modelo} del proveedor {Proveedor} no declara un limite de contexto valido.",
                    configuracionActual.NombreAgente,
                    modeloID,
                    proveedorID);
                return null;
            }

            return contexto;
        }
        catch (OperationCanceledException)
            when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception excepcion)
        {
            logger.LogWarning(
                excepcion,
                "No se pudo autodescubrir la ventana del agente OpenCode {Agente}; se continua sin umbral preventivo.",
                configuracionActual.NombreAgente);
            return null;
        }
    }

    public async Task<ResultadoCompactacionIntencionContexto> CompactarAsync(
        SolicitudCompactacionIntencionContexto solicitud,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(solicitud);

        List<InformacionTecnicaLlamadaIAContexto>
            informacionesTecnicasLlamadasIA = [];
        try
        {
            List<string> fragmentos = CrearFragmentos(solicitud);
            if (fragmentos.Count == 0)
            {
                InformacionTecnicaLlamadaIAContexto informacionTecnica =
                    adaptador.CrearInformacionTecnicaError(
                        solicitud.Iteracion,
                        "Compactar",
                        "No existe contenido para compactar.");
                return ResultadoCompactacionIntencionContexto.Fallo(
                    "No existe contenido para compactar.",
                    informacionTecnica);
            }

            ContadorLlamadas contador = new();
            ResultadoCompactacionRecursiva resultado =
                await CompactarRecursivamenteAsync(
                    solicitud,
                    fragmentos,
                    informacionesTecnicasLlamadasIA,
                    contador,
                    cancellationToken);

            if (resultado.Exitoso)
            {
                return ResultadoCompactacionIntencionContexto.Exito(
                    resultado.Contenido!,
                    informacionesTecnicasLlamadasIA);
            }

            return ResultadoCompactacionIntencionContexto.Fallo(
                resultado.Error
                    ?? "No se pudo compactar el contexto con OpenCode.",
                informacionesTecnicasLlamadasIA);
        }
        catch (OperationCanceledException)
            when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception excepcion)
        {
            logger.LogError(
                excepcion,
                "Fallo la compactacion OpenCode. Iteracion={Iteracion}",
                solicitud.Iteracion);
            if (informacionesTecnicasLlamadasIA.Count == 0)
            {
                informacionesTecnicasLlamadasIA.Add(
                    adaptador.CrearInformacionTecnicaError(
                        solicitud.Iteracion,
                        "Compactar",
                        excepcion.Message));
            }

            return ResultadoCompactacionIntencionContexto.Fallo(
                excepcion.Message,
                informacionesTecnicasLlamadasIA);
        }
    }

    private async Task<ResultadoCompactacionRecursiva>
        CompactarRecursivamenteAsync(
            SolicitudCompactacionIntencionContexto solicitud,
            IReadOnlyList<string> fragmentos,
            List<InformacionTecnicaLlamadaIAContexto>
                informacionesTecnicasLlamadasIA,
            ContadorLlamadas contador,
            CancellationToken cancellationToken)
    {
        if (contador.Total >= MaximoLlamadasCompactacion)
        {
            return ResultadoCompactacionRecursiva.Fallo(
                "Se alcanzo el maximo de llamadas permitido para compactar el contexto.");
        }

        contador.Total++;
        ResultadoOpenCodeCliente<DTOOpenCodeRespuestaMensaje> respuesta =
            await EjecutarEnSesionAsync(
                $"PER.Mensajeria compactacion {solicitud.Solicitud.IDConversacion} llamada {contador.Total}",
                adaptador.CrearSolicitudCompactacion(
                    solicitud,
                    fragmentos),
                cancellationToken);
        ResultadoCompactacionOpenCode interpretacion =
            adaptador.InterpretarCompactacion(
                solicitud,
                respuesta);
        informacionesTecnicasLlamadasIA.Add(
            interpretacion.InformacionTecnicaLlamadaIA);

        if (interpretacion.Exitoso)
        {
            return ResultadoCompactacionRecursiva.Exito(
                interpretacion.Contenido!);
        }

        if (!interpretacion.LimiteVentana)
        {
            return ResultadoCompactacionRecursiva.Fallo(
                interpretacion.Error
                    ?? "OpenCode no pudo compactar el contexto.");
        }

        if (fragmentos.Count == 1)
        {
            return ResultadoCompactacionRecursiva.Fallo(
                "Una entrada individual excede la ventana y no puede compactarse de forma segura.");
        }

        int puntoMedio = fragmentos.Count / 2;
        IReadOnlyList<string> primeraMitad =
            fragmentos.Take(puntoMedio).ToList();
        IReadOnlyList<string> segundaMitad =
            fragmentos.Skip(puntoMedio).ToList();

        ResultadoCompactacionRecursiva primera =
            await CompactarRecursivamenteAsync(
                solicitud,
                primeraMitad,
                informacionesTecnicasLlamadasIA,
                contador,
                cancellationToken);
        if (!primera.Exitoso)
        {
            return primera;
        }

        ResultadoCompactacionRecursiva segunda =
            await CompactarRecursivamenteAsync(
                solicitud,
                segundaMitad,
                informacionesTecnicasLlamadasIA,
                contador,
                cancellationToken);
        if (!segunda.Exitoso)
        {
            return segunda;
        }

        return await CompactarRecursivamenteAsync(
            solicitud,
            [primera.Contenido!, segunda.Contenido!],
            informacionesTecnicasLlamadasIA,
            contador,
            cancellationToken);
    }

    private async Task<ResultadoOpenCodeCliente<DTOOpenCodeRespuestaMensaje>>
        EjecutarEnSesionAsync(
            string titulo,
            DTOOpenCodeMensajeSolicitud solicitud,
            CancellationToken cancellationToken)
    {
        ResultadoOpenCodeCliente<DTOOpenCodeSesion> resultadoSesion =
            await cliente.CrearSesionAsync(
                new DTOOpenCodeCrearSesionSolicitud
                {
                    Titulo = titulo
                },
                cancellationToken);

        if (!resultadoSesion.Exitoso
            || string.IsNullOrWhiteSpace(resultadoSesion.Respuesta?.ID))
        {
            string error = resultadoSesion.Error
                ?? "OpenCode no devolvio el identificador de la sesion.";
            return ResultadoOpenCodeCliente<DTOOpenCodeRespuestaMensaje>.Fallo(
                resultadoSesion.CodigoEstado,
                resultadoSesion.SolicitudJson,
                resultadoSesion.RespuestaJson,
                error,
                resultadoSesion.TipoError,
                resultadoSesion.ErrorOpenCode);
        }

        string idSesion = resultadoSesion.Respuesta.ID;
        bool abortar = false;
        try
        {
            ResultadoOpenCodeCliente<DTOOpenCodeRespuestaMensaje> resultado =
                await cliente.EnviarMensajeAsync(
                    idSesion,
                    solicitud,
                    cancellationToken);
            abortar = !resultado.Exitoso;
            return resultado;
        }
        catch (OperationCanceledException)
        {
            abortar = true;
            throw;
        }
        catch
        {
            abortar = true;
            throw;
        }
        finally
        {
            await LimpiarSesionAsync(
                idSesion,
                abortar);
        }
    }

    private async Task LimpiarSesionAsync(
        string idSesion,
        bool abortar)
    {
        if (abortar)
        {
            await EjecutarLimpiezaAsync(
                token => cliente.AbortarSesionAsync(
                    idSesion,
                    token),
                idSesion,
                "abortar");
        }

        await EjecutarLimpiezaAsync(
            token => cliente.EliminarSesionAsync(
                idSesion,
                token),
            idSesion,
            "eliminar");
    }

    private async Task EjecutarLimpiezaAsync(
        Func<
            CancellationToken,
            Task<ResultadoOpenCodeCliente<bool>>> ejecutar,
        string idSesion,
        string operacion)
    {
        using CancellationTokenSource cancelacionLimpieza =
            new(TiempoLimpiezaSesion);
        try
        {
            ResultadoOpenCodeCliente<bool> resultado =
                await ejecutar(cancelacionLimpieza.Token);
            if (!resultado.Exitoso || resultado.Respuesta is not true)
            {
                logger.LogWarning(
                    "No se pudo {Operacion} la sesion OpenCode {IDSesion}. Error={Error}",
                    operacion,
                    idSesion,
                    resultado.Error);
            }
        }
        catch (Exception excepcion)
        {
            logger.LogWarning(
                excepcion,
                "No se pudo {Operacion} la sesion OpenCode {IDSesion}.",
                operacion,
                idSesion);
        }
    }

    private static List<string> CrearFragmentos(
        SolicitudCompactacionIntencionContexto solicitud)
    {
        List<string> fragmentos = [];
        if (solicitud.CompactacionContextoInicial is not null)
        {
            fragmentos.Add(JsonSerializer.Serialize(
                new
                {
                    tipo = "compactacion_contexto_inicial",
                    fecha =
                        solicitud.CompactacionContextoInicial.FechaCreacion,
                    contenido =
                        solicitud.CompactacionContextoInicial.Contenido
                }));
        }

        fragmentos.AddRange(
            solicitud.MetadataEntradasContextoIA
                .OrderBy(entrada => entrada.Orden)
                .ThenBy(entrada => entrada.ID)
                .Select(entrada => JsonSerializer.Serialize(
                    new
                    {
                        tipo = "metadata_entrada_contexto_ia",
                        entrada.Orden,
                        rol = entrada.IDRolContextoIA,
                        tipoEntrada =
                            entrada.IDTipoEntradaContextoIA,
                        entrada.Contenido,
                        entrada.ToolCallID,
                        fecha = entrada.FechaEntrada
                    })));

        return fragmentos;
    }

    private sealed class ContadorLlamadas
    {
        public int Total { get; set; }
    }

    private sealed class ResultadoCompactacionRecursiva
    {
        private ResultadoCompactacionRecursiva()
        {
        }

        public bool Exitoso { get; private set; }
        public string? Contenido { get; private set; }
        public string? Error { get; private set; }

        public static ResultadoCompactacionRecursiva Exito(
            string contenido)
        {
            return new ResultadoCompactacionRecursiva
            {
                Exitoso = true,
                Contenido = contenido
            };
        }

        public static ResultadoCompactacionRecursiva Fallo(
            string error)
        {
            return new ResultadoCompactacionRecursiva
            {
                Exitoso = false,
                Error = error
            };
        }
    }
}
