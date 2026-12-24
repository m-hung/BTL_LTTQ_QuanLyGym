-- ====================================================================================
-- SCRIPT BỔ SUNG DỮ LIỆU CHO 3 CHI NHÁNH (PHÒNG TẬP, THIẾT BỊ, HỌC VIÊN, NHÂN VIÊN,
-- DOANH THU & BẢO TRÌ THIẾT BỊ TRẢI DÀI 12 THÁNG)
-- Database: QuanLyGymFullDB
-- ====================================================================================

USE [QuanLyGymFullDB];
GO
SET QUOTED_IDENTIFIER ON;
SET NOCOUNT ON;
BEGIN TRANSACTION;

BEGIN TRY
    -- ================================================================================
    -- 1. THÊM PHÒNG TẬP CHO 3 CHI NHÁNH (Mỗi chi nhánh +2 phòng)
    -- ================================================================================
    DECLARE @BranchID INT = 1;
    WHILE @BranchID <= 3
    BEGIN
        IF NOT EXISTS (SELECT 1 FROM dbo.Rooms WHERE BranchID = @BranchID AND RoomName = N'Phòng Yoga & Stretching')
        BEGIN
            INSERT INTO dbo.Rooms (RoomName, RoomType, Capacity, Description, Status, BranchID)
            VALUES (N'Phòng Yoga & Stretching', N'Functional', 25, N'Phòng tập Yoga, giãn cơ và phục hồi thể lực', 1, @BranchID);
        END

        IF NOT EXISTS (SELECT 1 FROM dbo.Rooms WHERE BranchID = @BranchID AND RoomName = N'Phòng GroupX & Cycling')
        BEGIN
            INSERT INTO dbo.Rooms (RoomName, RoomType, Capacity, Description, Status, BranchID)
            VALUES (N'Phòng GroupX & Cycling', N'Cardio', 30, N'Phòng tập nhóm Zumba, Aerobic và đạp xe trong nhà', 1, @BranchID);
        END

        SET @BranchID = @BranchID + 1;
    END
    PRINT N'>> Đã thêm phòng tập cho 3 chi nhánh.';

    -- ================================================================================
    -- 2. THÊM THIẾT BỊ CHO 3 CHI NHÁNH (Mỗi chi nhánh +6 thiết bị)
    -- ================================================================================
    DECLARE @EquipTemplates TABLE (
        Idx INT,
        EquipName NVARCHAR(100),
        RoomType NVARCHAR(50),
        Price DECIMAL(18,2),
        Descr NVARCHAR(255)
    );
    INSERT INTO @EquipTemplates VALUES
        (1, N'Máy chạy bộ Matrix T7xe', N'Cardio', 45000000, N'Máy chạy bộ thương mại màn hình cảm ứng'),
        (2, N'Xe đạp tập Spinning Pro', N'Cardio', 18000000, N'Xe đạp kháng lực từ tính chuyên dụng GroupX'),
        (3, N'Giàn tạ đa năng Smith Machine', N'Gym', 52000000, N'Khung gánh tạ an toàn có thanh dẫn hướng'),
        (4, N'Máy ép ngực Pec Deck Fly', N'Gym', 32000000, N'Máy tập cơ ngực và vai sau'),
        (5, N'Thảm tập Yoga & Bóng Pilates', N'Functional', 3500000, N'Bộ dụng cụ tập Yoga và giãn cơ cao cấp'),
        (6, N'Bộ tạ tay Dumbbell 2-40kg', N'Gym', 28000000, N'Bộ tạ đơn bọc cao su kèm giá đỡ 3 tầng');

    SET @BranchID = 1;
    WHILE @BranchID <= 3
    BEGIN
        DECLARE @EqIdx INT = 1;
        WHILE @EqIdx <= 6
        BEGIN
            DECLARE @EqCode NVARCHAR(50) = CONCAT(N'EQ-CN', @BranchID, N'-2026-', RIGHT('00' + CAST(@EqIdx AS VARCHAR(2)), 2));
            IF NOT EXISTS (SELECT 1 FROM dbo.Equipments WHERE EquipmentCode = @EqCode)
            BEGIN
                DECLARE @TargetRoomType NVARCHAR(50);
                DECLARE @EqName NVARCHAR(100);
                DECLARE @EqPrice DECIMAL(18,2);
                DECLARE @EqDesc NVARCHAR(255);

                SELECT @EqName = EquipName, @TargetRoomType = RoomType, @EqPrice = Price, @EqDesc = Descr
                FROM @EquipTemplates WHERE Idx = @EqIdx;

                DECLARE @RoomID INT;
                SELECT TOP 1 @RoomID = RoomID FROM dbo.Rooms WHERE BranchID = @BranchID AND RoomType = @TargetRoomType ORDER BY RoomID DESC;
                IF @RoomID IS NULL
                    SELECT TOP 1 @RoomID = RoomID FROM dbo.Rooms WHERE BranchID = @BranchID ORDER BY RoomID;

                INSERT INTO dbo.Equipments (RoomID, EquipmentName, EquipmentCode, PurchaseDate, Price, Status, Description)
                VALUES (@RoomID, @EqName, @EqCode, DATEADD(MONTH, -12, GETDATE()), @EqPrice, N'Tốt', @EqDesc);
            END
            SET @EqIdx = @EqIdx + 1;
        END
        SET @BranchID = @BranchID + 1;
    END
    PRINT N'>> Đã thêm thiết bị cho 3 chi nhánh.';

    -- ================================================================================
    -- 3. THÊM HỌC VIÊN CHO 3 CHI NHÁNH (Mỗi chi nhánh +5 học viên)
    -- ================================================================================
    DECLARE @MemberNames TABLE (Idx INT, FullName NVARCHAR(100), Gender NVARCHAR(10));
    INSERT INTO @MemberNames VALUES
        (1, N'Nguyễn Minh Khôi', N'Nam'),
        (2, N'Trần Thảo Vy', N'Nữ'),
        (3, N'Lê Hoàng Phúc', N'Nam'),
        (4, N'Phạm Ngọc Hân', N'Nữ'),
        (5, N'Võ Quốc Bảo', N'Nam');

    SET @BranchID = 1;
    WHILE @BranchID <= 3
    BEGIN
        DECLARE @MemIdx INT = 1;
        WHILE @MemIdx <= 5
        BEGIN
            DECLARE @Username NVARCHAR(50) = CONCAT(N'hv_cn', @BranchID, N'_2026_', @MemIdx);
            IF NOT EXISTS (SELECT 1 FROM dbo.Accounts WHERE Username = @Username)
            BEGIN
                DECLARE @MName NVARCHAR(100), @MGender NVARCHAR(10);
                SELECT @MName = FullName, @MGender = Gender FROM @MemberNames WHERE Idx = @MemIdx;
                DECLARE @FullMName NVARCHAR(100) = CONCAT(@MName, N' (CN', @BranchID, N')');
                DECLARE @MEmail NVARCHAR(100) = CONCAT(@Username, N'@gym.vn');
                DECLARE @MPhone NVARCHAR(15) = CONCAT(N'09', @BranchID, N'887766', @MemIdx);

                INSERT INTO dbo.Accounts (Username, PasswordHash, Role, Status, CreatedAt, Email)
                VALUES (@Username, N'123456', N'Member', 1, DATEADD(MONTH, -12, GETDATE()), @MEmail);

                DECLARE @NewAccID INT = SCOPE_IDENTITY();

                INSERT INTO dbo.Members (AccountID, FullName, Gender, DateOfBirth, Phone, Email, Address, Avatar, CreatedAt, BranchID, QrCardId)
                VALUES (
                    @NewAccID,
                    @FullMName,
                    @MGender,
                    DATEADD(YEAR, -(20 + @MemIdx * 2), GETDATE()),
                    @MPhone,
                    @MEmail,
                    CONCAT(N'Chi nhánh ', @BranchID, N', TP.HCM'),
                    N'',
                    DATEADD(MONTH, -12, GETDATE()),
                    @BranchID,
                    NEWID()
                );
            END
            SET @MemIdx = @MemIdx + 1;
        END
        SET @BranchID = @BranchID + 1;
    END
    PRINT N'>> Đã thêm học viên cho 3 chi nhánh.';

    -- ================================================================================
    -- 4. THÊM NHÂN VIÊN CHO 3 CHI NHÁNH (Mỗi chi nhánh +4 nhân viên đủ vai trò)
    -- ================================================================================
    DECLARE @StaffTemplates TABLE (Idx INT, FullName NVARCHAR(100), Role NVARCHAR(50), Gender NVARCHAR(10), Shift NVARCHAR(100), Salary DECIMAL(18,2));
    INSERT INTO @StaffTemplates VALUES
        (1, N'Đặng Tuấn Kiệt', N'PT', N'Nam', N'Ca Sáng (06:00 - 14:00)', 12000000),
        (2, N'Huỳnh Mai Anh', N'Thu ngân', N'Nữ', N'Ca Chiều (14:00 - 22:00)', 8500000),
        (3, N'Bùi Thị Lan', N'Tạp vụ', N'Nữ', N'Ca Sáng (06:00 - 14:00)', 6500000),
        (4, N'Trịnh Văn Hùng', N'Bảo vệ', N'Nam', N'Ca Tối (18:00 - 22:00)', 7000000);

    SET @BranchID = 1;
    WHILE @BranchID <= 3
    BEGIN
        DECLARE @StIdx INT = 1;
        WHILE @StIdx <= 4
        BEGIN
            DECLARE @StPhone NVARCHAR(15) = CONCAT(N'09', @BranchID, N'554433', @StIdx);
            IF NOT EXISTS (SELECT 1 FROM dbo.Staffs WHERE Phone = @StPhone)
            BEGIN
                DECLARE @SName NVARCHAR(100), @SRole NVARCHAR(50), @SGender NVARCHAR(10), @SShift NVARCHAR(100), @SSalary DECIMAL(18,2);
                SELECT @SName = FullName, @SRole = Role, @SGender = Gender, @SShift = Shift, @SSalary = Salary
                FROM @StaffTemplates WHERE Idx = @StIdx;

                INSERT INTO dbo.Staffs (FullName, Role, Gender, DateOfBirth, Phone, Email, WorkShift, BaseSalary, Status, BranchID, PTID)
                VALUES (
                    CONCAT(@SName, N' - CN', @BranchID),
                    @SRole,
                    @SGender,
                    DATEADD(YEAR, -(24 + @StIdx * 3), GETDATE()),
                    @StPhone,
                    CONCAT(N'staff_cn', @BranchID, N'_', @StIdx, N'@gym.vn'),
                    @SShift,
                    @SSalary,
                    1,
                    @BranchID,
                    NULL
                );
            END
            SET @StIdx = @StIdx + 1;
        END
        SET @BranchID = @BranchID + 1;
    END
    PRINT N'>> Đã thêm nhân viên cho 3 chi nhánh.';

    -- ================================================================================
    -- 5. THÊM DOANH THU (Memberships) & BẢO TRÌ THIẾT BỊ (EquipmentMaintenances)
    --    TRẢI DÀI 12 THÁNG CHO 3 CHI NHÁNH
    -- ================================================================================
    DECLARE @MonthOffset INT = 11; -- Từ 11 tháng trước đến tháng hiện tại (0) = 12 tháng
    WHILE @MonthOffset >= 0
    BEGIN
        DECLARE @TargetDate DATETIME2(7) = DATEADD(MONTH, -@MonthOffset, GETDATE());
        DECLARE @MonthStart DATETIME2(7) = DATEFROMPARTS(YEAR(@TargetDate), MONTH(@TargetDate), 1);

        SET @BranchID = 1;
        WHILE @BranchID <= 3
        BEGIN
            -- 5a. Thêm 3 giao dịch Memberships mỗi tháng cho mỗi chi nhánh
            DECLARE @RevIdx INT = 1;
            WHILE @RevIdx <= 3
            BEGIN
                DECLARE @PkgID INT = ((@MonthOffset + @RevIdx + @BranchID) % 4) + 1;
                DECLARE @PkgDuration INT, @PkgPrice DECIMAL(18,2);
                SELECT @PkgDuration = Duration, @PkgPrice = Price FROM dbo.Packages WHERE PackageID = @PkgID;

                DECLARE @RandMemberID INT;
                SELECT TOP 1 @RandMemberID = MemberID
                FROM dbo.Members
                WHERE BranchID = @BranchID
                ORDER BY NEWID();

                IF @RandMemberID IS NOT NULL
                BEGIN
                    DECLARE @RegDate DATETIME2(7) = DATEADD(DAY, (@RevIdx * 7) % 25, @MonthStart);
                    DECLARE @EndDate DATETIME2(7) = DATEADD(DAY, @PkgDuration, @RegDate);
                    DECLARE @MStatus NVARCHAR(50) = CASE WHEN @EndDate < GETDATE() THEN N'Hết hạn' ELSE N'Đang hoạt động' END;

                    INSERT INTO dbo.Memberships (MemberID, PackageID, RegisterDate, StartDate, EndDate, Price, UsedPTSessions, Status, CreatedAt, BranchID, PriceAtPurchase)
                    VALUES (@RandMemberID, @PkgID, @RegDate, @RegDate, @EndDate, @PkgPrice, 0, @MStatus, @RegDate, @BranchID, @PkgPrice);
                END

                SET @RevIdx = @RevIdx + 1;
            END

            -- 5b. Thêm 2 bản ghi bảo trì thiết bị mỗi tháng cho mỗi chi nhánh
            DECLARE @MaintIdx INT = 1;
            WHILE @MaintIdx <= 2
            BEGIN
                DECLARE @RandEquipID INT;
                SELECT TOP 1 @RandEquipID = e.EquipmentID
                FROM dbo.Equipments e
                INNER JOIN dbo.Rooms r ON e.RoomID = r.RoomID
                WHERE r.BranchID = @BranchID
                ORDER BY NEWID();

                IF @RandEquipID IS NOT NULL
                BEGIN
                    DECLARE @MaintDate DATETIME2(7) = DATEADD(DAY, (@MaintIdx * 10) % 26, @MonthStart);
                    DECLARE @MaintCost DECIMAL(18,2) = 400000 + ((@MonthOffset + @MaintIdx + @BranchID) % 6) * 200000;
                    DECLARE @MaintStatus NVARCHAR(50) = CASE WHEN @MonthOffset = 0 AND @MaintIdx = 2 THEN N'Đang xử lý' ELSE N'Hoàn thành' END;

                    INSERT INTO dbo.EquipmentMaintenances (EquipmentID, MaintenanceDate, NextMaintenanceDate, Description, Cost, Status)
                    VALUES (
                        @RandEquipID,
                        @MaintDate,
                        DATEADD(MONTH, 3, @MaintDate),
                        CONCAT(N'Bảo trì định kỳ tháng ', MONTH(@MaintDate), N'/', YEAR(@MaintDate), N' - Chi nhánh ', @BranchID),
                        @MaintCost,
                        @MaintStatus
                    );
                END

                SET @MaintIdx = @MaintIdx + 1;
            END

            SET @BranchID = @BranchID + 1;
        END

        SET @MonthOffset = @MonthOffset - 1;
    END
    PRINT N'>> Đã thêm doanh thu và bảo trì thiết bị trải dài 12 tháng cho 3 chi nhánh.';

    COMMIT TRANSACTION;
    PRINT N'>> HOÀN TẤT CẬP NHẬT DATABASE THÀNH CÔNG!';
END TRY
BEGIN CATCH
    ROLLBACK TRANSACTION;
    DECLARE @ErrMsg NVARCHAR(4000) = ERROR_MESSAGE();
    RAISERROR(@ErrMsg, 16, 1);
END CATCH
GO
