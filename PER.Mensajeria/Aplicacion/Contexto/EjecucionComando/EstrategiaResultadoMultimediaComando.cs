using PER.Comandos.Tipos.Resultado;
using PER.Mensajeria.Aplicacion.Contexto.Multimedia;
using PER.Mensajeria.Core.Comandos;
using PER.Mensajeria.Core.Multimedia;

namespace PER.Mensajeria.Aplicacion.Contexto.EjecucionComando;

public sealed class EstrategiaResultadoMultimediaComando : IEstrategiaResultadoComando
{
    private readonly ConfiguracionMultimediaComando configuracion;
    private readonly IRegistroProveedoresUrlMultimedia registroProveedores;

    public EstrategiaResultadoMultimediaComando(
        ConfiguracionMultimediaComando? configuracion = null,
        IRegistroProveedoresUrlMultimedia? registroProveedores = null)
    {
        this.configuracion = configuracion ?? new ConfiguracionMultimediaComando();
        this.registroProveedores = registroProveedores ?? new RegistroProveedoresUrlMultimedia();
    }

    public Type TipoResultado => typeof(ResultadoMultimediaComando);

    public Resultado<PlanProcesamientoResultadoComando> Procesar(IResultadoComandoContexto resultado)
    {
        ArgumentNullException.ThrowIfNull(resultado);
        ResultadoMultimediaComando multimedia = (ResultadoMultimediaComando)resultado;

        try
        {
            multimedia.Validar();
        }
        catch (ArgumentException ex)
        {
            return Resultado<PlanProcesamientoResultadoComando>.Fallo(ex.Message);
        }

        if (multimedia.Elementos.Count > configuracion.MaximoElementosPorResultado)
        {
            return Resultado<PlanProcesamientoResultadoComando>.Fallo(
                $"El resultado multimedia '{multimedia.Texto ?? "sin texto"}' tiene {multimedia.Elementos.Count} elementos y el maximo es {configuracion.MaximoElementosPorResultado}.");
        }

        List<ElementoMultimediaContexto> elementos = [];
        HashSet<string> identificadoresNormalizados = new(StringComparer.OrdinalIgnoreCase);

        for (int indice = 0; indice < multimedia.Elementos.Count; indice++)
        {
            ElementoMultimedia elemento = multimedia.Elementos[indice];

            string idNormalizado = elemento.Identificador.Trim();
            if (!identificadoresNormalizados.Add(idNormalizado))
            {
                return Resultado<PlanProcesamientoResultadoComando>.Fallo(
                    $"El identificador '{elemento.Identificador}' está repetido en el resultado multimedia al compararlo sin distinguir mayúsculas ni espacios extremos.");
            }

            if (elemento.Identificador.Length > 128)
            {
                return Resultado<PlanProcesamientoResultadoComando>.Fallo(
                    $"El campo Identificador del elemento multimedia '{elemento.Identificador}' excede la longitud maxima de 128 caracteres.");
            }

            if (elemento.TipoContenido.TipoMensaje.Length > 32)
            {
                return Resultado<PlanProcesamientoResultadoComando>.Fallo(
                    $"El campo TipoMensaje del elemento multimedia '{elemento.Identificador}' excede la longitud maxima de 32 caracteres.");
            }

            if (elemento.TipoContenido.Mime.Length > 128)
            {
                return Resultado<PlanProcesamientoResultadoComando>.Fallo(
                    $"El campo Mime del elemento multimedia '{elemento.Identificador}' excede la longitud maxima de 128 caracteres.");
            }

            if (elemento.TipoContenido.Extension.Length > 32)
            {
                return Resultado<PlanProcesamientoResultadoComando>.Fallo(
                    $"El campo Extension del elemento multimedia '{elemento.Identificador}' excede la longitud maxima de 32 caracteres.");
            }

            if (elemento.Referencia.Clave.Length > 1024)
            {
                return Resultado<PlanProcesamientoResultadoComando>.Fallo(
                    $"El campo Clave del elemento multimedia '{elemento.Identificador}' excede la longitud maxima de 1024 caracteres.");
            }

            if (elemento.NombreArchivo?.Length > 512)
            {
                return Resultado<PlanProcesamientoResultadoComando>.Fallo(
                    $"El campo NombreArchivo del elemento multimedia '{elemento.Identificador}' excede la longitud maxima de 512 caracteres.");
            }

            if (elemento.Pie?.Length > 1024)
            {
                return Resultado<PlanProcesamientoResultadoComando>.Fallo(
                    $"El campo Pie del elemento multimedia '{elemento.Identificador}' excede la longitud maxima de 1024 caracteres.");
            }

            string? proveedor = string.IsNullOrWhiteSpace(elemento.Referencia.Proveedor)
                ? registroProveedores.Predeterminado
                : elemento.Referencia.Proveedor;

            if (string.IsNullOrWhiteSpace(proveedor))
            {
                return Resultado<PlanProcesamientoResultadoComando>.Fallo(
                    $"El elemento multimedia '{elemento.Identificador}' no indica proveedor y no hay un proveedor de URL multimedia predeterminado.");
            }

            if (proveedor.Length > 64)
            {
                return Resultado<PlanProcesamientoResultadoComando>.Fallo(
                    $"El campo Proveedor del elemento multimedia '{elemento.Identificador}' excede la longitud maxima de 64 caracteres.");
            }

            if (!registroProveedores.Existe(proveedor))
            {
                return Resultado<PlanProcesamientoResultadoComando>.Fallo(
                    $"El proveedor de URL multimedia '{proveedor}' del elemento '{elemento.Identificador}' no esta registrado.");
            }

            elementos.Add(new ElementoMultimediaContexto
            {
                Orden = indice + 1,
                Identificador = elemento.Identificador,
                TipoMensaje = elemento.TipoContenido.TipoMensaje,
                Mime = elemento.TipoContenido.Mime,
                Extension = elemento.TipoContenido.Extension,
                Proveedor = proveedor,
                Clave = elemento.Referencia.Clave,
                NombreArchivo = elemento.NombreArchivo,
                TamanoBytes = elemento.TamanoBytes,
                Pie = elemento.Pie,
                VigenteHasta = multimedia.VigenteHasta
            });
        }

        string contenidoLimpioParaIA = PresentacionResultadoComandoMultimedia.Formatear(multimedia);

        return Resultado<PlanProcesamientoResultadoComando>.Exito(
            new PlanProcesamientoResultadoComando
            {
                ContenidoParaIA = contenidoLimpioParaIA,
                ElementosMultimedia = elementos
            });
    }
}
