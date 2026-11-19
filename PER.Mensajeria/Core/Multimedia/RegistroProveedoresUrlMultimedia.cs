namespace PER.Mensajeria.Core.Multimedia;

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

    /// <summary>Nombre vacío, repetido o segundo predeterminado es error; con un único proveedor, ese es el predeterminado.</summary>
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
