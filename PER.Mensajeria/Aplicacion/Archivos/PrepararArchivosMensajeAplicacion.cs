namespace PER.Mensajeria.Aplicacion.Archivos;

using System.Net.Http.Headers;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using PER.Mensajeria.API.Canal;
using PER.Mensajeria.Aplicacion.Contexto;
using PER.Mensajeria.Core.Constante;
using PER.Mensajeria.Datos.UnitOfWork;
using PER.Mensajeria.Entidad.DAO;

public class PrepararArchivosMensajeAplicacion : IPrepararArchivosMensajeAplicacion
{
    public const int LongitudMaximaError = 1000;

    private readonly IUnitOfWorkFactory unitOfWorkFactory;
    private readonly Dictionary<string, IObtencionArchivoCanal> obtenciones;
    private readonly IAlmacenamientoArchivosMensajeria? almacenamiento;
    private readonly ConfiguracionPreparacionArchivos configuracion;
    private readonly TimeProvider timeProvider;
    private readonly ILogger<PrepararArchivosMensajeAplicacion> logger;

    public PrepararArchivosMensajeAplicacion(
        IUnitOfWorkFactory unitOfWorkFactory,
        IEnumerable<IObtencionArchivoCanal> obtenciones,
        IEnumerable<IAlmacenamientoArchivosMensajeria> almacenamientos,
        ConfiguracionPreparacionArchivos configuracion,
        TimeProvider timeProvider,
        ILogger<PrepararArchivosMensajeAplicacion> logger)
    {
        ArgumentNullException.ThrowIfNull(unitOfWorkFactory);
        ArgumentNullException.ThrowIfNull(obtenciones);
        ArgumentNullException.ThrowIfNull(almacenamientos);
        ArgumentNullException.ThrowIfNull(configuracion);
        ArgumentNullException.ThrowIfNull(timeProvider);
        ArgumentNullException.ThrowIfNull(logger);
        configuracion.Validar();

        this.unitOfWorkFactory = unitOfWorkFactory;
        this.configuracion = configuracion;
        this.timeProvider = timeProvider;
        this.logger = logger;
        this.obtenciones = new Dictionary<string, IObtencionArchivoCanal>(
            StringComparer.OrdinalIgnoreCase);

        foreach (IObtencionArchivoCanal obtencion in obtenciones)
        {
            this.obtenciones.TryAdd(obtencion.Proveedor, obtencion);
        }

        this.almacenamiento = almacenamientos.FirstOrDefault();
    }

    public async Task EjecutarAsync(
        IReadOnlyList<MensajeEntranteContexto> mensajes,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(mensajes);

        foreach (MensajeEntranteContexto mensaje in mensajes)
        {
            foreach (ArchivoMensajeContexto archivo in mensaje.Archivos)
            {
                switch (archivo.EstadoPreparacion)
                {
                    case EstadoPreparacionArchivoConstante.Pendiente:
                        await PrepararArchivoAsync(archivo, cancellationToken);
                        break;
                    // Un lote reintentado llega con el archivo ya preparado pero sin contenido en memoria.
                    case EstadoPreparacionArchivoConstante.Preparado when archivo.Contenido is null:
                        await RecargarDesdeAlmacenamientoAsync(archivo, cancellationToken);
                        break;
                    case EstadoPreparacionArchivoConstante.EnMemoria when archivo.Contenido is null:
                        await DescargarDeNuevoAsync(archivo, cancellationToken);
                        break;
                }
            }
        }
    }

    private async Task PrepararArchivoAsync(
        ArchivoMensajeContexto archivo,
        CancellationToken cancellationToken)
    {
        long idArchivoMensaje = archivo.IDArchivoMensaje
            ?? throw new InvalidOperationException(
                "El archivo del contexto no tiene identificador para prepararse.");

        if (!obtenciones.TryGetValue(archivo.ProveedorAlmacenamiento, out IObtencionArchivoCanal? obtencion))
        {
            await ActualizarArchivoAsync(
                idArchivoMensaje,
                archivoDao =>
                {
                    archivoDao.IDEstadoPreparacionArchivo =
                        EstadoPreparacionArchivoConstante.NoRequerido;
                },
                cancellationToken);
            archivo.EstadoPreparacion = EstadoPreparacionArchivoConstante.NoRequerido;
            return;
        }

        string ubicacionOrigen = archivo.UbicacionArchivo;
        string tipoDeducido = archivo.TipoContenido;
        (int intentos, ContenidoArchivoCanal? contenido, string? error) =
            await DescargarConReintentosAsync(obtencion, ubicacionOrigen, cancellationToken);

        DateTime fechaPreparacion = timeProvider.GetLocalNow().DateTime;

        if (contenido is null)
        {
            await MarcarFallidoAsync(
                idArchivoMensaje,
                intentos,
                error,
                fechaPreparacion,
                cancellationToken);
            archivo.EstadoPreparacion = EstadoPreparacionArchivoConstante.Fallido;
            archivo.Contenido = null;
            logger.LogWarning(
                "No se pudo preparar el archivo {IDArchivoMensaje} del proveedor '{Proveedor}' tras {Intentos} intentos: {Error}",
                idArchivoMensaje,
                archivo.ProveedorAlmacenamiento,
                intentos,
                error);
            return;
        }

        string? tipoContenido = await ResolverTipoContenidoAsync(
            tipoDeducido,
            contenido.TipoContenido,
            cancellationToken);

        if (tipoContenido is null)
        {
            string errorTipoContenido =
                $"El tipo de contenido real '{contenido.TipoContenido}' del archivo no esta permitido en el catalogo.";

            await MarcarFallidoAsync(
                idArchivoMensaje,
                intentos,
                errorTipoContenido,
                fechaPreparacion,
                cancellationToken);

            archivo.EstadoPreparacion = EstadoPreparacionArchivoConstante.Fallido;
            archivo.Contenido = null;
            logger.LogWarning(
                "El tipo de contenido real '{TipoReal}' del archivo {IDArchivoMensaje} no esta permitido en el catalogo.",
                contenido.TipoContenido,
                idArchivoMensaje);
            return;
        }

        if (almacenamiento is null)
        {
            await MarcarEnMemoriaAsync(
                idArchivoMensaje,
                intentos,
                fechaPreparacion,
                cancellationToken);

            archivo.EstadoPreparacion = EstadoPreparacionArchivoConstante.EnMemoria;
            archivo.TipoContenido = tipoContenido;
            archivo.TamanoBytes = contenido.TamanoBytes;
            archivo.Contenido = contenido.Contenido;
            return;
        }

        string? ubicacion;
        try
        {
            ubicacion = await almacenamiento.GuardarAsync(
                contenido.Contenido,
                tipoContenido,
                archivo.NombreArchivo,
                cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception excepcion)
        {
            await MarcarFallidoAsync(
                idArchivoMensaje,
                intentos,
                excepcion.Message,
                fechaPreparacion,
                cancellationToken);
            archivo.EstadoPreparacion = EstadoPreparacionArchivoConstante.Fallido;
            archivo.Contenido = null;
            logger.LogWarning(
                excepcion,
                "No se pudo guardar el archivo {IDArchivoMensaje} en el almacenamiento '{Almacenamiento}': {Error}",
                idArchivoMensaje,
                almacenamiento.Nombre,
                excepcion.Message);
            return;
        }

        await MarcarPreparadoAsync(
            idArchivoMensaje,
            ubicacionOrigen,
            ubicacion,
            almacenamiento.Nombre,
            tipoContenido,
            contenido.TamanoBytes,
            intentos,
            fechaPreparacion,
            cancellationToken);

        archivo.EstadoPreparacion = EstadoPreparacionArchivoConstante.Preparado;
        archivo.UbicacionArchivo = ubicacion;
        archivo.ProveedorAlmacenamiento = almacenamiento.Nombre;
        archivo.TipoContenido = tipoContenido;
        archivo.TamanoBytes = contenido.TamanoBytes;
        archivo.Contenido = contenido.Contenido;
    }

    private async Task RecargarDesdeAlmacenamientoAsync(
        ArchivoMensajeContexto archivo,
        CancellationToken cancellationToken)
    {
        if (almacenamiento is null
            || !string.Equals(archivo.ProveedorAlmacenamiento, almacenamiento.Nombre, StringComparison.OrdinalIgnoreCase))
        {
            logger.LogWarning(
                "No se puede recargar el archivo {IDArchivoMensaje}: su almacenamiento '{Proveedor}' no esta registrado.",
                archivo.IDArchivoMensaje,
                archivo.ProveedorAlmacenamiento);
            return;
        }

        try
        {
            archivo.Contenido = await almacenamiento.ObtenerAsync(archivo.UbicacionArchivo, cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception excepcion)
        {
            logger.LogWarning(
                excepcion,
                "No se pudo recargar el archivo {IDArchivoMensaje} desde el almacenamiento '{Almacenamiento}': {Error}",
                archivo.IDArchivoMensaje,
                almacenamiento.Nombre,
                excepcion.Message);
        }
    }

    private async Task DescargarDeNuevoAsync(
        ArchivoMensajeContexto archivo,
        CancellationToken cancellationToken)
    {
        long idArchivoMensaje = archivo.IDArchivoMensaje
            ?? throw new InvalidOperationException(
                "El archivo del contexto no tiene identificador para descargarse.");

        if (!obtenciones.TryGetValue(archivo.ProveedorAlmacenamiento, out IObtencionArchivoCanal? obtencion))
        {
            logger.LogWarning(
                "No se puede volver a descargar el archivo {IDArchivoMensaje}: no hay obtencion para '{Proveedor}'.",
                idArchivoMensaje,
                archivo.ProveedorAlmacenamiento);
            return;
        }

        (int intentos, ContenidoArchivoCanal? contenido, string? error) =
            await DescargarConReintentosAsync(obtencion, archivo.UbicacionArchivo, cancellationToken);

        if (contenido is null)
        {
            await MarcarFallidoAsync(
                idArchivoMensaje,
                intentos,
                error,
                timeProvider.GetLocalNow().DateTime,
                cancellationToken);
            archivo.EstadoPreparacion = EstadoPreparacionArchivoConstante.Fallido;
            logger.LogWarning(
                "No se pudo volver a descargar el archivo {IDArchivoMensaje} del proveedor '{Proveedor}' tras {Intentos} intentos: {Error}",
                idArchivoMensaje,
                archivo.ProveedorAlmacenamiento,
                intentos,
                error);
            return;
        }

        string? tipoContenido = await ResolverTipoContenidoAsync(
            archivo.TipoContenido,
            contenido.TipoContenido,
            cancellationToken);

        if (tipoContenido is null)
        {
            string errorTipoContenido =
                $"El tipo de contenido real '{contenido.TipoContenido}' del archivo no esta permitido en el catalogo.";

            await MarcarFallidoAsync(
                idArchivoMensaje,
                intentos,
                errorTipoContenido,
                timeProvider.GetLocalNow().DateTime,
                cancellationToken);

            archivo.EstadoPreparacion = EstadoPreparacionArchivoConstante.Fallido;
            archivo.Contenido = null;
            logger.LogWarning(
                "El tipo de contenido real '{TipoReal}' del archivo {IDArchivoMensaje} no esta permitido en el catalogo.",
                contenido.TipoContenido,
                idArchivoMensaje);
            return;
        }

        archivo.TipoContenido = tipoContenido;
        archivo.TamanoBytes = contenido.TamanoBytes;
        archivo.Contenido = contenido.Contenido;
    }

    private async Task<(int Intentos, ContenidoArchivoCanal? Contenido, string? Error)>
        DescargarConReintentosAsync(
            IObtencionArchivoCanal obtencion,
            string ubicacion,
            CancellationToken cancellationToken)
    {
        string? error = null;

        for (int intento = 1; intento <= configuracion.MaximoIntentos; intento++)
        {
            try
            {
                ContenidoArchivoCanal contenido = await obtencion.DescargarAsync(
                    ubicacion,
                    configuracion.TamanoMaximoBytes,
                    cancellationToken);

                return (intento, contenido, null);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception excepcion)
            {
                error = excepcion.Message;

                if (intento < configuracion.MaximoIntentos)
                {
                    await Task.Delay(
                        configuracion.EsperaReintento,
                        timeProvider,
                        cancellationToken);
                }
            }
        }

        return (configuracion.MaximoIntentos, null, error);
    }

    private async Task<string?> ResolverTipoContenidoAsync(
        string tipoDeducido,
        string? tipoReal,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(tipoReal))
        {
            return tipoDeducido;
        }

        if (!MediaTypeHeaderValue.TryParse(tipoReal.Trim(), out MediaTypeHeaderValue? mediaType)
            || string.IsNullOrWhiteSpace(mediaType.MediaType))
        {
            return null;
        }

        return await ObtenerTipoContenidoCatalogoAsync(mediaType.MediaType, cancellationToken);
    }

    private async Task<string?> ObtenerTipoContenidoCatalogoAsync(
        string tipo,
        CancellationToken cancellationToken)
    {
        await using IUnitOfWorkScope alcance = unitOfWorkFactory.Crear();
        List<string> tipos = await alcance.UnitOfWork.TipoContenidoArchivoRepositorio
            .GetNoTracking()
            .Select(tipoActual => tipoActual.ID)
            .ToListAsync(cancellationToken);

        return tipos.FirstOrDefault(tipoActual =>
            string.Equals(tipoActual, tipo, StringComparison.OrdinalIgnoreCase));
    }

    private Task MarcarPreparadoAsync(
        long idArchivoMensaje,
        string ubicacionOrigen,
        string ubicacion,
        string proveedorAlmacenamiento,
        string tipoContenido,
        long tamanoBytes,
        int intentos,
        DateTime fechaPreparacion,
        CancellationToken cancellationToken)
    {
        return ActualizarArchivoAsync(
            idArchivoMensaje,
            archivo =>
            {
                archivo.UbicacionOrigen = ubicacionOrigen;
                archivo.UbicacionArchivo = ubicacion;
                archivo.ProveedorAlmacenamiento = proveedorAlmacenamiento;
                archivo.IDTipoContenidoArchivo = tipoContenido;
                archivo.TamanoBytes = tamanoBytes;
                archivo.IDEstadoPreparacionArchivo =
                    EstadoPreparacionArchivoConstante.Preparado;
                archivo.IntentosPreparacion = intentos;
                archivo.ErrorPreparacion = null;
                archivo.FechaPreparacion = fechaPreparacion;
            },
            cancellationToken);
    }

    private Task MarcarEnMemoriaAsync(
        long idArchivoMensaje,
        int intentos,
        DateTime fechaPreparacion,
        CancellationToken cancellationToken)
    {
        return ActualizarArchivoAsync(
            idArchivoMensaje,
            archivo =>
            {
                archivo.IDEstadoPreparacionArchivo =
                    EstadoPreparacionArchivoConstante.EnMemoria;
                archivo.IntentosPreparacion = intentos;
                archivo.ErrorPreparacion = null;
                archivo.FechaPreparacion = fechaPreparacion;
            },
            cancellationToken);
    }

    private Task MarcarFallidoAsync(
        long idArchivoMensaje,
        int intentos,
        string? error,
        DateTime fechaPreparacion,
        CancellationToken cancellationToken)
    {
        return ActualizarArchivoAsync(
            idArchivoMensaje,
            archivo =>
            {
                archivo.IDEstadoPreparacionArchivo =
                    EstadoPreparacionArchivoConstante.Fallido;
                archivo.IntentosPreparacion = intentos;
                archivo.ErrorPreparacion = RecortarError(error);
                archivo.FechaPreparacion = fechaPreparacion;
            },
            cancellationToken);
    }

    private async Task ActualizarArchivoAsync(
        long idArchivoMensaje,
        Action<DAOArchivoMensaje> actualizar,
        CancellationToken cancellationToken)
    {
        await using IUnitOfWorkScope alcance = unitOfWorkFactory.Crear();
        IUnitOfWork unitOfWork = alcance.UnitOfWork;
        DAOArchivoMensaje archivo = await unitOfWork.ArchivoMensajeRepositorio
            .Get()
            .SingleAsync(archivoActual => archivoActual.ID == idArchivoMensaje, cancellationToken);

        actualizar(archivo);
        unitOfWork.ArchivoMensajeRepositorio.Actualizar(archivo);
        await unitOfWork.SaveChangesAsync(cancellationToken);
    }

    private static string? RecortarError(string? error)
    {
        if (string.IsNullOrEmpty(error))
        {
            return null;
        }

        return error.Length <= LongitudMaximaError
            ? error
            : error[..LongitudMaximaError];
    }
}
