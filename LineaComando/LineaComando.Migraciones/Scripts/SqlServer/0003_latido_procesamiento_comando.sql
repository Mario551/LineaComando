-- Migracion 0003: latido de procesamiento de comandos (SQL Server).
-- Anade la marca de latido y adapta las rutinas de la cola para que un comando
-- abandonado no se vuelva a ejecutar. Los nombres calificados usan $esquema$.

IF NOT EXISTS (
    SELECT 1 FROM sys.columns
    WHERE object_id = OBJECT_ID(N'[$esquema$].per_cola_comandos')
    AND name = 'latido_procesamiento_comando'
)
BEGIN
    ALTER TABLE [$esquema$].per_cola_comandos
    ADD latido_procesamiento_comando DATETIME2 NULL;
END
GO

IF OBJECT_ID(N'[$esquema$].obtener_comandos_pendientes', N'IF') IS NOT NULL
    DROP FUNCTION [$esquema$].obtener_comandos_pendientes;
GO

CREATE FUNCTION [$esquema$].obtener_comandos_pendientes(
    @tamanio_lote INT = 50
)
RETURNS TABLE
AS
RETURN
    SELECT TOP (@tamanio_lote)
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
    FROM [$esquema$].per_cola_comandos c
    WHERE c.estado = 'pendiente'
    ORDER BY c.id;
GO

CREATE OR ALTER PROCEDURE [$esquema$].marcar_comandos_procesando
    @ids NVARCHAR(MAX)
AS
BEGIN
    SET NOCOUNT ON;

    DECLARE @IdTable TABLE (id BIGINT);

    INSERT INTO @IdTable (id)
    SELECT CAST(value AS BIGINT)
    FROM STRING_SPLIT(@ids, ',');

    UPDATE c
    SET fecha_leido = GETDATE(),
        estado = 'procesando',
        latido_procesamiento_comando = GETDATE()
    OUTPUT inserted.id,
           inserted.id_comando_registrado,
           inserted.ruta_comando,
           inserted.argumentos,
           inserted.datos_comando,
           inserted.fecha_creacion,
           inserted.fecha_leido,
           inserted.fecha_ejecucion,
           inserted.estado,
           inserted.mensaje_error,
           inserted.duracion_ms,
           inserted.intentos,
           inserted.latido_procesamiento_comando
    FROM [$esquema$].per_cola_comandos c
    INNER JOIN @IdTable t ON c.id = t.id
    WHERE c.estado = 'pendiente';
END
GO

CREATE OR ALTER PROCEDURE [$esquema$].renovar_latido_procesamiento
    @ids NVARCHAR(MAX)
AS
BEGIN
    SET NOCOUNT ON;

    DECLARE @IdTable TABLE (id BIGINT);

    INSERT INTO @IdTable (id)
    SELECT CAST(value AS BIGINT)
    FROM STRING_SPLIT(@ids, ',');

    UPDATE c
    SET latido_procesamiento_comando = GETDATE()
    FROM [$esquema$].per_cola_comandos c
    INNER JOIN @IdTable t ON c.id = t.id
    WHERE c.estado = 'procesando';
END
GO

CREATE OR ALTER PROCEDURE [$esquema$].marcar_comandos_abandonados_fallidos
    @plazo_milisegundos INT
AS
BEGIN
    SET NOCOUNT ON;

    UPDATE c
    SET estado = 'fallido',
        mensaje_error = N'Abandonado: sin latido de procesamiento durante más de '
            + CAST(@plazo_milisegundos / 60000 AS NVARCHAR(20)) + N' minutos',
        fecha_ejecucion = GETDATE(),
        intentos = c.intentos + 1
    OUTPUT inserted.id,
           inserted.id_comando_registrado,
           inserted.ruta_comando,
           inserted.argumentos,
           inserted.datos_comando,
           inserted.fecha_creacion,
           inserted.fecha_leido,
           inserted.fecha_ejecucion,
           inserted.estado,
           inserted.mensaje_error,
           inserted.duracion_ms,
           inserted.intentos,
           inserted.latido_procesamiento_comando
    FROM [$esquema$].per_cola_comandos c
    WHERE c.estado = 'procesando'
      AND COALESCE(c.latido_procesamiento_comando, c.fecha_leido)
          < DATEADD(MILLISECOND, -@plazo_milisegundos, GETDATE());
END
GO

CREATE OR ALTER FUNCTION [$esquema$].obtener_proximo_vencimiento_procesamiento(
    @plazo_milisegundos INT
)
RETURNS DATETIME2
AS
BEGIN
    RETURN (
        SELECT MIN(DATEADD(
                   MILLISECOND,
                   @plazo_milisegundos,
                   COALESCE(c.latido_procesamiento_comando, c.fecha_leido)))
        FROM [$esquema$].per_cola_comandos c
        WHERE c.estado = 'procesando'
          AND COALESCE(c.latido_procesamiento_comando, c.fecha_leido)
              >= DATEADD(MILLISECOND, -@plazo_milisegundos, GETDATE())
    );
END
GO
