-- Migration: Support From–To date ranges on dbo.BranchClosures
-- Idempotent: safe to re-run
SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
GO

IF COL_LENGTH('dbo.BranchClosures', 'ClosureEndDate') IS NULL
BEGIN
    ALTER TABLE dbo.BranchClosures
        ADD ClosureEndDate DATE NULL;
END;
GO

UPDATE dbo.BranchClosures
SET ClosureEndDate = ClosureDate
WHERE ClosureEndDate IS NULL;
GO

ALTER TABLE dbo.BranchClosures
    ALTER COLUMN ClosureEndDate DATE NOT NULL;
GO

IF NOT EXISTS (
    SELECT 1 FROM sys.check_constraints
    WHERE name = 'CK_BranchClosures_DateRange'
      AND parent_object_id = OBJECT_ID('dbo.BranchClosures')
)
BEGIN
    ALTER TABLE dbo.BranchClosures
        ADD CONSTRAINT CK_BranchClosures_DateRange CHECK (ClosureEndDate >= ClosureDate);
END;
GO
