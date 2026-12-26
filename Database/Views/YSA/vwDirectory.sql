/*
Object Type: View
Schema: YSA
Name: vwDirectory
Description: Current callings with member contact details and photo; the only data Members can read.
Dependencies: YSA.Callings, YSA.Organizations, YSA.CallingNodes, YSA.Members, YSA.Photos
Author: Andres Sosa (with Claude)
Created: 2026-11-30 (20261130_1630_AddYSA_vwDirectory)
Modified: 2026-12-05 (20261205_0900_AddYSA_CallingNodes: CallingNodeCode; organization LEFT JOIN)
          2026-12-26 (20261226_1800_AlterYSA_MembersPrivacy: private phone and email are NULL)
*/

CREATE OR ALTER VIEW [YSA].[vwDirectory]
AS
-- The ward directory: who currently holds which calling, with their contact details and photo, and the calling's
-- catalog node (YSA.CallingNodes code; the page groups the directory by its path). This is the only data a Member
-- can read. CallingNodeCode is NULL, and the organization columns are the old ones, for a calling that still
-- needs review. A phone or email the member keeps private (YSA.Members.PhonePrivate, EmailPrivate) is NULL here.
SELECT
    c.[Proxy]           AS [CallingProxy],
    o.[Code]            AS [OrganizationCode],
    o.[NameEs]          AS [OrganizationNameEs],
    o.[NameEn]          AS [OrganizationNameEn],
    o.[SortOrder]       AS [OrganizationSortOrder],
    n.[Code]            AS [CallingNodeCode],
    c.[Position],
    c.[SinceDate],
    m.[Proxy]           AS [MemberProxy],
    m.[GivenNames],
    m.[Surnames],
    m.[PreferredName],
    c.[PersonName],
    CASE WHEN m.[PhonePrivate] = 1 THEN NULL ELSE m.[Phone] END     AS [Phone],
    CASE WHEN m.[PhonePrivate] = 1 THEN NULL ELSE m.[PhoneE164] END AS [PhoneE164],
    CASE WHEN m.[EmailPrivate] = 1 THEN NULL ELSE m.[Email] END     AS [Email],
    p.[Proxy]           AS [PhotoProxy]
FROM [YSA].[Callings] c
LEFT JOIN [YSA].[Organizations] o ON o.[OrganizationID] = c.[OrganizationId]
LEFT JOIN [YSA].[CallingNodes] n ON n.[CallingNodeID] = c.[CallingNodeId]
LEFT JOIN [YSA].[Members] m ON m.[MemberID] = c.[MemberId] AND m.[IsActive] = 1
LEFT JOIN [YSA].[Photos] p ON p.[PhotoID] = m.[PhotoId] AND p.[IsActive] = 1
WHERE c.[IsActive] = 1
  AND c.[Kind] = 'call'
  AND c.[IsDone] = 1
  AND c.[IsReleased] = 0;
GO
