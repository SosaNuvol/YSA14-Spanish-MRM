/*
Object Type: Table
Schema: YSA
Name: MentorshipPosts
Description: Thoughts, scriptures, videos and pictures shared with a mentor's group.
Dependencies: YSA.MentorshipPeople, YSA.Photos
Author: Andres Sosa (with Claude)
Created: 2026-12-14 (20261214_1500_AddYSA_Mentorship)
Modified: 2026-12-14
*/
CREATE TABLE [YSA].[MentorshipPosts]
(
    [MentorshipPostID] [int] IDENTITY(1,1) NOT NULL,
    -- The group it is shared with: the mentor (Kind mentor) and their PMs.
    [GroupMentorId] [int] NOT NULL,
    -- An optional picture (YSA.Photos).
    [PhotoId] [int] NULL,
    [Proxy] [varchar](100) NOT NULL,
    [PartKey] [varchar](6) NOT NULL,
    -- thought, scripture, video or picture.
    [Kind] [varchar](10) NOT NULL CONSTRAINT [DF_MentorshipPosts_Kind] DEFAULT ('thought'),
    [Title] [nvarchar](200) NULL,
    [Body] [nvarchar](4000) NULL,
    -- For a scripture: the reference (Alma 26:22).
    [ScriptureRef] [nvarchar](100) NULL,
    -- For a video or any link: an https address.
    [LinkUrl] [nvarchar](500) NULL,
    [AuthorEmail] [nvarchar](254) NULL,
    [AuthorName] [nvarchar](200) NULL,
    [IsActive]     [bit]               NOT NULL CONSTRAINT [DF_MentorshipPosts_IsActive]     DEFAULT ((1)),
    [IsDeleted]    [bit]               NOT NULL CONSTRAINT [DF_MentorshipPosts_IsDeleted]    DEFAULT ((0)),
    [ModifiedDate] [datetimeoffset](7) NOT NULL CONSTRAINT [DF_MentorshipPosts_ModifiedDate] DEFAULT (SYSDATETIMEOFFSET()),
    [ModifiedById] [uniqueidentifier]  NOT NULL CONSTRAINT [DF_MentorshipPosts_ModifiedById] DEFAULT ('E6872B58-52B2-415C-A32B-45805F95A70A'),
    [CreatedDate]  [datetimeoffset](7) NOT NULL CONSTRAINT [DF_MentorshipPosts_CreatedDate]  DEFAULT (SYSDATETIMEOFFSET()),
    [CreatedById]  [uniqueidentifier]  NOT NULL CONSTRAINT [DF_MentorshipPosts_CreatedById]  DEFAULT ('E6872B58-52B2-415C-A32B-45805F95A70A'),
    [DEX_ROW_TS]   [datetimeoffset](7) NOT NULL CONSTRAINT [DF_MentorshipPosts_DEX_ROW_TS]   DEFAULT (SYSDATETIMEOFFSET()),
    CONSTRAINT [PK_MentorshipPosts] PRIMARY KEY CLUSTERED ([MentorshipPostID] ASC),
    CONSTRAINT [FK_MentorshipPosts_GroupMentor] FOREIGN KEY ([GroupMentorId]) REFERENCES [YSA].[MentorshipPeople] ([MentorshipPersonID]),
    CONSTRAINT [FK_MentorshipPosts_Photo] FOREIGN KEY ([PhotoId]) REFERENCES [YSA].[Photos] ([PhotoID]),
    CONSTRAINT [UQ_MentorshipPosts_Proxy] UNIQUE ([Proxy]),
    CONSTRAINT [CK_MentorshipPosts_Kind] CHECK ([Kind] IN ('thought', 'scripture', 'video', 'picture')),
    CONSTRAINT [CK_MentorshipPosts_Content] CHECK ([Body] IS NOT NULL OR [LinkUrl] IS NOT NULL OR [PhotoId] IS NOT NULL OR [ScriptureRef] IS NOT NULL)
);
GO
CREATE NONCLUSTERED INDEX [IX_MentorshipPosts_GroupMentorId] ON [YSA].[MentorshipPosts] ([GroupMentorId], [CreatedDate]) WHERE [IsActive] = 1;
GO
CREATE NONCLUSTERED INDEX [IX_MentorshipPosts_PhotoId] ON [YSA].[MentorshipPosts] ([PhotoId]) WHERE [PhotoId] IS NOT NULL;
GO
