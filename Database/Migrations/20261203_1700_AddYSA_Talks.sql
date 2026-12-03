/*
Migration: 20261203_1700_AddYSA_Talks
Author: Andres Sosa (with Claude)
Date: 2026-12-03
Description: Sacrament meeting talk tracker, so the bishopric can see who has spoken and give others a turn.
  YSA.Talks            - one row per assignment: who (a member, or a name for a visitor), date, kind, topic,
                         status (assigned, given, declined) and notes. Proxy prefix YSTK.
  YSA.vwSpeakerStats   - per active member: last talk given and how many in the last 12 months (kinds talk and
                         youth; testimonies and prayers are tracked but not counted), last prayer, and the next
                         assigned date. Read model for the speaker suggestions. Admins only, like YSA.Talks.
Dependencies:
  20261130_1600_CreateYSA_Schema (YSA.Members)
Rollback:
  DROP VIEW [YSA].[vwSpeakerStats];
  DROP TABLE [YSA].[Talks];
  DELETE FROM [dbo].[SchemaVersion] WHERE [MigrationName] = N'20261203_1700_AddYSA_Talks';
Expected impact: one new empty table and one new view. No existing data changes.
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
    DECLARE @MigrationName NVARCHAR(255) = N'20261203_1700_AddYSA_Talks';
    DECLARE @StartedAt DATETIME2 = SYSUTCDATETIME();

    IF EXISTS (SELECT 1 FROM [dbo].[SchemaVersion] WHERE [MigrationName] = @MigrationName AND [Success] = 1)
    BEGIN
        PRINT 'Migration already applied. Skipping...';
        ROLLBACK TRANSACTION;
        RETURN;
    END;

    IF OBJECT_ID(N'YSA.Members', N'U') IS NULL
        THROW 50001, 'Talks need YSA.Members (20261130_1600_CreateYSA_Schema).', 1;

    IF OBJECT_ID(N'YSA.Talks', N'U') IS NULL
    BEGIN
        CREATE TABLE [YSA].[Talks]
        (
            [TalkID] [int] IDENTITY(1,1) NOT NULL,
            [MemberId] [int] NULL,
            [Proxy] [varchar](100) NOT NULL,
            [PartKey] [varchar](6) NOT NULL,
            -- Name to show when the speaker is not in YSA.Members (a visitor, a high councilor).
            [PersonName] [nvarchar](200) NULL,
            [TalkDate] [date] NOT NULL,
            -- talk, youth (youth speaker), testimony, prayer.
            [Kind] [varchar](10) NOT NULL CONSTRAINT [DF_Talks_Kind] DEFAULT ('talk'),
            [Topic] [nvarchar](200) NULL,
            -- assigned, given, declined.
            [Status] [varchar](10) NOT NULL CONSTRAINT [DF_Talks_Status] DEFAULT ('assigned'),
            [Notes] [nvarchar](2000) NULL,
            [IsActive]     [bit]               NOT NULL CONSTRAINT [DF_Talks_IsActive]     DEFAULT ((1)),
            [IsDeleted]    [bit]               NOT NULL CONSTRAINT [DF_Talks_IsDeleted]    DEFAULT ((0)),
            [ModifiedDate] [datetimeoffset](7) NOT NULL CONSTRAINT [DF_Talks_ModifiedDate] DEFAULT (SYSDATETIMEOFFSET()),
            [ModifiedById] [uniqueidentifier]  NOT NULL CONSTRAINT [DF_Talks_ModifiedById] DEFAULT ('E6872B58-52B2-415C-A32B-45805F95A70A'),
            [CreatedDate]  [datetimeoffset](7) NOT NULL CONSTRAINT [DF_Talks_CreatedDate]  DEFAULT (SYSDATETIMEOFFSET()),
            [CreatedById]  [uniqueidentifier]  NOT NULL CONSTRAINT [DF_Talks_CreatedById]  DEFAULT ('E6872B58-52B2-415C-A32B-45805F95A70A'),
            [DEX_ROW_TS]   [datetimeoffset](7) NOT NULL CONSTRAINT [DF_Talks_DEX_ROW_TS]   DEFAULT (SYSDATETIMEOFFSET()),
            CONSTRAINT [PK_Talks] PRIMARY KEY CLUSTERED ([TalkID] ASC),
            CONSTRAINT [FK_Talks_Members] FOREIGN KEY ([MemberId]) REFERENCES [YSA].[Members] ([MemberID]),
            CONSTRAINT [UQ_Talks_Proxy] UNIQUE ([Proxy]),
            CONSTRAINT [CK_Talks_Kind] CHECK ([Kind] IN ('talk', 'youth', 'testimony', 'prayer')),
            CONSTRAINT [CK_Talks_Status] CHECK ([Status] IN ('assigned', 'given', 'declined')),
            CONSTRAINT [CK_Talks_Person] CHECK ([MemberId] IS NOT NULL OR [PersonName] IS NOT NULL)
        );
        PRINT 'Created [YSA].[Talks]';
    END;

    IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE [object_id] = OBJECT_ID(N'YSA.Talks') AND [name] = N'IX_Talks_MemberId')
        CREATE NONCLUSTERED INDEX [IX_Talks_MemberId] ON [YSA].[Talks] ([MemberId], [TalkDate]) INCLUDE ([Kind], [Status]) WHERE [IsActive] = 1 AND [MemberId] IS NOT NULL;

    IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE [object_id] = OBJECT_ID(N'YSA.Talks') AND [name] = N'IX_Talks_TalkDate')
        CREATE NONCLUSTERED INDEX [IX_Talks_TalkDate] ON [YSA].[Talks] ([TalkDate] DESC) WHERE [IsActive] = 1;

    EXEC sys.sp_executesql N'CREATE OR ALTER VIEW [YSA].[vwSpeakerStats]
AS
-- Per active member: when they last spoke and how often lately. Talks of kind talk and youth count as talks;
-- testimonies and prayers are tracked but not counted. Read model for the speaker suggestions (admins only).
SELECT
    m.[MemberID],
    m.[Proxy]                                                                          AS [MemberProxy],
    MAX(CASE WHEN t.[Status] = ''given'' AND t.[Kind] IN (''talk'', ''youth'') THEN t.[TalkDate] END) AS [LastTalkDate],
    SUM(CASE WHEN t.[Status] = ''given'' AND t.[Kind] IN (''talk'', ''youth'')
              AND t.[TalkDate] >= DATEADD(MONTH, -12, CAST(SYSDATETIME() AS date)) THEN 1 ELSE 0 END) AS [TalksLast12Months],
    MAX(CASE WHEN t.[Status] = ''given'' AND t.[Kind] = ''prayer'' THEN t.[TalkDate] END)            AS [LastPrayerDate],
    MIN(CASE WHEN t.[Status] = ''assigned'' AND t.[TalkDate] >= CAST(SYSDATETIME() AS date) THEN t.[TalkDate] END) AS [NextAssignedDate]
FROM [YSA].[Members] m
LEFT JOIN [YSA].[Talks] t ON t.[MemberId] = m.[MemberID] AND t.[IsActive] = 1
WHERE m.[IsActive] = 1
GROUP BY m.[MemberID], m.[Proxy];';
    PRINT 'Created or altered [YSA].[vwSpeakerStats]';

    INSERT INTO [dbo].[SchemaVersion] ([MigrationName], [Description], [ExecutionTimeMs], [Success])
    VALUES (@MigrationName, N'Add YSA.Talks and YSA.vwSpeakerStats (talk tracker)', DATEDIFF(MILLISECOND, @StartedAt, SYSUTCDATETIME()), 1);

    COMMIT TRANSACTION;
    PRINT 'Migration ' + @MigrationName + ' applied successfully.';
END TRY
BEGIN CATCH
    IF @@TRANCOUNT > 0 ROLLBACK TRANSACTION;
    THROW;
END CATCH;
GO
