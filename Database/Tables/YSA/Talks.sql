/*
Object Type: Table
Schema: YSA
Name: Talks
Description: Sacrament meeting talk tracker: who was asked to speak (or pray), when, on what, and whether they did.
  Admins only.
Dependencies: YSA.Members, YSA.TalkTopics
Author: Andres Sosa (with Claude)
Created: 2026-12-03 (20261203_1700_AddYSA_Talks)
Modified: 2026-12-07 (20261207_0900_AddYSA_TalkTopics: TalkTopicId)
          2026-12-12 (20261212_1400_AlterYSA_TalksConfirmed: status confirmed; part first/second for talks)
*/

CREATE TABLE [YSA].[Talks]
(
    [TalkID] [int] IDENTITY(1,1) NOT NULL,
    [MemberId] [int] NULL,
    [Proxy] [varchar](100) NOT NULL,
    [PartKey] [varchar](6) NOT NULL,
    -- Name to show when the speaker is not in YSA.Members (a visitor, a high councilor).
    [PersonName] [nvarchar](200) NULL,
    [TalkDate] [date] NOT NULL,
    -- talk, youth (youth speaker), testimony, prayer.
    [Kind] [varchar](10) NOT NULL CONSTRAINT [DF_Talks_Kind] DEFAULT ('talk'),
    -- Prayers: opening (invocation) or closing (benediction). Talks and youth speakers: first or second talk of the
    -- Sunday (required once confirmed). Added by 20261204_2000_AlterYSA_TalksPrayers; first/second by 20261212_1400.
    [Part] [varchar](10) NULL,
    -- The topic's title when one is assigned (as it was then), or a free-text topic.
    [Topic] [nvarchar](200) NULL,
    -- assigned, confirmed (the speaker said yes), given, declined.
    [Status] [varchar](10) NOT NULL CONSTRAINT [DF_Talks_Status] DEFAULT ('assigned'),
    [Notes] [nvarchar](2000) NULL,
    -- The assigned talk topic (YSA.TalkTopics). Added by 20261207_0900_AddYSA_TalkTopics.
    [TalkTopicId] [int] NULL,
    [IsActive]     [bit]               NOT NULL CONSTRAINT [DF_Talks_IsActive]     DEFAULT ((1)),
    [IsDeleted]    [bit]               NOT NULL CONSTRAINT [DF_Talks_IsDeleted]    DEFAULT ((0)),
    [ModifiedDate] [datetimeoffset](7) NOT NULL CONSTRAINT [DF_Talks_ModifiedDate] DEFAULT (SYSDATETIMEOFFSET()),
    [ModifiedById] [uniqueidentifier]  NOT NULL CONSTRAINT [DF_Talks_ModifiedById] DEFAULT ('E6872B58-52B2-415C-A32B-45805F95A70A'),
    [CreatedDate]  [datetimeoffset](7) NOT NULL CONSTRAINT [DF_Talks_CreatedDate]  DEFAULT (SYSDATETIMEOFFSET()),
    [CreatedById]  [uniqueidentifier]  NOT NULL CONSTRAINT [DF_Talks_CreatedById]  DEFAULT ('E6872B58-52B2-415C-A32B-45805F95A70A'),
    [DEX_ROW_TS]   [datetimeoffset](7) NOT NULL CONSTRAINT [DF_Talks_DEX_ROW_TS]   DEFAULT (SYSDATETIMEOFFSET()),
    CONSTRAINT [PK_Talks] PRIMARY KEY CLUSTERED ([TalkID] ASC),
    CONSTRAINT [FK_Talks_Members] FOREIGN KEY ([MemberId]) REFERENCES [YSA].[Members] ([MemberID]),
    CONSTRAINT [FK_Talks_TalkTopics] FOREIGN KEY ([TalkTopicId]) REFERENCES [YSA].[TalkTopics] ([TalkTopicID]),
    CONSTRAINT [UQ_Talks_Proxy] UNIQUE ([Proxy]),
    CONSTRAINT [CK_Talks_Kind] CHECK ([Kind] IN ('talk', 'youth', 'testimony', 'prayer')),
    CONSTRAINT [CK_Talks_Status] CHECK ([Status] IN ('assigned', 'confirmed', 'given', 'declined')),
    CONSTRAINT [CK_Talks_Person] CHECK ([MemberId] IS NOT NULL OR [PersonName] IS NOT NULL),
    CONSTRAINT [CK_Talks_Part] CHECK ([Part] IS NULL
        OR ([Kind] = 'prayer' AND [Part] IN ('opening', 'closing'))
        OR ([Kind] IN ('talk', 'youth') AND [Part] IN ('first', 'second'))),
    -- A confirmed talk says whether it is the first or the second one.
    CONSTRAINT [CK_Talks_ConfirmedPart] CHECK ([Status] <> 'confirmed' OR [Kind] NOT IN ('talk', 'youth') OR [Part] IS NOT NULL)
);
GO
CREATE NONCLUSTERED INDEX [IX_Talks_MemberId] ON [YSA].[Talks] ([MemberId], [TalkDate]) INCLUDE ([Kind], [Status]) WHERE [IsActive] = 1 AND [MemberId] IS NOT NULL;
GO
CREATE NONCLUSTERED INDEX [IX_Talks_TalkDate] ON [YSA].[Talks] ([TalkDate] DESC) WHERE [IsActive] = 1;
GO
CREATE NONCLUSTERED INDEX [IX_Talks_TalkTopicId] ON [YSA].[Talks] ([TalkTopicId], [TalkDate]) WHERE [IsActive] = 1 AND [TalkTopicId] IS NOT NULL;
GO
-- One confirmed person per Sunday and part (first talk, second talk, opening and closing prayer).
CREATE UNIQUE NONCLUSTERED INDEX [UX_Talks_ConfirmedPart] ON [YSA].[Talks] ([TalkDate], [Part]) WHERE [IsActive] = 1 AND [Status] = 'confirmed' AND [Part] IS NOT NULL;
GO
