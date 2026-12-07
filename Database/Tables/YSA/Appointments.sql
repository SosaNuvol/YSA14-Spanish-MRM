/*
Object Type: Table
Schema: YSA
Name: Appointments
Description: The bishop's appointments: who (a member, or a name), when (date, start time, length), why (a reason from
  YSA.AppointmentReasons) and how it went (scheduled, done, noshow, cancelled). SuperAdmin and Admin only.
Dependencies: YSA.Members, YSA.AppointmentReasons
Author: Andres Sosa (with Claude)
Created: 2026-12-07 (20261207_2300_AddYSA_Appointments)
Modified: 2026-12-07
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
    -- scheduled, done, noshow, cancelled.
    [Status] [varchar](10) NOT NULL CONSTRAINT [DF_Appointments_Status] DEFAULT ('scheduled'),
    [Notes] [nvarchar](2000) NULL,
    [IsActive]     [bit]               NOT NULL CONSTRAINT [DF_Appointments_IsActive]     DEFAULT ((1)),
    [IsDeleted]    [bit]               NOT NULL CONSTRAINT [DF_Appointments_IsDeleted]    DEFAULT ((0)),
    [ModifiedDate] [datetimeoffset](7) NOT NULL CONSTRAINT [DF_Appointments_ModifiedDate] DEFAULT (SYSDATETIMEOFFSET()),
    [ModifiedById] [uniqueidentifier]  NOT NULL CONSTRAINT [DF_Appointments_ModifiedById] DEFAULT ('E6872B58-52B2-415C-A32B-45805F95A70A'),
    [CreatedDate]  [datetimeoffset](7) NOT NULL CONSTRAINT [DF_Appointments_CreatedDate]  DEFAULT (SYSDATETIMEOFFSET()),
    [CreatedById]  [uniqueidentifier]  NOT NULL CONSTRAINT [DF_Appointments_CreatedById]  DEFAULT ('E6872B58-52B2-415C-A32B-45805F95A70A'),
    [DEX_ROW_TS]   [datetimeoffset](7) NOT NULL CONSTRAINT [DF_Appointments_DEX_ROW_TS]   DEFAULT (SYSDATETIMEOFFSET()),
    CONSTRAINT [PK_Appointments] PRIMARY KEY CLUSTERED ([AppointmentID] ASC),
    CONSTRAINT [FK_Appointments_Members] FOREIGN KEY ([MemberId]) REFERENCES [YSA].[Members] ([MemberID]),
    CONSTRAINT [FK_Appointments_AppointmentReasons] FOREIGN KEY ([AppointmentReasonId]) REFERENCES [YSA].[AppointmentReasons] ([AppointmentReasonID]),
    CONSTRAINT [UQ_Appointments_Proxy] UNIQUE ([Proxy]),
    CONSTRAINT [CK_Appointments_Status] CHECK ([Status] IN ('scheduled', 'done', 'noshow', 'cancelled')),
    CONSTRAINT [CK_Appointments_Minutes] CHECK ([Minutes] BETWEEN 5 AND 240),
    CONSTRAINT [CK_Appointments_Person] CHECK ([MemberId] IS NOT NULL OR [PersonName] IS NOT NULL)
);
GO
CREATE NONCLUSTERED INDEX [IX_Appointments_AppointmentDate] ON [YSA].[Appointments] ([AppointmentDate], [StartTime]) WHERE [IsActive] = 1;
GO
CREATE NONCLUSTERED INDEX [IX_Appointments_MemberId] ON [YSA].[Appointments] ([MemberId], [AppointmentDate]) WHERE [IsActive] = 1 AND [MemberId] IS NOT NULL;
GO
