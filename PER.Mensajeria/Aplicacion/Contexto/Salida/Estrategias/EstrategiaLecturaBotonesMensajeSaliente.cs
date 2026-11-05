using System.Text.Json;
using PER.Mensajeria.Aplicacion.Contexto;
using PER.Mensajeria.Core.Constante;

namespace PER.Mensajeria.Aplicacion.Contexto.Salida.Estrategias;

/// <summary>
/// Protocolo de los mensajes con botones de respuesta rapida.
/// </summary>
public sealed class EstrategiaLecturaBotonesMensajeSaliente :
    IEstrategiaLecturaMensajeSaliente
{
    private const int LongitudMinimaCuerpo = 1;
    private const int LongitudMaximaCuerpo = 1024;
    private const int LongitudMinimaEncabezado = 1;
    private const int LongitudMaximaEncabezado = 60;
    private const int LongitudMinimaPie = 1;
    private const int LongitudMaximaPie = 60;
    private const int MinimoBotones = 1;
    private const int MaximoBotones = 3;
    private const int LongitudMinimaTitulo = 1;
    private const int LongitudMaximaTitulo = 20;
    private const int LongitudMinimaIdentificador = 1;
    private const int LongitudMaximaIdentificador = 200;

    public string TipoMensaje => TipoMensajeConstante.Botones;

    public string DescripcionProtocolo =>
        "{\"tipoMensaje\":\"botones\",\"contenido\":\"Confirmas el pedido?\","
        + "\"botones\":[{\"id\":\"si\",\"titulo\":\"Si\"},{\"id\":\"no\",\"titulo\":\"No\"}]}. "
        + "El contenido tiene entre 1 y 1024 caracteres. Se admiten de 1 a 3 botones, "
        + "con id de 1 a 200 y titulo de 1 a 20, sin emojis ni markdown en el titulo. "
        + "Encabezado y pie son opcionales, de 1 a 60 caracteres. Los ids y los "
        + "titulos no se repiten.";

    public ResultadoLecturaMensajeSaliente Leer(JsonElement mensaje)
    {
        List<string> errores = [];

        string? cuerpo = JsonMensajeSaliente.LeerTexto(mensaje, "contenido");
        TextoMensajeSaliente.ValidarObligatorio(
            cuerpo,
            "contenido",
            LongitudMinimaCuerpo,
            LongitudMaximaCuerpo,
            errores);

        string? encabezado = JsonMensajeSaliente.LeerTexto(mensaje, "encabezado");
        if (encabezado is not null)
        {
            TextoMensajeSaliente.ValidarObligatorio(
                encabezado,
                "encabezado",
                LongitudMinimaEncabezado,
                LongitudMaximaEncabezado,
                errores);
        }

        string? pie = JsonMensajeSaliente.LeerTexto(mensaje, "pie");
        if (pie is not null)
        {
            TextoMensajeSaliente.ValidarObligatorio(
                pie,
                "pie",
                LongitudMinimaPie,
                LongitudMaximaPie,
                errores);
        }

        List<OpcionMensajeSalienteContexto> opciones = [];
        if (!JsonMensajeSaliente.TryLeerArreglo(mensaje, "botones", out JsonElement botones))
        {
            errores.Add("El campo 'botones' es obligatorio.");
        }
        else
        {
            int cantidad = botones.GetArrayLength();
            if (cantidad < MinimoBotones || cantidad > MaximoBotones)
            {
                errores.Add(
                    $"Se requieren entre {MinimoBotones} y {MaximoBotones} botones; "
                    + $"se recibieron {cantidad}.");
            }

            HashSet<string> identificadores = new(StringComparer.Ordinal);
            HashSet<string> titulos = new(StringComparer.Ordinal);
            int orden = 0;

            foreach (JsonElement boton in botones.EnumerateArray())
            {
                orden++;
                string? identificador = JsonMensajeSaliente.LeerTexto(boton, "id");
                string? titulo = JsonMensajeSaliente.LeerTexto(boton, "titulo");

                TextoMensajeSaliente.ValidarObligatorio(
                    identificador,
                    $"botones[{orden - 1}].id",
                    LongitudMinimaIdentificador,
                    LongitudMaximaIdentificador,
                    errores);

                if (!string.IsNullOrEmpty(identificador))
                {
                    if (TextoMensajeSaliente.TieneEspaciosAlInicioOFin(identificador))
                    {
                        errores.Add(
                            $"El id del boton {orden} no puede tener espacios al inicio ni al fin.");
                    }

                    if (!identificadores.Add(identificador))
                    {
                        errores.Add(
                            $"El identificador '{identificador}' esta repetido en el mensaje.");
                    }
                }

                TextoMensajeSaliente.ValidarObligatorio(
                    titulo,
                    $"botones[{orden - 1}].titulo",
                    LongitudMinimaTitulo,
                    LongitudMaximaTitulo,
                    errores);

                if (!string.IsNullOrEmpty(titulo))
                {
                    if (TextoMensajeSaliente.TieneEmojiOMarkdown(titulo))
                    {
                        errores.Add(
                            $"El titulo del boton {orden} no admite emojis ni markdown.");
                    }

                    if (!titulos.Add(titulo))
                    {
                        errores.Add(
                            $"El titulo '{titulo}' esta repetido en el mensaje.");
                    }
                }

                opciones.Add(new OpcionMensajeSalienteContexto
                {
                    Orden = orden,
                    Identificador = identificador ?? string.Empty,
                    Titulo = titulo ?? string.Empty
                });
            }
        }

        if (errores.Count > 0)
        {
            return ResultadoLecturaMensajeSaliente.Invalido(errores);
        }

        return ResultadoLecturaMensajeSaliente.Valido(new MensajeSalienteContexto
        {
            TipoMensaje = TipoMensaje,
            Contenido = cuerpo,
            FechaMensaje = DateTime.Now,
            Interactivo = new MensajeInteractivoSalienteContexto
            {
                Encabezado = encabezado,
                Pie = pie
            },
            Opciones = opciones
        });
    }
}
