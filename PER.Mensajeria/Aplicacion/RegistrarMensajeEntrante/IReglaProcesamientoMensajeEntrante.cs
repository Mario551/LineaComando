namespace PER.Mensajeria.Aplicacion.RegistrarMensajeEntrante;

/// <summary>
/// Punto unico que decide que hacer con un mensaje entrante segun su tipo. La
/// implementacion actual es fija; las tareas de configuracion pueden sustituirla.
/// </summary>
public interface IReglaProcesamientoMensajeEntrante
{
    AccionProcesamientoMensajeEntrante ObtenerAccion(string tipoMensaje);
}
