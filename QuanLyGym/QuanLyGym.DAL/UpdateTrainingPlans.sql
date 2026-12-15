IF OBJECT_ID(N'dbo.TrainingPlans', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.TrainingPlans (
        TrainingPlanId int IDENTITY PRIMARY KEY,
        MemberID int NOT NULL REFERENCES dbo.Members(MemberID) ON DELETE CASCADE,
        PTID int NULL REFERENCES dbo.PTs(PTID),
        Title nvarchar(200) NOT NULL, Goal nvarchar(200) NOT NULL,
        Source nvarchar(20) NOT NULL, Content nvarchar(max) NOT NULL,
        StartDate datetime2 NOT NULL, EndDate datetime2 NULL,
        IsDeleted bit NOT NULL DEFAULT 0, Nutrition nvarchar(max) NOT NULL DEFAULT N'',
        Enabled bit NOT NULL, Version rowversion NOT NULL,
        CHECK (EndDate IS NULL OR EndDate >= StartDate)
    );
    CREATE INDEX IX_TrainingPlans_MemberID ON dbo.TrainingPlans(MemberID);
    CREATE INDEX IX_TrainingPlans_PTID ON dbo.TrainingPlans(PTID);
END;

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID(N'dbo.TrainingPlans') AND name = N'IX_TrainingPlans_PTID')
    CREATE INDEX IX_TrainingPlans_PTID ON dbo.TrainingPlans(PTID);

IF COL_LENGTH(N'dbo.TrainingPlans', N'ReviewStatus') IS NULL
    ALTER TABLE dbo.TrainingPlans ADD ReviewStatus nvarchar(20) NOT NULL DEFAULT N'';
IF COL_LENGTH(N'dbo.TrainingPlans', N'ReviewedAt') IS NULL
    ALTER TABLE dbo.TrainingPlans ADD ReviewedAt datetime2 NULL;
IF COL_LENGTH(N'dbo.TrainingPlans', N'ReviewNote') IS NULL
    ALTER TABLE dbo.TrainingPlans ADD ReviewNote nvarchar(500) NOT NULL DEFAULT N'';
