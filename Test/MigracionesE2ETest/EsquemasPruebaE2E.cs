namespace MigracionesE2ETest;

/// <summary>
/// Esquemas propiedad de una prueba. Se registran con nombres únicos
/// <c>test_e2e_&lt;etiqueta&gt;_{Guid:N}</c> y se borran al terminar, aunque la prueba falle,
/// salvo que PER_TEST_CONSERVAR_ESQUEMAS=1.
/// </summary>
internal sealed class EsquemasPruebaE2E : IAsyncDisposable
{
    private readonly List<string> esquemas = [];

    public EsquemasPruebaE2E(MotorE2E motor)
    {
        Motor = motor;
    }

    public MotorE2E Motor { get; }

    public string Nuevo(string etiqueta)
    {
        string esquema = $"test_e2e_{etiqueta}_{Guid.NewGuid():N}";
        esquemas.Add(esquema);
        return esquema;
    }

    public async ValueTask DisposeAsync()
    {
        List<Exception> errores = [];

        foreach (string esquema in esquemas)
        {
            try
            {
                await BaseDatosE2E.EliminarEsquemaAsync(Motor, esquema);
            }
            catch (Exception excepcion)
            {
                errores.Add(excepcion);
            }
        }

        if (errores.Count > 0)
        {
            throw new AggregateException(
                "No se pudieron borrar todos los esquemas de la prueba.",
                errores);
        }
    }
}
