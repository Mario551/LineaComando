using AplicacionTest.Infraestructura;
using Microsoft.EntityFrameworkCore;
using PER.Mensajeria.Aplicacion.Notificacion;
using PER.Mensajeria.Core.Notificacion;
using PER.Mensajeria.Datos.Contexto;
using PER.Mensajeria.Datos.UnitOfWork;
using PER.Mensajeria.Entidad.DAO;

namespace AplicacionTest;

public class RegistroNotificacionAdministradorTest
{
    [SkippableTheory]
    [MemberData(nameof(BaseDatosPrueba.Motores), MemberType = typeof(BaseDatosPrueba))]
    public async Task RegistrarNotificacion_DebeGuardarPendienteConDatosOrdenados(
        MotorBaseDatosPrueba motor)
    {
        await using BaseDatosPrueba baseDatos = await BaseDatosPrueba.CrearAsync(motor);
        DateTime fechaCreacion = new(2026, 10, 29, 10, 30, 0, DateTimeKind.Unspecified);
        long idNotificacion;

        await using (MensajeriaContextoDB contexto = baseDatos.CrearContexto())
        {
            RegistroNotificacionAdministrador registro = new(new UnitOfWork(contexto));

            idNotificacion = await registro.RegistrarAsync(
                new SolicitudRegistroNotificacionAdministrador
                {
                    Tipo = "mensaje_no_soportado",
                    Resumen = "Mensaje no soportado",
                    FechaCreacion = fechaCreacion,
                    Datos =
                    [
                        new DatoNotificacionAdministrador("tipoMensaje", "audio"),
                        new DatoNotificacionAdministrador("motivo", "sin soporte")
                    ]
                },
                CancellationToken.None);
        }

        await using MensajeriaContextoDB consulta = baseDatos.CrearContexto();
        DAONotificacionAdministrador notificacion = await consulta
            .NotificacionesAdministrador
            .AsNoTracking()
            .Include(notificacionActual => notificacionActual.Datos)
            .SingleAsync(notificacionActual => notificacionActual.ID == idNotificacion);

        Assert.Equal("mensaje_no_soportado", notificacion.IDTipoNotificacionAdministrador);
        Assert.Equal("pendiente", notificacion.IDEstadoNotificacionAdministrador);
        Assert.Equal("Mensaje no soportado", notificacion.Resumen);
        Assert.Equal(fechaCreacion, notificacion.FechaCreacion);
        Assert.Equal(0, notificacion.Intentos);
        Assert.Null(notificacion.FechaEnvio);
        Assert.Null(notificacion.UltimoError);

        Assert.Equal(
            [(0, "tipoMensaje", "audio"), (1, "motivo", "sin soporte")],
            notificacion.Datos
                .OrderBy(dato => dato.Orden)
                .Select(dato => (dato.Orden, dato.Clave, dato.Valor)));
    }
}
