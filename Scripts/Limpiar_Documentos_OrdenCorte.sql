-- ============================================================
-- LIMPIAR LOS DOCUMENTOS DE ORDEN DE CORTE
-- ------------------------------------------------------------
-- Borra los documentos de OC (cabecera + cortes a lo ancho +
-- rollos cortados + configuracion de vueltas + consumo de master)
-- y reinicia el consecutivo de OC en 1000.
--
-- NO toca catalogos (producto, customer, operadores, usuarios...)
-- ni el inventario de materia prima: solo revierte el consumo que
-- las OC habian registrado sobre el.
--
-- El contador de OC vive en control(filter='COC') y guarda el ULTIMO
-- numero entregado, por eso se deja en 999: la proxima OC es la 1000.
--
-- Re-ejecutable. Las tablas _bkp_oc_* guardan una copia de lo borrado;
-- se pueden eliminar cuando ya no se necesiten.
--
-- Uso:
--   sqlcmd -S <servidor> -d <base> -U <usuario> -P <clave> -C -i Scripts\Limpiar_Documentos_OrdenCorte.sql
-- ============================================================

-- La base tiene vistas indizadas / indices sobre columnas calculadas: exigen
-- estas opciones SET en la sesion o cualquier DELETE falla con el error 1934.
SET QUOTED_IDENTIFIER ON;
SET ANSI_NULLS ON;
SET ANSI_PADDING ON;
SET ANSI_WARNINGS ON;
SET ARITHABORT ON;
SET CONCAT_NULL_YIELDS_NULL ON;
SET NUMERIC_ROUNDABORT OFF;
SET NOCOUNT ON;
SET XACT_ABORT ON;

-- Maximo ROLLID (RC*) ya emitido: se calcula ANTES de borrar rolls_details
-- para que el contador 'UC' no reutilice codigos historicos.
DECLARE @maxRC int = ISNULL((
    SELECT MAX(uc) FROM (
        SELECT TRY_CONVERT(int, SUBSTRING(unique_code, 3, LEN(unique_code))) AS uc
        FROM rolls_details WHERE unique_code LIKE 'RC%'
        UNION ALL
        SELECT TRY_CONVERT(int, SUBSTRING(unique_code, 3, LEN(unique_code)))
        FROM RollsInic WHERE unique_code LIKE 'RC%'
    ) t WHERE uc IS NOT NULL), 0);

BEGIN TRY
    BEGIN TRANSACTION;

    -- 0. Respaldo logico (una sola vez por tabla).
    IF OBJECT_ID('_bkp_oc_orden_corte') IS NULL
        SELECT * INTO _bkp_oc_orden_corte FROM orden_corte;

    IF OBJECT_ID('_bkp_oc_cortes') IS NULL
        SELECT * INTO _bkp_oc_cortes FROM Cortes;

    IF OBJECT_ID('_bkp_oc_rolls_details') IS NULL
        SELECT * INTO _bkp_oc_rolls_details FROM rolls_details;

    IF OBJECT_ID('_bkp_oc_vueltas') IS NULL
        SELECT * INTO _bkp_oc_vueltas FROM vueltas;

    IF OBJECT_ID('_bkp_oc_masterdetailsinic') IS NULL
        SELECT * INTO _bkp_oc_masterdetailsinic FROM MasterDetailsInic;

    IF OBJECT_ID('_bkp_oc_masterinic') IS NULL
        SELECT * INTO _bkp_oc_masterinic FROM MasterInic;

    -- 1. Documentos hijos.
    DELETE FROM rolls_details;
    DELETE FROM Cortes;
    DELETE FROM vueltas;
    DELETE FROM MasterDetailsInic;

    -- 2. Cabeceras.
    DELETE FROM orden_corte;

    -- 3. Revertir el consumo denormalizado del inventario de materia prima.
    --    El restante vuelve al largo original y el estado a 'Completo'.
    UPDATE MasterInic
       SET largo_consumido = 0,
           largo_restante  = ISNULL(Lenght, 0),
           estado          = 'Completo',
           documento       = 0,
           doc_oc          = NULL,
           orden_corte     = NULL;

    UPDATE ItemsMateria
       SET largo_consumido = 0,
           largo_restante  = ISNULL(length, 0),
           estado          = 'Completo',
           documento       = 0;

    -- 4. Consecutivo de OC: 999 => la proxima orden es la 1000.
    DELETE FROM control WHERE filter = 'COC';
    INSERT INTO control (filter, par1) VALUES ('COC', '999');

    -- 5. Consecutivo de ROLLID (RC*): el etiquetado exige la fila 'UC'.
    --    Se conserva el maximo historico para no reutilizar codigos.
    DELETE FROM control WHERE filter = 'UC';
    INSERT INTO control (filter, par1) VALUES ('UC', CONVERT(nvarchar(30), @maxRC));

    COMMIT TRANSACTION;
END TRY
BEGIN CATCH
    IF @@TRANCOUNT > 0
        ROLLBACK TRANSACTION;
    THROW;
END CATCH;

-- 6. Verificacion.
SELECT 'orden_corte' AS tabla, COUNT(*) AS filas FROM orden_corte
UNION ALL SELECT 'Cortes', COUNT(*) FROM Cortes
UNION ALL SELECT 'rolls_details', COUNT(*) FROM rolls_details
UNION ALL SELECT 'vueltas', COUNT(*) FROM vueltas
UNION ALL SELECT 'MasterDetailsInic', COUNT(*) FROM MasterDetailsInic;

SELECT filter, par1 FROM control WHERE filter IN ('COC', 'UC') ORDER BY filter;
