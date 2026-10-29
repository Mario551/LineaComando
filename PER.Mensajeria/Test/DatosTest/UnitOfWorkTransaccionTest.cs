using Comun;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using PER.Mensajeria.Datos.Configuracion;
using PER.Mensajeria.Datos.Contexto;
using PER.Mensajeria.Datos.Migraciones;
using PER.Mensajeria.Datos.UnitOfWork;
using PER.Mensajeria.Entidad.DAO;

namespace DatosTest;

public class UnitOfWorkTransaccionTest
{
    public static IEnumerable<object[]> Motores
    {
        get
        {
            yield return new object[] { MotorBaseDatosTransaccionPrueba.PostgreSql };
            yield return new object[] { MotorBaseDatosTransaccionPrueba.SqlServer };
        }
    }

    [SkippableTheory]
    [MemberData(nameof(Motores))]
    public async Task BeginTransactionAsync_ConTransaccionActiva_DebeFallar(MotorBaseDatosTransaccionPrueba motor)
    {
        await using BaseDatosTransaccionPrueba baseDatos = await CrearBaseDePruebaAsync(motor);

        await using MensajeriaContextoDB contexto = baseDatos.CrearContexto();
        UnitOfWork unitOfWork = new(contexto);

        await unitOfWork.BeginTransactionAsync(CancellationToken.None);

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
                unitOfWork.BeginTransactionAsync(CancellationToken.None));

        await unitOfWork.RollbackTransactionAsync(CancellationToken.None);
    }

    [SkippableTheory]
    [MemberData(nameof(Motores))]
    public async Task CommitTransactionAsync_DebePersistirCambios(MotorBaseDatosTransaccionPrueba motor)
    {
        await using BaseDatosTransaccionPrueba baseDatos = await CrearBaseDePruebaAsync(motor);
        string cuenta = $"commit_{Guid.NewGuid():N}";

        await using MensajeriaContextoDB contexto = baseDatos.CrearContexto();
        DAOCanalComunicacion canal = await contexto.CanalesComunicacion.SingleAsync(canalActual => canalActual.Canal == "whatsapp");
        UnitOfWork unitOfWork = new(contexto);
        await unitOfWork.BeginTransactionAsync(CancellationToken.None);

        DAOCuentaCanal cuentaCanal = new()
        {
            IDCanalComunicacion = canal.ID,
            Cuenta = cuenta,
            Descripcion = "Cuenta commit",
            Activa = true
        };

        contexto.CuentasCanal.Add(cuentaCanal);
        await unitOfWork.SaveChangesAsync(CancellationToken.None);

        DAOConversacion conversacion = new()
        {
            IDCuentaCanal = cuentaCanal.ID,
            FechaCreacion = DateTime.Now,
            FechaActualizacion = DateTime.Now
        };

        await unitOfWork.ConversacionRepositorio.AgregarAsync(conversacion, CancellationToken.None);
        await unitOfWork.SaveChangesAsync(CancellationToken.None);
        await unitOfWork.CommitTransactionAsync(CancellationToken.None);

        await using MensajeriaContextoDB contextoVerificacion = baseDatos.CrearContexto();
        bool existe = await contextoVerificacion.Conversaciones.AnyAsync(
            conversacionActual => conversacionActual.ID == conversacion.ID,
            CancellationToken.None);

        Assert.True(existe);
    }

    [SkippableTheory]
    [MemberData(nameof(Motores))]
    public async Task RollbackTransactionAsync_DebeRevertirCambios(MotorBaseDatosTransaccionPrueba motor)
    {
        await using BaseDatosTransaccionPrueba baseDatos = await CrearBaseDePruebaAsync(motor);
        string cuenta = $"rollback_{Guid.NewGuid():N}";

        await using MensajeriaContextoDB contexto = baseDatos.CrearContexto();
        DAOCanalComunicacion canal = await contexto.CanalesComunicacion.SingleAsync(canalActual => canalActual.Canal == "whatsapp");
        UnitOfWork unitOfWork = new(contexto);
        await unitOfWork.BeginTransactionAsync(CancellationToken.None);

        DAOCuentaCanal cuentaCanal = new()
        {
            IDCanalComunicacion = canal.ID,
            Cuenta = cuenta,
            Descripcion = "Cuenta rollback",
            Activa = true
        };

        contexto.CuentasCanal.Add(cuentaCanal);
        await unitOfWork.SaveChangesAsync(CancellationToken.None);
        await unitOfWork.RollbackTransactionAsync(CancellationToken.None);

        await using MensajeriaContextoDB contextoVerificacion = baseDatos.CrearContexto();
        bool existe = await contextoVerificacion.CuentasCanal.AnyAsync(
            cuentaActual => cuentaActual.Cuenta == cuenta,
            CancellationToken.None);

        Assert.False(existe);
    }

    private static async Task<BaseDatosTransaccionPrueba> CrearBaseDePruebaAsync(
        MotorBaseDatosTransaccionPrueba motor)
    {
        MotorBaseDatosMigracion motorMigracion = motor switch
        {
            MotorBaseDatosTransaccionPrueba.PostgreSql => MotorBaseDatosMigracion.PostgreSql,
            MotorBaseDatosTransaccionPrueba.SqlServer => MotorBaseDatosMigracion.SqlServer,
            _ => throw new NotSupportedException($"Motor de base de datos no soportado: {motor}.")
        };
        EsquemaPruebaMensajeria esquemaPrueba = await MigracionesPrueba.CrearAsync(
            motorMigracion,
            "transaccion");

        return new BaseDatosTransaccionPrueba(motor, esquemaPrueba);
    }

    public enum MotorBaseDatosTransaccionPrueba
    {
        PostgreSql,
        SqlServer
    }

    private sealed class BaseDatosTransaccionPrueba : IAsyncDisposable
    {
        private readonly EsquemaPruebaMensajeria _esquemaPrueba;

        public BaseDatosTransaccionPrueba(
            MotorBaseDatosTransaccionPrueba motor,
            EsquemaPruebaMensajeria esquemaPrueba)
        {
            Motor = motor;
            _esquemaPrueba = esquemaPrueba;
        }

        public MotorBaseDatosTransaccionPrueba Motor { get; }

        public string ConnectionString => _esquemaPrueba.ConnectionString;

        public string Esquema => _esquemaPrueba.Esquema;

        public ValueTask DisposeAsync()
        {
            return _esquemaPrueba.DisposeAsync();
        }

        public MensajeriaContextoDB CrearContexto()
        {
            DbContextOptionsBuilder<MensajeriaContextoDB> builder = new();
            builder.ReplaceService<IModelCacheKeyFactory, ModeloCachePorContextoTransaccionPrueba>();

            if (Motor == MotorBaseDatosTransaccionPrueba.PostgreSql)
            {
                builder.UseNpgsql(ConnectionString);
                return new MensajeriaContextoDB(builder.Options);
            }

            builder.UseSqlServer(ConnectionString);
            return new MensajeriaContextoDB(
                builder.Options,
                new ConfiguracionMensajeriaContextoDB { Esquema = Esquema });
        }
    }

    private sealed class ModeloCachePorContextoTransaccionPrueba : IModelCacheKeyFactory
    {
        public object Create(DbContext context, bool designTime)
        {
            return (context.GetType(), context.ContextId.InstanceId, designTime);
        }
    }
}
