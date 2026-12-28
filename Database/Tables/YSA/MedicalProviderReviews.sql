/*
Object Type: Table
Schema: YSA
Name: MedicalProviderReviews
Description: What a future missionary thought of the doctor or dentist they went to (1 to 5 stars and a comment), so the next
  ones can choose. One per provider and future missionary. Others see it without who wrote it; the bishopric sees who
  and can hide it.
Dependencies: YSA.MedicalProviders, YSA.MentorshipPeople
Author: Andres Sosa (with Claude)
Created: 2026-12-28 (20261228_2200_AddYSA_MissionPapers)
Modified: 2026-12-28
*/
CREATE TABLE [YSA].[MedicalProviderReviews]
(
    [MedicalProviderReviewID] [int] IDENTITY(1,1) NOT NULL,
    [Proxy] [varchar](100) NOT NULL,
    [PartKey] [varchar](6) NOT NULL,
    [ProviderId] [int] NOT NULL,
    -- The future missionary who wrote it.
    [PersonId] [int] NOT NULL,
    [Rating] [tinyint] NOT NULL,
    [Comment] [nvarchar](1000) NULL,
    -- The bishopric took it off the list.
    [IsHidden] [bit] NOT NULL CONSTRAINT [DF_MedicalProviderReviews_IsHidden] DEFAULT ((0)),
    [IsActive]     [bit]               NOT NULL CONSTRAINT [DF_MedicalProviderReviews_IsActive]     DEFAULT ((1)),
    [IsDeleted]    [bit]               NOT NULL CONSTRAINT [DF_MedicalProviderReviews_IsDeleted]    DEFAULT ((0)),
    [ModifiedDate] [datetimeoffset](7) NOT NULL CONSTRAINT [DF_MedicalProviderReviews_ModifiedDate] DEFAULT (SYSDATETIMEOFFSET()),
    [ModifiedById] [uniqueidentifier]  NOT NULL CONSTRAINT [DF_MedicalProviderReviews_ModifiedById] DEFAULT ('E6872B58-52B2-415C-A32B-45805F95A70A'),
    [CreatedDate]  [datetimeoffset](7) NOT NULL CONSTRAINT [DF_MedicalProviderReviews_CreatedDate]  DEFAULT (SYSDATETIMEOFFSET()),
    [CreatedById]  [uniqueidentifier]  NOT NULL CONSTRAINT [DF_MedicalProviderReviews_CreatedById]  DEFAULT ('E6872B58-52B2-415C-A32B-45805F95A70A'),
    [DEX_ROW_TS]   [datetimeoffset](7) NOT NULL CONSTRAINT [DF_MedicalProviderReviews_DEX_ROW_TS]   DEFAULT (SYSDATETIMEOFFSET()),
    CONSTRAINT [PK_MedicalProviderReviews] PRIMARY KEY CLUSTERED ([MedicalProviderReviewID] ASC),
    CONSTRAINT [UQ_MedicalProviderReviews_Proxy] UNIQUE ([Proxy]),
    CONSTRAINT [FK_MedicalProviderReviews_Provider] FOREIGN KEY ([ProviderId]) REFERENCES [YSA].[MedicalProviders] ([MedicalProviderID]),
    CONSTRAINT [FK_MedicalProviderReviews_Person] FOREIGN KEY ([PersonId]) REFERENCES [YSA].[MentorshipPeople] ([MentorshipPersonID]),
    CONSTRAINT [CK_MedicalProviderReviews_Rating] CHECK ([Rating] BETWEEN 1 AND 5)
);
GO
CREATE UNIQUE NONCLUSTERED INDEX [UX_MedicalProviderReviews_ProviderPerson] ON [YSA].[MedicalProviderReviews] ([ProviderId], [PersonId]) WHERE [IsActive] = 1;
GO
