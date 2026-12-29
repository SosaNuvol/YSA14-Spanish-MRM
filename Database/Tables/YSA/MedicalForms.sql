/*
Object Type: Table
Schema: YSA
Name: MedicalForms
Description: The physical and dental exam forms. A blank form (PersonId NULL) is what any doctor or dentist downloads to fill
  in; a completed form (PersonId set) is what the doctor or dentist (or the clerks) uploaded to a future
  missionary's profile, for the clerks to retrieve. Bytes are stored here (no file storage). Only the bishopric, the
  clerks, the future missionary and the provider who uploaded it open a completed form.
  An invoice (Kind invoice) is a provider's bill for a future missionary: only the bishopric, the clerks and the
  provider who uploaded it see it, never the future missionary.
Dependencies: YSA.MentorshipPeople, YSA.MedicalProviders
Author: Andres Sosa (with Claude)
Created: 2026-12-28 (20261228_2200_AddYSA_MissionPapers)
Modified: 2026-12-29 (20261229_1300_AlterYSA_MedicalFormsInvoice)
*/
CREATE TABLE [YSA].[MedicalForms]
(
    [MedicalFormID] [int] IDENTITY(1,1) NOT NULL,
    [Proxy] [varchar](100) NOT NULL,
    [PartKey] [varchar](6) NOT NULL,
    -- The future missionary; NULL for a blank form.
    [PersonId] [int] NULL,
    -- The doctor or dentist who uploaded it; NULL when the clerks or the bishopric did.
    [ProviderId] [int] NULL,
    -- physical, dental or invoice.
    [Kind] [varchar](10) NOT NULL,
    [FileName] [nvarchar](200) NOT NULL,
    [ContentType] [varchar](50) NOT NULL,
    [SizeBytes] [int] NOT NULL,
    -- Lower-case hex SHA-256 of Content.
    [Sha256] [char](64) NOT NULL,
    [Content] [varbinary](max) NOT NULL,
    [UploadedBy] [nvarchar](200) NULL,
    -- The first time the bishopric or a clerk downloaded it (a completed form).
    [RetrievedBy] [nvarchar](200) NULL,
    [RetrievedDate] [datetimeoffset](7) NULL,
    [IsActive]     [bit]               NOT NULL CONSTRAINT [DF_MedicalForms_IsActive]     DEFAULT ((1)),
    [IsDeleted]    [bit]               NOT NULL CONSTRAINT [DF_MedicalForms_IsDeleted]    DEFAULT ((0)),
    [ModifiedDate] [datetimeoffset](7) NOT NULL CONSTRAINT [DF_MedicalForms_ModifiedDate] DEFAULT (SYSDATETIMEOFFSET()),
    [ModifiedById] [uniqueidentifier]  NOT NULL CONSTRAINT [DF_MedicalForms_ModifiedById] DEFAULT ('E6872B58-52B2-415C-A32B-45805F95A70A'),
    [CreatedDate]  [datetimeoffset](7) NOT NULL CONSTRAINT [DF_MedicalForms_CreatedDate]  DEFAULT (SYSDATETIMEOFFSET()),
    [CreatedById]  [uniqueidentifier]  NOT NULL CONSTRAINT [DF_MedicalForms_CreatedById]  DEFAULT ('E6872B58-52B2-415C-A32B-45805F95A70A'),
    [DEX_ROW_TS]   [datetimeoffset](7) NOT NULL CONSTRAINT [DF_MedicalForms_DEX_ROW_TS]   DEFAULT (SYSDATETIMEOFFSET()),
    CONSTRAINT [PK_MedicalForms] PRIMARY KEY CLUSTERED ([MedicalFormID] ASC),
    CONSTRAINT [UQ_MedicalForms_Proxy] UNIQUE ([Proxy]),
    CONSTRAINT [FK_MedicalForms_Person] FOREIGN KEY ([PersonId]) REFERENCES [YSA].[MentorshipPeople] ([MentorshipPersonID]),
    CONSTRAINT [FK_MedicalForms_Provider] FOREIGN KEY ([ProviderId]) REFERENCES [YSA].[MedicalProviders] ([MedicalProviderID]),
    CONSTRAINT [CK_MedicalForms_Kind] CHECK ([Kind] IN ('physical', 'dental', 'invoice')),
    CONSTRAINT [CK_MedicalForms_ContentType] CHECK ([ContentType] IN ('application/pdf', 'image/jpeg', 'image/png')),
    CONSTRAINT [CK_MedicalForms_SizeBytes] CHECK ([SizeBytes] > 0 AND [SizeBytes] <= 10485760)
);
GO
CREATE NONCLUSTERED INDEX [IX_MedicalForms_PersonId] ON [YSA].[MedicalForms] ([PersonId]) WHERE [IsActive] = 1;
GO
