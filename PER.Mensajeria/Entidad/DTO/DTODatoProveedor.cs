namespace PER.Mensajeria.Entidad.DTO;

/// <summary>
/// Par clave/valor con un dato que aporta el proveedor de mensajeria y que viaja
/// junto al mensaje entrante, por ejemplo para notificar al administrador.
/// </summary>
public class DTODatoProveedor
{
    public string Clave { get; set; } = string.Empty;
    public string Valor { get; set; } = string.Empty;
}
