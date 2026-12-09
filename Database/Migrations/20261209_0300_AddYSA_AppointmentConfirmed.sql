/*
Migration: 20261209_0300_AddYSA_AppointmentConfirmed
Author: Andres Sosa (with Claude)
Date: 2026-12-09
Description: The secretaries call the person before the appointment and mark that the person confirmed they are
  coming, so the bishop sees it on the cita.
  YSA.Appointments.ConfirmedAt       - when the person confirmed (NULL: not confirmed yet). Cleared when the date or
                                       time changes.
  YSA.Appointments.ConfirmedByUserId - who marked it (YSA.AppUsers).
Dependencies:
  20261208_1900_AddYSA_AppointmentHosts
Rollback:
  ALTER TABLE [YSA].[Appointments] DROP CONSTRAINT [FK_Appointments_ConfirmedByUser];
  ALTER TABLE [YSA].[Appointments] DROP COLUMN [ConfirmedAt], [ConfirmedByUserId];
  DELETE FROM [dbo].[SchemaVersion] WHERE [MigrationName] = N'20261209_0300_AddYSA_AppointmentConfirmed';
Expected impact: two new NULL columns on YSA.Appointments. Existing appointments show as not confirmed.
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
    DECLARE @MigrationName NVARCHAR(255) = N'20261209_0300_AddYSA_AppointmentConfirmed';
    DECLARE @StartedAt DATETIME2 = SYSUTCDATETIME();

    IF EXISTS (SELECT 1 FROM [dbo].[SchemaVersion] WHERE [MigrationName] = @MigrationName AND [Success] = 1)
    BEGIN
        PRINT 'Migration already applied. Skipping...';
        ROLLBACK TRANSACTION;
        RETURN;
    END;

    IF COL_LENGTH(N'YSA.Appointments', N'HostUserId') IS NULL
        THROW 50001, 'Confirmed appointments need 20261208_1900_AddYSA_AppointmentHosts.', 1;

    IF COL_LENGTH(N'YSA.Appointments', N'ConfirmedAt') IS NULL
    BEGIN
        ALTER TABLE [YSA].[Appointments] ADD [ConfirmedAt] [datetimeoffset](7) NULL;
        PRINT 'Added [YSA].[Appointments].[ConfirmedAt]';
    END;
    IF COL_LENGTH(N'YSA.Appointments', N'ConfirmedByUserId') IS NULL
    BEGIN
        ALTER TABLE [YSA].[Appointments] ADD [ConfirmedByUserId] [int] NULL;
        PRINT 'Added [YSA].[Appointments].[ConfirmedByUserId]';
    END;
    -- Through sp_executesql: the column may have been added in this batch.
    IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE [name] = N'FK_Appointments_ConfirmedByUser')
        EXEC sys.sp_executesql N'ALTER TABLE [YSA].[Appointments] ADD CONSTRAINT [FK_Appointments_ConfirmedByUser] FOREIGN KEY ([ConfirmedByUserId]) REFERENCES [YSA].[AppUsers] ([AppUserID]);';

    INSERT INTO [dbo].[SchemaVersion] ([MigrationName], [Description], [ExecutionTimeMs], [Success])
    VALUES (@MigrationName, N'The person confirmed the appointment: YSA.Appointments.ConfirmedAt, ConfirmedByUserId', DATEDIFF(MILLISECOND, @StartedAt, SYSUTCDATETIME()), 1);

    COMMIT TRANSACTION;
    PRINT 'Migration ' + @MigrationName + ' applied successfully.';
END TRY
BEGIN CATCH
    IF @@TRANCOUNT > 0 ROLLBACK TRANSACTION;
    THROW;
END CATCH;
GO
