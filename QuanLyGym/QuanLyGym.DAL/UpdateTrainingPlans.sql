IF OBJECT_ID(N'dbo.TrainingPlans', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.TrainingPlans (
        TrainingPlanId int IDENTITY PRIMARY KEY,
        MemberID int NOT NULL REFERENCES dbo.Members(MemberID),
        PTID int NULL REFERENCES dbo.PTs(PTID),
        Title nvarchar(200) NOT NULL, Goal nvarchar(200) NOT NULL,
        Source nvarchar(20) NOT NULL, Content nvarchar(max) NOT NULL,
        StartDate datetime2 NOT NULL, EndDate datetime2 NULL,
        IsDeleted bit NOT NULL DEFAULT 0, Nutrition nvarchar(max) NOT NULL DEFAULT N'',
        Enabled bit NOT NULL, Version rowversion NOT NULL,
        CHECK (EndDate IS NULL OR EndDate >= StartDate)
    );
    CREATE INDEX IX_TrainingPlans_MemberID ON dbo.TrainingPlans(MemberID);
END;
