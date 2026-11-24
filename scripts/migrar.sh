#!/usr/bin/env bash
# Aplica las migraciones de LineaComando y, opcionalmente, de Mensajeria (nucleo e
# Infobip) a uno o varios destinos, usando los migradores que estan junto a este
# script (la copia que se distribuye en migradores/).
#
# Uso con un destino por argumentos:
#   PER_CONEXION="<cadena>" ./migrar.sh --proveedor postgresql \
#     --esquema-lineacomando public \
#     [--esquema-mensajeria mensajeria [--modulos-mensajeria infobip]]
#
# Uso con varios destinos desde archivo:
#   PER_CONEXION="<cadena>" ./migrar.sh --proveedor postgresql --destinos destinos.conf
#
# Las cadenas pasan a cada migrador por su entorno, nunca como argumento.

set -euo pipefail

DIRECTORIO_SCRIPT="$(cd -- "$(dirname -- "${BASH_SOURCE[0]}")" && pwd)"

PROVEEDOR=""
CONEXION="${PER_CONEXION:-}"
CONEXION_MENSAJERIA="${PER_CONEXION_MENSAJERIA:-}"
CONEXION_POR_ARGUMENTO=0
ESQUEMA_LINEACOMANDO=""
ESQUEMA_MENSAJERIA=""
MODULOS_MENSAJERIA=""
DESTINOS=""

HAY_ESQUEMA_MENSAJERIA=0
HAY_MODULOS=0

MODULOS_CONOCIDOS=("infobip")

mostrar_ayuda() {
    cat <<'AYUDA'
Uso:
  PER_CONEXION="<cadena>" migrar.sh --proveedor <postgresql|sqlserver>
            --esquema-lineacomando <esquema>
            [--esquema-mensajeria <esquema> [--modulos-mensajeria <modulos>]]

  PER_CONEXION="<cadena>" migrar.sh --proveedor <postgresql|sqlserver>
            --destinos <archivo>

Variables de entorno (recomendadas):
  PER_CONEXION                 Cadena de conexion de LineaComando. Obligatoria si
                               no se da --conexion. Tambien se usa para
                               Mensajeria si no hay cadena de Mensajeria.
  PER_CONEXION_MENSAJERIA      Cadena de conexion de Mensajeria.

Opciones:
  --proveedor <p>              Motor de base de datos: postgresql o sqlserver.
                               Obligatorio.
  --conexion <cadena>          Alternativa a PER_CONEXION. Desaconsejada: como
                               argumento, la cadena queda visible en la lista de
                               procesos (ps) mientras corre el script.
  --esquema-lineacomando <e>   Esquema de LineaComando para un unico destino.
  --esquema-mensajeria <e>     Esquema de Mensajeria para un unico destino.
                               Mensajeria es opcional.
  --modulos-mensajeria <m>     Modulos de Mensajeria separados por comas (hoy solo
                               infobip). Requiere --esquema-mensajeria. Infobip se
                               aplica siempre en el esquema de Mensajeria.
  --conexion-mensajeria <c>    Alternativa a PER_CONEXION_MENSAJERIA, con el mismo
                               problema que --conexion. Si no hay cadena de
                               Mensajeria se usa la de LineaComando.
  --destinos <archivo>         Archivo con un destino por linea. No se puede
                               combinar con --esquema-lineacomando.
  -h, --help                   Muestra esta ayuda.

Destinos (--destinos):
  Una linea por destino con tres columnas separadas por espacios o tabuladores:
    esquema_lineacomando  esquema_mensajeria  modulos_mensajeria
  - En las dos ultimas columnas, "-" significa "ninguno".
  - Los modulos van separados por comas.
  - Se ignoran las lineas vacias y los comentarios que empiezan por "#".

  Ejemplo:
    # esquema_lineacomando  esquema_mensajeria  modulos_mensajeria
    public                  mensajeria          infobip
    tenant_b                tenant_b            -
    tenant_c                -                   -

Orden por destino:
  1. lineacomando-migrador (LineaComando).
  2. efbundle-mensajeria-<proveedor> (nucleo de Mensajeria), si hay esquema.
  3. efbundle-<modulo>-<proveedor> de cada modulo, en el esquema de Mensajeria.

Codigos de salida:
  0  Todo correcto.
  1  Un migrador fallo (se detiene en el primer fallo).
  2  Error de validacion (no se ejecuta ningun migrador).

Ejemplos:
  PER_CONEXION="$CADENA" ./migrar.sh --proveedor postgresql \
      --esquema-lineacomando public --esquema-mensajeria mensajeria \
      --modulos-mensajeria infobip

  PER_CONEXION="$CADENA" ./migrar.sh --proveedor sqlserver --destinos destinos.conf

La cadena de conexion no se imprime y llega a cada migrador por su entorno
(PER_CONEXION), que solo pueden leer el mismo usuario y root.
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

es_modulo_conocido() {
    local modulo="$1"
    local conocido
    for conocido in "${MODULOS_CONOCIDOS[@]}"; do
        [[ "${modulo}" == "${conocido}" ]] && return 0
    done
    return 1
}

esquema_valido() {
    [[ "$1" =~ ^[A-Za-z_][A-Za-z0-9_]*$ ]]
}

# Normaliza "ninguno" y listas de modulos: deja una lista separada por comas sin
# espacios ni entradas vacias.
normalizar_modulos() {
    local entrada="$1"
    local modulo
    local -a modulos=()

    if [[ -z "${entrada}" || "${entrada}" == "-" ]]; then
        return 0
    fi

    local IFS=','
    for modulo in ${entrada}; do
        modulo="${modulo//[[:space:]]/}"
        [[ -n "${modulo}" ]] && modulos+=("${modulo}")
    done

    local resultado=""
    for modulo in "${modulos[@]+"${modulos[@]}"}"; do
        if [[ -n "${resultado}" ]]; then
            resultado+=","
        fi
        resultado+="${modulo}"
    done
    printf '%s' "${resultado}"
}

while (( $# > 0 )); do
    case "$1" in
        --proveedor)
            exigir_valor "$1" "${2-}"
            PROVEEDOR="$2"
            shift 2
            ;;
        --conexion)
            exigir_valor "$1" "${2-}"
            CONEXION="$2"
            CONEXION_POR_ARGUMENTO=1
            shift 2
            ;;
        --conexion-mensajeria)
            exigir_valor "$1" "${2-}"
            CONEXION_MENSAJERIA="$2"
            CONEXION_POR_ARGUMENTO=1
            shift 2
            ;;
        --esquema-lineacomando)
            exigir_valor "$1" "${2-}"
            ESQUEMA_LINEACOMANDO="$2"
            shift 2
            ;;
        --esquema-mensajeria)
            exigir_valor "$1" "${2-}"
            ESQUEMA_MENSAJERIA="$2"
            HAY_ESQUEMA_MENSAJERIA=1
            shift 2
            ;;
        --modulos-mensajeria)
            exigir_valor "$1" "${2-}"
            MODULOS_MENSAJERIA="$2"
            HAY_MODULOS=1
            shift 2
            ;;
        --destinos)
            exigir_valor "$1" "${2-}"
            DESTINOS="$2"
            shift 2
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

# --- Validacion previa -------------------------------------------------------

[[ -n "${PROVEEDOR}" ]] || error_uso "Falta --proveedor (postgresql o sqlserver)."
[[ "${PROVEEDOR}" == "postgresql" || "${PROVEEDOR}" == "sqlserver" ]] || \
    error_uso "Proveedor invalido: '${PROVEEDOR}'. Debe ser postgresql o sqlserver."
[[ -n "${CONEXION}" ]] || error_uso "Falta la cadena de conexion: defina PER_CONEXION (o use --conexion)."
if (( CONEXION_POR_ARGUMENTO == 1 )); then
    echo "AVISO: la cadena de conexion pasada como argumento queda visible en ps; use PER_CONEXION y PER_CONEXION_MENSAJERIA." >&2
fi

if [[ -n "${DESTINOS}" && -n "${ESQUEMA_LINEACOMANDO}" ]]; then
    error_uso "No se pueden combinar --destinos y --esquema-lineacomando."
fi
if [[ -z "${DESTINOS}" && -z "${ESQUEMA_LINEACOMANDO}" ]]; then
    error_uso "Falta --esquema-lineacomando o --destinos."
fi
if [[ -n "${DESTINOS}" && ( ${HAY_ESQUEMA_MENSAJERIA} -eq 1 || ${HAY_MODULOS} -eq 1 ) ]]; then
    error_uso "Con --destinos, los esquemas y modulos de Mensajeria se indican en el archivo; no use --esquema-mensajeria ni --modulos-mensajeria."
fi

declare -a DESTINOS_LC=()
declare -a DESTINOS_MSJ=()
declare -a DESTINOS_MODULOS=()

if [[ -n "${DESTINOS}" ]]; then
    [[ -f "${DESTINOS}" ]] || error_uso "No existe el archivo de destinos: ${DESTINOS}"
    [[ -r "${DESTINOS}" ]] || error_uso "No se puede leer el archivo de destinos: ${DESTINOS}"

    numero_linea=0
    while IFS= read -r linea || [[ -n "${linea}" ]]; do
        numero_linea=$((numero_linea + 1))
        linea="${linea%%#*}"
        linea="${linea#"${linea%%[![:space:]]*}"}"
        linea="${linea%"${linea##*[![:space:]]}"}"
        [[ -z "${linea}" ]] && continue

        columnas=()
        read -r -a columnas <<<"${linea}"
        if (( ${#columnas[@]} != 3 )); then
            error_uso "La linea ${numero_linea} de ${DESTINOS} debe tener 3 columnas (esquema_lineacomando esquema_mensajeria modulos_mensajeria)."
        fi

        esquema_lc="${columnas[0]}"
        esquema_msj="${columnas[1]}"
        modulos="${columnas[2]}"

        [[ "${esquema_lc}" != "-" ]] || \
            error_uso "La linea ${numero_linea} de ${DESTINOS} no tiene esquema de LineaComando."
        if [[ "${esquema_msj}" == "-" ]]; then
            esquema_msj=""
        fi

        if [[ -n "${esquema_msj}" ]] && ! esquema_valido "${esquema_msj}"; then
            error_uso "Esquema de Mensajeria invalido en la linea ${numero_linea}: '${esquema_msj}'."
        fi
        if ! esquema_valido "${esquema_lc}"; then
            error_uso "Esquema de LineaComando invalido en la linea ${numero_linea}: '${esquema_lc}'."
        fi

        if [[ -z "${esquema_msj}" && "${modulos}" != "-" && -n "${modulos}" ]]; then
            error_uso "La linea ${numero_linea} de ${DESTINOS} pide modulos de Mensajeria sin esquema de Mensajeria."
        fi

        modulos="$(normalizar_modulos "${modulos}")"
        if [[ -n "${modulos}" ]]; then
            IFS=',' read -r -a lista_modulos <<<"${modulos}"
            for modulo in "${lista_modulos[@]}"; do
                es_modulo_conocido "${modulo}" || \
                    error_uso "Modulo de Mensajeria desconocido en la linea ${numero_linea}: '${modulo}'."
            done
        fi

        DESTINOS_LC+=("${esquema_lc}")
        DESTINOS_MSJ+=("${esquema_msj}")
        DESTINOS_MODULOS+=("${modulos}")
    done <"${DESTINOS}"

    (( ${#DESTINOS_LC[@]} > 0 )) || error_uso "El archivo de destinos no contiene ningun destino: ${DESTINOS}"
else
    esquema_msj="${ESQUEMA_MENSAJERIA}"
    modulos="$(normalizar_modulos "${MODULOS_MENSAJERIA}")"

    if [[ -n "${esquema_msj}" ]] && ! esquema_valido "${esquema_msj}"; then
        error_uso "Esquema de Mensajeria invalido: '${esquema_msj}'."
    fi
    if ! esquema_valido "${ESQUEMA_LINEACOMANDO}"; then
        error_uso "Esquema de LineaComando invalido: '${ESQUEMA_LINEACOMANDO}'."
    fi
    if [[ -z "${esquema_msj}" && -n "${modulos}" ]]; then
        error_uso "Se pidieron modulos de Mensajeria sin --esquema-mensajeria."
    fi
    if [[ -n "${modulos}" ]]; then
        IFS=',' read -r -a lista_modulos <<<"${modulos}"
        for modulo in "${lista_modulos[@]}"; do
            es_modulo_conocido "${modulo}" || \
                error_uso "Modulo de Mensajeria desconocido: '${modulo}'."
        done
    fi

    DESTINOS_LC+=("${ESQUEMA_LINEACOMANDO}")
    DESTINOS_MSJ+=("${esquema_msj}")
    DESTINOS_MODULOS+=("${modulos}")
fi

# Sin esquemas repetidos entre destinos (se permite que coincidan dentro de la
# misma linea).
declare -A VISTOS_LC=()
declare -A VISTOS_MSJ=()
for i in "${!DESTINOS_LC[@]}"; do
    esquema_lc="${DESTINOS_LC[$i]}"
    esquema_msj="${DESTINOS_MSJ[$i]}"

    if [[ -n "${VISTOS_LC[${esquema_lc}]+x}" ]]; then
        error_uso "Esquema de LineaComando repetido entre destinos: '${esquema_lc}'."
    fi
    VISTOS_LC["${esquema_lc}"]=1

    if [[ -n "${esquema_msj}" ]]; then
        if [[ -n "${VISTOS_MSJ[${esquema_msj}]+x}" ]]; then
            error_uso "Esquema de Mensajeria repetido entre destinos: '${esquema_msj}'."
        fi
        VISTOS_MSJ["${esquema_msj}"]=1
    fi
done

# Binarios necesarios junto a este script.
BINARIO_LINEACOMANDO="${DIRECTORIO_SCRIPT}/lineacomando-migrador/lineacomando-migrador"
BINARIO_MENSAJERIA="${DIRECTORIO_SCRIPT}/efbundle-mensajeria-${PROVEEDOR}"

declare -A BINARIOS_NECESARIOS=()
BINARIOS_NECESARIOS["${BINARIO_LINEACOMANDO}"]="lineacomando"

for i in "${!DESTINOS_LC[@]}"; do
    if [[ -n "${DESTINOS_MSJ[$i]}" ]]; then
        BINARIOS_NECESARIOS["${BINARIO_MENSAJERIA}"]="mensajeria"
    fi
    if [[ -n "${DESTINOS_MODULOS[$i]}" ]]; then
        IFS=',' read -r -a lista_modulos <<<"${DESTINOS_MODULOS[$i]}"
        for modulo in "${lista_modulos[@]}"; do
            BINARIOS_NECESARIOS["${DIRECTORIO_SCRIPT}/efbundle-${modulo}-${PROVEEDOR}"]="${modulo}"
        done
    fi
done

for binario in "${!BINARIOS_NECESARIOS[@]}"; do
    if [[ ! -f "${binario}" ]]; then
        error_uso "Falta el migrador de ${BINARIOS_NECESARIOS[$binario]}: ${binario}"
    fi
    if [[ ! -x "${binario}" ]]; then
        error_uso "El migrador de ${BINARIOS_NECESARIOS[$binario]} no es ejecutable: ${binario}"
    fi
done

# --- Ejecucion ---------------------------------------------------------------

CONEXION_MENSAJERIA_EFECTIVA="${CONEXION_MENSAJERIA:-${CONEXION}}"
TOTAL=${#DESTINOS_LC[@]}

# La cadena llega al migrador por su entorno, no como argumento visible en ps.
ejecutar() {
    local conexion="$1"
    shift
    set +e
    (
        export PER_CONEXION="${conexion}"
        "$@"
    )
    local codigo=$?
    set -e
    return ${codigo}
}

describir_destino() {
    local indice="$1"
    local descripcion="lineacomando=${DESTINOS_LC[$indice]}"
    if [[ -n "${DESTINOS_MSJ[$indice]}" ]]; then
        descripcion+=", mensajeria=${DESTINOS_MSJ[$indice]}"
    else
        descripcion+=", mensajeria=-"
    fi
    printf '%s' "${descripcion}"
}

fallar() {
    local indice="$1"
    local componente="$2"
    local codigo="$3"
    echo "ERROR: fallo el destino $((indice + 1))/${TOTAL} ($(describir_destino "${indice}")) en el componente ${componente} (codigo de salida ${codigo})." >&2
    exit 1
}

for i in "${!DESTINOS_LC[@]}"; do
    numero=$((i + 1))
    esquema_lc="${DESTINOS_LC[$i]}"
    esquema_msj="${DESTINOS_MSJ[$i]}"
    modulos="${DESTINOS_MODULOS[$i]}"

    echo "[destino ${numero}/${TOTAL}] lineacomando → esquema ${esquema_lc}"
    ejecutar "${CONEXION}" "${BINARIO_LINEACOMANDO}" \
        --proveedor "${PROVEEDOR}" \
        --esquema "${esquema_lc}" || fallar "${i}" "lineacomando" "$?"

    if [[ -n "${esquema_msj}" ]]; then
        echo "[destino ${numero}/${TOTAL}] mensajeria → esquema ${esquema_msj}"
        ejecutar "${CONEXION_MENSAJERIA_EFECTIVA}" "${BINARIO_MENSAJERIA}" \
            -- --esquema "${esquema_msj}" || fallar "${i}" "mensajeria" "$?"

        if [[ -n "${modulos}" ]]; then
            IFS=',' read -r -a lista_modulos <<<"${modulos}"
            for modulo in "${lista_modulos[@]}"; do
                echo "[destino ${numero}/${TOTAL}] ${modulo} → esquema ${esquema_msj}"
                ejecutar "${CONEXION_MENSAJERIA_EFECTIVA}" "${DIRECTORIO_SCRIPT}/efbundle-${modulo}-${PROVEEDOR}" \
                    -- --esquema "${esquema_msj}" || fallar "${i}" "${modulo}" "$?"
            done
        fi
    fi
done

echo "Migraciones aplicadas: ${TOTAL} destino(s)."
