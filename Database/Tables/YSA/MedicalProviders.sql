/*
Object Type: Table
Schema: YSA
Name: MedicalProviders
Description: A doctor or dentist who does the physical or dental exam of future missionaries in the mentorship program. They sign
  up on the public page /proveedor (or the bishopric adds them); only once the bishopric approves them do future
  missionaries see and pick them, and they get a sign-in invitation. They sign in to the PMM app and see only the
  future missionaries who picked them.
Dependencies: None
Author: Andres Sosa (with Claude)
Created: 2026-12-28 (20261228_2200_AddYSA_MissionPapers)
Modified: 2026-12-28
*/
CREATE TABLE [YSA].[MedicalProviders]
(
    [MedicalProviderID] [int] IDENTITY(1,1) NOT NULL,
    [Proxy] [varchar](100) NOT NULL,
    [PartKey] [varchar](6) NOT NULL,
    -- doctor (physical exam: a licensed physician, NP or PA) or dentist (dental exam).
    [Kind] [varchar](10) NOT NULL,
    [ProviderName] [nvarchar](200) NOT NULL,
    -- MD, DO, DDS, DMD, NP, PA...
    [Credentials] [nvarchar](50) NULL,
    [LicenseNumber] [nvarchar](50) NULL,
    [LicenseState] [nvarchar](30) NULL,
    -- Lower case: the address they sign in with.
    [Email] [nvarchar](254) NOT NULL,
    [Phone] [nvarchar](40) NULL,
    -- Languages they see patients in (e.g. "Español, English").
    [Languages] [nvarchar](100) NULL,
    [About] [nvarchar](1000) NULL,
    -- pending (signed up, waiting for the bishopric), approved or declined.
    [Status] [varchar](10) NOT NULL CONSTRAINT [DF_MedicalProviders_Status] DEFAULT ('pending'),
    [DecisionNote] [nvarchar](500) NULL,
    [DecidedBy] [nvarchar](200) NULL,
    [DecidedDate] [datetimeoffset](7) NULL,
    -- public (the sign-up page) or staff (added by the bishopric or the clerks).
    [Source] [varchar](10) NOT NULL CONSTRAINT [DF_MedicalProviders_Source] DEFAULT ('public'),
    [IsActive]     [bit]               NOT NULL CONSTRAINT [DF_MedicalProviders_IsActive]     DEFAULT ((1)),
    [IsDeleted]    [bit]               NOT NULL CONSTRAINT [DF_MedicalProviders_IsDeleted]    DEFAULT ((0)),
    [ModifiedDate] [datetimeoffset](7) NOT NULL CONSTRAINT [DF_MedicalProviders_ModifiedDate] DEFAULT (SYSDATETIMEOFFSET()),
    [ModifiedById] [uniqueidentifier]  NOT NULL CONSTRAINT [DF_MedicalProviders_ModifiedById] DEFAULT ('E6872B58-52B2-415C-A32B-45805F95A70A'),
    [CreatedDate]  [datetimeoffset](7) NOT NULL CONSTRAINT [DF_MedicalProviders_CreatedDate]  DEFAULT (SYSDATETIMEOFFSET()),
    [CreatedById]  [uniqueidentifier]  NOT NULL CONSTRAINT [DF_MedicalProviders_CreatedById]  DEFAULT ('E6872B58-52B2-415C-A32B-45805F95A70A'),
    [DEX_ROW_TS]   [datetimeoffset](7) NOT NULL CONSTRAINT [DF_MedicalProviders_DEX_ROW_TS]   DEFAULT (SYSDATETIMEOFFSET()),
    CONSTRAINT [PK_MedicalProviders] PRIMARY KEY CLUSTERED ([MedicalProviderID] ASC),
    CONSTRAINT [UQ_MedicalProviders_Proxy] UNIQUE ([Proxy]),
    CONSTRAINT [CK_MedicalProviders_Kind] CHECK ([Kind] IN ('doctor', 'dentist')),
    CONSTRAINT [CK_MedicalProviders_Status] CHECK ([Status] IN ('pending', 'approved', 'declined')),
    CONSTRAINT [CK_MedicalProviders_Source] CHECK ([Source] IN ('public', 'staff'))
);
GO
CREATE UNIQUE NONCLUSTERED INDEX [UX_MedicalProviders_Email] ON [YSA].[MedicalProviders] ([Email]) WHERE [IsActive] = 1;
GO
