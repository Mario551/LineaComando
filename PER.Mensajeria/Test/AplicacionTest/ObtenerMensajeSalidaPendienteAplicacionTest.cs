using AplicacionTest.Infraestructura;
using Microsoft.EntityFrameworkCore;
using PER.Mensajeria.Aplicacion.ObtenerMensajeSalidaPendiente;
using PER.Mensajeria.Datos.Contexto;
using PER.Mensajeria.Datos.UnitOfWork;
using PER.Mensajeria.Entidad.DAO;
using PER.Mensajeria.Entidad.DTO;

namespace AplicacionTest;

public class ObtenerMensajeSalidaPendienteAplicacionTest
{
    [SkippableTheory]
    [MemberData(nameof(BaseDatosPrueba.Motores), MemberType = typeof(BaseDatosPrueba))]
    public async Task EjecutarAsync_EnvioPendiente_DebeReconstruirContratoExterno(
        MotorBaseDatosPrueba motor)
    {
        await using BaseDatosPrueba baseDatos = await BaseDatosPrueba.CrearAsync(motor);
        (DAOConversacion conversacion, DAOLineaConversacion linea, DAOMensaje mensaje, DAOEnvioMensaje envio) =
            await baseDatos.CrearEnvioPendienteAsync();
        await using MensajeriaContextoDB contexto = baseDatos.CrearContexto();
        IUnitOfWork unitOfWork = new UnitOfWork(contexto);
        IObtenerMensajeSalidaPendienteAplicacion aplicacion =
            new ObtenerMensajeSalidaPendienteAplicacion(unitOfWork);

        DTOEnvioMensajePendiente? resultado = await aplicacion.EjecutarAsync(
            envio.ID,
            CancellationToken.None);

        Assert.NotNull(resultado);
        Assert.Equal(envio.ID, resultado.IDEnvioMensaje);
        Assert.Equal("whatsapp", resultado.Canal);
        Assert.False(string.IsNullOrWhiteSpace(resultado.Cuenta));
        Assert.Equal("telefono", resultado.TipoDestinatario);
        Assert.Equal("3001234567", resultado.IdentificadorDestinatario);
        Assert.Equal(conversacion.ID, resultado.Mensaje.IDConversacion);
        Assert.Equal(linea.ID, resultado.Mensaje.IDLineaConversacion);
        Assert.Equal(mensaje.Contenido, resultado.Mensaje.Contenido);
        Assert.Equal(mensaje.FechaMensaje, resultado.Mensaje.FechaMensaje);
    }

    [SkippableTheory]
    [MemberData(nameof(BaseDatosPrueba.Motores), MemberType = typeof(BaseDatosPrueba))]
    public async Task EjecutarAsync_EnvioTerminal_DebeRetornarNull(
        MotorBaseDatosPrueba motor)
    {
        await using BaseDatosPrueba baseDatos = await BaseDatosPrueba.CrearAsync(motor);
        (DAOConversacion _, DAOLineaConversacion _, DAOMensaje _, DAOEnvioMensaje envio) =
            await baseDatos.CrearEnvioPendienteAsync();

        await using (MensajeriaContextoDB preparacion = baseDatos.CrearContexto())
        {
            DAOEnvioMensaje envioActual = await preparacion.EnviosMensaje.FindAsync(envio.ID)
                ?? throw new InvalidOperationException("No se encontro el envio.");
            envioActual.IDEstadoEnvioMensaje = "enviado";
            envioActual.FechaEnviado = DateTime.Now;
            await preparacion.SaveChangesAsync();
        }

        await using MensajeriaContextoDB contexto = baseDatos.CrearContexto();
        IObtenerMensajeSalidaPendienteAplicacion aplicacion =
            new ObtenerMensajeSalidaPendienteAplicacion(new UnitOfWork(contexto));

        DTOEnvioMensajePendiente? resultado = await aplicacion.EjecutarAsync(
            envio.ID,
            CancellationToken.None);

        Assert.Null(resultado);
    }

    [SkippableTheory]
    [MemberData(nameof(BaseDatosPrueba.Motores), MemberType = typeof(BaseDatosPrueba))]
    public async Task EjecutarAsync_SinDestinatarioActivo_DebeFallarAntesDelEnvio(
        MotorBaseDatosPrueba motor)
    {
        await using BaseDatosPrueba baseDatos = await BaseDatosPrueba.CrearAsync(motor);
        (DAOConversacion conversacion, DAOLineaConversacion _, DAOMensaje _, DAOEnvioMensaje envio) =
            await baseDatos.CrearEnvioPendienteAsync();

        await using (MensajeriaContextoDB preparacion = baseDatos.CrearContexto())
        {
            DAOConversacionParticipante relacion = await preparacion
                .ConversacionesParticipantes
                .SingleAsync(actual => actual.IDConversacion == conversacion.ID);
            relacion.Activo = false;
            await preparacion.SaveChangesAsync();
        }

        await using MensajeriaContextoDB contexto = baseDatos.CrearContexto();
        IObtenerMensajeSalidaPendienteAplicacion aplicacion =
            new ObtenerMensajeSalidaPendienteAplicacion(new UnitOfWork(contexto));

        InvalidOperationException excepcion = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            aplicacion.EjecutarAsync(envio.ID, CancellationToken.None));

        Assert.Contains(
            "exactamente un participante",
            excepcion.Message,
            StringComparison.OrdinalIgnoreCase);
    }

    [SkippableTheory]
    [MemberData(nameof(BaseDatosPrueba.Motores), MemberType = typeof(BaseDatosPrueba))]
    public async Task EjecutarAsync_DosDestinatariosActivos_DebeFallarAntesDelEnvio(
        MotorBaseDatosPrueba motor)
    {
        await using BaseDatosPrueba baseDatos = await BaseDatosPrueba.CrearAsync(motor);
        (DAOConversacion conversacion, DAOLineaConversacion _, DAOMensaje _, DAOEnvioMensaje envio) =
            await baseDatos.CrearEnvioPendienteAsync();

        await using (MensajeriaContextoDB preparacion = baseDatos.CrearContexto())
        {
            DAOParticipanteConversacion participante = new()
            {
                IDTipoParticipanteConversacion = "telefono",
                IdentificadorParticipante = "3007654321"
            };
            preparacion.ParticipantesConversacion.Add(participante);
            await preparacion.SaveChangesAsync();
            preparacion.ConversacionesParticipantes.Add(new DAOConversacionParticipante
            {
                IDConversacion = conversacion.ID,
                IDParticipanteConversacion = participante.ID,
                FechaUnion = DateTime.Now,
                Activo = true
            });
            await preparacion.SaveChangesAsync();
        }

        await using MensajeriaContextoDB contexto = baseDatos.CrearContexto();
        IObtenerMensajeSalidaPendienteAplicacion aplicacion =
            new ObtenerMensajeSalidaPendienteAplicacion(new UnitOfWork(contexto));

        InvalidOperationException excepcion = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            aplicacion.EjecutarAsync(envio.ID, CancellationToken.None));

        Assert.Contains(
            "exactamente un participante",
            excepcion.Message,
            StringComparison.OrdinalIgnoreCase);
    }

    [SkippableTheory]
    [MemberData(nameof(BaseDatosPrueba.Motores), MemberType = typeof(BaseDatosPrueba))]
    public async Task ObtenerMensajeSalidaPendiente_DebeCargarOpcionesEnOrden(
        MotorBaseDatosPrueba motor)
    {
        await using BaseDatosPrueba baseDatos = await BaseDatosPrueba.CrearAsync(motor);
        (DAOConversacion _, DAOLineaConversacion _, DAOMensaje mensaje, DAOEnvioMensaje envio) =
            await baseDatos.CrearEnvioPendienteAsync();

        await using (MensajeriaContextoDB preparacion = baseDatos.CrearContexto())
        {
            DAOMensaje mensajeActual = await preparacion.Mensajes.SingleAsync(mensajeCreado => mensajeCreado.ID == mensaje.ID);
            mensajeActual.IDTipoMensaje = "lista";
            mensajeActual.Contenido = "Elige una opcion";
            preparacion.MensajesInteractivos.Add(new DAOMensajeInteractivo
            {
                IDMensaje = mensaje.ID,
                Encabezado = "Carta",
                Pie = "Gracias",
                TextoBoton = "Ver opciones"
            });
            preparacion.OpcionesMensaje.AddRange(
                new DAOOpcionMensaje
                {
                    IDMensaje = mensaje.ID,
                    Orden = 3,
                    Seccion = "Postres",
                    Identificador = "tarta",
                    Titulo = "Tarta"
                },
                new DAOOpcionMensaje
                {
                    IDMensaje = mensaje.ID,
                    Orden = 1,
                    Seccion = "Bebidas",
                    Identificador = "cafe",
                    Titulo = "Cafe",
                    Descripcion = "Solo"
                },
                new DAOOpcionMensaje
                {
                    IDMensaje = mensaje.ID,
                    Orden = 2,
                    Seccion = "Bebidas",
                    Identificador = "te",
                    Titulo = "Te"
                });
            await preparacion.SaveChangesAsync();
        }

        await using MensajeriaContextoDB contexto = baseDatos.CrearContexto();
        IObtenerMensajeSalidaPendienteAplicacion aplicacion =
            new ObtenerMensajeSalidaPendienteAplicacion(new UnitOfWork(contexto));

        DTOEnvioMensajePendiente? resultado = await aplicacion.EjecutarAsync(
            envio.ID,
            CancellationToken.None);

        Assert.NotNull(resultado);
        Assert.NotNull(resultado.Mensaje.Interactivo);
        Assert.Equal("Carta", resultado.Mensaje.Interactivo.Encabezado);
        Assert.Equal("Gracias", resultado.Mensaje.Interactivo.Pie);
        Assert.Equal("Ver opciones", resultado.Mensaje.Interactivo.TextoBoton);
        Assert.Equal(["cafe", "te", "tarta"], resultado.Mensaje.Opciones.Select(opcion => opcion.Identificador));
        Assert.Equal([1, 2, 3], resultado.Mensaje.Opciones.Select(opcion => opcion.Orden));
        Assert.Equal(["Bebidas", "Bebidas", "Postres"], resultado.Mensaje.Opciones.Select(opcion => opcion.Seccion));
        Assert.Equal("Solo", resultado.Mensaje.Opciones[0].Descripcion);
    }

    [SkippableTheory]
    [MemberData(nameof(BaseDatosPrueba.Motores), MemberType = typeof(BaseDatosPrueba))]
    public async Task ObtenerMensajeSalidaPendiente_DebeCargarContacto(
        MotorBaseDatosPrueba motor)
    {
        await using BaseDatosPrueba baseDatos = await BaseDatosPrueba.CrearAsync(motor);
        (DAOConversacion _, DAOLineaConversacion _, DAOMensaje mensaje, DAOEnvioMensaje envio) =
            await baseDatos.CrearEnvioPendienteAsync();

        await using (MensajeriaContextoDB preparacion = baseDatos.CrearContexto())
        {
            DAOMensaje mensajeActual = await preparacion.Mensajes.SingleAsync(mensajeCreado => mensajeCreado.ID == mensaje.ID);
            mensajeActual.IDTipoMensaje = "contacto";
            preparacion.Contactos.Add(new DAOContacto
            {
                IDMensaje = mensaje.ID,
                Orden = 1,
                NombreFormateado = "Ana Perez",
                Nombres = "Ana",
                Datos =
                [
                    new DAODatoContacto
                    {
                        IDTipoDatoContacto = "telefono",
                        Orden = 1,
                        Valor = "+34600111222",
                        IdentificadorWhatsapp = "wa-ana"
                    },
                    new DAODatoContacto
                    {
                        IDTipoDatoContacto = "email",
                        Orden = 2,
                        Valor = "ana@example.com"
                    }
                ],
                Direcciones =
                [
                    new DAODireccionContacto
                    {
                        Orden = 1,
                        Etiqueta = "Casa",
                        Calle = "Calle Mayor 1",
                        Ciudad = "Madrid",
                        CodigoPostal = "28001"
                    }
                ]
            });
            await preparacion.SaveChangesAsync();
        }

        await using MensajeriaContextoDB contexto = baseDatos.CrearContexto();
        IObtenerMensajeSalidaPendienteAplicacion aplicacion =
            new ObtenerMensajeSalidaPendienteAplicacion(new UnitOfWork(contexto));

        DTOEnvioMensajePendiente? resultado = await aplicacion.EjecutarAsync(
            envio.ID,
            CancellationToken.None);

        Assert.NotNull(resultado);
        DTOContactoMensaje contacto = Assert.Single(resultado.Mensaje.Contactos);
        Assert.Equal("Ana Perez", contacto.NombreFormateado);
        Assert.Equal("Ana", contacto.Nombres);
        Assert.Equal(["telefono", "email"], contacto.Datos.Select(dato => dato.Tipo));
        Assert.Equal("+34600111222", contacto.Datos[0].Valor);
        Assert.Equal("wa-ana", contacto.Datos[0].IdentificadorWhatsApp);
        DTODireccionContactoMensaje direccion = Assert.Single(contacto.Direcciones);
        Assert.Equal("Casa", direccion.Etiqueta);
        Assert.Equal("Calle Mayor 1", direccion.Calle);
        Assert.Equal("Madrid", direccion.Ciudad);
        Assert.Equal("28001", direccion.CodigoPostal);
    }
}
