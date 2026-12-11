/*
Migration: 20261211_0900_AddYSA_MemberGoals
Author: Andres Sosa (with Claude)
Date: 2026-12-11
Description: A member's goals ("Metas"), kept by the bishop across all of that member's appointments, which the
  member also reads after signing in.
  YSA.MemberNotes.Kind        - new kind 'goals': one per member (like 'profile'), with MemberId and no AppointmentId.
  YSA.MemberNotes.ShareEmail  - new NULL column. For Kind goals: the member's email when the bishop last saved them.
                                Only that signed-in email reads them (GET /api/my-goals), besides the bishop. It is
                                set by the API from YSA.Members.Email each time the bishop saves, so a secretary who
                                changes a member's email can not read that member's goals with it.
Dependencies:
  20261208_1500_AddYSA_MemberNotes (YSA.MemberNotes)
Rollback:
  DELETE FROM [YSA].[MemberNotes] WHERE [Kind] = 'goals';
  DROP INDEX [UX_MemberNotes_Goals] ON [YSA].[MemberNotes];
  DROP INDEX [IX_MemberNotes_ShareEmail] ON [YSA].[MemberNotes];
  ALTER TABLE [YSA].[MemberNotes] DROP CONSTRAINT [CK_MemberNotes_Kind];
  ALTER TABLE [YSA].[MemberNotes] ADD CONSTRAINT [CK_MemberNotes_Kind] CHECK (([Kind] IN ('profile', 'note') AND [MemberId] IS NOT NULL AND [AppointmentId] IS NULL)
      OR ([Kind] = 'appointment' AND [MemberId] IS NULL AND [AppointmentId] IS NOT NULL));
  ALTER TABLE [YSA].[MemberNotes] DROP COLUMN [ShareEmail];
  DELETE FROM [dbo].[SchemaVersion] WHERE [MigrationName] = N'20261211_0900_AddYSA_MemberGoals';
Expected impact: one new NULL column and two filtered indexes on YSA.MemberNotes; the Kind check allows 'goals'.
  No existing data changes.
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
    DECLARE @MigrationName NVARCHAR(255) = N'20261211_0900_AddYSA_MemberGoals';
    DECLARE @StartedAt DATETIME2 = SYSUTCDATETIME();

    IF EXISTS (SELECT 1 FROM [dbo].[SchemaVersion] WHERE [MigrationName] = @MigrationName AND [Success] = 1)
    BEGIN
        PRINT 'Migration already applied. Skipping...';
        ROLLBACK TRANSACTION;
        RETURN;
    END;

    IF OBJECT_ID(N'YSA.MemberNotes', N'U') IS NULL
        THROW 50001, 'Member goals need YSA.MemberNotes (20261208_1500_AddYSA_MemberNotes).', 1;

    IF COL_LENGTH(N'YSA.MemberNotes', N'ShareEmail') IS NULL
    BEGIN
        ALTER TABLE [YSA].[MemberNotes] ADD [ShareEmail] [nvarchar](254) NULL;
        PRINT 'Added [YSA].[MemberNotes].[ShareEmail]';
    END;

    -- The check allows the new kind. Dropped and made again (idempotent: only while it does not mention 'goals').
    IF EXISTS (SELECT 1 FROM sys.check_constraints WHERE [name] = N'CK_MemberNotes_Kind' AND [parent_object_id] = OBJECT_ID(N'YSA.MemberNotes')
               AND [definition] NOT LIKE N'%goals%')
    BEGIN
        ALTER TABLE [YSA].[MemberNotes] DROP CONSTRAINT [CK_MemberNotes_Kind];
        PRINT 'Dropped the old [CK_MemberNotes_Kind]';
    END;
    IF NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE [name] = N'CK_MemberNotes_Kind' AND [parent_object_id] = OBJECT_ID(N'YSA.MemberNotes'))
    BEGIN
        ALTER TABLE [YSA].[MemberNotes] WITH CHECK ADD CONSTRAINT [CK_MemberNotes_Kind] CHECK (([Kind] IN ('profile', 'note', 'goals') AND [MemberId] IS NOT NULL AND [AppointmentId] IS NULL)
            OR ([Kind] = 'appointment' AND [MemberId] IS NULL AND [AppointmentId] IS NOT NULL));
        PRINT 'Created [CK_MemberNotes_Kind] with goals';
    END;

    -- The filtered indexes go through sp_executesql: the column may have been added in this batch.
    IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE [object_id] = OBJECT_ID(N'YSA.MemberNotes') AND [name] = N'UX_MemberNotes_Goals')
        EXEC sys.sp_executesql N'CREATE UNIQUE NONCLUSTERED INDEX [UX_MemberNotes_Goals] ON [YSA].[MemberNotes] ([MemberId]) WHERE [Kind] = ''goals'' AND [IsActive] = 1;';

    IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE [object_id] = OBJECT_ID(N'YSA.MemberNotes') AND [name] = N'IX_MemberNotes_ShareEmail')
        EXEC sys.sp_executesql N'CREATE NONCLUSTERED INDEX [IX_MemberNotes_ShareEmail] ON [YSA].[MemberNotes] ([ShareEmail]) WHERE [Kind] = ''goals'' AND [IsActive] = 1 AND [ShareEmail] IS NOT NULL;';

    INSERT INTO [dbo].[SchemaVersion] ([MigrationName], [Description], [ExecutionTimeMs], [Success])
    VALUES (@MigrationName, N'Add member goals (YSA.MemberNotes Kind goals, ShareEmail)', DATEDIFF(MILLISECOND, @StartedAt, SYSUTCDATETIME()), 1);

    COMMIT TRANSACTION;
    PRINT 'Migration ' + @MigrationName + ' applied successfully.';
END TRY
BEGIN CATCH
    IF @@TRANCOUNT > 0 ROLLBACK TRANSACTION;
    THROW;
END CATCH;
GO
