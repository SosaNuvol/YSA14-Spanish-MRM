/*
Migration: 20261214_2000_AddYSA_MentorshipReminders
Author: Andres Sosa (with Claude)
Date: 2026-12-14
Description: Weekly WhatsApp goal reminders for the Missionary Mentorship Program (PMM).
  YSA.MentorshipPeople.WhatsAppReminders  - 1: the person agreed to get a weekly WhatsApp reminder of their active goals.
                                            The person turns it on in the PMM app (or the bishopric, with their
                                            permission). Default 0: nobody gets a message until they agree.
  YSA.MentorshipPeople.WhatsAppConsentAt  - when it was last turned on.
  YSA.MentorshipPeople.LastReminderAt     - when the last reminder was attempted (one a week at most).
  YSA.MentorshipPeople.LastReminderResult - "sent", or why it was not (no phone, WhatsApp refused, ...).
Dependencies:
  20261214_1500_AddYSA_Mentorship (YSA.MentorshipPeople)
Rollback:
  ALTER TABLE [YSA].[MentorshipPeople] DROP CONSTRAINT [DF_MentorshipPeople_WhatsAppReminders];
  ALTER TABLE [YSA].[MentorshipPeople] DROP COLUMN [WhatsAppReminders], [WhatsAppConsentAt], [LastReminderAt], [LastReminderResult];
  DELETE FROM [dbo].[SchemaVersion] WHERE [MigrationName] = N'20261214_2000_AddYSA_MentorshipReminders';
Expected impact: four new columns on YSA.MentorshipPeople (reminders off for everyone). No existing data changes.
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
    DECLARE @MigrationName NVARCHAR(255) = N'20261214_2000_AddYSA_MentorshipReminders';
    DECLARE @StartedAt DATETIME2 = SYSUTCDATETIME();

    IF EXISTS (SELECT 1 FROM [dbo].[SchemaVersion] WHERE [MigrationName] = @MigrationName AND [Success] = 1)
    BEGIN
        PRINT 'Migration already applied. Skipping...';
        ROLLBACK TRANSACTION;
        RETURN;
    END;

    IF OBJECT_ID(N'YSA.MentorshipPeople', N'U') IS NULL
        THROW 50001, 'The reminders need YSA.MentorshipPeople (20261214_1500_AddYSA_Mentorship).', 1;

    IF COL_LENGTH(N'YSA.MentorshipPeople', N'WhatsAppReminders') IS NULL
    BEGIN
        ALTER TABLE [YSA].[MentorshipPeople] ADD [WhatsAppReminders] [bit] NOT NULL
            CONSTRAINT [DF_MentorshipPeople_WhatsAppReminders] DEFAULT ((0));
        PRINT 'Added [YSA].[MentorshipPeople].[WhatsAppReminders]';
    END;
    IF COL_LENGTH(N'YSA.MentorshipPeople', N'WhatsAppConsentAt') IS NULL
    BEGIN
        ALTER TABLE [YSA].[MentorshipPeople] ADD [WhatsAppConsentAt] [datetimeoffset](7) NULL;
        PRINT 'Added [YSA].[MentorshipPeople].[WhatsAppConsentAt]';
    END;
    IF COL_LENGTH(N'YSA.MentorshipPeople', N'LastReminderAt') IS NULL
    BEGIN
        ALTER TABLE [YSA].[MentorshipPeople] ADD [LastReminderAt] [datetimeoffset](7) NULL;
        PRINT 'Added [YSA].[MentorshipPeople].[LastReminderAt]';
    END;
    IF COL_LENGTH(N'YSA.MentorshipPeople', N'LastReminderResult') IS NULL
    BEGIN
        ALTER TABLE [YSA].[MentorshipPeople] ADD [LastReminderResult] [nvarchar](300) NULL;
        PRINT 'Added [YSA].[MentorshipPeople].[LastReminderResult]';
    END;

    INSERT INTO [dbo].[SchemaVersion] ([MigrationName], [Description], [ExecutionTimeMs], [Success])
    VALUES (@MigrationName, N'Add weekly WhatsApp goal reminders to YSA.MentorshipPeople', DATEDIFF(MILLISECOND, @StartedAt, SYSUTCDATETIME()), 1);

    COMMIT TRANSACTION;
    PRINT 'Migration ' + @MigrationName + ' applied successfully.';
END TRY
BEGIN CATCH
    IF @@TRANCOUNT > 0 ROLLBACK TRANSACTION;
    THROW;
END CATCH;
GO
