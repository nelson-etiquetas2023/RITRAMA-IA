-- Crea/asegura el usuario por defecto para acceso inicial en entornos de prueba.
-- Usuario: admin
-- Clave:   admin
-- Idempotente: no duplica si ya existe; si existe, restablece clave/estado para permitir acceso.
-- Ejecutar local en el server contra la BD destino, por ejemplo:
--   sqlcmd -S RITRAMASRV01 -d RITRAMA2025-TEST -E -C -b -i 40_Crear_Usuario_Admin_Default.sql

SET NOCOUNT ON;
SET XACT_ABORT ON;

-- Hash BCrypt de 'admin' (mismo seed usado por Script_Seguridad.sql)
DECLARE @AdminHash NVARCHAR(255) = N'$2a$11$e0BB0gbczULd8V9g.2QdmuGwbqN0a724OsfLsztc4WWzqDe3.Om0q';

IF NOT EXISTS (SELECT 1 FROM dbo.roles WHERE nombre = N'Admin')
BEGIN
    INSERT INTO dbo.roles (nombre, descripcion, activo)
    VALUES (N'Admin', N'Acceso total al sistema', 1);
END
ELSE
BEGIN
    UPDATE dbo.roles SET activo = 1 WHERE nombre = N'Admin';
END

IF NOT EXISTS (SELECT 1 FROM dbo.usuarios WHERE username = N'admin')
BEGIN
    INSERT INTO dbo.usuarios (username, password_hash, nombre_completo, email, activo, primer_login)
    VALUES (N'admin', @AdminHash, N'Administrador General', N'admin@ritrama.com', 1, 0);
    PRINT 'Usuario admin creado.';
END
ELSE
BEGIN
    UPDATE dbo.usuarios
       SET password_hash = @AdminHash,
           activo = 1,
           primer_login = 0,
           nombre_completo = COALESCE(NULLIF(nombre_completo, N''), N'Administrador General')
     WHERE username = N'admin';
    PRINT 'Usuario admin ya existia; credenciales/estado restablecidos (admin/admin).';
END

DECLARE @UserId INT = (SELECT user_id FROM dbo.usuarios WHERE username = N'admin');
DECLARE @RoleId INT = (SELECT role_id FROM dbo.roles WHERE nombre = N'Admin');

IF @UserId IS NOT NULL AND @RoleId IS NOT NULL
   AND NOT EXISTS (SELECT 1 FROM dbo.usuario_roles WHERE user_id = @UserId AND role_id = @RoleId)
BEGIN
    INSERT INTO dbo.usuario_roles (user_id, role_id) VALUES (@UserId, @RoleId);
END

-- Asegura que el rol Admin tenga todos los permisos existentes
IF @RoleId IS NOT NULL
BEGIN
    INSERT INTO dbo.role_permisos (role_id, permiso_id)
    SELECT @RoleId, p.permiso_id
    FROM dbo.permisos p
    WHERE NOT EXISTS (
        SELECT 1 FROM dbo.role_permisos rp
        WHERE rp.role_id = @RoleId AND rp.permiso_id = p.permiso_id
    );
END

-- Verificacion rapida
SELECT username, activo, primer_login
FROM dbo.usuarios
WHERE username = N'admin';

PRINT 'Listo: puede iniciar sesion con admin / admin.';
GO
