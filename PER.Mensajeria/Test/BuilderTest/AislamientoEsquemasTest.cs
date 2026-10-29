using Comun;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using PER.Mensajeria.Datos.Configuracion;
using PER.Mensajeria.Datos.Contexto;
using PER.Mensajeria.Datos.Migraciones;
using PER.Mensajeria.Entidad.DAO;

namespace BuilderTest;

/// <summary>
/// Comprueba que dos escenarios que escriben en las mismas tablas con los mismos datos
/// no se ven entre si: cada uno tiene su propio esquema con LineaComando y Mensajeria.
/// </summary>
public class AislamientoEsquemasTest
{
    private const string TelefonoOrigen = "3000000000";
    private const string TelefonoDestino = "6010000000";
    private const string IdentificadorExterno = "aislamiento-externo";
    private const string RutaComando = "aislamiento comando";

    public static IEnumerable<object[]> Motores => MigracionesPrueba.Motores;

    [SkippableTheory]
    [MemberData(nameof(Motores))]
    public async Task Aislamiento_DosPruebasMismaTablaEnParalelo_NoDebenVerseDatos(
        MotorBaseDatosMigracion motor)
    {
        EsquemaPruebaMensajeria? primero = null;
        EsquemaPruebaMensajeria? segundo = null;

        try
        {
            (primero, segundo) = await CrearEscenariosAsync(motor);

            await Task.WhenAll(
                SembrarAsync(motor, primero),
                SembrarAsync(motor, segundo));

            Assert.Equal(1, await ContarMensajesAsync(motor, primero));
            Assert.Equal(1, await ContarComandosAsync(motor, primero));
            Assert.Equal(1, await ContarMensajesAsync(motor, segundo));
            Assert.Equal(1, await ContarComandosAsync(motor, segundo));

            await primero.DisposeAsync();

            Assert.False(await MigracionesPrueba.ExisteEsquemaAsync(
                motor,
                primero.Esquema));
            Assert.True(await MigracionesPrueba.ExisteEsquemaAsync(
                motor,
                segundo.Esquema));
            Assert.Equal(1, await ContarMensajesAsync(motor, segundo));
            Assert.Equal(1, await ContarComandosAsync(motor, segundo));
        }
        finally
        {
            if (primero is not null)
            {
                await primero.DisposeAsync();
            }

            if (segundo is not null)
            {
                await segundo.DisposeAsync();
            }
        }
    }

    private static async Task<(EsquemaPruebaMensajeria Primero, EsquemaPruebaMensajeria Segundo)>
        CrearEscenariosAsync(MotorBaseDatosMigracion motor)
    {
        Task<EsquemaPruebaMensajeria> primero = MigracionesPrueba.CrearAsync(
            motor,
            "aislamiento",
            incluirLineaComando: true);
        Task<EsquemaPruebaMensajeria> segundo = MigracionesPrueba.CrearAsync(
            motor,
            "aislamiento",
            incluirLineaComando: true);

        await Task.WhenAll(primero, segundo);
        return (await primero, await segundo);
    }

    private static async Task SembrarAsync(
        MotorBaseDatosMigracion motor,
        EsquemaPruebaMensajeria esquema)
    {
        await SembrarMensajeAsync(motor, esquema);
        await SembrarComandoAsync(motor, esquema);
    }

    private static async Task SembrarMensajeAsync(
        MotorBaseDatosMigracion motor,
        EsquemaPruebaMensajeria esquema)
    {
        await using MensajeriaContextoDB contexto = CrearContexto(motor, esquema);
        DateTime fecha = DateTime.Now;
        DAOCanalComunicacion canal = await contexto.CanalesComunicacion.SingleAsync(
            canalActual => canalActual.Canal == "whatsapp");

        DAOCuentaCanal cuenta = new()
        {
            IDCanalComunicacion = canal.ID,
            Cuenta = "cuenta_aislamiento",
            Descripcion = "Cuenta de aislamiento",
            Activa = true
        };
        contexto.CuentasCanal.Add(cuenta);
        await contexto.SaveChangesAsync();

        DAOConversacion conversacion = new()
        {
            IDCuentaCanal = cuenta.ID,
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

        contexto.Mensajes.Add(new DAOMensaje
        {
            IDLineaConversacion = linea.ID,
            IDTipoMensaje = "texto",
            IDDireccionMensaje = "entrada",
            TelefonoOrigen = TelefonoOrigen,
            TelefonoDestino = TelefonoDestino,
            Contenido = "mensaje de aislamiento",
            IdentificadorExternoMensaje = IdentificadorExterno,
            FechaMensaje = fecha,
            FechaCreacion = fecha,
            FechaActualizacion = fecha
        });
        await contexto.SaveChangesAsync();
    }

    private static async Task SembrarComandoAsync(
        MotorBaseDatosMigracion motor,
        EsquemaPruebaMensajeria esquema)
    {
        string registrados = MigracionesPrueba.Calificado(
            motor,
            esquema.Esquema,
            "per_comandos_registrados");
        string cola = MigracionesPrueba.Calificado(
            motor,
            esquema.Esquema,
            "per_cola_comandos");

        await MigracionesPrueba.EjecutarAsync(
            motor,
            $"INSERT INTO {registrados} (ruta_comando, descripcion) VALUES (@ruta, @descripcion);",
            ("ruta", RutaComando),
            ("descripcion", "Comando de aislamiento"));
        await MigracionesPrueba.EjecutarAsync(
            motor,
            $"INSERT INTO {cola} (id_comando_registrado, ruta_comando) "
            + $"SELECT id, @ruta FROM {registrados} WHERE ruta_comando = @ruta;",
            ("ruta", RutaComando));
    }

    private static Task<long> ContarMensajesAsync(
        MotorBaseDatosMigracion motor,
        EsquemaPruebaMensajeria esquema)
    {
        string mensajes = MigracionesPrueba.Calificado(
            motor,
            esquema.Esquema,
            "per_mensajes");
        return MigracionesPrueba.EscalarAsync(
            motor,
            esquema.ConnectionStringBase,
            $"SELECT COUNT(*) FROM {mensajes} WHERE identificador_externo_mensaje = @identificador;",
            ("identificador", IdentificadorExterno));
    }

    private static Task<long> ContarComandosAsync(
        MotorBaseDatosMigracion motor,
        EsquemaPruebaMensajeria esquema)
    {
        string cola = MigracionesPrueba.Calificado(
            motor,
            esquema.Esquema,
            "per_cola_comandos");
        return MigracionesPrueba.EscalarAsync(
            motor,
            esquema.ConnectionStringBase,
            $"SELECT COUNT(*) FROM {cola} WHERE ruta_comando = @ruta;",
            ("ruta", RutaComando));
    }

    private static MensajeriaContextoDB CrearContexto(
        MotorBaseDatosMigracion motor,
        EsquemaPruebaMensajeria esquema)
    {
        DbContextOptionsBuilder<MensajeriaContextoDB> builder = new();
        builder.ReplaceService<IModelCacheKeyFactory, ModeloCacheAislamientoPrueba>();

        if (motor == MotorBaseDatosMigracion.PostgreSql)
        {
            builder.UseNpgsql(esquema.ConnectionString);
            return new MensajeriaContextoDB(builder.Options);
        }

        builder.UseSqlServer(esquema.ConnectionStringBase);
        return new MensajeriaContextoDB(
            builder.Options,
            new ConfiguracionMensajeriaContextoDB { Esquema = esquema.Esquema });
    }

    private sealed class ModeloCacheAislamientoPrueba : IModelCacheKeyFactory
    {
        public object Create(DbContext context, bool designTime)
        {
            return (context.GetType(), context.ContextId.InstanceId, designTime);
        }
    }
}
