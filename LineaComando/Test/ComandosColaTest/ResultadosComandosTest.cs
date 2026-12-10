using ComandosColaTest.Helpers;
using Moq;
using PER.Comandos.LineaComandos.Cola.Almacen;
using PER.Comandos.LineaComandos.Cola.Resultados;

namespace ComandosColaTest
{
    public class ResultadosComandosTest
    {
        [Fact]
        public async Task ObtenerResultadoAsync_CompletadoConPayload_DebeDeserializarSalida()
        {
            Mock<IAlmacenColaComandos> almacen = new Mock<IAlmacenColaComandos>();
            RegistroProcesadoresSerializacionResultadosComando registroProcesadoresSerializacionResultados = new();
            ProcesadorResultadoTexto procesador = new ProcesadorResultadoTexto();
            registroProcesadoresSerializacionResultados.Registrar("resultado_texto", procesador);

            almacen
                .Setup(a => a.ObtenerResultadoPersistidoAsync(10, It.IsAny<CancellationToken>()))
                .ReturnsAsync(new ResultadoComandoPersistido
                {
                    ComandoId = 10,
                    Estado = "completado",
                    Duracion = TimeSpan.FromMilliseconds(20),
                    PayloadResultado = new PayloadResultadoComando
                    {
                        Tipo = procesador.Tipo,
                        Version = procesador.Version,
                        Formato = "text/plain",
                        Contenido = "salida recuperada"
                    }
                });

            AlmacenamientoPayloadResultadoComando almacenamientoPayload = new AlmacenamientoPayloadResultadoComando(
                new OpcionesResultadosComandos());
            ResultadosComandos resultados = new ResultadosComandos(
                almacen.Object,
                registroProcesadoresSerializacionResultados,
                almacenamientoPayload);

            ResultadoComando? resultado = await resultados.ObtenerResultadoAsync(10);

            Assert.NotNull(resultado);
            Assert.True(resultado.Exitoso);
            Assert.Equal("salida recuperada", resultado.Salida);
            Assert.Equal(TimeSpan.FromMilliseconds(20), resultado.Duracion);
        }

        [Fact]
        public async Task ObtenerResultadoAsync_CompletadoConRutaPayload_DebeLeerArchivoYDeserializarSalida()
        {
            string rutaBase = Path.Combine(Path.GetTempPath(), $"linea_comando_resultados_{Guid.NewGuid():N}");

            try
            {
                Mock<IAlmacenColaComandos> almacen = new Mock<IAlmacenColaComandos>();
                RegistroProcesadoresSerializacionResultadosComando registroProcesadoresSerializacionResultados = new();
                ProcesadorResultadoTexto procesador = new ProcesadorResultadoTexto();
                registroProcesadoresSerializacionResultados.Registrar("resultado_texto", procesador);

                string rutaRelativa = "texto/v1/10.11111111111111111111111111111111.payload";
                string rutaCompleta = Path.Combine(rutaBase, rutaRelativa.Replace('/', Path.DirectorySeparatorChar));
                Directory.CreateDirectory(Path.GetDirectoryName(rutaCompleta)!);
                await File.WriteAllTextAsync(rutaCompleta, "salida desde archivo");

                almacen
                    .Setup(a => a.ObtenerResultadoPersistidoAsync(10, It.IsAny<CancellationToken>()))
                    .ReturnsAsync(new ResultadoComandoPersistido
                    {
                        ComandoId = 10,
                        Estado = "completado",
                        Duracion = TimeSpan.FromMilliseconds(20),
                        PayloadResultado = new PayloadResultadoComando
                        {
                            Tipo = procesador.Tipo,
                            Version = procesador.Version,
                            Formato = procesador.Formato,
                            RutaPayload = rutaRelativa
                        }
                    });

                AlmacenamientoPayloadResultadoComando almacenamientoPayload = new AlmacenamientoPayloadResultadoComando(
                    new OpcionesResultadosComandos { RutaBase = rutaBase });
                ResultadosComandos resultados = new ResultadosComandos(
                    almacen.Object,
                    registroProcesadoresSerializacionResultados,
                    almacenamientoPayload);

                ResultadoComando? resultado = await resultados.ObtenerResultadoAsync(10);

                Assert.NotNull(resultado);
                Assert.True(resultado.Exitoso);
                Assert.Equal("salida desde archivo", resultado.Salida);
            }
            finally
            {
                if (Directory.Exists(rutaBase))
                    Directory.Delete(rutaBase, true);
            }
        }

        [Fact]
        public async Task ObtenerResultadoAsync_Pendiente_DebeRetornarNull()
        {
            Mock<IAlmacenColaComandos> almacen = new Mock<IAlmacenColaComandos>();
            RegistroProcesadoresSerializacionResultadosComando registroProcesadoresSerializacionResultados = new();

            almacen
                .Setup(a => a.ObtenerResultadoPersistidoAsync(10, It.IsAny<CancellationToken>()))
                .ReturnsAsync(new ResultadoComandoPersistido
                {
                    ComandoId = 10,
                    Estado = "pendiente"
                });

            AlmacenamientoPayloadResultadoComando almacenamientoPayload = new AlmacenamientoPayloadResultadoComando(
                new OpcionesResultadosComandos());
            ResultadosComandos resultados = new ResultadosComandos(
                almacen.Object,
                registroProcesadoresSerializacionResultados,
                almacenamientoPayload);

            ResultadoComando? resultado = await resultados.ObtenerResultadoAsync(10);

            Assert.Null(resultado);
        }

        [Fact]
        public async Task ObtenerResultadoAsync_RutaPayloadConPathTraversal_DebeFallarSinDeserializar()
        {
            string carpetaPadre = Path.Combine(Path.GetTempPath(), $"linea_comando_resultados_traversal_{Guid.NewGuid():N}");
            string rutaBase = Path.Combine(carpetaPadre, "base");

            try
            {
                Directory.CreateDirectory(rutaBase);
                string rutaSecretoExterno = Path.Combine(carpetaPadre, "secreto.txt");
                await File.WriteAllTextAsync(rutaSecretoExterno, "DATOS_SENSIBLES");

                Mock<IAlmacenColaComandos> almacen = new Mock<IAlmacenColaComandos>();
                Mock<IProcesadorResultadoComando> procesadorMock = new Mock<IProcesadorResultadoComando>();
                procesadorMock.SetupGet(p => p.Tipo).Returns("texto");
                procesadorMock.SetupGet(p => p.Version).Returns(1);
                procesadorMock.SetupGet(p => p.Formato).Returns("text/plain");

                RegistroProcesadoresSerializacionResultadosComando registroProcesadoresSerializacionResultados = new();
                registroProcesadoresSerializacionResultados.Registrar("resultado_texto", procesadorMock.Object);

                almacen
                    .Setup(a => a.ObtenerResultadoPersistidoAsync(10, It.IsAny<CancellationToken>()))
                    .ReturnsAsync(new ResultadoComandoPersistido
                    {
                        ComandoId = 10,
                        Estado = "completado",
                        Duracion = TimeSpan.FromMilliseconds(20),
                        PayloadResultado = new PayloadResultadoComando
                        {
                            Tipo = "texto",
                            Version = 1,
                            Formato = "text/plain",
                            RutaPayload = "../secreto.txt"
                        }
                    });

                AlmacenamientoPayloadResultadoComando almacenamientoPayload = new AlmacenamientoPayloadResultadoComando(
                    new OpcionesResultadosComandos { RutaBase = rutaBase });
                ResultadosComandos resultados = new ResultadosComandos(
                    almacen.Object,
                    registroProcesadoresSerializacionResultados,
                    almacenamientoPayload);

                await Assert.ThrowsAsync<InvalidOperationException>(() => resultados.ObtenerResultadoAsync(10));

                procesadorMock.Verify(
                    p => p.DeserializarAsync(It.IsAny<string?>(), It.IsAny<CancellationToken>()),
                    Times.Never);
            }
            finally
            {
                if (Directory.Exists(carpetaPadre))
                    Directory.Delete(carpetaPadre, true);
            }
        }
    }
}
