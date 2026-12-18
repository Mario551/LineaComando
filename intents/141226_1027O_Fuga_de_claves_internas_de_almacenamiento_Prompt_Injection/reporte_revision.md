# Reporte de Revisión de Ingeniería — Plan S4

**Rama:** `fix/141226_1027O_Fuga_de_claves_internas_de_almacenamiento_Prompt_Injection` *(no mergeada a `main`)*  
**Rango de commits:** `ba0f9e050f94a2c4007010ba82e9831ed43da2b0..6cf1ad144997eb2ea29ab6120e297415cba57fa5`  
**Fecha:** 2026-12-16  
**Referencias:** [plan.md](file:///home/mariogentoo/Documentos/Repos/github.com/Mario551/PER/intents/141226_1027O_Fuga_de_claves_internas_de_almacenamiento_Prompt_Injection/plan.md) · [spec.md](file:///home/mariogentoo/Documentos/Repos/github.com/Mario551/PER/intents/141226_1027O_Fuga_de_claves_internas_de_almacenamiento_Prompt_Injection/spec.md) · [trazabilidad.md](file:///home/mariogentoo/Documentos/Repos/github.com/Mario551/PER/.agents/tareas/trazabilidad.md) · [tareas.jsonl](file:///home/mariogentoo/Documentos/Repos/github.com/Mario551/PER/.agents/tareas/tareas.jsonl)

---

## 1. Mapa Mental: Qué Problemas Resuelve S4 y Cómo Encaja Cada Pieza

Antes de revisar archivos concretos, este cambio ataca **dos flujos críticos de `PER.Mensajeria`** donde antes había fugas de referencias internas de almacenamiento, riesgos de *prompt injection* y gestión reactiva/insegura del límite de ventana de contexto.

### Flujo A — Tubería de Comandos y Separación de Audiencias Multimedia

Cuando el LLM decide invocar un comando de negocio (p. ej. consultar un catálogo con fotos), su resultado tiene **dos audiencias incompatibles**:
- **La IA** solo debe leer una vista humana limpia (`[SKU-1] imagen (jpg) · Camisa roja`) para elegir qué enviar. **Nunca** debe ver claves internas de bucket/S3 (`tenants/99/camisa.jpg`), nombres de proveedor ni JSON crudo.
- **El sistema de envío saliente** sí necesita esas referencias privadas (`Proveedor`, `Clave`, `Mime`, `VigenteHasta`) para resolver el archivo cuando la IA pide enviarlo por su `Identificador`.

**Antes:** todo se serializaba junto en un único string JSON dentro de `per_metadata_entradas_contexto_ia.contenido`. Eso provocaba tres fallos: (1) las claves internas viajaban en `datosIntermedios`, en compactaciones y en el historial; (2) existían dos contratos paralelos (`Forma 1` y `Forma 2`); y (3) `ValidadorSalidasContexto` hacía *JSON-sniffing* sobre texto libre, lo que permitía que un comando de texto falsificara un catálogo multimedia.

**Después (tubería actual):**
```text
[1. Comando del host]
   Devuelve string, ResultadoTextoComando o ResultadoMultimediaComando
        │
        ▼
[2. ProcesadorResultadoMultimediaComando + EjecutorComandoLineaComandoServicio]  (Builder / adaptador LineaComando)
   Serializa/deserializa en cola durable sin acoplar LineaComando.Cola a PER.Mensajeria.
   Envuelve el resultado en Resultado<IResultadoComandoContexto> (o fallo simétrico si Salida == null / tipo inválido).
        │
        ▼
[3. EjecucionComandoContextoAplicacion]  (Aplicacion)
   Despacha por diccionario de IEstrategiaResultadoComando según el tipo concreto de Resultado.Res.
        │
        ├──▶ EstrategiaResultadoTextoComando      ──▶ Plan { ContenidoParaIA = texto, ElementosMultimedia = [] }
        └──▶ EstrategiaResultadoMultimediaComando ──▶ Valida reglas, longitudes BD, unicidad y proveedor;
                                                      formatea texto limpio con PresentacionResultadoComandoMultimedia;
                                                      separa referencias privadas en ElementosMultimedia.
        │
        ▼
[4. RegistrarContextoIAAplicacion]  (Aplicacion + Datos / Migración 0009)
   En una única transacción atómica:
   ├── per_metadata_entradas_contexto_ia.contenido  ◀── SOLO ContenidoParaIA (texto limpio)
   └── per_elementos_multimedia_contexto            ◀── Tabla hija normalizada con Proveedor, Clave, Mime, VigenteHasta (UTC)
        │
        ▼
[5. ContextoConversacionServicio]
   Guarda en datosIntermedios SOLO el Contenido limpio ya persistido.
   En los turnos siguientes, la IA lee solo texto limpio y pide enviar "SKU-1".
        │
        ▼
[6. ValidadorSalidasContexto]
   NO parsea JSON desde texto libre. Busca "SKU-1" exclusivamente en MetadataEntradaContextoIA.ElementosMultimedia
   (hidratado desde la tabla hija) y arma el archivo saliente real respetando vigencia UTC y tope de medios.
```

### Flujo B — Seguridad LLM, Compactación Preventiva al 80% y Renovación de Línea

Cuando una conversación crece a lo largo de varios turnos, la ventana de contexto del modelo se acerca a su límite y el sistema debe **compactar turnos anteriores** en un resumen (`CompactacionContextoInicial`) y **renovar la línea de conversación** (`L1 → L2`) preservando el turno actual en curso.

**Antes:**
1. OpenRouter inyectaba `COMPACTACION_CONTEXTO_INICIAL` con `Rol = "system"` (dando autoridad de sistema a texto derivado de mensajes del usuario → *prompt injection* persistente).
2. Los compactadores de OpenRouter y OpenCode serializaban `reasoning` y `reasoningDetails` internos del modelo dentro del resumen.
3. OpenCode ofrecía al modelo una acción manual `{"accion":"limite_ventana"}` en el prompt (un atacante podía inducir al modelo a compactar/reiniciar contexto a voluntad).
4. La detección de límite de ventana era puramente reactiva (esperar fallo del proveedor), frágil ante variantes de error y sin autodescubrimiento de ventana en OpenCode.

**Después (flujo actual):**
```text
[ProcesadorConversacionServicio]  (Servicio / Orquestador)
   Procesa el lote de la conversación; si recibe RenovarLinea, renueva y reintenta (máx. 3 renovaciones consecutivas).
   Si alcanza el tope de 3, marca el lote en estado terminal "error" vía IOrquestarMensajeContextoAplicacion.MarcarErroresLoteAsync.
        │
        ▼
[OrquestarMensajeContextoAplicacion] ──▶ [ContextoConversacionServicio]
        │
        ▼
[OpenRouterIntencionContextoServicio / OpenCodeIntencionContextoServicio.DecidirAsync]
   Paso 1 (Preventivo, 0 llamadas HTTP al LLM):
     - Resuelve umbral: OpenRouter (LimiteTokensCompactacion o 80% de LimiteVentanaTokens);
       OpenCode (LimiteTokensCompactacion > 80% LimiteVentanaTokens > autodescubrimiento GET /agent + /provider en CacheVentanaAgenteOpenCode Singleton).
     - CalculadorUmbralVentanaContexto evalúa si hay turnos previos reales de la línea actual y si
       (última medición válida en la línea actual + chars nuevos / 4) >= umbral.
     - Si supera → retorna LimiteVentanaAlcanzado (Estimado) sin gastar llamada al LLM.
   Paso 2 (Llamada al LLM):
     - OpenRouter envía COMPACTACION_CONTEXTO_INICIAL con Rol = "user" y aviso no autoritativo (único "system").
     - OpenCode NO ofrece ni acepta {"accion":"limite_ventana"}.
     - Si el proveedor rechaza por contexto lleno → EsLimiteVentana detecta variantes reales sin falsos positivos → RechazoProveedor.
   Paso 3 (Compactación, si hubo LimiteVentanaAlcanzado):
     - ContextoConversacionServicio exige entradasCompactables.Count > 0 (nunca re-compacta en vacío).
     - CrearFragmentos (OpenRouter y OpenCode) excluye reasoning y reasoningDetails, y solo lee Contenido ya limpio.
```

---

## 2. Guía Pieza por Pieza (Responsabilidad, Problema Anterior y Cambio)

### Fase 1 — Contratos Base y Resultado Compartido (`eb1c8b8`, `d44f2f4`)

1. **[Resultado.cs](file:///home/mariogentoo/Documentos/Repos/github.com/Mario551/PER/LineaComando/Comandos/Tipos/Resultado/Resultado.cs)** *(Proyecto hoja `LineaComando/Comandos`)*
   - **Responsabilidad en el proceso:** Tipo genérico `Resultado<T>` / `Resultado` que transporta éxito (`Ok = true`, `Res`) o fallo tipado (`Ok = false`, `Error { Mensaje, Codigo }`) sin usar excepciones para control de flujo.
   - **Problema anterior:** Solo tenía constructores posicionales sin fábricas expresivas `Exito`/`Fallo`, y `PER.Mensajeria` había creado wrappers propios duplicados (`ResultadoComandoContexto`).
   - **Qué cambió:** Se añadieron fábricas estáticas `Exito(...)`, `Fallo(string, int?)` y `Fallo(Error)` más el constructor de 3 parámetros `(bool, T?, Error?)`, manteniendo compatibilidad con código previo. *(Ver nota de tus ediciones locales al final).*

2. **[IResultadoComandoContexto.cs](file:///home/mariogentoo/Documentos/Repos/github.com/Mario551/PER/PER.Mensajeria/Core/Comandos/IResultadoComandoContexto.cs)** y **[ResultadoTextoComando.cs](file:///home/mariogentoo/Documentos/Repos/github.com/Mario551/PER/PER.Mensajeria/Core/Comandos/ResultadoTextoComando.cs)** *(Proyecto `PER.Mensajeria.Core`)*
   - **Responsabilidad en el proceso:** Son la frontera contractual única que deben implementar todos los resultados que un comando de negocio entrega a `PER.Mensajeria`. Permite que `EjecucionComandoContextoAplicacion` despache por tipo concreto sin conocer tipos ad-hoc ni hacer `if/else if` rígidos.
   - **Qué cambió:** Se creó la interfaz marcadora `IResultadoComandoContexto` y `ResultadoTextoComando` como contenedor tipado para resultados de texto plano.

3. **[ResultadoMultimediaComando.cs](file:///home/mariogentoo/Documentos/Repos/github.com/Mario551/PER/PER.Mensajeria/Core/Multimedia/ResultadoMultimediaComando.cs)** *(Proyecto `PER.Mensajeria.Core`)*
   - **Responsabilidad en el proceso:** Contrato público que usan los comandos del host para devolver 1 o varios elementos multimedia con texto descriptivo opcional y fecha de vigencia (`VigenteHasta`).
   - **Qué cambió:** Ahora implementa `IResultadoComandoContexto`, añade fábricas ergonómicas `DesdeElemento(...)` (para 1 unidad) y `DesdeElementos(...)` (para lista), y `Validar()` verifica nulos e identificadores duplicados.

---

### Fase 2 — Persistencia Normalizada y Migración `0009` (`aaf1f97`)

4. **[DAOElementoMultimediaContexto.cs](file:///home/mariogentoo/Documentos/Repos/github.com/Mario551/PER/PER.Mensajeria/Entidad/DAO/DAOElementoMultimediaContexto.cs)** y **[ElementoMultimediaContextoConfiguracion.cs](file:///home/mariogentoo/Documentos/Repos/github.com/Mario551/PER/PER.Mensajeria/Datos/Configuracion/ElementoMultimediaContextoConfiguracion.cs)**
   - **Responsabilidad en el proceso:** Tabla hija normalizada `per_elementos_multimedia_contexto` vinculada a `per_metadata_entradas_contexto_ia`. Es la **única fuente de verdad** de las referencias privadas de almacenamiento (`Proveedor`, `Clave`, `Mime`, `Extension`, `NombreArchivo`, `TamanoBytes`, `Pie`, `VigenteHasta`).
   - **Decisiones clave para revisar:**
     - Longitudes en potencias de 2: `Identificador(128)`, `TipoMensaje(32)`, `Mime(128)`, `Extension(32)`, `Proveedor(64)`, `Clave(1024)`, `NombreArchivo(512)`, `Pie(1024)`.
     - FK con `DeleteBehavior.Restrict` para evitar borrados en cascada silenciosos.
     - Índice único `per_uk_elementos_multimedia_contexto_entrada_identificador` en `(id_metadata_entrada_contexto_ia, identificador)` e índice de ordenamiento `per_ix_elementos_multimedia_contexto_entrada_orden` en `(id_metadata_entrada_contexto_ia, orden)`.

5. **Repositorio, `UnitOfWork` y Migraciones `0009_ElementosMultimediaContexto`**
   - **Piezas:** [IElementoMultimediaContextoRepositorio.cs](file:///home/mariogentoo/Documentos/Repos/github.com/Mario551/PER/PER.Mensajeria/Datos/Repositorio/IElementoMultimediaContextoRepositorio.cs), [ElementoMultimediaContextoRepositorio.cs](file:///home/mariogentoo/Documentos/Repos/github.com/Mario551/PER/PER.Mensajeria/Datos/Repositorio/ElementoMultimediaContextoRepositorio.cs), [MensajeriaContextoDB.cs](file:///home/mariogentoo/Documentos/Repos/github.com/Mario551/PER/PER.Mensajeria/Datos/Contexto/MensajeriaContextoDB.cs), [UnitOfWork.cs](file:///home/mariogentoo/Documentos/Repos/github.com/Mario551/PER/PER.Mensajeria/Datos/UnitOfWork/UnitOfWork.cs), migración [PostgreSQL](file:///home/mariogentoo/Documentos/Repos/github.com/Mario551/PER/PER.Mensajeria/Datos/Migraciones/PostgreSql/20261215020106_0009_ElementosMultimediaContexto.cs) y migración [SQL Server](file:///home/mariogentoo/Documentos/Repos/github.com/Mario551/PER/PER.Mensajeria/Datos/Migraciones/SqlServer/20261215020115_0009_ElementosMultimediaContexto.cs).
   - **Responsabilidad:** Exponer la tabla hija dentro del mismo `UnitOfWork` transaccional que persiste las entradas de contexto. Ninguna migración lleva `schema:` hardcodeado ni `EnsureSchema`, respetando la convención multi-esquema del proyecto.

---

### Fase 3 — Patrón Strategy, Persistencia Limpia y Validador sin JSON-Sniffing (`616d75a` + remediación `adcfa5b` + refactor `6cf1ad1`)

6. **Contrato Strategy y Estrategias concretas**
   - **Piezas:** [IEstrategiaResultadoComando.cs](file:///home/mariogentoo/Documentos/Repos/github.com/Mario551/PER/PER.Mensajeria/Aplicacion/Contexto/EjecucionComando/IEstrategiaResultadoComando.cs), [PlanProcesamientoResultadoComando.cs](file:///home/mariogentoo/Documentos/Repos/github.com/Mario551/PER/PER.Mensajeria/Aplicacion/Contexto/EjecucionComando/PlanProcesamientoResultadoComando.cs), [ElementoMultimediaContexto.cs](file:///home/mariogentoo/Documentos/Repos/github.com/Mario551/PER/PER.Mensajeria/Aplicacion/Contexto/EjecucionComando/ElementoMultimediaContexto.cs), [EstrategiaResultadoTextoComando.cs](file:///home/mariogentoo/Documentos/Repos/github.com/Mario551/PER/PER.Mensajeria/Aplicacion/Contexto/EjecucionComando/EstrategiaResultadoTextoComando.cs), [EstrategiaResultadoMultimediaComando.cs](file:///home/mariogentoo/Documentos/Repos/github.com/Mario551/PER/PER.Mensajeria/Aplicacion/Contexto/EjecucionComando/EstrategiaResultadoMultimediaComando.cs).
   - **Responsabilidad en el proceso:** Son la **frontera de sanitización y validación** antes de tocar la base de datos. Cada estrategia sabe procesar un `Type` concreto de `IResultadoComandoContexto` y devolver `Resultado<PlanProcesamientoResultadoComando>` ya partido en dos: `ContenidoParaIA` (limpio) y `ElementosMultimedia` (privado para BD).
   - **Qué hace `EstrategiaResultadoMultimediaComando`:**
     1. Llama `multimedia.Validar()` y verifica el tope `MaximoElementosPorResultado`.
     2. Verifica unicidad de `Identificador` normalizado (`Trim()` + `OrdinalIgnoreCase`) para que PostgreSQL y SQL Server se comporten igual.
     3. Verifica longitudes máximas de todas las columnas de BD antes de intentar insertar.
     4. Resuelve `Referencia.Proveedor == null → registroProveedores.Predeterminado` y verifica que el proveedor esté registrado.
     5. **Nunca incluye `Referencia.Clave` en ningún mensaje de error** (ya que el mensaje de error termina persistido como contenido visible por la IA).
     6. Construye `ContenidoParaIA` llamando directamente a `PresentacionResultadoComandoMultimedia.Formatear(multimedia)`.

7. **[EjecucionComandoContextoAplicacion.cs](file:///home/mariogentoo/Documentos/Repos/github.com/Mario551/PER/PER.Mensajeria/Aplicacion/Contexto/EjecucionComando/EjecucionComandoContextoAplicacion.cs)**
   - **Responsabilidad en el proceso:** Coordina el ciclo de vida durable de una ejecución de comando (encolar, reanudar tras reinicio, esperar resultado, procesarlo con su estrategia y persistir la entrada resultado).
   - **Qué cambió:** Eliminó toda ramificación por Forma 1 / Forma 2; ahora despacha `resultado.Res.GetType()` contra un diccionario de `IEstrategiaResultadoComando` validado en el constructor. Además (Tarea 21) reemplazó el wrapper redundante `ResultadoComandoContexto` por `Resultado<IResultadoComandoContexto>`.

8. **[PresentacionResultadoComandoMultimedia.cs](file:///home/mariogentoo/Documentos/Repos/github.com/Mario551/PER/PER.Mensajeria/Aplicacion/Contexto/Multimedia/PresentacionResultadoComandoMultimedia.cs)**
   - **Responsabilidad en el proceso:** Renderizar el resumen legible para la IA a partir de un `ResultadoMultimediaComando` (identificador, tipo, extensión, descripción y pie, sin `Proveedor` ni `Clave`).
   - **Qué cambió:** Se eliminó `Compactar(string?)` (que intentaba parsear JSON arbitrario) y se dejó `Formatear(ResultadoMultimediaComando)` directo desde el DTO; cuando la lista de elementos está vacía y no hay texto, devuelve `"Sin elementos multimedia disponibles."` en vez de JSON crudo.

9. **[RegistrarContextoIAAplicacion.cs](file:///home/mariogentoo/Documentos/Repos/github.com/Mario551/PER/PER.Mensajeria/Aplicacion/Contexto/RegistrarContextoIAAplicacion.cs)**
   - **Responsabilidad en el proceso:** Capa de persistencia del historial de conversación IA (`per_metadata_entradas_contexto_ia`, ejecuciones de comando y ahora tabla hija `per_elementos_multimedia_contexto`).
   - **Qué cambió:**
     - Se eliminó `RegistrarSalidasMultimediaAsync` (propio de la extinta Forma 2) y dependencias innecesarias (ahora solo necesita `IUnitOfWorkFactory`).
     - En `RegistrarMetadataResultadoComandoAsync`, dentro de la **misma transacción**: valida que la ejecución esté activa y sin resultado previo, guarda el `Contenido` limpio, inserta las filas en `per_elementos_multimedia_contexto` (convirtiendo `VigenteHasta` a UTC con `DateTimeKind.Unspecified` para compatibilidad con `timestamp without time zone` de Npgsql) y cierra la ejecución.
     - Al leer entradas (`ObtenerMetadataEntradasAsync`), carga e hidrata `MetadataEntradaContextoIA.ElementosMultimedia` reconstruyendo `VigenteHasta` explícitamente en UTC (`DateTimeKind.Utc`).

10. **[ValidadorSalidasContexto.cs](file:///home/mariogentoo/Documentos/Repos/github.com/Mario551/PER/PER.Mensajeria/Aplicacion/Contexto/Multimedia/ValidadorSalidasContexto.cs)**
    - **Responsabilidad en el proceso:** Cuando la IA decide responder con uno o varios elementos multimedia por su `Identificador`, valida que existan en el historial, que estén vigentes contra `TimeProvider.GetUtcNow()`, que no superen `MaximoMediosPorRespuesta`, y construye el `ArchivoMensajeContexto` con `Proveedor` y `Clave` reales para encolar el envío.
    - **Qué cambió:** Se eliminó por completo el *JSON-sniffing* (`TryLeerResultado`, `TieneArregloElementos`, `JsonDocument.Parse` sobre `entrada.Contenido`). Ahora indexa exclusivamente desde `entrada.ElementosMultimedia` (proveniente de la tabla hija, donde en caso de repetirse identificador entre turnos gana el más reciente). Un comando de texto que devuelva JSON con `"elementos"` falso ya no puede autorizar ningún envío.

11. **[ContextoConversacionServicio.cs](file:///home/mariogentoo/Documentos/Repos/github.com/Mario551/PER/PER.Mensajeria/Aplicacion/Contexto/ContextoConversacionServicio.cs)**
    - **Responsabilidad en el proceso:** Bucle conversacional del turno (filtros → llamada IA → ejecución de comandos / consultas / `ver_archivo` → validación de salida → respuesta o compactación).
    - **Qué cambió:**
      - `datosIntermedios` ahora recibe `resultadoEjecucion.MetadataEntradaResultado?.Contenido` (el texto limpio ya procesado) tanto en vivo como en rehidratación.
      - En `ProcesarLimiteVentanaAsync` *(remediación Ronda 2)*, se exige `entradasCompactables.Count > 0` para evitar compactaciones en vacío sobre `compactacionContextoInicial` bajo `RechazoProveedor`.

---

### Fase 4 — Builder, Adaptador `LineaComando` y Eliminación de Forma 2 (`a7f1680` + refactor `6cf1ad1`)

12. **[IMensajeriaBuilder.cs](file:///home/mariogentoo/Documentos/Repos/github.com/Mario551/PER/PER.Mensajeria/Builder/IMensajeriaBuilder.cs)** y **[MensajeriaBuilder.cs](file:///home/mariogentoo/Documentos/Repos/github.com/Mario551/PER/PER.Mensajeria/Builder/MensajeriaBuilder.cs)**
    - **Responsabilidad en el proceso:** Punto de registro DI de la librería.
    - **Qué cambió:** Registra automáticamente las 2 estrategias base (`EstrategiaResultadoTextoComando` y `EstrategiaResultadoMultimediaComando`) como `Scoped` mediante `TryAddEnumerable` (evitando duplicados) y expone `AgregarEstrategiaResultadoComando<T>()` para extensibilidad del host.

13. **[ProcesadorResultadoMultimediaComando.cs](file:///home/mariogentoo/Documentos/Repos/github.com/Mario551/PER/PER.Mensajeria/Builder/Contexto/EjecutorComandos/LineaComando/ProcesadorResultadoMultimediaComando.cs)**
    - **Responsabilidad en el proceso:** Serializa y deserializa las salidas de comandos que viajan por `LineaComando.Cola` (tabla durable) sin que `LineaComando.Cola` conozca tipos de `PER.Mensajeria`.
    - **Qué cambió:** Soporta `string` y `ResultadoTextoComando` bajo `clase = "texto"`, y `ResultadoMultimediaComando` bajo `clase = "resultado"`. Eliminó `ClaseRespuesta` (`"respuesta"`, Forma 2) y lanza `InvalidOperationException` ante sobres desconocidos u obsoletos.

14. **[EjecutorComandoLineaComandoServicio.cs](file:///home/mariogentoo/Documentos/Repos/github.com/Mario551/PER/PER.Mensajeria/Builder/Contexto/EjecutorComandos/LineaComando/EjecutorComandoLineaComandoServicio.cs)**
    - **Responsabilidad en el proceso:** Adaptador entre `IEjecutorComandoContextoServicio` (contrato de `PER.Mensajeria`) y `LineaComando.Cola`.
    - **Qué cambió:** Exige estrictamente `string` o `IResultadoComandoContexto` (rechazando objetos arbitrarios como `Dictionary`), trata `Salida == null` como fallo simétrico tanto en memoria como en recuperación durable, y retorna directamente `Resultado<IResultadoComandoContexto>`.
    - **Eliminados:** `RespuestaMultimediaComando.cs` y `MensajeMultimediaComando.cs` (Forma 2). `LineaComando.Cola` y `LineaComando.Builder` quedaron con **0 cambios**.

---

### Fase 5 — Seguridad de Roles LLM y Compactación Limpia (`cba43c3`)

15. **[OpenRouterModeloAdaptador.cs](file:///home/mariogentoo/Documentos/Repos/github.com/Mario551/PER/PER.Mensajeria/Aplicacion/Contexto/IntencionOpenRouter/OpenRouterModeloAdaptador.cs)**
    - **Responsabilidad en el proceso:** Traduce el contexto interno a mensajes HTTP de OpenRouter (`CrearSolicitudDecision`) e interpreta la respuesta o error del modelo (`InterpretarDecision` / `InterpretarCompactacion`).
    - **Qué cambió (Fase 5):** `COMPACTACION_CONTEXTO_INICIAL` pasó de `Rol = "system"` a `Rol = "user"` con advertencia explícita de que es un resumen histórico no autoritativo que no debe contradecir las reglas del sistema (dejando un único mensaje `system`). También se eliminaron las llamadas redundantes a `PresentacionResultadoComandoMultimedia.Compactar(...)` porque el contenido ya nace limpio desde la Fase 3.

16. **[OpenRouterIntencionContextoServicio.cs](file:///home/mariogentoo/Documentos/Repos/github.com/Mario551/PER/PER.Mensajeria/Aplicacion/Contexto/IntencionOpenRouter/OpenRouterIntencionContextoServicio.cs)** y **[OpenCodeIntencionContextoServicio.cs](file:///home/mariogentoo/Documentos/Repos/github.com/Mario551/PER/PER.Mensajeria/Aplicacion/Contexto/IntencionOpenCode/OpenCodeIntencionContextoServicio.cs)**
    - **Responsabilidad en el proceso:** Orquestan las llamadas de decisión y compactación recursiva contra OpenRouter y OpenCode.
    - **Qué cambió (Fase 5):** `CrearFragmentos` dejó de incluir `reasoning` y `reasoningDetails` al construir los fragmentos a compactar, evitando filtrar cadenas de razonamiento internas al resumen histórico.

17. **[OpenCodeAgenteAdaptador.cs](file:///home/mariogentoo/Documentos/Repos/github.com/Mario551/PER/PER.Mensajeria/Aplicacion/Contexto/IntencionOpenCode/OpenCodeAgenteAdaptador.cs)**
    - **Responsabilidad en el proceso:** Construye el prompt de protocolo técnico de OpenCode y parsea la acción JSON devuelta por el agente.
    - **Qué cambió (Fase 5):** Se eliminó `{"accion":"limite_ventana"}` del prompt de sistema y del `switch` del parser. Si el modelo intenta emitirlo (p. ej. por *prompt injection*), cae en `Error` en vez de disparar compactación.

---

### Fase 6 — Compactación Preventiva al 80%, Autodescubrimiento OpenCode y Red `RechazoProveedor` (`13163cf` + remediaciones `8ab4d4a`, `9f7e5e8`)

18. **[ConfiguracionModeloOpenRouter.cs](file:///home/mariogentoo/Documentos/Repos/github.com/Mario551/PER/PER.Mensajeria/Aplicacion/Contexto/IntencionOpenRouter/ConfiguracionModeloOpenRouter.cs)**, **[ConfiguracionIntencionOpenCode.cs](file:///home/mariogentoo/Documentos/Repos/github.com/Mario551/PER/PER.Mensajeria/Aplicacion/Contexto/IntencionOpenCode/ConfiguracionIntencionOpenCode.cs)**, **[OpenRouterMensajeriaBuilder.cs](file:///home/mariogentoo/Documentos/Repos/github.com/Mario551/PER/PER.Mensajeria/Builder/OpenRouterMensajeriaBuilder.cs)** y **[ContextoMensajeriaBuilder.cs](file:///home/mariogentoo/Documentos/Repos/github.com/Mario551/PER/PER.Mensajeria/Builder/ContextoMensajeriaBuilder.cs)**
    - **Responsabilidad en el proceso:** Configuración y validación fail-fast en arranque de los límites de ventana y compactación.
    - **Qué cambió:**
      - OpenRouter expone `LimiteTokensCompactacion?` y `ObtenerUmbralCompactacionTokens()` (por defecto 80% de `LimiteVentanaTokens`, p. ej. `800_000` en MiniMax de `1_000_000`). Valida `<= 0` y `LimiteTokensCompactacion > LimiteVentanaTokens` lanzando `ArgumentOutOfRangeException`.
      - OpenCode expone `LimiteVentanaTokens?` y `LimiteTokensCompactacion?` (ambos opcionales para permitir autodescubrimiento), rechaza `Servidor.UserInfo` (credenciales embebidas en URL) y registra `ICacheVentanaAgenteOpenCode` como **Singleton** (idempotente).

19. **[CalculadorUmbralVentanaContexto.cs](file:///home/mariogentoo/Documentos/Repos/github.com/Mario551/PER/PER.Mensajeria/Aplicacion/Contexto/CalculadorUmbralVentanaContexto.cs)**
    - **Responsabilidad en el proceso:** Estima antes de llamar al LLM si el contexto acumulado alcanzó el umbral preventivo (`>= umbralTokens`), permitiendo compactar **antes** de gastar una llamada que fallaría por desbordamiento.
    - **Cómo funciona hoy (tras remediación de auditoría):**
      1. Verifica que existan **entradas compactables reales de la línea actual** fuera del lote en curso (`idsActuales`); sin turnos previos propios no dispara compactación.
      2. Separa entradas de la línea actual de ciclos prestados (`consultar_mensajes_linea_anterior`) y ordena establemente por `(Orden, ID, IndiceOriginal)`.
      3. Busca la última medición válida en la línea actual ignorando mediciones anteriores a `CompactacionContextoInicial.FechaCreacion`, haciendo fallback `TotalTokens <= 0 → PromptTokens`, y sumando `CachedTokens` cuando el adaptador es `OpenCodeAgenteAdaptador` (donde `cache.read` no está incluido en `TotalTokens`, evitando doble conteo en OpenRouter).
      4. Suma `caracteresNuevos / 4` (en aritmética `long` acotada a `int.MaxValue`) de las entradas posteriores y de los ciclos prestados cargados después de la última medición.

20. **[OpenCodeCliente.cs](file:///home/mariogentoo/Documentos/Repos/github.com/Mario551/PER/PER.Mensajeria/Aplicacion/Contexto/IntencionOpenCode/OpenCodeCliente.cs)**, **[DTOOpenCodeAgenteInfo.cs](file:///home/mariogentoo/Documentos/Repos/github.com/Mario551/PER/PER.Mensajeria/Entidad/DTO/IntencionOpenCode/DTOOpenCodeAgenteInfo.cs)**, **[DTOOpenCodeProveedoresInfo.cs](file:///home/mariogentoo/Documentos/Repos/github.com/Mario551/PER/PER.Mensajeria/Entidad/DTO/IntencionOpenCode/DTOOpenCodeProveedoresInfo.cs)** y **[CacheVentanaAgenteOpenCode.cs](file:///home/mariogentoo/Documentos/Repos/github.com/Mario551/PER/PER.Mensajeria/Aplicacion/Contexto/IntencionOpenCode/CacheVentanaAgenteOpenCode.cs)**
    - **Responsabilidad en el proceso:** Autodescubrimiento de ventana en OpenCode cuando el builder no fija límites explícitos (`GET /agent` + `GET /provider`), cacheado a nivel de proceso porque `OpenCodeIntencionContextoServicio` es `Transient`.
    - **Prioridad de resolución:** (1) `LimiteTokensCompactacion` en builder → (2) 80% de `LimiteVentanaTokens` en builder → (3) 80% del `limit.context` autodescubierto (resolviendo modelo directo o `default[providerId]`) → (4) degradación segura con `LogWarning` (nunca `LogError`) operando `RechazoProveedor`.
    - **Resiliencia:** `CacheVentanaAgenteOpenCode` usa semáforo por clave + *double-checked locking*, TTL positivo de **30 min**, TTL negativo de **1 min** (evita tormentas HTTP sin envenenar caché permanentemente), `claveCache` sin `UserInfo`/query, timeout corto de **10 s** en descubrimiento, y `ConvertidorEnteroPositivoNullableFlexible` para tolerar `limit.context` decimales (`200000.0`), notación científica (`1e6`) o desbordamientos de terceros proveedores en el catálogo.

21. **Red de seguridad `RechazoProveedor` (`EsLimiteVentana`) en [OpenRouterCliente.cs](file:///home/mariogentoo/Documentos/Repos/github.com/Mario551/PER/PER.Mensajeria/Aplicacion/Contexto/IntencionOpenRouter/OpenRouterCliente.cs), [OpenRouterModeloAdaptador.cs](file:///home/mariogentoo/Documentos/Repos/github.com/Mario551/PER/PER.Mensajeria/Aplicacion/Contexto/IntencionOpenRouter/OpenRouterModeloAdaptador.cs) y [OpenCodeAgenteAdaptador.cs](file:///home/mariogentoo/Documentos/Repos/github.com/Mario551/PER/PER.Mensajeria/Aplicacion/Contexto/IntencionOpenCode/OpenCodeAgenteAdaptador.cs)**
    - **Responsabilidad en el proceso:** Si el modelo igual rechaza la llamada por contexto lleno (p. ej. degradación de autodescubrimiento o turno con adjuntos pesados), detectarlo para activar la compactación real (`RechazoProveedor`) sin confundirlo con errores de red o texto reflejado del usuario.
    - **Cómo funciona:** Detecta 5 patrones canónicos (`context_length_exceeded`, `ContextOverflowError`, `maximum context length`, `prompt is too long`, `context window`) sobre los campos estructurados de error (`error.code`, `error.message`, `error.metadata`, `name`, `data`, `DatosAdicionales`) y solo recurre a `RespuestaJson` cuando no existe objeto de error estructurado y el código HTTP es `400`, `413` o `422` (bloqueando falsos positivos en HTTP 200 o 500).

22. **[ProcesadorConversacionServicio.cs](file:///home/mariogentoo/Documentos/Repos/github.com/Mario551/PER/PER.Mensajeria/Servicio/Orquestador/ProcesadorConversacionServicio.cs)** e **[IOrquestarMensajeContextoAplicacion.cs](file:///home/mariogentoo/Documentos/Repos/github.com/Mario551/PER/PER.Mensajeria/Aplicacion/OrquestarMensajeContexto/IOrquestarMensajeContextoAplicacion.cs) / [OrquestarMensajeContextoAplicacion.cs](file:///home/mariogentoo/Documentos/Repos/github.com/Mario551/PER/PER.Mensajeria/Aplicacion/OrquestarMensajeContexto/OrquestarMensajeContextoAplicacion.cs)** *(remediación de auditoría Fase 6)*
    - **Responsabilidad en el proceso:** `ProcesadorConversacionServicio` es el bucle FIFO que toma lotes de una conversación y, si `OrquestarMensajeContextoAplicacion` pide `RenovarLinea`, invoca `RenovarLineaContextoAplicacion` y reintenta el lote sobre la línea nueva.
    - **Qué cambió:** Se añadió un tope defensivo `MaximoRenovacionesConsecutivasPorLote = 3` y el método `MarcarErroresLoteAsync` para transicionar los `DAOProcesamientoInternoMensaje` de `"en_proceso"` a estado terminal `"error"` (con `Intentos++` y `Error` persistido) si alguna condición imprevista intentase renovar infinitamente, evitando tanto bucles infinitos como registros *zombie* re-ejecutados en cada reinicio.

---

## 3. Notificación Explícita: Cambios y Tests Creados de Forma Autónoma (Fuera del `plan.md` Original)

Además de los **20 tests especificados en `plan.md`**, las auditorías adversariales independientes de cierre detectaron fallos reales en producción que requirieron **3 ciclos TDD autónomos** (Tareas 15–16, 17–18 y 19–20), más el **refactor que aprobaste hoy** (Tarea 21). Se detallan a continuación para que los distingas claramente durante tu revisión:

### 3.1 Ciclo Autónomo 1 — Auditoría de Fase 3 (Tareas 15–16, commit `adcfa5b`)
- **Escenarios reales detectados ([auditoria-fase-3.log](file:///home/mariogentoo/Documentos/Repos/github.com/Mario551/PER/.agents/tareas/auditoria-fase-3.log)):**
  1. **`[ALTO-1]` Fuga de `Referencia.Clave` en mensajes de error:** Al fallar la resolución de proveedor en `EstrategiaResultadoMultimediaComando`, el texto del error incluía `elemento.Referencia.Clave`, que luego se guardaba en `per_metadata_entradas_contexto_ia.contenido` y lo leía la IA.
  2. **`[ALTO-2]` Divergencia PG vs SQL Server y *poison pill* por longitud:** SQL Server rechazaba `"sku-1"` vs `"SKU-1 "` en el índice único mientras la validación en memoria era case-sensitive, y un campo que excediera las longitudes de BD (`128/32/128/32/64/1024/512/1024`) lanzaba excepción en `SaveChanges` dejando `DAOEjecucionComandoContexto` atascado en estado activo.
  3. **`[MEDIO-1]` Colección de estrategias vacía/nula:** `EjecucionComandoContextoAplicacion` no validaba que hubiese al menos una estrategia no nula al construirse.
  4. **`[MEDIO-2]` Condición de carrera en finalización de ejecución:** `RegistrarMetadataResultadoComandoAsync` cargaba `ejecucion` fuera de la transacción y sin validar `Activa && IDMetadataEntradaResultadoContextoIA == null`.
- **Tests autónomos añadidos en [Fase3AuditoriaRemediacionTest.cs](file:///home/mariogentoo/Documentos/Repos/github.com/Mario551/PER/PER.Mensajeria/Test/AplicacionTest/Fase3AuditoriaRemediacionTest.cs) (8 métodos / 17 ejecuciones con PG + SQL Server):**
  - `EstrategiaMultimedia_SinProveedorPredeterminado_NoDebeExponerClaveEnError`
  - `EstrategiaMultimedia_ProveedorInexistente_NoDebeExponerClaveEnError`
  - `EjecucionComando_ProveedorMultimediaInvalido_NoDebePersistirClaveEnContenidoEntrada` *(PG + SQL Server)*
  - `EstrategiaMultimedia_IdentificadoresDuplicadosNormalizados_DebeFallarSinExponerClave`
  - `EstrategiaMultimedia_CampoExcedeLongitudMaximaColumna_DebeFallarSinExponerClave`
  - `EjecucionComandoContextoAplicacion_EstrategiasVacias_DebeLanzarArgumentException`
  - `EjecucionComandoContextoAplicacion_EstrategiaNulaEnColeccion_DebeLanzarArgumentException`
  - `RegistrarMetadataResultadoComandoAsync_EjecucionYaFinalizada_DebeLanzarInvalidOperationYNoInsertarFilas` *(PG + SQL Server)*

### 3.2 Ciclo Autónomo 2 — Auditoría de Fase 6 Ronda 1 (Tareas 17–18, commit `8ab4d4a`)
- **Escenarios reales detectados ([auditoria-fase-6.log](file:///home/mariogentoo/Documentos/Repos/github.com/Mario551/PER/.agents/tareas/auditoria-fase-6.log)):**
  1. **`[CRITICO]` Bucle infinito de compactación y renovación (`L2 → L3 → L4 → ... → L∞`):** El borrador de §7.3 del plan marcaba `hayContextoCompactable = true` con solo tener `CompactacionContextoInicial != null`. Si una compactación ocurría a mitad de turno, `RenovarLineaContextoAplicacion` movía `decision_comando` (con su `TotalTokens` antiguo de `L1`) a `L2`; en el reintento sobre `L2`, `CalculadorUmbralVentanaContexto` volvía a leer ese `TotalTokens` obsoleto, disparaba `Estimado` sin llamar al LLM y re-compactaba `C1 → C2 → C3...` indefinidamente en `while (true)`. Lo mismo ocurría si el turno actual por sí solo superaba `umbral * 4` caracteres sobre una línea recién compactada.
  2. **`[ALTO]` Ciclos prestados (`consultar_mensajes_linea_anterior`) y orden:** Las entradas traídas de una línea vieja `L1` traían su `TotalTokens` antiguo de `L1`, disparando compactación espuria en una línea nueva `L2`; además las entradas no se ordenaban antes de escanear.
  3. **`[ALTO]` `TotalTokens == 0` y `CachedTokens` en OpenCode:** `TotalTokens ?? PromptTokens` ignoraba `PromptTokens` si `TotalTokens == 0`; además en OpenCode con Anthropic `cache.read` va separado de `input`, subestimando gravemente sesiones cacheadas.
  4. **`[MEDIO]` Falsos positivos en `EsLimiteVentana`:** Escanear `RespuestaJson` en HTTP 200 o `invalid_json` podía confundir texto del usuario/modelo que mencionara `"context window"` con un rechazo de ventana.
  5. **`[MEDIO]` Tormenta HTTP serializada en caché OpenCode y timeout de 5 min:** Sin TTL negativo, fallos o agentes sin `model` serializaban cada turno contra `/agent` y `/provider` usando el timeout de 5 min.
  6. **`[MEDIO]` Deserialización frágil de `GET /provider`:** Cualquier proveedor no usado del catálogo con `limit.context` flotante (`200000.0`), notación científica (`1e6`), `> int.MaxValue` o listas `null` rompía todo el autodescubrimiento.
  7. **`[BAJO]` `UserInfo` en URL OpenCode:** `claveCache` incluía `AbsoluteUri` completo y el builder no bloqueaba credenciales embebidas en `Servidor`.
- **Tests autónomos añadidos:**
  - **[Fase6AuditoriaRemediacionTest.cs](file:///home/mariogentoo/Documentos/Repos/github.com/Mario551/PER/PER.Mensajeria/Test/AplicacionTest/Fase6AuditoriaRemediacionTest.cs) (15 tests):**
    - `CalculadorUmbral_LineaRenovadaConCompactacionYDecisionMovida_NoDebeDispararCompactacionInfinita`
    - `CalculadorUmbral_MedicionAnteriorACompactacionInicial_DebeIgnorarTokensObsoletos`
    - `CalculadorUmbral_LineaRenovadaConTurnoActualGrandeYSinTurnosPrevios_NoDebeDispararCompactacionInfinita`
    - `CalculadorUmbral_CicloPrestadoDeOtraLineaSinHistorialPropio_NoDebeUsarTokensDeLineaAnterior`
    - `CalculadorUmbral_CicloPrestadoEnLineaConHistorialPropio_DebeIgnorarTokensPrestadosYContarCaracteres`
    - `CalculadorUmbral_EntradasDesordenadas_DebeOrdenarPorOrdenYIDAntesDeCalcular`
    - `CalculadorUmbral_TotalTokensCeroConPromptTokensPositivo_DebeUsarPromptTokens`
    - `CalculadorUmbral_OpenCodeConCachedTokens_DebeSumarCacheLecturaEnEstimacion`
    - `CalculadorUmbral_OpenRouterConCachedTokens_NoDebeDobleContarCache`
    - `OpenRouterAdaptador_ErrorNoVentanaConTextoContextWindowEnCuerpo_NoDebeRetornarLimiteVentana`
    - `OpenCodeAdaptador_ErrorNoVentanaConTextoContextWindowEnCuerpo_NoDebeRetornarLimiteVentana`
    - `CacheVentanaAgenteOpenCode_FalloTransitorio_DebeAplicarTtlNegativoYRecuperarAlExpirar`
    - `CacheVentanaAgenteOpenCode_LlamadasConcurrentes_DebeInvocarResolverUnaSolaVez`
    - `OpenCodeCliente_ObtenerAgentesYProveedoresHttpConFlotantesYDefault_DebeAutodescubrirSinFallar`
    - `OpenCodeIntencionContextoServicio_ProveedoresConListasNulas_DebeDegradarConWarningSinExcepcion`
  - **[Fase6AuditoriaBuilderTest.cs](file:///home/mariogentoo/Documentos/Repos/github.com/Mario551/PER/PER.Mensajeria/Test/BuilderTest/Fase6AuditoriaBuilderTest.cs) (1 test):**
    - `UsarIntencionOpenCode_ServidorConUserInfo_DebeLanzarInvalidOperation`
  - **[OrquestadorContextoServicioTest.cs](file:///home/mariogentoo/Documentos/Repos/github.com/Mario551/PER/PER.Mensajeria/Test/ServicioTest/OrquestadorContextoServicioTest.cs#L565-L618) (1 test):**
    - `EncolarAsync_RenovacionesConsecutivasSinFin_DebeDetenerseEnTopeMaximoYProcesarSiguienteLote`

### 3.3 Ciclo Autónomo 3 — Auditoría de Fase 6 Ronda 2 (Tareas 19–20, commit `9f7e5e8`)
- **Escenarios reales detectados en Ronda 2 ([auditoria-fase-6.log](file:///home/mariogentoo/Documentos/Repos/github.com/Mario551/PER/.agents/tareas/auditoria-fase-6.log)):**
  1. **`[ALTO]` Estado *zombie* `"en_proceso"` al alcanzar el tope de renovaciones + re-compactación en vacío bajo `RechazoProveedor`:** Si `ProcesadorConversacionServicio` cortaba al llegar a 3 renovaciones haciendo `return;` sin actualizar BD, `DAOProcesamientoInternoMensaje` quedaba eternamente en `"en_proceso"` y la rehidratación lo re-ejecutaba en cada reinicio del servicio. En paralelo, `ContextoConversacionServicio.ProcesarLimiteVentanaAsync` todavía permitía re-compactar solo `compactacionContextoInicial` sin entradas previas bajo `RechazoProveedor`.
  2. **`[BAJO-2]` Falsos negativos en `EsLimiteVentana`:** Un proxy HTTP 400 que devolviese `{"error":"context_length_exceeded"}` en OpenCode caía en `DatosAdicionales` sin revisarse; y texto plano en HTTP 400 de OpenRouter quedaba bloqueado por `invalid_json`.
  3. **`[BAJO-3]` Validación fail-fast fuera del builder:** `OpenCodeIntencionContextoServicio` no llamaba `ValidarLimitesVentana()` en su constructor.
- **Tests autónomos añadidos:**
  - **[Fase6AuditoriaRonda2Test.cs](file:///home/mariogentoo/Documentos/Repos/github.com/Mario551/PER/PER.Mensajeria/Test/AplicacionTest/Fase6AuditoriaRonda2Test.cs) (5 métodos / 6 ejecuciones con PG + SQL Server):**
    - `ContextoConversacionServicio_RechazoProveedorConCompactacionInicialSinTurnosPrevios_DebeFallarSinCompactar`
    - `OrquestarMensajeContexto_MarcarErroresLoteAsync_DebeTransicionarEnProcesoAErrorEnBaseDatos` *(PG + SQL Server)*
    - `OpenCodeAdaptador_JsonErrorNoEstandarEnHttp400_DebeDetectarLimiteVentanaDesdeDatosAdicionales`
    - `OpenRouterAdaptador_TextoPlanoEnHttp400_DebeDetectarLimiteVentana`
    - `OpenCodeIntencionContextoServicio_ConstructorConLimitesInvalidos_DebeLanzarArgumentOutOfRange`
  - **[OrquestadorContextoServicioTest.cs](file:///home/mariogentoo/Documentos/Repos/github.com/Mario551/PER/PER.Mensajeria/Test/ServicioTest/OrquestadorContextoServicioTest.cs#L620-L682) (1 test):**
    - `EncolarAsync_RenovacionesConsecutivasSinFin_DebeMarcarLoteEnErrorAntesDeDetenerse`

### 3.4 Refactor Aprobado por Usuario — Unificación de `ResultadoComandoContexto` (Tarea 21, commit `6cf1ad1`)
- **Motivo:** Durante tu revisión detectaste que `ResultadoComandoContexto` duplicaba el patrón de `Resultado<T>` de `LineaComando/Comandos`.
- **Cambio:** Se eliminó `ResultadoComandoContexto.cs` y se migraron los 7 archivos de producción y 11 archivos de tests (24 aserciones 1-a-1) a `Resultado<IResultadoComandoContexto>` (`Ok`, `Res`, `Error?.Mensaje`).

---

## 4. Resultados de Verificación y Puntos de Atención para tu Revisión

### Suites verificadas en verde (PostgreSQL + SQL Server)

| Proyecto | Alcance verificado | Resultado |
|---|---|---|
| `LineaComando/Test/ComandosTest` | Completa | **27 / 27** (0 fallos, 0 omitidas) |
| `PER.Mensajeria/Test/CoreTest` | Completa | **32 / 32** (0 fallos, 0 omitidas) |
| `PER.Mensajeria/Test/DatosTest` | Completa (PG + SQL Server) | **139 / 139** (0 fallos, 0 omitidas) |
| `PER.Mensajeria/Test/AplicacionTest` | §9 + remediaciones F3/F6 + Tarea 21 (PG + SQL Server) | **270 / 270** (0 fallos, 0 omitidas) |
| `PER.Mensajeria/Test/BuilderTest` | §9 + remediación F6 + Tarea 21 (PG + SQL Server) | **124 / 124** (0 fallos, 0 omitidas) |
| `PER.Mensajeria/Test/ServicioTest` | Completa | **36 / 36** (0 fallos, 0 omitidas) |

*(Las únicas 2 pruebas no ejecutadas en `AplicacionTest` son de servidores externos vivos: `IntencionOpenRouterLoopToolTest` y `IntegracionIntencionOpenCodeTest`, más los 2 `[SkippableFact]` preexistentes de `IntencionOpenRouterMediosTest`.)*

### Checklist práctico para revisar el PR / rama
1. **Validar la desviación deliberada respecto al boceto §7.3 del plan:** en [CalculadorUmbralVentanaContexto.cs](file:///home/mariogentoo/Documentos/Repos/github.com/Mario551/PER/PER.Mensajeria/Aplicacion/Contexto/CalculadorUmbralVentanaContexto.cs) y [ContextoConversacionServicio.cs](file:///home/mariogentoo/Documentos/Repos/github.com/Mario551/PER/PER.Mensajeria/Aplicacion/Contexto/ContextoConversacionServicio.cs), `CompactacionContextoInicial != null` **no** basta por sí sola para compactar si no existen entradas de turnos previos en la línea actual. Confirmar que esta regla encaja con tu expectativa operativa (evita bucles infinitos).
2. **Revisar la migración `0009` en ambos motores:** [PG](file:///home/mariogentoo/Documentos/Repos/github.com/Mario551/PER/PER.Mensajeria/Datos/Migraciones/PostgreSql/20261215020106_0009_ElementosMultimediaContexto.cs) y [SQL Server](file:///home/mariogentoo/Documentos/Repos/github.com/Mario551/PER/PER.Mensajeria/Datos/Migraciones/SqlServer/20261215020115_0009_ElementosMultimediaContexto.cs) (FK `Restrict`, longitudes $2^n$, índice único e índice de orden).
3. **Revisar las dos observaciones `INFO` no bloqueantes dejadas por la auditoría final (Ronda 3):**
   - `IOrquestarMensajeContextoAplicacion.MarcarErroresLoteAsync` tiene implementación por defecto no-op (`Task.CompletedTask`) para no romper fakes existentes; a futuro puede hacerse obligatoria en la interfaz.
   - En OpenCode con Anthropic, `cache.write` (`DTOOpenCodeTokensCache.Escritura`) aún no se persiste ni se suma al cálculo del umbral (solo `cache.read` vía `CachedTokens`).
4. **Atención a tus ediciones locales sin commitear:** al pasar los constructores de [Resultado.cs](file:///home/mariogentoo/Documentos/Repos/github.com/Mario551/PER/LineaComando/Comandos/Tipos/Resultado/Resultado.cs) a `private` en tu copia de trabajo, recuerda actualizar o eliminar los tests heredados en [ResultadoTiposTest.cs](file:///home/mariogentoo/Documentos/Repos/github.com/Mario551/PER/LineaComando/Test/ComandosTest/ResultadoTiposTest.cs) que invocan `new Resultado(...)` directamente si decides conservarlos privados.
