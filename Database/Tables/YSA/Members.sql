/*
Object Type: Table
Schema: YSA
Name: Members
Description: Ward members (the roster). ExternalSource/ExternalId keep the id from the roster export so imports upsert instead of duplicating.
Dependencies: YSA.Photos
Author: Andres Sosa (with Claude)
Created: 2026-11-30 (20261130_1600_CreateYSA_Schema)
Modified: 2026-11-30 (20261130_1900_AddYSA_MembersBirthDateAddress: birth date and address)
Modified: 2026-12-26 (20261226_1900_AlterYSA_MembersLcrAddress: LCR's address, and when and how the address was confirmed)
          2026-12-26 (20261226_1800_AlterYSA_MembersPrivacy)
*/

CREATE TABLE [YSA].[Members]
(
    [MemberID] [int] IDENTITY(1,1) NOT NULL,
    [PhotoId] [int] NULL,
    [Proxy] [varchar](100) NOT NULL,
    [PartKey] [varchar](6) NOT NULL,
    -- Where the row came from (for example ROSTER) and its id there. An id requires a source.
    [ExternalSource] [varchar](20) NULL,
    [ExternalId] [nvarchar](100) NULL,
    [GivenNames] [nvarchar](100) NOT NULL,
    [Surnames] [nvarchar](100) NOT NULL,
    [PreferredName] [nvarchar](100) NULL,
    [Gender] [nvarchar](20) NULL,
    [Age] [tinyint] NULL,
    -- Phone as the person typed it (any format).
    [Phone] [nvarchar](30) NULL,
    -- The same number normalized to E.164 (+18015551234) when the API could parse it; used for tel: links.
    [PhoneE164] [varchar](16) NULL,
    [Email] [nvarchar](254) NULL,
    -- Admins only (never in vwDirectory or sent to Members). Age is computed from BirthDate when known.
    [BirthDate] [date] NULL,
    [AddressStreet1] [nvarchar](150) NULL,
    [AddressStreet2] [nvarchar](150) NULL,
    [AddressCity] [nvarchar](100) NULL,
    [AddressState] [nvarchar](100) NULL,
    [AddressPostalCode] [nvarchar](20) NULL,
    [AddressCountry] [nvarchar](100) NULL,
    [Notes] [nvarchar](2000) NULL,
    -- The member keeps these private: only the bishopric (SuperAdmin) and the clerks and secretaries (Admin) see them;
    -- vwDirectory and Leaders get NULL. Set by the member in the app (their own record) or by the secretaries.
    [PhonePrivate]   [bit] NOT NULL CONSTRAINT [DF_Members_PhonePrivate]   DEFAULT ((0)),
    [EmailPrivate]   [bit] NOT NULL CONSTRAINT [DF_Members_EmailPrivate]   DEFAULT ((0)),
    [AddressPrivate] [bit] NOT NULL CONSTRAINT [DF_Members_AddressPrivate] DEFAULT ((0)),
    -- The address LCR has (20261226_1900_AlterYSA_MembersLcrAddress), kept apart from the current address above, which
    -- is the one to trust: from the last LCR reports (Import-LcrReports.ps1), or the address above once a secretary
    -- marks it "Ya actualizado en LCR" (LcrUpdatedDate, LcrUpdatedBy). Admins (SuperAdmin, Admin) only.
    [LcrAddressStreet1]    [nvarchar](150)     NULL,
    [LcrAddressStreet2]    [nvarchar](150)     NULL,
    [LcrAddressCity]       [nvarchar](100)     NULL,
    [LcrAddressState]      [nvarchar](100)     NULL,
    [LcrAddressPostalCode] [nvarchar](20)      NULL,
    [LcrAddressCountry]    [nvarchar](100)     NULL,
    [LcrAddressDate]       [datetimeoffset](7) NULL,
    [LcrUpdatedDate]       [datetimeoffset](7) NULL,
    [LcrUpdatedBy]         [nvarchar](254)     NULL,
    -- When, who (sign-in email) and how the current address was last confirmed: staff, cita, cita-same. NULL: never.
    [AddressConfirmedDate] [datetimeoffset](7) NULL,
    [AddressConfirmedBy]   [nvarchar](254)     NULL,
    [AddressConfirmedHow]  [varchar](20)       NULL,
    [IsActive]     [bit]               NOT NULL CONSTRAINT [DF_Members_IsActive]     DEFAULT ((1)),
    [IsDeleted]    [bit]               NOT NULL CONSTRAINT [DF_Members_IsDeleted]    DEFAULT ((0)),
    [ModifiedDate] [datetimeoffset](7) NOT NULL CONSTRAINT [DF_Members_ModifiedDate] DEFAULT (SYSDATETIMEOFFSET()),
    [ModifiedById] [uniqueidentifier]  NOT NULL CONSTRAINT [DF_Members_ModifiedById] DEFAULT ('E6872B58-52B2-415C-A32B-45805F95A70A'),
    [CreatedDate]  [datetimeoffset](7) NOT NULL CONSTRAINT [DF_Members_CreatedDate]  DEFAULT (SYSDATETIMEOFFSET()),
    [CreatedById]  [uniqueidentifier]  NOT NULL CONSTRAINT [DF_Members_CreatedById]  DEFAULT ('E6872B58-52B2-415C-A32B-45805F95A70A'),
    [DEX_ROW_TS]   [datetimeoffset](7) NOT NULL CONSTRAINT [DF_Members_DEX_ROW_TS]   DEFAULT (SYSDATETIMEOFFSET()),
    CONSTRAINT [PK_Members] PRIMARY KEY CLUSTERED ([MemberID] ASC),
    CONSTRAINT [FK_Members_Photos] FOREIGN KEY ([PhotoId]) REFERENCES [YSA].[Photos] ([PhotoID]),
    CONSTRAINT [UQ_Members_Proxy] UNIQUE ([Proxy]),
    CONSTRAINT [CK_Members_ExternalSource] CHECK ([ExternalId] IS NULL OR [ExternalSource] IS NOT NULL),
    CONSTRAINT [CK_Members_PhoneE164] CHECK ([PhoneE164] IS NULL OR [PhoneE164] LIKE '+[1-9]%'),
    CONSTRAINT [CK_Members_Age] CHECK ([Age] IS NULL OR [Age] <= 120),
    CONSTRAINT [CK_Members_BirthDate] CHECK ([BirthDate] IS NULL OR [BirthDate] >= '1900-01-01'),
    CONSTRAINT [CK_Members_AddressConfirmedHow] CHECK ([AddressConfirmedHow] IS NULL OR [AddressConfirmedHow] IN ('staff', 'cita', 'cita-same'))
);
GO
CREATE UNIQUE NONCLUSTERED INDEX [UQ_Members_External] ON [YSA].[Members] ([ExternalSource], [ExternalId]) WHERE [ExternalId] IS NOT NULL;
GO
CREATE NONCLUSTERED INDEX [IX_Members_PhotoId] ON [YSA].[Members] ([PhotoId]) WHERE [PhotoId] IS NOT NULL;
GO
CREATE NONCLUSTERED INDEX [IX_Members_Surnames] ON [YSA].[Members] ([Surnames], [GivenNames]) WHERE [IsActive] = 1;
GO
