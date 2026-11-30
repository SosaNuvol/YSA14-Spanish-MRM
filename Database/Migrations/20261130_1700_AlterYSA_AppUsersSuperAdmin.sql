/*
Migration: 20261130_1700_AlterYSA_AppUsersSuperAdmin
Author: Andres Sosa (with Claude)
Date: 2026-11-30
Description: Allows the role SuperAdmin in YSA.AppUsers. A SuperAdmin has every Admin right (read and edit
  everything) and is the only role that may manage YSA.AppUsers (who is an admin). CK_AppUsers_Role changes from
  ('Admin', 'Member') to ('SuperAdmin', 'Admin', 'Member').
Dependencies:
  20261130_1600_CreateYSA_Schema (YSA.AppUsers)
Rollback:
  UPDATE [YSA].[AppUsers] SET [Role] = 'Admin' WHERE [Role] = 'SuperAdmin';
  ALTER TABLE [YSA].[AppUsers] DROP CONSTRAINT [CK_AppUsers_Role];
  ALTER TABLE [YSA].[AppUsers] ADD CONSTRAINT [CK_AppUsers_Role] CHECK ([Role] IN ('Admin', 'Member'));
  DELETE FROM [dbo].[SchemaVersion] WHERE [MigrationName] = N'20261130_1700_AlterYSA_AppUsersSuperAdmin';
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
    DECLARE @MigrationName NVARCHAR(255) = N'20261130_1700_AlterYSA_AppUsersSuperAdmin';
    DECLARE @StartedAt DATETIME2 = SYSUTCDATETIME();

    IF EXISTS (SELECT 1 FROM [dbo].[SchemaVersion] WHERE [MigrationName] = @MigrationName AND [Success] = 1)
    BEGIN
        PRINT 'Migration already applied. Skipping...';
        ROLLBACK TRANSACTION;
        RETURN;
    END;

    IF OBJECT_ID(N'YSA.AppUsers', N'U') IS NULL
        THROW 50001, 'SuperAdmin needs YSA.AppUsers (20261130_1600_CreateYSA_Schema).', 1;

    IF EXISTS (SELECT 1 FROM sys.check_constraints WHERE [name] = N'CK_AppUsers_Role'
                 AND [parent_object_id] = OBJECT_ID(N'YSA.AppUsers')
                 AND [definition] NOT LIKE N'%SuperAdmin%')
    BEGIN
        ALTER TABLE [YSA].[AppUsers] DROP CONSTRAINT [CK_AppUsers_Role];
        PRINT 'Dropped the old [CK_AppUsers_Role]';
    END;

    IF NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE [name] = N'CK_AppUsers_Role'
                     AND [parent_object_id] = OBJECT_ID(N'YSA.AppUsers'))
    BEGIN
        EXEC sys.sp_executesql N'ALTER TABLE [YSA].[AppUsers] ADD CONSTRAINT [CK_AppUsers_Role] CHECK ([Role] IN (''SuperAdmin'', ''Admin'', ''Member''));';
        PRINT 'Created [CK_AppUsers_Role] with SuperAdmin';
    END;

    INSERT INTO [dbo].[SchemaVersion] ([MigrationName], [Description], [ExecutionTimeMs], [Success])
    VALUES (@MigrationName, N'Allow the SuperAdmin role in YSA.AppUsers', DATEDIFF(MILLISECOND, @StartedAt, SYSUTCDATETIME()), 1);

    COMMIT TRANSACTION;
    PRINT 'Migration ' + @MigrationName + ' applied successfully.';
END TRY
BEGIN CATCH
    IF @@TRANCOUNT > 0 ROLLBACK TRANSACTION;
    THROW;
END CATCH;
GO
