using System.Diagnostics;
using System.IO.Compression;
using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using AplicacionTest.Infraestructura;
using PER.Mensajeria.Aplicacion.Contexto;
using PER.Mensajeria.Aplicacion.Contexto.IntencionOpenRouter;
using PER.Mensajeria.Core.Constante;
using PER.Mensajeria.Entidad.DTO.IntencionOpenRouter;

namespace AplicacionTest;

/// <summary>
/// Pruebas del envio de medios a OpenRouter segun las capacidades del modelo.
/// </summary>
public class IntencionOpenRouterMediosTest
{
    private const string PromptAgentePrueba = "Eres un agente de prueba.";

    private static readonly JsonSerializerOptions OpcionesJson = new()
    {
        DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull,
        PropertyNameCaseInsensitive = true
    };

    [Fact]
    public void OpenRouter_SinMedios_PeticionIgualQueAntes()
    {
        MiMoOpenRouterAdaptador adaptador = CrearAdaptador();
        DTOOpenRouterSolicitudChat peticion = adaptador.CrearSolicitudDecision(
            CrearSolicitud([]));

        string json = JsonSerializer.Serialize(peticion, OpcionesJson);
        using JsonDocument documento = JsonDocument.Parse(json);
        JsonElement mensajeUsuario = documento.RootElement
            .GetProperty("messages")
            .EnumerateArray()
            .Single(mensaje => mensaje.GetProperty("role").GetString() == "user");

        Assert.Equal(JsonValueKind.String, mensajeUsuario.GetProperty("content").ValueKind);
        Assert.Equal(
            "[fecha_creacion=2026-11-05T10:00:00.0000000]\nConsulta el pedido 54013",
            mensajeUsuario.GetProperty("content").GetString());
        Assert.DoesNotContain("\"content\":[", json);

        DTOOpenRouterMensaje mensajeTexto = new()
        {
            Rol = "user",
            Contenido = "hola"
        };
        Assert.Equal(
            "{\"role\":\"user\",\"content\":\"hola\"}",
            JsonSerializer.Serialize(mensajeTexto, OpcionesJson));
    }

    [Fact]
    public void OpenRouter_ImagenEnTurnoDeLlegada_DebeAdjuntarse()
    {
        byte[] contenido = [1, 2, 3, 4, 5];
        MiMoOpenRouterAdaptador adaptador = CrearAdaptador();
        DTOOpenRouterSolicitudChat peticion = adaptador.CrearSolicitudDecision(
            CrearSolicitud(
                contenido,
                tipoContenido: "image/png",
                nombreArchivo: "foto.png"));

        DTOOpenRouterMensaje mensaje = ObtenerMensajeUsuario(peticion);
        Assert.NotNull(mensaje.Contenido);
        Assert.Null(mensaje.Contenido!.Texto);
        List<DTOOpenRouterParteContenido> partes = mensaje.Contenido.Partes!;
        Assert.Equal(2, partes.Count);
        Assert.Equal("text", partes[0].Tipo);
        Assert.Equal(
            "[fecha_creacion=2026-11-05T10:00:00.0000000]\nConsulta el pedido 54013",
            partes[0].Texto);
        Assert.Equal("image_url", partes[1].Tipo);
        Assert.Equal(
            $"data:image/png;base64,{Convert.ToBase64String(contenido)}",
            partes[1].ImagenUrl!.Url);
    }

    [Theory]
    [InlineData("audio/ogg", "nota.ogg", "input_audio", "ogg")]
    [InlineData("video/mp4", "clip.mp4", "video_url", null)]
    public void OpenRouter_AudioYVideo_DebenAdjuntarse(
        string tipoContenido,
        string nombreArchivo,
        string tipoParte,
        string? formatoAudio)
    {
        byte[] contenido = [10, 20, 30, 40];
        MiMoOpenRouterAdaptador adaptador = CrearAdaptador();
        DTOOpenRouterSolicitudChat peticion = adaptador.CrearSolicitudDecision(
            CrearSolicitud(contenido, tipoContenido, nombreArchivo));

        DTOOpenRouterMensaje mensaje = ObtenerMensajeUsuario(peticion);
        List<DTOOpenRouterParteContenido> partes = mensaje.Contenido!.Partes!;

        Assert.Equal(2, partes.Count);
        Assert.Equal(tipoParte, partes[1].Tipo);
        if (tipoParte == "input_audio")
        {
            Assert.Equal(Convert.ToBase64String(contenido), partes[1].AudioEntrada!.Datos);
            Assert.Equal(formatoAudio, partes[1].AudioEntrada!.Formato);
        }
        else
        {
            Assert.Equal(
                $"data:{tipoContenido};base64,{Convert.ToBase64String(contenido)}",
                partes[1].VideoUrl!.Url);
        }
    }

    [Theory]
    [InlineData("application/pdf", "documento.pdf", false)]
    [InlineData("image/png", "foto.png", true)]
    public void OpenRouter_TipoNoAdmitido_NoDebeAdjuntarse(
        string tipoContenido,
        string nombreArchivo,
        bool sinCapacidadImagen)
    {
        byte[] contenido = [7, 8, 9];
        ConfiguracionMiMoOpenRouter configuracion = new(PromptAgentePrueba);
        if (sinCapacidadImagen)
        {
            configuracion.Capacidades.Imagen = false;
        }

        MiMoOpenRouterAdaptador adaptador = new(
            configuracion,
            LectorMensajesSalientesPrueba.Crear());
        DTOOpenRouterSolicitudChat peticion = adaptador.CrearSolicitudDecision(
            CrearSolicitud(contenido, tipoContenido, nombreArchivo));

        DTOOpenRouterMensaje mensaje = ObtenerMensajeUsuario(peticion);
        Assert.NotNull(mensaje.Contenido);
        Assert.Null(mensaje.Contenido!.Partes);
        Assert.Equal(
            "[fecha_creacion=2026-11-05T10:00:00.0000000]\nConsulta el pedido 54013",
            mensaje.Contenido.Texto);

        string json = JsonSerializer.Serialize(peticion, OpcionesJson);
        Assert.DoesNotContain("\"content\":[", json);
    }

    [Fact]
    public void OpenRouter_TurnoPosterior_NoDebeAdjuntar()
    {
        MiMoOpenRouterAdaptador adaptador = CrearAdaptador();
        SolicitudIntencionContexto solicitud = CrearSolicitud(
            [1, 2, 3],
            tipoContenido: "image/png",
            nombreArchivo: "foto.png");
        solicitud.Solicitud.IDsProcesamientosInternosMensaje = [2];
        solicitud.MetadataEntradasContextoIA[0].IDProcesamientoInternoMensaje = 1;

        DTOOpenRouterSolicitudChat peticion = adaptador.CrearSolicitudDecision(solicitud);

        DTOOpenRouterMensaje mensaje = ObtenerMensajeUsuario(peticion);
        Assert.Null(mensaje.Contenido!.Partes);
        Assert.Equal(
            "[fecha_creacion=2026-11-05T10:00:00.0000000]\nConsulta el pedido 54013",
            mensaje.Contenido.Texto);
    }

    [Fact]
    public async Task OpenRouter_RequestJsonGuardado_SinBase64()
    {
        byte[] contenido = Enumerable.Repeat((byte)0xAB, 64).ToArray();
        MiMoOpenRouterAdaptador adaptador = CrearAdaptador();
        SolicitudIntencionContexto solicitud = CrearSolicitud(
            contenido,
            tipoContenido: "image/png",
            nombreArchivo: "foto.png");
        DTOOpenRouterSolicitudChat peticion = adaptador.CrearSolicitudDecision(solicitud);

        using HttpClient httpClient = new(new ManejadorHttpPrueba())
        {
            BaseAddress = new Uri("https://openrouter.ai/api/v1/")
        };
        OpenRouterCliente cliente = new(
            httpClient,
            new LoggerPrueba<OpenRouterCliente>(new RegistroLoggerPrueba()));
        ResultadoOpenRouterCliente resultado = await cliente.CompletarChatAsync(
            peticion,
            CancellationToken.None);

        ResultadoIntencionContexto decision = adaptador.InterpretarDecision(
            solicitud,
            resultado);

        Assert.True(resultado.Exitoso);
        Assert.NotNull(decision.InformacionTecnicaLlamadaIA.RequestJson);
        string requestJson = decision.InformacionTecnicaLlamadaIA.RequestJson!;
        Assert.Contains("data:image/png;base64,", requestJson);
        Assert.Contains("bytes omitidos", requestJson);
        Assert.DoesNotContain(Convert.ToBase64String(contenido), requestJson);
    }

    [SkippableFact]
    public async Task MiMo_Imagen_DebeDescribirla()
    {
        string? apiKey = Environment.GetEnvironmentVariable("OPENROUTE_MENSAJERIA");
        Skip.If(
            string.IsNullOrWhiteSpace(apiKey),
            "La variable OPENROUTE_MENSAJERIA no esta definida; la prueba real con MiMo se omite.");

        byte[] imagen = CrearPngRojo(512, 512);
        DTOOpenRouterSolicitudChat solicitud = CrearSolicitudReal(
            DTOOpenRouterContenido.DesdePartes(
            [
                new DTOOpenRouterParteContenido
                {
                    Tipo = "text",
                    Texto = "¿De qué color es la imagen? Responde solo con el nombre del color en español."
                },
                new DTOOpenRouterParteContenido
                {
                    Tipo = "image_url",
                    ImagenUrl = new DTOOpenRouterImagenUrl
                    {
                        Url = $"data:image/png;base64,{Convert.ToBase64String(imagen)}"
                    }
                }
            ]));

        ResultadoOpenRouterCliente resultado = await EnviarRealAsync(solicitud, apiKey!);

        Assert.True(resultado.Exitoso, resultado.Error);
        string contenido = resultado.Respuesta!.Elecciones.Single().Mensaje.Contenido?.Texto
            ?? string.Empty;
        Assert.Contains("rojo", contenido, StringComparison.OrdinalIgnoreCase);
    }

    [SkippableFact]
    public async Task MiMo_AudioOgg_DebeAceptarse()
    {
        string? apiKey = Environment.GetEnvironmentVariable("OPENROUTE_MENSAJERIA");
        Skip.If(
            string.IsNullOrWhiteSpace(apiKey),
            "La variable OPENROUTE_MENSAJERIA no esta definida; la prueba real con MiMo se omite.");

        byte[] audio = CrearAudioOgg();
        DTOOpenRouterSolicitudChat solicitud = CrearSolicitudReal(
            DTOOpenRouterContenido.DesdePartes(
            [
                new DTOOpenRouterParteContenido
                {
                    Tipo = "text",
                    Texto = "Describe el audio en una frase."
                },
                new DTOOpenRouterParteContenido
                {
                    Tipo = "input_audio",
                    AudioEntrada = new DTOOpenRouterAudioEntrada
                    {
                        Datos = Convert.ToBase64String(audio),
                        Formato = "ogg"
                    }
                }
            ]));

        ResultadoOpenRouterCliente resultado = await EnviarRealAsync(solicitud, apiKey!);

        Assert.True(resultado.Exitoso, resultado.Error);
    }

    private static async Task<ResultadoOpenRouterCliente> EnviarRealAsync(
        DTOOpenRouterSolicitudChat solicitud,
        string apiKey)
    {
        using HttpClient httpClient = new()
        {
            BaseAddress = new Uri("https://openrouter.ai/api/v1/"),
            Timeout = TimeSpan.FromMinutes(3)
        };
        httpClient.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", apiKey);
        OpenRouterCliente cliente = new(
            httpClient,
            new LoggerPrueba<OpenRouterCliente>(new RegistroLoggerPrueba()));
        return await cliente.CompletarChatAsync(solicitud, CancellationToken.None);
    }

    private static DTOOpenRouterSolicitudChat CrearSolicitudReal(
        DTOOpenRouterContenido contenido)
    {
        return new DTOOpenRouterSolicitudChat
        {
            Modelo = "xiaomi/mimo-v2.6-flash",
            Mensajes =
            [
                new DTOOpenRouterMensaje
                {
                    Rol = "user",
                    Contenido = contenido
                }
            ],
            Temperatura = 0,
            MaximoTokens = 200,
            Proveedor = new DTOOpenRouterConfiguracionProveedor
            {
                Solo = ["xiaomi"],
                PermitirAlternativas = false
            }
        };
    }

    private static byte[] CrearAudioOgg()
    {
        string ruta = Path.Combine(
            Path.GetTempPath(),
            $"per_audio_{Guid.NewGuid():N}.ogg");
        try
        {
            ProcessStartInfo inicio = new("ffmpeg")
            {
                RedirectStandardError = true,
                RedirectStandardOutput = true,
                UseShellExecute = false
            };
            inicio.ArgumentList.Add("-y");
            inicio.ArgumentList.Add("-loglevel");
            inicio.ArgumentList.Add("error");
            inicio.ArgumentList.Add("-f");
            inicio.ArgumentList.Add("lavfi");
            inicio.ArgumentList.Add("-i");
            inicio.ArgumentList.Add("sine=frequency=440:duration=2");
            inicio.ArgumentList.Add("-c:a");
            inicio.ArgumentList.Add("libopus");
            inicio.ArgumentList.Add(ruta);

            using Process proceso = Process.Start(inicio)
                ?? throw new InvalidOperationException("No se pudo iniciar ffmpeg.");
            proceso.WaitForExit();
            Skip.If(
                proceso.ExitCode != 0,
                "ffmpeg no pudo generar el audio OGG/Opus de la prueba.");

            return File.ReadAllBytes(ruta);
        }
        finally
        {
            if (File.Exists(ruta))
            {
                File.Delete(ruta);
            }
        }
    }

    /// <summary>
    /// Genera un PNG RGB solido rojo para la prueba real de vision.
    /// </summary>
    private static byte[] CrearPngRojo(int ancho, int alto)
    {
        using MemoryStream salida = new();
        salida.Write([0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A]);

        byte[] cabecera = new byte[13];
        EscribirEnteroBigEndian(cabecera, 0, ancho);
        EscribirEnteroBigEndian(cabecera, 4, alto);
        cabecera[8] = 8;
        cabecera[9] = 2;
        EscribirChunkPng(salida, "IHDR", cabecera);

        byte[] filas = new byte[alto * (1 + (ancho * 3))];
        int posicion = 0;
        for (int y = 0; y < alto; y++)
        {
            filas[posicion++] = 0;
            for (int x = 0; x < ancho; x++)
            {
                filas[posicion++] = 255;
                filas[posicion++] = 0;
                filas[posicion++] = 0;
            }
        }

        using MemoryStream comprimido = new();
        using (ZLibStream zlib = new(comprimido, CompressionLevel.Optimal, leaveOpen: true))
        {
            zlib.Write(filas);
        }

        EscribirChunkPng(salida, "IDAT", comprimido.ToArray());
        EscribirChunkPng(salida, "IEND", []);
        return salida.ToArray();
    }

    private static void EscribirChunkPng(
        Stream salida,
        string tipo,
        byte[] datos)
    {
        byte[] largo = new byte[4];
        EscribirEnteroBigEndian(largo, 0, datos.Length);
        salida.Write(largo);

        byte[] tipoBytes = Encoding.ASCII.GetBytes(tipo);
        salida.Write(tipoBytes);
        salida.Write(datos);

        byte[] crcDatos = new byte[tipoBytes.Length + datos.Length];
        Buffer.BlockCopy(tipoBytes, 0, crcDatos, 0, tipoBytes.Length);
        Buffer.BlockCopy(datos, 0, crcDatos, tipoBytes.Length, datos.Length);
        byte[] crc = new byte[4];
        EscribirEnteroBigEndian(crc, 0, (int)CalcularCrc32(crcDatos));
        salida.Write(crc);
    }

    private static void EscribirEnteroBigEndian(byte[] destino, int posicion, int valor)
    {
        destino[posicion] = (byte)(valor >> 24);
        destino[posicion + 1] = (byte)(valor >> 16);
        destino[posicion + 2] = (byte)(valor >> 8);
        destino[posicion + 3] = (byte)valor;
    }

    private static uint CalcularCrc32(byte[] datos)
    {
        uint crc = 0xFFFFFFFF;
        foreach (byte dato in datos)
        {
            crc = TablaCrc32[(crc ^ dato) & 0xFF] ^ (crc >> 8);
        }

        return crc ^ 0xFFFFFFFF;
    }

    private static readonly uint[] TablaCrc32 = CrearTablaCrc32();

    private static uint[] CrearTablaCrc32()
    {
        uint[] tabla = new uint[256];
        for (uint n = 0; n < tabla.Length; n++)
        {
            uint valor = n;
            for (int bit = 0; bit < 8; bit++)
            {
                valor = (valor & 1) == 1
                    ? 0xEDB88320 ^ (valor >> 1)
                    : valor >> 1;
            }

            tabla[n] = valor;
        }

        return tabla;
    }

    private static DTOOpenRouterMensaje ObtenerMensajeUsuario(
        DTOOpenRouterSolicitudChat peticion)
    {
        return peticion.Mensajes.Single(mensaje => mensaje.Rol == "user");
    }

    private static MiMoOpenRouterAdaptador CrearAdaptador()
    {
        return new MiMoOpenRouterAdaptador(
            new ConfiguracionMiMoOpenRouter(PromptAgentePrueba)
            {
                Temperatura = 0,
                MaximoLlamadasCompactacion = 10
            },
            LectorMensajesSalientesPrueba.Crear());
    }

    private static SolicitudIntencionContexto CrearSolicitud(
        byte[] contenido,
        string tipoContenido = "image/png",
        string nombreArchivo = "archivo.png")
    {
        return new SolicitudIntencionContexto
        {
            Solicitud = new SolicitudContextoConversacion
            {
                IDProcesamientoInternoMensaje = 1,
                IDsProcesamientosInternosMensaje = [1],
                IDMensaje = 10,
                IDConversacion = 3,
                IDLineaConversacion = 4,
                IDCuentaCanal = 5,
                TipoMensaje = "texto",
                Contenido = "Consulta el pedido 54013",
                FechaMensaje = new DateTime(2026, 11, 5, 10, 0, 0),
                MensajesEntrantes =
                [
                    new MensajeEntranteContexto
                    {
                        IDProcesamientoInternoMensaje = 1,
                        IDMensaje = 10,
                        TipoMensaje = "texto",
                        Contenido = "Consulta el pedido 54013",
                        FechaMensaje = new DateTime(2026, 11, 5, 10, 0, 0),
                        Archivos =
                        [
                            new ArchivoMensajeContexto
                            {
                                IDArchivoMensaje = 100,
                                NombreArchivo = nombreArchivo,
                                TipoContenido = tipoContenido,
                                TamanoBytes = contenido.LongLength,
                                UbicacionArchivo = "almacen/archivo",
                                ProveedorAlmacenamiento = "disco",
                                EstadoPreparacion = EstadoPreparacionArchivoConstante.EnMemoria,
                                Contenido = contenido
                            }
                        ]
                    }
                ]
            },
            Iteracion = 1,
            MetadataEntradasContextoIA =
            [
                new MetadataEntradaContextoIA
                {
                    ID = 1,
                    IDMensaje = 10,
                    IDProcesamientoInternoMensaje = 1,
                    Orden = 1,
                    IDRolContextoIA = "user",
                    IDTipoEntradaContextoIA = "mensaje_entrada",
                    Contenido = "Consulta el pedido 54013",
                    FechaEntrada = new DateTime(2026, 11, 5, 10, 0, 0)
                }
            ]
        };
    }

    private sealed class ManejadorHttpPrueba : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            const string respuesta =
                "{\"id\":\"gen-1\",\"model\":\"xiaomi/mimo-v2.6-flash\",\"provider\":\"Xiaomi\","
                + "\"choices\":[{\"index\":0,\"finish_reason\":\"stop\",\"message\":"
                + "{\"role\":\"assistant\",\"content\":\"{\\\"accion\\\":\\\"no_responder\\\",\\\"motivo\\\":\\\"ok\\\"}\"}}]}";
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(respuesta, Encoding.UTF8, "application/json")
            });
        }
    }
}
