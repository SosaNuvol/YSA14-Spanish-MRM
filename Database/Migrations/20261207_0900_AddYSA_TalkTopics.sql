/*
Migration: 20261207_0900_AddYSA_TalkTopics
Author: Andres Sosa (with Claude)
Date: 2026-12-07
Description: Talk topics for the talk tracker. The bishopric keeps a list of topics (a title and a longer description,
  usually with links to talks and scriptures) and assigns one to a talk; the page can send it to the speaker by
  WhatsApp.
  YSA.TalkTopics       - one row per topic: Title (required) and Description (plain text; the page turns http(s)
                         links into clickable links and never renders it as HTML). Proxy prefix YSTT.
  YSA.Talks.TalkTopicId - new NULL int, FK_Talks_TalkTopics. YSA.Talks.Topic stays: it keeps the title as it was
                         when the topic was assigned (and the free-text topic for talks without one).
Dependencies:
  20261203_1700_AddYSA_Talks (YSA.Talks)
Rollback:
  DROP INDEX [IX_Talks_TalkTopicId] ON [YSA].[Talks];
  ALTER TABLE [YSA].[Talks] DROP CONSTRAINT [FK_Talks_TalkTopics];
  ALTER TABLE [YSA].[Talks] DROP COLUMN [TalkTopicId];
  DROP TABLE [YSA].[TalkTopics];
  DELETE FROM [dbo].[SchemaVersion] WHERE [MigrationName] = N'20261207_0900_AddYSA_TalkTopics';
Expected impact: one new empty table; one new NULL column, a foreign key and a filtered index on YSA.Talks. No
  existing data changes.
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
    DECLARE @MigrationName NVARCHAR(255) = N'20261207_0900_AddYSA_TalkTopics';
    DECLARE @StartedAt DATETIME2 = SYSUTCDATETIME();

    IF EXISTS (SELECT 1 FROM [dbo].[SchemaVersion] WHERE [MigrationName] = @MigrationName AND [Success] = 1)
    BEGIN
        PRINT 'Migration already applied. Skipping...';
        ROLLBACK TRANSACTION;
        RETURN;
    END;

    IF OBJECT_ID(N'YSA.Talks', N'U') IS NULL
        THROW 50001, 'Talk topics need YSA.Talks (20261203_1700_AddYSA_Talks).', 1;

    IF OBJECT_ID(N'YSA.TalkTopics', N'U') IS NULL
    BEGIN
        CREATE TABLE [YSA].[TalkTopics]
        (
            [TalkTopicID] [int] IDENTITY(1,1) NOT NULL,
            [Proxy] [varchar](100) NOT NULL,
            [PartKey] [varchar](6) NOT NULL,
            [Title] [nvarchar](200) NOT NULL,
            -- Plain text, with line breaks and links (http/https). The page shows the links as clickable links.
            [Description] [nvarchar](4000) NULL,
            [IsActive]     [bit]               NOT NULL CONSTRAINT [DF_TalkTopics_IsActive]     DEFAULT ((1)),
            [IsDeleted]    [bit]               NOT NULL CONSTRAINT [DF_TalkTopics_IsDeleted]    DEFAULT ((0)),
            [ModifiedDate] [datetimeoffset](7) NOT NULL CONSTRAINT [DF_TalkTopics_ModifiedDate] DEFAULT (SYSDATETIMEOFFSET()),
            [ModifiedById] [uniqueidentifier]  NOT NULL CONSTRAINT [DF_TalkTopics_ModifiedById] DEFAULT ('E6872B58-52B2-415C-A32B-45805F95A70A'),
            [CreatedDate]  [datetimeoffset](7) NOT NULL CONSTRAINT [DF_TalkTopics_CreatedDate]  DEFAULT (SYSDATETIMEOFFSET()),
            [CreatedById]  [uniqueidentifier]  NOT NULL CONSTRAINT [DF_TalkTopics_CreatedById]  DEFAULT ('E6872B58-52B2-415C-A32B-45805F95A70A'),
            [DEX_ROW_TS]   [datetimeoffset](7) NOT NULL CONSTRAINT [DF_TalkTopics_DEX_ROW_TS]   DEFAULT (SYSDATETIMEOFFSET()),
            CONSTRAINT [PK_TalkTopics] PRIMARY KEY CLUSTERED ([TalkTopicID] ASC),
            CONSTRAINT [UQ_TalkTopics_Proxy] UNIQUE ([Proxy])
        );
        PRINT 'Created [YSA].[TalkTopics]';
    END;

    IF COL_LENGTH(N'YSA.Talks', N'TalkTopicId') IS NULL
    BEGIN
        ALTER TABLE [YSA].[Talks] ADD [TalkTopicId] [int] NULL;
        PRINT 'Added [YSA].[Talks].[TalkTopicId]';
    END;

    -- These reference a column added in this batch, so they go through sp_executesql.
    IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE [name] = N'FK_Talks_TalkTopics' AND [parent_object_id] = OBJECT_ID(N'YSA.Talks'))
        EXEC sys.sp_executesql N'ALTER TABLE [YSA].[Talks] ADD CONSTRAINT [FK_Talks_TalkTopics]
            FOREIGN KEY ([TalkTopicId]) REFERENCES [YSA].[TalkTopics] ([TalkTopicID]);';

    IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE [object_id] = OBJECT_ID(N'YSA.Talks') AND [name] = N'IX_Talks_TalkTopicId')
        EXEC sys.sp_executesql N'CREATE NONCLUSTERED INDEX [IX_Talks_TalkTopicId] ON [YSA].[Talks] ([TalkTopicId], [TalkDate])
            WHERE [IsActive] = 1 AND [TalkTopicId] IS NOT NULL;';

    INSERT INTO [dbo].[SchemaVersion] ([MigrationName], [Description], [ExecutionTimeMs], [Success])
    VALUES (@MigrationName, N'Add YSA.TalkTopics and YSA.Talks.TalkTopicId (talk topics)', DATEDIFF(MILLISECOND, @StartedAt, SYSUTCDATETIME()), 1);

    COMMIT TRANSACTION;
    PRINT 'Migration ' + @MigrationName + ' applied successfully.';
END TRY
BEGIN CATCH
    IF @@TRANCOUNT > 0 ROLLBACK TRANSACTION;
    THROW;
END CATCH;
GO
