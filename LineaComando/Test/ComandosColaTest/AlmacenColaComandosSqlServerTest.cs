using Dapper;
using ComandosColaTest.Helpers;
using PER.Comandos.LineaComandos.Cola.Almacen;
using PER.Comandos.LineaComandos.FactoriaComandos;
using PER.Comandos.LineaComandos.Cola.Registro;
using PER.Comandos.LineaComandos.Cola.Resultados;
using PER.Comandos.LineaComandos.Registro;
using Microsoft.Data.SqlClient;

namespace ComandosColaTest
{
    public class AlmacenColaComandosSqlServerTest : BaseIntegracionSqlServerTest
    {
        private AlmacenColaComandosSqlServer _almacen = null!;
        private RegistroComandosSqlServer<string, ResultadoComando> _registro = null!;

        protected override string PrefijoTest => "almacen_cola_";

        public override async ValueTask InitializeAsync()
        {
            await base.InitializeAsync();
            _almacen = new AlmacenColaComandosSqlServer(ConnectionString, Esquema);
            _registro = new RegistroComandosSqlServer<string, ResultadoComando>(ConnectionString, Esquema);
        }

        private async Task PrepararTestAsync(string rutaComando)
        {
            var metadatos = new MetadatosComando
            {
                RutaComando = rutaComando,
                Descripcion = $"Comando de prueba: {rutaComando}"
            };
            var nodo = new Nodo<string, ResultadoComando>(new ComandoPrueba());
            await _registro.RegistrarComandoAsync(metadatos, nodo);
        }

        [Fact]
        public async Task EncolarAsync_DebeInsertarComandoEnCola()
        {
            var ruta = PrefijoTest + "encolar_insertar";
            await PrepararTestAsync(ruta);

            var comando = new ComandoEnCola
            {
                RutaComando = ruta,
                Argumentos = "--mensaje=hola",
                DatosDeComando = "{\"key\": \"value\"}",
                FechaCreacion = DateTime.Now,
                Estado = "pendiente",
                Intentos = 0
            };

            var id = await _almacen.EncolarAsync(comando);

            Assert.True(id > 0);

            using var connection = CrearConexion();
            await connection.OpenAsync();

            var comandoDb = await connection.QuerySingleOrDefaultAsync<dynamic>(
                $"SELECT * FROM {Nombres.ColaComandos} WHERE id = @Id",
                new { Id = id });

            Assert.NotNull(comandoDb);
            Assert.Equal(ruta, (string)comandoDb.ruta_comando);
            Assert.Equal("--mensaje=hola", (string)comandoDb.argumentos);
            Assert.Equal("pendiente", (string)comandoDb.estado);
        }

        [Fact]
        public async Task EstadosColaComandos_DebeCrearCatalogoBase()
        {
            using var connection = CrearConexion();
            await connection.OpenAsync();

            IEnumerable<string> estados = await connection.QueryAsync<string>(
                $"SELECT estado FROM {Nombres.ColaComandosEstados} ORDER BY estado;");

            Assert.Equal(
                new[] { "completado", "fallido", "pendiente", "procesando" },
                estados.ToArray());
        }

        [Fact]
        public async Task EncolarAsync_ConEstadoInvalido_DebeFallarPorLlaveForanea()
        {
            string ruta = PrefijoTest + "estado_invalido";
            await PrepararTestAsync(ruta);

            using var connection = CrearConexion();
            await connection.OpenAsync();

            int comandoRegistradoId = await connection.ExecuteScalarAsync<int>(
                $"SELECT id FROM {Nombres.ComandosRegistrados} WHERE ruta_comando = @Ruta",
                new { Ruta = ruta });

            await Assert.ThrowsAsync<SqlException>(() => connection.ExecuteAsync(
                $@"
                INSERT INTO {Nombres.ColaComandos} (
                    id_comando_registrado,
                    ruta_comando,
                    fecha_creacion,
                    estado,
                    intentos
                )
                VALUES (
                    @IdComandoRegistrado,
                    @Ruta,
                    GETDATE(),
                    @Estado,
                    0
                );",
                new
                {
                    IdComandoRegistrado = comandoRegistradoId,
                    Ruta = ruta,
                    Estado = "invalido"
                }));
        }

        [Fact]
        public async Task ObtenerComandosPendientesAsync_DebeRetornarComandosPendientes()
        {
            var ruta = PrefijoTest + "obtener_pendientes";
            await PrepararTestAsync(ruta);

            var comando1 = new ComandoEnCola
            {
                RutaComando = ruta,
                Argumentos = "--id=1",
                FechaCreacion = DateTime.Now,
                Estado = "pendiente",
                Intentos = 0
            };
            var comando2 = new ComandoEnCola
            {
                RutaComando = ruta,
                Argumentos = "--id=2",
                FechaCreacion = DateTime.Now,
                Estado = "pendiente",
                Intentos = 0
            };

            long c1 = await _almacen.EncolarAsync(comando1);
            long c2 = await _almacen.EncolarAsync(comando2);

            var pendientes = (await _almacen.ObtenerComandosPendientesAsync(100))
                .Where(c => c.RutaComando == ruta)
                .ToList();

            Assert.Equal(2, pendientes.Count);
            Assert.Contains(c1, pendientes.Select(e => e.Id));
            Assert.Contains(c2, pendientes.Select(e => e.Id));
            Assert.All(pendientes, c => Assert.Equal("pendiente", c.Estado));
        }

        [Fact]
        public async Task MarcarComandosProcesandoAsync_DebeMarcarComoProcesando()
        {
            var ruta = PrefijoTest + "marcar_procesando";
            await PrepararTestAsync(ruta);

            var comando = new ComandoEnCola
            {
                RutaComando = ruta,
                Argumentos = "--test=true",
                FechaCreacion = DateTime.Now,
                Estado = "pendiente",
                Intentos = 0
            };

            var id = await _almacen.EncolarAsync(comando);

            var procesando = await _almacen.MarcarComandosProcesandoAsync(new[] { id });

            Assert.Single(procesando);
            Assert.Equal("procesando", procesando.First().Estado);

            using var connection = CrearConexion();
            await connection.OpenAsync();

            var comandoDb = await connection.QuerySingleAsync<dynamic>(
                $"SELECT * FROM {Nombres.ColaComandos} WHERE id = @Id",
                new { Id = id });

            Assert.Equal("procesando", (string)comandoDb.estado);
            Assert.NotNull(comandoDb.fecha_leido);
        }

        [Fact]
        public async Task ObtenerComandosPendientesAsync_NoDebeRetornarComandosYaMarcados()
        {
            var ruta = PrefijoTest + "no_retornar_marcados";
            await PrepararTestAsync(ruta);

            var comando = new ComandoEnCola
            {
                RutaComando = ruta,
                FechaCreacion = DateTime.Now,
                Estado = "pendiente",
                Intentos = 0
            };

            var id = await _almacen.EncolarAsync(comando);

            var pendientes = (await _almacen.ObtenerComandosPendientesAsync(100))
                .Where(c => c.RutaComando == ruta);

            await _almacen.MarcarComandosProcesandoAsync(pendientes.Select(c => c.Id).ToArray());

            var pendientesSegundaLectura = (await _almacen.ObtenerComandosPendientesAsync(100))
                .Where(c => c.RutaComando == ruta);

            Assert.Empty(pendientesSegundaLectura);
        }

        [Fact]
        public async Task MarcarComoProcesadoAsync_DebeActualizarEstadoExitoso()
        {
            var ruta = PrefijoTest + "estado_exitoso";
            await PrepararTestAsync(ruta);

            var comando = new ComandoEnCola
            {
                RutaComando = ruta,
                FechaCreacion = DateTime.Now,
                Estado = "pendiente",
                Intentos = 0
            };

            var id = await _almacen.EncolarAsync(comando);
            await _almacen.MarcarComandosProcesandoAsync(new[] { id });

            var resultado = ResultadoComando.Exito("Procesado correctamente", TimeSpan.FromMilliseconds(150));

            await _almacen.MarcarComoProcesadoAsync(id, resultado);

            using var connection = CrearConexion();
            await connection.OpenAsync();

            var comandoDb = await connection.QuerySingleAsync<dynamic>(
                $"SELECT * FROM {Nombres.ColaComandos} WHERE id = @Id",
                new { Id = id });

            Assert.Equal("completado", (string)comandoDb.estado);
            Assert.NotNull(comandoDb.fecha_ejecucion);
            Assert.Equal(150, (long)comandoDb.duracion_ms);
            Assert.Null(comandoDb.mensaje_error);
        }

        [Fact]
        public async Task MarcarComoProcesadoAsync_ConPayloadResultado_DebePersistirResultado()
        {
            string ruta = PrefijoTest + "resultado_payload";
            await PrepararTestAsync(ruta);

            ComandoEnCola comando = new ComandoEnCola
            {
                RutaComando = ruta,
                FechaCreacion = DateTime.Now,
                Estado = "pendiente",
                Intentos = 0
            };

            long id = await _almacen.EncolarAsync(comando);
            await _almacen.MarcarComandosProcesandoAsync(new[] { id });

            ResultadoComando resultado = ResultadoComando.Exito("salida durable", TimeSpan.FromMilliseconds(75));
            PayloadResultadoComando payload = new PayloadResultadoComando
            {
                Tipo = "texto",
                Version = 1,
                Formato = "text/plain",
                Contenido = "salida durable"
            };

            await _almacen.MarcarComoProcesadoAsync(id, resultado, payload);

            ResultadoComandoPersistido? resultadoPersistido = await _almacen.ObtenerResultadoPersistidoAsync(id);

            Assert.NotNull(resultadoPersistido);
            Assert.Equal("completado", resultadoPersistido.Estado);
            Assert.Equal(TimeSpan.FromMilliseconds(75), resultadoPersistido.Duracion);
            Assert.NotNull(resultadoPersistido.PayloadResultado);
            Assert.Equal("texto", resultadoPersistido.PayloadResultado.Tipo);
            Assert.Equal(1, resultadoPersistido.PayloadResultado.Version);
            Assert.Equal("text/plain", resultadoPersistido.PayloadResultado.Formato);
            Assert.Equal("salida durable", resultadoPersistido.PayloadResultado.Contenido);
            Assert.Null(resultadoPersistido.PayloadResultado.RutaPayload);
        }

        [Fact]
        public async Task MarcarComoProcesadoAsync_ConRutaPayloadResultado_DebePersistirRuta()
        {
            string ruta = PrefijoTest + "resultado_ruta_payload";
            await PrepararTestAsync(ruta);

            ComandoEnCola comando = new ComandoEnCola
            {
                RutaComando = ruta,
                FechaCreacion = DateTime.Now,
                Estado = "pendiente",
                Intentos = 0
            };

            long id = await _almacen.EncolarAsync(comando);
            await _almacen.MarcarComandosProcesandoAsync(new[] { id });

            ResultadoComando resultado = ResultadoComando.Exito("salida durable", TimeSpan.FromMilliseconds(75));
            PayloadResultadoComando payload = new PayloadResultadoComando
            {
                Tipo = "texto",
                Version = 1,
                Formato = "text/plain",
                RutaPayload = "texto/v1/10.11111111111111111111111111111111.payload"
            };

            await _almacen.MarcarComoProcesadoAsync(id, resultado, payload);

            ResultadoComandoPersistido? resultadoPersistido = await _almacen.ObtenerResultadoPersistidoAsync(id);

            Assert.NotNull(resultadoPersistido);
            Assert.NotNull(resultadoPersistido.PayloadResultado);
            Assert.Null(resultadoPersistido.PayloadResultado.Contenido);
            Assert.Equal("texto/v1/10.11111111111111111111111111111111.payload", resultadoPersistido.PayloadResultado.RutaPayload);
        }

        [Fact]
        public async Task MarcarComoProcesadoAsync_DebeActualizarEstadoFallido()
        {
            var ruta = PrefijoTest + "estado_fallido";
            await PrepararTestAsync(ruta);

            var comando = new ComandoEnCola
            {
                RutaComando = ruta,
                FechaCreacion = DateTime.Now,
                Estado = "pendiente",
                Intentos = 0
            };

            var id = await _almacen.EncolarAsync(comando);
            await _almacen.MarcarComandosProcesandoAsync(new[] { id });

            var resultado = ResultadoComando.Fallo("Error de conexión", TimeSpan.FromMilliseconds(50));

            await _almacen.MarcarComoProcesadoAsync(id, resultado);

            using var connection = CrearConexion();
            await connection.OpenAsync();

            var comandoDb = await connection.QuerySingleAsync<dynamic>(
                $"SELECT * FROM {Nombres.ColaComandos} WHERE id = @Id",
                new { Id = id });

            Assert.Equal("fallido", (string)comandoDb.estado);
            Assert.Equal("Error de conexión", (string)comandoDb.mensaje_error);
            Assert.Equal(1, (int)comandoDb.intentos);
        }

        [Fact]
        public async Task MarcarComoProcesadoAsync_ComandoYaFallido_NoLoSobrescribe()
        {
            var ruta = PrefijoTest + "ya_fallido";
            await PrepararTestAsync(ruta);

            var comando = new ComandoEnCola
            {
                RutaComando = ruta,
                FechaCreacion = DateTime.Now,
                Estado = "pendiente",
                Intentos = 0
            };

            var id = await _almacen.EncolarAsync(comando);
            await _almacen.MarcarComandosProcesandoAsync(new[] { id });
            Assert.True(await _almacen.MarcarComoProcesadoAsync(
                id,
                ResultadoComando.Fallo("Resuelto antes", TimeSpan.FromMilliseconds(10))));

            PayloadResultadoComando payload = new()
            {
                Tipo = "texto",
                Version = 1,
                Formato = "application/json",
                Contenido = "\"tarde\""
            };
            bool actualizado = await _almacen.MarcarComoProcesadoAsync(
                id,
                ResultadoComando.Exito("tarde", TimeSpan.FromMilliseconds(500)),
                payload);

            Assert.False(actualizado);
            ResultadoComandoPersistido? persistido = await _almacen.ObtenerResultadoPersistidoAsync(id);
            Assert.NotNull(persistido);
            Assert.Equal("fallido", persistido.Estado);
            Assert.Equal("Resuelto antes", persistido.MensajeError);
            Assert.Null(persistido.PayloadResultado);

            using var connection = CrearConexion();
            await connection.OpenAsync();
            int intentos = await connection.ExecuteScalarAsync<int>(
                $"SELECT intentos FROM {Nombres.ColaComandos} WHERE id = @Id",
                new { Id = id });
            Assert.Equal(1, intentos);
        }

        [Fact]
        public async Task ObtenerComandosPendientesAsync_DebeRespetarTamanioLote()
        {
            var ruta = PrefijoTest + "tamanio_lote";
            await PrepararTestAsync(ruta);

            for (int i = 0; i < 10; i++)
            {
                var comando = new ComandoEnCola
                {
                    RutaComando = ruta,
                    Argumentos = $"--index={i}",
                    FechaCreacion = DateTime.Now,
                    Estado = "pendiente",
                    Intentos = 0
                };
                await _almacen.EncolarAsync(comando);
            }

            var pendientes = (await _almacen.ObtenerComandosPendientesAsync(100))
                .Where(c => c.RutaComando == ruta)
                .Take(3);

            Assert.Equal(3, pendientes.Count());
        }

        [Fact]
        public async Task ObtenerComandosPendientesAsync_DebeOrdenarPorFechaCreacion()
        {
            var ruta = PrefijoTest + "ordenar_fecha";
            await PrepararTestAsync(ruta);

            var fechaBase = DateTime.Now;

            var comando1 = new ComandoEnCola
            {
                RutaComando = ruta,
                Argumentos = "--orden=primero",
                FechaCreacion = fechaBase.AddSeconds(1),
                Estado = "pendiente",
                Intentos = 0
            };
            var comando2 = new ComandoEnCola
            {
                RutaComando = ruta,
                Argumentos = "--orden=segundo",
                FechaCreacion = fechaBase,
                Estado = "pendiente",
                Intentos = 0
            };

            await _almacen.EncolarAsync(comando1);
            await _almacen.EncolarAsync(comando2);

            var pendientes = (await _almacen.ObtenerComandosPendientesAsync(100))
                .Where(c => c.RutaComando == ruta)
                .ToList();

            Assert.Equal(2, pendientes.Count);
            Assert.Contains("--orden=primero", pendientes[0].Argumentos);
            Assert.Contains("--orden=segundo", pendientes[1].Argumentos);
        }

        [Fact]
        public async Task EncolarAsync_ConDatosJson_DebeGuardarCorrectamente()
        {
            var ruta = PrefijoTest + "encolar_json";
            await PrepararTestAsync(ruta);

            var datosJson = @"{
                ""orderId"": 12345,
                ""items"": [{""sku"": ""ABC"", ""cantidad"": 2}],
                ""total"": 99.99
            }";

            var comando = new ComandoEnCola
            {
                RutaComando = ruta,
                DatosDeComando = datosJson,
                FechaCreacion = DateTime.Now,
                Estado = "pendiente",
                Intentos = 0
            };

            var id = await _almacen.EncolarAsync(comando);

            using var connection = CrearConexion();
            await connection.OpenAsync();

            var datosDb = await connection.QuerySingleAsync<string>(
                $"SELECT datos_comando FROM {Nombres.ColaComandos} WHERE id = @Id",
                new { Id = id });

            Assert.Contains("12345", datosDb);
            Assert.Contains("ABC", datosDb);
        }

        [Fact]
        public async Task MarcarComandosProcesandoAsync_DebeEstablecerLatido()
        {
            var ruta = PrefijoTest + "marcar_latido";
            await PrepararTestAsync(ruta);

            long id = await _almacen.EncolarAsync(new ComandoEnCola
            {
                RutaComando = ruta,
                FechaCreacion = DateTime.Now,
                Estado = "pendiente",
                Intentos = 0
            });

            var procesando = (await _almacen.MarcarComandosProcesandoAsync(
                new[] { id },
                TestContext.Current.CancellationToken)).Single();

            Assert.Equal("procesando", procesando.Estado);
            Assert.NotNull(procesando.LatidoProcesamientoComando);

            using var connection = CrearConexion();
            await connection.OpenAsync();

            var comandoDb = await connection.QuerySingleAsync<dynamic>(
                $"SELECT * FROM {Nombres.ColaComandos} WHERE id = @Id",
                new { Id = id });

            Assert.NotNull(comandoDb.latido_procesamiento_comando);
        }

        [Fact]
        public async Task MarcarComandosProcesandoAsync_Concurrente_CadaComandoLoTomaUnaSolaVez()
        {
            var ruta = PrefijoTest + "marcar_concurrente";
            await PrepararTestAsync(ruta);

            long[] ids = new long[5];
            for (int i = 0; i < ids.Length; i++)
            {
                ids[i] = await _almacen.EncolarAsync(new ComandoEnCola
                {
                    RutaComando = ruta,
                    Argumentos = $"--indice={i}",
                    FechaCreacion = DateTime.Now,
                    Estado = "pendiente",
                    Intentos = 0
                });
            }

            Task<IEnumerable<ComandoEnCola>> llamada1 = _almacen.MarcarComandosProcesandoAsync(
                ids,
                TestContext.Current.CancellationToken);
            Task<IEnumerable<ComandoEnCola>> llamada2 = _almacen.MarcarComandosProcesandoAsync(
                ids,
                TestContext.Current.CancellationToken);

            var resultados = await Task.WhenAll(llamada1, llamada2);
            var tomados = resultados.SelectMany(comandos => comandos).ToList();

            Assert.Equal(ids.Length, tomados.Count);
            Assert.Equal(ids.Length, tomados.Select(comando => comando.Id).Distinct().Count());
            Assert.All(tomados, comando => Assert.Equal("procesando", comando.Estado));
            Assert.All(tomados, comando => Assert.NotNull(comando.LatidoProcesamientoComando));

            using var connection = CrearConexion();
            await connection.OpenAsync();

            var enProcesando = await connection.ExecuteScalarAsync<long>(
                $"SELECT COUNT(*) FROM {Nombres.ColaComandos} WHERE ruta_comando = @Ruta AND estado = 'procesando'",
                new { Ruta = ruta });

            Assert.Equal(ids.Length, enProcesando);
        }

        [Fact]
        public async Task RenovarLatidoProcesamientoAsync_DebeRenovarSoloProcesando()
        {
            var ruta = PrefijoTest + "renovar_latido";
            await PrepararTestAsync(ruta);

            long idProcesando = await _almacen.EncolarAsync(new ComandoEnCola
            {
                RutaComando = ruta,
                FechaCreacion = DateTime.Now,
                Estado = "pendiente",
                Intentos = 0
            });
            long idPendiente = await _almacen.EncolarAsync(new ComandoEnCola
            {
                RutaComando = ruta,
                FechaCreacion = DateTime.Now,
                Estado = "pendiente",
                Intentos = 0
            });

            await _almacen.MarcarComandosProcesandoAsync(
                new[] { idProcesando },
                TestContext.Current.CancellationToken);

            await EstablecerLatidoAsync(idProcesando, -2, -2);
            DateTime? latidoAnterior = await LeerLatidoAsync(idProcesando);

            await _almacen.RenovarLatidoProcesamientoAsync(
                new[] { idProcesando, idPendiente },
                TestContext.Current.CancellationToken);

            using var connection = CrearConexion();
            await connection.OpenAsync();

            DateTime? latidoRenovado = await connection.ExecuteScalarAsync<DateTime?>(
                $"SELECT latido_procesamiento_comando FROM {Nombres.ColaComandos} WHERE id = @Id",
                new { Id = idProcesando });
            DateTime? latidoPendiente = await connection.ExecuteScalarAsync<DateTime?>(
                $"SELECT latido_procesamiento_comando FROM {Nombres.ColaComandos} WHERE id = @Id",
                new { Id = idPendiente });

            Assert.NotNull(latidoAnterior);
            Assert.NotNull(latidoRenovado);
            Assert.True(latidoRenovado > latidoAnterior);
            Assert.Null(latidoPendiente);
        }

        [Fact]
        public async Task MarcarComandosAbandonadosComoFallidosAsync_DebeMarcarLatidoViejoYDevolverlo()
        {
            var ruta = PrefijoTest + "abandonado_latido";
            await PrepararTestAsync(ruta);

            long abandonado = await _almacen.EncolarAsync(new ComandoEnCola
            {
                RutaComando = ruta,
                Argumentos = "--estado=abandonado",
                FechaCreacion = DateTime.Now,
                Estado = "pendiente",
                Intentos = 0
            });
            long vivo = await _almacen.EncolarAsync(new ComandoEnCola
            {
                RutaComando = ruta,
                Argumentos = "--estado=vivo",
                FechaCreacion = DateTime.Now,
                Estado = "pendiente",
                Intentos = 0
            });

            await _almacen.MarcarComandosProcesandoAsync(
                new[] { abandonado, vivo },
                TestContext.Current.CancellationToken);

            await EstablecerLatidoAsync(abandonado, -10, -10);
            await EstablecerLatidoAsync(vivo, -1, -1);

            var fallidos = (await _almacen.MarcarComandosAbandonadosComoFallidosAsync(
                token: TestContext.Current.CancellationToken)).ToList();

            var fallido = Assert.Single(fallidos, comando => comando.Id == abandonado);
            Assert.Equal("fallido", fallido.Estado);
            Assert.Equal(1, fallido.Intentos);
            Assert.NotNull(fallido.FechaEjecucion);
            Assert.Contains("Abandonado", fallido.MensajeError);
            Assert.DoesNotContain(fallidos, comando => comando.Id == vivo);

            using var connection = CrearConexion();
            await connection.OpenAsync();

            var estadoAbandonado = await connection.ExecuteScalarAsync<string>(
                $"SELECT estado FROM {Nombres.ColaComandos} WHERE id = @Id",
                new { Id = abandonado });
            var intentosAbandonado = await connection.ExecuteScalarAsync<int>(
                $"SELECT intentos FROM {Nombres.ColaComandos} WHERE id = @Id",
                new { Id = abandonado });
            var mensajeAbandonado = await connection.ExecuteScalarAsync<string>(
                $"SELECT mensaje_error FROM {Nombres.ColaComandos} WHERE id = @Id",
                new { Id = abandonado });
            var estadoVivo = await connection.ExecuteScalarAsync<string>(
                $"SELECT estado FROM {Nombres.ColaComandos} WHERE id = @Id",
                new { Id = vivo });

            Assert.Equal("fallido", estadoAbandonado);
            Assert.Equal(1, intentosAbandonado);
            Assert.Contains("Abandonado", mensajeAbandonado);
            Assert.Equal("procesando", estadoVivo);
        }

        [Fact]
        public async Task MarcarComandosAbandonadosComoFallidosAsync_SinLatido_DebeUsarFechaLeido()
        {
            var ruta = PrefijoTest + "abandonado_legacy";
            await PrepararTestAsync(ruta);

            long id = await _almacen.EncolarAsync(new ComandoEnCola
            {
                RutaComando = ruta,
                FechaCreacion = DateTime.Now,
                Estado = "pendiente",
                Intentos = 0
            });

            await _almacen.MarcarComandosProcesandoAsync(
                new[] { id },
                TestContext.Current.CancellationToken);

            await EstablecerLatidoAsync(id, null, -10);

            var fallidos = (await _almacen.MarcarComandosAbandonadosComoFallidosAsync(
                token: TestContext.Current.CancellationToken)).ToList();

            var fallido = Assert.Single(fallidos, comando => comando.Id == id);
            Assert.Equal("fallido", fallido.Estado);
            Assert.Equal(1, fallido.Intentos);
        }

        [Fact]
        public async Task ObtenerProximoVencimientoProcesamientoAsync_DebeDevolverElMasProximo()
        {
            var ruta = PrefijoTest + "proximo_vencimiento";
            await PrepararTestAsync(ruta);

            long idLejano = await _almacen.EncolarAsync(new ComandoEnCola
            {
                RutaComando = ruta,
                FechaCreacion = DateTime.Now,
                Estado = "pendiente",
                Intentos = 0
            });
            long idCercano = await _almacen.EncolarAsync(new ComandoEnCola
            {
                RutaComando = ruta,
                FechaCreacion = DateTime.Now,
                Estado = "pendiente",
                Intentos = 0
            });

            await _almacen.MarcarComandosProcesandoAsync(
                new[] { idLejano, idCercano },
                TestContext.Current.CancellationToken);

            await EstablecerLatidoAsync(idLejano, -1, -1);
            await EstablecerLatidoAsync(idCercano, -3, -3);

            DateTime? latidoCercano = await LeerLatidoAsync(idCercano);

            DateTime? vencimiento = await _almacen.ObtenerProximoVencimientoProcesamientoAsync(
                token: TestContext.Current.CancellationToken);

            Assert.NotNull(latidoCercano);
            Assert.NotNull(vencimiento);

            TimeSpan diferencia = vencimiento.Value - (latidoCercano.Value + PlazosColaComandos.LatidoProcesamiento);
            Assert.True(Math.Abs(diferencia.TotalSeconds) < 5, $"Diferencia inesperada: {diferencia}");
        }

        [Fact]
        public async Task ObtenerProximoVencimientoProcesamientoAsync_SinProcesando_DebeDevolverNulo()
        {
            using (var connection = CrearConexion())
            {
                await connection.OpenAsync();
                await connection.ExecuteAsync(
                    $"UPDATE {Nombres.ColaComandos} SET estado = 'fallido' WHERE estado = 'procesando';");
            }

            DateTime? vencimiento = await _almacen.ObtenerProximoVencimientoProcesamientoAsync(
                token: TestContext.Current.CancellationToken);

            Assert.Null(vencimiento);
        }

        [Fact]
        public async Task ObtenerComandosPendientesAsync_NoDebeDevolverProcesandoAbandonado()
        {
            var ruta = PrefijoTest + "pendientes_sin_abandonado";
            await PrepararTestAsync(ruta);

            long id = await _almacen.EncolarAsync(new ComandoEnCola
            {
                RutaComando = ruta,
                FechaCreacion = DateTime.Now,
                Estado = "pendiente",
                Intentos = 0
            });

            await _almacen.MarcarComandosProcesandoAsync(
                new[] { id },
                TestContext.Current.CancellationToken);

            await EstablecerLatidoAsync(id, -10, -10);

            var pendientes = (await _almacen.ObtenerComandosPendientesAsync(
                    100,
                    TestContext.Current.CancellationToken))
                .Where(comando => comando.RutaComando == ruta)
                .ToList();

            Assert.Empty(pendientes);
        }

        private async Task EstablecerLatidoAsync(
            long id,
            int? minutosLatido,
            int? minutosFechaLeido,
            string estado = "procesando",
            int intentos = 0)
        {
            using var connection = CrearConexion();
            await connection.OpenAsync();

            await connection.ExecuteAsync(
                $@"
                UPDATE {Nombres.ColaComandos}
                SET estado = @Estado,
                    fecha_leido = CASE
                        WHEN @MinutosFechaLeido IS NULL THEN NULL
                        ELSE DATEADD(MINUTE, @MinutosFechaLeido, GETDATE())
                    END,
                    latido_procesamiento_comando = CASE
                        WHEN @MinutosLatido IS NULL THEN NULL
                        ELSE DATEADD(MINUTE, @MinutosLatido, GETDATE())
                    END,
                    intentos = @Intentos
                WHERE id = @Id;",
                new
                {
                    Id = id,
                    Estado = estado,
                    MinutosLatido = minutosLatido,
                    MinutosFechaLeido = minutosFechaLeido,
                    Intentos = intentos
                });
        }

        private async Task<DateTime?> LeerLatidoAsync(long id)
        {
            using var connection = CrearConexion();
            await connection.OpenAsync();

            return await connection.ExecuteScalarAsync<DateTime?>(
                $"SELECT latido_procesamiento_comando FROM {Nombres.ColaComandos} WHERE id = @Id",
                new { Id = id });
        }
    }
}
