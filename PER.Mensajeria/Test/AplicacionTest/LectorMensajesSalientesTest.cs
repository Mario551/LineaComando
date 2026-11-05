using System.Text.Json;
using AplicacionTest.Infraestructura;
using PER.Mensajeria.Aplicacion.Contexto;
using PER.Mensajeria.Aplicacion.Contexto.Salida;
using PER.Mensajeria.Aplicacion.Contexto.Salida.Estrategias;

namespace AplicacionTest;

public class LectorMensajesSalientesTest
{
    [Fact]
    public void LectorMensajes_EstrategiaDuplicada_DebeLanzar()
    {
        InvalidOperationException excepcion = Assert.Throws<InvalidOperationException>(() =>
            new LectorMensajesSalientes(
            [
                new EstrategiaLecturaBotonesMensajeSaliente(),
                new EstrategiaLecturaBotonesMensajeSaliente()
            ]));

        Assert.Contains("botones", excepcion.Message, StringComparison.Ordinal);
        Assert.Contains(
            nameof(EstrategiaLecturaBotonesMensajeSaliente),
            excepcion.Message,
            StringComparison.Ordinal);
    }

    [Fact]
    public void LeerBotones_Valido_DebeCrearOpciones()
    {
        LectorMensajesSalientes lector = LectorMensajesSalientesPrueba.Crear();
        JsonElement raiz = RaizConMensajes(new Dictionary<string, object?>
        {
            ["tipoMensaje"] = "botones",
            ["contenido"] = "Elige una opcion",
            ["encabezado"] = "Hola",
            ["pie"] = "Gracias",
            ["botones"] = new object[]
            {
                new Dictionary<string, object?> { ["id"] = "si", ["titulo"] = "Si" },
                new Dictionary<string, object?> { ["id"] = "no", ["titulo"] = "No" }
            }
        });

        ResultadoLecturaMensajesSalientes lectura = lector.Leer(raiz);

        Assert.True(lectura.Exitoso);
        MensajeSalienteContexto mensaje = Assert.Single(lectura.Mensajes);
        Assert.Equal("botones", mensaje.TipoMensaje);
        Assert.Equal("Elige una opcion", mensaje.Contenido);
        Assert.NotNull(mensaje.Interactivo);
        Assert.Equal("Hola", mensaje.Interactivo.Encabezado);
        Assert.Equal("Gracias", mensaje.Interactivo.Pie);
        Assert.Null(mensaje.Interactivo.TextoBoton);
        Assert.Collection(
            mensaje.Opciones,
            opcion =>
            {
                Assert.Equal(1, opcion.Orden);
                Assert.Equal("si", opcion.Identificador);
                Assert.Equal("Si", opcion.Titulo);
                Assert.Null(opcion.Seccion);
            },
            opcion =>
            {
                Assert.Equal(2, opcion.Orden);
                Assert.Equal("no", opcion.Identificador);
                Assert.Equal("No", opcion.Titulo);
                Assert.Null(opcion.Seccion);
            });
    }

    [Theory]
    [InlineData(3, 20, 200, true)]
    [InlineData(4, 20, 200, false)]
    [InlineData(3, 21, 200, false)]
    [InlineData(3, 20, 201, false)]
    public void LeerBotones_Limites(
        int cantidadBotones,
        int longitudTitulo,
        int longitudIdentificador,
        bool esperadoValido)
    {
        LectorMensajesSalientes lector = LectorMensajesSalientesPrueba.Crear();
        List<object> botones = [];
        for (int indice = 0; indice < cantidadBotones; indice++)
        {
            botones.Add(new Dictionary<string, object?>
            {
                ["id"] = new string('i', longitudIdentificador - 1) + (indice + 1),
                ["titulo"] = new string('t', longitudTitulo - 1) + (indice + 1)
            });
        }

        JsonElement raiz = RaizConMensajes(new Dictionary<string, object?>
        {
            ["tipoMensaje"] = "botones",
            ["contenido"] = "Elige",
            ["botones"] = botones
        });

        ResultadoLecturaMensajesSalientes lectura = lector.Leer(raiz);

        Assert.Equal(esperadoValido, lectura.Exitoso);
        Assert.Equal(esperadoValido, lectura.Mensajes.Count == 1);
    }

    [Fact]
    public void LeerBotones_TitulosRepetidos_DebeSerError()
    {
        LectorMensajesSalientes lector = LectorMensajesSalientesPrueba.Crear();
        JsonElement raiz = RaizConMensajes(new Dictionary<string, object?>
        {
            ["tipoMensaje"] = "botones",
            ["contenido"] = "Elige",
            ["botones"] = new object[]
            {
                new Dictionary<string, object?> { ["id"] = "uno", ["titulo"] = "Igual" },
                new Dictionary<string, object?> { ["id"] = "dos", ["titulo"] = "Igual" }
            }
        });

        ResultadoLecturaMensajesSalientes lectura = lector.Leer(raiz);

        Assert.False(lectura.Exitoso);
        Assert.Contains(
            lectura.Errores,
            error => error.Contains("repetido", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void LeerLista_Valida_DebeCrearOpcionesConSeccion()
    {
        LectorMensajesSalientes lector = LectorMensajesSalientesPrueba.Crear();
        JsonElement raiz = RaizConMensajes(new Dictionary<string, object?>
        {
            ["tipoMensaje"] = "lista",
            ["contenido"] = "Elige una opcion",
            ["encabezado"] = "Catalogo",
            ["pie"] = "Fin",
            ["textoBoton"] = "Ver opciones",
            ["secciones"] = new object[]
            {
                new Dictionary<string, object?>
                {
                    ["titulo"] = "Primera",
                    ["filas"] = new object[]
                    {
                        new Dictionary<string, object?>
                        {
                            ["id"] = "op-1",
                            ["titulo"] = "Uno",
                            ["descripcion"] = "Descripcion uno"
                        },
                        new Dictionary<string, object?>
                        {
                            ["id"] = "op-2",
                            ["titulo"] = "Dos"
                        }
                    }
                },
                new Dictionary<string, object?>
                {
                    ["titulo"] = "Segunda",
                    ["filas"] = new object[]
                    {
                        new Dictionary<string, object?>
                        {
                            ["id"] = "op-3",
                            ["titulo"] = "Tres"
                        }
                    }
                }
            }
        });

        ResultadoLecturaMensajesSalientes lectura = lector.Leer(raiz);

        Assert.True(lectura.Exitoso);
        MensajeSalienteContexto mensaje = Assert.Single(lectura.Mensajes);
        Assert.Equal("lista", mensaje.TipoMensaje);
        Assert.NotNull(mensaje.Interactivo);
        Assert.Equal("Ver opciones", mensaje.Interactivo.TextoBoton);
        Assert.Collection(
            mensaje.Opciones,
            opcion =>
            {
                Assert.Equal(1, opcion.Orden);
                Assert.Equal("Primera", opcion.Seccion);
                Assert.Equal("op-1", opcion.Identificador);
                Assert.Equal("Descripcion uno", opcion.Descripcion);
            },
            opcion =>
            {
                Assert.Equal(2, opcion.Orden);
                Assert.Equal("Primera", opcion.Seccion);
                Assert.Equal("op-2", opcion.Identificador);
            },
            opcion =>
            {
                Assert.Equal(3, opcion.Orden);
                Assert.Equal("Segunda", opcion.Seccion);
                Assert.Equal("op-3", opcion.Identificador);
            });
    }

    [Theory]
    [InlineData(10, 24, 72, 24, 20, true)]
    [InlineData(11, 24, 72, 24, 20, false)]
    [InlineData(10, 25, 72, 24, 20, false)]
    [InlineData(10, 24, 73, 24, 20, false)]
    [InlineData(10, 24, 72, 25, 20, false)]
    [InlineData(10, 24, 72, 24, 21, false)]
    public void LeerLista_Limites(
        int cantidadFilas,
        int longitudTituloFila,
        int longitudDescripcion,
        int longitudTituloSeccion,
        int longitudTextoBoton,
        bool esperadoValido)
    {
        LectorMensajesSalientes lector = LectorMensajesSalientesPrueba.Crear();
        int filasPrimera = (cantidadFilas + 1) / 2;
        int filasSegunda = cantidadFilas - filasPrimera;
        int ordenFila = 0;

        List<object> CrearFilas(int cantidad)
        {
            List<object> filas = [];
            for (int indice = 0; indice < cantidad; indice++)
            {
                ordenFila++;
                filas.Add(new Dictionary<string, object?>
                {
                    ["id"] = $"op-{ordenFila}",
                    ["titulo"] = ordenFila.ToString().PadLeft(longitudTituloFila, 't'),
                    ["descripcion"] = new string('d', longitudDescripcion)
                });
            }

            return filas;
        }

        JsonElement raiz = RaizConMensajes(new Dictionary<string, object?>
        {
            ["tipoMensaje"] = "lista",
            ["contenido"] = "Elige",
            ["textoBoton"] = new string('b', longitudTextoBoton),
            ["secciones"] = new object[]
            {
                new Dictionary<string, object?>
                {
                    ["titulo"] = new string('s', longitudTituloSeccion - 1) + "1",
                    ["filas"] = CrearFilas(filasPrimera)
                },
                new Dictionary<string, object?>
                {
                    ["titulo"] = new string('s', longitudTituloSeccion - 1) + "2",
                    ["filas"] = CrearFilas(filasSegunda)
                }
            }
        });

        ResultadoLecturaMensajesSalientes lectura = lector.Leer(raiz);

        Assert.Equal(esperadoValido, lectura.Exitoso);
    }

    [Theory]
    [InlineData("dosSinTitulo")]
    [InlineData("sinFilas")]
    public void LeerLista_Secciones_DebeSerError(string caso)
    {
        LectorMensajesSalientes lector = LectorMensajesSalientesPrueba.Crear();
        object[] secciones = caso == "dosSinTitulo"
            ?
            [
                new Dictionary<string, object?>
                {
                    ["filas"] = new object[]
                    {
                        new Dictionary<string, object?> { ["id"] = "op-1", ["titulo"] = "Uno" }
                    }
                },
                new Dictionary<string, object?>
                {
                    ["filas"] = new object[]
                    {
                        new Dictionary<string, object?> { ["id"] = "op-2", ["titulo"] = "Dos" }
                    }
                }
            ]
            :
            [
                new Dictionary<string, object?>
                {
                    ["titulo"] = "Unica",
                    ["filas"] = Array.Empty<object>()
                }
            ];

        JsonElement raiz = RaizConMensajes(new Dictionary<string, object?>
        {
            ["tipoMensaje"] = "lista",
            ["contenido"] = "Elige",
            ["textoBoton"] = "Ver",
            ["secciones"] = secciones
        });

        ResultadoLecturaMensajesSalientes lectura = lector.Leer(raiz);

        Assert.False(lectura.Exitoso);
        Assert.NotEmpty(lectura.Errores);
    }

    [Theory]
    [InlineData("botonEmoji")]
    [InlineData("botonMarkdown")]
    [InlineData("listaEmoji")]
    [InlineData("listaMarkdown")]
    public void Leer_EmojiOMarkdownEnTitulo_DebeSerError(string caso)
    {
        LectorMensajesSalientes lector = LectorMensajesSalientesPrueba.Crear();
        Dictionary<string, object?> mensaje = caso.StartsWith("boton", StringComparison.Ordinal)
            ? new Dictionary<string, object?>
            {
                ["tipoMensaje"] = "botones",
                ["contenido"] = "Elige",
                ["botones"] = new object[]
                {
                    new Dictionary<string, object?>
                    {
                        ["id"] = "uno",
                        ["titulo"] = caso == "botonEmoji" ? "Hola \U0001F600" : "*negrita*"
                    }
                }
            }
            : new Dictionary<string, object?>
            {
                ["tipoMensaje"] = "lista",
                ["contenido"] = "Elige",
                ["textoBoton"] = caso == "listaEmoji" ? "Ver \U0001F600" : "*Ver*",
                ["secciones"] = new object[]
                {
                    new Dictionary<string, object?>
                    {
                        ["titulo"] = "Unica",
                        ["filas"] = new object[]
                        {
                            new Dictionary<string, object?>
                            {
                                ["id"] = "op-1",
                                ["titulo"] = "Uno"
                            }
                        }
                    }
                }
            };

        ResultadoLecturaMensajesSalientes lectura = lector.Leer(RaizConMensajes(mensaje));

        Assert.False(lectura.Exitoso);
        Assert.NotEmpty(lectura.Errores);
    }

    [Fact]
    public void Leer_IdentificadoresRepetidos_DebeSerError()
    {
        LectorMensajesSalientes lector = LectorMensajesSalientesPrueba.Crear();
        JsonElement raiz = RaizConMensajes(new Dictionary<string, object?>
        {
            ["tipoMensaje"] = "botones",
            ["contenido"] = "Elige",
            ["botones"] = new object[]
            {
                new Dictionary<string, object?> { ["id"] = "igual", ["titulo"] = "Uno" },
                new Dictionary<string, object?> { ["id"] = "igual", ["titulo"] = "Dos" }
            }
        });

        ResultadoLecturaMensajesSalientes lectura = lector.Leer(raiz);

        Assert.False(lectura.Exitoso);
        Assert.Contains(
            lectura.Errores,
            error => error.Contains("repetido", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void Leer_CuerpoMayorA1024_DebeSerError()
    {
        LectorMensajesSalientes lector = LectorMensajesSalientesPrueba.Crear();
        JsonElement raiz = RaizConMensajes(new Dictionary<string, object?>
        {
            ["tipoMensaje"] = "botones",
            ["contenido"] = new string('c', 1025),
            ["botones"] = new object[]
            {
                new Dictionary<string, object?> { ["id"] = "uno", ["titulo"] = "Uno" }
            }
        });

        ResultadoLecturaMensajesSalientes lectura = lector.Leer(raiz);

        Assert.False(lectura.Exitoso);
        Assert.NotEmpty(lectura.Errores);
    }

    [Fact]
    public void LeerContacto_Valido()
    {
        LectorMensajesSalientes lector = LectorMensajesSalientesPrueba.Crear();
        JsonElement raiz = RaizConMensajes(new Dictionary<string, object?>
        {
            ["tipoMensaje"] = "contacto",
            ["contactos"] = new object[]
            {
                new Dictionary<string, object?>
                {
                    ["nombreFormateado"] = "Ana Perez",
                    ["nombres"] = "Ana",
                    ["apellidos"] = "Perez",
                    ["organizacion"] = "PER",
                    ["departamento"] = "Ventas",
                    ["cargo"] = "Gerente",
                    ["fechaNacimiento"] = "1990-10-30",
                    ["telefonos"] = new object[]
                    {
                        new Dictionary<string, object?>
                        {
                            ["numero"] = "+573001112233",
                            ["etiqueta"] = "CELL",
                            ["idWhatsApp"] = "wa-1"
                        }
                    },
                    ["emails"] = new object[]
                    {
                        new Dictionary<string, object?>
                        {
                            ["email"] = "ana@example.com",
                            ["etiqueta"] = "WORK"
                        }
                    },
                    ["urls"] = new object[]
                    {
                        new Dictionary<string, object?>
                        {
                            ["url"] = "https://example.com",
                            ["etiqueta"] = "HOME"
                        }
                    },
                    ["direcciones"] = new object[]
                    {
                        new Dictionary<string, object?>
                        {
                            ["calle"] = "Calle 1",
                            ["ciudad"] = "Bogota",
                            ["departamentoEstado"] = "Cundinamarca",
                            ["codigoPostal"] = "110111",
                            ["pais"] = "Colombia",
                            ["codigoPais"] = "CO",
                            ["etiqueta"] = "HOME"
                        }
                    }
                }
            }
        });

        ResultadoLecturaMensajesSalientes lectura = lector.Leer(raiz);

        Assert.True(lectura.Exitoso);
        MensajeSalienteContexto mensaje = Assert.Single(lectura.Mensajes);
        Assert.Equal("contacto", mensaje.TipoMensaje);
        var contacto = Assert.Single(mensaje.Contactos);
        Assert.Equal("Ana Perez", contacto.NombreFormateado);
        Assert.Equal("Ana", contacto.Nombres);
        Assert.Equal(new DateOnly(1990, 10, 30), contacto.FechaNacimiento);
        Assert.Equal(3, contacto.Datos.Count);
        Assert.Equal("+573001112233", contacto.Datos[0].Valor);
        Assert.Equal("CELL", contacto.Datos[0].Etiqueta);
        Assert.Equal("wa-1", contacto.Datos[0].IdentificadorWhatsApp);
        var direccion = Assert.Single(contacto.Direcciones);
        Assert.Equal("Calle 1", direccion.Calle);
        Assert.Equal("CO", direccion.CodigoPais);
    }

    [Theory]
    [InlineData("sinNombreFormateado")]
    [InlineData("sinNombres")]
    [InlineData("etiquetaMovil")]
    [InlineData("fechaInvalida")]
    public void LeerContacto_Invalido(string caso)
    {
        LectorMensajesSalientes lector = LectorMensajesSalientesPrueba.Crear();
        Dictionary<string, object?> contacto = new()
        {
            ["nombreFormateado"] = "Ana Perez",
            ["nombres"] = "Ana",
            ["telefonos"] = new object[]
            {
                new Dictionary<string, object?>
                {
                    ["numero"] = "+573001112233",
                    ["etiqueta"] = "CELL"
                }
            },
            ["fechaNacimiento"] = "1990-10-30"
        };

        switch (caso)
        {
            case "sinNombreFormateado":
                contacto.Remove("nombreFormateado");
                break;
            case "sinNombres":
                contacto.Remove("nombres");
                break;
            case "etiquetaMovil":
                contacto["telefonos"] = new object[]
                {
                    new Dictionary<string, object?>
                    {
                        ["numero"] = "+573001112233",
                        ["etiqueta"] = "MOVIL"
                    }
                };
                break;
            case "fechaInvalida":
                contacto["fechaNacimiento"] = "30/10/1990";
                break;
        }

        JsonElement raiz = RaizConMensajes(new Dictionary<string, object?>
        {
            ["tipoMensaje"] = "contacto",
            ["contactos"] = new object[] { contacto }
        });

        ResultadoLecturaMensajesSalientes lectura = lector.Leer(raiz);

        Assert.False(lectura.Exitoso);
        Assert.NotEmpty(lectura.Errores);
    }

    [Theory]
    [InlineData(
        "{\"accion\":\"responder\",\"mensajes\":[{\"tipoMensaje\":\"ubicacion\","
        + "\"latitud\":4.71,\"longitud\":-74.07,\"nombre\":\"Bogota\","
        + "\"direccion\":\"Centro\"}]}")]
    [InlineData(
        "{\"accion\":\"responder\",\"mensajes\":[{\"tipoMensaje\":\"ubicacion\","
        + "\"contenido\":\"{\\\"latitude\\\":4.71,\\\"longitude\\\":-74.07,"
        + "\\\"name\\\":\\\"Bogota\\\",\\\"address\\\":\\\"Centro\\\"}\"}]}")]
    public void LeerUbicacion_FormatosNuevoYActual(string json)
    {
        LectorMensajesSalientes lector = LectorMensajesSalientesPrueba.Crear();

        ResultadoLecturaMensajesSalientes lectura = lector.Leer(LeerRaiz(json));

        Assert.True(lectura.Exitoso);
        MensajeSalienteContexto mensaje = Assert.Single(lectura.Mensajes);
        Assert.Equal("ubicacion", mensaje.TipoMensaje);
        using JsonDocument contenido = JsonDocument.Parse(mensaje.Contenido!);
        Assert.Equal(4.71, contenido.RootElement.GetProperty("latitude").GetDouble());
        Assert.Equal(-74.07, contenido.RootElement.GetProperty("longitude").GetDouble());
        Assert.Equal("Bogota", contenido.RootElement.GetProperty("name").GetString());
        Assert.Equal("Centro", contenido.RootElement.GetProperty("address").GetString());
    }

    [Fact]
    public void Leer_TipoDesconocido_DebeSerError()
    {
        LectorMensajesSalientes lector = LectorMensajesSalientesPrueba.Crear();
        JsonElement raiz = RaizConMensajes(new Dictionary<string, object?>
        {
            ["tipoMensaje"] = "encuesta",
            ["contenido"] = "Elige"
        });

        ResultadoLecturaMensajesSalientes lectura = lector.Leer(raiz);

        Assert.False(lectura.Exitoso);
        string error = Assert.Single(lectura.Errores);
        Assert.Contains("encuesta", error, StringComparison.Ordinal);
        Assert.Contains("Tipos disponibles", error, StringComparison.Ordinal);
    }

    [Fact]
    public void Leer_TipoDesactivado_DebeSerError()
    {
        ConfiguracionTiposMensajeSalida configuracion = new()
        {
            Desactivados = new HashSet<string>(StringComparer.Ordinal) { "contacto" }
        };
        LectorMensajesSalientes lector = LectorMensajesSalientesPrueba.Crear(configuracion);
        JsonElement raiz = RaizConMensajes(new Dictionary<string, object?>
        {
            ["tipoMensaje"] = "contacto",
            ["contactos"] = new object[]
            {
                new Dictionary<string, object?>
                {
                    ["nombreFormateado"] = "Ana",
                    ["nombres"] = "Ana"
                }
            }
        });

        ResultadoLecturaMensajesSalientes lectura = lector.Leer(raiz);

        Assert.False(lectura.Exitoso);
        string error = Assert.Single(lectura.Errores);
        Assert.Contains("contacto", error, StringComparison.Ordinal);
        Assert.Contains("no está disponible", error, StringComparison.Ordinal);
        Assert.DoesNotContain("contacto", lector.TiposDisponibles);
    }

    [Fact]
    public void Leer_VariosTipos_DebeConservarOrden()
    {
        LectorMensajesSalientes lector = LectorMensajesSalientesPrueba.Crear();
        JsonElement raiz = RaizConMensajes(
            new Dictionary<string, object?>
            {
                ["tipoMensaje"] = "texto",
                ["contenido"] = "Primero"
            },
            new Dictionary<string, object?>
            {
                ["tipoMensaje"] = "botones",
                ["contenido"] = "Segundo",
                ["botones"] = new object[]
                {
                    new Dictionary<string, object?> { ["id"] = "uno", ["titulo"] = "Uno" }
                }
            },
            new Dictionary<string, object?>
            {
                ["tipoMensaje"] = "texto",
                ["contenido"] = "Tercero"
            });

        ResultadoLecturaMensajesSalientes lectura = lector.Leer(raiz);

        Assert.True(lectura.Exitoso);
        Assert.Collection(
            lectura.Mensajes,
            mensaje => Assert.Equal("texto", mensaje.TipoMensaje),
            mensaje => Assert.Equal("botones", mensaje.TipoMensaje),
            mensaje => Assert.Equal("texto", mensaje.TipoMensaje));
        Assert.Equal(["Primero", "Segundo", "Tercero"], lectura.Mensajes.Select(m => m.Contenido));
    }

    [Fact]
    public void Leer_ErrorEnUnElemento_DebeIndicarPosicion()
    {
        LectorMensajesSalientes lector = LectorMensajesSalientesPrueba.Crear();
        JsonElement raiz = RaizConMensajes(
            new Dictionary<string, object?>
            {
                ["tipoMensaje"] = "texto",
                ["contenido"] = "Valido"
            },
            new Dictionary<string, object?>
            {
                ["tipoMensaje"] = "texto",
                ["contenido"] = " "
            });

        ResultadoLecturaMensajesSalientes lectura = lector.Leer(raiz);

        Assert.False(lectura.Exitoso);
        Assert.Single(lectura.Mensajes);
        Assert.Contains(
            lectura.Errores,
            error => error.StartsWith("mensajes[1]:", StringComparison.Ordinal));
    }

    [Fact]
    public void Leer_SinMensajes_DebeUsarContenidoDeRaizComoTexto()
    {
        LectorMensajesSalientes lector = LectorMensajesSalientesPrueba.Crear();

        ResultadoLecturaMensajesSalientes lectura = lector.Leer(LeerRaiz(
            "{\"accion\":\"responder\",\"contenido\":\"Hola\"}"));

        Assert.True(lectura.Exitoso);
        MensajeSalienteContexto mensaje = Assert.Single(lectura.Mensajes);
        Assert.Equal("texto", mensaje.TipoMensaje);
        Assert.Equal("Hola", mensaje.Contenido);
    }

    [Fact]
    public void TiposDisponibles_DebeIncluirLasCincoEstrategias()
    {
        LectorMensajesSalientes lector = LectorMensajesSalientesPrueba.Crear();

        Assert.Equal(
            ["texto", "ubicacion", "botones", "lista", "contacto"],
            lector.TiposDisponibles);
        Assert.Equal(5, lector.DescripcionesProtocolo.Count);
    }

    private static JsonElement RaizConMensajes(params object[] mensajes)
    {
        return LeerRaiz(JsonSerializer.Serialize(new
        {
            accion = "responder",
            mensajes
        }));
    }

    private static JsonElement LeerRaiz(string json)
    {
        using JsonDocument documento = JsonDocument.Parse(json);
        return documento.RootElement.Clone();
    }
}
