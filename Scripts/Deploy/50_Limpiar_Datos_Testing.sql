-- ============================================================
-- LIMPIAR DATOS - SOLO TESTING (RITRAMA2026-TESTING)
-- Elimina TODOS los datos de las tablas de usuario del sistema,
-- conserva el esquema, re-habilita FKs y reinicia identidades.
-- Re-ejecutable.
--
-- USO (local en el server, sesión AnyDesk):
--   sqlcmd -S RITRAMASRV01 -d RITRAMA2026-TESTING -E -C -b -i 50_Limpiar_Datos_Testing.sql
--
-- ADVERTENCIA: borra también usuarios/roles/permisos y datos de negocio.
-- Después de ejecutar, cree el usuario de acceso (admin/admin) con:
--   sqlcmd -S RITRAMASRV01 -d RITRAMA2026-TESTING -E -C -b -i 40_Crear_Usuario_Admin_Default.sql
-- ============================================================

SET NOCOUNT ON;
SET XACT_ABORT ON;
GO

IF DB_NAME() <> N'RITRAMA2026-TESTING'
BEGIN
    RAISERROR(N'ABORTADO: este script solo puede ejecutarse en la base de datos RITRAMA2026-TESTING.', 16, 1);
    RETURN;
END
GO

PRINT 'Iniciando limpieza de datos en ' + DB_NAME() + ' ...';

-- 1. Deshabilitar todas las restricciones de clave foranea
DECLARE @sql NVARCHAR(MAX) = N'';
SELECT @sql += N'ALTER TABLE ' + QUOTENAME(SCHEMA_NAME(schema_id)) + N'.' + QUOTENAME(name)
             + N' NOCHECK CONSTRAINT ALL;' + CHAR(10)
FROM sys.tables
WHERE is_ms_shipped = 0;
EXEC sp_executesql @sql;
GO

SET QUOTED_IDENTIFIER ON;
SET ANSI_NULLS ON;
GO

-- 2. Borrar todos los datos de tablas de usuario
DECLARE @sql NVARCHAR(MAX) = N'';
SELECT @sql += N'DELETE FROM ' + QUOTENAME(SCHEMA_NAME(schema_id)) + N'.' + QUOTENAME(name)
             + N';' + CHAR(10)
FROM sys.tables
WHERE is_ms_shipped = 0;
EXEC sp_executesql @sql;
GO

-- 3. Re-habilitar las restricciones (WITH CHECK valida integridad)
DECLARE @sql NVARCHAR(MAX) = N'';
SELECT @sql += N'ALTER TABLE ' + QUOTENAME(SCHEMA_NAME(schema_id)) + N'.' + QUOTENAME(name)
             + N' WITH CHECK CHECK CONSTRAINT ALL;' + CHAR(10)
FROM sys.tables
WHERE is_ms_shipped = 0;
EXEC sp_executesql @sql;
GO

-- 4. Re-siembrar identidades: la siguiente fila vuelve a ser 1
DECLARE @sql NVARCHAR(MAX) = N'';
SELECT @sql += N'DBCC CHECKIDENT (''' + QUOTENAME(SCHEMA_NAME(t.schema_id)) + N'.' + QUOTENAME(t.name)
             + N''', RESEED, 0);' + CHAR(10)
FROM sys.tables t
JOIN sys.columns c ON c.object_id = t.object_id AND c.is_identity = 1
WHERE t.is_ms_shipped = 0;
IF @sql <> N''
    EXEC sp_executesql @sql;
GO

PRINT 'Limpieza completada en RITRAMA2026-TESTING. Datos eliminados, esquema conservado.';
PRINT 'Ejecute 40_Crear_Usuario_Admin_Default.sql para restaurar el acceso admin/admin.';
GO
