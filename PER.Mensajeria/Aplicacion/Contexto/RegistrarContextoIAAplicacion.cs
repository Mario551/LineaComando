using Microsoft.EntityFrameworkCore;
using PER.Comandos.Tipos.Resultado;
using PER.Mensajeria.Aplicacion.Contexto.EjecucionComando;
using PER.Mensajeria.Core.Comandos;
using PER.Mensajeria.Datos.UnitOfWork;
using PER.Mensajeria.Entidad.Catalogos;
using PER.Mensajeria.Entidad.DAO;

namespace PER.Mensajeria.Aplicacion.Contexto;

public class RegistrarContextoIAAplicacion : IRegistrarContextoIAAplicacion
{
    private readonly IUnitOfWorkFactory unitOfWorkFactory;

    public RegistrarContextoIAAplicacion(IUnitOfWorkFactory unitOfWorkFactory)
    {
        this.unitOfWorkFactory = unitOfWorkFactory;
    }

    public async Task<IReadOnlyList<MetadataEntradaContextoIA>> ObtenerMetadataEntradasAsync(
        long idLineaConversacion,
        CancellationToken cancellationToken)
    {
        return await ObtenerMetadataEntradasAsync(
            idLineaConversacion,
            null,
            cancellationToken);
    }

    public async Task<IReadOnlyList<MetadataEntradaContextoIA>> ObtenerMetadataEntradasProcesamientoAsync(
        long idLineaConversacion,
        long idProcesamientoInternoMensaje,
        CancellationToken cancellationToken)
    {
        return await ObtenerMetadataEntradasAsync(
            idLineaConversacion,
            idProcesamientoInternoMensaje,
            cancellationToken);
    }

    private async Task<IReadOnlyList<MetadataEntradaContextoIA>> ObtenerMetadataEntradasAsync(
        long idLineaConversacion,
        long? idProcesamientoInternoMensaje,
        CancellationToken cancellationToken)
    {
        await using IUnitOfWorkScope alcanceUnitOfWork = unitOfWorkFactory.Crear();
        IUnitOfWork unitOfWork = alcanceUnitOfWork.UnitOfWork;

        List<MetadataEntradaContextoIA> entradas = await (
            from entrada in unitOfWork.MetadataEntradaContextoIARepositorio.GetNoTracking()
            join info in unitOfWork.InformacionTecnicaLlamadaIALineaConversacionRepositorio.GetNoTracking()
                on entrada.IDInformacionTecnicaLlamadaIA equals (long?)info.ID into informacionTecnicaEntrada
            from info in informacionTecnicaEntrada.DefaultIfEmpty()
            where entrada.IDLineaConversacion == idLineaConversacion
                && (!idProcesamientoInternoMensaje.HasValue
                    || entrada.IDProcesamientoInternoMensaje == idProcesamientoInternoMensaje.Value)
            orderby entrada.Orden, entrada.ID
            select new MetadataEntradaContextoIA
            {
                ID = entrada.ID,
                IDLineaConversacion = entrada.IDLineaConversacion,
                IDMensaje = entrada.IDMensaje,
                IDProcesamientoInternoMensaje = entrada.IDProcesamientoInternoMensaje,
                IDInformacionTecnicaLlamadaIA = entrada.IDInformacionTecnicaLlamadaIA,
                IDCompactacionContextoIncorporada = entrada.IDCompactacionContextoIncorporada,
                IDArchivoMensaje = entrada.IDArchivoMensaje,
                Orden = entrada.Orden,
                IDRolContextoIA = entrada.IDRolContextoIA,
                IDTipoEntradaContextoIA = entrada.IDTipoEntradaContextoIA,
                Contenido = entrada.Contenido,
                ToolCallID = entrada.ToolCallID,
                FechaEntrada = entrada.FechaEntrada,
                FechaCreacion = entrada.FechaCreacion,
                InformacionTecnicaLlamadaIA = info == null
                    ? null
                    : new InformacionTecnicaLlamadaIAContexto
                    {
                        Proveedor = info.Proveedor,
                        Modelo = info.Modelo,
                        Adaptador = info.Adaptador,
                        Iteracion = info.Iteracion,
                        AccionDecidida = info.AccionDecidida,
                        FinishReason = info.FinishReason,
                        NativeFinishReason = info.NativeFinishReason,
                        PromptTokens = info.PromptTokens,
                        CachedTokens = info.CachedTokens,
                        CompletionTokens = info.CompletionTokens,
                        ReasoningTokens = info.ReasoningTokens,
                        TotalTokens = info.TotalTokens,
                        RequestJson = info.RequestJson,
                        ResponseJson = info.ResponseJson,
                        Content = info.Content,
                        Reasoning = info.Reasoning,
                        ReasoningDetailsJson = info.ReasoningDetailsJson,
                        Error = info.Error
                    }
            }).ToListAsync(cancellationToken);

        List<long> idsEntradasResultado = entradas
            .Where(entrada => entrada.IDTipoEntradaContextoIA == TipoEntradaContextoIAConstante.ResultadoComando)
            .Select(entrada => entrada.ID)
            .ToList();
        if (idsEntradasResultado.Count > 0)
        {
            List<DAOElementoMultimediaContexto> elementos = await unitOfWork
                .ElementoMultimediaContextoRepositorio
                .GetNoTracking()
                .Where(elemento => idsEntradasResultado.Contains(elemento.IDMetadataEntradaContextoIA))
                .OrderBy(elemento => elemento.Orden)
                .ThenBy(elemento => elemento.ID)
                .ToListAsync(cancellationToken);
            ILookup<long, DAOElementoMultimediaContexto> elementosPorEntrada =
                elementos.ToLookup(elemento => elemento.IDMetadataEntradaContextoIA);

            foreach (MetadataEntradaContextoIA entrada in entradas)
            {
                entrada.ElementosMultimedia = elementosPorEntrada[entrada.ID]
                    .Select(MapearElementoMultimedia)
                    .ToList();
            }
        }

        return entradas;
    }

    public async Task<ResultadoRegistrarDecisionContextoIA> RegistrarDecisionAsync(
        SolicitudContextoConversacion solicitud,
        InformacionTecnicaLlamadaIAContexto informacionTecnicaLlamadaIA,
        SolicitudRegistrarMetadataEntradaContextoIA entrada,
        SolicitudPrepararEjecucionComandoContexto? preparacionEjecucion,
        CancellationToken cancellationToken)
    {
        await using IUnitOfWorkScope alcanceUnitOfWork = unitOfWorkFactory.Crear();
        IUnitOfWork unitOfWork = alcanceUnitOfWork.UnitOfWork;

        DAOInformacionTecnicaLlamadaIALineaConversacion daoInformacionTecnicaLlamadaIA = CrearInformacionTecnicaLlamadaIA(
            solicitud,
            informacionTecnicaLlamadaIA);
        DAOMetadataEntradaContextoIA? daoEntrada = null;
        DAOEjecucionComandoContexto? daoEjecucion = null;

        await unitOfWork.BeginTransactionAsync(cancellationToken);
        try
        {
            await unitOfWork.InformacionTecnicaLlamadaIALineaConversacionRepositorio.AgregarAsync(daoInformacionTecnicaLlamadaIA, cancellationToken);
            await unitOfWork.SaveChangesAsync(cancellationToken);

            daoEntrada = await CrearMetadataEntradaAsync(
                unitOfWork,
                entrada,
                daoInformacionTecnicaLlamadaIA.ID,
                cancellationToken);
            await unitOfWork.MetadataEntradaContextoIARepositorio.AgregarAsync(daoEntrada, cancellationToken);
            await unitOfWork.SaveChangesAsync(cancellationToken);

            if (preparacionEjecucion is not null)
            {
                daoEjecucion = CrearEjecucionPreparada(solicitud, daoEntrada.ID, preparacionEjecucion);
                await unitOfWork.EjecucionComandoContextoRepositorio.AgregarAsync(daoEjecucion, cancellationToken);
                await unitOfWork.SaveChangesAsync(cancellationToken);
            }

            await unitOfWork.CommitTransactionAsync(cancellationToken);

            MetadataEntradaContextoIA resultado = MapearMetadataEntrada(daoEntrada);
            resultado.InformacionTecnicaLlamadaIA = informacionTecnicaLlamadaIA;
            return new ResultadoRegistrarDecisionContextoIA
            {
                MetadataEntradaDecision = resultado,
                EjecucionComando = daoEjecucion is null ? null : MapearEjecucion(daoEjecucion, resultado.ToolCallID)
            };
        }
        catch
        {
            try
            {
                await unitOfWork.RollbackTransactionAsync(CancellationToken.None);
            }
            catch (InvalidOperationException)
            {
            }

            throw;
        }
        finally
        {
            if (daoEntrada is not null)
            {
                unitOfWork.MetadataEntradaContextoIARepositorio.LiberarRastreo(daoEntrada);
            }

            if (daoEjecucion is not null)
            {
                unitOfWork.EjecucionComandoContextoRepositorio.LiberarRastreo(daoEjecucion);
            }

            unitOfWork.InformacionTecnicaLlamadaIALineaConversacionRepositorio.LiberarRastreo(daoInformacionTecnicaLlamadaIA);
        }
    }

    public async Task<MetadataEntradaContextoIA> RegistrarMetadataResultadoComandoAsync(
        long idEjecucionComandoContexto,
        SolicitudRegistrarMetadataEntradaContextoIA entrada,
        Resultado<IResultadoComandoContexto> resultadoComando,
        PlanProcesamientoResultadoComando? plan,
        CancellationToken cancellationToken)
    {
        await using IUnitOfWorkScope alcanceUnitOfWork = unitOfWorkFactory.Crear();
        IUnitOfWork unitOfWork = alcanceUnitOfWork.UnitOfWork;

        DAOEjecucionComandoContexto? ejecucion = null;
        DAOMetadataEntradaContextoIA? daoEntrada = null;
        List<DAOElementoMultimediaContexto> daoElementos = [];

        await unitOfWork.BeginTransactionAsync(cancellationToken);
        try
        {
            ejecucion = await unitOfWork.EjecucionComandoContextoRepositorio.Get()
                .SingleAsync(ejecucionActual => ejecucionActual.ID == idEjecucionComandoContexto, cancellationToken);
            if (!ejecucion.Activa || ejecucion.IDMetadataEntradaResultadoContextoIA.HasValue)
            {
                throw new InvalidOperationException(
                    $"La ejecucion de comando {idEjecucionComandoContexto} ya fue finalizada y no puede registrar otro resultado.");
            }

            daoEntrada = await CrearMetadataEntradaAsync(
                unitOfWork,
                entrada,
                entrada.IDInformacionTecnicaLlamadaIA,
                cancellationToken);
            await unitOfWork.MetadataEntradaContextoIARepositorio.AgregarAsync(daoEntrada, cancellationToken);
            await unitOfWork.SaveChangesAsync(cancellationToken);

            if (resultadoComando.Ok && plan is not null && plan.ElementosMultimedia.Count > 0)
            {
                foreach (ElementoMultimediaContexto elemento in plan.ElementosMultimedia)
                {
                    DAOElementoMultimediaContexto daoElemento = new()
                    {
                        IDMetadataEntradaContextoIA = daoEntrada.ID,
                        Orden = elemento.Orden,
                        Identificador = elemento.Identificador,
                        TipoMensaje = elemento.TipoMensaje,
                        Mime = elemento.Mime,
                        Extension = elemento.Extension,
                        Proveedor = elemento.Proveedor,
                        Clave = elemento.Clave,
                        NombreArchivo = elemento.NombreArchivo,
                        TamanoBytes = elemento.TamanoBytes,
                        Pie = elemento.Pie,
                        VigenteHasta = elemento.VigenteHasta.HasValue
                            ? DateTime.SpecifyKind(
                                elemento.VigenteHasta.Value.UtcDateTime,
                                DateTimeKind.Unspecified)
                            : (DateTime?)null
                    };
                    await unitOfWork.ElementoMultimediaContextoRepositorio.AgregarAsync(
                        daoElemento,
                        cancellationToken);
                    daoElementos.Add(daoElemento);
                }

                await unitOfWork.SaveChangesAsync(cancellationToken);
            }

            ejecucion.IDMetadataEntradaResultadoContextoIA = daoEntrada.ID;
            ejecucion.IDEstadoEjecucionComandoContexto = resultadoComando.Ok
                ? EstadosEjecucionComandoContexto.Completada
                : EstadosEjecucionComandoContexto.Fallida;
            ejecucion.Activa = false;
            ejecucion.Error = resultadoComando.Error?.Mensaje;
            ejecucion.FechaFinalizacion = DateTime.Now;
            unitOfWork.EjecucionComandoContextoRepositorio.Actualizar(ejecucion);
            await unitOfWork.SaveChangesAsync(cancellationToken);
            await unitOfWork.CommitTransactionAsync(cancellationToken);

            MetadataEntradaContextoIA resultado = MapearMetadataEntrada(daoEntrada);
            if (daoElementos.Count > 0)
            {
                resultado.ElementosMultimedia = plan!
                    .ElementosMultimedia
                    .Select(MapearElementoMultimedia)
                    .ToList();
            }

            return resultado;
        }
        catch
        {
            try
            {
                await unitOfWork.RollbackTransactionAsync(CancellationToken.None);
            }
            catch (InvalidOperationException)
            {
            }

            throw;
        }
        finally
        {
            if (daoEntrada is not null)
            {
                unitOfWork.MetadataEntradaContextoIARepositorio.LiberarRastreo(daoEntrada);
            }

            foreach (DAOElementoMultimediaContexto daoElemento in daoElementos)
            {
                unitOfWork.ElementoMultimediaContextoRepositorio.LiberarRastreo(daoElemento);
            }

            if (ejecucion is not null)
            {
                unitOfWork.EjecucionComandoContextoRepositorio.LiberarRastreo(ejecucion);
            }
        }
    }

    public async Task<MetadataEntradaContextoIA> RegistrarMetadataEntradaAsync(
        SolicitudRegistrarMetadataEntradaContextoIA solicitud,
        CancellationToken cancellationToken)
    {
        await using IUnitOfWorkScope alcanceUnitOfWork = unitOfWorkFactory.Crear();
        IUnitOfWork unitOfWork = alcanceUnitOfWork.UnitOfWork;

        DAOMetadataEntradaContextoIA dao = await CrearMetadataEntradaAsync(
            unitOfWork,
            solicitud,
            solicitud.IDInformacionTecnicaLlamadaIA,
            cancellationToken);

        try
        {
            await unitOfWork.MetadataEntradaContextoIARepositorio.AgregarAsync(dao, cancellationToken);
            await unitOfWork.SaveChangesAsync(cancellationToken);
            return MapearMetadataEntrada(dao);
        }
        finally
        {
            unitOfWork.MetadataEntradaContextoIARepositorio.LiberarRastreo(dao);
        }
    }

    private async Task<DAOMetadataEntradaContextoIA> CrearMetadataEntradaAsync(
        IUnitOfWork unitOfWork,
        SolicitudRegistrarMetadataEntradaContextoIA solicitud,
        long? idInformacionTecnicaLlamadaIA,
        CancellationToken cancellationToken)
    {
        int ultimoOrden = await unitOfWork.MetadataEntradaContextoIARepositorio.GetNoTracking()
            .Where(entrada => entrada.IDLineaConversacion == solicitud.IDLineaConversacion)
            .Select(entrada => (int?)entrada.Orden)
            .MaxAsync(cancellationToken) ?? 0;

        return new DAOMetadataEntradaContextoIA
        {
            IDLineaConversacion = solicitud.IDLineaConversacion,
            IDMensaje = solicitud.IDMensaje,
            IDProcesamientoInternoMensaje = solicitud.IDProcesamientoInternoMensaje,
            IDInformacionTecnicaLlamadaIA = idInformacionTecnicaLlamadaIA,
            IDArchivoMensaje = solicitud.IDArchivoMensaje,
            Orden = ultimoOrden + 1,
            IDRolContextoIA = solicitud.IDRolContextoIA,
            IDTipoEntradaContextoIA = solicitud.IDTipoEntradaContextoIA,
            Contenido = solicitud.Contenido,
            ToolCallID = solicitud.ToolCallID,
            FechaEntrada = solicitud.FechaEntrada,
            FechaCreacion = DateTime.Now
        };
    }

    private static DAOInformacionTecnicaLlamadaIALineaConversacion CrearInformacionTecnicaLlamadaIA(
        SolicitudContextoConversacion solicitud,
        InformacionTecnicaLlamadaIAContexto informacionTecnicaLlamadaIA)
    {
        return new DAOInformacionTecnicaLlamadaIALineaConversacion
        {
            IDLineaConversacion = solicitud.IDLineaConversacion,
            IDProcesamientoInternoMensaje = solicitud.IDProcesamientoInternoMensaje,
            IDMensaje = solicitud.IDMensaje,
            Proveedor = informacionTecnicaLlamadaIA.Proveedor,
            Modelo = informacionTecnicaLlamadaIA.Modelo,
            Adaptador = informacionTecnicaLlamadaIA.Adaptador,
            Iteracion = informacionTecnicaLlamadaIA.Iteracion,
            AccionDecidida = informacionTecnicaLlamadaIA.AccionDecidida,
            FinishReason = informacionTecnicaLlamadaIA.FinishReason,
            NativeFinishReason = informacionTecnicaLlamadaIA.NativeFinishReason,
            PromptTokens = informacionTecnicaLlamadaIA.PromptTokens,
            CachedTokens = informacionTecnicaLlamadaIA.CachedTokens,
            CompletionTokens = informacionTecnicaLlamadaIA.CompletionTokens,
            ReasoningTokens = informacionTecnicaLlamadaIA.ReasoningTokens,
            TotalTokens = informacionTecnicaLlamadaIA.TotalTokens,
            RequestJson = informacionTecnicaLlamadaIA.RequestJson,
            ResponseJson = informacionTecnicaLlamadaIA.ResponseJson,
            Content = informacionTecnicaLlamadaIA.Content,
            Reasoning = informacionTecnicaLlamadaIA.Reasoning,
            ReasoningDetailsJson = informacionTecnicaLlamadaIA.ReasoningDetailsJson,
            Error = informacionTecnicaLlamadaIA.Error,
            FechaCreacion = DateTime.Now
        };
    }

    private static DAOEjecucionComandoContexto CrearEjecucionPreparada(
        SolicitudContextoConversacion solicitud,
        long idMetadataEntradaDecisionContextoIA,
        SolicitudPrepararEjecucionComandoContexto preparacion)
    {
        return new DAOEjecucionComandoContexto
        {
            IDLineaConversacion = solicitud.IDLineaConversacion,
            IDProcesamientoInternoMensaje = solicitud.IDProcesamientoInternoMensaje,
            IDMetadataEntradaDecisionContextoIA = idMetadataEntradaDecisionContextoIA,
            NumeroIntento = 1,
            ProveedorEjecucion = preparacion.ProveedorEjecucion,
            CodigoComando = preparacion.CodigoComando,
            ParametrosJson = preparacion.ParametrosJson,
            IDEstadoEjecucionComandoContexto = EstadosEjecucionComandoContexto.Preparada,
            Activa = true,
            FechaCreacion = DateTime.Now
        };
    }

    private static EjecucionComandoContexto MapearEjecucion(
        DAOEjecucionComandoContexto dao,
        string? toolCallID)
    {
        return new EjecucionComandoContexto
        {
            ID = dao.ID,
            IDEjecucionAnterior = dao.IDEjecucionAnterior,
            IDLineaConversacion = dao.IDLineaConversacion,
            IDProcesamientoInternoMensaje = dao.IDProcesamientoInternoMensaje,
            IDMetadataEntradaDecisionContextoIA = dao.IDMetadataEntradaDecisionContextoIA,
            IDMetadataEntradaResultadoContextoIA = dao.IDMetadataEntradaResultadoContextoIA,
            NumeroIntento = dao.NumeroIntento,
            ProveedorEjecucion = dao.ProveedorEjecucion,
            IdentificadorExterno = dao.IdentificadorExterno,
            CodigoComando = dao.CodigoComando,
            ParametrosJson = dao.ParametrosJson,
            Estado = dao.IDEstadoEjecucionComandoContexto,
            Activa = dao.Activa,
            Error = dao.Error,
            ToolCallID = toolCallID
        };
    }

    private static MetadataEntradaContextoIA MapearMetadataEntrada(DAOMetadataEntradaContextoIA dao)
    {
        return new MetadataEntradaContextoIA
        {
            ID = dao.ID,
            IDLineaConversacion = dao.IDLineaConversacion,
            IDMensaje = dao.IDMensaje,
            IDProcesamientoInternoMensaje = dao.IDProcesamientoInternoMensaje,
            IDInformacionTecnicaLlamadaIA = dao.IDInformacionTecnicaLlamadaIA,
            IDCompactacionContextoIncorporada = dao.IDCompactacionContextoIncorporada,
            IDArchivoMensaje = dao.IDArchivoMensaje,
            Orden = dao.Orden,
            IDRolContextoIA = dao.IDRolContextoIA,
            IDTipoEntradaContextoIA = dao.IDTipoEntradaContextoIA,
            Contenido = dao.Contenido,
            ToolCallID = dao.ToolCallID,
            FechaEntrada = dao.FechaEntrada,
            FechaCreacion = dao.FechaCreacion
        };
    }

    private static ElementoMultimediaContexto MapearElementoMultimedia(ElementoMultimediaContexto elemento)
    {
        return new ElementoMultimediaContexto
        {
            Orden = elemento.Orden,
            Identificador = elemento.Identificador,
            TipoMensaje = elemento.TipoMensaje,
            Mime = elemento.Mime,
            Extension = elemento.Extension,
            Proveedor = elemento.Proveedor,
            Clave = elemento.Clave,
            NombreArchivo = elemento.NombreArchivo,
            TamanoBytes = elemento.TamanoBytes,
            Pie = elemento.Pie,
            VigenteHasta = elemento.VigenteHasta?.ToUniversalTime()
        };
    }

    private static ElementoMultimediaContexto MapearElementoMultimedia(DAOElementoMultimediaContexto dao)
    {
        return new ElementoMultimediaContexto
        {
            Orden = dao.Orden,
            Identificador = dao.Identificador,
            TipoMensaje = dao.TipoMensaje,
            Mime = dao.Mime,
            Extension = dao.Extension,
            Proveedor = dao.Proveedor,
            Clave = dao.Clave,
            NombreArchivo = dao.NombreArchivo,
            TamanoBytes = dao.TamanoBytes,
            Pie = dao.Pie,
            VigenteHasta = dao.VigenteHasta.HasValue
                ? new DateTimeOffset(DateTime.SpecifyKind(dao.VigenteHasta.Value, DateTimeKind.Utc))
                : (DateTimeOffset?)null
        };
    }
}
