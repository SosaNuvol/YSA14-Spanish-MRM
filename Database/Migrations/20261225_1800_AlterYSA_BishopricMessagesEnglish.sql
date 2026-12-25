/*
Migration: 20261225_1800_AlterYSA_BishopricMessagesEnglish
Author: Andres Sosa (with Claude)
Date: 2026-12-25
Description: An optional English version of each bishopric message.
  YSA.BishopricMessages.TitleEn, BodyEn - the English title and Markdown text. NULL: the message is in Spanish only.
                          Both or neither (CK_BishopricMessages_English). Title and Body stay the Spanish version,
                          which the link's preview card uses.
Dependencies:
  20261225_1600_AddYSA_BishopricMessages (YSA.BishopricMessages)
Rollback:
  ALTER TABLE [YSA].[BishopricMessages] DROP CONSTRAINT [CK_BishopricMessages_English];
  ALTER TABLE [YSA].[BishopricMessages] DROP COLUMN [TitleEn], [BodyEn];
  DELETE FROM [dbo].[SchemaVersion] WHERE [MigrationName] = N'20261225_1800_AlterYSA_BishopricMessagesEnglish';
Expected impact: two new NULL columns on a small table. No existing data changes.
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
    DECLARE @MigrationName NVARCHAR(255) = N'20261225_1800_AlterYSA_BishopricMessagesEnglish';
    DECLARE @StartedAt DATETIME2 = SYSUTCDATETIME();

    IF EXISTS (SELECT 1 FROM [dbo].[SchemaVersion] WHERE [MigrationName] = @MigrationName AND [Success] = 1)
    BEGIN
        PRINT 'Migration already applied. Skipping...';
        ROLLBACK TRANSACTION;
        RETURN;
    END;

    IF OBJECT_ID(N'YSA.BishopricMessages', N'U') IS NULL
        THROW 50001, 'The English version needs YSA.BishopricMessages (20261225_1600_AddYSA_BishopricMessages).', 1;

    IF COL_LENGTH(N'YSA.BishopricMessages', N'TitleEn') IS NULL
    BEGIN
        -- The English title; NULL: no English version.
        ALTER TABLE [YSA].[BishopricMessages] ADD [TitleEn] [nvarchar](200) NULL;
        PRINT 'Added [YSA].[BishopricMessages].[TitleEn]';
    END;

    IF COL_LENGTH(N'YSA.BishopricMessages', N'BodyEn') IS NULL
    BEGIN
        -- The English text, Markdown like Body; NULL: no English version.
        ALTER TABLE [YSA].[BishopricMessages] ADD [BodyEn] [nvarchar](max) NULL;
        PRINT 'Added [YSA].[BishopricMessages].[BodyEn]';
    END;

    IF NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE [name] = N'CK_BishopricMessages_English')
        EXEC (N'ALTER TABLE [YSA].[BishopricMessages] ADD CONSTRAINT [CK_BishopricMessages_English]
            CHECK (([TitleEn] IS NULL AND [BodyEn] IS NULL) OR ([TitleEn] IS NOT NULL AND [BodyEn] IS NOT NULL));');

    INSERT INTO [dbo].[SchemaVersion] ([MigrationName], [Description], [ExecutionTimeMs], [Success])
    VALUES (@MigrationName, N'Add an optional English version to YSA.BishopricMessages (TitleEn, BodyEn)', DATEDIFF(MILLISECOND, @StartedAt, SYSUTCDATETIME()), 1);

    COMMIT TRANSACTION;
    PRINT 'Migration ' + @MigrationName + ' applied successfully.';
END TRY
BEGIN CATCH
    IF @@TRANCOUNT > 0 ROLLBACK TRANSACTION;
    THROW;
END CATCH;
GO
