/*
Object Type: Table
Schema: YSA
Name: MissionPapers
Description: A future missionary's mission papers: the doctor and dentist (and practice) they picked for their exams, and when
  each step of the paperwork was done (Steps JSON). One per PM in YSA.MentorshipPeople.
Dependencies: YSA.MentorshipPeople, YSA.MedicalProviders, YSA.MedicalPractices
Author: Andres Sosa (with Claude)
Created: 2026-12-28 (20261228_2200_AddYSA_MissionPapers)
Modified: 2026-12-28
*/
CREATE TABLE [YSA].[MissionPapers]
(
    [MissionPaperID] [int] IDENTITY(1,1) NOT NULL,
    [Proxy] [varchar](100) NOT NULL,
    [PartKey] [varchar](6) NOT NULL,
    -- The future missionary (YSA.MentorshipPeople, Kind pm).
    [PersonId] [int] NOT NULL,
    [DoctorId] [int] NULL,
    [DoctorPracticeId] [int] NULL,
    [DentistId] [int] NULL,
    [DentistPracticeId] [int] NULL,
    -- JSON {"step":{"on":"yyyy-MM-dd","note":"..."}} for the steps in MissionPapersFacade.Steps.
    [Steps] [nvarchar](max) NULL,
    -- Name of who saved it last.
    [UpdatedBy] [nvarchar](200) NULL,
    [IsActive]     [bit]               NOT NULL CONSTRAINT [DF_MissionPapers_IsActive]     DEFAULT ((1)),
    [IsDeleted]    [bit]               NOT NULL CONSTRAINT [DF_MissionPapers_IsDeleted]    DEFAULT ((0)),
    [ModifiedDate] [datetimeoffset](7) NOT NULL CONSTRAINT [DF_MissionPapers_ModifiedDate] DEFAULT (SYSDATETIMEOFFSET()),
    [ModifiedById] [uniqueidentifier]  NOT NULL CONSTRAINT [DF_MissionPapers_ModifiedById] DEFAULT ('E6872B58-52B2-415C-A32B-45805F95A70A'),
    [CreatedDate]  [datetimeoffset](7) NOT NULL CONSTRAINT [DF_MissionPapers_CreatedDate]  DEFAULT (SYSDATETIMEOFFSET()),
    [CreatedById]  [uniqueidentifier]  NOT NULL CONSTRAINT [DF_MissionPapers_CreatedById]  DEFAULT ('E6872B58-52B2-415C-A32B-45805F95A70A'),
    [DEX_ROW_TS]   [datetimeoffset](7) NOT NULL CONSTRAINT [DF_MissionPapers_DEX_ROW_TS]   DEFAULT (SYSDATETIMEOFFSET()),
    CONSTRAINT [PK_MissionPapers] PRIMARY KEY CLUSTERED ([MissionPaperID] ASC),
    CONSTRAINT [UQ_MissionPapers_Proxy] UNIQUE ([Proxy]),
    CONSTRAINT [FK_MissionPapers_Person] FOREIGN KEY ([PersonId]) REFERENCES [YSA].[MentorshipPeople] ([MentorshipPersonID]),
    CONSTRAINT [FK_MissionPapers_Doctor] FOREIGN KEY ([DoctorId]) REFERENCES [YSA].[MedicalProviders] ([MedicalProviderID]),
    CONSTRAINT [FK_MissionPapers_DoctorPractice] FOREIGN KEY ([DoctorPracticeId]) REFERENCES [YSA].[MedicalPractices] ([MedicalPracticeID]),
    CONSTRAINT [FK_MissionPapers_Dentist] FOREIGN KEY ([DentistId]) REFERENCES [YSA].[MedicalProviders] ([MedicalProviderID]),
    CONSTRAINT [FK_MissionPapers_DentistPractice] FOREIGN KEY ([DentistPracticeId]) REFERENCES [YSA].[MedicalPractices] ([MedicalPracticeID]),
    CONSTRAINT [CK_MissionPapers_Steps] CHECK ([Steps] IS NULL OR ISJSON([Steps]) = 1)
);
GO
CREATE UNIQUE NONCLUSTERED INDEX [UX_MissionPapers_PersonId] ON [YSA].[MissionPapers] ([PersonId]) WHERE [IsActive] = 1;
GO
