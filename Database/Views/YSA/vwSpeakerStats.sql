/*
Object Type: View
Schema: YSA
Name: vwSpeakerStats
Description: Per active member: last talk given and talks in the last 12 months (kinds talk and youth), last prayer
  and prayers in the last 12 months, and the next assigned talk and prayer. Read model for the talk and prayer
  suggestions. Admins only.
Dependencies: YSA.Members, YSA.Talks
Author: Andres Sosa (with Claude)
Created: 2026-12-03 (20261203_1700_AddYSA_Talks)
Modified: 2026-12-04 (20261204_2000_AlterYSA_TalksPrayers: prayer stats; NextAssignedDate counts talks only)
*/

CREATE OR ALTER VIEW [YSA].[vwSpeakerStats]
AS
-- Per active member: when they last spoke or prayed, and how often lately. Talks of kind talk and youth count as
-- talks; prayers are counted separately; testimonies are tracked but not counted. Only given ones count; declined
-- never do. Read model for the talk and prayer suggestions (admins only).
SELECT
    m.[MemberID],
    m.[Proxy]                                                                          AS [MemberProxy],
    MAX(CASE WHEN t.[Status] = 'given' AND t.[Kind] IN ('talk', 'youth') THEN t.[TalkDate] END) AS [LastTalkDate],
    SUM(CASE WHEN t.[Status] = 'given' AND t.[Kind] IN ('talk', 'youth')
              AND t.[TalkDate] >= DATEADD(MONTH, -12, CAST(SYSDATETIME() AS date)) THEN 1 ELSE 0 END) AS [TalksLast12Months],
    MAX(CASE WHEN t.[Status] = 'given' AND t.[Kind] = 'prayer' THEN t.[TalkDate] END)            AS [LastPrayerDate],
    MIN(CASE WHEN t.[Status] = 'assigned' AND t.[Kind] <> 'prayer'
              AND t.[TalkDate] >= CAST(SYSDATETIME() AS date) THEN t.[TalkDate] END)               AS [NextAssignedDate],
    SUM(CASE WHEN t.[Status] = 'given' AND t.[Kind] = 'prayer'
              AND t.[TalkDate] >= DATEADD(MONTH, -12, CAST(SYSDATETIME() AS date)) THEN 1 ELSE 0 END) AS [PrayersLast12Months],
    MIN(CASE WHEN t.[Status] = 'assigned' AND t.[Kind] = 'prayer'
              AND t.[TalkDate] >= CAST(SYSDATETIME() AS date) THEN t.[TalkDate] END)               AS [NextAssignedPrayerDate]
FROM [YSA].[Members] m
LEFT JOIN [YSA].[Talks] t ON t.[MemberId] = m.[MemberID] AND t.[IsActive] = 1
WHERE m.[IsActive] = 1
GROUP BY m.[MemberID], m.[Proxy];
GO
