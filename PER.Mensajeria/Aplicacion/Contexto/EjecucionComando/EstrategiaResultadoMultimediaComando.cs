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

        for (int indice = 0; indice < multimedia.Elementos.Count; indice++)
        {
            ElementoMultimedia elemento = multimedia.Elementos[indice];
            string? proveedor = string.IsNullOrWhiteSpace(elemento.Referencia.Proveedor)
                ? registroProveedores.Predeterminado
                : elemento.Referencia.Proveedor;

            if (string.IsNullOrWhiteSpace(proveedor))
            {
                return Resultado<PlanProcesamientoResultadoComando>.Fallo(
                    $"La referencia multimedia '{elemento.Referencia.Clave}' no indica proveedor y no hay un proveedor de URL multimedia predeterminado.");
            }

            if (!registroProveedores.Existe(proveedor))
            {
                return Resultado<PlanProcesamientoResultadoComando>.Fallo(
                    $"El proveedor de URL multimedia '{proveedor}' de la referencia '{elemento.Referencia.Clave}' no esta registrado.");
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
