using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using PER.Mensajeria.API.Comunicacion;
using PER.Mensajeria.Aplicacion.Infobip.Cola;
using PER.Mensajeria.Aplicacion.Infobip.InformeEntrega;
using PER.Mensajeria.Aplicacion.Infobip.RegistrarWebhook;
using PER.Mensajeria.Entidad.Infobip.DTO;
using PER.Mensajeria.Servicio.Infobip;
using ServicioTest.Infraestructura;

namespace ServicioTest;

public class InformeEntregaInfobipTest
{
    private const string JsonInformeRechazo = """
        {"results":[{"bulkId":"","price":{"pricePerMessage":0.000000,"currency":"USD"},
         "status":{"id":9,"groupId":2,"groupName":"UNDELIVERABLE","name":"UNDELIVERABLE_NOT_DELIVERED","description":"Message sent not delivered"},
         "error":{"id":7010,"name":"EC_NO_SESSION","description":"No session","groupId":1,"groupName":"HANDSET_ERRORS","permanent":true},
         "messageId":"2b1ebae5-efe7-4ff0-9947-1b4b90e468ac","doneAt":"2026-11-04T20:30:26.000+0000","messageCount":1,
         "sentAt":"2026-11-04T20:30:24.869+0000","callbackData":"prueba3b-ventana","to":"573000000001","channel":"WHATSAPP",
         "contact":{"phoneNumber":"573000000001","userId":"CO.0000000000000001"}}]}
        """;

    private const string JsonMensajeEntrante = """
        {
            "results": [
                {
                    "from": "573163432479",
                    "to": "573213155912",
                    "integrationType": "WHATSAPP",
                    "receivedAt": "2026-08-04T22:17:00.000+0000",
                    "messageId": "E_entrada_real_1",
                    "message": {
                        "text": "Prueba de texto 1",
                        "type": "TEXT"
                    },
                    "contact": {
                        "name": "Mario",
                        "phoneNumber": "573163432479",
                        "userId": "CO.1776622120445919"
                    },
                    "price": {
                        "pricePerMessage": 0.000000,
                        "currency": "USD"
                    }
                }
            ],
            "messageCount": 1,
            "pendingMessageCount": 0
        }
        """;

    [Fact]
    public void InformeEntrega_JsonReal_DebeDeserializarse()
    {
        DTOInfobipInformesEntrega? contenedor = JsonSerializer.Deserialize<
            DTOInfobipInformesEntrega>(JsonInformeRechazo);

        DTOInfobipInformeEntrega informe = Assert.Single(contenedor!.Results!);
        Assert.Equal(string.Empty, informe.BulkId);
        Assert.Equal(0.000000m, informe.Price?.PricePerMessage);
        Assert.Equal("USD", informe.Price?.Currency);
        Assert.Equal(9, informe.Status?.Id);
        Assert.Equal(2, informe.Status?.GroupId);
        Assert.Equal("UNDELIVERABLE", informe.Status?.GroupName);
        Assert.Equal("UNDELIVERABLE_NOT_DELIVERED", informe.Status?.Name);
        Assert.Equal("Message sent not delivered", informe.Status?.Description);
        Assert.Equal(7010, informe.Error?.Id);
        Assert.Equal("EC_NO_SESSION", informe.Error?.Name);
        Assert.Equal("No session", informe.Error?.Description);
        Assert.Equal(1, informe.Error?.GroupId);
        Assert.Equal("HANDSET_ERRORS", informe.Error?.GroupName);
        Assert.True(informe.Error?.Permanent);
        Assert.Equal(
            "2b1ebae5-efe7-4ff0-9947-1b4b90e468ac",
            informe.MessageId);
        Assert.Equal("2026-11-04T20:30:26.000+0000", informe.DoneAt);
        Assert.Equal("2026-11-04T20:30:24.869+0000", informe.SentAt);
        Assert.Equal(1, informe.MessageCount);
        Assert.Equal("prueba3b-ventana", informe.CallbackData);
        Assert.Equal("573000000001", informe.To);
        Assert.Equal("WHATSAPP", informe.Channel);
        Assert.Equal("573000000001", informe.Contact?.PhoneNumber);
        Assert.Equal("CO.0000000000000001", informe.Contact?.UserId);
    }

    [Theory]
    [InlineData("entrante")]
    [InlineData("informe")]
    [InlineData("irreconocible")]
    public async Task RecibirJson_Clasificacion(string caso)
    {
        RegistroReceptorPrueba receptor = new();
        RegistroInformePrueba procesador = new();
        using ServiceProvider proveedor = CrearProveedor(receptor, procesador);
        ComunicacionInfobipServicio servicio = CrearServicio(proveedor);
        string cuerpo = caso switch
        {
            "entrante" => JsonMensajeEntrante,
            "informe" => JsonInformeRechazo,
            _ => """{"results":[{"foo":"bar"}]}"""
        };

        if (caso == "irreconocible")
        {
            await Assert.ThrowsAsync<InvalidOperationException>(
                () => servicio.RecibirJsonAsync(cuerpo, CancellationToken.None));
            Assert.Equal(0, receptor.Llamadas);
            Assert.Equal(0, procesador.Llamadas);
            return;
        }

        DTOResultadoRecepcionWebhookInfobip resultado = await servicio.RecibirJsonAsync(
            cuerpo,
            CancellationToken.None);

        if (caso == "entrante")
        {
            Assert.Single(resultado.Resultados);
            Assert.Empty(resultado.Informes);
            Assert.Equal(1, receptor.Llamadas);
            Assert.Equal(0, procesador.Llamadas);
        }
        else
        {
            Assert.Empty(resultado.Resultados);
            Assert.Single(resultado.Informes);
            Assert.Equal(0, receptor.Llamadas);
            Assert.Equal(1, procesador.Llamadas);
        }
    }

    private static ServiceProvider CrearProveedor(
        RegistroReceptorPrueba receptor,
        RegistroInformePrueba procesador)
    {
        ServiceCollection servicios = new();
        servicios.AddSingleton<IRegistrarWebhookInfobipAplicacion>(receptor);
        servicios.AddSingleton<IProcesarInformeEntregaInfobipAplicacion>(procesador);
        return servicios.BuildServiceProvider();
    }

    private static ComunicacionInfobipServicio CrearServicio(ServiceProvider proveedor)
    {
        return new ComunicacionInfobipServicio(
            proveedor.GetRequiredService<IServiceScopeFactory>(),
            new ColaRecepcionesInfobipServicio(),
            new LoggerPrueba<ComunicacionInfobipServicio>(new RegistroLoggerPrueba()));
    }

    private sealed class RegistroReceptorPrueba : IRegistrarWebhookInfobipAplicacion
    {
        public int Llamadas { get; private set; }

        public Task<DTOResultadoRecepcionMensajeInfobip> EjecutarAsync(
            DTOInfobipResult resultado,
            CancellationToken cancellationToken)
        {
            Llamadas++;
            return Task.FromResult(new DTOResultadoRecepcionMensajeInfobip
            {
                MessageId = resultado.MessageId,
                Estado = "pendiente",
                Registrado = true
            });
        }
    }

    private sealed class RegistroInformePrueba : IProcesarInformeEntregaInfobipAplicacion
    {
        public int Llamadas { get; private set; }

        public Task<IReadOnlyList<DTOResultadoRecepcionInformeEntregaInfobip>> EjecutarAsync(
            IReadOnlyList<DTOInfobipInformeEntrega> informes,
            CancellationToken cancellationToken)
        {
            Llamadas++;
            IReadOnlyList<DTOResultadoRecepcionInformeEntregaInfobip> resultados =
                informes
                    .Select(informe => new DTOResultadoRecepcionInformeEntregaInfobip
                    {
                        MessageId = informe.MessageId ?? string.Empty,
                        Registrado = true
                    })
                    .ToList();
            return Task.FromResult(resultados);
        }
    }
}
