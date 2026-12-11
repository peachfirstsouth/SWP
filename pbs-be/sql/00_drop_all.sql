-- ============================================================================
-- Phantom Barber (PBS) - XÓA TOÀN BỘ bảng + khóa ngoại trong database hiện tại.
-- NGUY HIỂM: mất hết dữ liệu. Chỉ chạy trên DB local/dev, sau đó chạy lại 01, 02, 03.
-- ============================================================================
SET NOCOUNT ON;
DECLARE @sql NVARCHAR(MAX) = N'';

SELECT @sql += N'ALTER TABLE ' + QUOTENAME(OBJECT_SCHEMA_NAME(parent_object_id)) + N'.' + QUOTENAME(OBJECT_NAME(parent_object_id))
             + N' DROP CONSTRAINT ' + QUOTENAME(name) + N';' + CHAR(10)
FROM sys.foreign_keys;
EXEC sys.sp_executesql @sql;

SET @sql = N'';
SELECT @sql += N'DROP TABLE ' + QUOTENAME(SCHEMA_NAME(schema_id)) + N'.' + QUOTENAME(name) + N';' + CHAR(10)
FROM sys.tables;
EXEC sys.sp_executesql @sql;

PRINT N'Đã xóa toàn bộ bảng.';
GO
