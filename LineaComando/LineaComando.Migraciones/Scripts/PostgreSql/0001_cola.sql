-- Migracion 0001: esquema de la cola de comandos (PostgreSQL).
-- Copia fiel de InicializadorEsquemaPostgres.InicializarAsync, salvo que los
-- nombres calificados usan la variable $esquema$ y el esquema se crea fuera.

CREATE TABLE IF NOT EXISTS "$esquema$".per_comandos_registrados (
    id SERIAL PRIMARY KEY,
    ruta_comando VARCHAR(2048) NOT NULL UNIQUE,
    descripcion TEXT NULL,
    activo BOOLEAN NOT NULL DEFAULT true,
    creado_en TIMESTAMP WITHOUT TIME ZONE NOT NULL DEFAULT NOW(),
    actualizado_en TIMESTAMP WITHOUT TIME ZONE NULL
);

CREATE INDEX IF NOT EXISTS idx_per_comandos_registrados_ruta
    ON "$esquema$".per_comandos_registrados(ruta_comando);

CREATE INDEX IF NOT EXISTS idx_per_comandos_registrados_activo
    ON "$esquema$".per_comandos_registrados(activo);

CREATE TABLE IF NOT EXISTS "$esquema$".per_cola_comandos_estados (
    estado VARCHAR(50) PRIMARY KEY,
    descripcion VARCHAR(200) NOT NULL
);

INSERT INTO "$esquema$".per_cola_comandos_estados (estado, descripcion)
VALUES
    ('pendiente', 'Comando registrado y pendiente de tomar.'),
    ('procesando', 'Comando tomado por un worker.'),
    ('completado', 'Comando ejecutado correctamente.'),
    ('fallido', 'Comando terminado con error.')
ON CONFLICT (estado) DO UPDATE
SET descripcion = EXCLUDED.descripcion;

CREATE TABLE IF NOT EXISTS "$esquema$".per_cola_comandos (
    id BIGSERIAL PRIMARY KEY,
    id_comando_registrado INTEGER NOT NULL,
    ruta_comando VARCHAR(2048) NOT NULL,
    argumentos TEXT NULL,
    datos_comando JSONB NULL,
    fecha_creacion TIMESTAMP WITHOUT TIME ZONE NOT NULL DEFAULT NOW(),
    fecha_leido TIMESTAMP WITHOUT TIME ZONE NULL,
    fecha_ejecucion TIMESTAMP WITHOUT TIME ZONE NULL,
    estado VARCHAR(50) NOT NULL DEFAULT 'pendiente',
    mensaje_error TEXT NULL,
    duracion_ms BIGINT NULL,
    intentos INTEGER NOT NULL DEFAULT 0,

    CONSTRAINT fk_per_cola_comandos_comando_registrado
        FOREIGN KEY (id_comando_registrado)
        REFERENCES "$esquema$".per_comandos_registrados(id)
        ON DELETE NO ACTION,

    CONSTRAINT fk_per_cola_comandos_estado
        FOREIGN KEY (estado)
        REFERENCES "$esquema$".per_cola_comandos_estados(estado)
        ON DELETE NO ACTION
);

CREATE INDEX IF NOT EXISTS idx_per_cola_comandos_estado
    ON "$esquema$".per_cola_comandos(estado);

CREATE INDEX IF NOT EXISTS idx_per_cola_comandos_fecha_creacion
    ON "$esquema$".per_cola_comandos(fecha_creacion);

CREATE INDEX IF NOT EXISTS idx_per_cola_comandos_fecha_leido
    ON "$esquema$".per_cola_comandos(fecha_leido)
    WHERE fecha_leido IS NOT NULL;

CREATE INDEX IF NOT EXISTS idx_per_cola_comandos_pendientes
    ON "$esquema$".per_cola_comandos(id, fecha_creacion)
    WHERE estado = 'pendiente' AND fecha_leido IS NULL;

CREATE TABLE IF NOT EXISTS "$esquema$".per_cola_comandos_resultados (
    comando_id BIGINT PRIMARY KEY,
    tipo VARCHAR(200) NOT NULL,
    version_resultado INTEGER NOT NULL,
    formato VARCHAR(100) NOT NULL,
    payload TEXT NULL,
    ruta_payload TEXT NULL,
    creado_en TIMESTAMP WITHOUT TIME ZONE NOT NULL DEFAULT NOW(),

    CONSTRAINT fk_per_cola_comandos_resultados_comando
        FOREIGN KEY (comando_id)
        REFERENCES "$esquema$".per_cola_comandos(id)
        ON DELETE CASCADE,

    CONSTRAINT ck_per_cola_comandos_resultados_payload_o_ruta
        CHECK (
            (payload IS NOT NULL AND ruta_payload IS NULL)
            OR
            (payload IS NULL AND ruta_payload IS NOT NULL)
        )
);

CREATE INDEX IF NOT EXISTS idx_per_cola_comandos_resultados_tipo_version
    ON "$esquema$".per_cola_comandos_resultados(tipo, version_resultado);

CREATE OR REPLACE FUNCTION "$esquema$".obtener_comandos_pendientes(
    p_tamanio_lote INTEGER DEFAULT 50,
    p_timeout_milisegundos INTEGER DEFAULT 300000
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
    intentos INTEGER
)
AS $$
DECLARE
    v_timeout_timestamp TIMESTAMP WITHOUT TIME ZONE;
BEGIN
    v_timeout_timestamp := NOW() - (p_timeout_milisegundos || ' milliseconds')::INTERVAL;

    RETURN QUERY
    SELECT c.*
    FROM "$esquema$".per_cola_comandos c
    WHERE (
        (c.fecha_leido IS NULL AND c.estado = 'pendiente')
        OR
        (c.estado = 'procesando' AND c.fecha_leido < v_timeout_timestamp)
    )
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
    intentos INTEGER
)
AS $$
BEGIN
    UPDATE "$esquema$".per_cola_comandos c
    SET fecha_leido = NOW(),
        estado = 'procesando'
    WHERE c.id = ANY(p_ids);

    RETURN QUERY SELECT c.* FROM "$esquema$".per_cola_comandos c WHERE c.id = ANY(p_ids);
END;
$$ LANGUAGE plpgsql;

CREATE OR REPLACE PROCEDURE "$esquema$".actualizar_fecha_leido(
    p_ids BIGINT[]
)
AS $$
BEGIN
    UPDATE "$esquema$".per_cola_comandos
    SET fecha_leido = NOW()
    WHERE id = ANY(p_ids)
    AND fecha_leido IS NULL;
END;
$$ LANGUAGE plpgsql;
