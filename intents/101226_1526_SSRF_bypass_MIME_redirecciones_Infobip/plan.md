# Plan de Remediación — S3: SSRF Autenticado al Host Infobip + Bypass MIME + Redirecciones HTTP + Defensa en Profundidad

- **Especificación origen:** [analisis_tecnico_S1-S5_M1-M18.md](file:///home/mariogentoo/.gemini/antigravity-cli/brain/0a51785b-fd22-4a46-bcd1-e141423fb521/analisis_tecnico_S1-S5_M1-M18.md) — Punto **S3**
- **Rama base:** `main`
- **Estado:** Planificación aprobable (sin modificaciones en código fuente todavía)

---

## 1. Resumen del Problema y Decisiones Cerradas

Aunque la autenticación del endpoint webhook HTTP corresponde al consumidor de `PER.Mensajeria`, la librería aplica controles defensivos propios que hoy presentan **5 brechas concretas**:

1. **SSRF autenticado al mismo host Infobip ([ObtencionArchivoInfobip.cs](file:///home/mariogentoo/Documentos/Repos/github.com/Mario551/PER/PER.Mensajeria/API/Infobip/ObtencionArchivoInfobip.cs#L44-L64)):** valida `Host`, `Scheme` y `Port` contra `ConfiguracionClienteInfobip.Servidor`, pero **no restringe `uri.AbsolutePath`** al endpoint oficial de medios entrantes WhatsApp (`/whatsapp/{version}/senders/{sender}/media/{mediaId}`). Cualquier ruta GET del host Infobip (p. ej. `/account/1/balance`) recibiría `Authorization: App <ApiKey>`.
2. **Redirecciones HTTP abiertas ([MensajeriaBuilder.cs](file:///home/mariogentoo/Documentos/Repos/github.com/Mario551/PER/PER.Mensajeria/Builder/MensajeriaBuilder.cs#L538-L540), [L652-L654](file:///home/mariogentoo/Documentos/Repos/github.com/Mario551/PER/PER.Mensajeria/Builder/MensajeriaBuilder.cs#L652-L654)):** `AddHttpClient` habilita `AllowAutoRedirect = true` por defecto. Un `302` evade las validaciones previas de host/esquema/puerto. Al mismo tiempo, Infobip puede responder `302 Found` hacia una URL de CDN cacheada, por lo que `ObtencionArchivoInfobip` debe manejar redirecciones explícitamente con validación estricta.
3. **Bypass del catálogo MIME hacia el LLM ([PrepararArchivosMensajeAplicacion.cs](file:///home/mariogentoo/Documentos/Repos/github.com/Mario551/PER/PER.Mensajeria/Aplicacion/Archivos/PrepararArchivosMensajeAplicacion.cs#L315-L339)):** si el `Content-Type` real devuelto por el proveedor no existe en `CatalogoTiposContenidoArchivo` (p. ej. `application/json`, `text/html`), hoy emite un warning y conserva `tipoDeducido` (`application/octet-stream`), pasando luego a la IA como `Documento`. **Decisión aprobada:** política **estricta** — rechazar (marcar archivo `Fallido`, `Contenido = null`, sin guardar en almacenamiento) cualquier `Content-Type` real no vacío fuera del catálogo, actualizando el test existente.
4. **`http://` permitido en producción ([ConfiguracionClienteInfobip.cs](file:///home/mariogentoo/Documentos/Repos/github.com/Mario551/PER/PER.Mensajeria/API/Infobip/ConfiguracionClienteInfobip.cs#L15-L24)):** `Validar()` acepta `http://`, exponiendo la `ApiKey` en claro ante un error de configuración. **Decisión aprobada:** exigir `https://` en producción y permitir `http://` únicamente cuando `ASPNETCORE_ENVIRONMENT` o `DOTNET_ENVIRONMENT` sea `"Development"`.
5. **`UriKind.Relative` no exigido en envíos ([InfobipWhatsAppCliente.cs](file:///home/mariogentoo/Documentos/Repos/github.com/Mario551/PER/PER.Mensajeria/API/Infobip/InfobipWhatsAppCliente.cs#L35-L41)):** pasar una URL absoluta en `solicitud.Endpoint` haría que `HttpClient` ignore `BaseAddress` y envíe `DefaultRequestHeaders.Authorization` (`ApiKey`) al host externo.

---

## 2. Árbol de Directorios (Archivos Nuevos y a Modificar)

No se crean proyectos nuevos ni se cambian interfaces públicas (`IObtencionArchivoCanal`, `IInfobipWhatsAppCliente`, `IPrepararArchivosMensajeAplicacion`).

```text
PER/
├── intents/
│   └── 101226_1526_SSRF_bypass_MIME_redirecciones_Infobip/
│       ├── plan.md                                                             [NUEVO - Plan de remediación S3]
│       └── test/
│           ├── 01_flujo_tests_obtencion_archivo_infobip_ssrf_redirects.svg     [NUEVO - Flujo tests ObtencionArchivoInfobip]
│           ├── 02_flujo_tests_preparar_archivos_mime_estricto.svg              [NUEVO - Flujo tests política MIME estricta]
│           └── 03_flujo_tests_cliente_configuracion_y_builder_redirects.svg    [NUEVO - Flujo tests Config/Cliente/Builder]
│
└── PER.Mensajeria/
    ├── API/
    │   └── Infobip/
    │       ├── ConfiguracionClienteInfobip.cs                                  [MODIFICAR - https:// obligatorio salvo Development]
    │       ├── InfobipWhatsAppCliente.cs                                       [MODIFICAR - Exigir Endpoint relativo]
    │       └── ObtencionArchivoInfobip.cs                                      [MODIFICAR - Validar AbsolutePath + 302 seguro]
    ├── Aplicacion/
    │   └── Archivos/
    │       └── PrepararArchivosMensajeAplicacion.cs                            [MODIFICAR - Rechazo estricto de MIME fuera de catálogo]
    ├── Builder/
    │   └── MensajeriaBuilder.cs                                                [MODIFICAR - AllowAutoRedirect = false en 2 HttpClients]
    └── Test/
        ├── APITest/
        │   ├── ObtencionArchivoInfobipTest.cs                                  [MODIFICAR - Actualizar 2 URLs + tests SSRF y 302]
        │   └── InfobipWhatsAppClienteTest.cs                                   [MODIFICAR - Tests ConfiguracionClienteInfobip + Endpoint relativo]
        ├── AplicacionTest/
        │   └── PrepararArchivosMensajeAplicacionTest.cs                        [MODIFICAR - Actualizar test MIME fuera de catálogo + nuevos casos]
        └── BuilderTest/
            ├── IntegracionMediosInfobipTest.cs                                 [MODIFICAR - Alinear UrlMedia() al patrón oficial Infobip]
            ├── MensajeriaBuilderTest.cs                                        [MODIFICAR - Verificar AllowAutoRedirect = false]
            └── Multimedia/
                └── PreparadorUrlMultimediaEnvioTest.cs                         [MODIFICAR - Añadir caso HEAD 302 rechazado]
```

*(No se requiere `InternalsVisibleTo` ni cambios en `.csproj`: tanto la sobrecarga `Validar(Func<string, string?>)` de `ConfiguracionClienteInfobip` como la sobrecarga con resolvedor DNS opcional de `ObtencionArchivoInfobip` se expondrán como `public`, conservando intactos los métodos y constructores existentes).*

---

## 3. Detalle de Modificaciones: Qué, Por Qué y Cómo

### 3.1 [ObtencionArchivoInfobip.cs](file:///home/mariogentoo/Documentos/Repos/github.com/Mario551/PER/PER.Mensajeria/API/Infobip/ObtencionArchivoInfobip.cs)

#### Cambio A — Validación estricta de `AbsolutePath` (sin parámetros nuevos en builder)

- **Qué se cambia:**
  Antes de construir `HttpRequestMessage`, validar que:
  1. `ubicacion` (en su forma original antes de normalización) y `uri.AbsolutePath` no contengan `..`, `%2e` (case-insensitive) ni `\`.
  2. `uri.AbsolutePath` cumpla el patrón oficial fijo de medios entrantes WhatsApp de Infobip:
     ```csharp
     private static readonly Regex PatronRutaMediaWhatsApp = new(
         @"^/whatsapp/[0-9]+/senders/[^/]+/media/[^/]+$",
         RegexOptions.Compiled | RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
     ```
  3. Ningún segmento (`sender`, `mediaId`) sea `.` ni `..`.
- **Por qué:**
  El host/esquema/puerto ya vienen de `ConfiguracionClienteInfobip.Servidor`. Restringir la ruta al patrón oficial de Infobip impide usar la `ApiKey` contra cualquier otro endpoint `GET` del mismo host (`/account/1/balance`, logs, configuración) incluso si el consumidor olvidó autenticar el webhook.
- **Cómo:**
  Si falla la validación, lanzar `InvalidOperationException` antes de ejecutar `httpClient.SendAsync(...)` (0 peticiones HTTP emitidas).

#### Cambio B — Manejo controlado de redirecciones `302` (compatibilidad con CDN Infobip sin SSRF)

- **Qué se cambia:**
  Reemplazar el único `httpClient.SendAsync` por un bucle acotado (`private const int MaximoRedirecciones = 5;`):
  1. Primera petición (hacia `configuracion.Servidor`): incluye `Authorization: App <ApiKey>`.
  2. Si la respuesta es `301`, `302`, `303`, `307` o `308`:
     - Si ya se alcanzó `MaximoRedirecciones` o falta `respuesta.Headers.Location` -> lanzar `InvalidOperationException`.
     - Resolver `Location` (si es relativa, contra la URI actual) y **validar el destino**:
       - Debe usar estrictamente `https://` (`destino.Scheme == Uri.UriSchemeHttps`).
       - Bloquear hostnames internos (`localhost`, `*.local`, `*.internal`) e IPs no públicas (loopback `127.0.0.0/8` y `::1`, RFC1918 `10/8`, `172.16/12`, `192.168/16`, link-local/metadatos cloud `169.254/16` y `fe80::/10`, CGNAT `100.64/10`, ULA IPv6 `fc00::/7`, no especificadas `0.0.0.0`/`::`, y mapeadas IPv4-en-IPv6 `::ffff:...`).
       - Resolver DNS del host destino mediante un delegado opcional inyectado por constructor público (`public ObtencionArchivoInfobip(HttpClient httpClient, ConfiguracionClienteInfobip configuracion, Func<string, CancellationToken, Task<IPAddress[]>>? resolverDns)`, por defecto `Dns.GetHostAddressesAsync`, manteniendo el constructor de 2 parámetros intacto) y verificar que **todas** las IPs resueltas sean públicas.
     - Ejecutar el siguiente `GET` hacia `destino` **sin cabecera `Authorization`** (las URLs de CDN cacheado no requieren la `ApiKey` de Infobip).
  3. Al recibir respuesta no-redirección, continuar con `IsSuccessStatusCode`, `ContentLength` y `LeerContenidoAsync` como hoy.
- **Cómo (bucle directo en `DescargarAsync`, sin middleware ni `DelegatingHandler`):**
  ```csharp
  Uri uriActual = uri;
  bool enviarAutorizacion = true;

  for (int salto = 0; ; salto++)
  {
      using HttpRequestMessage peticion = new(HttpMethod.Get, uriActual);
      if (enviarAutorizacion)
      {
          peticion.Headers.Authorization =
              new AuthenticationHeaderValue("App", configuracion.ApiKey);
      }

      using HttpResponseMessage respuesta = await httpClient.SendAsync(
          peticion,
          HttpCompletionOption.ResponseHeadersRead,
          cancellationToken);

      if (EsRedireccion(respuesta.StatusCode))
      {
          if (salto >= MaximoRedirecciones)
          {
              throw new InvalidOperationException(
                  "Se supero el limite de redirecciones al descargar el archivo de Infobip.");
          }

          uriActual = await ValidarYResolverRedireccionAsync(
              uriActual,
              respuesta.Headers.Location,
              cancellationToken);
          enviarAutorizacion = false; // Nunca reenviar la ApiKey al CDN
          continue;
      }

      // Respuesta final (200 o error HTTP): sigue exactamente el flujo actual (L65-L89)
      ...
  }
  ```
- **Por qué:**
  Desactivar `AllowAutoRedirect` en `MensajeriaBuilder` evita saltos silenciosos hacia `http://` o red interna, y manejar `302` explícitamente dentro de `DescargarAsync` evita romper descargas reales cuando Infobip redirige al CDN, manteniéndolo autocontenido y directamente testeable con `HandlerPrueba`.

---

### 3.2 [MensajeriaBuilder.cs](file:///home/mariogentoo/Documentos/Repos/github.com/Mario551/PER/PER.Mensajeria/Builder/MensajeriaBuilder.cs)

- **Qué se cambia:**
  Deshabilitar `AllowAutoRedirect` en los dos clientes HTTP que realizan descargas o verificaciones de URLs:
  1. En `RegistrarServiciosBase()` ([L538-L540](file:///home/mariogentoo/Documentos/Repos/github.com/Mario551/PER/PER.Mensajeria/Builder/MensajeriaBuilder.cs#L538-L540), `PreparadorUrlMultimediaEnvio.NombreClienteHttp`):
     ```csharp
     servicios.AddHttpClient(
             PreparadorUrlMultimediaEnvio.NombreClienteHttp,
             cliente => cliente.Timeout = PreparadorUrlMultimediaEnvio.TiempoMaximoVerificacion)
         .ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler
         {
             AllowAutoRedirect = false
         });
     ```
  2. En `AgregarObtencionArchivo<TImplementacion>()` ([L652-L654](file:///home/mariogentoo/Documentos/Repos/github.com/Mario551/PER/PER.Mensajeria/Builder/MensajeriaBuilder.cs#L652-L654), `ObtencionArchivoInfobip`):
     ```csharp
     servicios
         .AddHttpClient<TImplementacion>()
         .ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler
         {
             AllowAutoRedirect = false
         })
         .RedactLoggedHeaders(["Authorization"]);
     ```
- **Por qué (y por qué NO rompe el CDN `302` de Infobip):**
  `AllowAutoRedirect = false` **no impide seguir redirecciones**; únicamente evita que `.NET` las siga **automáticamente a ciegas** antes de que tu código pueda inspeccionar la cabecera `Location`.
  - Con `AllowAutoRedirect = true` (defecto en .NET), `SendAsync` sigue hasta 50 saltos por dentro sin devolverte el `302`, impidiendo validar si `Location` apunta a `http://` o a una IP interna (`127.0.0.1`, `169.254.169.254`, `10.x`).
  - Con `AllowAutoRedirect = false`:
    - En **`ObtencionArchivoInfobip`**, `SendAsync` devuelve el `302` con su `Location`; el bucle de la sección 3.1 valida que el destino sea `https://` e IP pública (como el CDN de Infobip) y **sí realiza el segundo `GET`** (sin `Authorization`) para descargar el archivo normalmente.
    - En **`PreparadorUrlMultimediaEnvio.VerificarUrlAsync`**, un `302` deja `IsSuccessStatusCode == false` y falla la comprobación `HEAD` sin seguir saltos no esperados.

---

### 3.3 [PrepararArchivosMensajeAplicacion.cs](file:///home/mariogentoo/Documentos/Repos/github.com/Mario551/PER/PER.Mensajeria/Aplicacion/Archivos/PrepararArchivosMensajeAplicacion.cs)

- **Qué se cambia:**
  Modificar `ResolverTipoContenidoAsync` (L315–L339) y su invocación en `PrepararArchivoAsync` (L128–L133):
  - Si `contenido.TipoContenido` es `null` o vacío -> conservar `tipoDeducido` (el servidor no envió cabecera `Content-Type`; `tipoDeducido` ya proviene del catálogo).
  - Si `contenido.TipoContenido` **no está vacío** y `ObtenerTipoContenidoCatalogoAsync` devuelve `null` (fuera del catálogo):
    1. No conservar `tipoDeducido`.
    2. Llamar a `MarcarFallidoAsync(idArchivoMensaje, intentos, error, fechaPreparacion, cancellationToken)` con un mensaje claro (`$"El tipo de contenido real '{contenido.TipoContenido}' del archivo no esta permitido en el catalogo."`).
    3. Dejar `archivo.EstadoPreparacion = EstadoPreparacionArchivoConstante.Fallido` y `archivo.Contenido = null`.
    4. Emitir `logger.LogWarning(...)` y retornar inmediatamente **sin llamar a `almacenamiento.GuardarAsync`** y **sin reintentar la descarga**.
- **Por qué:**
  Evita que respuestas de API (`application/json`, `text/html`) o tipos no autorizados entren al almacenamiento ni sean clasificados como `ClaseContenidoArchivoIA.Documento` hacia el LLM (cierra el bypass MIME de S3). Además, al ser un rechazo determinista del contenido ya descargado, no desperdicia reintentos de red.

---

### 3.4 [ConfiguracionClienteInfobip.cs](file:///home/mariogentoo/Documentos/Repos/github.com/Mario551/PER/PER.Mensajeria/API/Infobip/ConfiguracionClienteInfobip.cs)

- **Qué se cambia:**
  En `Validar()` (L15–L24):
  - Mantener `public void Validar()` delegando a una sobrecarga pública `public void Validar(Func<string, string?> obtenerVariableEntorno)` (con `Environment.GetEnvironmentVariable` por defecto).
  - Si `!Servidor.IsAbsoluteUri` -> `ArgumentException`.
  - Si `Servidor.Scheme == Uri.UriSchemeHttps` -> válido en cualquier entorno.
  - Si `Servidor.Scheme == Uri.UriSchemeHttp`:
    - Consultar primero `obtenerVariableEntorno("ASPNETCORE_ENVIRONMENT")` y, si es nulo/vacío, `obtenerVariableEntorno("DOTNET_ENVIRONMENT")`.
    - Solo aceptarlo si el entorno es `"Development"` (`StringComparison.OrdinalIgnoreCase`).
    - En cualquier otro caso (`"Production"`, `"Staging"`, `null`, `""`), lanzar `ArgumentException("El servidor Infobip debe usar HTTPS fuera del entorno Development.", nameof(Servidor))`.
  - Cualquier otro esquema (`ftp`, `file`, etc.) -> lanzar `ArgumentException`.
- **Por qué:**
  Impide fugas accidentales de la `ApiKey` en texto plano en producción por error de configuración, manteniendo compatibilidad con mocks locales en `Development`. La sobrecarga pública `Validar(Func<string, string?>)` permite tests deterministas en paralelo sin mutar variables de entorno globales ni usar `InternalsVisibleTo`.

---

### 3.5 [InfobipWhatsAppCliente.cs](file:///home/mariogentoo/Documentos/Repos/github.com/Mario551/PER/PER.Mensajeria/API/Infobip/InfobipWhatsAppCliente.cs)

- **Qué se cambia:**
  En `EnviarAsync` (L35–L41), antes de construir `HttpRequestMessage`:
  ```csharp
  string endpoint = solicitud.Endpoint.Trim();
  if (endpoint.StartsWith("//", StringComparison.Ordinal)
      || !Uri.TryCreate(endpoint, UriKind.Relative, out Uri? uriRelativa))
  {
      throw new ArgumentException(
          "El endpoint de Infobip debe ser una URI relativa.",
          nameof(solicitud));
  }

  using HttpRequestMessage peticion = new(HttpMethod.Post, uriRelativa)
  ```
- **Por qué:**
  `HttpClient` envía `DefaultRequestHeaders.Authorization` (`ApiKey`) si se construye un `HttpRequestMessage` con una URI absoluta (ignorando `BaseAddress`). Forzar `UriKind.Relative` y bloquear `//host` cierra esa fuga potencial en una clase pública de la librería.

---

## 4. Plan de Pruebas y Diagramas SVG

### 4.1 [ObtencionArchivoInfobipTest.cs](file:///home/mariogentoo/Documentos/Repos/github.com/Mario551/PER/PER.Mensajeria/Test/APITest/ObtencionArchivoInfobipTest.cs) e [IntegracionMediosInfobipTest.cs](file:///home/mariogentoo/Documentos/Repos/github.com/Mario551/PER/PER.Mensajeria/Test/BuilderTest/IntegracionMediosInfobipTest.cs)
- **Ajustes a tests existentes:**
  - `ObtencionArchivoInfobipTest.cs:67,86`: actualizar `${ServidorInfobip}/media/abc123` → `${ServidorInfobip}/whatsapp/1/senders/34600/media/abc123`.
  - `IntegracionMediosInfobipTest.cs:1536`: actualizar `https://api.infobip.test/whatsapp/1/media/{archivo}` → `https://api.infobip.test/whatsapp/1/senders/{cuenta}/media/{archivo}` (usando la cuenta del escenario o un sender válido).
- **Nuevos tests:**
  - `ObtencionInfobip_RutaFueraDeMediaWhatsApp_DebeFallarSinLlamarHttp` (`[Theory]`): `/account/1/balance?.txt`, `/media/abc123`, `/whatsapp/1/senders/34600/media/../../account/1/balance`, `/whatsapp/1/senders/34600/media/%2e%2e/%2e%2e/account/1/balance`.
  - `ObtencionInfobip_Redireccion302ACdnHttpsPublico_DebeDescargarSinAuthorization` (`[Fact]`): 1ª respuesta `302` a `https://cdn.infobip.test/archivo` (DNS mockeado a IP pública `93.184.216.34`), verifica 2ª petición sin cabecera `Authorization`.
  - `ObtencionInfobip_Redireccion302Insegura_DebeFallarSinSeguir` (`[Theory]`): `http://cdn.infobip.test/archivo`, `https://127.0.0.1/interno`, `https://169.254.169.254/latest/meta-data`, `https://localhost/admin`, y host resolviendo a `10.0.0.5`.
  - `ObtencionInfobip_ExcesoDeRedirecciones302_DebeFallar` (`[Fact]`): >5 saltos consecutivos o `302` sin `Location`.
- **Diagrama SVG:** [01_flujo_tests_obtencion_archivo_infobip_ssrf_redirects.svg](file:///home/mariogentoo/Documentos/Repos/github.com/Mario551/PER/intents/101226_1526_SSRF_bypass_MIME_redirecciones_Infobip/test/01_flujo_tests_obtencion_archivo_infobip_ssrf_redirects.svg)

### 4.2 [PrepararArchivosMensajeAplicacionTest.cs](file:///home/mariogentoo/Documentos/Repos/github.com/Mario551/PER/PER.Mensajeria/Test/AplicacionTest/PrepararArchivosMensajeAplicacionTest.cs)
- **Actualización de test existente (L252–L289):**
  - Renombrar/actualizar `PrepararArchivos_TipoRealFueraDelCatalogo_DebeQuedarFallido` (`[SkippableTheory]` con casos `"application/json"`, `"text/html"`, `"application/x-desconocido"`): verifica `IDEstadoPreparacionArchivo == Fallido`, `archivoContexto.Contenido == null`, `almacenamiento.TiposContenidoGuardados` vacío, `obtencion.Llamadas == 1`, `ErrorPreparacion` con el tipo rechazado y `LogLevel.Warning`.
- **Nuevo test:**
  - `PrepararArchivos_SinContentTypeReal_DebeConservarTipoDeducido`: verifica que cuando `contenido.TipoContenido` es `null` o vacío, se conserva `tipoDeducido` y el archivo queda `Preparado`.
- **Diagrama SVG:** [02_flujo_tests_preparar_archivos_mime_estricto.svg](file:///home/mariogentoo/Documentos/Repos/github.com/Mario551/PER/intents/101226_1526_SSRF_bypass_MIME_redirecciones_Infobip/test/02_flujo_tests_preparar_archivos_mime_estricto.svg)

### 4.3 [InfobipWhatsAppClienteTest.cs](file:///home/mariogentoo/Documentos/Repos/github.com/Mario551/PER/PER.Mensajeria/Test/APITest/InfobipWhatsAppClienteTest.cs), [MensajeriaBuilderTest.cs](file:///home/mariogentoo/Documentos/Repos/github.com/Mario551/PER/PER.Mensajeria/Test/BuilderTest/MensajeriaBuilderTest.cs) y [PreparadorUrlMultimediaEnvioTest.cs](file:///home/mariogentoo/Documentos/Repos/github.com/Mario551/PER/PER.Mensajeria/Test/BuilderTest/Multimedia/PreparadorUrlMultimediaEnvioTest.cs)
- **`InfobipWhatsAppClienteTest.cs`:**
  - `ConfiguracionClienteInfobip_HttpFueraDeDevelopment_DebeFallar` (`[Theory]`: `"Production"`, `"Staging"`, `null`, `""`).
  - `ConfiguracionClienteInfobip_HttpEnDevelopment_DebePermitirse` (`[Theory]`: `ASPNETCORE_ENVIRONMENT="Development"`, `DOTNET_ENVIRONMENT="development"`).
  - `EnviarAsync_EndpointNoRelativo_DebeFallarSinEnviarHttp` (`[Theory]`: `"https://atacante.test/robar"`, `"http://atacante.test/x"`, `"//atacante.test/x"`), verificando `llamadas == 0`.
- **`MensajeriaBuilderTest.cs`:**
  - Verificar que los `HttpClient` configurados para `ObtencionArchivoInfobip` y `PreparadorUrlMultimediaEnvio.NombreClienteHttp` tienen `AllowAutoRedirect == false` en su handler primario.
- **`PreparadorUrlMultimediaEnvioTest.cs`:**
  - Añadir el caso `"head_302"` a `PrepararUrl_Invalida` devolviendo `HttpStatusCode.Found` con `Location: http://127.0.0.1/interno` -> `Assert.False(resultado.Correcta)`.
- **Diagrama SVG:** [03_flujo_tests_cliente_configuracion_y_builder_redirects.svg](file:///home/mariogentoo/Documentos/Repos/github.com/Mario551/PER/intents/101226_1526_SSRF_bypass_MIME_redirecciones_Infobip/test/03_flujo_tests_cliente_configuracion_y_builder_redirects.svg)

---

## 5. Verificación y Criterios de Aceptación

```bash
dotnet test PER.Mensajeria/Test/APITest/APITest.csproj --filter "FullyQualifiedName~ObtencionArchivoInfobipTest|FullyQualifiedName~InfobipWhatsAppClienteTest"
dotnet test PER.Mensajeria/Test/AplicacionTest/AplicacionTest.csproj --filter "FullyQualifiedName~PrepararArchivosMensajeAplicacionTest"
dotnet test PER.Mensajeria/Test/BuilderTest/BuilderTest.csproj --filter "FullyQualifiedName~MensajeriaBuilderTest|FullyQualifiedName~PreparadorUrlMultimediaEnvioTest|FullyQualifiedName~IntegracionMediosInfobipTest"
```

### Criterios de aceptación
- `ObtencionArchivoInfobip` rechaza cualquier ruta fuera de `/whatsapp/{version}/senders/{sender}/media/{mediaId}` o con `..`/`%2e` sin emitir tráfico HTTP.
- Las redirecciones `302` solo se siguen en `ObtencionArchivoInfobip` (máx. 5 saltos, `https://`, IPs públicas únicamente, sin `Authorization`); `PreparadorUrlMultimediaEnvio` rechaza cualquier `3xx`.
- Todo `Content-Type` real fuera de `CatalogoTiposContenidoArchivo` marca el archivo como `Fallido` con `Contenido = null` sin escribir en almacenamiento ni reintentar.
- `ConfiguracionClienteInfobip` rechaza `http://` fuera de `Development` (`ASPNETCORE_ENVIRONMENT`/`DOTNET_ENVIRONMENT`).
- `InfobipWhatsAppCliente` rechaza endpoints absolutos o scheme-relative (`//`) antes de emitir HTTP.
- Todas las suites de `APITest`, `AplicacionTest` y `BuilderTest` pasan sin regresiones.
