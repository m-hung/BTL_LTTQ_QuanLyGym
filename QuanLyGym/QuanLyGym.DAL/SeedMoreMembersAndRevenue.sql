-- ====================================================================================
-- SCRIPT BỔ SUNG THÊM HỌC VIÊN VÀ DOANH THU CHO 3 CHI NHÁNH
-- Database: QuanLyGymFullDB
-- ====================================================================================

USE [QuanLyGymFullDB];
GO
SET QUOTED_IDENTIFIER ON;
SET NOCOUNT ON;
BEGIN TRANSACTION;

BEGIN TRY
    -- ================================================================================
    -- 1. THÊM 15 HỌC VIÊN MỚI CHO MỖI CHI NHÁNH (Tổng +45 học viên)
    -- ================================================================================
    DECLARE @MoreNames TABLE (Idx INT, FullName NVARCHAR(100), Gender NVARCHAR(10));
    INSERT INTO @MoreNames VALUES
        (1,  N'Nguyễn Hoàng Nam',   N'Nam'),
        (2,  N'Trần Thị Thu Hà',    N'Nữ'),
        (3,  N'Lê Minh Tuấn',       N'Nam'),
        (4,  N'Phạm Bảo Ngọc',      N'Nữ'),
        (5,  N'Huỳnh Đức Thịnh',    N'Nam'),
        (6,  N'Vũ Thị Phương Linh', N'Nữ'),
        (7,  N'Đặng Quang Vinh',    N'Nam'),
        (8,  N'Bùi Thanh Trúc',     N'Nữ'),
        (9,  N'Đỗ Gia Huy',         N'Nam'),
        (10, N'Ngô Khánh Huyền',    N'Nữ'),
        (11, N'Dương Tấn Phát',     N'Nam'),
        (12, N'Lý Mỹ Duyên',        N'Nữ'),
        (13, N'Trương Công Danh',   N'Nam'),
        (14, N'Phan Thảo Nhi',      N'Nữ'),
        (15, N'Hồ Anh Khoa',        N'Nam');

    DECLARE @BranchID INT = 1;
    WHILE @BranchID <= 3
    BEGIN
        DECLARE @MemIdx INT = 1;
        WHILE @MemIdx <= 15
        BEGIN
            DECLARE @Username NVARCHAR(50) = CONCAT(N'hv2_cn', @BranchID, N'_2026_', RIGHT('00' + CAST(@MemIdx AS VARCHAR(2)), 2));
            IF NOT EXISTS (SELECT 1 FROM dbo.Accounts WHERE Username = @Username)
            BEGIN
                DECLARE @MName NVARCHAR(100), @MGender NVARCHAR(10);
                SELECT @MName = FullName, @MGender = Gender FROM @MoreNames WHERE Idx = @MemIdx;
                DECLARE @FullMName NVARCHAR(100) = CONCAT(@MName, N' (CN', @BranchID, N')');
                DECLARE @MEmail NVARCHAR(100) = CONCAT(@Username, N'@gym.vn');
                DECLARE @MPhone NVARCHAR(15) = CONCAT(N'08', @BranchID, N'7766', RIGHT('00' + CAST(@MemIdx AS VARCHAR(2)), 2));

                INSERT INTO dbo.Accounts (Username, PasswordHash, Role, Status, CreatedAt, Email)
                VALUES (@Username, N'123456', N'Member', 1, DATEADD(MONTH, -(@MemIdx % 12), GETDATE()), @MEmail);

                DECLARE @NewAccID INT = SCOPE_IDENTITY();

                INSERT INTO dbo.Members (AccountID, FullName, Gender, DateOfBirth, Phone, Email, Address, Avatar, CreatedAt, BranchID, QrCardId)
                VALUES (
                    @NewAccID,
                    @FullMName,
                    @MGender,
                    DATEADD(YEAR, -(19 + @MemIdx), GETDATE()),
                    @MPhone,
                    @MEmail,
                    CONCAT(N'Chi nhánh ', @BranchID, N', TP.HCM'),
                    N'',
                    DATEADD(MONTH, -(@MemIdx % 12), GETDATE()),
                    @BranchID,
                    NEWID()
                );
            END
            SET @MemIdx = @MemIdx + 1;
        END
        SET @BranchID = @BranchID + 1;
    END
    PRINT N'>> Đã thêm 15 học viên mới cho mỗi chi nhánh.';

    -- ================================================================================
    -- 2. THÊM DOANH THU (Memberships) TRẢI DÀI 12 THÁNG CHO 3 CHI NHÁNH
    --    (Mỗi chi nhánh +5 giao dịch/tháng x 12 tháng = +60 giao dịch/chi nhánh)
    -- ================================================================================
    DECLARE @MonthOffset INT = 11;
    WHILE @MonthOffset >= 0
    BEGIN
        DECLARE @TargetDate DATETIME2(7) = DATEADD(MONTH, -@MonthOffset, GETDATE());
        DECLARE @MonthStart DATETIME2(7) = DATEFROMPARTS(YEAR(@TargetDate), MONTH(@TargetDate), 1);

        SET @BranchID = 1;
        WHILE @BranchID <= 3
        BEGIN
            DECLARE @RevIdx INT = 1;
            WHILE @RevIdx <= 5
            BEGIN
                DECLARE @PkgID INT = ((@MonthOffset + @RevIdx * 3 + @BranchID) % 4) + 1;
                DECLARE @PkgDuration INT, @PkgPrice DECIMAL(18,2);
                SELECT @PkgDuration = Duration, @PkgPrice = Price FROM dbo.Packages WHERE PackageID = @PkgID;

                DECLARE @RandMemberID INT;
                SELECT TOP 1 @RandMemberID = MemberID
                FROM dbo.Members
                WHERE BranchID = @BranchID AND MemberID NOT IN (1, 2) AND FullName NOT LIKE N'%Thu Hà%' AND FullName NOT LIKE N'%Khánh Hưng%'
                ORDER BY NEWID();

                IF @RandMemberID IS NOT NULL
                BEGIN
                    DECLARE @RegDate DATETIME2(7) = DATEADD(DAY, (@RevIdx * 5) % 27, @MonthStart);
                    DECLARE @EndDate DATETIME2(7) = DATEADD(DAY, @PkgDuration, @RegDate);
                    DECLARE @MStatus NVARCHAR(50) = CASE WHEN @EndDate < GETDATE() THEN N'Hết hạn' ELSE N'Đang hoạt động' END;

                    INSERT INTO dbo.Memberships (MemberID, PackageID, RegisterDate, StartDate, EndDate, Price, UsedPTSessions, Status, CreatedAt, BranchID, PriceAtPurchase)
                    VALUES (@RandMemberID, @PkgID, @RegDate, @RegDate, @EndDate, @PkgPrice, 0, @MStatus, @RegDate, @BranchID, @PkgPrice);
                END

                SET @RevIdx = @RevIdx + 1;
            END
            SET @BranchID = @BranchID + 1;
        END

        SET @MonthOffset = @MonthOffset - 1;
    END
    PRINT N'>> Đã thêm doanh thu (5 giao dịch/tháng/chi nhánh x 12 tháng).';

    COMMIT TRANSACTION;
    PRINT N'>> HOÀN TẤT BỔ SUNG HỌC VIÊN VÀ DOANH THU!';
END TRY
BEGIN CATCH
    ROLLBACK TRANSACTION;
    DECLARE @ErrMsg NVARCHAR(4000) = ERROR_MESSAGE();
    RAISERROR(@ErrMsg, 16, 1);
END CATCH
GO
