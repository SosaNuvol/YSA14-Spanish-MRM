/*
Migration: 20261211_0900_AddYSA_CallingNodesActivitiesMember
Author: Andres Sosa (with Claude)
Date: 2026-12-11
Description: Adds the calling "Activities Member" (Miembro de actividades) to the calling catalog (YSA.CallingNodes),
  under the organization "Ward activities" (Actividades del barrio), after Activities Leader:
    activities_member   Miembro de actividades / Activities Member   (4 seats)
  Seats and names can be changed later in the Catalog, like any other node.
  Safe to rerun: the code is skipped if it already exists, and so is a calling under Ward activities that already
  has the same English or Spanish name (for example one an admin added by hand in the Catalog).
Dependencies:
  20261205_0900_AddYSA_CallingNodes (YSA.CallingNodes and the 'activities' group)
Rollback:
  (only if no calling on the board uses this node yet; otherwise deactivate it in the Catalog instead)
  DELETE FROM [YSA].[CallingNodes] WHERE [Code] = 'activities_member';
  DELETE FROM [dbo].[SchemaVersion] WHERE [MigrationName] = N'20261211_0900_AddYSA_CallingNodesActivitiesMember';
Expected impact: up to one new row in YSA.CallingNodes. No schema change, no existing row changes.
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
    DECLARE @MigrationName NVARCHAR(255) = N'20261211_0900_AddYSA_CallingNodesActivitiesMember';
    DECLARE @StartedAt DATETIME2 = SYSUTCDATETIME();

    IF EXISTS (SELECT 1 FROM [dbo].[SchemaVersion] WHERE [MigrationName] = @MigrationName AND [Success] = 1)
    BEGIN
        PRINT 'Migration already applied. Skipping...';
        ROLLBACK TRANSACTION;
        RETURN;
    END;

    IF OBJECT_ID(N'YSA.CallingNodes', N'U') IS NULL
        THROW 50001, 'Activities Member needs YSA.CallingNodes (20261205_0900_AddYSA_CallingNodes).', 1;

    DECLARE @ActivitiesId int = (SELECT [CallingNodeID] FROM [YSA].[CallingNodes] WHERE [Code] = 'activities');
    IF @ActivitiesId IS NULL
        THROW 50002, 'The Ward activities group (code ''activities'') is missing from YSA.CallingNodes.', 1;

    INSERT INTO [YSA].[CallingNodes] ([ParentId], [Code], [NodeType], [NameEs], [NameEn], [SortOrder], [Seats])
    SELECT @ActivitiesId, s.[Code], 'calling', s.[NameEs], s.[NameEn], s.[SortOrder], s.[Seats]
    FROM (VALUES
        ('activities_member', N'Miembro de actividades', N'Activities Member', 20, 4)
    ) s ([Code], [NameEs], [NameEn], [SortOrder], [Seats])
    WHERE NOT EXISTS (SELECT 1 FROM [YSA].[CallingNodes] x WHERE x.[Code] = s.[Code])
      AND NOT EXISTS (SELECT 1 FROM [YSA].[CallingNodes] x
                      WHERE x.[ParentId] = @ActivitiesId AND x.[NodeType] = 'calling' AND x.[IsDeleted] = 0
                        AND (LTRIM(RTRIM(x.[NameEn])) = s.[NameEn] OR LTRIM(RTRIM(x.[NameEs])) = s.[NameEs]));
    PRINT CONCAT('Added ', @@ROWCOUNT, ' calling(s) under Ward activities');

    INSERT INTO [dbo].[SchemaVersion] ([MigrationName], [Description], [ExecutionTimeMs], [Success])
    VALUES (@MigrationName, N'Add the Activities Member calling under Ward activities', DATEDIFF(MILLISECOND, @StartedAt, SYSUTCDATETIME()), 1);

    COMMIT TRANSACTION;
    PRINT 'Migration ' + @MigrationName + ' applied successfully.';
END TRY
BEGIN CATCH
    IF @@TRANCOUNT > 0 ROLLBACK TRANSACTION;
    THROW;
END CATCH;
GO
