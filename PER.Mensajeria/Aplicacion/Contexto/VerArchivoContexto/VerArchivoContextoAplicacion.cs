namespace PER.Mensajeria.Aplicacion.Contexto.VerArchivoContexto;

using Microsoft.EntityFrameworkCore;
using PER.Mensajeria.Aplicacion.Archivos;
using PER.Mensajeria.Core.Constante;
using PER.Mensajeria.Datos.UnitOfWork;
using PER.Mensajeria.Entidad.DAO;

/// <summary>
/// Localiza un archivo de la conversacion actual, comprueba que puede enviarse
/// a la IA y lo lee del almacenamiento configurado.
/// </summary>
public sealed class VerArchivoContextoAplicacion : IVerArchivoContextoAplicacion
{
    private readonly IUnitOfWorkFactory unitOfWorkFactory;
    private readonly IAlmacenamientoArchivosMensajeria? almacenamiento;
    private readonly ICapacidadesModeloIA capacidades;
    private readonly ConfiguracionContextoConversacion configuracion;

    public VerArchivoContextoAplicacion(
        IUnitOfWorkFactory unitOfWorkFactory,
        IEnumerable<IAlmacenamientoArchivosMensajeria> almacenamientos,
        ICapacidadesModeloIA capacidades,
        ConfiguracionContextoConversacion configuracion)
    {
        ArgumentNullException.ThrowIfNull(unitOfWorkFactory);
        ArgumentNullException.ThrowIfNull(almacenamientos);
        ArgumentNullException.ThrowIfNull(capacidades);
        ArgumentNullException.ThrowIfNull(configuracion);

        this.unitOfWorkFactory = unitOfWorkFactory;
        this.almacenamiento = almacenamientos.FirstOrDefault();
        this.capacidades = capacidades;
        this.configuracion = configuracion;
    }

    public async Task<ResultadoVerArchivoContexto> EjecutarAsync(
        SolicitudContextoConversacion solicitud,
        long idArchivoMensaje,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(solicitud);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(idArchivoMensaje);

        await using IUnitOfWorkScope alcanceUnitOfWork = unitOfWorkFactory.Crear();
        IUnitOfWork unitOfWork = alcanceUnitOfWork.UnitOfWork;

        RegistroArchivoConversacion? registro = await (
            from archivo in unitOfWork.ArchivoMensajeRepositorio.GetNoTracking()
            join mensaje in unitOfWork.MensajeRepositorio.GetNoTracking()
                on archivo.IDMensaje equals mensaje.ID
            join linea in unitOfWork.LineaConversacionRepositorio.GetNoTracking()
                on mensaje.IDLineaConversacion equals linea.ID
            where archivo.ID == idArchivoMensaje
            select new RegistroArchivoConversacion
            {
                Archivo = archivo,
                IDConversacion = linea.IDConversacion
            }).SingleOrDefaultAsync(cancellationToken);

        if (registro is null)
        {
            return Rechazo(idArchivoMensaje, "no existe");
        }

        if (registro.IDConversacion != solicitud.IDConversacion)
        {
            return Rechazo(idArchivoMensaje, "pertenece a otra conversacion");
        }

        DAOArchivoMensaje archivoDao = registro.Archivo;
        if (!string.Equals(
                archivoDao.IDEstadoPreparacionArchivo,
                EstadoPreparacionArchivoConstante.Preparado,
                StringComparison.Ordinal))
        {
            return Rechazo(
                idArchivoMensaje,
                $"no esta guardado (estado: {archivoDao.IDEstadoPreparacionArchivo})");
        }

        ClaseContenidoArchivoIA? clase = SeleccionAdjuntosEntradaIA.ObtenerClaseContenido(
            archivoDao.IDTipoContenidoArchivo);
        if (clase is null
            || !SeleccionAdjuntosEntradaIA.Admite(capacidades, clase.Value))
        {
            return Rechazo(idArchivoMensaje, "tiene un tipo no admitido por la IA");
        }

        if (archivoDao.TamanoBytes > configuracion.TamanoMaximoBytesIA)
        {
            return Rechazo(idArchivoMensaje, "es demasiado grande para la IA");
        }

        if (almacenamiento is null
            || string.IsNullOrWhiteSpace(archivoDao.UbicacionArchivo))
        {
            return Rechazo(idArchivoMensaje, "no esta guardado");
        }

        byte[] contenido;
        try
        {
            contenido = await almacenamiento.ObtenerAsync(
                archivoDao.UbicacionArchivo,
                cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception)
        {
            return Rechazo(idArchivoMensaje, "no se pudo leer del almacenamiento");
        }

        if (contenido.Length == 0)
        {
            return Rechazo(idArchivoMensaje, "no se pudo leer del almacenamiento");
        }

        if (contenido.LongLength > configuracion.TamanoMaximoBytesIA)
        {
            return Rechazo(idArchivoMensaje, "es demasiado grande para la IA");
        }

        string descripcion = DescribirArchivo(
            idArchivoMensaje,
            archivoDao.IDTipoContenidoArchivo,
            clase.Value);

        return new ResultadoVerArchivoContexto
        {
            IDArchivoMensaje = idArchivoMensaje,
            Disponible = true,
            Contenido = $"{descripcion} adjunto.",
            Archivo = new ArchivoMensajeContexto
            {
                IDArchivoMensaje = idArchivoMensaje,
                NombreArchivo = archivoDao.NombreArchivo,
                TipoContenido = archivoDao.IDTipoContenidoArchivo,
                TamanoBytes = archivoDao.TamanoBytes ?? contenido.LongLength,
                UbicacionArchivo = archivoDao.UbicacionArchivo,
                ProveedorAlmacenamiento = archivoDao.ProveedorAlmacenamiento,
                IdentificadorExternoArchivo = archivoDao.IdentificadorExternoArchivo,
                EstadoPreparacion = archivoDao.IDEstadoPreparacionArchivo,
                Contenido = contenido
            }
        };
    }

    private static ResultadoVerArchivoContexto Rechazo(
        long idArchivoMensaje,
        string motivo)
    {
        return new ResultadoVerArchivoContexto
        {
            IDArchivoMensaje = idArchivoMensaje,
            Disponible = false,
            Contenido = $"Archivo {idArchivoMensaje} {motivo}."
        };
    }

    private static string DescribirArchivo(
        long idArchivoMensaje,
        string tipoContenido,
        ClaseContenidoArchivoIA clase)
    {
        string etiqueta = clase switch
        {
            ClaseContenidoArchivoIA.Imagen => "imagen",
            ClaseContenidoArchivoIA.Audio => "audio",
            ClaseContenidoArchivoIA.Video => "video",
            ClaseContenidoArchivoIA.Documento => "documento",
            _ => "archivo"
        };

        string extension = ObtenerExtension(tipoContenido);
        string detalle = string.IsNullOrEmpty(extension)
            ? etiqueta
            : $"{etiqueta} {extension}";

        return $"Archivo {idArchivoMensaje} ({detalle})";
    }

    private static string ObtenerExtension(string? tipoContenido)
    {
        if (string.IsNullOrWhiteSpace(tipoContenido))
        {
            return string.Empty;
        }

        if (string.Equals(tipoContenido, "image/jpeg", StringComparison.OrdinalIgnoreCase))
        {
            return "jpeg";
        }

        int separador = tipoContenido.IndexOf('/');
        return separador >= 0 && separador < tipoContenido.Length - 1
            ? tipoContenido[(separador + 1)..].ToLowerInvariant()
            : string.Empty;
    }

    private sealed class RegistroArchivoConversacion
    {
        public required DAOArchivoMensaje Archivo { get; init; }

        public long IDConversacion { get; init; }
    }
}
