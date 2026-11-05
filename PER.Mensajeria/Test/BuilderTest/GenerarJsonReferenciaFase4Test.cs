using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using PER.Mensajeria.API.Infobip;
using PER.Mensajeria.Entidad.DTO;
using PER.Mensajeria.Entidad.Infobip.DTO;

namespace BuilderTest;

/// <summary>
/// Genera los tres JSON de referencia de la fase 4 (botones con encabezado y pie,
/// lista con dos secciones y contacto con direccion) usando el adaptador real de
/// Infobip. No envia nada a WhatsApp.
/// Se ejecuta solo cuando se define <c>PER_GENERAR_JSON_FASE4=1</c>:
/// <code>
/// PER_GENERAR_JSON_FASE4=1 dotnet test PER.Mensajeria/Test/BuilderTest/BuilderTest.csproj \
///   --filter "FullyQualifiedName~GenerarJsonReferenciaFase4"
/// </code>
/// Los archivos quedan en <c>.claude/tareas/fase4-json-referencia/</c>.
/// </summary>
public class GenerarJsonReferenciaFase4Test
{
    private const string VariableGenerar = "PER_GENERAR_JSON_FASE4";
    private const string VariableRaizRepositorio = "PER_REPO_ROOT";
    private const string Cuenta = "573001112233";
    private const string Destinatario = "573163432479";

    [SkippableFact]
    public void GenerarJsonReferenciaFase4()
    {
        Skip.IfNot(
            Environment.GetEnvironmentVariable(VariableGenerar) == "1",
            $"Defina {VariableGenerar}=1 para regenerar los JSON de referencia de la fase 4.");

        AdaptadorMensajeSalidaInfobip adaptador = new(
        [
            new EstrategiaAdaptacionBotonesInfobip(),
            new EstrategiaAdaptacionListaInfobip(),
            new EstrategiaAdaptacionContactoInfobip()
        ]);
        string directorio = Path.Combine(
            ObtenerRaizRepositorio(),
            ".claude",
            "tareas",
            "fase4-json-referencia");
        Directory.CreateDirectory(directorio);

        Guardar(
            adaptador,
            directorio,
            "botones.json",
            CrearMensajeBotones());
        Guardar(
            adaptador,
            directorio,
            "lista.json",
            CrearMensajeLista());
        Guardar(
            adaptador,
            directorio,
            "contacto.json",
            CrearMensajeContacto());
    }

    private static void Guardar(
        AdaptadorMensajeSalidaInfobip adaptador,
        string directorio,
        string nombreArchivo,
        DTOMensajeSaliente mensaje)
    {
        DTOResultadoAdaptacionEnvioInfobip resultado = adaptador.Adaptar(
            new DTOEnvioMensajePendiente
            {
                IDEnvioMensaje = 123,
                Canal = "whatsapp",
                Cuenta = Cuenta,
                TipoDestinatario = "telefono",
                IdentificadorDestinatario = Destinatario,
                Mensaje = mensaje
            });

        Assert.True(
            resultado.Exitosa,
            $"El adaptador rechazo '{nombreArchivo}': {resultado.Error}");
        Assert.NotNull(resultado.Solicitud);
        Assert.False(string.IsNullOrWhiteSpace(resultado.Solicitud!.CuerpoJson));

        using JsonDocument documento = JsonDocument.Parse(
            resultado.Solicitud.CuerpoJson);
        string json = JsonSerializer.Serialize(
            documento.RootElement,
            new JsonSerializerOptions
            {
                WriteIndented = true,
                Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
            });
        File.WriteAllText(
            Path.Combine(directorio, nombreArchivo),
            json,
            new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
    }

    private static DTOMensajeSaliente CrearMensajeBotones()
    {
        return new DTOMensajeSaliente
        {
            TipoMensaje = "botones",
            Contenido = "¿Confirmas la cita del martes a las 10:00?",
            Interactivo = new DTOMensajeInteractivoSaliente
            {
                Encabezado = "Cita odontológica",
                Pie = "Responde para continuar"
            },
            Opciones =
            [
                new DTOOpcionMensajeSaliente
                {
                    Orden = 1,
                    Identificador = "si",
                    Titulo = "Sí"
                },
                new DTOOpcionMensajeSaliente
                {
                    Orden = 2,
                    Identificador = "no",
                    Titulo = "No"
                }
            ]
        };
    }

    private static DTOMensajeSaliente CrearMensajeLista()
    {
        return new DTOMensajeSaliente
        {
            TipoMensaje = "lista",
            Contenido = "Elige el día de tu cita.",
            Interactivo = new DTOMensajeInteractivoSaliente
            {
                Encabezado = "Agenda",
                Pie = "Horario de atención: 8:00 a 18:00",
                TextoBoton = "Ver días"
            },
            Opciones =
            [
                new DTOOpcionMensajeSaliente
                {
                    Orden = 1,
                    Seccion = "Esta semana",
                    Identificador = "lun",
                    Titulo = "Lunes",
                    Descripcion = "10:00 y 15:00"
                },
                new DTOOpcionMensajeSaliente
                {
                    Orden = 2,
                    Seccion = "Esta semana",
                    Identificador = "mar",
                    Titulo = "Martes",
                    Descripcion = "09:00 y 14:00"
                },
                new DTOOpcionMensajeSaliente
                {
                    Orden = 3,
                    Seccion = "Próxima semana",
                    Identificador = "lun2",
                    Titulo = "Lunes",
                    Descripcion = "11:00 y 16:00"
                },
                new DTOOpcionMensajeSaliente
                {
                    Orden = 4,
                    Seccion = "Próxima semana",
                    Identificador = "mar2",
                    Titulo = "Martes",
                    Descripcion = "08:00 y 13:00"
                }
            ]
        };
    }

    private static DTOMensajeSaliente CrearMensajeContacto()
    {
        return new DTOMensajeSaliente
        {
            TipoMensaje = "contacto",
            Contactos =
            [
                new DTOContactoMensaje
                {
                    Orden = 1,
                    NombreFormateado = "Ana Pérez",
                    Nombres = "Ana",
                    Apellidos = "Pérez",
                    Organizacion = "Consultorio Sonrisa",
                    Cargo = "Recepcionista",
                    Datos =
                    [
                        new DTODatoContactoMensaje
                        {
                            Tipo = "telefono",
                            Orden = 1,
                            Etiqueta = "CELL",
                            Valor = "+57 300 123 4567",
                            IdentificadorWhatsApp = "573001234567"
                        },
                        new DTODatoContactoMensaje
                        {
                            Tipo = "email",
                            Orden = 2,
                            Etiqueta = "WORK",
                            Valor = "ana@consultorio.example"
                        }
                    ],
                    Direcciones =
                    [
                        new DTODireccionContactoMensaje
                        {
                            Orden = 1,
                            Etiqueta = "WORK",
                            Calle = "Cl 10 # 20-30",
                            Ciudad = "Bogotá",
                            DepartamentoEstado = "Cundinamarca",
                            CodigoPostal = "110111",
                            Pais = "Colombia",
                            CodigoPais = "CO"
                        }
                    ]
                }
            ]
        };
    }

    private static string ObtenerRaizRepositorio()
    {
        string? configurada = Environment.GetEnvironmentVariable(
            VariableRaizRepositorio);
        if (!string.IsNullOrWhiteSpace(configurada))
        {
            return configurada;
        }

        DirectoryInfo? directorio = new(AppContext.BaseDirectory);
        while (directorio is not null)
        {
            if (File.Exists(Path.Combine(
                directorio.FullName,
                "PER.Mensajeria",
                "PER.Mensajeria.slnx")))
            {
                return directorio.FullName;
            }

            directorio = directorio.Parent;
        }

        throw new InvalidOperationException(
            "No se encontro la raiz del repositorio. Defina "
            + $"{VariableRaizRepositorio} con la ruta del repositorio.");
    }
}
