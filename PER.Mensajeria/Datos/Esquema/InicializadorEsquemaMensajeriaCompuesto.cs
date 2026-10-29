using PER.Mensajeria.Datos.Migraciones;

namespace PER.Mensajeria.Datos.Esquema;

/// <summary>
/// Verificacion del arranque: no crea tablas. Comprueba que el esquema ya tenga
/// aplicadas todas las migraciones del nucleo y de cada modulo registrado; si falta
/// alguna, aborta indicando como aplicar las migraciones.
/// </summary>
public class InicializadorEsquemaMensajeriaCompuesto : IInicializadorEsquemaMensajeria
{
    private const string NombreComponenteMensajeria = "mensajeria";
    private const string CadenaConexionOculta = "\"...\"";

    private readonly ConfiguracionInicializacionEsquemaMensajeria configuracion;
    private readonly IEnumerable<IInicializadorModuloEsquemaMensajeria> inicializadoresModulos;

    public InicializadorEsquemaMensajeriaCompuesto(
        ConfiguracionInicializacionEsquemaMensajeria configuracion,
        IEnumerable<IInicializadorModuloEsquemaMensajeria> inicializadoresModulos)
    {
        this.configuracion = configuracion;
        this.inicializadoresModulos = inicializadoresModulos;
    }

    public async Task InicializarAsync(CancellationToken cancellationToken = default)
    {
        configuracion.Validar();
        string esquema = configuracion.ObtenerEsquema();
        MotorBaseDatosMigracion motor = configuracion.ObtenerMotorMigracion();
        MigradorMensajeria migrador = new();

        List<(string Nombre, IReadOnlyList<string> Pendientes)> pendientesPorComponente = [];
        IReadOnlyList<string> pendientesNucleo = await migrador.ObtenerPendientesAsync(
            motor,
            configuracion.CadenaConexion,
            esquema,
            ComponenteMigracion.Mensajeria,
            cancellationToken);
        if (pendientesNucleo.Count > 0)
        {
            pendientesPorComponente.Add((NombreComponenteMensajeria, pendientesNucleo));
        }

        List<string> modulos = [];
        foreach (IInicializadorModuloEsquemaMensajeria inicializador in inicializadoresModulos)
        {
            modulos.Add(inicializador.Nombre);
            IReadOnlyList<string> pendientes = await inicializador.ObtenerPendientesAsync(
                configuracion,
                cancellationToken);
            if (pendientes.Count > 0)
            {
                pendientesPorComponente.Add((inicializador.Nombre, pendientes));
            }
        }

        if (pendientesPorComponente.Count == 0)
        {
            return;
        }

        throw new InvalidOperationException(
            CrearMensajePendientes(esquema, motor, modulos, pendientesPorComponente));
    }

    private static string CrearMensajePendientes(
        string esquema,
        MotorBaseDatosMigracion motor,
        IReadOnlyList<string> modulos,
        IReadOnlyList<(string Nombre, IReadOnlyList<string> Pendientes)> pendientes)
    {
        string detalle = string.Join(
            "; ",
            pendientes.Select(componente =>
                $"{componente.Nombre}: {string.Join(", ", componente.Pendientes)}"));
        string proveedor = motor == MotorBaseDatosMigracion.PostgreSql
            ? "postgresql"
            : "sqlserver";
        string listaModulos = modulos.Count == 0 ? "-" : string.Join(" ", modulos);

        return
            $"Faltan migraciones en el esquema '{esquema}' ({detalle}).\n" +
            $"Aplícalas antes de arrancar: ./migrar.sh --proveedor {proveedor} " +
            $"--conexion {CadenaConexionOculta} --esquema-mensajeria {esquema} " +
            $"--modulos-mensajeria {listaModulos}";
    }
}
