-- Migracion 0002: esquema event-driven (SQL Server).
-- Copia fiel de InicializadorEsquemaEventDrivenSqlServer.InicializarAsync, salvo
-- que los nombres calificados usan la variable $esquema$ y el esquema se crea fuera.

IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'per_tipos_evento' AND schema_id = SCHEMA_ID(N'$esquema$'))
BEGIN
    CREATE TABLE [$esquema$].per_tipos_evento (
        id INT IDENTITY(1,1) PRIMARY KEY,
        codigo NVARCHAR(255) NOT NULL UNIQUE,
        nombre NVARCHAR(255) NOT NULL,
        descripcion NVARCHAR(2048) NULL,
        activo INT NOT NULL DEFAULT 1,
        creado_en DATETIME2 NOT NULL DEFAULT GETDATE()
    );

    CREATE INDEX idx_per_tipos_evento_codigo
        ON [$esquema$].per_tipos_evento(codigo);

    CREATE INDEX idx_per_tipos_evento_activo
        ON [$esquema$].per_tipos_evento(activo);
END
GO

IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'per_manejadores_evento' AND schema_id = SCHEMA_ID(N'$esquema$'))
BEGIN
    CREATE TABLE [$esquema$].per_manejadores_evento (
        id INT IDENTITY(1,1) PRIMARY KEY,
        codigo NVARCHAR(255) NOT NULL UNIQUE,
        nombre NVARCHAR(255) NOT NULL,
        descripcion NVARCHAR(2048) NULL,
        id_comando_registrado INT NOT NULL,
        ruta_comando NVARCHAR(2048) NOT NULL,
        argumentos_comando NVARCHAR(2048) NULL,
        activo INT NOT NULL DEFAULT 1,
        creado_en DATETIME2 NOT NULL DEFAULT GETDATE(),

        CONSTRAINT fk_manejador_comando
            FOREIGN KEY (id_comando_registrado)
            REFERENCES [$esquema$].per_comandos_registrados(id)
            ON DELETE NO ACTION
    );

    CREATE INDEX idx_per_manejadores_evento_codigo
        ON [$esquema$].per_manejadores_evento(codigo);

    CREATE INDEX idx_per_manejadores_evento_activo
        ON [$esquema$].per_manejadores_evento(activo);

    CREATE INDEX idx_per_manejadores_evento_comando
        ON [$esquema$].per_manejadores_evento(id_comando_registrado);
END
GO

IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'per_disparadores_manejador' AND schema_id = SCHEMA_ID(N'$esquema$'))
BEGIN
    CREATE TABLE [$esquema$].per_disparadores_manejador (
        id INT IDENTITY(1,1) PRIMARY KEY,
        codigo NVARCHAR(255) NOT NULL UNIQUE,
        manejador_evento_id INT NOT NULL,
        modo_disparo NVARCHAR(50) NOT NULL DEFAULT 'Evento',
        tipo_evento_id INT NULL,
        expresion NVARCHAR(255) NULL,
        activo INT NOT NULL DEFAULT 1,
        prioridad INT NOT NULL DEFAULT 0,
        creado_en DATETIME2 NOT NULL DEFAULT GETDATE(),
        ultima_ejecucion DATETIME2 NULL,

        CONSTRAINT fk_disparador_manejador
            FOREIGN KEY (manejador_evento_id)
            REFERENCES [$esquema$].per_manejadores_evento(id)
            ON DELETE CASCADE,

        CONSTRAINT fk_disparador_tipo_evento
            FOREIGN KEY (tipo_evento_id)
            REFERENCES [$esquema$].per_tipos_evento(id)
            ON DELETE CASCADE,

        CONSTRAINT chk_modo_disparo
            CHECK (modo_disparo IN ('Evento', 'Programado')),

        CONSTRAINT chk_disparador_valido
            CHECK (
                (modo_disparo = 'Evento' AND tipo_evento_id IS NOT NULL) OR
                (modo_disparo = 'Programado' AND expresion IS NOT NULL)
            )
    );

    CREATE INDEX idx_per_disparadores_manejador_evento_id
        ON [$esquema$].per_disparadores_manejador(manejador_evento_id);

    CREATE INDEX idx_disparadores_tipo_evento
        ON [$esquema$].per_disparadores_manejador(tipo_evento_id)
        WHERE tipo_evento_id IS NOT NULL;

    CREATE INDEX idx_disparadores_modo
        ON [$esquema$].per_disparadores_manejador(modo_disparo, activo);

    CREATE INDEX idx_disparadores_programados
        ON [$esquema$].per_disparadores_manejador(modo_disparo, activo, expresion)
        WHERE modo_disparo = 'Programado';
END
GO

IF NOT EXISTS (
    SELECT 1 FROM sys.columns
    WHERE object_id = OBJECT_ID(N'[$esquema$].per_disparadores_manejador')
    AND name = 'codigo'
)
BEGIN
    ALTER TABLE [$esquema$].per_disparadores_manejador
    ADD codigo NVARCHAR(255) NOT NULL UNIQUE;
END
GO

IF NOT EXISTS (
    SELECT 1 FROM sys.columns
    WHERE object_id = OBJECT_ID(N'[$esquema$].per_disparadores_manejador')
    AND name = 'ultima_ejecucion'
)
BEGIN
    ALTER TABLE [$esquema$].per_disparadores_manejador
    ADD ultima_ejecucion DATETIME2 NULL;
END
GO

IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'per_eventos_outbox' AND schema_id = SCHEMA_ID(N'$esquema$'))
BEGIN
    CREATE TABLE [$esquema$].per_eventos_outbox (
        id BIGINT IDENTITY(1,1) PRIMARY KEY,
        codigo_tipo_evento NVARCHAR(255) NOT NULL,
        agregado_id BIGINT NULL,
        datos_evento NVARCHAR(MAX) NOT NULL,
        creado_en DATETIME2 NOT NULL DEFAULT GETDATE(),
        procesado_en DATETIME2 NULL
    );

    CREATE INDEX idx_per_eventos_outbox_tipo
        ON [$esquema$].per_eventos_outbox(codigo_tipo_evento);

    CREATE INDEX idx_per_eventos_outbox_procesado
        ON [$esquema$].per_eventos_outbox(procesado_en)
        WHERE procesado_en IS NULL;

    CREATE INDEX idx_per_eventos_outbox_creado
        ON [$esquema$].per_eventos_outbox(creado_en);

    CREATE INDEX idx_per_eventos_outbox_pendientes
        ON [$esquema$].per_eventos_outbox(codigo_tipo_evento, creado_en)
        WHERE procesado_en IS NULL;
END
GO

CREATE OR ALTER FUNCTION [$esquema$].obtener_eventos_pendientes(
    @tamanio_lote INT = 50
)
RETURNS TABLE
AS
RETURN
    SELECT TOP (@tamanio_lote)
        id,
        codigo_tipo_evento,
        agregado_id,
        datos_evento,
        creado_en,
        procesado_en
    FROM [$esquema$].per_eventos_outbox
    WHERE procesado_en IS NULL
    ORDER BY creado_en;
GO
