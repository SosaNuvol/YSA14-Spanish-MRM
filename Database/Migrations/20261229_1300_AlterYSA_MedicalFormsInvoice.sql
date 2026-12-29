/*
Migration: 20261229_1300_AlterYSA_MedicalFormsInvoice
Author: Andres Sosa (with Claude)
Date: 2026-12-29
Description: Doctors and dentists can upload an invoice to a future missionary's profile. Only the bishopric, the
  clerks and the provider who uploaded it see an invoice, never the future missionary. Invoices are stored in
  YSA.MedicalForms with Kind 'invoice' (CK_MedicalForms_Kind is recreated with it). The column stays varchar(10).
Dependencies:
  20261228_2200_AddYSA_MissionPapers (YSA.MedicalForms)
Rollback:
  DELETE FROM [YSA].[MedicalForms] WHERE [Kind] = 'invoice';
  ALTER TABLE [YSA].[MedicalForms] DROP CONSTRAINT [CK_MedicalForms_Kind];
  ALTER TABLE [YSA].[MedicalForms] ADD CONSTRAINT [CK_MedicalForms_Kind] CHECK ([Kind] IN ('physical', 'dental'));
  DELETE FROM [dbo].[SchemaVersion] WHERE [MigrationName] = N'20261229_1300_AlterYSA_MedicalFormsInvoice';
Expected impact: the CHECK constraint on YSA.MedicalForms.Kind is replaced by one that also allows 'invoice'. No rows change.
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
    DECLARE @MigrationName NVARCHAR(255) = N'20261229_1300_AlterYSA_MedicalFormsInvoice';
    DECLARE @StartedAt DATETIME2 = SYSUTCDATETIME();

    IF EXISTS (SELECT 1 FROM [dbo].[SchemaVersion] WHERE [MigrationName] = @MigrationName AND [Success] = 1)
    BEGIN
        PRINT 'Migration already applied. Skipping...';
        ROLLBACK TRANSACTION;
        RETURN;
    END;

    IF OBJECT_ID(N'YSA.MedicalForms', N'U') IS NULL
        THROW 50001, 'Invoices need 20261228_2200_AddYSA_MissionPapers.', 1;

    IF EXISTS (SELECT 1 FROM sys.check_constraints WHERE [name] = N'CK_MedicalForms_Kind' AND [parent_object_id] = OBJECT_ID(N'YSA.MedicalForms'))
    BEGIN
        ALTER TABLE [YSA].[MedicalForms] DROP CONSTRAINT [CK_MedicalForms_Kind];
        PRINT 'Dropped [CK_MedicalForms_Kind]';
    END;
    ALTER TABLE [YSA].[MedicalForms] ADD CONSTRAINT [CK_MedicalForms_Kind]
        CHECK ([Kind] IN ('physical', 'dental', 'invoice'));
    PRINT 'Added [CK_MedicalForms_Kind] with invoice';

    INSERT INTO [dbo].[SchemaVersion] ([MigrationName], [Description], [ExecutionTimeMs], [Success])
    VALUES (@MigrationName, N'Mission papers: provider invoices (invoice) in CK_MedicalForms_Kind', DATEDIFF(MILLISECOND, @StartedAt, SYSUTCDATETIME()), 1);
    COMMIT TRANSACTION;
    PRINT 'Migration ' + @MigrationName + ' applied successfully.';
END TRY
BEGIN CATCH
    IF @@TRANCOUNT > 0 ROLLBACK TRANSACTION;
    THROW;
END CATCH;
GO
