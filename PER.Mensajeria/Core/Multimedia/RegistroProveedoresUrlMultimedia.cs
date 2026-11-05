namespace PER.Mensajeria.Core.Multimedia;

/// <summary>
/// Registro en memoria de nombres de proveedores de URL. Lo usa el builder para
/// validar los nombres y la aplicacion para resolver referencias. La resolucion
/// real del servicio se hace por clave de .NET con el nombre registrado.
/// </summary>
public sealed class RegistroProveedoresUrlMultimedia : IRegistroProveedoresUrlMultimedia
{
    private readonly List<string> nombres = [];

    public IReadOnlyCollection<string> Nombres => nombres;

    public string? Predeterminado { get; private set; }

    public bool Existe(string? nombre)
    {
        return !string.IsNullOrWhiteSpace(nombre)
            && nombres.Contains(nombre, StringComparer.Ordinal);
    }

    /// <summary>
    /// Da de alta un nombre. Un nombre vacio, repetido o un segundo predeterminado
    /// es un error de configuracion. Con un unico proveedor, ese es el predeterminado.
    /// </summary>
    public void Registrar(string nombre, bool predeterminado = false)
    {
        if (string.IsNullOrWhiteSpace(nombre))
        {
            throw new ArgumentException(
                "El nombre del proveedor de URL multimedia no puede estar vacio.",
                nameof(nombre));
        }

        if (Existe(nombre))
        {
            throw new InvalidOperationException(
                $"El proveedor de URL multimedia '{nombre}' ya esta registrado.");
        }

        if (predeterminado && Predeterminado is not null)
        {
            throw new InvalidOperationException(
                $"Ya hay un proveedor de URL multimedia predeterminado ('{Predeterminado}'); "
                + $"'{nombre}' no puede serlo tambien.");
        }

        nombres.Add(nombre);

        if (predeterminado || nombres.Count == 1)
        {
            Predeterminado = nombre;
        }
    }
}
