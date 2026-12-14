/*
Object Type: Table
Schema: YSA
Name: MentorshipCheckIns
Description: Dated check-in notes on a mentorship goal.
Dependencies: YSA.MentorshipGoals
Author: Andres Sosa (with Claude)
Created: 2026-12-14 (20261214_1500_AddYSA_Mentorship)
Modified: 2026-12-14
*/
CREATE TABLE [YSA].[MentorshipCheckIns]
(
    [MentorshipCheckInID] [int] IDENTITY(1,1) NOT NULL,
    [GoalId] [int] NOT NULL,
    [Proxy] [varchar](100) NOT NULL,
    [PartKey] [varchar](6) NOT NULL,
    [CheckInDate] [date] NOT NULL,
    [Note] [nvarchar](1000) NOT NULL,
    -- Who wrote it: email and the name shown.
    [AuthorEmail] [nvarchar](254) NULL,
    [AuthorName] [nvarchar](200) NULL,
    [IsActive]     [bit]               NOT NULL CONSTRAINT [DF_MentorshipCheckIns_IsActive]     DEFAULT ((1)),
    [IsDeleted]    [bit]               NOT NULL CONSTRAINT [DF_MentorshipCheckIns_IsDeleted]    DEFAULT ((0)),
    [ModifiedDate] [datetimeoffset](7) NOT NULL CONSTRAINT [DF_MentorshipCheckIns_ModifiedDate] DEFAULT (SYSDATETIMEOFFSET()),
    [ModifiedById] [uniqueidentifier]  NOT NULL CONSTRAINT [DF_MentorshipCheckIns_ModifiedById] DEFAULT ('E6872B58-52B2-415C-A32B-45805F95A70A'),
    [CreatedDate]  [datetimeoffset](7) NOT NULL CONSTRAINT [DF_MentorshipCheckIns_CreatedDate]  DEFAULT (SYSDATETIMEOFFSET()),
    [CreatedById]  [uniqueidentifier]  NOT NULL CONSTRAINT [DF_MentorshipCheckIns_CreatedById]  DEFAULT ('E6872B58-52B2-415C-A32B-45805F95A70A'),
    [DEX_ROW_TS]   [datetimeoffset](7) NOT NULL CONSTRAINT [DF_MentorshipCheckIns_DEX_ROW_TS]   DEFAULT (SYSDATETIMEOFFSET()),
    CONSTRAINT [PK_MentorshipCheckIns] PRIMARY KEY CLUSTERED ([MentorshipCheckInID] ASC),
    CONSTRAINT [FK_MentorshipCheckIns_Goal] FOREIGN KEY ([GoalId]) REFERENCES [YSA].[MentorshipGoals] ([MentorshipGoalID]),
    CONSTRAINT [UQ_MentorshipCheckIns_Proxy] UNIQUE ([Proxy])
);
GO
CREATE NONCLUSTERED INDEX [IX_MentorshipCheckIns_GoalId] ON [YSA].[MentorshipCheckIns] ([GoalId], [CheckInDate]) WHERE [IsActive] = 1;
GO
