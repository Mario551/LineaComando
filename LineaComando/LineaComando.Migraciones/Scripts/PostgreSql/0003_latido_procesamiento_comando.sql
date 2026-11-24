-- Migracion 0003: latido de procesamiento de comandos (PostgreSQL).
-- Anade la marca de latido, la toma condicional y el marcado de interrumpidos al
-- reiniciar. Los nombres calificados usan $esquema$.

ALTER TABLE "$esquema$".per_cola_comandos
    ADD COLUMN IF NOT EXISTS latido_procesamiento_comando TIMESTAMP WITHOUT TIME ZONE NULL;

-- Las funciones devuelven TABLE con la lista de columnas: al cambiar el tipo
-- devuelto hay que eliminarlas antes de volver a crearlas.
DROP FUNCTION IF EXISTS "$esquema$".obtener_comandos_pendientes(INTEGER, INTEGER);
DROP FUNCTION IF EXISTS "$esquema$".marcar_comandos_procesando(BIGINT[]);

CREATE OR REPLACE FUNCTION "$esquema$".obtener_comandos_pendientes(
    p_tamanio_lote INTEGER DEFAULT 50
)
RETURNS TABLE (
    id BIGINT,
    id_comando_registrado INTEGER,
    ruta_comando VARCHAR(2048),
    argumentos TEXT,
    datos_comando JSONB,
    fecha_creacion TIMESTAMP WITHOUT TIME ZONE,
    fecha_leido TIMESTAMP WITHOUT TIME ZONE,
    fecha_ejecucion TIMESTAMP WITHOUT TIME ZONE,
    estado VARCHAR(50),
    mensaje_error TEXT,
    duracion_ms BIGINT,
    intentos INTEGER,
    latido_procesamiento_comando TIMESTAMP WITHOUT TIME ZONE
)
AS $$
BEGIN
    RETURN QUERY
    SELECT
        c.id,
        c.id_comando_registrado,
        c.ruta_comando,
        c.argumentos,
        c.datos_comando,
        c.fecha_creacion,
        c.fecha_leido,
        c.fecha_ejecucion,
        c.estado,
        c.mensaje_error,
        c.duracion_ms,
        c.intentos,
        c.latido_procesamiento_comando
    FROM "$esquema$".per_cola_comandos c
    WHERE c.estado = 'pendiente'
    ORDER BY c.id
    LIMIT p_tamanio_lote;
END;
$$ LANGUAGE plpgsql;

CREATE OR REPLACE FUNCTION "$esquema$".marcar_comandos_procesando(
    p_ids BIGINT[]
)
RETURNS TABLE (
    id BIGINT,
    id_comando_registrado INTEGER,
    ruta_comando VARCHAR(2048),
    argumentos TEXT,
    datos_comando JSONB,
    fecha_creacion TIMESTAMP WITHOUT TIME ZONE,
    fecha_leido TIMESTAMP WITHOUT TIME ZONE,
    fecha_ejecucion TIMESTAMP WITHOUT TIME ZONE,
    estado VARCHAR(50),
    mensaje_error TEXT,
    duracion_ms BIGINT,
    intentos INTEGER,
    latido_procesamiento_comando TIMESTAMP WITHOUT TIME ZONE
)
AS $$
BEGIN
    RETURN QUERY
    WITH tomados AS (
        UPDATE "$esquema$".per_cola_comandos c
        SET estado = 'procesando',
            fecha_leido = NOW(),
            latido_procesamiento_comando = NOW()
        WHERE c.id = ANY(p_ids)
          AND c.estado = 'pendiente'
        RETURNING
            c.id,
            c.id_comando_registrado,
            c.ruta_comando,
            c.argumentos,
            c.datos_comando,
            c.fecha_creacion,
            c.fecha_leido,
            c.fecha_ejecucion,
            c.estado,
            c.mensaje_error,
            c.duracion_ms,
            c.intentos,
            c.latido_procesamiento_comando
    )
    SELECT * FROM tomados;
END;
$$ LANGUAGE plpgsql;

CREATE OR REPLACE PROCEDURE "$esquema$".renovar_latido_procesamiento(
    p_ids BIGINT[]
)
AS $$
BEGIN
    UPDATE "$esquema$".per_cola_comandos
    SET latido_procesamiento_comando = NOW()
    WHERE id = ANY(p_ids)
    AND estado = 'procesando';
END;
$$ LANGUAGE plpgsql;

-- Un motor por esquema: al arrancar, lo que quedó en procesando es de un proceso que ya no existe.
CREATE OR REPLACE FUNCTION "$esquema$".marcar_comandos_interrumpidos_por_reinicio()
RETURNS TABLE (
    id BIGINT,
    id_comando_registrado INTEGER,
    ruta_comando VARCHAR(2048),
    argumentos TEXT,
    datos_comando JSONB,
    fecha_creacion TIMESTAMP WITHOUT TIME ZONE,
    fecha_leido TIMESTAMP WITHOUT TIME ZONE,
    fecha_ejecucion TIMESTAMP WITHOUT TIME ZONE,
    estado VARCHAR(50),
    mensaje_error TEXT,
    duracion_ms BIGINT,
    intentos INTEGER,
    latido_procesamiento_comando TIMESTAMP WITHOUT TIME ZONE
)
AS $$
BEGIN
    RETURN QUERY
    WITH interrumpidos AS (
        UPDATE "$esquema$".per_cola_comandos c
        SET estado = 'fallido',
            mensaje_error = 'Interrumpido: el proceso se reinició durante la ejecución',
            fecha_ejecucion = NOW(),
            intentos = c.intentos + 1
        WHERE c.estado = 'procesando'
        RETURNING
            c.id,
            c.id_comando_registrado,
            c.ruta_comando,
            c.argumentos,
            c.datos_comando,
            c.fecha_creacion,
            c.fecha_leido,
            c.fecha_ejecucion,
            c.estado,
            c.mensaje_error,
            c.duracion_ms,
            c.intentos,
            c.latido_procesamiento_comando
    )
    SELECT * FROM interrumpidos;
END;
$$ LANGUAGE plpgsql;
