/*
Migration: 20261227_1600_AlterYSA_CallingsNoReply
Author: Andres Sosa (with Claude)
Date: 2026-12-27
Description: The callings board gets a "Sin respuesta" (Unresponsive) bucket for people the bishopric can not reach
  or who do not answer. YSA.Callings.Stage may now be 'noreply' (CK_Callings_Stage is recreated with it).
  The column stays varchar(10), so the key is 'noreply'.
Dependencies:
  20261130_1610_AddYSA_Boards (YSA.Callings)
Rollback:
  UPDATE [YSA].[Callings] SET [Stage] = 'approved' WHERE [Stage] = 'noreply';
  ALTER TABLE [YSA].[Callings] DROP CONSTRAINT [CK_Callings_Stage];
  ALTER TABLE [YSA].[Callings] ADD CONSTRAINT [CK_Callings_Stage] CHECK ([Stage] IN ('proposed', 'approved', 'extended', 'accepted', 'sustained', 'setapart'));
  DELETE FROM [dbo].[SchemaVersion] WHERE [MigrationName] = N'20261227_1600_AlterYSA_CallingsNoReply';
Expected impact: the CHECK constraint on YSA.Callings.Stage is replaced by one that also allows 'noreply'. No rows change.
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
    DECLARE @MigrationName NVARCHAR(255) = N'20261227_1600_AlterYSA_CallingsNoReply';
    DECLARE @StartedAt DATETIME2 = SYSUTCDATETIME();

    IF EXISTS (SELECT 1 FROM [dbo].[SchemaVersion] WHERE [MigrationName] = @MigrationName AND [Success] = 1)
    BEGIN
        PRINT 'Migration already applied. Skipping...';
        ROLLBACK TRANSACTION;
        RETURN;
    END;

    IF OBJECT_ID(N'YSA.Callings', N'U') IS NULL
        THROW 50001, 'Callings no-reply stage needs 20261130_1610_AddYSA_Boards.', 1;

    IF EXISTS (SELECT 1 FROM sys.check_constraints WHERE [name] = N'CK_Callings_Stage' AND [parent_object_id] = OBJECT_ID(N'YSA.Callings'))
    BEGIN
        ALTER TABLE [YSA].[Callings] DROP CONSTRAINT [CK_Callings_Stage];
        PRINT 'Dropped [CK_Callings_Stage]';
    END;
    ALTER TABLE [YSA].[Callings] ADD CONSTRAINT [CK_Callings_Stage]
        CHECK ([Stage] IN ('proposed', 'approved', 'extended', 'accepted', 'sustained', 'setapart', 'noreply'));
    PRINT 'Added [CK_Callings_Stage] with noreply';

    INSERT INTO [dbo].[SchemaVersion] ([MigrationName], [Description], [ExecutionTimeMs], [Success])
    VALUES (@MigrationName, N'Callings board: Sin respuesta (noreply) stage in CK_Callings_Stage', DATEDIFF(MILLISECOND, @StartedAt, SYSUTCDATETIME()), 1);
    COMMIT TRANSACTION;
    PRINT 'Migration ' + @MigrationName + ' applied successfully.';
END TRY
BEGIN CATCH
    IF @@TRANCOUNT > 0 ROLLBACK TRANSACTION;
    THROW;
END CATCH;
GO
