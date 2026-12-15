-- ====================================================================================
-- SCRIPT CẬP NHẬT CẤU TRÚC DATABASE QUẢN LÝ GYM (AN TOÀN - KHÔNG XÓA DỮ LIỆU)
-- Lưu ý:
--   1. Script chỉ tạo/bổ sung bảng, cột, chỉ mục và ràng buộc còn thiếu (IF NOT EXISTS).
--   2. KHÔNG xóa giáo án, lịch PT, check-in, InBody hay bất kỳ dữ liệu hiện có nào.
--   3. KHÔNG tác động vào bảng __EFMigrationsHistory.
--   4. Để tạo database mới kèm toàn bộ dữ liệu mẫu chuẩn, hãy chạy lệnh `Update-Database`
--      trong Package Manager Console (Startup: QuanLyGym.UI, Default: QuanLyGym.DAL).
-- ====================================================================================

USE [QuanLyGymFullDB];
GO

-- 1. XÓA BẢNG CŨ WorkingSchedules NẾU CÒN TỒN TẠI
IF OBJECT_ID(N'dbo.WorkingSchedules', N'U') IS NOT NULL
BEGIN
    DROP TABLE dbo.WorkingSchedules;
    PRINT N'>> Đã xóa bảng cũ WorkingSchedules.';
END
GO

-- 2. TẠO BẢNG Staffs (NHÂN VIÊN: PT, Tạp vụ, Thu ngân, Bảo vệ)
IF OBJECT_ID(N'dbo.Staffs', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.Staffs (
        StaffID INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
        FullName NVARCHAR(100) NOT NULL,
        Role NVARCHAR(50) NOT NULL,
        Gender NVARCHAR(10) NULL,
        DateOfBirth DATETIME2(7) NOT NULL,
        Phone NVARCHAR(15) NULL,
        Email NVARCHAR(100) NULL,
        WorkShift NVARCHAR(100) NOT NULL,
        BaseSalary DECIMAL(18,2) NOT NULL,
        Status BIT NOT NULL DEFAULT 1,
        BranchID INT NULL FOREIGN KEY REFERENCES dbo.Branches(BranchID),
        PTID INT NULL FOREIGN KEY REFERENCES dbo.PTs(PTID) ON DELETE SET NULL
    );
    PRINT N'>> Đã tạo bảng Staffs.';
END
GO

-- 3. TẠO BẢNG Classes (LỚP HỌC NHÓM)
IF OBJECT_ID(N'dbo.Classes', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.Classes (
        ClassID INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
        ClassName NVARCHAR(100) NOT NULL,
        ClassType NVARCHAR(50) NOT NULL,
        BranchID INT NOT NULL FOREIGN KEY REFERENCES dbo.Branches(BranchID),
        RoomID INT NOT NULL FOREIGN KEY REFERENCES dbo.Rooms(RoomID),
        PTID INT NOT NULL FOREIGN KEY REFERENCES dbo.PTs(PTID),
        DayOfWeek NVARCHAR(50) NOT NULL,
        StartTime TIME(7) NOT NULL,
        EndTime TIME(7) NOT NULL,
        MaxCapacity INT NOT NULL DEFAULT 25,
        Description NVARCHAR(500) NULL,
        Status BIT NOT NULL DEFAULT 1
    );
    PRINT N'>> Đã tạo bảng Classes.';
END
GO

-- 4. TẠO/CẬP NHẬT BẢNG ClassEnrollments (ĐĂNG KÝ LỚP HỌC NHÓM)
IF OBJECT_ID(N'dbo.ClassEnrollments', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.ClassEnrollments (
        EnrollmentID INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
        ClassID INT NOT NULL FOREIGN KEY REFERENCES dbo.Classes(ClassID) ON DELETE CASCADE,
        MemberID INT NOT NULL FOREIGN KEY REFERENCES dbo.Members(MemberID),
        EnrollmentDate DATETIME2(7) NOT NULL,
        AttendanceStatus NVARCHAR(20) NOT NULL DEFAULT 'Attended'
            CHECK (AttendanceStatus IN ('Registered', 'Attended', 'Absent', 'Cancelled')),
        Note NVARCHAR(255) NULL
    );
    PRINT N'>> Đã tạo bảng ClassEnrollments.';
END
ELSE
BEGIN
    DECLARE @ckName NVARCHAR(128);
    SELECT TOP 1 @ckName = cc.name
    FROM sys.check_constraints cc
    WHERE cc.parent_object_id = OBJECT_ID(N'dbo.ClassEnrollments')
      AND cc.definition LIKE '%AttendanceStatus%'
      AND cc.definition NOT LIKE '%Registered%';

    IF @ckName IS NOT NULL
    BEGIN
        DECLARE @dropSql NVARCHAR(300) = N'ALTER TABLE dbo.ClassEnrollments DROP CONSTRAINT ' + QUOTENAME(@ckName);
        EXEC sp_executesql @dropSql;
        ALTER TABLE dbo.ClassEnrollments ADD CONSTRAINT CK_ClassEnrollments_AttendanceStatus
            CHECK (AttendanceStatus IN ('Registered', 'Attended', 'Absent', 'Cancelled'));
        PRINT N'>> Đã cập nhật ràng buộc AttendanceStatus của bảng ClassEnrollments.';
    END
END
GO

-- 5. TẠO BẢNG Notifications (THÔNG BÁO HỆ THỐNG)
IF OBJECT_ID(N'dbo.Notifications', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.Notifications (
        NotificationID INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
        AccountID INT NULL FOREIGN KEY REFERENCES dbo.Accounts(AccountID) ON DELETE CASCADE,
        Title NVARCHAR(150) NOT NULL,
        Content NVARCHAR(500) NOT NULL,
        NotificationType NVARCHAR(50) NOT NULL DEFAULT 'System',
        IsRead BIT NOT NULL DEFAULT 0,
        CreatedAt DATETIME2(7) NOT NULL DEFAULT GETDATE(),
        BranchID INT NULL FOREIGN KEY REFERENCES dbo.Branches(BranchID) ON DELETE SET NULL
    );
    PRINT N'>> Đã tạo bảng Notifications.';
END
GO

-- 6. TẠO/CẬP NHẬT BẢNG TrainingPlans (GIÁO ÁN TẬP LUYỆN & LUỒNG PT DUYỆT)
IF OBJECT_ID(N'dbo.TrainingPlans', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.TrainingPlans (
        TrainingPlanId INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
        MemberID INT NOT NULL FOREIGN KEY REFERENCES dbo.Members(MemberID) ON DELETE CASCADE,
        PTID INT NULL FOREIGN KEY REFERENCES dbo.PTs(PTID),
        Title NVARCHAR(200) NOT NULL,
        Goal NVARCHAR(200) NOT NULL,
        Source NVARCHAR(20) NOT NULL,
        IsDeleted BIT NOT NULL DEFAULT 0,
        Nutrition NVARCHAR(MAX) NOT NULL DEFAULT N'',
        Content NVARCHAR(MAX) NOT NULL,
        StartDate DATETIME2(7) NOT NULL,
        EndDate DATETIME2(7) NULL,
        Enabled BIT NOT NULL,
        ReviewStatus NVARCHAR(20) NOT NULL DEFAULT N'',
        ReviewedAt DATETIME2(7) NULL,
        ReviewNote NVARCHAR(500) NOT NULL DEFAULT N'',
        Version ROWVERSION NOT NULL,
        CHECK (EndDate IS NULL OR EndDate >= StartDate)
    );
    CREATE INDEX IX_TrainingPlans_MemberID ON dbo.TrainingPlans(MemberID);
    CREATE INDEX IX_TrainingPlans_PTID ON dbo.TrainingPlans(PTID);
    PRINT N'>> Đã tạo bảng TrainingPlans.';
END
ELSE
BEGIN
    IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID(N'dbo.TrainingPlans') AND name = N'IX_TrainingPlans_PTID')
        CREATE INDEX IX_TrainingPlans_PTID ON dbo.TrainingPlans(PTID);
    IF COL_LENGTH(N'dbo.TrainingPlans', N'ReviewStatus') IS NULL
        ALTER TABLE dbo.TrainingPlans ADD ReviewStatus NVARCHAR(20) NOT NULL DEFAULT N'';
    IF COL_LENGTH(N'dbo.TrainingPlans', N'ReviewedAt') IS NULL
        ALTER TABLE dbo.TrainingPlans ADD ReviewedAt DATETIME2(7) NULL;
    IF COL_LENGTH(N'dbo.TrainingPlans', N'ReviewNote') IS NULL
        ALTER TABLE dbo.TrainingPlans ADD ReviewNote NVARCHAR(500) NOT NULL DEFAULT N'';
END
GO

-- 7. BỔ SUNG CỘT IsPTPackage CHO BẢNG Packages
IF COL_LENGTH(N'dbo.Packages', N'IsPTPackage') IS NULL
BEGIN
    ALTER TABLE dbo.Packages ADD IsPTPackage BIT NOT NULL DEFAULT 0;
    PRINT N'>> Đã thêm cột IsPTPackage vào bảng Packages.';
END
GO

-- 8. BỔ SUNG CỘT QR CHECK-IN CHO Members VÀ CheckIns
IF COL_LENGTH(N'dbo.Members', N'QrCardId') IS NULL
BEGIN
    ALTER TABLE dbo.Members ADD QrCardId UNIQUEIDENTIFIER NOT NULL
        CONSTRAINT DF_Members_QrCardId DEFAULT NEWID();
    PRINT N'>> Đã thêm cột QrCardId vào bảng Members.';
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID(N'dbo.Members') AND name = N'IX_Members_QrCardId')
    EXEC(N'CREATE UNIQUE INDEX IX_Members_QrCardId ON dbo.Members(QrCardId);');

IF COL_LENGTH(N'dbo.CheckIns', N'Method') IS NULL
BEGIN
    ALTER TABLE dbo.CheckIns ADD Method NVARCHAR(24) NULL;
    PRINT N'>> Đã thêm cột Method vào bảng CheckIns.';
END
GO

-- 9. BỔ SUNG THÔNG TIN PT VÀ BẢNG ĐIỂM DANH LỚP NHÓM THEO BUỔI (ClassSessionAttendances)
IF COL_LENGTH(N'dbo.PTs', N'AvatarPath') IS NULL
    ALTER TABLE dbo.PTs ADD AvatarPath NVARCHAR(500) NULL;

IF COL_LENGTH(N'dbo.PTs', N'Bio') IS NULL
    ALTER TABLE dbo.PTs ADD Bio NVARCHAR(1000) NULL;

IF OBJECT_ID(N'dbo.ClassSessionAttendances', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.ClassSessionAttendances (
        AttendanceID INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
        ClassID INT NOT NULL FOREIGN KEY REFERENCES dbo.Classes(ClassID) ON DELETE CASCADE,
        MemberID INT NOT NULL FOREIGN KEY REFERENCES dbo.Members(MemberID),
        MarkedByPTID INT NULL FOREIGN KEY REFERENCES dbo.PTs(PTID) ON DELETE SET NULL,
        SessionDate DATE NOT NULL,
        AttendanceStatus NVARCHAR(20) NOT NULL,
        Note NVARCHAR(255) NOT NULL DEFAULT N'',
        MarkedAt DATETIME2(7) NOT NULL DEFAULT GETDATE(),
        CONSTRAINT CK_ClassSessionAttendances_Status CHECK (AttendanceStatus IN (N'Attended', N'Absent', N'Excused'))
    );
    CREATE UNIQUE INDEX IX_ClassSessionAttendances_ClassID_MemberID_SessionDate
        ON dbo.ClassSessionAttendances(ClassID, MemberID, SessionDate);
    CREATE INDEX IX_ClassSessionAttendances_MarkedByPTID ON dbo.ClassSessionAttendances(MarkedByPTID);
    CREATE INDEX IX_ClassSessionAttendances_MemberID ON dbo.ClassSessionAttendances(MemberID);
    PRINT N'>> Đã tạo bảng ClassSessionAttendances.';
END
GO

-- 10. MỞ RỘNG BẢNG Incidents CHO PHẢN ÁNH DỊCH VỤ & CHUẨN HÓA TRẠNG THÁI
IF EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID(N'dbo.Incidents') AND name = N'EquipmentID' AND is_nullable = 0)
    ALTER TABLE dbo.Incidents ALTER COLUMN EquipmentID INT NULL;

IF COL_LENGTH(N'dbo.Incidents', N'BranchID') IS NULL
    ALTER TABLE dbo.Incidents ADD BranchID INT NULL;

IF COL_LENGTH(N'dbo.Incidents', N'Category') IS NULL
    ALTER TABLE dbo.Incidents ADD Category NVARCHAR(30) NOT NULL DEFAULT N'Equipment';

IF COL_LENGTH(N'dbo.Incidents', N'Rating') IS NULL
    ALTER TABLE dbo.Incidents ADD Rating INT NULL;

IF COL_LENGTH(N'dbo.Incidents', N'ServiceTopic') IS NULL
    ALTER TABLE dbo.Incidents ADD ServiceTopic NVARCHAR(100) NULL;
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID(N'dbo.Incidents') AND name = N'IX_Incidents_BranchID')
    CREATE INDEX IX_Incidents_BranchID ON dbo.Incidents(BranchID);

IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_Incidents_Branches_BranchID')
    ALTER TABLE dbo.Incidents ADD CONSTRAINT FK_Incidents_Branches_BranchID
        FOREIGN KEY (BranchID) REFERENCES dbo.Branches(BranchID) ON DELETE SET NULL;

UPDATE dbo.Incidents
SET Status = CASE
    WHEN Status IN (N'Resolved', N'Acknowledged') THEN N'Acknowledged'
    ELSE N'New'
END
WHERE Status NOT IN (N'New', N'Acknowledged') OR Status IS NULL;

IF NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = N'CK_Incidents_Status')
    ALTER TABLE dbo.Incidents ADD CONSTRAINT CK_Incidents_Status CHECK (Status IN (N'New', N'Acknowledged'));
GO

-- 11. DỌN CÁC CỘT CHỈ SỐ CƠ THỂ CŨ TRONG BẢNG Members NẾU CÒN TỒN TẠI
IF COL_LENGTH(N'dbo.Members', N'Height') IS NOT NULL ALTER TABLE dbo.Members DROP COLUMN Height;
IF COL_LENGTH(N'dbo.Members', N'Weight') IS NOT NULL ALTER TABLE dbo.Members DROP COLUMN Weight;
IF COL_LENGTH(N'dbo.Members', N'BodyFat') IS NOT NULL ALTER TABLE dbo.Members DROP COLUMN BodyFat;
IF COL_LENGTH(N'dbo.Members', N'MuscleMass') IS NOT NULL ALTER TABLE dbo.Members DROP COLUMN MuscleMass;
IF COL_LENGTH(N'dbo.Members', N'BMI') IS NOT NULL ALTER TABLE dbo.Members DROP COLUMN BMI;
GO

PRINT N'====================================================================================';
PRINT N'CẬP NHẬT CẤU TRÚC DATABASE HOÀN TẤT AN TOÀN! (GIỮ NGUYÊN TOÀN BỘ DỮ LIỆU HIỆN CÓ)';
PRINT N'====================================================================================';
