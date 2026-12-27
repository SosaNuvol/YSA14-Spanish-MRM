/*
Migration: 20261227_1700_AddYSA_CallingHistory
Author: Andres Sosa (with Claude)
Date: 2026-12-27
Description: Calling cards get an "unresponsive" flag and a history.
  YSA.Callings.IsUnresponsive (bit, default 0) and UnresponsiveDate (date): the card is marked "Sin respuesta"
  (we can not reach the person, or they do not answer) while it stays in its column, before or instead of moving it
  to the Sin respuesta bucket.
  YSA.CallingHistory: one row per event on a card (created, stage change, flagged/unflagged, completed, released,
  reopened, deleted), with the stage before and after, and who did it (ByEmail, and CreatedById = their
  YSA.AppUsers.UserKey). The API writes it on every save; cards from before this migration have no rows here, so the
  page shows their creation from YSA.Callings.CreatedDate/CreatedById and says older changes were not recorded.
Dependencies:
  20261227_1600_AlterYSA_CallingsNoReply (the noreply stage)
Rollback:
  DROP TABLE [YSA].[CallingHistory];
  ALTER TABLE [YSA].[Callings] DROP CONSTRAINT [DF_Callings_IsUnresponsive];
  ALTER TABLE [YSA].[Callings] DROP COLUMN [IsUnresponsive], [UnresponsiveDate];
  DELETE FROM [dbo].[SchemaVersion] WHERE [MigrationName] = N'20261227_1700_AddYSA_CallingHistory';
Expected impact: two new columns on YSA.Callings (no card flagged) and a new empty table. No existing rows change.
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
    DECLARE @MigrationName NVARCHAR(255) = N'20261227_1700_AddYSA_CallingHistory';
    DECLARE @StartedAt DATETIME2 = SYSUTCDATETIME();

    IF EXISTS (SELECT 1 FROM [dbo].[SchemaVersion] WHERE [MigrationName] = @MigrationName AND [Success] = 1)
    BEGIN
        PRINT 'Migration already applied. Skipping...';
        ROLLBACK TRANSACTION;
        RETURN;
    END;

    IF NOT EXISTS (SELECT 1 FROM [dbo].[SchemaVersion] WHERE [MigrationName] = N'20261227_1600_AlterYSA_CallingsNoReply' AND [Success] = 1)
        THROW 50001, 'Calling history needs 20261227_1600_AlterYSA_CallingsNoReply.', 1;

    IF COL_LENGTH(N'YSA.Callings', N'IsUnresponsive') IS NULL
    BEGIN
        ALTER TABLE [YSA].[Callings] ADD [IsUnresponsive] [bit] NOT NULL CONSTRAINT [DF_Callings_IsUnresponsive] DEFAULT ((0));
        PRINT 'Added [YSA].[Callings].[IsUnresponsive]';
    END;
    IF COL_LENGTH(N'YSA.Callings', N'UnresponsiveDate') IS NULL
    BEGIN
        ALTER TABLE [YSA].[Callings] ADD [UnresponsiveDate] [date] NULL;
        PRINT 'Added [YSA].[Callings].[UnresponsiveDate]';
    END;

    IF OBJECT_ID(N'YSA.CallingHistory', N'U') IS NULL
    BEGIN
        CREATE TABLE [YSA].[CallingHistory]
        (
            [CallingHistoryID] [int] IDENTITY(1,1) NOT NULL,
            [CallingId] [int] NOT NULL,
            -- created, stage (moved to another column), flagged / unflagged (Sin respuesta), completed, released,
            -- reopened (taken back from done), deleted.
            [Action] [varchar](12) NOT NULL,
            -- The stage before and after (YSA.Callings.Stage values). For created, only ToStage.
            [FromStage] [varchar](10) NULL,
            [ToStage] [varchar](10) NULL,
            -- Who did it, as they signed in. CreatedById is their YSA.AppUsers.UserKey when they have one.
            [ByEmail] [nvarchar](256) NULL,
            [IsActive]     [bit]               NOT NULL CONSTRAINT [DF_CallingHistory_IsActive]     DEFAULT ((1)),
            [IsDeleted]    [bit]               NOT NULL CONSTRAINT [DF_CallingHistory_IsDeleted]    DEFAULT ((0)),
            [ModifiedDate] [datetimeoffset](7) NOT NULL CONSTRAINT [DF_CallingHistory_ModifiedDate] DEFAULT (SYSDATETIMEOFFSET()),
            [ModifiedById] [uniqueidentifier]  NOT NULL CONSTRAINT [DF_CallingHistory_ModifiedById] DEFAULT ('E6872B58-52B2-415C-A32B-45805F95A70A'),
            [CreatedDate]  [datetimeoffset](7) NOT NULL CONSTRAINT [DF_CallingHistory_CreatedDate]  DEFAULT (SYSDATETIMEOFFSET()),
            [CreatedById]  [uniqueidentifier]  NOT NULL CONSTRAINT [DF_CallingHistory_CreatedById]  DEFAULT ('E6872B58-52B2-415C-A32B-45805F95A70A'),
            [DEX_ROW_TS]   [datetimeoffset](7) NOT NULL CONSTRAINT [DF_CallingHistory_DEX_ROW_TS]   DEFAULT (SYSDATETIMEOFFSET()),
            CONSTRAINT [PK_CallingHistory] PRIMARY KEY CLUSTERED ([CallingHistoryID] ASC),
            CONSTRAINT [FK_CallingHistory_Callings] FOREIGN KEY ([CallingId]) REFERENCES [YSA].[Callings] ([CallingID]),
            CONSTRAINT [CK_CallingHistory_Action] CHECK ([Action] IN ('created', 'stage', 'flagged', 'unflagged', 'completed', 'released', 'reopened', 'deleted'))
        );
        CREATE NONCLUSTERED INDEX [IX_CallingHistory_CallingId] ON [YSA].[CallingHistory] ([CallingId]) INCLUDE ([CreatedDate]);
        PRINT 'Created [YSA].[CallingHistory]';
    END;

    INSERT INTO [dbo].[SchemaVersion] ([MigrationName], [Description], [ExecutionTimeMs], [Success])
    VALUES (@MigrationName, N'Calling cards: YSA.Callings.IsUnresponsive, UnresponsiveDate; YSA.CallingHistory', DATEDIFF(MILLISECOND, @StartedAt, SYSUTCDATETIME()), 1);
    COMMIT TRANSACTION;
    PRINT 'Migration ' + @MigrationName + ' applied successfully.';
END TRY
BEGIN CATCH
    IF @@TRANCOUNT > 0 ROLLBACK TRANSACTION;
    THROW;
END CATCH;
GO
