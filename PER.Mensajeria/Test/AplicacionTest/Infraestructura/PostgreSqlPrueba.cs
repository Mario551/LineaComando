using Comun;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using PER.Mensajeria.Datos.Configuracion;
using PER.Mensajeria.Datos.Contexto;
using PER.Mensajeria.Datos.Migraciones;
using PER.Mensajeria.Entidad.DAO;

namespace AplicacionTest.Infraestructura;

public enum MotorBaseDatosPrueba
{
    PostgreSql,
    SqlServer
}

public abstract class BaseDatosPrueba : IAsyncDisposable
{
    private readonly EsquemaPruebaMensajeria _esquemaPrueba;

    protected BaseDatosPrueba(EsquemaPruebaMensajeria esquemaPrueba, MotorBaseDatosPrueba motor)
    {
        _esquemaPrueba = esquemaPrueba;
        Motor = motor;
    }

    public string ConnectionString => _esquemaPrueba.ConnectionString;

    public string Esquema => _esquemaPrueba.Esquema;

    public MotorBaseDatosPrueba Motor { get; }

    public static IEnumerable<object[]> Motores
    {
        get
        {
            yield return new object[] { MotorBaseDatosPrueba.PostgreSql };
            yield return new object[] { MotorBaseDatosPrueba.SqlServer };
        }
    }

    public static async Task<BaseDatosPrueba> CrearAsync(
        MotorBaseDatosPrueba motor,
        bool incluirInfobip = false)
    {
        MotorBaseDatosMigracion motorMigracion = AMotorMigracion(motor);
        EsquemaPruebaMensajeria esquemaPrueba = await MigracionesPrueba.CrearAsync(
            motorMigracion,
            "aplicacion",
            incluirInfobip);

        return motor switch
        {
            MotorBaseDatosPrueba.PostgreSql => new PostgreSqlPrueba(esquemaPrueba),
            MotorBaseDatosPrueba.SqlServer => new SqlServerPrueba(esquemaPrueba),
            _ => throw new NotSupportedException($"Motor de base de datos no soportado: {motor}.")
        };
    }

    public abstract MensajeriaContextoDB CrearContexto();

    public ValueTask DisposeAsync()
    {
        return _esquemaPrueba.DisposeAsync();
    }

    public static MotorBaseDatosMigracion AMotorMigracion(MotorBaseDatosPrueba motor)
    {
        return motor switch
        {
            MotorBaseDatosPrueba.PostgreSql => MotorBaseDatosMigracion.PostgreSql,
            MotorBaseDatosPrueba.SqlServer => MotorBaseDatosMigracion.SqlServer,
            _ => throw new NotSupportedException($"Motor de base de datos no soportado: {motor}.")
        };
    }

    public async Task<DAOCuentaCanal> CrearCuentaCanalAsync(string cuenta)
    {
        await using MensajeriaContextoDB contexto = CrearContexto();
        DAOCanalComunicacion canal = await contexto.CanalesComunicacion.SingleAsync(canalActual => canalActual.Canal == "whatsapp");
        DAOCuentaCanal cuentaCanal = new()
        {
            IDCanalComunicacion = canal.ID,
            Cuenta = cuenta,
            Descripcion = $"Cuenta {cuenta}",
            Activa = true
        };

        contexto.CuentasCanal.Add(cuentaCanal);
        await contexto.SaveChangesAsync();

        return cuentaCanal;
    }

    public async Task<(DAOCuentaCanal Cuenta, DAOConversacion Conversacion, DAOLineaConversacion Linea)> CrearConversacionAsync(string cuenta)
    {
        await using MensajeriaContextoDB contexto = CrearContexto();
        DAOCanalComunicacion canal = await contexto.CanalesComunicacion.SingleAsync(canalActual => canalActual.Canal == "whatsapp");
        DateTime fecha = DateTime.Now;
        DAOCuentaCanal cuentaCanal = new()
        {
            IDCanalComunicacion = canal.ID,
            Cuenta = cuenta,
            Descripcion = $"Cuenta {cuenta}",
            Activa = true
        };

        contexto.CuentasCanal.Add(cuentaCanal);
        await contexto.SaveChangesAsync();

        DAOConversacion conversacion = new()
        {
            IDCuentaCanal = cuentaCanal.ID,
            FechaCreacion = fecha,
            FechaActualizacion = fecha
        };

        contexto.Conversaciones.Add(conversacion);
        await contexto.SaveChangesAsync();

        DAOLineaConversacion linea = new()
        {
            IDConversacion = conversacion.ID,
            FechaInicio = fecha,
            FechaUltimaActividad = fecha,
            Activa = true
        };

        contexto.LineasConversacion.Add(linea);
        await contexto.SaveChangesAsync();

        return (cuentaCanal, conversacion, linea);
    }

    public async Task<(DAOMensaje Mensaje, DAOProcesamientoInternoMensaje Procesamiento)> CrearMensajeEntradaPendienteAsync()
    {
        (DAOCuentaCanal cuenta, DAOConversacion conversacion, DAOLineaConversacion linea) = await CrearConversacionAsync($"cuenta_{Guid.NewGuid():N}");
        await using MensajeriaContextoDB contexto = CrearContexto();
        DateTime fecha = DateTime.Now;
        DAOParticipanteConversacion participante = await ObtenerOCrearParticipanteAsync(contexto, "3001234567");

        DAOConversacionParticipante conversacionParticipante = new()
        {
            IDConversacion = conversacion.ID,
            IDParticipanteConversacion = participante.ID,
            FechaUnion = fecha,
            Activo = true
        };
        contexto.ConversacionesParticipantes.Add(conversacionParticipante);

        DAOMensaje mensaje = new()
        {
            IDLineaConversacion = linea.ID,
            IDTipoMensaje = "texto",
            IDDireccionMensaje = "entrada",
            TelefonoOrigen = "3001234567",
            TelefonoDestino = "6011234567",
            Contenido = "hola",
            IdentificadorExternoMensaje = $"externo_{Guid.NewGuid():N}",
            FechaMensaje = fecha,
            FechaCreacion = fecha,
            FechaActualizacion = fecha
        };

        contexto.Mensajes.Add(mensaje);
        await contexto.SaveChangesAsync();

        DAOProcesamientoInternoMensaje procesamiento = new()
        {
            IDMensaje = mensaje.ID,
            IDTipoProcesamientoInternoMensaje = "orquestar_entrada",
            IDEstadoProcesamientoInternoMensaje = "pendiente",
            Intentos = 0,
            FechaCreacion = fecha
        };

        contexto.ProcesamientosInternosMensaje.Add(procesamiento);
        await contexto.SaveChangesAsync();

        return (mensaje, procesamiento);
    }

    private static async Task<DAOParticipanteConversacion> ObtenerOCrearParticipanteAsync(
        MensajeriaContextoDB contexto,
        string identificador)
    {
        DAOParticipanteConversacion? existente = await contexto.ParticipantesConversacion.SingleOrDefaultAsync(participante =>
            participante.IDTipoParticipanteConversacion == "telefono"
            && participante.IdentificadorParticipante == identificador);
        if (existente is not null)
        {
            return existente;
        }

        DAOParticipanteConversacion participante = new()
        {
            IDTipoParticipanteConversacion = "telefono",
            IdentificadorParticipante = identificador
        };
        contexto.ParticipantesConversacion.Add(participante);
        await contexto.SaveChangesAsync();
        return participante;
    }

    public async Task<(DAOConversacion Conversacion, DAOLineaConversacion Linea, DAOMensaje Mensaje, DAOEnvioMensaje Envio)> CrearEnvioPendienteAsync()
    {
        (DAOCuentaCanal cuenta, DAOConversacion conversacion, DAOLineaConversacion linea) = await CrearConversacionAsync($"cuenta_{Guid.NewGuid():N}");
        await using MensajeriaContextoDB contexto = CrearContexto();
        DateTime fecha = DateTime.Now;
        DAOParticipanteConversacion participante = await ObtenerOCrearParticipanteAsync(contexto, "3001234567");

        contexto.ConversacionesParticipantes.Add(new DAOConversacionParticipante
        {
            IDConversacion = conversacion.ID,
            IDParticipanteConversacion = participante.ID,
            FechaUnion = fecha,
            Activo = true
        });

        DAOMensaje mensaje = new()
        {
            IDLineaConversacion = linea.ID,
            IDTipoMensaje = "texto",
            IDDireccionMensaje = "salida",
            TelefonoOrigen = "6011234567",
            TelefonoDestino = "3001234567",
            Contenido = "respuesta",
            FechaMensaje = fecha,
            FechaCreacion = fecha,
            FechaActualizacion = fecha
        };

        contexto.Mensajes.Add(mensaje);
        await contexto.SaveChangesAsync();

        DAOEnvioMensaje envio = new()
        {
            IDMensaje = mensaje.ID,
            IDEstadoEnvioMensaje = "pendiente",
            Intentos = 0,
            FechaCreacion = fecha
        };

        contexto.EnviosMensaje.Add(envio);
        await contexto.SaveChangesAsync();

        return (conversacion, linea, mensaje, envio);
    }
}

public sealed class PostgreSqlPrueba : BaseDatosPrueba
{
    internal PostgreSqlPrueba(EsquemaPruebaMensajeria esquemaPrueba)
        : base(esquemaPrueba, MotorBaseDatosPrueba.PostgreSql)
    {
    }

    public override MensajeriaContextoDB CrearContexto()
    {
        DbContextOptions<MensajeriaContextoDB> opciones = new DbContextOptionsBuilder<MensajeriaContextoDB>()
            .UseNpgsql(ConnectionString)
            .ReplaceService<IModelCacheKeyFactory, ModeloCachePorContextoPrueba>()
            .Options;

        return new MensajeriaContextoDB(opciones);
    }
}

public sealed class SqlServerPrueba : BaseDatosPrueba
{
    internal SqlServerPrueba(EsquemaPruebaMensajeria esquemaPrueba)
        : base(esquemaPrueba, MotorBaseDatosPrueba.SqlServer)
    {
    }

    public override MensajeriaContextoDB CrearContexto()
    {
        DbContextOptions<MensajeriaContextoDB> opciones = new DbContextOptionsBuilder<MensajeriaContextoDB>()
            .UseSqlServer(ConnectionString)
            .ReplaceService<IModelCacheKeyFactory, ModeloCachePorContextoPrueba>()
            .Options;

        return new MensajeriaContextoDB(opciones, new ConfiguracionMensajeriaContextoDB { Esquema = Esquema });
    }
}


public sealed class ModeloCachePorContextoPrueba : IModelCacheKeyFactory
{
    public object Create(DbContext context, bool designTime)
    {
        return (context.GetType(), context.ContextId.InstanceId, designTime);
    }
}
