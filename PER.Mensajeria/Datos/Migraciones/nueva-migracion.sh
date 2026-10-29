#!/usr/bin/env bash
# Crea una migracion de EF Core para los contextos de migracion de mensajeria.
#
# Uso:
#   ./nueva-migracion.sh <Nombre>
#   ./nueva-migracion.sh --help
#
# Solo genera la migracion en los contextos cuyo modelo tenga cambios. La numeracion
# continua la secuencia existente de cada componente (nucleo e Infobip por separado):
# se toma el mayor NNNN de los archivos *_NNNN_*.cs de sus carpetas de PostgreSQL y
# SQL Server y se le suma uno. El nombre resultante es NNNN_<Nombre>.
#
# Ejemplo:
#   ./nueva-migracion.sh AgregarEstadoMensaje
#
# Genera, si el modelo cambio en ambos, algo como:
#   20261030..._0002_AgregarEstadoMensaje.cs
# en Migraciones/PostgreSql y Migraciones/SqlServer (y lo analogo para Infobip).

set -euo pipefail

DIRECTORIO_SCRIPT="$(cd -- "$(dirname -- "${BASH_SOURCE[0]}")" && pwd)"
PROYECTO_DATOS="$(cd -- "${DIRECTORIO_SCRIPT}/.." && pwd)"

# Componente | contexto PostgreSQL | carpeta PostgreSQL | contexto SQL Server | carpeta SQL Server
COMPONENTES=(
    "nucleo|ContextoMigracionMensajeriaPostgreSql|Migraciones/PostgreSql|ContextoMigracionMensajeriaSqlServer|Migraciones/SqlServer"
    "infobip|ContextoMigracionInfobipPostgreSql|Infobip/Migraciones/PostgreSql|ContextoMigracionInfobipSqlServer|Infobip/Migraciones/SqlServer"
)

mostrar_ayuda() {
    cat <<'AYUDA'
Uso: nueva-migracion.sh <Nombre>

Crea una migracion de EF Core en los contextos de migracion de mensajeria que tengan
cambios de modelo. Recorre por separado los dos componentes (nucleo e Infobip) y sus
dos motores (PostgreSQL y SQL Server).

  <Nombre>  Nombre en PascalCase: empieza por mayuscula y solo contiene letras y
            digitos (por ejemplo, AgregarEstadoMensaje).

Numeracion:
  Cada componente numera sus migraciones de forma independiente. El siguiente numero
  NNNN es el mayor de los archivos *_NNNN_*.cs de sus carpetas de PostgreSQL y SQL
  Server mas uno, con cuatro digitos. La migracion se crea como NNNN_<Nombre> en la
  carpeta de cada contexto con cambios.

  Si un componente solo tiene cambios en un motor, se crea unicamente en ese contexto
  y se avisa (en la practica deberian cambiar los dos).

Ejemplo:
  ./nueva-migracion.sh AgregarEstadoMensaje

  Si el nucleo esta en 0001 y ambas carpetas tienen cambios, crea
  0002_AgregarEstadoMensaje en Migraciones/PostgreSql y Migraciones/SqlServer.

Al terminar, revisa que la migracion generada no lleve "schema:" ni EnsureSchema (seria
senal de que la factoria no se uso con esquema null) y que no use
migrationBuilder.Sql(...) con nombres de tabla.
AYUDA
}

error_uso() {
    echo "ERROR: $*" >&2
    echo "Ejecute '$(basename -- "${BASH_SOURCE[0]}") --help' para ver el uso." >&2
    exit 2
}

# Devuelve 0 si el contexto tiene cambios de modelo, 1 si no tiene, y aborta si la
# comprobacion falla.
tiene_cambios_modelo() {
    local contexto="$1"
    local salida
    local codigo

    set +e
    salida="$(dotnet ef migrations has-pending-model-changes \
        --project "${PROYECTO_DATOS}" \
        --startup-project "${PROYECTO_DATOS}" \
        --context "${contexto}" 2>&1)"
    codigo=$?
    set -e

    if [[ ${codigo} -eq 0 ]]; then
        return 1
    fi

    if [[ "${salida}" == *"Changes have been made to the model"* ]]; then
        return 0
    fi

    echo "${salida}" >&2
    echo "ERROR: no se pudo comprobar el contexto ${contexto}." >&2
    exit 1
}

# Siguiente numero NNNN del componente, a partir de los archivos *_NNNN_*.cs de sus
# dos carpetas.
siguiente_numero() {
    local carpeta_postgresql="$1"
    local carpeta_sqlserver="$2"
    local maximo=0
    local carpeta archivo nombre numero

    for carpeta in "${carpeta_postgresql}" "${carpeta_sqlserver}"; do
        [[ -d "${carpeta}" ]] || continue
        for archivo in "${carpeta}"/*.cs; do
            [[ -e "${archivo}" ]] || continue
            nombre="$(basename -- "${archivo}")"
            if [[ "${nombre}" =~ _([0-9]{4})_ ]]; then
                numero=$((10#${BASH_REMATCH[1]}))
                if (( numero > maximo )); then
                    maximo=${numero}
                fi
            fi
        done
    done

    printf '%04d' $((maximo + 1))
}

crear_migracion() {
    local contexto="$1"
    local carpeta_salida="$2"
    local nombre_migracion="$3"

    dotnet ef migrations add "${nombre_migracion}" \
        --project "${PROYECTO_DATOS}" \
        --startup-project "${PROYECTO_DATOS}" \
        --context "${contexto}" \
        --output-dir "${carpeta_salida}" \
        --no-build
}

if [[ $# -ne 1 ]]; then
    error_uso "Se esperaba un unico argumento <Nombre>."
fi

if [[ "$1" == "--help" || "$1" == "-h" ]]; then
    mostrar_ayuda
    exit 0
fi

NOMBRE="$1"
if [[ ! "${NOMBRE}" =~ ^[A-Z][A-Za-z0-9]*$ ]]; then
    error_uso "El nombre '${NOMBRE}' no es PascalCase. Debe empezar por mayuscula y solo contener letras y digitos."
fi

declare -a RESUMEN=()
ALGUN_CAMBIO=0

for definicion in "${COMPONENTES[@]}"; do
    IFS='|' read -r componente contexto_pg carpeta_pg contexto_sql carpeta_sql <<<"${definicion}"

    echo "== Componente ${componente} =="

    cambios_pg=0
    cambios_sql=0
    tiene_cambios_modelo "${contexto_pg}" && cambios_pg=1 || true
    tiene_cambios_modelo "${contexto_sql}" && cambios_sql=1 || true

    if (( cambios_pg == 0 && cambios_sql == 0 )); then
        echo "   Sin cambios de modelo."
        continue
    fi

    ALGUN_CAMBIO=1
    numero="$(siguiente_numero "${PROYECTO_DATOS}/${carpeta_pg}" "${PROYECTO_DATOS}/${carpeta_sql}")"
    nombre_migracion="${numero}_${NOMBRE}"

    if (( cambios_pg == 1 && cambios_sql == 0 )); then
        echo "   AVISO: solo PostgreSQL tiene cambios; no se crea nada en SQL Server (${contexto_sql})."
    elif (( cambios_pg == 0 && cambios_sql == 1 )); then
        echo "   AVISO: solo SQL Server tiene cambios; no se crea nada en PostgreSQL (${contexto_pg})."
    fi

    if (( cambios_pg == 1 )); then
        echo "   PostgreSQL -> ${carpeta_pg}/${nombre_migracion}.cs"
        crear_migracion "${contexto_pg}" "${carpeta_pg}" "${nombre_migracion}"
        RESUMEN+=("${componente} / PostgreSQL: ${carpeta_pg}/${nombre_migracion}.cs")
    fi

    if (( cambios_sql == 1 )); then
        echo "   SQL Server -> ${carpeta_sql}/${nombre_migracion}.cs"
        crear_migracion "${contexto_sql}" "${carpeta_sql}" "${nombre_migracion}"
        RESUMEN+=("${componente} / SQL Server: ${carpeta_sql}/${nombre_migracion}.cs")
    fi
done

echo
if (( ALGUN_CAMBIO == 0 )); then
    echo "No hay cambios de modelo: no se creo ninguna migracion."
    exit 0
fi

echo "Migraciones creadas:"
for linea in "${RESUMEN[@]}"; do
    echo "  - ${linea}"
done

cat <<'AVISO'

Revisa las migraciones creadas antes de confirmarlas:
  - no deben llevar "schema:" ni EnsureSchema (senal de que la factoria no se uso con
    esquema null);
  - no deben usar migrationBuilder.Sql(...) con nombres de tabla.
AVISO
