using Comun;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using PER.Mensajeria.Datos.Contexto;
using PER.Mensajeria.Datos.Migraciones;
using PER.Mensajeria.Entidad.Infobip.DAO;

namespace DatosTest;

/// <summary>
/// Guarda y lee con EF un nodo de respuesta de flujo (propiedad Key) y una reaccion
/// (propiedad Action) en los dos motores. En SQL Server las columnas se llaman
/// node_key y reaction_action; en PostgreSQL conservan key y action.
/// </summary>
public class PersistenciaColumnasReservadasInfobipTest
{
    public static TheoryData<MotorBaseDatosMigracion> Motores => new()
    {
        MotorBaseDatosMigracion.PostgreSql,
        MotorBaseDatosMigracion.SqlServer
    };

    [SkippableTheory]
    [MemberData(nameof(Motores))]
    public async Task GuardarYLeer_DebeUsarElNombreDeColumnaDelMotor(
        MotorBaseDatosMigracion motor)
    {
        await using EsquemaPruebaMensajeria esquema = await MigracionesPrueba.CrearAsync(
            motor,
            "columnas_reservadas",
            incluirInfobip: true);

        bool esSqlServer = motor == MotorBaseDatosMigracion.SqlServer;
        Assert.Equal(
            esSqlServer,
            await MigracionesPrueba.ColumnaExisteAsync(
                motor,
                esquema.Esquema,
                "per_flow_response_nodes_infobip",
                "node_key"));
        Assert.Equal(
            !esSqlServer,
            await MigracionesPrueba.ColumnaExisteAsync(
                motor,
                esquema.Esquema,
                "per_flow_response_nodes_infobip",
                "key"));
        Assert.Equal(
            esSqlServer,
            await MigracionesPrueba.ColumnaExisteAsync(
                motor,
                esquema.Esquema,
                "per_reaction_messages_infobip",
                "reaction_action"));
        Assert.Equal(
            !esSqlServer,
            await MigracionesPrueba.ColumnaExisteAsync(
                motor,
                esquema.Esquema,
                "per_reaction_messages_infobip",
                "action"));

        DateTime ahora = DateTime.Now;
        WebhookReceiptInfobip reciboReaccion = CrearRecibo(ahora);
        InboundMessageInfobip entranteReaccion = new()
        {
            Type = "REACTION",
            RecordCreatedAt = ahora,
            WebhookReceiptInfobip = reciboReaccion
        };
        ReactionMessageInfobip reaccion = new()
        {
            Emoji = "👍",
            Action = "ADDED",
            RecordCreatedAt = ahora,
            InboundMessageInfobip = entranteReaccion
        };

        WebhookReceiptInfobip reciboFlujo = CrearRecibo(ahora);
        InboundMessageInfobip entranteFlujo = new()
        {
            Type = "INTERACTIVE_FLOW_REPLY",
            RecordCreatedAt = ahora,
            WebhookReceiptInfobip = reciboFlujo
        };
        FlowReplyMessageInfobip flujo = new()
        {
            Text = "Flujo",
            RecordCreatedAt = ahora,
            InboundMessageInfobip = entranteFlujo
        };
        FlowResponseNodeInfobip nodo = new()
        {
            Key = "direccion",
            NodeType = "STRING",
            TextValue = "Calle Mayor",
            RecordCreatedAt = ahora,
            FlowReplyMessageInfobip = flujo
        };

        await using (MensajeriaContextoDB contexto = CrearContexto(motor, esquema))
        {
            contexto.ReactionMessagesInfobip.Add(reaccion);
            contexto.FlowResponseNodesInfobip.Add(nodo);
            await contexto.SaveChangesAsync();
        }

        await using MensajeriaContextoDB verificacion = CrearContexto(motor, esquema);
        ReactionMessageInfobip reaccionLeida = await verificacion.ReactionMessagesInfobip
            .AsNoTracking()
            .SingleAsync(reaccionActual => reaccionActual.RecordId == reaccion.RecordId);
        FlowResponseNodeInfobip nodoLeido = await verificacion.FlowResponseNodesInfobip
            .AsNoTracking()
            .SingleAsync(nodoActual => nodoActual.Key == "direccion");

        Assert.Equal("ADDED", reaccionLeida.Action);
        Assert.Equal("STRING", nodoLeido.NodeType);
        Assert.Equal("Calle Mayor", nodoLeido.TextValue);
    }

    private static WebhookReceiptInfobip CrearRecibo(DateTime fecha)
    {
        return new WebhookReceiptInfobip
        {
            From = "34600000000",
            To = "34600000001",
            IntegrationType = "WHATSAPP",
            ReceivedAt = fecha,
            MessageId = $"wamid-{Guid.NewGuid():N}",
            RecordCreatedAt = fecha
        };
    }

    private static MensajeriaContextoDB CrearContexto(
        MotorBaseDatosMigracion motor,
        EsquemaPruebaMensajeria esquema)
    {
        DbContextOptionsBuilder<MensajeriaContextoDB> builder = new();
        builder.ReplaceService<IModelCacheKeyFactory, ModeloCachePorEsquemaPrueba>();

        if (motor == MotorBaseDatosMigracion.PostgreSql)
        {
            builder.UseNpgsql(esquema.ConnectionString);
            return new MensajeriaContextoDB(builder.Options);
        }

        builder.UseSqlServer(esquema.ConnectionString);
        return new MensajeriaContextoDB(
            builder.Options,
            new ConfiguracionMensajeriaContextoDB { Esquema = esquema.Esquema });
    }

    private sealed class ModeloCachePorEsquemaPrueba : IModelCacheKeyFactory
    {
        public object Create(DbContext context, bool designTime)
        {
            return (context.GetType(), context.ContextId.InstanceId, designTime);
        }
    }
}
