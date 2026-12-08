/*
Migration: 20261208_1900_AddYSA_AppointmentHosts
Author: Andres Sosa (with Claude)
Date: 2026-12-08
Description: Appointments with the bishop's counselors. The secretaries assign a cita to the bishop or to a counselor;
  each counselor sees only their own citas.
  YSA.AppUsers.AppointmentHost - counselor1 or counselor2 (NULL: does not receive appointments). At most one active
                                 person per value. Set in the Accesos tab.
  YSA.Appointments.HostUserId  - the counselor (YSA.AppUsers) who receives the person; NULL is the bishop.
Dependencies:
  20261208_1700_AddYSA_AppointmentRequests
Rollback:
  DROP INDEX [IX_Appointments_HostUserId] ON [YSA].[Appointments];
  ALTER TABLE [YSA].[Appointments] DROP CONSTRAINT [FK_Appointments_HostUser];
  ALTER TABLE [YSA].[Appointments] DROP COLUMN [HostUserId];
  DROP INDEX [UX_AppUsers_AppointmentHost] ON [YSA].[AppUsers];
  ALTER TABLE [YSA].[AppUsers] DROP CONSTRAINT [CK_AppUsers_AppointmentHost];
  ALTER TABLE [YSA].[AppUsers] DROP COLUMN [AppointmentHost];
  DELETE FROM [dbo].[SchemaVersion] WHERE [MigrationName] = N'20261208_1900_AddYSA_AppointmentHosts';
Expected impact: two new NULL columns. Existing appointments stay with the bishop.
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
    DECLARE @MigrationName NVARCHAR(255) = N'20261208_1900_AddYSA_AppointmentHosts';
    DECLARE @StartedAt DATETIME2 = SYSUTCDATETIME();

    IF EXISTS (SELECT 1 FROM [dbo].[SchemaVersion] WHERE [MigrationName] = @MigrationName AND [Success] = 1)
    BEGIN
        PRINT 'Migration already applied. Skipping...';
        ROLLBACK TRANSACTION;
        RETURN;
    END;

    IF COL_LENGTH(N'YSA.Appointments', N'RequestToken') IS NULL
        THROW 50001, 'Appointment hosts need 20261208_1700_AddYSA_AppointmentRequests.', 1;

    IF COL_LENGTH(N'YSA.AppUsers', N'AppointmentHost') IS NULL
    BEGIN
        ALTER TABLE [YSA].[AppUsers] ADD [AppointmentHost] [varchar](12) NULL;
        PRINT 'Added [YSA].[AppUsers].[AppointmentHost]';
    END;
    -- Through sp_executesql: the column may have been added in this batch.
    IF NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE [name] = N'CK_AppUsers_AppointmentHost')
        EXEC sys.sp_executesql N'ALTER TABLE [YSA].[AppUsers] ADD CONSTRAINT [CK_AppUsers_AppointmentHost] CHECK ([AppointmentHost] IS NULL OR [AppointmentHost] IN (''counselor1'', ''counselor2''));';
    IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE [object_id] = OBJECT_ID(N'YSA.AppUsers') AND [name] = N'UX_AppUsers_AppointmentHost')
        EXEC sys.sp_executesql N'CREATE UNIQUE NONCLUSTERED INDEX [UX_AppUsers_AppointmentHost] ON [YSA].[AppUsers] ([AppointmentHost]) WHERE [AppointmentHost] IS NOT NULL AND [IsActive] = 1;';

    IF COL_LENGTH(N'YSA.Appointments', N'HostUserId') IS NULL
    BEGIN
        ALTER TABLE [YSA].[Appointments] ADD [HostUserId] [int] NULL;
        PRINT 'Added [YSA].[Appointments].[HostUserId]';
    END;
    IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE [name] = N'FK_Appointments_HostUser')
        EXEC sys.sp_executesql N'ALTER TABLE [YSA].[Appointments] ADD CONSTRAINT [FK_Appointments_HostUser] FOREIGN KEY ([HostUserId]) REFERENCES [YSA].[AppUsers] ([AppUserID]);';
    IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE [object_id] = OBJECT_ID(N'YSA.Appointments') AND [name] = N'IX_Appointments_HostUserId')
        EXEC sys.sp_executesql N'CREATE NONCLUSTERED INDEX [IX_Appointments_HostUserId] ON [YSA].[Appointments] ([HostUserId], [AppointmentDate]) WHERE [IsActive] = 1 AND [HostUserId] IS NOT NULL;';

    INSERT INTO [dbo].[SchemaVersion] ([MigrationName], [Description], [ExecutionTimeMs], [Success])
    VALUES (@MigrationName, N'Appointments with the counselors: YSA.AppUsers.AppointmentHost, YSA.Appointments.HostUserId', DATEDIFF(MILLISECOND, @StartedAt, SYSUTCDATETIME()), 1);

    COMMIT TRANSACTION;
    PRINT 'Migration ' + @MigrationName + ' applied successfully.';
END TRY
BEGIN CATCH
    IF @@TRANCOUNT > 0 ROLLBACK TRANSACTION;
    THROW;
END CATCH;
GO
