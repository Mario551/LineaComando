# Plan de Remediación — S2: Path Traversal en Lectura y Escritura de Payloads (>256 KB) de `LineaComando`

- **Especificación origen:** [analisis_tecnico_S1-S5_M1-M18.md](file:///home/mariogentoo/.gemini/antigravity-cli/brain/0a51785b-fd22-4a46-bcd1-e141423fb521/analisis_tecnico_S1-S5_M1-M18.md) — Punto **S2**
- **Rama objetivo:** `SoporteMultimedia`
- **Estado:** Planificación aprobable (sin modificaciones en código fuente todavía)

---

## 1. Resumen del Problema y Objetivo

Cuando un comando de `LineaComando` produce un resultado serializado mayor a **256 KB** (`OpcionesResultadosComandos.TamanoMaximoPayloadBytes`), [AlmacenamientoPayloadResultadoComando.cs](file:///home/mariogentoo/Documentos/Repos/github.com/Mario551/PER/LineaComando/LineaComando.Cola/Resultados/AlmacenamientoPayloadResultadoComando.cs) guarda el contenido en disco bajo `OpcionesResultadosComandos.RutaBase` y persiste una `RutaPayload` relativa en la base de datos.

Actualmente existen **dos brechas de contención de rutas**:

1. **En lectura (`CrearRutaCompleta`, L91–L94):** combina `rutaBase` y `rutaRelativa` con `Path.Combine` sin verificar que `rutaRelativa` sea relativa ni que la ruta final resuelta permanezca dentro de `rutaBase`. En .NET, una `RutaPayload` enraizada (`/etc/passwd`, `C:\Windows\win.ini`) hace que `Path.Combine` descarte `rutaBase`, y secuencias `../` o `..\` permiten leer archivos arbitrarios fuera del directorio configurado.
2. **En escritura (`SanitizarSegmento`, L96–L105):** permite el carácter `.` para soportar nombres con puntos como `"per.mensajeria.multimedia"`, pero no neutraliza los segmentos especiales `"."`, `".."` ni secuencias `".."`. Si `payload.Tipo == ".."`, `CrearRutaRelativa` genera `"../v1/{id}.{guid}.payload"`, escribiendo un directorio por encima de `rutaBase`.

**Objetivo del plan:** Blindar tanto la **lectura** como la **escritura** en `AlmacenamientoPayloadResultadoComando` garantizando contención canónica estricta bajo `RutaBase` (alineada con el patrón defensivo ya existente en [AlmacenamientoArchivosDisco.cs](file:///home/mariogentoo/Documentos/Repos/github.com/Mario551/PER/PER.Mensajeria/Aplicacion/Archivos/AlmacenamientoArchivosDisco.cs#L74-L97)), sin romper la interfaz pública `IAlmacenamientoPayloadResultadoComando` ni la compatibilidad con tipos legítimos con punto interno como `"per.mensajeria.multimedia"`.

---

## 2. Árbol de Directorios (Archivos Nuevos y a Modificar)

No se requieren nuevas clases de producción ni proyectos de prueba adicionales: la lógica pertenece exclusivamente a `AlmacenamientoPayloadResultadoComando` y las pruebas se integran en las suites existentes de `ComandosColaTest`.

```text
PER/
├── intents/
│   └── 101226_1058_Path_traversal_en_lectura_escritura_de_payloads/
│       ├── plan.md                                                        [NUEVO - Plan de remediación]
│       └── test/
│           ├── 01_flujo_tests_lectura_path_traversal.svg                  [NUEVO - Flujo tests de lectura]
│           ├── 02_flujo_tests_escritura_sanitizacion_tipo.svg             [NUEVO - Flujo tests de escritura]
│           └── 03_flujo_test_integracion_resultados_comandos.svg          [NUEVO - Flujo test integración]
│
└── LineaComando/
    ├── LineaComando.Cola/
    │   └── Resultados/
    │       └── AlmacenamientoPayloadResultadoComando.cs                   [MODIFICAR - Contención + sanitización]
    └── Test/
        └── ComandosColaTest/
            ├── AlmacenamientoPayloadResultadoComandoTest.cs               [MODIFICAR - Tests unitarios lectura/escritura]
            └── ResultadosComandosTest.cs                                  [MODIFICAR - Test integración pivote BD]
```

---

## 3. Detalle de Modificaciones: Qué, Por Qué y Cómo

### 3.1 [AlmacenamientoPayloadResultadoComando.cs](file:///home/mariogentoo/Documentos/Repos/github.com/Mario551/PER/LineaComando/LineaComando.Cola/Resultados/AlmacenamientoPayloadResultadoComando.cs)

#### Cambio A — Canonicalizar `rutaBase` en `ObtenerRutaBase()` (L74–L80)

- **Qué se cambia:**
  Devolver `Path.GetFullPath(_opciones.RutaBase)` tras validar `string.IsNullOrWhiteSpace(_opciones.RutaBase)`.
- **Por qué:**
  Un consumidor puede configurar `RutaBase` con una ruta relativa (`"./payloads"`) o no normalizada (`"/var/app/data/../payloads"`). Si `rutaBase` no está canonicalizada antes de comparar prefijos contra `Path.GetFullPath(rutaCompleta)`, la comparación `StartsWith` fallaría incluso para rutas legítimas.
- **Cómo:**
  ```csharp
  private string ObtenerRutaBase()
  {
      if (string.IsNullOrWhiteSpace(_opciones.RutaBase))
          throw new InvalidOperationException(
              "Debe configurar la ruta base de resultados de comandos para payloads mayores a 256KB.");

      return Path.GetFullPath(_opciones.RutaBase);
  }
  ```

---

#### Cambio B — Validación canónica de contención en `CrearRutaCompleta(string rutaBase, string rutaRelativa)` (L91–L94)

- **Qué se cambia:**
  Reemplazar el `Path.Combine` directo por una resolución y validación en dos barreras antes de devolver la ruta final (protegiendo tanto `LeerContenidoAsync` como `GuardarAsync`).
- **Por qué:**
  Una única comprobación superficial no basta en .NET multiplataforma. Hay **6 vectores concretos** que deben bloquearse simultáneamente:
  1. **Ataque A (ruta absoluta/enraizada):** `"/etc/passwd"`, `"\\Windows\\win.ini"`, `"C:\\secreto.txt"`. En .NET `Path.Combine(base, rooted)` descarta silenciosamente `base`.
  2. **Ataque B (salto relativo `..`):** `"../secreto.txt"`, `"texto/v1/../../../secreto.txt"`.
  3. **Ataque C (colisión por prefijo hermano):** si `rutaBase` es `/tmp/payloads` y la ruta resuelta es `/tmp/payloads_hermana/x.payload`, un simple `ruta.StartsWith(rutaBase)` daría **falso positivo**. Añadir `Path.DirectorySeparatorChar` al final de `prefijoBase` impide este bypass.
  4. **Ataque D (separadores cruzados `/` y `\`):** en Linux, `\` no es separador nativo si solo se reemplaza `/`; normalizar ambos (`\` y `/`) hacia `Path.DirectorySeparatorChar` antes de `Path.IsPathRooted` y `Path.Combine` asegura comportamiento homogéneo en Linux y Windows.
  5. **Ataque E (sensibilidad a mayúsculas/minúsculas del SO):** en Windows (`OperatingSystem.IsWindows()`), `C:\Payloads` y `c:\payloads` son el mismo directorio (`OrdinalIgnoreCase`); en Linux/macOS es `Ordinal`.
  6. **Ataque F (resolución exacta al directorio base):** `"."` o `"texto/.."` resuelven a `rutaBase` sin archivo hijo; al exigir que `rutaCompleta` comience con `prefijoBase` (con separador final), el directorio base por sí solo queda rechazado automáticamente.
- **Por qué `InvalidOperationException`:**
  Mantiene consistencia exacta con el patrón ya establecido en [AlmacenamientoArchivosDisco.cs](file:///home/mariogentoo/Documentos/Repos/github.com/Mario551/PER/PER.Mensajeria/Aplicacion/Archivos/AlmacenamientoArchivosDisco.cs#L81-L93) y con `ObtenerRutaBase()` en la misma clase `AlmacenamientoPayloadResultadoComando`.
- **Cómo:**
  ```csharp
  private static string CrearRutaCompleta(string rutaBase, string rutaRelativa)
  {
      if (string.IsNullOrWhiteSpace(rutaRelativa))
          throw new InvalidOperationException("La ruta del payload de resultado no puede estar vacía.");

      string relativaNormalizada = rutaRelativa
          .Replace('\\', Path.DirectorySeparatorChar)
          .Replace('/', Path.DirectorySeparatorChar);

      if (Path.IsPathRooted(relativaNormalizada))
          throw new InvalidOperationException(
              "La ruta del payload de resultado debe ser relativa a la ruta base configurada.");

      string rutaBaseCanonica = Path.GetFullPath(rutaBase);
      string prefijoBase = rutaBaseCanonica.EndsWith(Path.DirectorySeparatorChar)
          ? rutaBaseCanonica
          : rutaBaseCanonica + Path.DirectorySeparatorChar;

      string rutaCompleta = Path.GetFullPath(Path.Combine(rutaBaseCanonica, relativaNormalizada));
      StringComparison comparacion = OperatingSystem.IsWindows()
          ? StringComparison.OrdinalIgnoreCase
          : StringComparison.Ordinal;

      if (!rutaCompleta.StartsWith(prefijoBase, comparacion))
          throw new InvalidOperationException(
              "La ruta del payload de resultado queda fuera de la ruta base configurada.");

      return rutaCompleta;
  }
  ```

---

#### Cambio C — Validación *fail-fast* y sanitización de `ValidarYSanitizarSegmento(string? valor)` (L96–L105)

- **Qué se cambia:**
  1. Si `valor` es `null`, vacío o solo espacios, conservar el fallback seguro `"resultado"` (comportamiento esperado para entradas vacías sin intención maliciosa).
  2. **Rechazo *fail-fast* (`InvalidOperationException`):** si `valor.Trim()` es `"."`, `".."`, contiene `".."`, contiene separadores de ruta (`'/'` o `'\\'`), o empieza/termina en `'.'` (evitando además nombres inválidos en Windows), **lanzar `InvalidOperationException` inmediatamente** sin crear carpetas ni escribir archivos.
  3. Para tipos válidos que superan la validación, sustituir cualquier carácter fuera de `[A-Za-z0-9_.-]` por `'_'`.
- **Por qué *fail-fast* en vez de silenciar traversal:**
  Reescribir silenciosamente `".."` o `"../escape"` hacia `"resultado"` o `"__escape"` ocultaría un error grave de programación o un intento de abuso. Fallar rápido con `InvalidOperationException` hace evidente el defecto de inmediato y evita escribir en ubicaciones inesperadas.
- **Por qué se conservan puntos simples internos:**
  El tipo real usado por multimedia en producción es `"per.mensajeria.multimedia"` ([ProcesadorResultadoMultimediaComando.cs](file:///home/mariogentoo/Documentos/Repos/github.com/Mario551/PER/PER.Mensajeria/Builder/Multimedia/ProcesadorResultadoMultimediaComando.cs#L10)). Permitir puntos simples internos (bloqueando `".."` y puntos en bordes) preserva **100% de compatibilidad** con `"per.mensajeria.multimedia"`.
- **Doble barrera en escritura:**
  Como `GuardarAsync` invoca inmediatamente `CrearRutaCompleta(rutaBase, rutaRelativa)` (L39), incluso ante futuros cambios en `CrearRutaRelativa`, nunca será posible escribir fuera de `rutaBase`.
- **Tabla de comportamiento esperado:**

  | Entrada `payload.Tipo` | Resultado esperado | Salida / Efecto |
  |---|---|---|
  | `"texto"` | **PASA** | `texto/v1/10.<guid>.payload` |
  | `"per.mensajeria.multimedia"` | **PASA** | `per.mensajeria.multimedia/v1/10.<guid>.payload` |
  | `""` / `"   "` / `null` | **PASA (fallback)** | `resultado/v1/10.<guid>.payload` |
  | `".."` / `"."` / `"..."` | **FALLA (`InvalidOperationException`)** | No crea directorios ni archivos |
  | `".oculto"` / `"tipo."` | **FALLA (`InvalidOperationException`)** | No crea directorios ni archivos |
  | `"../escape"` / `"..\\escape"` | **FALLA (`InvalidOperationException`)** | No crea directorios ni archivos |
  | `"a..b"` / `"a/b"` / `"a\\b"` | **FALLA (`InvalidOperationException`)** | No crea directorios ni archivos |

- **Cómo:**
  ```csharp
  private static string ValidarYSanitizarSegmento(string? valor)
  {
      if (string.IsNullOrWhiteSpace(valor))
          return "resultado";

      string recortado = valor.Trim();

      if (recortado is "." or ".."
          || recortado.Contains("..", StringComparison.Ordinal)
          || recortado.Contains('/', StringComparison.Ordinal)
          || recortado.Contains('\\', StringComparison.Ordinal)
          || recortado.StartsWith('.')
          || recortado.EndsWith('.'))
      {
          throw new InvalidOperationException(
              "El tipo del payload de resultado contiene caracteres o segmentos de ruta no permitidos.");
      }

      char[] caracteres = recortado
          .Select(c => char.IsLetterOrDigit(c) || c == '_' || c == '-' || c == '.' ? c : '_')
          .ToArray();

      string segmento = new string(caracteres);

      return string.IsNullOrWhiteSpace(segmento) ? "resultado" : segmento;
  }
  ```

---

### 3.2 [AlmacenamientoPayloadResultadoComandoTest.cs](file:///home/mariogentoo/Documentos/Repos/github.com/Mario551/PER/LineaComando/Test/ComandosColaTest/AlmacenamientoPayloadResultadoComandoTest.cs)

Actualmente solo tiene 3 tests (todos sobre `GuardarAsync`) y **0 tests sobre `LeerContenidoAsync` ni sobre Path Traversal**. Se añadirán:

1. **`LeerContenidoAsync_RutaRelativaValida_DebeLeerContenido`** (`[Fact]`):
   - Cubre el *happy path* de lectura desde disco dentro de `rutaBase`, verificando que no hay regresiones tras endurecer `CrearRutaCompleta`.
2. **`LeerContenidoAsync_RutaFueraDeRutaBase_DebeLanzarInvalidOperationException`** (`[Theory]`):
   - Crea archivos reales fuera de `rutaBase` (`../secreto.txt` y en carpeta hermana `../<base>_hermana/secreto.payload`) para demostrar que el rechazo ocurre por validación de contención y no por `FileNotFoundException`.
   - Casos: ruta absoluta hacia el secreto externo, `../secreto.txt`, `texto/v1/../../../secreto.txt`, `..\secreto.txt`, ruta hacia carpeta hermana con prefijo compartido y `.` / `texto/..`.
3. **`GuardarAsync_TipoConSegmentosPeligrosos_DebeLanzarInvalidOperationException`** (`[Theory]` — **ESPERADO: FALLA**):
   - Casos A y B: `".."`, `"."`, `"..."`, `".oculto"`, `"tipo."`, `"../escape"`, `"..\\escape"`, `"a..b"`, `"a/b"`, `"a\\b"`.
   - Verifica `Assert.ThrowsAsync<InvalidOperationException>` y que no se creó ningún archivo ni carpeta en `carpetaPadre` ni en `rutaBase`.
4. **`GuardarAsync_TipoVacioOEspacios_DebeUsarFallbackResultadoDentroDeRutaBase`** (`[Theory]` — **ESPERADO: PASA**):
   - Casos C: `""`, `"   "`.
   - Verifica que genera `^resultado/v1/10\.[0-9a-f]{32}\.payload$`, escribe dentro de `rutaBase` y recupera el contenido original en *round-trip* con `LeerContenidoAsync`.
5. **`GuardarAsync_TipoConPuntosInternos_DebePreservarCompatibilidad`** (`[Fact]` — **ESPERADO: PASA**):
   - Caso D: verifica explícitamente `Tipo = "per.mensajeria.multimedia"` para asegurar que sigue generando `^per\.mensajeria\.multimedia/v1/10\.[0-9a-f]{32}\.payload$` y se lee correctamente.

- **Diagramas de flujo SVG de estos tests:**
  - [01_flujo_tests_lectura_path_traversal.svg](file:///home/mariogentoo/Documentos/Repos/github.com/Mario551/PER/intents/101226_1058_Path_traversal_en_lectura_escritura_de_payloads/test/01_flujo_tests_lectura_path_traversal.svg)
  - [02_flujo_tests_escritura_sanitizacion_tipo.svg](file:///home/mariogentoo/Documentos/Repos/github.com/Mario551/PER/intents/101226_1058_Path_traversal_en_lectura_escritura_de_payloads/test/02_flujo_tests_escritura_sanitizacion_tipo.svg)

---

### 3.3 [ResultadosComandosTest.cs](file:///home/mariogentoo/Documentos/Repos/github.com/Mario551/PER/LineaComando/Test/ComandosColaTest/ResultadosComandosTest.cs)

Se añadirá un test de integración sobre el flujo real de consumo desde base de datos:

1. **`ObtenerResultadoAsync_RutaPayloadConPathTraversal_DebeFallarSinDeserializar`** (`[Fact]`):
   - Simula el escenario de riesgo documentado en S2 (pivote desde una fila `ruta_payload` alterada en BD apuntando a `../secreto.txt`, archivo real existente fuera de `rutaBase`).
   - Usa un `Mock<IProcesadorResultadoComando>` para verificar dos garantías:
     1. `ObtenerResultadoAsync` lanza `InvalidOperationException`.
     2. `procesador.DeserializarAsync(...)` se invoca `Times.Never` (ningún dato externo alcanza el deserializador ni sale hacia el llamador).

- **Diagrama de flujo SVG de este test:**
  - [03_flujo_test_integracion_resultados_comandos.svg](file:///home/mariogentoo/Documentos/Repos/github.com/Mario551/PER/intents/101226_1058_Path_traversal_en_lectura_escritura_de_payloads/test/03_flujo_test_integracion_resultados_comandos.svg)

---

## 4. Plan de Verificación (cuando se apruebe la ejecución)

Una vez aprobada la implementación, se validará con:

```bash
dotnet test LineaComando/Test/ComandosColaTest/ComandosColaTest.csproj --filter "FullyQualifiedName~AlmacenamientoPayloadResultadoComandoTest|FullyQualifiedName~ResultadosComandosTest"
dotnet test PER.Mensajeria/Test/BuilderTest/BuilderTest.csproj --filter "FullyQualifiedName~ProcesadorMultimediaLineaComandoTest"
```

### Criterios de aceptación
- Todos los tests nuevos y existentes en `ComandosColaTest` y `ProcesadorMultimediaLineaComandoTest` pasan en verde.
- Cualquier `RutaPayload` absoluta, con `..`, con `\` o apuntando a carpeta hermana/directorio base lanza `InvalidOperationException` antes de tocar `File.ReadAllTextAsync`.
- Ningún valor de `payload.Tipo` permite escribir fuera de `OpcionesResultadosComandos.RutaBase`, manteniendo compatibilidad intacta con `"per.mensajeria.multimedia"` y `"texto"`.
- No se introducen cambios de firma en `IAlmacenamientoPayloadResultadoComando` ni dependencias externas.
