using BuilderTest.Infraestructura;
using Microsoft.Extensions.Logging;
using PER.Mensajeria.Aplicacion.Notificacion;
using PER.Mensajeria.Core.Notificacion;

namespace BuilderTest;

public class NotificacionAdministradorTest
{
    [Fact]
    public async Task PasarelaLog_DebeEscribirAdvertenciaConTodosLosDatos()
    {
        RegistroLoggerPrueba registro = new();
        using LoggerFactory loggerFactory = new([
            new LoggerProviderPrueba(registro)
        ]);
        PasarelaNotificacionAdministradorLog pasarela = new(
            loggerFactory.CreateLogger<PasarelaNotificacionAdministradorLog>());
        NotificacionAdministrador notificacion = new()
        {
            ID = 42,
            Tipo = "mensaje_no_soportado",
            Resumen = "Mensaje no soportado",
            FechaCreacion = new DateTime(2026, 10, 29, 10, 0, 0, DateTimeKind.Unspecified),
            Datos =
            [
                new DatoNotificacionAdministrador("tipo", "audio"),
                new DatoNotificacionAdministrador("motivo", "sin soporte")
            ]
        };

        await pasarela.EnviarAsync(notificacion, CancellationToken.None);

        EntradaLogPrueba entrada = Assert.Single(registro.Entradas);
        Assert.Equal(LogLevel.Warning, entrada.Nivel);
        Assert.Contains("mensaje_no_soportado", entrada.Mensaje, StringComparison.Ordinal);
        Assert.Contains("Mensaje no soportado", entrada.Mensaje, StringComparison.Ordinal);
        Assert.Contains("tipo=audio", entrada.Mensaje, StringComparison.Ordinal);
        Assert.Contains("motivo=sin soporte", entrada.Mensaje, StringComparison.Ordinal);

        int indiceTipo = entrada.Mensaje.IndexOf("tipo=audio", StringComparison.Ordinal);
        int indiceMotivo = entrada.Mensaje.IndexOf("motivo=sin soporte", StringComparison.Ordinal);
        Assert.True(indiceTipo >= 0);
        Assert.True(indiceMotivo > indiceTipo);
    }
}
