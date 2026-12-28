/*
Object Type: Table
Schema: YSA
Name: MedicalPractices
Description: A practice (office address) where a doctor or dentist in YSA.MedicalProviders sees patients. A provider may have
  several; the future missionary picks the provider and the practice they will go to.
Dependencies: YSA.MedicalProviders
Author: Andres Sosa (with Claude)
Created: 2026-12-28 (20261228_2200_AddYSA_MissionPapers)
Modified: 2026-12-28
*/
CREATE TABLE [YSA].[MedicalPractices]
(
    [MedicalPracticeID] [int] IDENTITY(1,1) NOT NULL,
    [Proxy] [varchar](100) NOT NULL,
    [PartKey] [varchar](6) NOT NULL,
    [ProviderId] [int] NOT NULL,
    [PracticeName] [nvarchar](200) NULL,
    [Street] [nvarchar](200) NOT NULL,
    [City] [nvarchar](100) NOT NULL,
    [State] [nvarchar](30) NULL,
    [Zip] [nvarchar](20) NULL,
    [Phone] [nvarchar](40) NULL,
    -- Order on the provider's card.
    [SortOrder] [int] NOT NULL CONSTRAINT [DF_MedicalPractices_SortOrder] DEFAULT ((0)),
    [IsActive]     [bit]               NOT NULL CONSTRAINT [DF_MedicalPractices_IsActive]     DEFAULT ((1)),
    [IsDeleted]    [bit]               NOT NULL CONSTRAINT [DF_MedicalPractices_IsDeleted]    DEFAULT ((0)),
    [ModifiedDate] [datetimeoffset](7) NOT NULL CONSTRAINT [DF_MedicalPractices_ModifiedDate] DEFAULT (SYSDATETIMEOFFSET()),
    [ModifiedById] [uniqueidentifier]  NOT NULL CONSTRAINT [DF_MedicalPractices_ModifiedById] DEFAULT ('E6872B58-52B2-415C-A32B-45805F95A70A'),
    [CreatedDate]  [datetimeoffset](7) NOT NULL CONSTRAINT [DF_MedicalPractices_CreatedDate]  DEFAULT (SYSDATETIMEOFFSET()),
    [CreatedById]  [uniqueidentifier]  NOT NULL CONSTRAINT [DF_MedicalPractices_CreatedById]  DEFAULT ('E6872B58-52B2-415C-A32B-45805F95A70A'),
    [DEX_ROW_TS]   [datetimeoffset](7) NOT NULL CONSTRAINT [DF_MedicalPractices_DEX_ROW_TS]   DEFAULT (SYSDATETIMEOFFSET()),
    CONSTRAINT [PK_MedicalPractices] PRIMARY KEY CLUSTERED ([MedicalPracticeID] ASC),
    CONSTRAINT [UQ_MedicalPractices_Proxy] UNIQUE ([Proxy]),
    CONSTRAINT [FK_MedicalPractices_Provider] FOREIGN KEY ([ProviderId]) REFERENCES [YSA].[MedicalProviders] ([MedicalProviderID])
);
GO
CREATE NONCLUSTERED INDEX [IX_MedicalPractices_ProviderId] ON [YSA].[MedicalPractices] ([ProviderId]) WHERE [IsActive] = 1;
GO
