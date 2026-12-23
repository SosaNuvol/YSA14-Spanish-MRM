/*
Migration: 20261223_1500_AddYSA_MemberFollowUps
Author: Andres Sosa (with Claude)
Date: 2026-12-23
Description: A member's follow up ("Seguimiento"): what the bishopric still has to do with that member, so the
  counselors can take the follow-up appointments. One per member, like goals.
  YSA.MemberNotes.Kind  - new kind 'followup': one per member, with MemberId and no AppointmentId. The bishop and the
                          counselors (every SuperAdmin) read and change it (GET/PUT /api/member-followups); never
                          secretaries, Leaders or the member. Database/Scripts/import/Sync-MemberNotes.ps1 adds the
                          lines under "## Follow Up" in the bishop's Markdown files.
Dependencies:
  20261211_0900_AddYSA_MemberGoals (CK_MemberNotes_Kind with goals)
Rollback:
  DELETE FROM [YSA].[MemberNotes] WHERE [Kind] = 'followup';
  DROP INDEX [UX_MemberNotes_FollowUp] ON [YSA].[MemberNotes];
  ALTER TABLE [YSA].[MemberNotes] DROP CONSTRAINT [CK_MemberNotes_Kind];
  ALTER TABLE [YSA].[MemberNotes] ADD CONSTRAINT [CK_MemberNotes_Kind] CHECK (([Kind] IN ('profile', 'note', 'goals') AND [MemberId] IS NOT NULL AND [AppointmentId] IS NULL)
      OR ([Kind] = 'appointment' AND [MemberId] IS NULL AND [AppointmentId] IS NOT NULL));
  DELETE FROM [dbo].[SchemaVersion] WHERE [MigrationName] = N'20261223_1500_AddYSA_MemberFollowUps';
Expected impact: the Kind check allows 'followup'; one filtered unique index. No existing data changes.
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
    DECLARE @MigrationName NVARCHAR(255) = N'20261223_1500_AddYSA_MemberFollowUps';
    DECLARE @StartedAt DATETIME2 = SYSUTCDATETIME();

    IF EXISTS (SELECT 1 FROM [dbo].[SchemaVersion] WHERE [MigrationName] = @MigrationName AND [Success] = 1)
    BEGIN
        PRINT 'Migration already applied. Skipping...';
        ROLLBACK TRANSACTION;
        RETURN;
    END;

    IF COL_LENGTH(N'YSA.MemberNotes', N'ShareEmail') IS NULL
        THROW 50001, 'Follow ups need member goals (20261211_0900_AddYSA_MemberGoals).', 1;

    IF EXISTS (SELECT 1 FROM sys.check_constraints WHERE [name] = N'CK_MemberNotes_Kind' AND [parent_object_id] = OBJECT_ID(N'YSA.MemberNotes')
               AND [definition] NOT LIKE N'%followup%')
    BEGIN
        ALTER TABLE [YSA].[MemberNotes] DROP CONSTRAINT [CK_MemberNotes_Kind];
        PRINT 'Dropped the old [CK_MemberNotes_Kind]';
    END;
    IF NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE [name] = N'CK_MemberNotes_Kind' AND [parent_object_id] = OBJECT_ID(N'YSA.MemberNotes'))
    BEGIN
        ALTER TABLE [YSA].[MemberNotes] WITH CHECK ADD CONSTRAINT [CK_MemberNotes_Kind] CHECK (([Kind] IN ('profile', 'note', 'goals', 'followup') AND [MemberId] IS NOT NULL AND [AppointmentId] IS NULL)
            OR ([Kind] = 'appointment' AND [MemberId] IS NULL AND [AppointmentId] IS NOT NULL));
        PRINT 'Created [CK_MemberNotes_Kind] with followup';
    END;

    IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE [object_id] = OBJECT_ID(N'YSA.MemberNotes') AND [name] = N'UX_MemberNotes_FollowUp')
        EXEC sys.sp_executesql N'CREATE UNIQUE NONCLUSTERED INDEX [UX_MemberNotes_FollowUp] ON [YSA].[MemberNotes] ([MemberId]) WHERE [Kind] = ''followup'' AND [IsActive] = 1;';

    INSERT INTO [dbo].[SchemaVersion] ([MigrationName], [Description], [ExecutionTimeMs], [Success])
    VALUES (@MigrationName, N'Add member follow ups (YSA.MemberNotes Kind followup)', DATEDIFF(MILLISECOND, @StartedAt, SYSUTCDATETIME()), 1);

    COMMIT TRANSACTION;
    PRINT 'Migration ' + @MigrationName + ' applied successfully.';
END TRY
BEGIN CATCH
    IF @@TRANCOUNT > 0 ROLLBACK TRANSACTION;
    THROW;
END CATCH;
GO
