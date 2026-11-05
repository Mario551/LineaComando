using PER.Mensajeria.Aplicacion.Contexto.Salida;
using PER.Mensajeria.Aplicacion.Contexto.Salida.Estrategias;

namespace AplicacionTest.Infraestructura;

public static class LectorMensajesSalientesPrueba
{
    public static LectorMensajesSalientes Crear(
        ConfiguracionTiposMensajeSalida? configuracion = null)
    {
        return new LectorMensajesSalientes(
        [
            new EstrategiaLecturaTextoMensajeSaliente(),
            new EstrategiaLecturaUbicacionMensajeSaliente(),
            new EstrategiaLecturaBotonesMensajeSaliente(),
            new EstrategiaLecturaListaMensajeSaliente(),
            new EstrategiaLecturaContactoMensajeSaliente()
        ],
        configuracion);
    }
}
