using Comun;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using PER.Comandos.LineaComandos.Atributo;
using PER.Comandos.LineaComandos.Cola.Almacen;
using PER.Comandos.LineaComandos.Cola.Colas;
using PER.Comandos.LineaComandos.Cola.Notificaciones;
using PER.Comandos.LineaComandos.Cola.Procesadores;
using PER.Comandos.LineaComandos.Cola.Registro;
using PER.Comandos.LineaComandos.Cola.Resultados;
using PER.Comandos.LineaComandos.Comando;
using PER.Comandos.LineaComandos.FactoriaComandos;
using PER.Comandos.LineaComandos.Registro;
using PER.Mensajeria.Builder.Multimedia;
using PER.Mensajeria.Core.Multimedia;
using PER.Mensajeria.Datos.Migraciones;

namespace BuilderTest.Multimedia;

public class ProcesadorMultimediaLineaComandoTest
{
    private const string RutaComando = "multimedia catalogo";
    private const string NombreFactoria = "multimedia";

    [SkippableFact]
    public async Task ProcesadorMultimedia_ConLineaComando()
    {
        Skip.IfNot(
            MigracionesPrueba.EstaDisponible(MotorBaseDatosMigracion.PostgreSql),
            "PostgreSQL no está disponible para la prueba de integración multimedia.");

        await using EsquemaPruebaMensajeria esquema = await MigracionesPrueba.CrearAsync(
            MotorBaseDatosMigracion.PostgreSql,
            "multimedia",
            incluirLineaComando: true);

        RegistroComandosPostgres<string, ResultadoComando> registroComandos = new(
            esquema.ConnectionString,
            esquema.Esquema);
        Nodo<string, ResultadoComando> nodo = new(new ComandoMultimediaPrueba());
        await registroComandos.RegistrarComandoAsync(
            new MetadatosComando
            {
                RutaComando = RutaComando,
                Descripcion = "Devuelve un catálogo multimedia de prueba"
            },
            nodo);

        FactoriaAbstractaComandos<string, ResultadoComando> factoria = new(
            [new FactoriaComandos<string, ResultadoComando>(NombreFactoria)]);
        await registroComandos.ConstruirFactoriaAsync(factoria);

        AlmacenColaComandosPostgres almacen = new(esquema.ConnectionString, esquema.Esquema);
        long comandoId = await almacen.EncolarAsync(new ComandoEnCola
        {
            RutaComando = RutaComando,
            FechaCreacion = DateTime.Now,
            Estado = "pendiente",
            Intentos = 0
        });

        RegistroProcesadoresSerializacionResultadosComando registroProcesadores = new();
        registroProcesadores.Registrar(RutaComando, new ProcesadorResultadoMultimediaComando());
        AlmacenamientoPayloadResultadoComando almacenamientoPayload = new(new OpcionesResultadosComandos());
        ResultadosComandos resultadosComandos = new(
            almacen,
            registroProcesadores,
            almacenamientoPayload);

        ServiceCollection servicios = new();
        servicios.AddSingleton<IFactoriaAbstractaComandos<string, ResultadoComando>>(factoria);
        servicios.AddSingleton<IAlmacenColaComandos>(almacen);
        servicios.AddSingleton<IResultadosComandos>(resultadosComandos);
        servicios.AddSingleton<IRegistroProcesadoresSerializacionResultadosComando>(registroProcesadores);
        servicios.AddSingleton<IAlmacenamientoPayloadResultadoComando>(almacenamientoPayload);

        await using ServiceProvider proveedor = servicios.BuildServiceProvider();
        IServiceScopeFactory scopeFactory = proveedor.GetRequiredService<IServiceScopeFactory>();
        ColaComandosMemoria cola = new(scopeFactory, NullLogger<ColaComandosMemoria>.Instance);
        ComandoEncolado encolado = await cola.EsperarComandoAsync(comandoId);

        ProcesadorColaComandos procesadorCola = new(
            scopeFactory,
            cola,
            new PublicadorNotificacionPrueba(),
            1,
            TimeSpan.FromSeconds(30),
            10,
            NullLogger<ProcesadorColaComandos>.Instance);

        using CancellationTokenSource cancelacion = new(TimeSpan.FromSeconds(30));
        Task ejecucion = procesadorCola.StartAsync(cancelacion.Token);
        try
        {
            ResultadoComando resultadoEjecucion = await encolado.Resultado.WaitAsync(cancelacion.Token);
            Assert.True(resultadoEjecucion.Exitoso, resultadoEjecucion.MensajeError);
        }
        finally
        {
            cancelacion.Cancel();
            await ejecucion;
        }

        ResultadoComando? resultadoPersistido = await resultadosComandos.ObtenerResultadoAsync(comandoId);

        Assert.NotNull(resultadoPersistido);
        Assert.True(resultadoPersistido!.Exitoso, resultadoPersistido.MensajeError);

        ResultadoMultimediaComando recuperado =
            Assert.IsType<ResultadoMultimediaComando>(resultadoPersistido.Salida);
        AssertResultadoEsperado(recuperado);
    }

    private static void AssertResultadoEsperado(ResultadoMultimediaComando resultado)
    {
        Assert.Equal("Catálogo de prueba.", resultado.Texto);
        Assert.Equal(
            new DateTimeOffset(2026, 12, 31, 23, 59, 0, TimeSpan.FromHours(-5)),
            resultado.VigenteHasta);

        ElementoMultimedia elemento = Assert.Single(resultado.Elementos);
        Assert.Equal("catalogo-2026", elemento.Identificador);
        Assert.Equal(TipoContenidoMultimedia.DocumentoPdf, elemento.TipoContenido);
        Assert.Equal("almacen", elemento.Referencia.Proveedor);
        Assert.Equal("catalogo/2026/catalogo.pdf", elemento.Referencia.Clave);
        Assert.Equal("catalogo.pdf", elemento.NombreArchivo);
        Assert.Equal(987654L, elemento.TamanoBytes);
        Assert.Equal("Catálogo completo en PDF.", elemento.Descripcion);
        Assert.Equal("Catálogo vigente", elemento.Pie);
    }

    private sealed class ComandoMultimediaPrueba : ComandoBase<string, ResultadoComando>
    {
        public override void Preparar(ICollection<Parametro> parametros)
        {
        }

        public override Task<ResultadoComando> EjecutarAsync(
            string entrada,
            CancellationToken token = default)
        {
            return Task.FromResult(ResultadoComando.Exito(new ResultadoMultimediaComando
            {
                Texto = "Catálogo de prueba.",
                VigenteHasta = new DateTimeOffset(2026, 12, 31, 23, 59, 0, TimeSpan.FromHours(-5)),
                Elementos =
                [
                    new ElementoMultimedia
                    {
                        Identificador = "catalogo-2026",
                        TipoContenido = TipoContenidoMultimedia.DocumentoPdf,
                        Referencia = new ReferenciaMultimedia
                        {
                            Proveedor = "almacen",
                            Clave = "catalogo/2026/catalogo.pdf"
                        },
                        NombreArchivo = "catalogo.pdf",
                        TamanoBytes = 987654,
                        Descripcion = "Catálogo completo en PDF.",
                        Pie = "Catálogo vigente"
                    }
                ]
            }));
        }
    }

    private sealed class PublicadorNotificacionPrueba : IPublicadorNotificacionEjecucionComandos
    {
        public void Notificar(NotificacionEjecucionComando notificacion)
        {
        }
    }
}
