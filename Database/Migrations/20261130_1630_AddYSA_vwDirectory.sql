/*
Migration: 20261130_1630_AddYSA_vwDirectory
Author: Andres Sosa (with Claude)
Date: 2026-11-30
Description: Adds YSA.vwDirectory: current callings (done calls that are not released) with the member's name, phone, email and photo. Members who are not admins only ever see this.
Dependencies:
  20261130_1600_CreateYSA_Schema (YSA.Members, YSA.Organizations, YSA.Photos)
  20261130_1610_AddYSA_Boards (YSA.Callings)
Rollback:
  DROP VIEW [YSA].[vwDirectory];
  DELETE FROM [dbo].[SchemaVersion] WHERE [MigrationName] = N'20261130_1630_AddYSA_vwDirectory';
Expected impact: one new view. No data changes.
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
    DECLARE @MigrationName NVARCHAR(255) = N'20261130_1630_AddYSA_vwDirectory';
    DECLARE @StartedAt DATETIME2 = SYSUTCDATETIME();

    IF EXISTS (SELECT 1 FROM [dbo].[SchemaVersion] WHERE [MigrationName] = @MigrationName AND [Success] = 1)
    BEGIN
        PRINT 'Migration already applied. Skipping...';
        ROLLBACK TRANSACTION;
        RETURN;
    END;

    IF OBJECT_ID(N'YSA.Callings', N'U') IS NULL
        THROW 50001, 'vwDirectory needs YSA.Callings (20261130_1610_AddYSA_Boards).', 1;

    EXEC sys.sp_executesql N'CREATE OR ALTER VIEW [YSA].[vwDirectory]
AS
-- The ward directory: who currently holds which calling, with their contact details and photo.
-- This is the only data a Member (non-admin) can read.
SELECT
    c.[Proxy]           AS [CallingProxy],
    o.[Code]            AS [OrganizationCode],
    o.[NameEs]          AS [OrganizationNameEs],
    o.[NameEn]          AS [OrganizationNameEn],
    o.[SortOrder]       AS [OrganizationSortOrder],
    c.[Position],
    c.[SinceDate],
    m.[Proxy]           AS [MemberProxy],
    m.[GivenNames],
    m.[Surnames],
    m.[PreferredName],
    c.[PersonName],
    m.[Phone],
    m.[PhoneE164],
    m.[Email],
    p.[Proxy]           AS [PhotoProxy]
FROM [YSA].[Callings] c
INNER JOIN [YSA].[Organizations] o ON o.[OrganizationID] = c.[OrganizationId]
LEFT JOIN [YSA].[Members] m ON m.[MemberID] = c.[MemberId] AND m.[IsActive] = 1
LEFT JOIN [YSA].[Photos] p ON p.[PhotoID] = m.[PhotoId] AND p.[IsActive] = 1
WHERE c.[IsActive] = 1
  AND c.[Kind] = ''call''
  AND c.[IsDone] = 1
  AND c.[IsReleased] = 0;';
    PRINT 'Created or altered [YSA].[vwDirectory]';

    INSERT INTO [dbo].[SchemaVersion] ([MigrationName], [Description], [ExecutionTimeMs], [Success])
    VALUES (@MigrationName, N'Add YSA.vwDirectory', DATEDIFF(MILLISECOND, @StartedAt, SYSUTCDATETIME()), 1);

    COMMIT TRANSACTION;
    PRINT 'Migration ' + @MigrationName + ' applied successfully.';
END TRY
BEGIN CATCH
    IF @@TRANCOUNT > 0 ROLLBACK TRANSACTION;
    THROW;
END CATCH;
GO
