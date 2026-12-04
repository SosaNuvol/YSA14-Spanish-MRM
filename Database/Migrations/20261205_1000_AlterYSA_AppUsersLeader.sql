/*
Migration: 20261205_1000_AlterYSA_AppUsersLeader
Author: Andres Sosa (with Claude)
Date: 2026-12-04
Description: Allows the role Leader in YSA.AppUsers. A Leader can read and edit everything an Admin can, except
  callings: no callings board and no changes to callings or the calling catalog (the API enforces it). Managing
  YSA.AppUsers stays SuperAdmin only. CK_AppUsers_Role changes from ('SuperAdmin', 'Admin', 'Member') to
  ('SuperAdmin', 'Admin', 'Leader', 'Member').
Dependencies:
  20261130_1700_AlterYSA_AppUsersSuperAdmin (CK_AppUsers_Role with SuperAdmin)
Rollback:
  UPDATE [YSA].[AppUsers] SET [Role] = 'Member' WHERE [Role] = 'Leader';
  ALTER TABLE [YSA].[AppUsers] DROP CONSTRAINT [CK_AppUsers_Role];
  ALTER TABLE [YSA].[AppUsers] ADD CONSTRAINT [CK_AppUsers_Role] CHECK ([Role] IN ('SuperAdmin', 'Admin', 'Member'));
  DELETE FROM [dbo].[SchemaVersion] WHERE [MigrationName] = N'20261205_1000_AlterYSA_AppUsersLeader';
Expected impact: one CHECK constraint is replaced. No existing data changes.
*/

SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
SET ANSI_PADDING ON;
SET ANSI_WARNINGS ON;
SET ARITHABORT ON;
SET CONCAT_NULL_YIELDS_NULL ON;
SET NUMERIC_ROUNDABORT OFF;
SET XACT_ABORT ON;
BEGIN TRANSACTION;
BEGIN TRY
    DECLARE @MigrationName NVARCHAR(255) = N'20261205_1000_AlterYSA_AppUsersLeader';
    DECLARE @StartedAt DATETIME2 = SYSUTCDATETIME();

    IF EXISTS (SELECT 1 FROM [dbo].[SchemaVersion] WHERE [MigrationName] = @MigrationName AND [Success] = 1)
    BEGIN
        PRINT 'Migration already applied. Skipping...';
        ROLLBACK TRANSACTION;
        RETURN;
    END;

    IF OBJECT_ID(N'YSA.AppUsers', N'U') IS NULL
        THROW 50001, 'Leader needs YSA.AppUsers (20261130_1600_CreateYSA_Schema).', 1;

    IF EXISTS (SELECT 1 FROM sys.check_constraints WHERE [name] = N'CK_AppUsers_Role'
                 AND [parent_object_id] = OBJECT_ID(N'YSA.AppUsers')
                 AND [definition] NOT LIKE N'%Leader%')
    BEGIN
        ALTER TABLE [YSA].[AppUsers] DROP CONSTRAINT [CK_AppUsers_Role];
        PRINT 'Dropped the old [CK_AppUsers_Role]';
    END;

    IF NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE [name] = N'CK_AppUsers_Role'
                     AND [parent_object_id] = OBJECT_ID(N'YSA.AppUsers'))
    BEGIN
        EXEC sys.sp_executesql N'ALTER TABLE [YSA].[AppUsers] ADD CONSTRAINT [CK_AppUsers_Role] CHECK ([Role] IN (''SuperAdmin'', ''Admin'', ''Leader'', ''Member''));';
        PRINT 'Created [CK_AppUsers_Role] with Leader';
    END;

    INSERT INTO [dbo].[SchemaVersion] ([MigrationName], [Description], [ExecutionTimeMs], [Success])
    VALUES (@MigrationName, N'Allow the Leader role in YSA.AppUsers', DATEDIFF(MILLISECOND, @StartedAt, SYSUTCDATETIME()), 1);

    COMMIT TRANSACTION;
    PRINT 'Migration ' + @MigrationName + ' applied successfully.';
END TRY
BEGIN CATCH
    IF @@TRANCOUNT > 0 ROLLBACK TRANSACTION;
    THROW;
END CATCH;
GO
