/*
Migration: 20261212_1400_AlterYSA_TalksConfirmed
Author: Andres Sosa (with Claude)
Date: 2026-12-12
Description: A talk can be marked confirmed (the speaker said yes), and a confirmed talk says whether it is the first or
  the second talk of that Sunday, so the sacrament meeting program puts the speaker in the right place.
  YSA.Talks.Status         - CK_Talks_Status adds 'confirmed' (assigned, confirmed, given, declined).
  YSA.Talks.Part           - CK_Talks_Part now also allows 'first' and 'second' for kinds talk and youth (prayers keep
                             opening and closing).
  CK_Talks_ConfirmedPart   - a confirmed talk (kind talk or youth) must say first or second.
  UX_Talks_ConfirmedPart   - one confirmed person per Sunday and part (one first talk, one second talk, one opening
                             and one closing prayer).
  YSA.vwSpeakerStats       - NextAssignedDate and NextAssignedPrayerDate count confirmed as well as assigned.
Dependencies:
  20261204_2000_AlterYSA_TalksPrayers (YSA.Talks.Part, CK_Talks_Part, YSA.vwSpeakerStats)
Rollback:
  DROP INDEX [UX_Talks_ConfirmedPart] ON [YSA].[Talks];
  ALTER TABLE [YSA].[Talks] DROP CONSTRAINT [CK_Talks_ConfirmedPart];
  UPDATE [YSA].[Talks] SET [Status] = 'assigned' WHERE [Status] = 'confirmed';
  UPDATE [YSA].[Talks] SET [Part] = NULL WHERE [Part] IN ('first', 'second');
  Re-create CK_Talks_Status and CK_Talks_Part as in 20261203_1700_AddYSA_Talks and 20261204_2000_AlterYSA_TalksPrayers;
  re-run the view text from 20261204_2000_AlterYSA_TalksPrayers;
  DELETE FROM [dbo].[SchemaVersion] WHERE [MigrationName] = N'20261212_1400_AlterYSA_TalksConfirmed';
Expected impact: two CHECK constraints widened, one CHECK constraint and one filtered unique index added on YSA.Talks;
  the view keeps its columns. No existing data changes (no row is confirmed or has first/second yet).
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
    DECLARE @MigrationName NVARCHAR(255) = N'20261212_1400_AlterYSA_TalksConfirmed';
    DECLARE @StartedAt DATETIME2 = SYSUTCDATETIME();

    IF EXISTS (SELECT 1 FROM [dbo].[SchemaVersion] WHERE [MigrationName] = @MigrationName AND [Success] = 1)
    BEGIN
        PRINT 'Migration already applied. Skipping...';
        ROLLBACK TRANSACTION;
        RETURN;
    END;

    IF COL_LENGTH(N'YSA.Talks', N'Part') IS NULL
        THROW 50001, 'Confirmed talks need YSA.Talks.Part (20261204_2000_AlterYSA_TalksPrayers).', 1;

    -- Status: add 'confirmed'.
    IF EXISTS (SELECT 1 FROM sys.check_constraints WHERE [name] = N'CK_Talks_Status' AND [parent_object_id] = OBJECT_ID(N'YSA.Talks')
               AND [definition] NOT LIKE N'%confirmed%')
    BEGIN
        ALTER TABLE [YSA].[Talks] DROP CONSTRAINT [CK_Talks_Status];
        PRINT 'Dropped old [CK_Talks_Status]';
    END;
    IF NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE [name] = N'CK_Talks_Status' AND [parent_object_id] = OBJECT_ID(N'YSA.Talks'))
    BEGIN
        ALTER TABLE [YSA].[Talks] ADD CONSTRAINT [CK_Talks_Status]
            CHECK ([Status] IN ('assigned', 'confirmed', 'given', 'declined'));
        PRINT 'Created [CK_Talks_Status] with confirmed';
    END;

    -- Part: prayers opening/closing (as before); talks and youth speakers first/second.
    IF EXISTS (SELECT 1 FROM sys.check_constraints WHERE [name] = N'CK_Talks_Part' AND [parent_object_id] = OBJECT_ID(N'YSA.Talks')
               AND [definition] NOT LIKE N'%second%')
    BEGIN
        ALTER TABLE [YSA].[Talks] DROP CONSTRAINT [CK_Talks_Part];
        PRINT 'Dropped old [CK_Talks_Part]';
    END;
    IF NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE [name] = N'CK_Talks_Part' AND [parent_object_id] = OBJECT_ID(N'YSA.Talks'))
    BEGIN
        ALTER TABLE [YSA].[Talks] ADD CONSTRAINT [CK_Talks_Part]
            CHECK ([Part] IS NULL
                   OR ([Kind] = 'prayer' AND [Part] IN ('opening', 'closing'))
                   OR ([Kind] IN ('talk', 'youth') AND [Part] IN ('first', 'second')));
        PRINT 'Created [CK_Talks_Part] with first and second';
    END;

    -- A confirmed talk says whether it is the first or the second one.
    IF NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE [name] = N'CK_Talks_ConfirmedPart' AND [parent_object_id] = OBJECT_ID(N'YSA.Talks'))
    BEGIN
        ALTER TABLE [YSA].[Talks] ADD CONSTRAINT [CK_Talks_ConfirmedPart]
            CHECK ([Status] <> 'confirmed' OR [Kind] NOT IN ('talk', 'youth') OR [Part] IS NOT NULL);
        PRINT 'Created [CK_Talks_ConfirmedPart]';
    END;

    -- One confirmed person per Sunday and part.
    IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE [object_id] = OBJECT_ID(N'YSA.Talks') AND [name] = N'UX_Talks_ConfirmedPart')
    BEGIN
        CREATE UNIQUE NONCLUSTERED INDEX [UX_Talks_ConfirmedPart] ON [YSA].[Talks] ([TalkDate], [Part])
            WHERE [IsActive] = 1 AND [Status] = 'confirmed' AND [Part] IS NOT NULL;
        PRINT 'Created [UX_Talks_ConfirmedPart]';
    END;

    EXEC sys.sp_executesql N'CREATE OR ALTER VIEW [YSA].[vwSpeakerStats]
AS
-- Per active member: when they last spoke or prayed, and how often lately. Talks of kind talk and youth count as
-- talks; prayers are counted separately; testimonies are tracked but not counted. Only given ones count; declined
-- never do. The next assigned talk or prayer counts assigned and confirmed ones. Read model for the talk and prayer
-- suggestions (admins only).
SELECT
    m.[MemberID],
    m.[Proxy]                                                                          AS [MemberProxy],
    MAX(CASE WHEN t.[Status] = ''given'' AND t.[Kind] IN (''talk'', ''youth'') THEN t.[TalkDate] END) AS [LastTalkDate],
    SUM(CASE WHEN t.[Status] = ''given'' AND t.[Kind] IN (''talk'', ''youth'')
              AND t.[TalkDate] >= DATEADD(MONTH, -12, CAST(SYSDATETIME() AS date)) THEN 1 ELSE 0 END) AS [TalksLast12Months],
    MAX(CASE WHEN t.[Status] = ''given'' AND t.[Kind] = ''prayer'' THEN t.[TalkDate] END)            AS [LastPrayerDate],
    MIN(CASE WHEN t.[Status] IN (''assigned'', ''confirmed'') AND t.[Kind] <> ''prayer''
              AND t.[TalkDate] >= CAST(SYSDATETIME() AS date) THEN t.[TalkDate] END)               AS [NextAssignedDate],
    SUM(CASE WHEN t.[Status] = ''given'' AND t.[Kind] = ''prayer''
              AND t.[TalkDate] >= DATEADD(MONTH, -12, CAST(SYSDATETIME() AS date)) THEN 1 ELSE 0 END) AS [PrayersLast12Months],
    MIN(CASE WHEN t.[Status] IN (''assigned'', ''confirmed'') AND t.[Kind] = ''prayer''
              AND t.[TalkDate] >= CAST(SYSDATETIME() AS date) THEN t.[TalkDate] END)               AS [NextAssignedPrayerDate]
FROM [YSA].[Members] m
LEFT JOIN [YSA].[Talks] t ON t.[MemberId] = m.[MemberID] AND t.[IsActive] = 1
WHERE m.[IsActive] = 1
GROUP BY m.[MemberID], m.[Proxy];';
    PRINT 'Altered [YSA].[vwSpeakerStats]';

    INSERT INTO [dbo].[SchemaVersion] ([MigrationName], [Description], [ExecutionTimeMs], [Success])
    VALUES (@MigrationName, N'Confirmed talks: status confirmed, first/second talk part', DATEDIFF(MILLISECOND, @StartedAt, SYSUTCDATETIME()), 1);

    COMMIT TRANSACTION;
    PRINT 'Migration ' + @MigrationName + ' applied successfully.';
END TRY
BEGIN CATCH
    IF @@TRANCOUNT > 0 ROLLBACK TRANSACTION;
    THROW;
END CATCH;
GO
