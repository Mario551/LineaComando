using System.Text.Json;
using PER.Mensajeria.Aplicacion.Contexto;
using PER.Mensajeria.Core.Constante;

namespace PER.Mensajeria.Aplicacion.Contexto.Salida.Estrategias;

/// <summary>
/// Protocolo de las listas de opciones agrupadas en secciones.
/// </summary>
public sealed class EstrategiaLecturaListaMensajeSaliente :
    IEstrategiaLecturaMensajeSaliente
{
    private const int LongitudMinimaCuerpo = 1;
    private const int LongitudMaximaCuerpo = 1024;
    private const int LongitudMaximaEncabezado = 60;
    private const int LongitudMaximaPie = 60;
    private const int LongitudMinimaTextoBoton = 1;
    private const int LongitudMaximaTextoBoton = 20;
    private const int MinimoSecciones = 1;
    private const int MaximoSecciones = 10;
    private const int LongitudMaximaTituloSeccion = 24;
    private const int MinimoFilasPorSeccion = 1;
    private const int MinimoFilasTotales = 1;
    private const int MaximoFilasTotales = 10;
    private const int LongitudMinimaTituloFila = 1;
    private const int LongitudMaximaTituloFila = 24;
    private const int LongitudMaximaDescripcionFila = 72;
    private const int LongitudMinimaIdentificador = 1;
    private const int LongitudMaximaIdentificador = 200;

    public string TipoMensaje => TipoMensajeConstante.Lista;

    public string DescripcionProtocolo =>
        "{\"tipoMensaje\":\"lista\",\"contenido\":\"Elige una opcion\","
        + "\"textoBoton\":\"Ver opciones\",\"secciones\":[{\"titulo\":\"Productos\","
        + "\"filas\":[{\"id\":\"op-1\",\"titulo\":\"Producto 1\","
        + "\"descripcion\":\"Opcion 1\"}]}]}. "
        + "El contenido tiene entre 1 y 1024 caracteres; encabezado y pie hasta 60. "
        + "'textoBoton' tiene de 1 a 20 caracteres, sin emojis ni markdown. De 1 a 10 "
        + "secciones (titulo obligatorio si hay mas de una) y de 1 a 10 filas en total; "
        + "titulo de fila de 1 a 24 caracteres y descripcion hasta 72. Los ids tienen "
        + "de 1 a 200 caracteres, no llevan espacios al inicio ni al fin y no se repiten.";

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
        TextoMensajeSaliente.ValidarOpcional(
            encabezado,
            "encabezado",
            LongitudMaximaEncabezado,
            errores);

        string? pie = JsonMensajeSaliente.LeerTexto(mensaje, "pie");
        TextoMensajeSaliente.ValidarOpcional(
            pie,
            "pie",
            LongitudMaximaPie,
            errores);

        string? textoBoton = JsonMensajeSaliente.LeerTexto(mensaje, "textoBoton");
        TextoMensajeSaliente.ValidarObligatorio(
            textoBoton,
            "textoBoton",
            LongitudMinimaTextoBoton,
            LongitudMaximaTextoBoton,
            errores);

        if (!string.IsNullOrEmpty(textoBoton)
            && TextoMensajeSaliente.TieneEmojiOMarkdown(textoBoton))
        {
            errores.Add("El campo 'textoBoton' no admite emojis ni markdown.");
        }

        List<OpcionMensajeSalienteContexto> opciones = [];
        if (!JsonMensajeSaliente.TryLeerArreglo(mensaje, "secciones", out JsonElement secciones))
        {
            errores.Add("El campo 'secciones' es obligatorio.");
        }
        else
        {
            LeerSecciones(secciones, opciones, errores);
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
                Pie = pie,
                TextoBoton = textoBoton
            },
            Opciones = opciones
        });
    }

    private static void LeerSecciones(
        JsonElement secciones,
        List<OpcionMensajeSalienteContexto> opciones,
        List<string> errores)
    {
        int cantidadSecciones = secciones.GetArrayLength();
        if (cantidadSecciones < MinimoSecciones || cantidadSecciones > MaximoSecciones)
        {
            errores.Add(
                $"Se requieren entre {MinimoSecciones} y {MaximoSecciones} secciones; "
                + $"se recibieron {cantidadSecciones}.");
            return;
        }

        bool tituloObligatorio = cantidadSecciones > 1;
        int totalFilas = 0;
        int orden = 0;
        HashSet<string> identificadores = new(StringComparer.Ordinal);
        int indiceSeccion = 0;

        foreach (JsonElement seccion in secciones.EnumerateArray())
        {
            int indice = indiceSeccion++;
            string? tituloSeccion = JsonMensajeSaliente.LeerTexto(seccion, "titulo");

            if (tituloObligatorio)
            {
                TextoMensajeSaliente.ValidarObligatorio(
                    tituloSeccion,
                    $"secciones[{indice}].titulo",
                    1,
                    LongitudMaximaTituloSeccion,
                    errores);
            }
            else
            {
                TextoMensajeSaliente.ValidarOpcional(
                    tituloSeccion,
                    $"secciones[{indice}].titulo",
                    LongitudMaximaTituloSeccion,
                    errores);
            }

            if (!JsonMensajeSaliente.TryLeerArreglo(seccion, "filas", out JsonElement filas))
            {
                errores.Add($"La seccion {indice + 1} debe tener al menos una fila.");
                continue;
            }

            int cantidadFilas = filas.GetArrayLength();
            if (cantidadFilas < MinimoFilasPorSeccion)
            {
                errores.Add($"La seccion {indice + 1} debe tener al menos una fila.");
            }

            totalFilas += cantidadFilas;

            int indiceFila = 0;
            foreach (JsonElement fila in filas.EnumerateArray())
            {
                orden++;
                LeerFila(
                    fila,
                    $"secciones[{indice}].filas[{indiceFila}]",
                    orden,
                    tituloSeccion,
                    identificadores,
                    opciones,
                    errores);
                indiceFila++;
            }
        }

        if (totalFilas < MinimoFilasTotales || totalFilas > MaximoFilasTotales)
        {
            errores.Add(
                $"La lista debe tener entre {MinimoFilasTotales} y {MaximoFilasTotales} "
                + $"filas en total; tiene {totalFilas}.");
        }
    }

    private static void LeerFila(
        JsonElement fila,
        string ruta,
        int orden,
        string? tituloSeccion,
        HashSet<string> identificadores,
        List<OpcionMensajeSalienteContexto> opciones,
        List<string> errores)
    {
        string? identificador = JsonMensajeSaliente.LeerTexto(fila, "id");
        string? titulo = JsonMensajeSaliente.LeerTexto(fila, "titulo");
        string? descripcion = JsonMensajeSaliente.LeerTexto(fila, "descripcion");

        TextoMensajeSaliente.ValidarObligatorio(
            identificador,
            $"{ruta}.id",
            LongitudMinimaIdentificador,
            LongitudMaximaIdentificador,
            errores);

        if (!string.IsNullOrEmpty(identificador))
        {
            if (TextoMensajeSaliente.TieneEspaciosAlInicioOFin(identificador))
            {
                errores.Add(
                    $"El id de la fila {orden} no puede tener espacios al inicio ni al fin.");
            }

            if (!identificadores.Add(identificador))
            {
                errores.Add(
                    $"El identificador '{identificador}' esta repetido en el mensaje.");
            }
        }

        TextoMensajeSaliente.ValidarObligatorio(
            titulo,
            $"{ruta}.titulo",
            LongitudMinimaTituloFila,
            LongitudMaximaTituloFila,
            errores);

        TextoMensajeSaliente.ValidarOpcional(
            descripcion,
            $"{ruta}.descripcion",
            LongitudMaximaDescripcionFila,
            errores);

        opciones.Add(new OpcionMensajeSalienteContexto
        {
            Orden = orden,
            Seccion = tituloSeccion,
            Identificador = identificador ?? string.Empty,
            Titulo = titulo ?? string.Empty,
            Descripcion = descripcion
        });
    }
}
