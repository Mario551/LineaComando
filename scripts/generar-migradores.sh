#!/usr/bin/env bash
# Genera en una carpeta los migradores que se copian a un servidor y el script
# migrar.sh que los ejecuta.
#
# Uso:
#   ./scripts/generar-migradores.sh [--salida <dir>] [--runtime <rid>] [--self-contained]
#
# Por defecto compila en migradores/ (en la raiz del repo) y deja ejecutables
# dependientes del runtime de .NET instalado.

set -euo pipefail

DIRECTORIO_SCRIPT="$(cd -- "$(dirname -- "${BASH_SOURCE[0]}")" && pwd)"
RAIZ_REPO="$(cd -- "${DIRECTORIO_SCRIPT}/.." && pwd)"

PROYECTO_HERRAMIENTA="${RAIZ_REPO}/LineaComando/LineaComando.Migraciones.Herramienta/LineaComando.Migraciones.Herramienta.csproj"
PROYECTO_DATOS="${RAIZ_REPO}/PER.Mensajeria/Datos/Datos.csproj"
SCRIPT_MIGRAR="${DIRECTORIO_SCRIPT}/migrar.sh"

SALIDA="${RAIZ_REPO}/migradores"
RUNTIME=""
AUTOCONTENIDO=0

# Nombre del bundle | contexto de migracion de EF Core
BUNDLES=(
    "efbundle-mensajeria-postgresql|ContextoMigracionMensajeriaPostgreSql"
    "efbundle-mensajeria-sqlserver|ContextoMigracionMensajeriaSqlServer"
    "efbundle-infobip-postgresql|ContextoMigracionInfobipPostgreSql"
    "efbundle-infobip-sqlserver|ContextoMigracionInfobipSqlServer"
)

mostrar_ayuda() {
    cat <<'AYUDA'
Uso: generar-migradores.sh [opciones]

Compila en una carpeta todo lo necesario para migrar un servidor:
  - lineacomando-migrador/  (dotnet publish de la herramienta de LineaComando)
  - efbundle-mensajeria-postgresql
  - efbundle-mensajeria-sqlserver
  - efbundle-infobip-postgresql
  - efbundle-infobip-sqlserver
  - migrar.sh (copia del script que aplica las migraciones)

Opciones:
  --salida <dir>       Carpeta de salida. Por defecto: migradores/ en la raiz del
                       repositorio.
  --runtime <rid>      Runtime destino (por ejemplo linux-x64, linux-arm64,
                       win-x64). Sin esta opcion se genera para el runtime
                       instalado.
  --self-contained     Incluye el runtime de .NET en los ejecutables, para que el
                       servidor no necesite tenerlo instalado. Requiere --runtime.
  -h, --help           Muestra esta ayuda.

Ejemplos:
  ./scripts/generar-migradores.sh
  ./scripts/generar-migradores.sh --salida /tmp/migradores
  ./scripts/generar-migradores.sh --salida dist --runtime linux-x64 --self-contained

La cadena de conexion no se usa ni se escribe en ningun momento.
AYUDA
}

error_uso() {
    echo "ERROR: $*" >&2
    echo "Ejecute '$(basename -- "${BASH_SOURCE[0]}") --help' para ver el uso." >&2
    exit 2
}

exigir_valor() {
    local opcion="$1"
    local valor="${2-}"
    if [[ -z "${valor}" ]]; then
        error_uso "La opcion ${opcion} necesita un valor."
    fi
}

while (( $# > 0 )); do
    case "$1" in
        --salida)
            exigir_valor "$1" "${2-}"
            SALIDA="$2"
            shift 2
            ;;
        --runtime)
            exigir_valor "$1" "${2-}"
            RUNTIME="$2"
            shift 2
            ;;
        --self-contained)
            AUTOCONTENIDO=1
            shift
            ;;
        -h|--help)
            mostrar_ayuda
            exit 0
            ;;
        *)
            error_uso "Opcion desconocida: $1"
            ;;
    esac
done

if (( AUTOCONTENIDO == 1 )) && [[ -z "${RUNTIME}" ]]; then
    error_uso "--self-contained requiere --runtime <rid>."
fi

[[ -f "${PROYECTO_HERRAMIENTA}" ]] || error_uso "No existe el proyecto de la herramienta: ${PROYECTO_HERRAMIENTA}"
[[ -f "${PROYECTO_DATOS}" ]] || error_uso "No existe el proyecto de datos de Mensajeria: ${PROYECTO_DATOS}"
[[ -f "${SCRIPT_MIGRAR}" ]] || error_uso "No existe el script a copiar: ${SCRIPT_MIGRAR}"

mkdir -p -- "${SALIDA}"
SALIDA="$(cd -- "${SALIDA}" && pwd)"

if (( AUTOCONTENIDO == 1 )); then
    AUTOCONTENIDO_VALOR="true"
else
    AUTOCONTENIDO_VALOR="false"
fi

echo "== LineaComando: publicando la herramienta =="
argumentos_publish=(
    publish "${PROYECTO_HERRAMIENTA}"
    --configuration Release
    --output "${SALIDA}/lineacomando-migrador"
    --self-contained "${AUTOCONTENIDO_VALOR}"
)
if [[ -n "${RUNTIME}" ]]; then
    argumentos_publish+=(--runtime "${RUNTIME}")
fi
dotnet "${argumentos_publish[@]}"

BINARIO_LINEACOMANDO="${SALIDA}/lineacomando-migrador/lineacomando-migrador"
[[ -f "${BINARIO_LINEACOMANDO}" ]] || error_uso "No se genero el ejecutable ${BINARIO_LINEACOMANDO}"
chmod +x -- "${BINARIO_LINEACOMANDO}"

for definicion in "${BUNDLES[@]}"; do
    IFS='|' read -r nombre contexto <<<"${definicion}"
    echo "== Mensajeria: generando ${nombre} (${contexto}) =="
    argumentos_bundle=(
        migrations bundle
        --project "${PROYECTO_DATOS}"
        --startup-project "${PROYECTO_DATOS}"
        --context "${contexto}"
        --output "${SALIDA}/${nombre}"
        --force
    )
    if [[ -n "${RUNTIME}" ]]; then
        argumentos_bundle+=(--runtime "${RUNTIME}" --target-runtime "${RUNTIME}")
    fi
    if (( AUTOCONTENIDO == 1 )); then
        argumentos_bundle+=(--self-contained)
    fi
    dotnet ef "${argumentos_bundle[@]}"
    [[ -f "${SALIDA}/${nombre}" ]] || error_uso "No se genero el bundle ${SALIDA}/${nombre}"
    chmod +x -- "${SALIDA}/${nombre}"
done

echo "== Copiando migrar.sh =="
cp -- "${SCRIPT_MIGRAR}" "${SALIDA}/migrar.sh"
chmod +x -- "${SALIDA}/migrar.sh"

echo
echo "Migradores generados en: ${SALIDA}"
echo "  - lineacomando-migrador/lineacomando-migrador"
for definicion in "${BUNDLES[@]}"; do
    IFS='|' read -r nombre _ <<<"${definicion}"
    echo "  - ${nombre}"
done
echo "  - migrar.sh"
if [[ -n "${RUNTIME}" ]]; then
    echo "Runtime: ${RUNTIME} (self-contained: ${AUTOCONTENIDO_VALOR})"
else
    echo "Runtime: el instalado (dependiente del runtime de .NET)"
fi
