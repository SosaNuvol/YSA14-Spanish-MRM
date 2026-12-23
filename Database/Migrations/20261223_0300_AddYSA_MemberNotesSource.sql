/*
Migration: 20261223_0300_AddYSA_MemberNotesSource
Author: Andres Sosa (with Claude)
Date: 2026-12-23
Description: Lets the bishop's Markdown notes kept outside the app (one file per member per interview day, under
  D:\CodeBaseYSA14\YYYYMM\YYYYMMDD\<Full Name>.md) be synced into YSA.MemberNotes again and again, one way, by
  Database/Scripts/import/Sync-MemberNotes.ps1.
  YSA.MemberNotes.SourceFile  - new NULL column. The file's path relative to the notes folder (YYYYMM\YYYYMMDD\Name.md)
                                for a note that came from a file; NULL for every note written in the app. The sync
                                only ever reads or changes rows where it is set.
  YSA.MemberNotes.SourceHash  - new NULL column. SHA2_256 of the file's text (UTF-16) when the sync last read it, so
                                the sync knows whether the file changed since.
  YSA.MemberNotes.SyncedBodyHash - new NULL column. SHA2_256 of Body as the sync last wrote it. When the file changes the
                                sync updates the note only while HASHBYTES(Body) still equals it, so an edit made in the
                                app is never overwritten (it is reported as a conflict instead).
Dependencies:
  20261208_1500_AddYSA_MemberNotes (YSA.MemberNotes)
Rollback:
  DROP INDEX [UX_MemberNotes_SourceFile] ON [YSA].[MemberNotes];
  ALTER TABLE [YSA].[MemberNotes] DROP COLUMN [SyncedBodyHash];
  ALTER TABLE [YSA].[MemberNotes] DROP COLUMN [SourceHash];
  ALTER TABLE [YSA].[MemberNotes] DROP COLUMN [SourceFile];
  DELETE FROM [dbo].[SchemaVersion] WHERE [MigrationName] = N'20261223_0300_AddYSA_MemberNotesSource';
  (Synced notes stay as ordinary notes; delete them first with
   DELETE FROM [YSA].[MemberNotes] WHERE [SourceFile] IS NOT NULL; if they should go too.)
Expected impact: three new NULL columns and one filtered unique index on YSA.MemberNotes. No existing data changes.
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
    DECLARE @MigrationName NVARCHAR(255) = N'20261223_0300_AddYSA_MemberNotesSource';
    DECLARE @StartedAt DATETIME2 = SYSUTCDATETIME();

    IF EXISTS (SELECT 1 FROM [dbo].[SchemaVersion] WHERE [MigrationName] = @MigrationName AND [Success] = 1)
    BEGIN
        PRINT 'Migration already applied. Skipping...';
        ROLLBACK TRANSACTION;
        RETURN;
    END;

    IF OBJECT_ID(N'YSA.MemberNotes', N'U') IS NULL
        THROW 50001, 'Synced notes need YSA.MemberNotes (20261208_1500_AddYSA_MemberNotes).', 1;

    IF COL_LENGTH(N'YSA.MemberNotes', N'SourceFile') IS NULL
    BEGIN
        ALTER TABLE [YSA].[MemberNotes] ADD [SourceFile] [nvarchar](400) NULL;
        PRINT 'Added [YSA].[MemberNotes].[SourceFile]';
    END;

    IF COL_LENGTH(N'YSA.MemberNotes', N'SourceHash') IS NULL
    BEGIN
        ALTER TABLE [YSA].[MemberNotes] ADD [SourceHash] [varbinary](32) NULL;
        PRINT 'Added [YSA].[MemberNotes].[SourceHash]';
    END;

    IF COL_LENGTH(N'YSA.MemberNotes', N'SyncedBodyHash') IS NULL
    BEGIN
        ALTER TABLE [YSA].[MemberNotes] ADD [SyncedBodyHash] [varbinary](32) NULL;
        PRINT 'Added [YSA].[MemberNotes].[SyncedBodyHash]';
    END;

    -- One active note per file. Through sp_executesql: the column may have been added in this batch.
    IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE [object_id] = OBJECT_ID(N'YSA.MemberNotes') AND [name] = N'UX_MemberNotes_SourceFile')
        EXEC sys.sp_executesql N'CREATE UNIQUE NONCLUSTERED INDEX [UX_MemberNotes_SourceFile] ON [YSA].[MemberNotes] ([SourceFile]) WHERE [SourceFile] IS NOT NULL AND [IsActive] = 1;';

    INSERT INTO [dbo].[SchemaVersion] ([MigrationName], [Description], [ExecutionTimeMs], [Success])
    VALUES (@MigrationName, N'Add YSA.MemberNotes SourceFile, SourceHash and SyncedBodyHash for notes synced from Markdown files', DATEDIFF(MILLISECOND, @StartedAt, SYSUTCDATETIME()), 1);

    COMMIT TRANSACTION;
    PRINT 'Migration ' + @MigrationName + ' applied successfully.';
END TRY
BEGIN CATCH
    IF @@TRANCOUNT > 0 ROLLBACK TRANSACTION;
    THROW;
END CATCH;
GO
