/*
Migration: 20261204_2000_AlterYSA_TalksPrayers
Author: Andres Sosa (with Claude)
Date: 2026-12-04
Description: Prayer tracker, built on the talk tracker (prayers are YSA.Talks rows of kind 'prayer').
  YSA.Talks.Part          - new NULL varchar(10): 'opening' (invocation) or 'closing' (benediction); prayers only
                            (CK_Talks_Part).
  YSA.vwSpeakerStats      - adds PrayersLast12Months and NextAssignedPrayerDate. NextAssignedDate now counts talks
                            only (talk, youth, testimony), so a prayer assignment no longer hides someone from the
                            talk suggestions.
Dependencies:
  20261203_1700_AddYSA_Talks (YSA.Talks, YSA.vwSpeakerStats)
Rollback:
  Re-run the view text from 20261203_1700_AddYSA_Talks;
  ALTER TABLE [YSA].[Talks] DROP CONSTRAINT [CK_Talks_Part];
  ALTER TABLE [YSA].[Talks] DROP COLUMN [Part];
  DELETE FROM [dbo].[SchemaVersion] WHERE [MigrationName] = N'20261204_2000_AlterYSA_TalksPrayers';
Expected impact: one new NULL column and one CHECK constraint on YSA.Talks; the view gains two columns. No existing
  data changes.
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
    DECLARE @MigrationName NVARCHAR(255) = N'20261204_2000_AlterYSA_TalksPrayers';
    DECLARE @StartedAt DATETIME2 = SYSUTCDATETIME();

    IF EXISTS (SELECT 1 FROM [dbo].[SchemaVersion] WHERE [MigrationName] = @MigrationName AND [Success] = 1)
    BEGIN
        PRINT 'Migration already applied. Skipping...';
        ROLLBACK TRANSACTION;
        RETURN;
    END;

    IF OBJECT_ID(N'YSA.Talks', N'U') IS NULL
        THROW 50001, 'The prayer tracker needs YSA.Talks (20261203_1700_AddYSA_Talks).', 1;

    IF COL_LENGTH(N'YSA.Talks', N'Part') IS NULL
    BEGIN
        ALTER TABLE [YSA].[Talks] ADD [Part] [varchar](10) NULL;
        PRINT 'Added [YSA].[Talks].[Part]';
    END;

    -- The constraint references a column added in this batch, so it goes through sp_executesql.
    IF NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE [name] = N'CK_Talks_Part' AND [parent_object_id] = OBJECT_ID(N'YSA.Talks'))
        EXEC sys.sp_executesql N'ALTER TABLE [YSA].[Talks] ADD CONSTRAINT [CK_Talks_Part]
            CHECK ([Part] IS NULL OR ([Kind] = ''prayer'' AND [Part] IN (''opening'', ''closing'')));';

    EXEC sys.sp_executesql N'CREATE OR ALTER VIEW [YSA].[vwSpeakerStats]
AS
-- Per active member: when they last spoke or prayed, and how often lately. Talks of kind talk and youth count as
-- talks; prayers are counted separately; testimonies are tracked but not counted. Only given ones count; declined
-- never do. Read model for the talk and prayer suggestions (admins only).
SELECT
    m.[MemberID],
    m.[Proxy]                                                                          AS [MemberProxy],
    MAX(CASE WHEN t.[Status] = ''given'' AND t.[Kind] IN (''talk'', ''youth'') THEN t.[TalkDate] END) AS [LastTalkDate],
    SUM(CASE WHEN t.[Status] = ''given'' AND t.[Kind] IN (''talk'', ''youth'')
              AND t.[TalkDate] >= DATEADD(MONTH, -12, CAST(SYSDATETIME() AS date)) THEN 1 ELSE 0 END) AS [TalksLast12Months],
    MAX(CASE WHEN t.[Status] = ''given'' AND t.[Kind] = ''prayer'' THEN t.[TalkDate] END)            AS [LastPrayerDate],
    MIN(CASE WHEN t.[Status] = ''assigned'' AND t.[Kind] <> ''prayer''
              AND t.[TalkDate] >= CAST(SYSDATETIME() AS date) THEN t.[TalkDate] END)               AS [NextAssignedDate],
    SUM(CASE WHEN t.[Status] = ''given'' AND t.[Kind] = ''prayer''
              AND t.[TalkDate] >= DATEADD(MONTH, -12, CAST(SYSDATETIME() AS date)) THEN 1 ELSE 0 END) AS [PrayersLast12Months],
    MIN(CASE WHEN t.[Status] = ''assigned'' AND t.[Kind] = ''prayer''
              AND t.[TalkDate] >= CAST(SYSDATETIME() AS date) THEN t.[TalkDate] END)               AS [NextAssignedPrayerDate]
FROM [YSA].[Members] m
LEFT JOIN [YSA].[Talks] t ON t.[MemberId] = m.[MemberID] AND t.[IsActive] = 1
WHERE m.[IsActive] = 1
GROUP BY m.[MemberID], m.[Proxy];';
    PRINT 'Altered [YSA].[vwSpeakerStats]';

    INSERT INTO [dbo].[SchemaVersion] ([MigrationName], [Description], [ExecutionTimeMs], [Success])
    VALUES (@MigrationName, N'Prayer tracker: YSA.Talks.Part and prayer stats in YSA.vwSpeakerStats', DATEDIFF(MILLISECOND, @StartedAt, SYSUTCDATETIME()), 1);

    COMMIT TRANSACTION;
    PRINT 'Migration ' + @MigrationName + ' applied successfully.';
END TRY
BEGIN CATCH
    IF @@TRANCOUNT > 0 ROLLBACK TRANSACTION;
    THROW;
END CATCH;
GO
