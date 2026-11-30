/*
Object Type: Seed data
Schema: YSA
Name: Organizations
Description: The ten ward organizations the page uses (Code is stable).
Dependencies: YSA.Organizations
Author: Andres Sosa (with Claude)
Created: 2026-11-30 (20261130_1600_CreateYSA_Schema)
Modified: 2026-11-30
*/

-- Seed the organizations (safe to rerun: only missing codes are added).
INSERT INTO [YSA].[Organizations] ([Code], [NameEs], [NameEn], [SortOrder])
SELECT v.[Code], v.[NameEs], v.[NameEn], v.[SortOrder]
FROM (VALUES
    ('bishopric', N'Obispado', N'Bishopric', 10),
    ('clerks', N'Secretarios', N'Clerks', 20),
    ('eq', N'Cuórum de élderes', N'Elders quorum', 30),
    ('rs', N'Sociedad de Socorro', N'Relief Society', 40),
    ('ss', N'Escuela Dominical', N'Sunday School', 50),
    ('mission', N'Obra misional', N'Missionary work', 60),
    ('temple', N'Templo e historia familiar', N'Temple and family history', 70),
    ('activities', N'Actividades', N'Activities', 80),
    ('music', N'Música', N'Music', 90),
    ('other', N'Otros', N'Other', 100)
) AS v ([Code], [NameEs], [NameEn], [SortOrder])
WHERE NOT EXISTS (SELECT 1 FROM [YSA].[Organizations] o WHERE o.[Code] = v.[Code]);
GO
