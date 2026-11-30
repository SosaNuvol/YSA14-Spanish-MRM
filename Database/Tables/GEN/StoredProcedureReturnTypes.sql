/*
Object Type: Table
Schema: GEN
Name: StoredProcedureReturnTypes
Description: Lookup the AutoGenerator (AGC) reads to pick the C# return type of each stored procedure wrapper.
  Same shape as in SOL_MAIN; no audit tail, because AGC reads these exact columns.
Dependencies: None
Author: Andres Sosa (with Claude)
Created: 2026-11-30 (20261130_1640_AddGEN_StoredProcedureReturnTypes)
Modified: 2026-11-30
*/

CREATE TABLE [GEN].[StoredProcedureReturnTypes]
(
    [StoredProcedureReturnTypeID] [int] IDENTITY(1,1) NOT NULL,
    [SchemaName] [varchar](50) NOT NULL,
    [SPROCName] [varchar](50) NOT NULL,
    -- C# type the generated wrapper returns, for example int or List<SomeRow>.
    [CSharpReturnType] [nvarchar](50) NOT NULL,
    CONSTRAINT [PK_StoredProcedureReturnTypes] PRIMARY KEY CLUSTERED ([StoredProcedureReturnTypeID] ASC)
);
GO
