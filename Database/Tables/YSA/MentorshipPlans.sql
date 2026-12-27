/*
Object Type: Table
Schema: YSA
Name: MentorshipPlans
Description: A potential missionary's individual ministering plan (Plan de Ministración Individual, Utah Area missionary
  brigades): the minister/nurture/invite checklist, how they are progressing in each area, their challenges, the
  ministering plan and family goals. One per PM. Only their mentor, their manager and the bishopric change it; the
  ward mission leader reads it without the emotional and health items. Worthiness is not kept here: the form leaves
  it to bishops and stake presidents.
Dependencies: YSA.MentorshipPeople
Author: Andres Sosa (with Claude)
Created: 2026-12-27 (20261227_1500_AddYSA_MentorshipPlans)
Modified: 2026-12-27
*/
CREATE TABLE [YSA].[MentorshipPlans]
(
    [MentorshipPlanID] [int] IDENTITY(1,1) NOT NULL,
    [Proxy] [varchar](100) NOT NULL,
    [PartKey] [varchar](6) NOT NULL,
    -- The potential missionary (YSA.MentorshipPeople, Kind pm).
    [PersonId] [int] NOT NULL,
    [Ward] [nvarchar](100) NULL,
    [Stake] [nvarchar](100) NULL,
    -- Ministrar, nutrir e invitar: when each step was done (NULL: not yet).
    [VisitedOn] [date] NULL,
    [InterviewedOn] [date] NULL,
    [MinistersOn] [date] NULL,
    [BrigadeOn] [date] NULL,
    [PrepClassOn] [date] NULL,
    -- Ayudar al joven a progresar: JSON {"item":{"s":"good|working|help","n":"note"}} for the items in
    -- MentorshipFacade.PlanItems (spiritual, financial, emotional, social, physical).
    [Progress] [nvarchar](max) NULL,
    -- Plan individual.
    [BiggestChallenge] [nvarchar](2000) NULL,
    [OtherChallenges] [nvarchar](2000) NULL,
    [MinisteringPlan] [nvarchar](4000) NULL,
    [FamilyGoals] [nvarchar](2000) NULL,
    -- Name of who saved it last.
    [UpdatedBy] [nvarchar](200) NULL,
    [IsActive]     [bit]               NOT NULL CONSTRAINT [DF_MentorshipPlans_IsActive]     DEFAULT ((1)),
    [IsDeleted]    [bit]               NOT NULL CONSTRAINT [DF_MentorshipPlans_IsDeleted]    DEFAULT ((0)),
    [ModifiedDate] [datetimeoffset](7) NOT NULL CONSTRAINT [DF_MentorshipPlans_ModifiedDate] DEFAULT (SYSDATETIMEOFFSET()),
    [ModifiedById] [uniqueidentifier]  NOT NULL CONSTRAINT [DF_MentorshipPlans_ModifiedById] DEFAULT ('E6872B58-52B2-415C-A32B-45805F95A70A'),
    [CreatedDate]  [datetimeoffset](7) NOT NULL CONSTRAINT [DF_MentorshipPlans_CreatedDate]  DEFAULT (SYSDATETIMEOFFSET()),
    [CreatedById]  [uniqueidentifier]  NOT NULL CONSTRAINT [DF_MentorshipPlans_CreatedById]  DEFAULT ('E6872B58-52B2-415C-A32B-45805F95A70A'),
    [DEX_ROW_TS]   [datetimeoffset](7) NOT NULL CONSTRAINT [DF_MentorshipPlans_DEX_ROW_TS]   DEFAULT (SYSDATETIMEOFFSET()),
    CONSTRAINT [PK_MentorshipPlans] PRIMARY KEY CLUSTERED ([MentorshipPlanID] ASC),
    CONSTRAINT [FK_MentorshipPlans_Person] FOREIGN KEY ([PersonId]) REFERENCES [YSA].[MentorshipPeople] ([MentorshipPersonID]),
    CONSTRAINT [UQ_MentorshipPlans_Proxy] UNIQUE ([Proxy]),
    CONSTRAINT [CK_MentorshipPlans_Progress] CHECK ([Progress] IS NULL OR ISJSON([Progress]) = 1)
);
GO
CREATE UNIQUE NONCLUSTERED INDEX [UX_MentorshipPlans_PersonId] ON [YSA].[MentorshipPlans] ([PersonId]) WHERE [IsActive] = 1;
GO
