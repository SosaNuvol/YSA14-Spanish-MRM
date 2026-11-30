/*
Object Type: View
Schema: YSA
Name: vwDirectory
Description: Current callings with member contact details and photo; the only data Members can read.
Dependencies: YSA.Callings, YSA.Organizations, YSA.Members, YSA.Photos
Author: Andres Sosa (with Claude)
Created: 2026-11-30 (20261130_1630_AddYSA_vwDirectory)
Modified: 2026-11-30
*/

CREATE OR ALTER VIEW [YSA].[vwDirectory]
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
  AND c.[Kind] = 'call'
  AND c.[IsDone] = 1
  AND c.[IsReleased] = 0;
GO
