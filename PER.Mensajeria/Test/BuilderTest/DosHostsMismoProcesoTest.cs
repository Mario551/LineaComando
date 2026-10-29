using Comun;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using PER.Mensajeria.Aplicacion.RegistrarMensajeEntrante;
using PER.Mensajeria.Builder;
using PER.Mensajeria.Datos.Contexto;
using PER.Mensajeria.Datos.Migraciones;
using PER.Mensajeria.Entidad.DAO;
using PER.Mensajeria.Entidad.DTO;

namespace BuilderTest;

/// <summary>
/// Dos hosts en el mismo proceso con Mensajeria en esquemas distintos. El modelo de EF se
/// cachea por esquema, asi que cada contexto debe apuntar a su propio esquema.
/// </summary>
public class DosHostsMismoProcesoTest
{
    public static IEnumerable<object[]> Motores => MigracionesPrueba.Motores;

    [SkippableTheory]
    [MemberData(nameof(Motores))]
    public async Task DosHostsMismoProceso_EsquemasDistintos_NoDebenMezclarse(
        MotorBaseDatosMigracion motor)
    {
        await using EsquemaPruebaMensajeria primero =
            await MigracionesPrueba.CrearAsync(motor, "dos_hosts");
        await using EsquemaPruebaMensajeria segundo =
            await MigracionesPrueba.CrearAsync(motor, "dos_hosts");

        await using ServiceProvider proveedorPrimero =
            ConstruirProveedor(motor, primero);
        await using ServiceProvider proveedorSegundo =
            ConstruirProveedor(motor, segundo);

        // Se resuelve el modelo del segundo antes de escribir en el primero: si ambos
        // compartieran el modelo cacheado, el del segundo tendria el esquema del primero.
        using (IServiceScope alcance = proveedorSegundo.CreateScope())
        {
            using MensajeriaContextoDB contexto = alcance.ServiceProvider
                .GetRequiredService<MensajeriaContextoDB>();

            Assert.Equal(segundo.Esquema, contexto.Model.GetDefaultSchema());
        }

        await RegistrarMensajeAsync(proveedorPrimero, "host-primero");
        await RegistrarMensajeAsync(proveedorSegundo, "host-segundo");

        Assert.Equal(1, await ContarMensajesAsync(motor, primero, "host-primero"));
        Assert.Equal(0, await ContarMensajesAsync(motor, primero, "host-segundo"));
        Assert.Equal(1, await ContarMensajesAsync(motor, segundo, "host-segundo"));
        Assert.Equal(0, await ContarMensajesAsync(motor, segundo, "host-primero"));
    }

    private static ServiceProvider ConstruirProveedor(
        MotorBaseDatosMigracion motor,
        EsquemaPruebaMensajeria esquema)
    {
        ServiceCollection servicios = new();
        servicios.AddLogging();
        servicios.AgregarMensajeria(builder =>
        {
            if (motor == MotorBaseDatosMigracion.PostgreSql)
            {
                builder.UsarPostgreSQL(esquema.ConnectionStringBase, esquema.Esquema);
                return;
            }

            builder.UsarSqlServer(esquema.ConnectionStringBase, esquema.Esquema);
        });

        return servicios.BuildServiceProvider(
            new ServiceProviderOptions
            {
                ValidateScopes = true
            });
    }

    private static async Task RegistrarMensajeAsync(
        IServiceProvider proveedor,
        string identificadorExterno)
    {
        using IServiceScope alcance = proveedor.CreateScope();
        MensajeriaContextoDB contexto = alcance.ServiceProvider
            .GetRequiredService<MensajeriaContextoDB>();
        string cuenta = $"cuenta_{identificadorExterno}";
        DAOCanalComunicacion canal = await contexto.CanalesComunicacion
            .SingleAsync(canalActual => canalActual.Canal == "whatsapp");

        contexto.CuentasCanal.Add(new DAOCuentaCanal
        {
            IDCanalComunicacion = canal.ID,
            Cuenta = cuenta,
            Descripcion = cuenta,
            Activa = true
        });
        await contexto.SaveChangesAsync();

        IRegistrarMensajeEntranteAplicacion registrar = alcance.ServiceProvider
            .GetRequiredService<IRegistrarMensajeEntranteAplicacion>();
        DTORegistrarMensajeEntranteRespuesta respuesta = await registrar.EjecutarAsync(
            new DTORegistrarMensajeEntranteSolicitud
            {
                Mensaje = new DTOMensajeEntrante
                {
                    Canal = "whatsapp",
                    Cuenta = cuenta,
                    IdentificadorParticipante = "3001234567",
                    TipoParticipante = "telefono",
                    TipoMensaje = "texto",
                    TelefonoOrigen = "3001234567",
                    TelefonoDestino = "6011234567",
                    Contenido = "mensaje de dos hosts",
                    IdentificadorExternoMensaje = identificadorExterno,
                    FechaMensaje = DateTime.Now
                }
            },
            CancellationToken.None);

        Assert.True(respuesta.Registrado);
    }

    private static Task<long> ContarMensajesAsync(
        MotorBaseDatosMigracion motor,
        EsquemaPruebaMensajeria esquema,
        string identificadorExterno)
    {
        string mensajes = MigracionesPrueba.Calificado(
            motor,
            esquema.Esquema,
            "per_mensajes");

        return MigracionesPrueba.EscalarAsync(
            motor,
            esquema.ConnectionStringBase,
            $"SELECT COUNT(*) FROM {mensajes} WHERE identificador_externo_mensaje = @identificador;",
            ("identificador", identificadorExterno));
    }
}
