/*
Migration: 20261130_1640_AddGEN_StoredProcedureReturnTypes
Author: Andres Sosa (with Claude)
Date: 2026-11-30
Description: Adds the GEN schema and GEN.StoredProcedureReturnTypes, the lookup the AutoGenerator (AGC) reads to
  pick the C# return type of each stored procedure wrapper. AGC queries it on every run, so it must exist even
  though YSA has no stored procedures yet. Same shape as in SOL_MAIN (Solasta_Database Tables/GEN), without the
  audit tail, because AGC reads these exact columns. Starts empty: a row is added only when a YSA procedure needs
  a return type other than the default.
Dependencies:
  00000000_0000_CreateSchemaVersionTable (dbo.SchemaVersion)
Rollback:
  DROP TABLE [GEN].[StoredProcedureReturnTypes];
  DROP SCHEMA [GEN];
  DELETE FROM [dbo].[SchemaVersion] WHERE [MigrationName] = N'20261130_1640_AddGEN_StoredProcedureReturnTypes';
Expected impact: a new schema with one new empty table. No existing data changes.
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
    DECLARE @MigrationName NVARCHAR(255) = N'20261130_1640_AddGEN_StoredProcedureReturnTypes';
    DECLARE @StartedAt DATETIME2 = SYSUTCDATETIME();

    IF EXISTS (SELECT 1 FROM [dbo].[SchemaVersion] WHERE [MigrationName] = @MigrationName AND [Success] = 1)
    BEGIN
        PRINT 'Migration already applied. Skipping...';
        ROLLBACK TRANSACTION;
        RETURN;
    END;

    IF SCHEMA_ID(N'GEN') IS NULL
    BEGIN
        EXEC (N'CREATE SCHEMA [GEN] AUTHORIZATION [dbo]');
        PRINT 'Created schema [GEN]';
    END;

    IF OBJECT_ID(N'GEN.StoredProcedureReturnTypes', N'U') IS NULL
    BEGIN
        CREATE TABLE [GEN].[StoredProcedureReturnTypes]
        (
            [StoredProcedureReturnTypeID] [int] IDENTITY(1,1) NOT NULL,
            [SchemaName] [varchar](50) NOT NULL,
            [SPROCName] [varchar](50) NOT NULL,
            -- C# type the generated wrapper returns, for example int or List<SomeRow>.
            [CSharpReturnType] [nvarchar](50) NOT NULL,
            CONSTRAINT [PK_StoredProcedureReturnTypes] PRIMARY KEY CLUSTERED ([StoredProcedureReturnTypeID] ASC)
        );
        PRINT 'Created [GEN].[StoredProcedureReturnTypes]';
    END;

    INSERT INTO [dbo].[SchemaVersion] ([MigrationName], [Description], [ExecutionTimeMs], [Success])
    VALUES (@MigrationName, N'Add GEN.StoredProcedureReturnTypes (read by AGC)', DATEDIFF(MILLISECOND, @StartedAt, SYSUTCDATETIME()), 1);

    COMMIT TRANSACTION;
    PRINT 'Migration ' + @MigrationName + ' applied successfully.';
END TRY
BEGIN CATCH
    IF @@TRANCOUNT > 0 ROLLBACK TRANSACTION;
    THROW;
END CATCH;
GO
