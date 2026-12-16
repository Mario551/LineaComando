using System.Collections.Concurrent;
using System.Net;
using System.Text;
using System.Text.Json;
using BuilderTest.Infraestructura;
using Comun;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using PER.Comandos.Tipos.Resultado;
using PER.Mensajeria.API.Comunicacion;
using PER.Mensajeria.API.Infobip;
using PER.Mensajeria.Aplicacion.Contexto;
using PER.Mensajeria.Aplicacion.Contexto.EjecucionComando;
using PER.Mensajeria.Aplicacion.Contexto.Salida;
using PER.Mensajeria.Aplicacion.Notificacion;
using PER.Mensajeria.Builder;
using PER.Mensajeria.Builder.Worker;
using PER.Mensajeria.Core.Comandos;
using PER.Mensajeria.Core.Constante;
using PER.Mensajeria.Core.Notificacion;
using PER.Mensajeria.Datos.Contexto;
using PER.Mensajeria.Datos.Migraciones;
using PER.Mensajeria.Entidad.DAO;
using PER.Mensajeria.Entidad.Infobip.DAO;
using PER.Mensajeria.Entidad.Infobip.DTO;
using PER.Mensajeria.Servicio.Orquestador;

namespace BuilderTest;

/// <summary>
/// Pruebas E2E de la salida interactiva de la fase 4: la IA simulada responde con
/// botones, lista o contacto, el adaptador de Infobip simulado acepta el envío y la
/// respuesta del usuario queda enlazada con la pregunta y con la opción elegida.
/// </summary>
public class IntegracionSalidaInteractivaInfobipTest
{
    private const string Remitente = "573163432479";
    private const string PreguntaBotones = "¿Confirmas la cita del martes?";
    private const string PreguntaLista = "¿Qué día prefieres?";
    private const string DescripcionLunes = "10:00 y 15:00";

    private static readonly TimeSpan EsperaMaxima = TimeSpan.FromSeconds(40);
    private static readonly TimeSpan IntervaloSondeo = TimeSpan.FromMilliseconds(100);

    public static IEnumerable<object[]> Motores
    {
        get
        {
            yield return [MotorBaseDatosMigracion.PostgreSql];
            yield return [MotorBaseDatosMigracion.SqlServer];
        }
    }

    [SkippableTheory]
    [MemberData(nameof(Motores))]
    public async Task Botones_IdaYVuelta_DebeEnlazarRespuestaConOpcion(
        MotorBaseDatosMigracion motor)
    {
        string messageIdBotones = $"infobip-botones-{Guid.NewGuid():N}";
        string messageIdRespuesta = $"infobip-respuesta-boton-{Guid.NewGuid():N}";
        await using EscenarioSalidaInteractivaPrueba escenario =
            await EscenarioSalidaInteractivaPrueba.CrearAsync(
                motor,
                null,
                [messageIdBotones],
                CrearRespuestaBotones());
        using CancellationTokenSource timeout = new(EsperaMaxima);

        try
        {
            await escenario.IniciarAsync(timeout.Token);

            await escenario.Receptor.RecibirAsync(
                CrearWebhookTexto(
                    escenario.Cuenta,
                    $"infobip-pregunta-{Guid.NewGuid():N}",
                    "¿tienen cita?"),
                timeout.Token);
            DAOMensaje mensajeBotones = await escenario.EsperarMensajeSalidaAsync(
                TipoMensajeConstante.Botones,
                timeout.Token);

            Assert.Equal(
                messageIdBotones,
                mensajeBotones.IdentificadorExternoMensaje);
            Assert.Equal(PreguntaBotones, mensajeBotones.Contenido);

            PeticionHttpInfobipPrueba peticion = Assert.Single(
                escenario.Http.Peticiones,
                peticionActual => peticionActual.Ruta
                    == "/whatsapp/1/message/interactive/buttons");
            using JsonDocument cuerpo = JsonDocument.Parse(peticion.Cuerpo);
            JsonElement botones = cuerpo.RootElement
                .GetProperty("content")
                .GetProperty("action")
                .GetProperty("buttons");
            Assert.Collection(
                botones.EnumerateArray(),
                boton =>
                {
                    Assert.Equal("REPLY", boton.GetProperty("type").GetString());
                    Assert.Equal("si", boton.GetProperty("id").GetString());
                    Assert.Equal("Sí", boton.GetProperty("title").GetString());
                },
                boton =>
                {
                    Assert.Equal("REPLY", boton.GetProperty("type").GetString());
                    Assert.Equal("no", boton.GetProperty("id").GetString());
                    Assert.Equal("No", boton.GetProperty("title").GetString());
                });
            Assert.All(
                botones.EnumerateArray(),
                boton => Assert.InRange(
                    boton.GetProperty("title").GetString()!.Length,
                    1,
                    20));

            await escenario.Receptor.RecibirAsync(
                CrearWebhookBoton(
                    escenario.Cuenta,
                    messageIdRespuesta,
                    "si",
                    "Sí",
                    mensajeBotones.IdentificadorExternoMensaje!),
                timeout.Token);
            SolicitudIaPrueba segundaSolicitud = await escenario
                .EsperarSolicitudIaAsync(2, timeout.Token);
            DAOMensaje mensajeEntrante = await escenario.EsperarMensajeEntradaAsync(
                messageIdRespuesta,
                timeout.Token);

            Assert.Equal(
                "Eligió «Sí» (id: si) a la pregunta: «¿Confirmas la cita del martes?»",
                ObtenerTextoEntrada(segundaSolicitud, mensajeEntrante.ID));
            Assert.Equal(mensajeBotones.ID, mensajeEntrante.IDMensajeReferido);

            using IServiceScope alcance = escenario.CrearAlcance();
            MensajeriaContextoDB contexto = alcance.ServiceProvider
                .GetRequiredService<MensajeriaContextoDB>();
            DAORespuestaInteractivaMensaje respuesta = await contexto
                .RespuestasInteractivasMensaje
                .AsNoTracking()
                .SingleAsync(
                    respuestaActual => respuestaActual.IDMensaje == mensajeEntrante.ID,
                    timeout.Token);
            DAOOpcionMensaje opcion = await contexto.OpcionesMensaje
                .AsNoTracking()
                .SingleAsync(
                    opcionActual => opcionActual.IDMensaje == mensajeBotones.ID
                        && opcionActual.Identificador == "si",
                    timeout.Token);

            Assert.Equal(opcion.ID, respuesta.IDOpcionMensaje);
            Assert.Equal("si", respuesta.IdentificadorOpcion);
            Assert.Equal("Sí", respuesta.TituloOpcion);
            Assert.Empty(escenario.Pasarela.Recibidas);

            escenario.RegistroLogger.AssertSinErrores();
        }
        finally
        {
            await escenario.DetenerAsync();
        }
    }

    [SkippableTheory]
    [MemberData(nameof(Motores))]
    public async Task Lista_IdaYVuelta_DebeEnlazarRespuestaConOpcion(
        MotorBaseDatosMigracion motor)
    {
        string messageIdLista = $"infobip-lista-{Guid.NewGuid():N}";
        string messageIdRespuesta = $"infobip-respuesta-lista-{Guid.NewGuid():N}";
        await using EscenarioSalidaInteractivaPrueba escenario =
            await EscenarioSalidaInteractivaPrueba.CrearAsync(
                motor,
                null,
                [messageIdLista],
                CrearRespuestaLista());
        using CancellationTokenSource timeout = new(EsperaMaxima);

        try
        {
            await escenario.IniciarAsync(timeout.Token);

            await escenario.Receptor.RecibirAsync(
                CrearWebhookTexto(
                    escenario.Cuenta,
                    $"infobip-pregunta-{Guid.NewGuid():N}",
                    "¿qué días tienen?"),
                timeout.Token);
            DAOMensaje mensajeLista = await escenario.EsperarMensajeSalidaAsync(
                TipoMensajeConstante.Lista,
                timeout.Token);

            Assert.Equal(messageIdLista, mensajeLista.IdentificadorExternoMensaje);
            Assert.Equal(PreguntaLista, mensajeLista.Contenido);

            PeticionHttpInfobipPrueba peticion = Assert.Single(
                escenario.Http.Peticiones,
                peticionActual => peticionActual.Ruta
                    == "/whatsapp/1/message/interactive/list");
            using JsonDocument cuerpo = JsonDocument.Parse(peticion.Cuerpo);
            JsonElement secciones = cuerpo.RootElement
                .GetProperty("content")
                .GetProperty("action")
                .GetProperty("sections");
            Assert.Collection(
                secciones.EnumerateArray(),
                seccion =>
                {
                    Assert.Equal(
                        "Esta semana",
                        seccion.GetProperty("title").GetString());
                    JsonElement fila = seccion.GetProperty("rows")[0];
                    Assert.Equal("lun", fila.GetProperty("id").GetString());
                    Assert.Equal("Lunes", fila.GetProperty("title").GetString());
                    Assert.Equal(
                        DescripcionLunes,
                        fila.GetProperty("description").GetString());
                },
                seccion =>
                {
                    Assert.Equal(
                        "Próxima semana",
                        seccion.GetProperty("title").GetString());
                    Assert.True(
                        seccion.GetProperty("rows").GetArrayLength() > 0);
                });

            await escenario.Receptor.RecibirAsync(
                CrearWebhookLista(
                    escenario.Cuenta,
                    messageIdRespuesta,
                    "lun",
                    "Lunes",
                    mensajeLista.IdentificadorExternoMensaje!),
                timeout.Token);
            SolicitudIaPrueba segundaSolicitud = await escenario
                .EsperarSolicitudIaAsync(2, timeout.Token);
            DAOMensaje mensajeEntrante = await escenario.EsperarMensajeEntradaAsync(
                messageIdRespuesta,
                timeout.Token);

            Assert.Equal(
                "Eligió «Lunes — 10:00 y 15:00» (id: lun) "
                    + "a la pregunta: «¿Qué día prefieres?»",
                ObtenerTextoEntrada(segundaSolicitud, mensajeEntrante.ID));
            Assert.Equal(mensajeLista.ID, mensajeEntrante.IDMensajeReferido);

            using IServiceScope alcance = escenario.CrearAlcance();
            MensajeriaContextoDB contexto = alcance.ServiceProvider
                .GetRequiredService<MensajeriaContextoDB>();
            DAORespuestaInteractivaMensaje respuesta = await contexto
                .RespuestasInteractivasMensaje
                .AsNoTracking()
                .SingleAsync(
                    respuestaActual => respuestaActual.IDMensaje == mensajeEntrante.ID,
                    timeout.Token);
            DAOOpcionMensaje opcion = await contexto.OpcionesMensaje
                .AsNoTracking()
                .SingleAsync(
                    opcionActual => opcionActual.IDMensaje == mensajeLista.ID
                        && opcionActual.Identificador == "lun",
                    timeout.Token);

            Assert.Equal(opcion.ID, respuesta.IDOpcionMensaje);
            Assert.Null(respuesta.DescripcionOpcion);
            Assert.Equal("Lunes", respuesta.TituloOpcion);

            escenario.RegistroLogger.AssertSinErrores();
        }
        finally
        {
            await escenario.DetenerAsync();
        }
    }

    [SkippableTheory]
    [MemberData(nameof(Motores))]
    public async Task Contacto_DebeEnviarseAInfobip(
        MotorBaseDatosMigracion motor)
    {
        string messageIdContacto = $"infobip-contacto-{Guid.NewGuid():N}";
        await using EscenarioSalidaInteractivaPrueba escenario =
            await EscenarioSalidaInteractivaPrueba.CrearAsync(
                motor,
                null,
                [messageIdContacto],
                CrearRespuestaContacto());
        using CancellationTokenSource timeout = new(EsperaMaxima);

        try
        {
            await escenario.IniciarAsync(timeout.Token);

            await escenario.Receptor.RecibirAsync(
                CrearWebhookTexto(
                    escenario.Cuenta,
                    $"infobip-pregunta-{Guid.NewGuid():N}",
                    "¿me pasas el contacto?"),
                timeout.Token);
            DAOMensaje mensajeContacto = await escenario.EsperarMensajeSalidaAsync(
                TipoMensajeConstante.Contacto,
                timeout.Token);

            PeticionHttpInfobipPrueba peticion = Assert.Single(
                escenario.Http.Peticiones,
                peticionActual => peticionActual.Ruta
                    == "/whatsapp/1/message/contact");
            using JsonDocument cuerpo = JsonDocument.Parse(peticion.Cuerpo);
            JsonElement contacto = cuerpo.RootElement
                .GetProperty("content")
                .GetProperty("contacts")[0];
            Assert.Equal(
                "Ana Pérez",
                contacto.GetProperty("name").GetProperty("formattedName").GetString());
            JsonElement telefono = contacto.GetProperty("phones")[0];
            Assert.Equal(
                "+57 300 123 4567",
                telefono.GetProperty("phone").GetString());
            Assert.Equal("CELL", telefono.GetProperty("type").GetString());
            Assert.Equal(
                "573001234567",
                telefono.GetProperty("waId").GetString());
            JsonElement direccion = contacto.GetProperty("addresses")[0];
            Assert.Equal(
                "Cl 10 # 20-30",
                direccion.GetProperty("street").GetString());
            Assert.Equal("Bogotá", direccion.GetProperty("city").GetString());

            using IServiceScope alcance = escenario.CrearAlcance();
            MensajeriaContextoDB contexto = alcance.ServiceProvider
                .GetRequiredService<MensajeriaContextoDB>();
            DAOContacto contactoGuardado = await contexto.Contactos
                .AsNoTracking()
                .SingleAsync(
                    contactoActual => contactoActual.IDMensaje == mensajeContacto.ID,
                    timeout.Token);
            DAODatoContacto telefonoGuardado = await contexto.DatosContacto
                .AsNoTracking()
                .SingleAsync(
                    datoActual => datoActual.IDContacto == contactoGuardado.ID,
                    timeout.Token);
            DAODireccionContacto direccionGuardada = await contexto.DireccionesContacto
                .AsNoTracking()
                .SingleAsync(
                    direccionActual => direccionActual.IDContacto == contactoGuardado.ID,
                    timeout.Token);

            Assert.Equal("Ana Pérez", contactoGuardado.NombreFormateado);
            Assert.Equal(
                TipoDatoContactoConstante.Telefono,
                telefonoGuardado.IDTipoDatoContacto);
            Assert.Equal("+57 300 123 4567", telefonoGuardado.Valor);
            Assert.Equal("573001234567", telefonoGuardado.IdentificadorWhatsapp);
            Assert.Equal("Cl 10 # 20-30", direccionGuardada.Calle);
            Assert.Equal("Bogotá", direccionGuardada.Ciudad);

            escenario.RegistroLogger.AssertSinErrores();
        }
        finally
        {
            await escenario.DetenerAsync();
        }
    }

    [SkippableTheory]
    [MemberData(nameof(Motores))]
    public async Task BotonesInvalidos_IADebeCorregirEnLaSiguienteIteracion(
        MotorBaseDatosMigracion motor)
    {
        string messageIdBotones = $"infobip-botones-corregido-{Guid.NewGuid():N}";
        await using EscenarioSalidaInteractivaPrueba escenario =
            await EscenarioSalidaInteractivaPrueba.CrearAsync(
                motor,
                null,
                [messageIdBotones],
                CrearRespuestaBotonesInvalidos(),
                CrearRespuestaBotonesTresOpciones());
        using CancellationTokenSource timeout = new(EsperaMaxima);

        try
        {
            await escenario.IniciarAsync(timeout.Token);

            await escenario.Receptor.RecibirAsync(
                CrearWebhookTexto(
                    escenario.Cuenta,
                    $"infobip-pregunta-{Guid.NewGuid():N}",
                    "¿tienen cita?"),
                timeout.Token);
            DAOMensaje mensajeBotones = await escenario.EsperarMensajeSalidaAsync(
                TipoMensajeConstante.Botones,
                timeout.Token);
            SolicitudIaPrueba segundaSolicitud = await escenario
                .EsperarSolicitudIaAsync(2, timeout.Token);

            PeticionHttpInfobipPrueba peticion = Assert.Single(
                escenario.Http.Peticiones,
                peticionActual => peticionActual.Ruta
                    == "/whatsapp/1/message/interactive/buttons");
            using JsonDocument cuerpo = JsonDocument.Parse(peticion.Cuerpo);
            Assert.Equal(
                3,
                cuerpo.RootElement
                    .GetProperty("content")
                    .GetProperty("action")
                    .GetProperty("buttons")
                    .GetArrayLength());

            EntradaIaPrueba validacion = Assert.Single(
                segundaSolicitud.Entradas,
                entrada => entrada.TipoEntrada == "resultado_validacion_salida");
            Assert.Contains(
                "Se requieren entre 1 y 3 botones",
                validacion.Contenido);
            Assert.Contains(
                "se recibieron 4",
                validacion.Contenido);

            using IServiceScope alcance = escenario.CrearAlcance();
            MensajeriaContextoDB contexto = alcance.ServiceProvider
                .GetRequiredService<MensajeriaContextoDB>();
            List<DAOMetadataEntradaContextoIA> entradasGuardadas = await contexto
                .MetadataEntradasContextoIA
                .AsNoTracking()
                .Where(entrada => entrada.IDMensaje == mensajeBotones.ID
                    || entrada.IDProcesamientoInternoMensaje
                        == segundaSolicitud.IDProcesamientoInternoMensaje)
                .ToListAsync(timeout.Token);

            Assert.Empty(escenario.Pasarela.Recibidas);
            Assert.NotEmpty(entradasGuardadas);

            escenario.RegistroLogger.AssertSinErrores();
        }
        finally
        {
            await escenario.DetenerAsync();
        }
    }

    [SkippableTheory]
    [MemberData(nameof(Motores))]
    public async Task TipoSalidaDesactivado_IADebeCorregir(
        MotorBaseDatosMigracion motor)
    {
        ConfiguracionTiposMensajeSalida configuracion = new()
        {
            Desactivados = [TipoMensajeConstante.Contacto]
        };
        await using EscenarioSalidaInteractivaPrueba escenario =
            await EscenarioSalidaInteractivaPrueba.CrearAsync(
                motor,
                configuracion,
                [$"infobip-texto-{Guid.NewGuid():N}"],
                CrearRespuestaContacto(),
                CrearRespuestaTexto());
        using CancellationTokenSource timeout = new(EsperaMaxima);

        try
        {
            await escenario.IniciarAsync(timeout.Token);

            await escenario.Receptor.RecibirAsync(
                CrearWebhookTexto(
                    escenario.Cuenta,
                    $"infobip-pregunta-{Guid.NewGuid():N}",
                    "¿me pasas el contacto?"),
                timeout.Token);
            DAOMensaje mensajeTexto = await escenario.EsperarMensajeSalidaAsync(
                TipoMensajeConstante.Texto,
                timeout.Token);
            SolicitudIaPrueba segundaSolicitud = await escenario
                .EsperarSolicitudIaAsync(2, timeout.Token);

            Assert.DoesNotContain(
                "contacto",
                escenario.PrimeraSolicitud.Prompt,
                StringComparison.Ordinal);
            Assert.Contains(
                TipoMensajeConstante.Botones,
                escenario.PrimeraSolicitud.Prompt,
                StringComparison.Ordinal);
            Assert.Single(escenario.Http.Peticiones);
            Assert.Equal(
                "/whatsapp/1/message/text",
                escenario.Http.Peticiones[0].Ruta);
            Assert.DoesNotContain(
                escenario.Http.Peticiones,
                peticion => peticion.Ruta.Contains("contact", StringComparison.Ordinal));

            EntradaIaPrueba validacion = Assert.Single(
                segundaSolicitud.Entradas,
                entrada => entrada.TipoEntrada == "resultado_validacion_salida");
            Assert.Contains(
                "El tipo de mensaje 'contacto' no está disponible",
                validacion.Contenido);
            Assert.Equal(TipoMensajeConstante.Texto, mensajeTexto.IDTipoMensaje);

            escenario.RegistroLogger.AssertSinErrores();
        }
        finally
        {
            await escenario.DetenerAsync();
        }
    }

    private static string CrearRespuestaBotones()
    {
        return """
            {"accion":"responder","mensajes":[{"tipoMensaje":"botones",
            "contenido":"¿Confirmas la cita del martes?",
            "botones":[{"id":"si","titulo":"Sí"},{"id":"no","titulo":"No"}]}]}
            """;
    }

    private static string CrearRespuestaBotonesInvalidos()
    {
        return """
            {"accion":"responder","mensajes":[{"tipoMensaje":"botones",
            "contenido":"Elige una opción",
            "botones":[{"id":"a","titulo":"A"},{"id":"b","titulo":"B"},
            {"id":"c","titulo":"C"},{"id":"d","titulo":"D"}]}]}
            """;
    }

    private static string CrearRespuestaBotonesTresOpciones()
    {
        return """
            {"accion":"responder","mensajes":[{"tipoMensaje":"botones",
            "contenido":"Elige una opción",
            "botones":[{"id":"a","titulo":"A"},{"id":"b","titulo":"B"},
            {"id":"c","titulo":"C"}]}]}
            """;
    }

    private static string CrearRespuestaLista()
    {
        return """
            {"accion":"responder","mensajes":[{"tipoMensaje":"lista",
            "contenido":"¿Qué día prefieres?","textoBoton":"Ver días",
            "secciones":[
            {"titulo":"Esta semana","filas":[
            {"id":"lun","titulo":"Lunes","descripcion":"10:00 y 15:00"},
            {"id":"mar","titulo":"Martes","descripcion":"09:00 y 14:00"}]},
            {"titulo":"Próxima semana","filas":[
            {"id":"lun2","titulo":"Lunes","descripcion":"11:00 y 16:00"},
            {"id":"mar2","titulo":"Martes","descripcion":"08:00 y 13:00"}]}]}]}
            """;
    }

    private static string CrearRespuestaContacto()
    {
        return """
            {"accion":"responder","mensajes":[{"tipoMensaje":"contacto",
            "contactos":[{"nombreFormateado":"Ana Pérez","nombres":"Ana",
            "apellidos":"Pérez",
            "telefonos":[{"numero":"+57 300 123 4567","etiqueta":"CELL",
            "idWhatsApp":"573001234567"}],
            "direcciones":[{"etiqueta":"WORK","calle":"Cl 10 # 20-30",
            "ciudad":"Bogotá","departamentoEstado":"Cundinamarca",
            "pais":"Colombia","codigoPais":"CO"}]}]}]}
            """;
    }

    private static string CrearRespuestaTexto()
    {
        return """
            {"accion":"responder","mensajes":[{"tipoMensaje":"texto",
            "contenido":"Puedo ayudarte con tu cita."}]}
            """;
    }

    private static string ObtenerTextoEntrada(
        SolicitudIaPrueba solicitud,
        long idMensaje)
    {
        EntradaIaPrueba entrada = Assert.Single(
            solicitud.Entradas,
            entradaActual => entradaActual.TipoEntrada == "mensaje_entrada"
                && entradaActual.IDMensaje == idMensaje);
        return entrada.Contenido ?? string.Empty;
    }

    private static DTOInfobipWebhook CrearWebhookTexto(
        string cuenta,
        string messageId,
        string texto)
    {
        return CrearWebhook(
            cuenta,
            messageId,
            new DTOInfobipMessage
            {
                Type = "TEXT",
                Text = texto
            });
    }

    private static DTOInfobipWebhook CrearWebhookBoton(
        string cuenta,
        string messageId,
        string idOpcion,
        string titulo,
        string identificadorReferido)
    {
        return CrearWebhook(
            cuenta,
            messageId,
            new DTOInfobipMessage
            {
                Type = "INTERACTIVE_BUTTON_REPLY",
                Id = idOpcion,
                Title = titulo
            },
            identificadorReferido);
    }

    private static DTOInfobipWebhook CrearWebhookLista(
        string cuenta,
        string messageId,
        string idOpcion,
        string titulo,
        string identificadorReferido)
    {
        return CrearWebhook(
            cuenta,
            messageId,
            new DTOInfobipMessage
            {
                Type = "INTERACTIVE_LIST_REPLY",
                Id = idOpcion,
                Title = titulo
            },
            identificadorReferido);
    }

    private static DTOInfobipWebhook CrearWebhook(
        string cuenta,
        string messageId,
        DTOInfobipMessage mensaje,
        string? identificadorReferido = null)
    {
        if (identificadorReferido is not null)
        {
            mensaje.Context = new DTOInfobipContext
            {
                Id = identificadorReferido
            };
        }

        return new DTOInfobipWebhook
        {
            MessageCount = 1,
            PendingMessageCount = 0,
            Results =
            [
                new DTOInfobipResult
                {
                    From = Remitente,
                    To = cuenta,
                    IntegrationType = "WHATSAPP",
                    ReceivedAt = DateTime.UtcNow.ToString("O"),
                    MessageId = messageId,
                    Message = mensaje,
                    Contact = new DTOInfobipContactProfile
                    {
                        Name = "Mario",
                        PhoneNumber = Remitente,
                        UserId = "CO.1776622120445919"
                    },
                    Price = new DTOInfobipMessagePrice
                    {
                        PricePerMessage = 0,
                        Currency = "USD"
                    }
                }
            ]
        };
    }

    private sealed record EntradaIaPrueba(
        long? IDMensaje,
        long? IDProcesamientoInternoMensaje,
        string TipoEntrada,
        string? Contenido);

    private sealed record SolicitudIaPrueba(
        long IDMensaje,
        long IDProcesamientoInternoMensaje,
        int Iteracion,
        string Prompt,
        IReadOnlyList<EntradaIaPrueba> Entradas);

    private sealed class EstadoSalidaInteractivaPrueba
    {
        private readonly object candado = new();
        private readonly List<SolicitudIaPrueba> solicitudes = [];
        private readonly Queue<string?> respuestas = new();

        public IReadOnlyList<SolicitudIaPrueba> Solicitudes
        {
            get
            {
                lock (candado)
                {
                    return solicitudes.ToList();
                }
            }
        }

        public void AgregarRespuesta(string? contenido)
        {
            lock (candado)
            {
                respuestas.Enqueue(contenido);
            }
        }

        public void Registrar(SolicitudIaPrueba solicitud)
        {
            lock (candado)
            {
                solicitudes.Add(solicitud);
            }
        }

        public string? SiguienteRespuesta()
        {
            lock (candado)
            {
                return respuestas.Count == 0
                    ? null
                    : respuestas.Dequeue();
            }
        }
    }

    private sealed class IntencionSalidaInteractivaPrueba :
        IIntencionContextoConversacionServicio
    {
        private readonly EstadoSalidaInteractivaPrueba estado;
        private readonly ILectorMensajesSalientes lector;

        public IntencionSalidaInteractivaPrueba(
            EstadoSalidaInteractivaPrueba estado,
            ILectorMensajesSalientes lector)
        {
            this.estado = estado;
            this.lector = lector;
        }

        public Task<ResultadoIntencionContexto> DecidirAsync(
            SolicitudIntencionContexto solicitud,
            CancellationToken cancellationToken)
        {
            // La IA simulada registra la misma seccion de tipos que el adaptador
            // real anexa al prompt de sistema, para poder comprobar que un tipo
            // desactivado no llega al modelo.
            string prompt = GeneradorProtocoloTiposMensajeSalida.Crear(lector);
            estado.Registrar(new SolicitudIaPrueba(
                solicitud.Solicitud.IDMensaje,
                solicitud.Solicitud.IDProcesamientoInternoMensaje,
                solicitud.Iteracion,
                prompt,
                solicitud.MetadataEntradasContextoIA
                    .Select(entrada => new EntradaIaPrueba(
                        entrada.IDMensaje,
                        entrada.IDProcesamientoInternoMensaje,
                        entrada.IDTipoEntradaContextoIA,
                        entrada.Contenido))
                    .ToList()));

            string? respuesta = estado.SiguienteRespuesta();
            InformacionTecnicaLlamadaIAContexto informacionTecnica = new()
            {
                Proveedor = "prueba",
                Modelo = "prueba",
                Adaptador = "prueba",
                Iteracion = solicitud.Iteracion
            };

            if (respuesta is null)
            {
                return Task.FromResult(ResultadoIntencionContexto.NoResponder(
                    informacionTecnica,
                    "no responder"));
            }

            using JsonDocument documento = JsonDocument.Parse(respuesta);
            ResultadoLecturaMensajesSalientes lectura = lector.Leer(
                documento.RootElement);

            if (lectura.Errores.Count > 0)
            {
                return Task.FromResult(ResultadoIntencionContexto.SalidaInvalida(
                    informacionTecnica,
                    respuesta,
                    lectura.Errores));
            }

            foreach (MensajeSalienteContexto mensaje in lectura.Mensajes)
            {
                mensaje.TelefonoOrigen = solicitud.Solicitud.TelefonoDestino;
                mensaje.TelefonoDestino = solicitud.Solicitud.TelefonoOrigen;
            }

            return Task.FromResult(ResultadoIntencionContexto.Responder(
                informacionTecnica,
                respuesta,
                lectura.Mensajes.ToArray()));
        }

        public Task<ResultadoCompactacionIntencionContexto> CompactarAsync(
            SolicitudCompactacionIntencionContexto solicitud,
            CancellationToken cancellationToken)
        {
            throw new NotSupportedException();
        }
    }

    private sealed class CatalogoSinComandosPrueba :
        IProveedorCatalogoComandoContextoServicio
    {
        public Task<IReadOnlyList<ComandoContexto>> ObtenerAsync(
            SolicitudContextoConversacion solicitud,
            CancellationToken cancellationToken)
        {
            return Task.FromResult<IReadOnlyList<ComandoContexto>>([]);
        }
    }

    private sealed class EjecutorSinComandosPrueba :
        IEjecutorComandoContextoServicio
    {
        public string Proveedor => "prueba";

        public Task<ReferenciaEjecucionComandoContexto> EncolarAsync(
            SolicitudEjecutarComandoContexto solicitud,
            CancellationToken cancellationToken)
        {
            throw new NotSupportedException();
        }

        public Task<ConsultaEjecucionComandoContexto> ConsultarAsync(
            ReferenciaEjecucionComandoContexto referencia,
            CancellationToken cancellationToken)
        {
            throw new NotSupportedException();
        }

        public Task<Resultado<IResultadoComandoContexto>> EsperarResultadoAsync(
            ReferenciaEjecucionComandoContexto referencia,
            CancellationToken cancellationToken)
        {
            throw new NotSupportedException();
        }

        public Task AbandonarAsync(
            ReferenciaEjecucionComandoContexto referencia,
            string motivo,
            CancellationToken cancellationToken)
        {
            throw new NotSupportedException();
        }
    }

    private sealed class EscenarioSalidaInteractivaPrueba : IAsyncDisposable
    {
        private readonly EsquemaPruebaMensajeria esquema;
        private readonly ServiceProvider proveedor;

        private EscenarioSalidaInteractivaPrueba(
            EsquemaPruebaMensajeria esquema,
            string cuenta,
            ServiceProvider proveedor,
            HttpInfobipPrueba http,
            RegistroLoggerPrueba registroLogger,
            EstadoSalidaInteractivaPrueba ia,
            EstadoPasarelaNotificacionAdministradorPrueba pasarela,
            IReadOnlyList<IHostedService> hostedServices)
        {
            this.esquema = esquema;
            this.proveedor = proveedor;
            Cuenta = cuenta;
            Http = http;
            RegistroLogger = registroLogger;
            Ia = ia;
            Pasarela = pasarela;
            HostedServices = hostedServices;
        }

        public string Cuenta { get; }

        public HttpInfobipPrueba Http { get; }

        public RegistroLoggerPrueba RegistroLogger { get; }

        public EstadoSalidaInteractivaPrueba Ia { get; }

        public EstadoPasarelaNotificacionAdministradorPrueba Pasarela { get; }

        public SolicitudIaPrueba PrimeraSolicitud => Ia.Solicitudes[0];

        private IReadOnlyList<IHostedService> HostedServices { get; }

        public IRecepcionWebhookInfobipAPI Receptor => proveedor
            .GetRequiredService<IRecepcionWebhookInfobipAPI>();

        public static async Task<EscenarioSalidaInteractivaPrueba> CrearAsync(
            MotorBaseDatosMigracion motor,
            ConfiguracionTiposMensajeSalida? configuracionSalida,
            IReadOnlyList<string> identificadoresEnvio,
            params string?[] respuestasIa)
        {
            string cuenta = $"cuenta_salida_interactiva_{Guid.NewGuid():N}";
            EsquemaPruebaMensajeria esquema = await MigracionesPrueba.CrearAsync(
                motor,
                "salida_interactiva",
                incluirInfobip: true);
            HttpInfobipPrueba http = new(identificadoresEnvio);
            RegistroLoggerPrueba registroLogger = new();
            EstadoSalidaInteractivaPrueba ia = new();
            EstadoPasarelaNotificacionAdministradorPrueba pasarela = new();
            foreach (string? respuesta in respuestasIa)
            {
                ia.AgregarRespuesta(respuesta);
            }

            ServiceCollection servicios = new();
            servicios.AddLogging(builder =>
            {
                builder.SetMinimumLevel(LogLevel.Information);
                builder.AddProvider(new LoggerProviderPrueba(registroLogger));
            });
            servicios.AddSingleton(ia);
            servicios.AddSingleton(pasarela);
            servicios.AgregarMensajeria(builder =>
            {
                if (motor == MotorBaseDatosMigracion.PostgreSql)
                {
                    builder.UsarPostgreSQL(esquema.ConnectionString, esquema.Esquema);
                }
                else
                {
                    builder.UsarSqlServer(esquema.ConnectionString, esquema.Esquema);
                }

                builder
                    .ConfigurarAgrupacionMensajesEntrada(
                        new ConfiguracionAgrupacionMensajesEntrada
                        {
                            TiempoInactividad = IntervaloSondeo,
                            CantidadMaximaMensajesPorLote = 10
                        })
                    .ConfigurarNotificacionAdministrador(
                        new ConfiguracionNotificacionAdministrador
                        {
                            MaximoIntentos = 5,
                            EsperaReintento = IntervaloSondeo,
                            IntervaloSondeo = IntervaloSondeo,
                            TamanoLote = 10
                        })
                    .ConfigurarContexto(contexto => contexto
                        .UsarCatalogoComandos<CatalogoSinComandosPrueba>()
                        .UsarEjecutorComandos<EjecutorSinComandosPrueba>()
                        .UsarIntencion<IntencionSalidaInteractivaPrueba>())
                    .AgregarWorkerOrquestador()
                    .AgregarPasarelaNotificacionAdministrador<
                        PasarelaNotificacionAdministradorPrueba>()
                    .AgregarWorkerMensajeriaInfobip(
                        new Uri("https://api.infobip.test"),
                        "api-key-prueba");

                if (configuracionSalida is not null)
                {
                    builder.ConfigurarTiposMensajeSalida(configuracionSalida);
                }
            });
            servicios
                .AddHttpClient<IInfobipWhatsAppCliente, InfobipWhatsAppCliente>()
                .ConfigurePrimaryHttpMessageHandler(() => http);
            ServiceProvider proveedor = servicios.BuildServiceProvider(
                new ServiceProviderOptions
                {
                    ValidateScopes = true
                });

            try
            {
                await CrearCuentaCanalAsync(proveedor, cuenta);
                List<IHostedService> hostedServices = proveedor
                    .GetServices<IHostedService>()
                    .ToList();

                return new EscenarioSalidaInteractivaPrueba(
                    esquema,
                    cuenta,
                    proveedor,
                    http,
                    registroLogger,
                    ia,
                    pasarela,
                    hostedServices);
            }
            catch
            {
                await proveedor.DisposeAsync();
                await esquema.DisposeAsync();
                throw;
            }
        }

        public async Task IniciarAsync(CancellationToken cancellationToken)
        {
            foreach (IHostedService hostedService in HostedServices)
            {
                await hostedService.StartAsync(cancellationToken);
            }
        }

        public async Task DetenerAsync()
        {
            using CancellationTokenSource apagado = new(TimeSpan.FromSeconds(10));

            for (int indice = HostedServices.Count - 1; indice >= 0; indice--)
            {
                await HostedServices[indice].StopAsync(apagado.Token);
            }
        }

        public IServiceScope CrearAlcance()
        {
            return proveedor.CreateScope();
        }

        public async Task<SolicitudIaPrueba> EsperarSolicitudIaAsync(
            int cantidad,
            CancellationToken cancellationToken)
        {
            while (!cancellationToken.IsCancellationRequested)
            {
                IReadOnlyList<SolicitudIaPrueba> solicitudes = Ia.Solicitudes;
                if (solicitudes.Count >= cantidad)
                {
                    return solicitudes[cantidad - 1];
                }

                await Task.Delay(IntervaloSondeo, cancellationToken);
            }

            throw new OperationCanceledException(cancellationToken);
        }

        public async Task<DAOMensaje> EsperarMensajeSalidaAsync(
            string tipoMensaje,
            CancellationToken cancellationToken)
        {
            while (!cancellationToken.IsCancellationRequested)
            {
                using IServiceScope alcance = proveedor.CreateScope();
                MensajeriaContextoDB contexto = alcance.ServiceProvider
                    .GetRequiredService<MensajeriaContextoDB>();
                DAOMensaje? mensaje = await contexto.Mensajes
                    .AsNoTracking()
                    .Where(mensajeActual => mensajeActual.IDDireccionMensaje == "salida"
                        && mensajeActual.IDTipoMensaje == tipoMensaje)
                    .OrderBy(mensajeActual => mensajeActual.ID)
                    .FirstOrDefaultAsync(cancellationToken);

                if (mensaje is not null)
                {
                    DAOEnvioMensaje? envio = await contexto.EnviosMensaje
                        .AsNoTracking()
                        .SingleOrDefaultAsync(
                            envioActual => envioActual.IDMensaje == mensaje.ID,
                            cancellationToken);

                    if (envio?.IDEstadoEnvioMensaje == "fallido")
                    {
                        throw new InvalidOperationException(
                            $"El envio del mensaje {mensaje.ID} termino fallido: {envio.Error}");
                    }

                    if (envio?.IDEstadoEnvioMensaje == "enviado"
                        && !string.IsNullOrWhiteSpace(mensaje.IdentificadorExternoMensaje))
                    {
                        return mensaje;
                    }
                }

                await Task.Delay(IntervaloSondeo, cancellationToken);
            }

            throw new OperationCanceledException(cancellationToken);
        }

        public async Task<DAOMensaje> EsperarMensajeEntradaAsync(
            string messageId,
            CancellationToken cancellationToken)
        {
            while (!cancellationToken.IsCancellationRequested)
            {
                using IServiceScope alcance = proveedor.CreateScope();
                MensajeriaContextoDB contexto = alcance.ServiceProvider
                    .GetRequiredService<MensajeriaContextoDB>();
                DAOMensaje? mensaje = await contexto.Mensajes
                    .AsNoTracking()
                    .SingleOrDefaultAsync(
                        mensajeActual => mensajeActual.IDDireccionMensaje == "entrada"
                            && mensajeActual.IdentificadorExternoMensaje == messageId,
                        cancellationToken);
                DAOProcesamientoMensajeEntranteInfobip? procesamiento = mensaje is null
                    ? null
                    : await contexto.ProcesamientosMensajeEntranteInfobip
                        .AsNoTracking()
                        .SingleOrDefaultAsync(
                            procesamientoActual => procesamientoActual.IDMensaje == mensaje.ID,
                            cancellationToken);

                if (procesamiento?.IDEstado == "error")
                {
                    throw new InvalidOperationException(
                        $"El procesamiento Infobip del mensaje {messageId} termino en error: "
                            + procesamiento.Error);
                }

                if (mensaje is not null && procesamiento?.IDEstado == "procesado")
                {
                    return mensaje;
                }

                await Task.Delay(IntervaloSondeo, cancellationToken);
            }

            throw new OperationCanceledException(cancellationToken);
        }

        public async ValueTask DisposeAsync()
        {
            await proveedor.DisposeAsync();
            await esquema.DisposeAsync();
        }

        private static async Task CrearCuentaCanalAsync(
            IServiceProvider proveedor,
            string cuenta)
        {
            using IServiceScope alcance = proveedor.CreateScope();
            MensajeriaContextoDB contexto = alcance.ServiceProvider
                .GetRequiredService<MensajeriaContextoDB>();
            DAOCanalComunicacion canal = await contexto.CanalesComunicacion
                .SingleAsync(actual => actual.Canal == "whatsapp");
            contexto.CuentasCanal.Add(new DAOCuentaCanal
            {
                IDCanalComunicacion = canal.ID,
                Cuenta = cuenta,
                Descripcion = cuenta,
                Activa = true
            });
            await contexto.SaveChangesAsync();
        }
    }

    private sealed class HttpInfobipPrueba : HttpMessageHandler
    {
        private readonly ConcurrentQueue<PeticionHttpInfobipPrueba> peticiones = new();
        private readonly Queue<string> identificadores;

        public HttpInfobipPrueba(IEnumerable<string> identificadores)
        {
            this.identificadores = new Queue<string>(identificadores);
        }

        public IReadOnlyList<PeticionHttpInfobipPrueba> Peticiones =>
            peticiones.ToList();

        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            string cuerpo = request.Content is null
                ? string.Empty
                : await request.Content.ReadAsStringAsync(cancellationToken);
            string messageId;
            lock (identificadores)
            {
                messageId = identificadores.Count > 0
                    ? identificadores.Dequeue()
                    : $"infobip-{Guid.NewGuid():N}";
                peticiones.Enqueue(new PeticionHttpInfobipPrueba(
                    request.RequestUri?.AbsolutePath ?? string.Empty,
                    cuerpo));
            }

            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(
                    $$$"""
                    {
                      "to": "573163432479",
                      "messageCount": 1,
                      "messageId": "{{{messageId}}}",
                      "status": {
                        "groupId": 1,
                        "groupName": "PENDING",
                        "id": 7,
                        "name": "PENDING_ENROUTE",
                        "description": "Message sent to next instance"
                      }
                    }
                    """,
                    Encoding.UTF8,
                    "application/json")
            };
        }
    }

    private sealed record PeticionHttpInfobipPrueba(string Ruta, string Cuerpo);
}
