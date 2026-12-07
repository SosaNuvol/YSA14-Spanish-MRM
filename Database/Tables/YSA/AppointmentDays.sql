/*
Object Type: Table
Schema: YSA
Name: AppointmentDays
Description: A change to the usual hours on one date: other hours (Sunday from 10:00 instead of 11:00), an extra day,
  or closed (no appointments that day).
Dependencies: None
Author: Andres Sosa (with Claude)
Created: 2026-12-07 (20261207_2300_AddYSA_Appointments)
Modified: 2026-12-07
*/

CREATE TABLE [YSA].[AppointmentDays]
(
    [AppointmentDayID] [int] IDENTITY(1,1) NOT NULL,
    [DayDate] [date] NOT NULL,
    -- The hours that day, instead of the weekly ones (for example 10:00 instead of 11:00). NULL when closed.
    [StartTime] [time](0) NULL,
    [EndTime] [time](0) NULL,
    -- The bishop does not see anyone that day (travel, stake conference...).
    [IsClosed] [bit] NOT NULL CONSTRAINT [DF_AppointmentDays_IsClosed] DEFAULT ((0)),
    [Notes] [nvarchar](500) NULL,
    [IsActive]     [bit]               NOT NULL CONSTRAINT [DF_AppointmentDays_IsActive]     DEFAULT ((1)),
    [IsDeleted]    [bit]               NOT NULL CONSTRAINT [DF_AppointmentDays_IsDeleted]    DEFAULT ((0)),
    [ModifiedDate] [datetimeoffset](7) NOT NULL CONSTRAINT [DF_AppointmentDays_ModifiedDate] DEFAULT (SYSDATETIMEOFFSET()),
    [ModifiedById] [uniqueidentifier]  NOT NULL CONSTRAINT [DF_AppointmentDays_ModifiedById] DEFAULT ('E6872B58-52B2-415C-A32B-45805F95A70A'),
    [CreatedDate]  [datetimeoffset](7) NOT NULL CONSTRAINT [DF_AppointmentDays_CreatedDate]  DEFAULT (SYSDATETIMEOFFSET()),
    [CreatedById]  [uniqueidentifier]  NOT NULL CONSTRAINT [DF_AppointmentDays_CreatedById]  DEFAULT ('E6872B58-52B2-415C-A32B-45805F95A70A'),
    [DEX_ROW_TS]   [datetimeoffset](7) NOT NULL CONSTRAINT [DF_AppointmentDays_DEX_ROW_TS]   DEFAULT (SYSDATETIMEOFFSET()),
    CONSTRAINT [PK_AppointmentDays] PRIMARY KEY CLUSTERED ([AppointmentDayID] ASC),
    CONSTRAINT [UQ_AppointmentDays_DayDate] UNIQUE ([DayDate]),
    CONSTRAINT [CK_AppointmentDays_Times] CHECK (([IsClosed] = 1 AND [StartTime] IS NULL AND [EndTime] IS NULL)
        OR ([IsClosed] = 0 AND [StartTime] IS NOT NULL AND [EndTime] IS NOT NULL AND [EndTime] > [StartTime]))
);
GO
