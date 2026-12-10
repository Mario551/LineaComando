using PER.Comandos.LineaComandos.Cola.Resultados;

namespace ComandosColaTest
{
    public class AlmacenamientoPayloadResultadoComandoTest
    {
        [Fact]
        public async Task GuardarAsync_ContenidoMenorA256Kb_DebeQuedarInline()
        {
            AlmacenamientoPayloadResultadoComando almacenamiento = new AlmacenamientoPayloadResultadoComando(
                new OpcionesResultadosComandos());
            PayloadResultadoComando payload = CrearPayload("contenido pequeno");

            PayloadResultadoComando? resultado = await almacenamiento.GuardarAsync(10, payload);

            Assert.NotNull(resultado);
            Assert.Equal("contenido pequeno", resultado.Contenido);
            Assert.Null(resultado.RutaPayload);
        }

        [Fact]
        public async Task GuardarAsync_ContenidoMayorA256Kb_DebeGuardarArchivo()
        {
            string rutaBase = Path.Combine(Path.GetTempPath(), $"linea_comando_payload_{Guid.NewGuid():N}");

            try
            {
                AlmacenamientoPayloadResultadoComando almacenamiento = new AlmacenamientoPayloadResultadoComando(
                    new OpcionesResultadosComandos { RutaBase = rutaBase });
                string contenido = new string('a', OpcionesResultadosComandos.TamanoMaximoPayloadBytes + 1);
                PayloadResultadoComando payload = CrearPayload(contenido);

                PayloadResultadoComando? resultado = await almacenamiento.GuardarAsync(10, payload);

                Assert.NotNull(resultado);
                Assert.Null(resultado.Contenido);
                Assert.NotNull(resultado.RutaPayload);
                Assert.Matches(@"^texto/v1/10\.[0-9a-f]{32}\.payload$", resultado.RutaPayload);

                string rutaCompleta = Path.Combine(rutaBase, resultado.RutaPayload.Replace('/', Path.DirectorySeparatorChar));
                Assert.True(File.Exists(rutaCompleta));
                Assert.Equal(contenido, await File.ReadAllTextAsync(rutaCompleta));
            }
            finally
            {
                if (Directory.Exists(rutaBase))
                    Directory.Delete(rutaBase, true);
            }
        }

        [Fact]
        public async Task GuardarAsync_ContenidoMayorA256KbSinRutaBase_DebeFallar()
        {
            AlmacenamientoPayloadResultadoComando almacenamiento = new AlmacenamientoPayloadResultadoComando(
                new OpcionesResultadosComandos());
            string contenido = new string('a', OpcionesResultadosComandos.TamanoMaximoPayloadBytes + 1);
            PayloadResultadoComando payload = CrearPayload(contenido);

            await Assert.ThrowsAsync<InvalidOperationException>(() => almacenamiento.GuardarAsync(10, payload));
        }

        [Fact]
        public async Task LeerContenidoAsync_RutaRelativaValida_DebeLeerContenido()
        {
            string rutaBase = Path.Combine(Path.GetTempPath(), $"linea_comando_payload_lectura_{Guid.NewGuid():N}");

            try
            {
                string rutaRelativa = "texto/v1/10.11111111111111111111111111111111.payload";
                string rutaCompleta = Path.Combine(rutaBase, rutaRelativa.Replace('/', Path.DirectorySeparatorChar));
                Directory.CreateDirectory(Path.GetDirectoryName(rutaCompleta)!);
                const string contenidoEsperado = "contenido valido almacenado en disco";
                await File.WriteAllTextAsync(rutaCompleta, contenidoEsperado);

                var almacenamiento = new AlmacenamientoPayloadResultadoComando(new OpcionesResultadosComandos { RutaBase = rutaBase });

                PayloadResultadoComando payload = new PayloadResultadoComando
                {
                    Tipo = "texto",
                    Version = 1,
                    Formato = "text/plain",
                    RutaPayload = rutaRelativa
                };

                string? contenidoLeido = await almacenamiento.LeerContenidoAsync(payload);

                Assert.Equal(contenidoEsperado, contenidoLeido);
            }
            finally
            {
                if (Directory.Exists(rutaBase))
                    Directory.Delete(rutaBase, true);
            }
        }

        [Theory]
        [InlineData("{ABSOLUTA}")]
        [InlineData("../secreto.txt")]
        [InlineData("texto/v1/../../../secreto.txt")]
        [InlineData(@"..\secreto.txt")]
        [InlineData("../base_hermana/secreto.payload")]
        [InlineData(".")]
        [InlineData("texto/..")]
        public async Task LeerContenidoAsync_RutaFueraDeRutaBase_DebeLanzarInvalidOperationException(string rutaPayloadCaso)
        {
            string carpetaPadre = Path.Combine(Path.GetTempPath(), $"linea_comando_payload_traversal_{Guid.NewGuid():N}");
            string rutaBase = Path.Combine(carpetaPadre, "base");
            string carpetaHermana = Path.Combine(carpetaPadre, "base_hermana");

            try
            {
                Directory.CreateDirectory(rutaBase);
                Directory.CreateDirectory(carpetaHermana);

                string rutaSecretoExterno = Path.Combine(carpetaPadre, "secreto.txt");
                await File.WriteAllTextAsync(rutaSecretoExterno, "DATOS_SECRETOS_EXTERNOS");

                string rutaSecretoHermana = Path.Combine(carpetaHermana, "secreto.payload");
                await File.WriteAllTextAsync(rutaSecretoHermana, "DATOS_SECRETOS_HERMANA");

                string rutaPayload = rutaPayloadCaso == "{ABSOLUTA}"
                    ? rutaSecretoExterno
                    : rutaPayloadCaso;

                AlmacenamientoPayloadResultadoComando almacenamiento = new AlmacenamientoPayloadResultadoComando(
                    new OpcionesResultadosComandos { RutaBase = rutaBase });
                PayloadResultadoComando payload = new PayloadResultadoComando
                {
                    Tipo = "texto",
                    Version = 1,
                    Formato = "text/plain",
                    RutaPayload = rutaPayload
                };

                await Assert.ThrowsAsync<InvalidOperationException>(() => almacenamiento.LeerContenidoAsync(payload));
            }
            finally
            {
                if (Directory.Exists(carpetaPadre))
                    Directory.Delete(carpetaPadre, true);
            }
        }

        [Theory]
        [InlineData("..")]
        [InlineData(".")]
        [InlineData("...")]
        [InlineData(".oculto")]
        [InlineData("tipo.")]
        [InlineData("../escape")]
        [InlineData(@"..\escape")]
        [InlineData("a..b")]
        [InlineData("a/b")]
        [InlineData(@"a\b")]
        public async Task GuardarAsync_TipoConSegmentosPeligrosos_DebeLanzarInvalidOperationException(string tipoPeligroso)
        {
            string carpetaPadre = Path.Combine(Path.GetTempPath(), $"linea_comando_payload_tipo_peligroso_{Guid.NewGuid():N}");
            string rutaBase = Path.Combine(carpetaPadre, "base");

            try
            {
                Directory.CreateDirectory(carpetaPadre);

                AlmacenamientoPayloadResultadoComando almacenamiento = new AlmacenamientoPayloadResultadoComando(
                    new OpcionesResultadosComandos { RutaBase = rutaBase });
                string contenido = new string('a', OpcionesResultadosComandos.TamanoMaximoPayloadBytes + 1);
                PayloadResultadoComando payload = CrearPayload(contenido, tipoPeligroso);

                await Assert.ThrowsAsync<InvalidOperationException>(() => almacenamiento.GuardarAsync(10, payload));

                Assert.False(Directory.Exists(Path.Combine(carpetaPadre, "v1")));
                Assert.False(Directory.Exists(rutaBase));
                Assert.Empty(Directory.GetDirectories(carpetaPadre));
                Assert.Empty(Directory.GetFiles(carpetaPadre, "*", SearchOption.AllDirectories));
            }
            finally
            {
                if (Directory.Exists(carpetaPadre))
                    Directory.Delete(carpetaPadre, true);
            }
        }

        [Theory]
        [InlineData("")]
        [InlineData("   ")]
        [InlineData(null)]
        public async Task GuardarAsync_TipoVacioOEspacios_DebeUsarFallbackResultadoDentroDeRutaBase(string? tipoVacio)
        {
            string carpetaPadre = Path.Combine(Path.GetTempPath(), $"linea_comando_payload_tipo_vacio_{Guid.NewGuid():N}");
            string rutaBase = Path.Combine(carpetaPadre, "base");

            try
            {
                AlmacenamientoPayloadResultadoComando almacenamiento = new AlmacenamientoPayloadResultadoComando(
                    new OpcionesResultadosComandos { RutaBase = rutaBase });
                string contenido = new string('a', OpcionesResultadosComandos.TamanoMaximoPayloadBytes + 1);
                PayloadResultadoComando payload = CrearPayload(contenido, tipoVacio!);

                PayloadResultadoComando? resultado = await almacenamiento.GuardarAsync(10, payload);

                Assert.NotNull(resultado);
                Assert.Null(resultado.Contenido);
                Assert.NotNull(resultado.RutaPayload);
                Assert.Matches(@"^resultado/v1/10\.[0-9a-f]{32}\.payload$", resultado.RutaPayload);

                string rutaCompleta = Path.GetFullPath(
                    Path.Combine(rutaBase, resultado.RutaPayload.Replace('/', Path.DirectorySeparatorChar)));
                string prefijoRutaBase = Path.GetFullPath(rutaBase) + Path.DirectorySeparatorChar;
                StringComparison comparacion = OperatingSystem.IsWindows()
                    ? StringComparison.OrdinalIgnoreCase
                    : StringComparison.Ordinal;

                Assert.StartsWith(prefijoRutaBase, rutaCompleta, comparacion);
                Assert.True(File.Exists(rutaCompleta));

                string? contenidoLeido = await almacenamiento.LeerContenidoAsync(resultado);
                Assert.Equal(contenido, contenidoLeido);
            }
            finally
            {
                if (Directory.Exists(carpetaPadre))
                    Directory.Delete(carpetaPadre, true);
            }
        }

        [Fact]
        public async Task GuardarAsync_TipoConPuntosInternos_DebePreservarCompatibilidad()
        {
            string carpetaPadre = Path.Combine(Path.GetTempPath(), $"linea_comando_payload_multimedia_{Guid.NewGuid():N}");
            string rutaBase = Path.Combine(carpetaPadre, "base");

            try
            {
                AlmacenamientoPayloadResultadoComando almacenamiento = new AlmacenamientoPayloadResultadoComando(
                    new OpcionesResultadosComandos { RutaBase = rutaBase });
                string contenido = new string('m', OpcionesResultadosComandos.TamanoMaximoPayloadBytes + 1);
                PayloadResultadoComando payload = CrearPayload(contenido, "per.mensajeria.multimedia");

                PayloadResultadoComando? resultado = await almacenamiento.GuardarAsync(10, payload);

                Assert.NotNull(resultado);
                Assert.Null(resultado.Contenido);
                Assert.NotNull(resultado.RutaPayload);
                Assert.Matches(@"^per\.mensajeria\.multimedia/v1/10\.[0-9a-f]{32}\.payload$", resultado.RutaPayload);

                string rutaCompleta = Path.GetFullPath(
                    Path.Combine(rutaBase, resultado.RutaPayload.Replace('/', Path.DirectorySeparatorChar)));
                string prefijoRutaBase = Path.GetFullPath(rutaBase) + Path.DirectorySeparatorChar;
                StringComparison comparacion = OperatingSystem.IsWindows()
                    ? StringComparison.OrdinalIgnoreCase
                    : StringComparison.Ordinal;

                Assert.StartsWith(prefijoRutaBase, rutaCompleta, comparacion);
                Assert.True(File.Exists(rutaCompleta));

                string? contenidoLeido = await almacenamiento.LeerContenidoAsync(resultado);
                Assert.Equal(contenido, contenidoLeido);
            }
            finally
            {
                if (Directory.Exists(carpetaPadre))
                    Directory.Delete(carpetaPadre, true);
            }
        }

        private static PayloadResultadoComando CrearPayload(string contenido, string tipo = "texto")
        {
            return new PayloadResultadoComando
            {
                Tipo = tipo,
                Version = 1,
                Formato = "text/plain",
                Contenido = contenido
            };
        }
    }
}
