/*
Object Type: Table
Schema: YSA
Name: MentorshipGoals
Description: Goals of a PM or a mentor in the mentorship program, with status and target date.
Dependencies: YSA.MentorshipPeople
Author: Andres Sosa (with Claude)
Created: 2026-12-14 (20261214_1500_AddYSA_Mentorship)
Modified: 2026-12-14
*/
CREATE TABLE [YSA].[MentorshipGoals]
(
    [MentorshipGoalID] [int] IDENTITY(1,1) NOT NULL,
    -- Whose goal it is: a pm, or a mentor (goals their EM set with them).
    [PersonId] [int] NOT NULL,
    [Proxy] [varchar](100) NOT NULL,
    [PartKey] [varchar](6) NOT NULL,
    [Title] [nvarchar](200) NOT NULL,
    -- scripture, pmg (Predicad Mi Evangelio), prayer, temple, church, health, papers, service, other.
    [Category] [varchar](10) NOT NULL CONSTRAINT [DF_MentorshipGoals_Category] DEFAULT ('other'),
    [Details] [nvarchar](2000) NULL,
    [TargetDate] [date] NULL,
    -- active, done or dropped.
    [Status] [varchar](8) NOT NULL CONSTRAINT [DF_MentorshipGoals_Status] DEFAULT ('active'),
    [DoneDate] [date] NULL,
    -- Email of who set it.
    [SetBy] [nvarchar](254) NULL,
    [IsActive]     [bit]               NOT NULL CONSTRAINT [DF_MentorshipGoals_IsActive]     DEFAULT ((1)),
    [IsDeleted]    [bit]               NOT NULL CONSTRAINT [DF_MentorshipGoals_IsDeleted]    DEFAULT ((0)),
    [ModifiedDate] [datetimeoffset](7) NOT NULL CONSTRAINT [DF_MentorshipGoals_ModifiedDate] DEFAULT (SYSDATETIMEOFFSET()),
    [ModifiedById] [uniqueidentifier]  NOT NULL CONSTRAINT [DF_MentorshipGoals_ModifiedById] DEFAULT ('E6872B58-52B2-415C-A32B-45805F95A70A'),
    [CreatedDate]  [datetimeoffset](7) NOT NULL CONSTRAINT [DF_MentorshipGoals_CreatedDate]  DEFAULT (SYSDATETIMEOFFSET()),
    [CreatedById]  [uniqueidentifier]  NOT NULL CONSTRAINT [DF_MentorshipGoals_CreatedById]  DEFAULT ('E6872B58-52B2-415C-A32B-45805F95A70A'),
    [DEX_ROW_TS]   [datetimeoffset](7) NOT NULL CONSTRAINT [DF_MentorshipGoals_DEX_ROW_TS]   DEFAULT (SYSDATETIMEOFFSET()),
    CONSTRAINT [PK_MentorshipGoals] PRIMARY KEY CLUSTERED ([MentorshipGoalID] ASC),
    CONSTRAINT [FK_MentorshipGoals_Person] FOREIGN KEY ([PersonId]) REFERENCES [YSA].[MentorshipPeople] ([MentorshipPersonID]),
    CONSTRAINT [UQ_MentorshipGoals_Proxy] UNIQUE ([Proxy]),
    CONSTRAINT [CK_MentorshipGoals_Category] CHECK ([Category] IN ('scripture', 'pmg', 'prayer', 'temple', 'church', 'health', 'papers', 'service', 'other')),
    CONSTRAINT [CK_MentorshipGoals_Status] CHECK ([Status] IN ('active', 'done', 'dropped'))
);
GO
CREATE NONCLUSTERED INDEX [IX_MentorshipGoals_PersonId] ON [YSA].[MentorshipGoals] ([PersonId]) WHERE [IsActive] = 1;
GO
