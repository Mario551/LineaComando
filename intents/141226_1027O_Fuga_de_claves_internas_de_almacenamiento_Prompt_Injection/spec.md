# Especificación de Remediación — S4: Fuga de Claves Internas, Prompt Injection (`system`), Consolidación Multimedia y Compactación Automática al 80%

- **Auditoría origen:** [analisis_tecnico_S1-S5_M1-M18.md](file:///home/mariogentoo/Documentos/Repos/github.com/Mario551/PER/.agents/analisis_tecnico_S1-S5_M1-M18.md) — Punto **S4**
- **Plan detallado paso a paso:** [plan.md](file:///home/mariogentoo/Documentos/Repos/github.com/Mario551/PER/intents/141226_1027O_Fuga_de_claves_internas_de_almacenamiento_Prompt_Injection/plan.md)
- **Rama base:** `main`
- **Estado:** Planificación aprobada para implementación (sin modificaciones en código fuente todavía)

---

## 1. Resumen del Problema y Decisiones Arquitectónicas Cerradas

El hallazgo **S4** reúne tres vulnerabilidades alcanzables directamente desde mensajes externos de WhatsApp, más una causa arquitectónica raíz con defectos colaterales en la cadena de resultados de comandos:

1. **Fuga de claves internas de almacenamiento (`Referencia.Proveedor`/`Clave`) al LLM compactador:** `per_metadata_entradas_contexto_ia` no separaba la vista para la IA de los datos privados de negocio, guardando en `contenido` el JSON crudo de `ResultadoMultimediaComando`. Aunque los adaptadores de decisión aplicaban `PresentacionResultadoComandoMultimedia.Compactar(...)`, ambos servicios de compactación (`OpenRouterIntencionContextoServicio` y `OpenCodeIntencionContextoServicio`) enviaban `entrada.Contenido` crudo junto con `reasoning` y `reasoningDetails`.
2. **Escalada de Prompt Injection a `role: "system"` en OpenRouter:** `OpenRouterModeloAdaptador.CrearSolicitudDecision` inyectaba `COMPACTACION_CONTEXTO_INICIAL` (resumen generado desde mensajes de usuarios) con `Rol = "system"`.
3. **Abuso de `limite_ventana` en OpenCode:** `OpenCodeAgenteAdaptador` ofrecía `{"accion":"limite_ventana"}` en el prompt de sistema y aceptaba esa salida del modelo sin verificar tokens reales, permitiendo inducir compactaciones y pérdida de contexto vía prompt injection.

### Decisiones cerradas en debate de arquitectura

| Eje | Decisión aprobada |
|---|---|
| **Alcance (Debate 1)** | **Opción A:** S4 completo en una sola entrega coherente (seguridad + estandarización de resultados de comandos + consolidación multimedia + corrección de bugs colaterales). |
| **Persistencia privada (Debate 2)** | **Tabla hija normalizada** `per_elementos_multimedia_contexto` (FK `DeleteBehavior.Restrict` a `per_metadata_entradas_contexto_ia`, migración `0009` en PostgreSQL y SQL Server, columnas con longitudes potencia de $2^n$). `per_metadata_entradas_contexto_ia.contenido` guarda **exclusivamente texto limpio para la IA**. |
| **Estandarización y Consolidación Multimedia (Debate 3 — Opción 3)** | **Se elimina por completo el modo de envío directo (Forma 2)** (`RespuestaMultimediaComando`, `MensajeMultimediaComando` y `RegistrarSalidasMultimediaAsync`). Todo comando retorna un resultado bajo la interfaz marcador única `IResultadoComandoContexto` en `PER.Mensajeria.Core` (`LineaComando.Cola` y `LineaComando.Builder` quedan 100% desacoplados sin referencia a `PER.Mensajeria`), procesado mediante **patrón Strategy** (`IEstrategiaResultadoComando` vía `TryAddEnumerable`) reutilizando `PER.Comandos.Tipos.Resultado.Resultado<PlanProcesamientoResultadoComando>` (añadiendo constructores estáticos `Exito`/`Fallo` retrocompatibles en `Comandos/Tipos/Resultado/Resultado.cs`). En multimedia existe **una sola estructura coherente**: la unidad `ElementoMultimedia` usada en `ResultadoMultimediaComando` (con fábricas `DesdeElemento` para **1 unidad** y `DesdeElementos` para **lista de unidades**); la IA siempre decide qué enviar al cliente. |
| **Límite de ventana y compactación (Debate 4)** | Eliminar `{"accion":"limite_ventana"}` manual del modelo en OpenCode. Permitir configurar `LimiteTokensCompactacion` en el builder (OpenRouter y OpenCode); si no se configura, compactar automáticamente al **80% de la ventana** del modelo/agente (en OpenRouter desde `LimiteVentanaTokens`; en OpenCode desde `LimiteVentanaTokens` o autodescubierto vía `GET /agent` + `GET /provider` en caché Singleton), manteniendo `RechazoProveedor` reforzado como red de seguridad. |
| **Razonamiento en compactación (4B)** | **Excluir `reasoning` y `reasoningDetails`** de `CrearFragmentos` en OpenRouter y OpenCode (respaldado por guías de Anthropic y OpenRouter: `reasoning_details` contiene firmas/bloques cifrados útiles solo en turnos consecutivos dentro de la misma línea y puede disparar rechazos `reasoning_extraction` al resumir). |

---

## 2. Árbol de Directorios (Archivos Nuevos, a Modificar y a Eliminar)

> **`LineaComando.Cola` y `LineaComando.Builder` no se modifican** (siguen 100% desacoplados de `PER.Mensajeria`). El único cambio en `LineaComando/` es aditivo y retrocompatible en `Comandos/Tipos/Resultado/Resultado.cs` (fábricas estáticas `Exito`/`Fallo`) + su test unitario en `ComandosTest`.

```text
PER/
├── intents/
│   └── 141226_1027O_Fuga_de_claves_internas_de_almacenamiento_Prompt_Injection/
│       ├── spec.md                                                                [ESPECIFICACIÓN]
│       ├── plan.md                                                                [PLAN DETALLADO]
│       └── test/
│           ├── 01_test_resultado_exito_fallo_comandos.svg                         [TEST 01 - Resultado.Exito/Fallo]
│           ├── 02_test_resultado_multimedia_unidad_y_lista.svg                    [TEST 02 - Multimedia 1 unidad / lista]
│           ├── 03_test_estrategia_multimedia_proveedor_y_contenido_limpio.svg     [TEST 03 - Estrategia multimedia]
│           ├── 04_test_ejecutor_salida_null_y_tipo_no_soportado.svg               [TEST 04 - Salida==null y clase obsoleta]
│           ├── 05_test_persistencia_tabla_hija_elementos_multimedia.svg           [TEST 05 - Tabla hija 0009 y datosIntermedios]
│           ├── 06_test_validador_salidas_sin_json_sniffing.svg                    [TEST 06 - Validador sin JSON-sniffing]
│           ├── 07_test_compactacion_sin_claves_ni_reasoning.svg                   [TEST 07 - Compactación sin claves/reasoning]
│           ├── 08_test_openrouter_rol_user_en_compactacion.svg                    [TEST 08 - OpenRouter Rol="user"]
│           ├── 09_test_opencode_rechaza_limite_ventana_manual.svg                 [TEST 09 - OpenCode sin limite_ventana manual]
│           ├── 10_test_autocompactacion_umbral_80_y_builder.svg                   [TEST 10 - Umbral 80% y validación Builder]
│           ├── 11_test_opencode_autodescubrimiento_cache_singleton.svg            [TEST 11 - OpenCode /agent+/provider cacheado]
│           ├── 12_mod_ejecucion_comando_contexto_aplicacion_test.svg              [MOD 12 - EjecucionComandoContextoAplicacionTest]
│           ├── 13_mod_presentacion_multimedia_test.svg                            [MOD 13 - PresentacionMultimediaTest]
│           ├── 14_mod_validador_salidas_contexto_test.svg                         [MOD 14 - ValidadorSalidasContextoTest]
│           ├── 15_mod_contexto_conversacion_multimedia_bd_test.svg                [MOD 15 - ContextoConversacionServicioMultimediaBaseDatosTest]
│           ├── 16_mod_ejecutor_comando_lineacomando_test.svg                      [MOD 16 - EjecutorComandoLineaComandoServicioTest]
│           ├── 17_mod_procesador_resultado_multimedia_test.svg                    [MOD 17 - ProcesadorResultadoMultimediaComandoTest]
│           ├── 18_mod_integracion_medios_infobip_test.svg                         [MOD 18 - IntegracionMediosInfobipTest]
│           ├── 19_mod_contexto_conversacion_servicio_test.svg                     [MOD 19 - ContextoConversacionServicioTest]
│           └── 20_mod_registrar_contexto_ia_aplicacion_test.svg                   [MOD 20 - RegistrarContextoIAAplicacionTest]
│
├── LineaComando/
│   ├── Comandos/
│   │   └── Tipos/Resultado/
│   │       └── Resultado.cs                                                       [MODIFICAR - Fábricas estáticas Exito/Fallo en Resultado y Resultado<T>]
│   └── Test/
│       └── ComandosTest/
│           └── ResultadoTiposTest.cs                                              [NUEVO - Pruebas unitarias de Exito/Fallo y compatibilidad]
│
└── PER.Mensajeria/
    ├── Core/
    │   ├── Comandos/
    │   │   ├── IResultadoComandoContexto.cs                                       [NUEVO - Interfaz única de retorno]
    │   │   └── ResultadoTextoComando.cs                                           [NUEVO - Resultado texto estándar]
    │   └── Multimedia/
    │       ├── ResultadoMultimediaComando.cs                                      [MODIFICAR - Único resultado multimedia (1 unidad o lista) : IResultadoComandoContexto]
    │       ├── RespuestaMultimediaComando.cs                                      [ELIMINAR - Modo envío directo suprimido]
    │       └── MensajeMultimediaComando.cs                                        [ELIMINAR - Modo envío directo suprimido]
    │
    ├── Entidad/
    │   ├── DAO/
    │   │   └── DAOElementoMultimediaContexto.cs                                   [NUEVO - Entidad tabla hija normalizada]
    │   └── DTO/
    │       └── IntencionOpenCode/
    │           ├── DTOOpenCodeAgenteInfo.cs                                       [NUEVO - Respuesta GET /agent]
    │           └── DTOOpenCodeProveedoresInfo.cs                                  [NUEVO - Respuesta GET /provider (limit.context)]
    │
    ├── Datos/
    │   ├── Configuracion/
    │   │   └── ElementoMultimediaContextoConfiguracion.cs                         [NUEVO - Config EF tabla hija, longitudes 2^n]
    │   ├── Contexto/
    │   │   └── MensajeriaContextoDB.cs                                            [MODIFICAR - DbSet<DAOElementoMultimediaContexto>]
    │   ├── Repositorio/
    │   │   └── ElementoMultimediaContexto/
    │   │       ├── IElementoMultimediaContextoRepositorio.cs                      [NUEVO - Interfaz repositorio]
    │   │       └── ElementoMultimediaContextoRepositorio.cs                       [NUEVO - Implementación repositorio]
    │   ├── UnitOfWork/
    │   │   ├── IUnitOfWork.cs                                                     [MODIFICAR - Exponer ElementoMultimediaContextoRepositorio]
    │   │   └── UnitOfWork.cs                                                      [MODIFICAR - Instanciar repositorio]
    │   └── Migraciones/
    │       ├── ConfiguracionModeloMensajeria.cs                                   [MODIFICAR - Registrar ElementoMultimediaContextoConfiguracion]
    │       ├── PostgreSql/
    │       │   ├── <timestamp>_0009_ElementosMultimediaContexto.cs                [NUEVO - Migración EF PG]
    │       │   ├── <timestamp>_0009_ElementosMultimediaContexto.Designer.cs       [NUEVO]
    │       │   └── ContextoMigracionMensajeriaPostgreSqlModelSnapshot.cs          [MODIFICAR]
    │       └── SqlServer/
    │           ├── <timestamp>_0009_ElementosMultimediaContexto.cs                [NUEVO - Migración EF SQL Server]
    │           ├── <timestamp>_0009_ElementosMultimediaContexto.Designer.cs       [NUEVO]
    │           └── ContextoMigracionMensajeriaSqlServerModelSnapshot.cs           [MODIFICAR]
    │
    ├── Aplicacion/
    │   ├── Aplicacion.csproj                                                      [MODIFICAR - Agregar ProjectReference a LineaComando/Comandos/Comandos.csproj]
    │   └── Contexto/
    │       ├── ResultadoComandoContexto.cs                                        [MODIFICAR - Único IResultadoComandoContexto? Datos]
    │       ├── MetadataEntradaContextoIA.cs                                       [MODIFICAR - Lista ElementosMultimedia cargados]
    │       ├── IRegistrarContextoIAAplicacion.cs                                  [MODIFICAR - Aceptar PlanProcesamientoResultadoComando?]
    │       ├── EjecucionComando/
    │       │   ├── IEstrategiaResultadoComando.cs                                 [NUEVO - Contrato Strategy (devuelve Resultado<PlanProcesamientoResultadoComando>)]
    │       │   ├── PlanProcesamientoResultadoComando.cs                           [NUEVO - ContenidoParaIA + ElementosMultimedia]
    │       │   ├── ElementoMultimediaContexto.cs                                  [NUEVO - Modelo limpio en aplicación]
    │       │   ├── EstrategiaResultadoTextoComando.cs                             [NUEVO - Strategy texto]
    │       │   ├── EstrategiaResultadoMultimediaComando.cs                        [NUEVO - Strategy multimedia única]
    │       │   └── EjecucionComandoContextoAplicacion.cs                          [MODIFICAR - Despacho por Strategy, sin if/else if]
    │       ├── Multimedia/
    │       │   ├── PresentacionResultadoComandoMultimedia.cs                      [MODIFICAR - Formateador directo desde DTO (sin JSON-sniffing)]
    │       │   └── ValidadorSalidasContexto.cs                                    [MODIFICAR - Indexar desde ElementosMultimedia (sin JSON-sniffing)]
    │       ├── RegistrarContextoIAAplicacion.cs                                   [MODIFICAR - Persistir tabla hija + eliminar RegistrarSalidasMultimediaAsync y deps sobrantes]
    │       ├── ContextoConversacionServicio.cs                                    [MODIFICAR - datosIntermedios limpio + integración umbral automático]
    │       ├── CalculadorUmbralVentanaContexto.cs                                 [NUEVO - Cálculo 80% / LimiteTokensCompactacion y estimación turno]
    │       ├── IntencionOpenRouter/
    │       │   ├── ConfiguracionModeloOpenRouter.cs                               [MODIFICAR - LimiteTokensCompactacion + validación]
    │       │   ├── OpenRouterModeloAdaptador.cs                                   [MODIFICAR - Rol="user" en compactación, quitar Compactar(), reforzar EsLimiteVentana]
    │       │   ├── OpenRouterCliente.cs                                           [MODIFICAR - Extraer mejor error de ventana (code/message/raw)]
    │       │   └── OpenRouterIntencionContextoServicio.cs                         [MODIFICAR - Quitar reasoning/reasoningDetails en CrearFragmentos + umbral 80%]
    │       └── IntencionOpenCode/
    │           ├── ConfiguracionIntencionOpenCode.cs                              [MODIFICAR - LimiteVentanaTokens? y LimiteTokensCompactacion?]
    │           ├── ICacheVentanaAgenteOpenCode.cs                                 [NUEVO - Caché Singleton del límite autodescubierto]
    │           ├── CacheVentanaAgenteOpenCode.cs                                  [NUEVO - Implementación ConcurrentDictionary + SemaphoreSlim]
    │           ├── IOpenCodeCliente.cs                                            [MODIFICAR - ObtenerAgentesAsync / ObtenerProveedoresAsync]
    │           ├── OpenCodeCliente.cs                                             [MODIFICAR - GET /agent y GET /provider]
    │           ├── OpenCodeAgenteAdaptador.cs                                     [MODIFICAR - Quitar limite_ventana manual y Compactar(), reforzar EsLimiteVentana]
    │           └── OpenCodeIntencionContextoServicio.cs                           [MODIFICAR - Quitar reasoning/reasoningDetails + autodescubrimiento 80% cacheado]
    │
    ├── Builder/
    │   ├── MensajeriaBuilder.cs                                                   [MODIFICAR - Registrar IEstrategiaResultadoComando vía TryAddEnumerable]
    │   ├── ContextoMensajeriaBuilder.cs                                           [MODIFICAR - Validar límites OpenCode y registrar ICacheVentanaAgenteOpenCode Singleton]
    │   ├── OpenRouterMensajeriaBuilder.cs                                         [MODIFICAR - Validar LimiteTokensCompactacion]
    │   ├── Multimedia/
    │   │   └── ProcesadorResultadoMultimediaComando.cs                            [MODIFICAR - Soportar ResultadoTextoComando + ResultadoMultimediaComando; quitar ClaseRespuesta]
    │   └── Contexto/
    │       └── EjecutorComandos/LineaComando/
    │           └── EjecutorComandoLineaComandoServicio.cs                         [MODIFICAR - Exigir IResultadoComandoContexto (o string→Texto), simetría null]
    │
    └── Test/
        ├── AplicacionTest/
        │   ├── EjecucionComandoContextoAplicacionTest.cs                          [MODIFICAR - Estrategias, proveedor predeterminado, eliminar casos Forma 2]
        │   ├── RegistrarContextoIAAplicacionTest.cs                               [MODIFICAR - Persistencia en per_elementos_multimedia_contexto]
        │   ├── ContextoConversacionServicioTest.cs                                [MODIFICAR - datosIntermedios limpio + auto-compactación 80%]
        │   ├── ContextoConversacionServicioMultimediaBaseDatosTest.cs             [MODIFICAR - Integración BD tabla hija sin claves en contenido]
        │   ├── Multimedia/
        │   │   ├── PresentacionMultimediaTest.cs                                  [MODIFICAR - Formateo directo + lista vacía, sin RespuestaMultimediaComando]
        │   │   └── ValidadorSalidasContextoTest.cs                                [MODIFICAR - Resolución desde ElementosMultimedia sin sniffing]
        │   ├── IntencionOpenCodeTest.cs                                           [MODIFICAR - Rechazo limite_ventana manual, sin reasoning, /agent+/provider 80%]
        │   └── IntencionOpenRouterMiniMaxTest.cs                                  [MODIFICAR - Rol="user", sin reasoning, umbral 80% y LimiteTokensCompactacion]
        ├── BuilderTest/
        │   ├── EjecutorComandoLineaComandoServicioTest.cs                         [MODIFICAR - Contrato IResultadoComandoContexto, sin forma2, simetría Salida==null]
        │   ├── IntegracionMediosInfobipTest.cs                                    [MODIFICAR - Migrar/eliminar escenario catalogo_forma2 al flujo unificado]
        │   ├── MensajeriaBuilderTest.cs                                           [MODIFICAR - Registro estrategias + validación LimiteTokensCompactacion]
        │   └── Multimedia/
        │       └── ProcesadorResultadoMultimediaComandoTest.cs                    [MODIFICAR - Serialización unificada, rechazo de clase "respuesta"]
        └── DatosTest/
            ├── ModeloEntityFrameworkTest.cs                                       [MODIFICAR - Verificar entidad, FK, UK y longitudes 2^n de tabla hija]
            └── Migraciones/
                └── ContextosMigracionModeloTest.cs                                [VERIFICAR - Sincronía snapshot 0009 PG y SQL Server]
```

---

## 3. Pilares Técnicos

### 3.1 Pilar 1 — Interfaz Única + Patrón Strategy + Consolidación Multimedia (Sin Envío Directo)
- **Contrato único en `PER.Mensajeria.Core`:**
  - `IResultadoComandoContexto` (interfaz marcador vacía).
  - `ResultadoTextoComando(string Texto) : IResultadoComandoContexto`.
  - `ResultadoMultimediaComando : IResultadoComandoContexto` como **única** estructura multimedia, basada en la unidad `ElementoMultimedia`, con fábricas expresivas para **una unidad** (`DesdeElemento(...)`) o **una lista** (`DesdeElementos(...)`) y constructor sin parámetros para JSON.
  - Se eliminan `RespuestaMultimediaComando` y `MensajeMultimediaComando` (suprimiendo de raíz la duplicidad de conceptos y los bugs de validación/conteo exclusivos de Forma 2).
- **Despacho por Strategy (`IEstrategiaResultadoComando`):**
  - `ResultadoComandoContexto` expone un único `IResultadoComandoContexto? Datos`, eliminando por construcción cualquier solapamiento de propiedades.
  - `PER.Mensajeria/Aplicacion/Aplicacion.csproj` referencia el proyecto hoja `LineaComando/Comandos/Comandos.csproj` (sin dependencia circular) para reutilizar `Resultado<PlanProcesamientoResultadoComando>` en lugar de duplicar un envoltorio éxito/fallo propio.
  - `PlanProcesamientoResultadoComando` contiene únicamente `ContenidoParaIA` y `ElementosMultimedia` (sin `SalidasInmediatas`).
  - Se registran 2 estrategias base vía `TryAddEnumerable` en `MensajeriaBuilder`:
    1. `EstrategiaResultadoTextoComando` (`ResultadoTextoComando`) → `ContenidoParaIA = Texto`, `ElementosMultimedia = []`.
    2. `EstrategiaResultadoMultimediaComando` (`ResultadoMultimediaComando`) → valida `Validar()`, comprueba `MaximoElementosPorResultado`, resuelve `Referencia.Proveedor` contra `IRegistroProveedoresUrlMultimedia` (eliminando el bug de `Proveedor: null`), formatea `ContenidoParaIA` sin JSON-sniffing (con texto limpio `"Sin elementos multimedia disponibles."` si la lista viene vacía y sin texto) y puebla `ElementosMultimedia`.
  - `EjecutorComandoLineaComandoServicio` acepta `string` (adaptado a `ResultadoTextoComando`) o cualquier `IResultadoComandoContexto`, y trata `Salida == null` como fallo de forma simétrica en memoria y en recuperación durable.

### 3.2 Pilar 2 — Tabla Hija Normalizada `per_elementos_multimedia_contexto` (Migración `0009`)
- Esquema relacional en PostgreSQL y SQL Server con longitudes en potencia de $2^n$ (`identificador(128)`, `tipo_mensaje(32)`, `mime(128)`, `extension(32)`, `proveedor(64)`, `clave(1024)`, `nombre_archivo(512)`, `pie(1024)`), `FK DeleteBehavior.Restrict` hacia `per_metadata_entradas_contexto_ia`, índice único `(id_metadata_entrada_contexto_ia, identificador)` e índice `(id_metadata_entrada_contexto_ia, orden)`.
- `RegistrarContextoIAAplicacion` queda drásticamente simplificado: vuelve a depender solo de `IUnitOfWorkFactory` (se eliminan `RegistrarSalidasMultimediaAsync`, `PublicarSalidas`, `IColaEventosMensajeriaSalidaServicio` e `IRegistroProveedoresUrlMultimedia`), persiste `Contenido = plan.ContenidoParaIA` limpio y guarda las filas en `per_elementos_multimedia_contexto` en la misma transacción.
- `ValidadorSalidasContexto` indexa directamente desde `MetadataEntradaContextoIA.ElementosMultimedia` (cero JSON-sniffing en texto libre).
- `ContextoConversacionServicio` almacena en `datosIntermedios` el texto limpio `MetadataEntradaResultado.Contenido`, alineando ejecución en vivo y rehidratación.
- `ConfiguracionMultimediaComando.MaximoMediosPorRespuesta` permanece vigente para `ValidadorSalidasContexto` (tope de medios que la IA puede emitir en una respuesta).

### 3.3 Pilar 3 — Roles en OpenRouter y Compactación sin Razonamiento
- `OpenRouterModeloAdaptador` envía `COMPACTACION_CONTEXTO_INICIAL` con **`Rol = "user"`** y aviso explícito de resumen histórico no autoritativo; solo `CrearPromptSistema()` usa `Rol = "system"`.
- `OpenRouterIntencionContextoServicio` y `OpenCodeIntencionContextoServicio` excluyen `reasoning` y `reasoningDetails` de `CrearFragmentos`.

### 3.4 Pilar 4 — Eliminación de `limite_ventana` Manual y Compactación Automática (Builder / 80%)
- En `OpenCodeAgenteAdaptador`, se elimina `{"accion":"limite_ventana"}` del prompt de sistema y del parser (cae en `Error`).
- `LimiteTokensCompactacion` configurable en `ConfiguracionModeloOpenRouter` y `ConfiguracionIntencionOpenCode` (junto con `LimiteVentanaTokens?` en OpenCode), validado en el builder (`> 0` y `<= LimiteVentanaTokens`).
- Si no se configura `LimiteTokensCompactacion`, se compacta automáticamente al **80%** de la ventana: en OpenRouter desde `LimiteVentanaTokens`; en OpenCode desde `LimiteVentanaTokens` o autodescubrimiento cacheado Singleton (`ICacheVentanaAgenteOpenCode` vía `GET /agent` + `GET /provider`), manteniendo `RechazoProveedor` reforzado en ambos proveedores como red de seguridad.

---

## 4. Plan de Pruebas — 1 Diagrama SVG por Test

Cada diagrama detalla exactamente **qué se prueba**, **qué datos de prueba se crean (Arrange)**, **qué flujo se ejecuta (Act)**, **cuándo el test es correcto (PASA)** y **cuándo no es correcto (FALLA)**:

| # | Test | Diagrama SVG |
|---|---|---|
| 01 | Fábricas estáticas `Exito`/`Fallo` en `Resultado` y `Resultado<T>` | [01_test_resultado_exito_fallo_comandos.svg](file:///home/mariogentoo/Documentos/Repos/github.com/Mario551/PER/intents/141226_1027O_Fuga_de_claves_internas_de_almacenamiento_Prompt_Injection/test/01_test_resultado_exito_fallo_comandos.svg) |
| 02 | Consolidación multimedia: 1 unidad (`DesdeElemento`) o lista (`DesdeElementos`) | [02_test_resultado_multimedia_unidad_y_lista.svg](file:///home/mariogentoo/Documentos/Repos/github.com/Mario551/PER/intents/141226_1027O_Fuga_de_claves_internas_de_almacenamiento_Prompt_Injection/test/02_test_resultado_multimedia_unidad_y_lista.svg) |
| 03 | `EstrategiaResultadoMultimediaComando`: proveedor predeterminado, vista limpia y lista vacía | [03_test_estrategia_multimedia_proveedor_y_contenido_limpio.svg](file:///home/mariogentoo/Documentos/Repos/github.com/Mario551/PER/intents/141226_1027O_Fuga_de_claves_internas_de_almacenamiento_Prompt_Injection/test/03_test_estrategia_multimedia_proveedor_y_contenido_limpio.svg) |
| 04 | Simetría `Salida == null`, rechazo de tipos no soportados y clase `"respuesta"` obsoleta | [04_test_ejecutor_salida_null_y_tipo_no_soportado.svg](file:///home/mariogentoo/Documentos/Repos/github.com/Mario551/PER/intents/141226_1027O_Fuga_de_claves_internas_de_almacenamiento_Prompt_Injection/test/04_test_ejecutor_salida_null_y_tipo_no_soportado.svg) |
| 05 | Persistencia separada en `per_elementos_multimedia_contexto` (`0009`) y `datosIntermedios` limpio | [05_test_persistencia_tabla_hija_elementos_multimedia.svg](file:///home/mariogentoo/Documentos/Repos/github.com/Mario551/PER/intents/141226_1027O_Fuga_de_claves_internas_de_almacenamiento_Prompt_Injection/test/05_test_persistencia_tabla_hija_elementos_multimedia.svg) |
| 06 | `ValidadorSalidasContexto`: un comando de texto con JSON `"elementos"` falso no puede autorizar envío de archivos | [06_test_validador_salidas_sin_json_sniffing.svg](file:///home/mariogentoo/Documentos/Repos/github.com/Mario551/PER/intents/141226_1027O_Fuga_de_claves_internas_de_almacenamiento_Prompt_Injection/test/06_test_validador_salidas_sin_json_sniffing.svg) |
| 07 | Compactación en OpenRouter y OpenCode sin claves internas ni `reasoning`/`reasoningDetails` | [07_test_compactacion_sin_claves_ni_reasoning.svg](file:///home/mariogentoo/Documentos/Repos/github.com/Mario551/PER/intents/141226_1027O_Fuga_de_claves_internas_de_almacenamiento_Prompt_Injection/test/07_test_compactacion_sin_claves_ni_reasoning.svg) |
| 08 | OpenRouter: `COMPACTACION_CONTEXTO_INICIAL` enviado con `Rol = "user"` y un solo `system` | [08_test_openrouter_rol_user_en_compactacion.svg](file:///home/mariogentoo/Documentos/Repos/github.com/Mario551/PER/intents/141226_1027O_Fuga_de_claves_internas_de_almacenamiento_Prompt_Injection/test/08_test_openrouter_rol_user_en_compactacion.svg) |
| 09 | OpenCode: eliminación de `{"accion":"limite_ventana"}` del prompt y del parser | [09_test_opencode_rechaza_limite_ventana_manual.svg](file:///home/mariogentoo/Documentos/Repos/github.com/Mario551/PER/intents/141226_1027O_Fuga_de_claves_internas_de_almacenamiento_Prompt_Injection/test/09_test_opencode_rechaza_limite_ventana_manual.svg) |
| 10 | Auto-compactación al 80% / `LimiteTokensCompactacion` y validación de límites en builder | [10_test_autocompactacion_umbral_80_y_builder.svg](file:///home/mariogentoo/Documentos/Repos/github.com/Mario551/PER/intents/141226_1027O_Fuga_de_claves_internas_de_almacenamiento_Prompt_Injection/test/10_test_autocompactacion_umbral_80_y_builder.svg) |
| 11 | OpenCode: autodescubrimiento (`GET /agent` + `GET /provider`) al 80% con caché Singleton | [11_test_opencode_autodescubrimiento_cache_singleton.svg](file:///home/mariogentoo/Documentos/Repos/github.com/Mario551/PER/intents/141226_1027O_Fuga_de_claves_internas_de_almacenamiento_Prompt_Injection/test/11_test_opencode_autodescubrimiento_cache_singleton.svg) |

**Tests existentes modificados (incluyen comparativa Antes vs. Después en cada SVG):**
- [12_mod_ejecucion_comando_contexto_aplicacion_test.svg](file:///home/mariogentoo/Documentos/Repos/github.com/Mario551/PER/intents/141226_1027O_Fuga_de_claves_internas_de_almacenamiento_Prompt_Injection/test/12_mod_ejecucion_comando_contexto_aplicacion_test.svg) · [13_mod_presentacion_multimedia_test.svg](file:///home/mariogentoo/Documentos/Repos/github.com/Mario551/PER/intents/141226_1027O_Fuga_de_claves_internas_de_almacenamiento_Prompt_Injection/test/13_mod_presentacion_multimedia_test.svg) · [14_mod_validador_salidas_contexto_test.svg](file:///home/mariogentoo/Documentos/Repos/github.com/Mario551/PER/intents/141226_1027O_Fuga_de_claves_internas_de_almacenamiento_Prompt_Injection/test/14_mod_validador_salidas_contexto_test.svg)
- [15_mod_contexto_conversacion_multimedia_bd_test.svg](file:///home/mariogentoo/Documentos/Repos/github.com/Mario551/PER/intents/141226_1027O_Fuga_de_claves_internas_de_almacenamiento_Prompt_Injection/test/15_mod_contexto_conversacion_multimedia_bd_test.svg) · [16_mod_ejecutor_comando_lineacomando_test.svg](file:///home/mariogentoo/Documentos/Repos/github.com/Mario551/PER/intents/141226_1027O_Fuga_de_claves_internas_de_almacenamiento_Prompt_Injection/test/16_mod_ejecutor_comando_lineacomando_test.svg) · [17_mod_procesador_resultado_multimedia_test.svg](file:///home/mariogentoo/Documentos/Repos/github.com/Mario551/PER/intents/141226_1027O_Fuga_de_claves_internas_de_almacenamiento_Prompt_Injection/test/17_mod_procesador_resultado_multimedia_test.svg)
- [18_mod_integracion_medios_infobip_test.svg](file:///home/mariogentoo/Documentos/Repos/github.com/Mario551/PER/intents/141226_1027O_Fuga_de_claves_internas_de_almacenamiento_Prompt_Injection/test/18_mod_integracion_medios_infobip_test.svg) · [19_mod_contexto_conversacion_servicio_test.svg](file:///home/mariogentoo/Documentos/Repos/github.com/Mario551/PER/intents/141226_1027O_Fuga_de_claves_internas_de_almacenamiento_Prompt_Injection/test/19_mod_contexto_conversacion_servicio_test.svg) · [20_mod_registrar_contexto_ia_aplicacion_test.svg](file:///home/mariogentoo/Documentos/Repos/github.com/Mario551/PER/intents/141226_1027O_Fuga_de_claves_internas_de_almacenamiento_Prompt_Injection/test/20_mod_registrar_contexto_ia_aplicacion_test.svg)

---

## 5. Criterios de Aceptación

- No existen `RespuestaMultimediaComando`, `MensajeMultimediaComando` ni rutas de envío directo desde comandos; `ResultadoMultimediaComando` (1 unidad `ElementoMultimedia` o lista) es la única estructura multimedia bajo `IResultadoComandoContexto`.
- `per_metadata_entradas_contexto_ia.contenido` jamás almacena `Referencia.Proveedor` ni `Referencia.Clave`; toda referencia multimedia vive en `per_elementos_multimedia_contexto` (PG y SQL Server) y `ValidadorSalidasContexto` la lee sin JSON-sniffing.
- Ningún fragmento de compactación (OpenRouter ni OpenCode) contiene `Referencia.Clave`, `Referencia.Proveedor`, `reasoning` ni `reasoningDetails`.
- En OpenRouter, `COMPACTACION_CONTEXTO_INICIAL` se envía con `Rol = "user"` y el único mensaje `Rol = "system"` es el prompt base del sistema.
- En OpenCode, `{"accion":"limite_ventana"}` ya no existe en el prompt ni es aceptada por el parser.
- La compactación automática se dispara desde C# al superar `LimiteTokensCompactacion` (si se configuró en el builder) o el **80%** de la ventana del modelo/agente (incluyendo autodescubrimiento cacheado Singleton vía `GET /agent` + `GET /provider` en OpenCode), manteniendo `RechazoProveedor` reforzado como respaldo.
- `LineaComando.Cola` y `LineaComando.Builder` permanecen sin cambios y sin referencia a `PER.Mensajeria`; `LineaComando/Comandos/Tipos/Resultado/Resultado.cs` conserva 100% de compatibilidad con sus constructores previos y agrega fábricas estáticas `Exito`/`Fallo`.
