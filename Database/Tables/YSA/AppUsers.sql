/*
Object Type: Table
Schema: YSA
Name: AppUsers
Description: People who can sign in, by the email Cloudflare Access verifies, and their role. An email that is not here is treated as Member.
Dependencies: None
Author: Andres Sosa (with Claude)
Created: 2026-11-30 (20261130_1600_CreateYSA_Schema)
Modified: 2026-12-14 (20261208_1500_AddYSA_MemberNotes: CanReadNotes; 20261208_1900_AddYSA_AppointmentHosts: AppointmentHost;
          20261214_1500_AddYSA_Mentorship: CanSeeMentorship)
*/

CREATE TABLE [YSA].[AppUsers]
(
    [AppUserID] [int] IDENTITY(1,1) NOT NULL,
    -- Stable id for this person, written to CreatedById/ModifiedById by the API.
    [UserKey] [uniqueidentifier] NOT NULL CONSTRAINT [DF_AppUsers_UserKey] DEFAULT (NEWID()),
    -- Lower-case email as Cloudflare Access reports it.
    [Email] [nvarchar](254) NOT NULL,
    [DisplayName] [nvarchar](150) NULL,
    -- SuperAdmin (Admin rights, plus managing AppUsers), Admin (bishopric, clerks: read and edit everything) or Member (ward directory only).
    [Role] [varchar](10) NOT NULL CONSTRAINT [DF_AppUsers_Role] DEFAULT ('Member'),
    [LastSignInDate] [datetimeoffset](7) NULL,
    -- May read and write the bishop's private notes (YSA.MemberNotes), with role SuperAdmin. Added by 20261208_1500_AddYSA_MemberNotes.
    [CanReadNotes] [bit] NOT NULL CONSTRAINT [DF_AppUsers_CanReadNotes] DEFAULT ((0)),
    -- Receives appointments as counselor1 or counselor2 (sees only their own citas); NULL: does not.
    [AppointmentHost] [varchar](12) NULL,
    -- The ward mission leader: sees the Mentoría tab (the mentorship program) read only. Added by 20261214_1500_AddYSA_Mentorship.
    [CanSeeMentorship] [bit] NOT NULL CONSTRAINT [DF_AppUsers_CanSeeMentorship] DEFAULT ((0)),
    [IsActive]     [bit]               NOT NULL CONSTRAINT [DF_AppUsers_IsActive]     DEFAULT ((1)),
    [IsDeleted]    [bit]               NOT NULL CONSTRAINT [DF_AppUsers_IsDeleted]    DEFAULT ((0)),
    [ModifiedDate] [datetimeoffset](7) NOT NULL CONSTRAINT [DF_AppUsers_ModifiedDate] DEFAULT (SYSDATETIMEOFFSET()),
    [ModifiedById] [uniqueidentifier]  NOT NULL CONSTRAINT [DF_AppUsers_ModifiedById] DEFAULT ('E6872B58-52B2-415C-A32B-45805F95A70A'),
    [CreatedDate]  [datetimeoffset](7) NOT NULL CONSTRAINT [DF_AppUsers_CreatedDate]  DEFAULT (SYSDATETIMEOFFSET()),
    [CreatedById]  [uniqueidentifier]  NOT NULL CONSTRAINT [DF_AppUsers_CreatedById]  DEFAULT ('E6872B58-52B2-415C-A32B-45805F95A70A'),
    [DEX_ROW_TS]   [datetimeoffset](7) NOT NULL CONSTRAINT [DF_AppUsers_DEX_ROW_TS]   DEFAULT (SYSDATETIMEOFFSET()),
    CONSTRAINT [PK_AppUsers] PRIMARY KEY CLUSTERED ([AppUserID] ASC),
    CONSTRAINT [UQ_AppUsers_Email] UNIQUE ([Email]),
    CONSTRAINT [UQ_AppUsers_UserKey] UNIQUE ([UserKey]),
    CONSTRAINT [CK_AppUsers_Role] CHECK ([Role] IN ('SuperAdmin', 'Admin', 'Leader', 'Member')),
    CONSTRAINT [CK_AppUsers_AppointmentHost] CHECK ([AppointmentHost] IS NULL OR [AppointmentHost] IN ('counselor1', 'counselor2')),
    CONSTRAINT [CK_AppUsers_Email] CHECK ([Email] LIKE N'%_@_%')
);
GO
CREATE UNIQUE NONCLUSTERED INDEX [UX_AppUsers_AppointmentHost] ON [YSA].[AppUsers] ([AppointmentHost]) WHERE [AppointmentHost] IS NOT NULL AND [IsActive] = 1;
GO
