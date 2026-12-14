/*
Object Type: Table
Schema: YSA
Name: MentorshipPeople
Description: Who is in the Missionary Mentorship Program (PMM) and how they are paired: mentors (RMs), potential missionaries (PMs) and external managers (EMs).
Dependencies: YSA.Members, YSA.MissionaryCandidates
Author: Andres Sosa (with Claude)
Created: 2026-12-14 (20261214_1500_AddYSA_Mentorship)
Modified: 2026-12-14 (20261214_2000_AddYSA_MentorshipReminders)
*/
CREATE TABLE [YSA].[MentorshipPeople]
(
    [MentorshipPersonID] [int] IDENTITY(1,1) NOT NULL,
    -- The ward member, when they are one (EMs usually are not).
    [MemberId] [int] NULL,
    [Proxy] [varchar](100) NOT NULL,
    [PartKey] [varchar](6) NOT NULL,
    -- mentor (a returned missionary), pm (a potential missionary) or manager (an external manager from Llamados a Servir).
    [Kind] [varchar](10) NOT NULL,
    -- The name when there is no member (or to show instead of the roster's).
    [PersonName] [nvarchar](200) NULL,
    -- Lower case. The address they sign in with to the PMM app; NULL: they can not sign in yet.
    [Email] [nvarchar](254) NULL,
    [Phone] [nvarchar](40) NULL,
    -- M or F. Mentors and their PMs are always the same gender.
    [Gender] [char](1) NULL,
    -- For a pm: their mentor (YSA.MentorshipPeople, Kind mentor).
    [MentorId] [int] NULL,
    -- For a mentor: the external manager over their group (YSA.MentorshipPeople, Kind manager).
    [ManagerId] [int] NULL,
    -- For a pm who is a member: their row on the future missionaries board.
    [MissionaryCandidateId] [int] NULL,
    [StartDate] [date] NULL,
    -- The bishopric's notes about the person in the program (only the bishopric and the mission leader read them).
    [Notes] [nvarchar](2000) NULL,
    -- 1: they agreed to a weekly WhatsApp reminder of their active goals (20261214_2000_AddYSA_MentorshipReminders).
    [WhatsAppReminders] [bit] NOT NULL CONSTRAINT [DF_MentorshipPeople_WhatsAppReminders] DEFAULT ((0)),
    -- When the reminders were last turned on.
    [WhatsAppConsentAt] [datetimeoffset](7) NULL,
    -- When the last weekly reminder was attempted, and "sent" or why it was not.
    [LastReminderAt] [datetimeoffset](7) NULL,
    [LastReminderResult] [nvarchar](300) NULL,
    [IsActive]     [bit]               NOT NULL CONSTRAINT [DF_MentorshipPeople_IsActive]     DEFAULT ((1)),
    [IsDeleted]    [bit]               NOT NULL CONSTRAINT [DF_MentorshipPeople_IsDeleted]    DEFAULT ((0)),
    [ModifiedDate] [datetimeoffset](7) NOT NULL CONSTRAINT [DF_MentorshipPeople_ModifiedDate] DEFAULT (SYSDATETIMEOFFSET()),
    [ModifiedById] [uniqueidentifier]  NOT NULL CONSTRAINT [DF_MentorshipPeople_ModifiedById] DEFAULT ('E6872B58-52B2-415C-A32B-45805F95A70A'),
    [CreatedDate]  [datetimeoffset](7) NOT NULL CONSTRAINT [DF_MentorshipPeople_CreatedDate]  DEFAULT (SYSDATETIMEOFFSET()),
    [CreatedById]  [uniqueidentifier]  NOT NULL CONSTRAINT [DF_MentorshipPeople_CreatedById]  DEFAULT ('E6872B58-52B2-415C-A32B-45805F95A70A'),
    [DEX_ROW_TS]   [datetimeoffset](7) NOT NULL CONSTRAINT [DF_MentorshipPeople_DEX_ROW_TS]   DEFAULT (SYSDATETIMEOFFSET()),
    CONSTRAINT [PK_MentorshipPeople] PRIMARY KEY CLUSTERED ([MentorshipPersonID] ASC),
    CONSTRAINT [FK_MentorshipPeople_Members] FOREIGN KEY ([MemberId]) REFERENCES [YSA].[Members] ([MemberID]),
    CONSTRAINT [FK_MentorshipPeople_Mentor] FOREIGN KEY ([MentorId]) REFERENCES [YSA].[MentorshipPeople] ([MentorshipPersonID]),
    CONSTRAINT [FK_MentorshipPeople_Manager] FOREIGN KEY ([ManagerId]) REFERENCES [YSA].[MentorshipPeople] ([MentorshipPersonID]),
    CONSTRAINT [FK_MentorshipPeople_MissionaryCandidate] FOREIGN KEY ([MissionaryCandidateId]) REFERENCES [YSA].[MissionaryCandidates] ([MissionaryCandidateID]),
    CONSTRAINT [UQ_MentorshipPeople_Proxy] UNIQUE ([Proxy]),
    CONSTRAINT [CK_MentorshipPeople_Kind] CHECK ([Kind] IN ('mentor', 'pm', 'manager')),
    CONSTRAINT [CK_MentorshipPeople_Person] CHECK ([MemberId] IS NOT NULL OR [PersonName] IS NOT NULL),
    CONSTRAINT [CK_MentorshipPeople_Gender] CHECK ([Gender] IS NULL OR [Gender] IN ('M', 'F')),
    CONSTRAINT [CK_MentorshipPeople_Email] CHECK ([Email] IS NULL OR [Email] LIKE N'%_@_%'),
    CONSTRAINT [CK_MentorshipPeople_MentorOnlyPm] CHECK ([MentorId] IS NULL OR [Kind] = 'pm'),
    CONSTRAINT [CK_MentorshipPeople_ManagerOnlyMentor] CHECK ([ManagerId] IS NULL OR [Kind] = 'mentor')
);
GO
CREATE UNIQUE NONCLUSTERED INDEX [UX_MentorshipPeople_Email] ON [YSA].[MentorshipPeople] ([Email]) WHERE [IsActive] = 1 AND [Email] IS NOT NULL;
GO
CREATE NONCLUSTERED INDEX [IX_MentorshipPeople_MentorId] ON [YSA].[MentorshipPeople] ([MentorId]) WHERE [MentorId] IS NOT NULL;
GO
CREATE NONCLUSTERED INDEX [IX_MentorshipPeople_ManagerId] ON [YSA].[MentorshipPeople] ([ManagerId]) WHERE [ManagerId] IS NOT NULL;
GO
