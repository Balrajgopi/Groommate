-- GroomMate Feature Upgrade Script
-- Adds Password Reset fields to Users table

IF NOT EXISTS (
    SELECT * FROM sys.columns 
    WHERE object_id = OBJECT_ID(N'[dbo].[Users]') AND name = 'ResetToken'
)
BEGIN
    ALTER TABLE [dbo].[Users] ADD [ResetToken] [nvarchar](max) NULL;
    ALTER TABLE [dbo].[Users] ADD [ResetTokenExpiry] [datetime] NULL;
    PRINT 'Added ResetToken and ResetTokenExpiry to Users table.';
END
ELSE
BEGIN
    PRINT 'ResetToken fields already exist.';
END
GO
