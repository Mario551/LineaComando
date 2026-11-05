using AplicacionTest.Infraestructura;
using Microsoft.EntityFrameworkCore;
using PER.Mensajeria.Aplicacion.RegistrarMensajeSalida;
using PER.Mensajeria.Datos.Contexto;
using PER.Mensajeria.Entidad.DAO;
using PER.Mensajeria.Entidad.DTO;

namespace AplicacionTest;

public class RegistrarMensajeSalidaAplicacionTest
{
    [SkippableTheory]
    [MemberData(nameof(BaseDatosPrueba.Motores), MemberType = typeof(BaseDatosPrueba))]
    public async Task EjecutarAsync_MensajeSalida_DebeCrearMensajeSalidaYEnvioPendiente(MotorBaseDatosPrueba motor)
    {
        await using BaseDatosPrueba baseDatos = await BaseDatosPrueba.CrearAsync(motor);
        (DAOCuentaCanal cuenta, DAOConversacion conversacion, DAOLineaConversacion linea) = await baseDatos.CrearConversacionAsync($"cuenta_{Guid.NewGuid():N}");
        IRegistrarMensajeSalidaAplicacion aplicacion = CrearAplicacion(baseDatos);
        SolicitudRegistrarMensajeSalida solicitud = CrearSolicitud(conversacion.ID, linea.ID);

        ResultadoRegistrarMensajeSalida respuesta = await aplicacion.EjecutarAsync(solicitud, CancellationToken.None);

        await using MensajeriaContextoDB contexto = baseDatos.CrearContexto();
        DAOMensaje mensaje = await contexto.Mensajes.SingleAsync();
        DAOEnvioMensaje envio = await contexto.EnviosMensaje.SingleAsync();

        Assert.True(respuesta.Registrado);
        Assert.Equal(mensaje.ID, respuesta.IDMensaje);
        Assert.Equal(envio.ID, respuesta.IDEnvioMensaje);
        Assert.Equal(linea.ID, mensaje.IDLineaConversacion);
        Assert.Equal("salida", mensaje.IDDireccionMensaje);
        Assert.Equal("pendiente", envio.IDEstadoEnvioMensaje);
    }

    [SkippableTheory]
    [MemberData(nameof(BaseDatosPrueba.Motores), MemberType = typeof(BaseDatosPrueba))]
    public async Task EjecutarAsync_LineaNoPerteneceAConversacion_DebeFallar(MotorBaseDatosPrueba motor)
    {
        await using BaseDatosPrueba baseDatos = await BaseDatosPrueba.CrearAsync(motor);
        (DAOCuentaCanal primeraCuenta, DAOConversacion conversacion, DAOLineaConversacion primeraLinea) = await baseDatos.CrearConversacionAsync($"cuenta_{Guid.NewGuid():N}");
        (DAOCuentaCanal segundaCuenta, DAOConversacion segundaConversacion, DAOLineaConversacion lineaAjena) = await baseDatos.CrearConversacionAsync($"cuenta_{Guid.NewGuid():N}");
        IRegistrarMensajeSalidaAplicacion aplicacion = CrearAplicacion(baseDatos);
        SolicitudRegistrarMensajeSalida solicitud = CrearSolicitud(conversacion.ID, lineaAjena.ID);

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            aplicacion.EjecutarAsync(solicitud, CancellationToken.None));

        await using MensajeriaContextoDB contexto = baseDatos.CrearContexto();
        Assert.Empty(await contexto.Mensajes.ToListAsync());
        Assert.Empty(await contexto.EnviosMensaje.ToListAsync());
    }

    [SkippableTheory]
    [MemberData(nameof(BaseDatosPrueba.Motores), MemberType = typeof(BaseDatosPrueba))]
    public async Task RegistrarMensajeSalida_Botones_DebePersistirEnUnaTransaccion(
        MotorBaseDatosPrueba motor)
    {
        await using BaseDatosPrueba baseDatos = await BaseDatosPrueba.CrearAsync(motor);
        (DAOCuentaCanal _, DAOConversacion conversacion, DAOLineaConversacion linea) =
            await baseDatos.CrearConversacionAsync($"cuenta_{Guid.NewGuid():N}");
        IRegistrarMensajeSalidaAplicacion aplicacion = CrearAplicacion(baseDatos);
        SolicitudRegistrarMensajeSalida solicitud = CrearSolicitud(conversacion.ID, linea.ID);
        solicitud.TipoMensaje = "botones";
        solicitud.Contenido = "¿Confirmas el pedido?";
        solicitud.Interactivo = new InteractivoRegistrarMensajeSalida
        {
            Encabezado = "Pedido",
            Pie = "Gracias"
        };
        solicitud.Opciones =
        [
            new OpcionRegistrarMensajeSalida { Orden = 1, Identificador = "si", Titulo = "Si" },
            new OpcionRegistrarMensajeSalida { Orden = 2, Identificador = "no", Titulo = "No" },
            new OpcionRegistrarMensajeSalida { Orden = 3, Identificador = "quizas", Titulo = "Quizas" }
        ];

        ResultadoRegistrarMensajeSalida respuesta = await aplicacion.EjecutarAsync(
            solicitud,
            CancellationToken.None);

        await using MensajeriaContextoDB contexto = baseDatos.CrearContexto();
        DAOMensaje mensaje = await contexto.Mensajes.SingleAsync();
        DAOMensajeInteractivo interactivo = await contexto.MensajesInteractivos.SingleAsync();
        List<DAOOpcionMensaje> opciones = await contexto.OpcionesMensaje
            .OrderBy(opcion => opcion.Orden)
            .ToListAsync();
        DAOEnvioMensaje envio = await contexto.EnviosMensaje.SingleAsync();

        Assert.True(respuesta.Registrado);
        Assert.Equal(mensaje.ID, respuesta.IDMensaje);
        Assert.Equal(envio.ID, respuesta.IDEnvioMensaje);
        Assert.Equal("botones", mensaje.IDTipoMensaje);
        Assert.Equal(mensaje.ID, interactivo.IDMensaje);
        Assert.Equal("Pedido", interactivo.Encabezado);
        Assert.Equal("Gracias", interactivo.Pie);
        Assert.Equal(["si", "no", "quizas"], opciones.Select(opcion => opcion.Identificador));
        Assert.Equal([1, 2, 3], opciones.Select(opcion => opcion.Orden));
        Assert.Equal("pendiente", envio.IDEstadoEnvioMensaje);
    }

    [SkippableTheory]
    [MemberData(nameof(BaseDatosPrueba.Motores), MemberType = typeof(BaseDatosPrueba))]
    public async Task RegistrarMensajeSalida_Lista_DebeGuardarSecciones(
        MotorBaseDatosPrueba motor)
    {
        await using BaseDatosPrueba baseDatos = await BaseDatosPrueba.CrearAsync(motor);
        (DAOCuentaCanal _, DAOConversacion conversacion, DAOLineaConversacion linea) =
            await baseDatos.CrearConversacionAsync($"cuenta_{Guid.NewGuid():N}");
        IRegistrarMensajeSalidaAplicacion aplicacion = CrearAplicacion(baseDatos);
        SolicitudRegistrarMensajeSalida solicitud = CrearSolicitud(conversacion.ID, linea.ID);
        solicitud.TipoMensaje = "lista";
        solicitud.Contenido = "Elige una opcion";
        solicitud.Interactivo = new InteractivoRegistrarMensajeSalida
        {
            TextoBoton = "Ver opciones"
        };
        solicitud.Opciones =
        [
            new OpcionRegistrarMensajeSalida
            {
                Orden = 1,
                Seccion = "Bebidas",
                Identificador = "cafe",
                Titulo = "Cafe",
                Descripcion = "Solo"
            },
            new OpcionRegistrarMensajeSalida
            {
                Orden = 2,
                Seccion = "Postres",
                Identificador = "tarta",
                Titulo = "Tarta",
                Descripcion = "De queso"
            }
        ];

        await aplicacion.EjecutarAsync(solicitud, CancellationToken.None);

        await using MensajeriaContextoDB contexto = baseDatos.CrearContexto();
        DAOMensajeInteractivo interactivo = await contexto.MensajesInteractivos.SingleAsync();
        List<DAOOpcionMensaje> opciones = await contexto.OpcionesMensaje
            .OrderBy(opcion => opcion.Orden)
            .ToListAsync();

        Assert.Equal("Ver opciones", interactivo.TextoBoton);
        Assert.Equal(["Bebidas", "Postres"], opciones.Select(opcion => opcion.Seccion));
        Assert.Equal(["cafe", "tarta"], opciones.Select(opcion => opcion.Identificador));
        Assert.Equal(["Solo", "De queso"], opciones.Select(opcion => opcion.Descripcion));
    }

    [SkippableTheory]
    [MemberData(nameof(BaseDatosPrueba.Motores), MemberType = typeof(BaseDatosPrueba))]
    public async Task RegistrarMensajeSalida_Contacto_DebeGuardarDatosYDirecciones(
        MotorBaseDatosPrueba motor)
    {
        await using BaseDatosPrueba baseDatos = await BaseDatosPrueba.CrearAsync(motor);
        (DAOCuentaCanal _, DAOConversacion conversacion, DAOLineaConversacion linea) =
            await baseDatos.CrearConversacionAsync($"cuenta_{Guid.NewGuid():N}");
        IRegistrarMensajeSalidaAplicacion aplicacion = CrearAplicacion(baseDatos);
        SolicitudRegistrarMensajeSalida solicitud = CrearSolicitud(conversacion.ID, linea.ID);
        solicitud.TipoMensaje = "contacto";
        solicitud.Contactos =
        [
            new DTOContactoMensaje
            {
                Orden = 1,
                NombreFormateado = "Ana Perez",
                Nombres = "Ana",
                Apellidos = "Perez",
                Datos =
                [
                    new DTODatoContactoMensaje
                    {
                        Tipo = "telefono",
                        Orden = 1,
                        Valor = "+34600111222",
                        IdentificadorWhatsApp = "wa-ana"
                    },
                    new DTODatoContactoMensaje
                    {
                        Tipo = "email",
                        Orden = 2,
                        Valor = "ana@example.com"
                    }
                ],
                Direcciones =
                [
                    new DTODireccionContactoMensaje
                    {
                        Orden = 1,
                        Etiqueta = "Casa",
                        Calle = "Calle Mayor 1",
                        Ciudad = "Madrid",
                        CodigoPostal = "28001",
                        Pais = "ES"
                    }
                ]
            }
        ];

        ResultadoRegistrarMensajeSalida respuesta = await aplicacion.EjecutarAsync(
            solicitud,
            CancellationToken.None);

        await using MensajeriaContextoDB contexto = baseDatos.CrearContexto();
        DAOContacto contacto = await contexto.Contactos
            .Include(contactoActual => contactoActual.Datos)
            .Include(contactoActual => contactoActual.Direcciones)
            .SingleAsync();

        Assert.Equal(respuesta.IDMensaje, contacto.IDMensaje);
        Assert.Equal("Ana Perez", contacto.NombreFormateado);
        Assert.Equal(["telefono", "email"], contacto.Datos.OrderBy(dato => dato.Orden).Select(dato => dato.IDTipoDatoContacto));
        Assert.Equal("+34600111222", contacto.Datos.Single(dato => dato.IDTipoDatoContacto == "telefono").Valor);
        Assert.Equal("wa-ana", contacto.Datos.Single(dato => dato.IDTipoDatoContacto == "telefono").IdentificadorWhatsapp);
        DAODireccionContacto direccion = Assert.Single(contacto.Direcciones);
        Assert.Equal("Calle Mayor 1", direccion.Calle);
        Assert.Equal("Madrid", direccion.Ciudad);
        Assert.Equal("28001", direccion.CodigoPostal);
    }

    [SkippableTheory]
    [MemberData(nameof(BaseDatosPrueba.Motores), MemberType = typeof(BaseDatosPrueba))]
    public async Task RegistrarMensajeSalida_FallaOpciones_NoDebeDejarMensaje(
        MotorBaseDatosPrueba motor)
    {
        await using BaseDatosPrueba baseDatos = await BaseDatosPrueba.CrearAsync(motor);
        (DAOCuentaCanal _, DAOConversacion conversacion, DAOLineaConversacion linea) =
            await baseDatos.CrearConversacionAsync($"cuenta_{Guid.NewGuid():N}");
        IRegistrarMensajeSalidaAplicacion aplicacion = CrearAplicacion(baseDatos);
        SolicitudRegistrarMensajeSalida solicitud = CrearSolicitud(conversacion.ID, linea.ID);
        solicitud.TipoMensaje = "botones";
        solicitud.Interactivo = new InteractivoRegistrarMensajeSalida();
        solicitud.Opciones =
        [
            new OpcionRegistrarMensajeSalida { Orden = 1, Identificador = "repetido", Titulo = "Uno" },
            new OpcionRegistrarMensajeSalida { Orden = 2, Identificador = "repetido", Titulo = "Dos" }
        ];

        await Assert.ThrowsAnyAsync<Exception>(() =>
            aplicacion.EjecutarAsync(solicitud, CancellationToken.None));

        await using MensajeriaContextoDB contexto = baseDatos.CrearContexto();
        Assert.Empty(await contexto.Mensajes.ToListAsync());
        Assert.Empty(await contexto.EnviosMensaje.ToListAsync());
        Assert.Empty(await contexto.MensajesInteractivos.ToListAsync());
        Assert.Empty(await contexto.OpcionesMensaje.ToListAsync());
    }

    private static IRegistrarMensajeSalidaAplicacion CrearAplicacion(BaseDatosPrueba baseDatos)
    {
        return new RegistrarMensajeSalidaAplicacion(new UnitOfWorkFactoryPrueba(baseDatos));
    }

    private static SolicitudRegistrarMensajeSalida CrearSolicitud(long idConversacion, long idLineaConversacion)
    {
        return new SolicitudRegistrarMensajeSalida
        {
            IDConversacion = idConversacion,
            IDLineaConversacion = idLineaConversacion,
            TipoMensaje = "texto",
            Contenido = "respuesta",
            FechaMensaje = DateTime.Now
        };
    }
}
