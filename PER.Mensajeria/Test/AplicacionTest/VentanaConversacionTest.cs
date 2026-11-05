using AplicacionTest.Infraestructura;
using Microsoft.EntityFrameworkCore;
using PER.Mensajeria.Aplicacion.VentanaConversacion;
using PER.Mensajeria.Core.Constante;
using PER.Mensajeria.Datos.Contexto;
using PER.Mensajeria.Datos.UnitOfWork;
using PER.Mensajeria.Entidad.DAO;

namespace AplicacionTest;

/// <summary>
/// Comprueba la ventana de 24 h de WhatsApp. Solo cuenta el ultimo mensaje entrante:
/// a las 24 h exactas o mas la ventana esta cerrada, y las salidas no la reabren.
/// </summary>
public class VentanaConversacionTest
{
    private static readonly DateTimeOffset Ahora =
        new(2026, 11, 5, 10, 0, 0, TimeSpan.Zero);

    [SkippableTheory]
    [InlineData(23 * 60 + 59, true)]
    [InlineData(24 * 60, false)]
    [InlineData(25 * 60, false)]
    public async Task Ventana(int minutosDesdeUltimoEntrante, bool abierta)
    {
        await using BaseDatosPrueba baseDatos = await BaseDatosPrueba.CrearAsync(
            MotorBaseDatosPrueba.PostgreSql);
        DateTime fechaEntrante = Ahora.DateTime.AddMinutes(-minutosDesdeUltimoEntrante);
        long idConversacion = await CrearConversacionAsync(
            baseDatos,
            fechaEntrante,
            fechaSalida: null);
        await using MensajeriaContextoDB contexto = baseDatos.CrearContexto();
        IVentanaConversacion ventana = CrearVentana(contexto);

        EstadoVentanaConversacion estado = await ventana.ObtenerEstadoAsync(
            idConversacion,
            CancellationToken.None);

        Assert.Equal(abierta, estado.Abierta);
        Assert.Equal(fechaEntrante, estado.FechaUltimoMensajeEntrante);
        Assert.NotNull(estado.HorasTranscurridas);
        Assert.Equal(
            minutosDesdeUltimoEntrante / 60d,
            estado.HorasTranscurridas!.Value,
            precision: 6);
    }

    [SkippableFact]
    public async Task Ventana_SoloSalidasRecientes_DebeContarUltimoEntrante()
    {
        await using BaseDatosPrueba baseDatos = await BaseDatosPrueba.CrearAsync(
            MotorBaseDatosPrueba.PostgreSql);
        DateTime fechaEntrante = Ahora.DateTime.AddHours(-25);
        DateTime fechaSalida = Ahora.DateTime.AddHours(-1);
        long idConversacion = await CrearConversacionAsync(
            baseDatos,
            fechaEntrante,
            fechaSalida);
        await using MensajeriaContextoDB contexto = baseDatos.CrearContexto();
        IVentanaConversacion ventana = CrearVentana(contexto);

        EstadoVentanaConversacion estado = await ventana.ObtenerEstadoAsync(
            idConversacion,
            CancellationToken.None);

        Assert.False(estado.Abierta);
        Assert.Equal(fechaEntrante, estado.FechaUltimoMensajeEntrante);
        Assert.Equal(25d, estado.HorasTranscurridas!.Value, precision: 6);
    }

    [SkippableFact]
    public async Task Ventana_SinEntrantes_DebeEstarCerrada()
    {
        await using BaseDatosPrueba baseDatos = await BaseDatosPrueba.CrearAsync(
            MotorBaseDatosPrueba.PostgreSql);
        long idConversacion = await CrearConversacionAsync(
            baseDatos,
            fechaEntrante: null,
            fechaSalida: Ahora.DateTime.AddHours(-1));
        await using MensajeriaContextoDB contexto = baseDatos.CrearContexto();
        IVentanaConversacion ventana = CrearVentana(contexto);

        EstadoVentanaConversacion estado = await ventana.ObtenerEstadoAsync(
            idConversacion,
            CancellationToken.None);

        Assert.False(estado.Abierta);
        Assert.Null(estado.FechaUltimoMensajeEntrante);
        Assert.Null(estado.HorasTranscurridas);
    }

    private static IVentanaConversacion CrearVentana(MensajeriaContextoDB contexto)
    {
        return new VentanaConversacion(
            new UnitOfWork(contexto),
            new TimeProviderInmediatoPrueba(Ahora));
    }

    private static async Task<long> CrearConversacionAsync(
        BaseDatosPrueba baseDatos,
        DateTime? fechaEntrante,
        DateTime? fechaSalida)
    {
        (DAOCuentaCanal _, DAOConversacion conversacion, DAOLineaConversacion linea) =
            await baseDatos.CrearConversacionAsync($"cuenta_{Guid.NewGuid():N}");

        await using MensajeriaContextoDB contexto = baseDatos.CrearContexto();
        DateTime fechaCreacion = DateTime.Now;

        if (fechaEntrante is DateTime fechaEntrada)
        {
            contexto.Mensajes.Add(CrearMensaje(
                linea.ID,
                DireccionMensajeConstante.Entrada,
                fechaEntrada,
                fechaCreacion,
                "entrante"));
        }

        if (fechaSalida is DateTime fechaSaliente)
        {
            contexto.Mensajes.Add(CrearMensaje(
                linea.ID,
                DireccionMensajeConstante.Salida,
                fechaSaliente,
                fechaCreacion,
                "saliente"));
        }

        await contexto.SaveChangesAsync();
        return conversacion.ID;
    }

    private static DAOMensaje CrearMensaje(
        long idLineaConversacion,
        string direccion,
        DateTime fechaMensaje,
        DateTime fechaCreacion,
        string contenido)
    {
        return new DAOMensaje
        {
            IDLineaConversacion = idLineaConversacion,
            IDTipoMensaje = TipoMensajeConstante.Texto,
            IDDireccionMensaje = direccion,
            Contenido = contenido,
            FechaMensaje = fechaMensaje,
            FechaCreacion = fechaCreacion,
            FechaActualizacion = fechaCreacion
        };
    }
}
