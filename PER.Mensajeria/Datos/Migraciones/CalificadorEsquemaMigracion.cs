using Microsoft.EntityFrameworkCore.Migrations.Operations;

namespace PER.Mensajeria.Datos.Migraciones;

/// <summary>
/// Asigna el esquema destino a las operaciones de una migracion generada sin esquema.
/// Las operaciones se modifican en el sitio mientras dura la generacion y se restauran
/// al liberar la instancia: asi una misma lista puede reutilizarse en el mismo proceso
/// con otro esquema sin que los valores se mezclen.
/// </summary>
internal sealed class CalificadorEsquemaMigracion : IDisposable
{
    private readonly List<Action> restauraciones = [];

    private CalificadorEsquemaMigracion()
    {
    }

    public static CalificadorEsquemaMigracion Aplicar(
        IReadOnlyList<MigrationOperation> operaciones,
        string esquema,
        out IReadOnlyList<MigrationOperation> operacionesCalificadas)
    {
        CalificadorEsquemaMigracion calificador = new();
        List<MigrationOperation> calificadas = new(operaciones.Count + 1);

        if (!operaciones.OfType<EnsureSchemaOperation>().Any())
        {
            calificadas.Add(new EnsureSchemaOperation { Name = esquema });
        }

        foreach (MigrationOperation operacion in operaciones)
        {
            calificador.Calificar(operacion, esquema);
            calificadas.Add(operacion);
        }

        operacionesCalificadas = calificadas;
        return calificador;
    }

    public void Dispose()
    {
        // Se restaura en orden inverso por si hubiera operaciones anidadas compartidas.
        for (int indice = restauraciones.Count - 1; indice >= 0; indice--)
        {
            restauraciones[indice]();
        }

        restauraciones.Clear();
    }

    private void Calificar(MigrationOperation operacion, string esquema)
    {
        switch (operacion)
        {
            case CreateTableOperation crearTabla:
                Calificar(() => crearTabla.Schema, valor => crearTabla.Schema = valor, esquema);

                foreach (ColumnOperation columna in crearTabla.Columns)
                {
                    Calificar(() => columna.Schema, valor => columna.Schema = valor, esquema);
                }

                if (crearTabla.PrimaryKey is not null)
                {
                    Calificar(crearTabla.PrimaryKey, esquema);
                }

                foreach (AddForeignKeyOperation llaveForanea in crearTabla.ForeignKeys)
                {
                    Calificar(llaveForanea, esquema);
                }

                foreach (AddUniqueConstraintOperation restriccionUnica in crearTabla.UniqueConstraints)
                {
                    Calificar(restriccionUnica, esquema);
                }

                foreach (AddCheckConstraintOperation restriccionCheck in crearTabla.CheckConstraints)
                {
                    Calificar(restriccionCheck, esquema);
                }

                break;
            case DropTableOperation eliminarTabla:
                Calificar(() => eliminarTabla.Schema, valor => eliminarTabla.Schema = valor, esquema);
                break;
            case RenameTableOperation renombrarTabla:
                Calificar(() => renombrarTabla.Schema, valor => renombrarTabla.Schema = valor, esquema);
                Calificar(() => renombrarTabla.NewSchema, valor => renombrarTabla.NewSchema = valor, esquema);
                break;
            case AlterTableOperation alterarTabla:
                Calificar(() => alterarTabla.Schema, valor => alterarTabla.Schema = valor, esquema);
                if (alterarTabla.OldTable is not null)
                {
                    Calificar(() => alterarTabla.OldTable.Schema, valor => alterarTabla.OldTable.Schema = valor, esquema);
                }

                break;
            case AddColumnOperation agregarColumna:
                Calificar(() => agregarColumna.Schema, valor => agregarColumna.Schema = valor, esquema);
                break;
            case AlterColumnOperation alterarColumna:
                Calificar(() => alterarColumna.Schema, valor => alterarColumna.Schema = valor, esquema);
                if (alterarColumna.OldColumn is not null)
                {
                    Calificar(() => alterarColumna.OldColumn.Schema, valor => alterarColumna.OldColumn.Schema = valor, esquema);
                }

                break;
            case DropColumnOperation eliminarColumna:
                Calificar(() => eliminarColumna.Schema, valor => eliminarColumna.Schema = valor, esquema);
                break;
            case RenameColumnOperation renombrarColumna:
                Calificar(() => renombrarColumna.Schema, valor => renombrarColumna.Schema = valor, esquema);
                break;
            case CreateIndexOperation crearIndice:
                Calificar(() => crearIndice.Schema, valor => crearIndice.Schema = valor, esquema);
                break;
            case DropIndexOperation eliminarIndice:
                Calificar(() => eliminarIndice.Schema, valor => eliminarIndice.Schema = valor, esquema);
                break;
            case RenameIndexOperation renombrarIndice:
                Calificar(() => renombrarIndice.Schema, valor => renombrarIndice.Schema = valor, esquema);
                break;
            case AddPrimaryKeyOperation agregarLlavePrimaria:
                Calificar(() => agregarLlavePrimaria.Schema, valor => agregarLlavePrimaria.Schema = valor, esquema);
                break;
            case DropPrimaryKeyOperation eliminarLlavePrimaria:
                Calificar(() => eliminarLlavePrimaria.Schema, valor => eliminarLlavePrimaria.Schema = valor, esquema);
                break;
            case AddUniqueConstraintOperation agregarRestriccionUnica:
                Calificar(() => agregarRestriccionUnica.Schema, valor => agregarRestriccionUnica.Schema = valor, esquema);
                break;
            case DropUniqueConstraintOperation eliminarRestriccionUnica:
                Calificar(() => eliminarRestriccionUnica.Schema, valor => eliminarRestriccionUnica.Schema = valor, esquema);
                break;
            case AddCheckConstraintOperation agregarRestriccionCheck:
                Calificar(() => agregarRestriccionCheck.Schema, valor => agregarRestriccionCheck.Schema = valor, esquema);
                break;
            case DropCheckConstraintOperation eliminarRestriccionCheck:
                Calificar(() => eliminarRestriccionCheck.Schema, valor => eliminarRestriccionCheck.Schema = valor, esquema);
                break;
            case AddForeignKeyOperation agregarLlaveForanea:
                Calificar(agregarLlaveForanea, esquema);
                break;
            case DropForeignKeyOperation eliminarLlaveForanea:
                Calificar(() => eliminarLlaveForanea.Schema, valor => eliminarLlaveForanea.Schema = valor, esquema);
                break;
            case InsertDataOperation insertarDatos:
                Calificar(() => insertarDatos.Schema, valor => insertarDatos.Schema = valor, esquema);
                break;
            case UpdateDataOperation actualizarDatos:
                Calificar(() => actualizarDatos.Schema, valor => actualizarDatos.Schema = valor, esquema);
                break;
            case DeleteDataOperation eliminarDatos:
                Calificar(() => eliminarDatos.Schema, valor => eliminarDatos.Schema = valor, esquema);
                break;
            case CreateSequenceOperation crearSecuencia:
                Calificar(() => crearSecuencia.Schema, valor => crearSecuencia.Schema = valor, esquema);
                break;
            case AlterSequenceOperation alterarSecuencia:
                Calificar(() => alterarSecuencia.Schema, valor => alterarSecuencia.Schema = valor, esquema);
                if (alterarSecuencia.OldSequence is CreateSequenceOperation secuenciaAnterior)
                {
                    Calificar(() => secuenciaAnterior.Schema, valor => secuenciaAnterior.Schema = valor, esquema);
                }

                break;
            case DropSequenceOperation eliminarSecuencia:
                Calificar(() => eliminarSecuencia.Schema, valor => eliminarSecuencia.Schema = valor, esquema);
                break;
            case RestartSequenceOperation reiniciarSecuencia:
                Calificar(() => reiniciarSecuencia.Schema, valor => reiniciarSecuencia.Schema = valor, esquema);
                break;
            case RenameSequenceOperation renombrarSecuencia:
                Calificar(() => renombrarSecuencia.Schema, valor => renombrarSecuencia.Schema = valor, esquema);
                Calificar(() => renombrarSecuencia.NewSchema, valor => renombrarSecuencia.NewSchema = valor, esquema);
                break;
        }
    }

    private void Calificar(AddForeignKeyOperation llaveForanea, string esquema)
    {
        Calificar(() => llaveForanea.Schema, valor => llaveForanea.Schema = valor, esquema);
        Calificar(() => llaveForanea.PrincipalSchema, valor => llaveForanea.PrincipalSchema = valor, esquema);
    }

    private void Calificar(AddPrimaryKeyOperation llavePrimaria, string esquema)
    {
        Calificar(() => llavePrimaria.Schema, valor => llavePrimaria.Schema = valor, esquema);
    }

    private void Calificar(AddUniqueConstraintOperation restriccionUnica, string esquema)
    {
        Calificar(() => restriccionUnica.Schema, valor => restriccionUnica.Schema = valor, esquema);
    }

    private void Calificar(AddCheckConstraintOperation restriccionCheck, string esquema)
    {
        Calificar(() => restriccionCheck.Schema, valor => restriccionCheck.Schema = valor, esquema);
    }

    private void Calificar(Func<string?> obtener, Action<string?> asignar, string esquema)
    {
        if (!string.IsNullOrWhiteSpace(obtener()))
        {
            return;
        }

        string? original = obtener();
        asignar(esquema);
        restauraciones.Add(() => asignar(original));
    }
}
