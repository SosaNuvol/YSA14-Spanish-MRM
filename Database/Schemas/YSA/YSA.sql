/*
Object Type: Schema
Schema: YSA
Name: YSA
Description: Bishopric tool for the Orem YSA 14th Ward: members, callings, missionaries, converts, agendas.
Dependencies: None
Author: Andres Sosa (with Claude)
Created: 2026-11-30 (20261130_1600_CreateYSA_Schema)
Modified: 2026-11-30
*/

IF SCHEMA_ID(N'YSA') IS NULL
    EXEC (N'CREATE SCHEMA [YSA] AUTHORIZATION [dbo]');
GO
