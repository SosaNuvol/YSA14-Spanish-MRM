/*
Migration: 20261207_0400_AddYSA_CallingNodesWyomingTrek2027
Author: Andres Sosa (with Claude)
Date: 2026-12-07
Description: Adds the organization "Wyoming Trek 2027" (Trek de Wyoming 2027) to the calling catalog
  (YSA.CallingNodes), with four callings directly under it:
    trek2027_cochair    Copresidente del comité / Committee Co-Chair   (2 seats)
    trek2027_committee  Miembro del comité      / Committee Member     (10 seats)
    trek2027_father     Padre                   / Father               (20 seats)
    trek2027_mother     Madre                   / Mother               (20 seats)
  It sorts after Music and before "Other callings" (SortOrder 95). Seats and names can be changed later in the
  Catalog, like any other node.
  Safe to rerun: a code that already exists is skipped. If an admin already added the organization by hand in the
  Catalog (a top-level group named "Wyoming Trek 2027" or "Trek de Wyoming 2027"), it is reused, and a calling with
  the same English or Spanish name under it is not added again.
Dependencies:
  20261205_0900_AddYSA_CallingNodes (YSA.CallingNodes)
Rollback:
  (only if no calling on the board uses these nodes yet; otherwise deactivate them in the Catalog instead)
  DELETE FROM [YSA].[CallingNodes] WHERE [Code] IN ('trek2027_cochair', 'trek2027_committee', 'trek2027_father', 'trek2027_mother');
  DELETE FROM [YSA].[CallingNodes] WHERE [Code] = 'trek2027';
  DELETE FROM [dbo].[SchemaVersion] WHERE [MigrationName] = N'20261207_0400_AddYSA_CallingNodesWyomingTrek2027';
Expected impact: up to five new rows in YSA.CallingNodes. No schema change, no existing row changes.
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
    DECLARE @MigrationName NVARCHAR(255) = N'20261207_0400_AddYSA_CallingNodesWyomingTrek2027';
    DECLARE @StartedAt DATETIME2 = SYSUTCDATETIME();

    IF EXISTS (SELECT 1 FROM [dbo].[SchemaVersion] WHERE [MigrationName] = @MigrationName AND [Success] = 1)
    BEGIN
        PRINT 'Migration already applied. Skipping...';
        ROLLBACK TRANSACTION;
        RETURN;
    END;

    IF OBJECT_ID(N'YSA.CallingNodes', N'U') IS NULL
        THROW 50001, 'Wyoming Trek 2027 needs YSA.CallingNodes (20261205_0900_AddYSA_CallingNodes).', 1;

    ---------------------------------------------------------------------------------------------------------------
    -- The organization (reuse one an admin may already have added by hand)
    ---------------------------------------------------------------------------------------------------------------
    DECLARE @TrekId int = (SELECT [CallingNodeID] FROM [YSA].[CallingNodes] WHERE [Code] = 'trek2027');
    IF @TrekId IS NULL
        SET @TrekId = (SELECT TOP (1) [CallingNodeID] FROM [YSA].[CallingNodes]
                       WHERE [ParentId] IS NULL AND [NodeType] = 'group' AND [IsDeleted] = 0
                         AND (LTRIM(RTRIM([NameEn])) = N'Wyoming Trek 2027' OR LTRIM(RTRIM([NameEs])) = N'Trek de Wyoming 2027')
                       ORDER BY [CallingNodeID]);
    IF @TrekId IS NULL
    BEGIN
        INSERT INTO [YSA].[CallingNodes] ([ParentId], [Code], [NodeType], [NameEs], [NameEn], [SortOrder], [Seats])
        VALUES (NULL, 'trek2027', 'group', N'Trek de Wyoming 2027', N'Wyoming Trek 2027', 95, NULL);
        SET @TrekId = SCOPE_IDENTITY();
        PRINT 'Added the organization Wyoming Trek 2027';
    END
    ELSE
        PRINT 'Wyoming Trek 2027 already exists; adding only the missing callings under it.';

    ---------------------------------------------------------------------------------------------------------------
    -- The callings
    ---------------------------------------------------------------------------------------------------------------
    INSERT INTO [YSA].[CallingNodes] ([ParentId], [Code], [NodeType], [NameEs], [NameEn], [SortOrder], [Seats])
    SELECT @TrekId, s.[Code], 'calling', s.[NameEs], s.[NameEn], s.[SortOrder], s.[Seats]
    FROM (VALUES
        ('trek2027_cochair',   N'Copresidente del comité', N'Committee Co-Chair', 10, 2),
        ('trek2027_committee', N'Miembro del comité',      N'Committee Member',   20, 10),
        ('trek2027_father',    N'Padre',                   N'Father',             30, 20),
        ('trek2027_mother',    N'Madre',                   N'Mother',             40, 20)
    ) s ([Code], [NameEs], [NameEn], [SortOrder], [Seats])
    WHERE NOT EXISTS (SELECT 1 FROM [YSA].[CallingNodes] x WHERE x.[Code] = s.[Code])
      AND NOT EXISTS (SELECT 1 FROM [YSA].[CallingNodes] x
                      WHERE x.[ParentId] = @TrekId AND x.[NodeType] = 'calling' AND x.[IsDeleted] = 0
                        AND (LTRIM(RTRIM(x.[NameEn])) = s.[NameEn] OR LTRIM(RTRIM(x.[NameEs])) = s.[NameEs]));
    PRINT CONCAT('Added ', @@ROWCOUNT, ' calling(s) under Wyoming Trek 2027');

    INSERT INTO [dbo].[SchemaVersion] ([MigrationName], [Description], [ExecutionTimeMs], [Success])
    VALUES (@MigrationName, N'Add Wyoming Trek 2027 and its four callings to the calling catalog', DATEDIFF(MILLISECOND, @StartedAt, SYSUTCDATETIME()), 1);

    COMMIT TRANSACTION;
    PRINT 'Migration ' + @MigrationName + ' applied successfully.';
END TRY
BEGIN CATCH
    IF @@TRANCOUNT > 0 ROLLBACK TRANSACTION;
    THROW;
END CATCH;
GO
