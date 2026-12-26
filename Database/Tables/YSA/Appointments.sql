/*
Object Type: Table
Schema: YSA
Name: Appointments
Description: The bishop's appointments: who (a member, or a name), when (date, start time, length), why (a reason from
  YSA.AppointmentReasons) and how it went. Members may ask for one on the public page (/cita): it comes in as
  requested, and the secretaries approve it (scheduled), decline it or propose another time (proposed). SuperAdmin and Admin only.
Dependencies: YSA.Members, YSA.AppointmentReasons
Author: Andres Sosa (with Claude)
Created: 2026-12-07 (20261207_2300_AddYSA_Appointments)
Modified: 2026-12-08 (20261208_1700_AddYSA_AppointmentRequests; 20261208_1900_AddYSA_AppointmentHosts)
          2026-12-09 (20261209_0300_AddYSA_AppointmentConfirmed)
          2026-12-21 (20261221_1400_AddYSA_AppointmentReasonAnswer)
          2026-12-26 (20261226_1700_AddYSA_AppointmentAddressCheck)
*/

CREATE TABLE [YSA].[Appointments]
(
    [AppointmentID] [int] IDENTITY(1,1) NOT NULL,
    -- The member, or NULL for someone who is not on the roster (then PersonName).
    [MemberId] [int] NULL,
    [AppointmentReasonId] [int] NULL,
    [Proxy] [varchar](100) NOT NULL,
    [PartKey] [varchar](6) NOT NULL,
    [PersonName] [nvarchar](200) NULL,
    [AppointmentDate] [date] NOT NULL,
    [StartTime] [time](0) NOT NULL,
    [Minutes] [int] NOT NULL CONSTRAINT [DF_Appointments_Minutes] DEFAULT ((15)),
    -- requested, proposed, scheduled, done, noshow, cancelled, declined.
    [Status] [varchar](10) NOT NULL CONSTRAINT [DF_Appointments_Status] DEFAULT ('scheduled'),
    [Notes] [nvarchar](2000) NULL,
    -- How to reach the person, and how they prefer (whatsapp, sms, email).
    [ContactPhone] [nvarchar](40) NULL,
    [ContactEmail] [nvarchar](200) NULL,
    [ContactChannel] [varchar](10) NULL,
    -- The person's private status link (/cita?t=...).
    [RequestToken] [uniqueidentifier] NULL,
    -- What the person wrote when asking on the public page.
    [RequestMessage] [nvarchar](1000) NULL,
    -- When it came from the public page; NULL when the secretaries booked it.
    [RequestedAt] [datetimeoffset](7) NULL,
    -- The status the person was last told about.
    [NotifiedStatus] [varchar](10) NULL,
    -- The counselor who receives the person (YSA.AppUsers); NULL is the bishop.
    [HostUserId] [int] NULL,
    -- The person confirmed they are coming (the secretaries call before); NULL: not yet. Cleared when the time changes.
    [ConfirmedAt] [datetimeoffset](7) NULL,
    -- Who marked it (YSA.AppUsers).
    [ConfirmedByUserId] [int] NULL,
    -- What the person wrote about the reason on their link (required with "other"); NULL: nothing.
    [ReasonDetail] [nvarchar](500) NULL,
    -- When the person said what the appointment is for, on their link; NULL: they have not.
    [ReasonAnsweredAt] [datetimeoffset](7) NULL,
    -- From the public page: 1 the person said the ward has their current address, 0 they wrote a new one below,
    -- NULL not asked. The page never shows the address on file; the secretaries put a new one in Miembros.
    [AddressCurrent] [bit] NULL,
    [NewAddressStreet1] [nvarchar](150) NULL,
    [NewAddressStreet2] [nvarchar](150) NULL,
    [NewAddressCity] [nvarchar](100) NULL,
    [NewAddressState] [nvarchar](100) NULL,
    [NewAddressPostalCode] [nvarchar](20) NULL,
    [IsActive]     [bit]               NOT NULL CONSTRAINT [DF_Appointments_IsActive]     DEFAULT ((1)),
    [IsDeleted]    [bit]               NOT NULL CONSTRAINT [DF_Appointments_IsDeleted]    DEFAULT ((0)),
    [ModifiedDate] [datetimeoffset](7) NOT NULL CONSTRAINT [DF_Appointments_ModifiedDate] DEFAULT (SYSDATETIMEOFFSET()),
    [ModifiedById] [uniqueidentifier]  NOT NULL CONSTRAINT [DF_Appointments_ModifiedById] DEFAULT ('E6872B58-52B2-415C-A32B-45805F95A70A'),
    [CreatedDate]  [datetimeoffset](7) NOT NULL CONSTRAINT [DF_Appointments_CreatedDate]  DEFAULT (SYSDATETIMEOFFSET()),
    [CreatedById]  [uniqueidentifier]  NOT NULL CONSTRAINT [DF_Appointments_CreatedById]  DEFAULT ('E6872B58-52B2-415C-A32B-45805F95A70A'),
    [DEX_ROW_TS]   [datetimeoffset](7) NOT NULL CONSTRAINT [DF_Appointments_DEX_ROW_TS]   DEFAULT (SYSDATETIMEOFFSET()),
    CONSTRAINT [PK_Appointments] PRIMARY KEY CLUSTERED ([AppointmentID] ASC),
    CONSTRAINT [FK_Appointments_Members] FOREIGN KEY ([MemberId]) REFERENCES [YSA].[Members] ([MemberID]),
    CONSTRAINT [FK_Appointments_HostUser] FOREIGN KEY ([HostUserId]) REFERENCES [YSA].[AppUsers] ([AppUserID]),
    CONSTRAINT [FK_Appointments_ConfirmedByUser] FOREIGN KEY ([ConfirmedByUserId]) REFERENCES [YSA].[AppUsers] ([AppUserID]),
    CONSTRAINT [FK_Appointments_AppointmentReasons] FOREIGN KEY ([AppointmentReasonId]) REFERENCES [YSA].[AppointmentReasons] ([AppointmentReasonID]),
    CONSTRAINT [UQ_Appointments_Proxy] UNIQUE ([Proxy]),
    CONSTRAINT [CK_Appointments_Status] CHECK ([Status] IN ('requested', 'proposed', 'scheduled', 'done', 'noshow', 'cancelled', 'declined')),
    CONSTRAINT [CK_Appointments_ContactChannel] CHECK ([ContactChannel] IS NULL OR [ContactChannel] IN ('whatsapp', 'sms', 'email')),
    CONSTRAINT [CK_Appointments_Minutes] CHECK ([Minutes] BETWEEN 5 AND 240),
    CONSTRAINT [CK_Appointments_Person] CHECK ([MemberId] IS NOT NULL OR [PersonName] IS NOT NULL)
);
GO
CREATE NONCLUSTERED INDEX [IX_Appointments_AppointmentDate] ON [YSA].[Appointments] ([AppointmentDate], [StartTime]) WHERE [IsActive] = 1;
GO
CREATE NONCLUSTERED INDEX [IX_Appointments_MemberId] ON [YSA].[Appointments] ([MemberId], [AppointmentDate]) WHERE [IsActive] = 1 AND [MemberId] IS NOT NULL;
GO
CREATE UNIQUE NONCLUSTERED INDEX [UX_Appointments_RequestToken] ON [YSA].[Appointments] ([RequestToken]) WHERE [RequestToken] IS NOT NULL;
GO
CREATE NONCLUSTERED INDEX [IX_Appointments_HostUserId] ON [YSA].[Appointments] ([HostUserId], [AppointmentDate]) WHERE [IsActive] = 1 AND [HostUserId] IS NOT NULL;
GO
