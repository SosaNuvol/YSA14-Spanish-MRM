/*
Object Type: Table
Schema: YSA
Name: AppointmentHours
Description: The bishop's usual weekly hours for appointments: one row per weekday he sees members (Sunday 11:00-13:00,
  Tuesday and Thursday 19:30-21:30 at first). A weekday without an active row has no appointments.
Dependencies: None
Author: Andres Sosa (with Claude)
Created: 2026-12-07 (20261207_2300_AddYSA_Appointments)
Modified: 2026-12-07
*/

CREATE TABLE [YSA].[AppointmentHours]
(
    [AppointmentHourID] [int] IDENTITY(1,1) NOT NULL,
    -- 0 = Sunday ... 6 = Saturday (as JavaScript's getDay and .NET's DayOfWeek).
    [Weekday] [tinyint] NOT NULL,
    [StartTime] [time](0) NOT NULL,
    [EndTime] [time](0) NOT NULL,
    [IsActive]     [bit]               NOT NULL CONSTRAINT [DF_AppointmentHours_IsActive]     DEFAULT ((1)),
    [IsDeleted]    [bit]               NOT NULL CONSTRAINT [DF_AppointmentHours_IsDeleted]    DEFAULT ((0)),
    [ModifiedDate] [datetimeoffset](7) NOT NULL CONSTRAINT [DF_AppointmentHours_ModifiedDate] DEFAULT (SYSDATETIMEOFFSET()),
    [ModifiedById] [uniqueidentifier]  NOT NULL CONSTRAINT [DF_AppointmentHours_ModifiedById] DEFAULT ('E6872B58-52B2-415C-A32B-45805F95A70A'),
    [CreatedDate]  [datetimeoffset](7) NOT NULL CONSTRAINT [DF_AppointmentHours_CreatedDate]  DEFAULT (SYSDATETIMEOFFSET()),
    [CreatedById]  [uniqueidentifier]  NOT NULL CONSTRAINT [DF_AppointmentHours_CreatedById]  DEFAULT ('E6872B58-52B2-415C-A32B-45805F95A70A'),
    [DEX_ROW_TS]   [datetimeoffset](7) NOT NULL CONSTRAINT [DF_AppointmentHours_DEX_ROW_TS]   DEFAULT (SYSDATETIMEOFFSET()),
    CONSTRAINT [PK_AppointmentHours] PRIMARY KEY CLUSTERED ([AppointmentHourID] ASC),
    CONSTRAINT [UQ_AppointmentHours_Weekday] UNIQUE ([Weekday]),
    CONSTRAINT [CK_AppointmentHours_Weekday] CHECK ([Weekday] BETWEEN 0 AND 6),
    CONSTRAINT [CK_AppointmentHours_Times] CHECK ([EndTime] > [StartTime])
);
GO
