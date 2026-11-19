namespace PER.Mensajeria.Aplicacion.RegistrarMensajeEntrante;

public interface IReglaProcesamientoMensajeEntrante
{
    AccionProcesamientoMensajeEntrante ObtenerAccion(string tipoMensaje);
}
