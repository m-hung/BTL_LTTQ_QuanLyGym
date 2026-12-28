using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace QuanLyGym.DAL.Migrations
{
    /// <inheritdoc />
    public partial class NormalizeMembershipsAndHV00002 : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(@"
SET NOCOUNT ON;
SET XACT_ABORT ON;

DECLARE @CutoffDate DATE = '2026-12-28';
DECLARE @DefaultHash NVARCHAR(255) = N'PBKDF2$100000$6nqYawHporBDCQpOTdXZdA==$HJcSl22pVMBm2pEqQMq0C/h8wthaCgMd1P2n7IfzI7o=';

-- ============================================================================
-- 1. CHUẨN HÓA MÃ HỘI VIÊN, THẺ QR & TÁCH TÀI KHOẢN DÙNG CHUNG (1 ACC = 1 MEMBER)
-- ============================================================================
UPDATE dbo.Members
SET MemberCode = CONCAT(N'HV', RIGHT('00000' + CAST(MemberID AS VARCHAR(10)), 5))
WHERE MemberCode IS NULL OR LTRIM(RTRIM(MemberCode)) = N'';

UPDATE dbo.Members
SET QrCardId = NEWID()
WHERE QrCardId = '00000000-0000-0000-0000-000000000000';

DECLARE @SharedMembers TABLE (Seq INT IDENTITY(1,1), MemberID INT, MemberCode NVARCHAR(20), CreatedAt DATETIME2);
INSERT INTO @SharedMembers (MemberID, MemberCode, CreatedAt)
SELECT m.MemberID, m.MemberCode, m.CreatedAt
FROM dbo.Members m
WHERE NOT EXISTS (SELECT 1 FROM dbo.Accounts a WHERE a.AccountID = m.AccountID AND a.Role = N'Member')
   OR EXISTS (SELECT 1 FROM dbo.Members m0 WHERE m0.AccountID = m.AccountID AND m0.MemberID < m.MemberID)
ORDER BY m.MemberID;

DECLARE @idx INT = 1, @SharedCnt INT = (SELECT COUNT(*) FROM @SharedMembers);
WHILE @idx <= @SharedCnt
BEGIN
    DECLARE @SMemID INT, @SMemCode NVARCHAR(20), @SCreated DATETIME2;
    SELECT @SMemID = MemberID, @SMemCode = MemberCode, @SCreated = CreatedAt
    FROM @SharedMembers WHERE Seq = @idx;

    DECLARE @SBaseUser NVARCHAR(50) = CONCAT(N'member_', LOWER(@SMemCode));
    IF EXISTS (SELECT 1 FROM dbo.Accounts WHERE Username = @SBaseUser)
        SET @SBaseUser = CONCAT(N'member_hv_', CAST(@SMemID AS NVARCHAR(10)));

    DECLARE @SEmail NVARCHAR(100) = CONCAT(LOWER(@SMemCode), N'@quanlygym.vn');
    IF EXISTS (SELECT 1 FROM dbo.Accounts WHERE Email = @SEmail)
        SET @SEmail = CONCAT(N'hv_', CAST(@SMemID AS NVARCHAR(10)), N'_', RIGHT(CONVERT(VARCHAR(36), NEWID()), 4), N'@quanlygym.vn');

    INSERT INTO dbo.Accounts (Username, PasswordHash, Role, Status, CreatedAt, Email)
    VALUES (@SBaseUser, @DefaultHash, N'Member', 1, ISNULL(@SCreated, '2026-06-01'), @SEmail);

    DECLARE @SNewAccID INT = SCOPE_IDENTITY();
    UPDATE dbo.Members
    SET AccountID = @SNewAccID,
        Email = CASE WHEN Email IS NULL OR LTRIM(RTRIM(Email)) = N'' OR Email = N'nguyenkhanhhung2512@gmail.com' THEN @SEmail ELSE Email END
    WHERE MemberID = @SMemID;

    SET @idx = @idx + 1;
END;

-- ============================================================================
-- 2. CHỈNH ĐĂNG KÝ LỚP TẬP NHÓM CỦA HV00002 (CHỈ THAM GIA LỚP BOXING)
-- ============================================================================
IF EXISTS (SELECT 1 FROM dbo.Members WHERE MemberID = 2)
BEGIN
    DECLARE @HV2Branch INT = ISNULL((SELECT BranchID FROM dbo.Members WHERE MemberID = 2), 1);
    DECLARE @BoxingClassID INT = (
        SELECT TOP 1 ClassID
        FROM dbo.Classes
        WHERE (ClassType = N'Boxing' OR ClassName LIKE N'%Boxing%')
        ORDER BY CASE WHEN BranchID = @HV2Branch THEN 0 ELSE 1 END, ClassID
    );

    IF @BoxingClassID IS NOT NULL
    BEGIN
        DELETE FROM dbo.ClassEnrollments
        WHERE MemberID = 2 AND ClassID <> @BoxingClassID;

        DELETE FROM dbo.ClassSessionAttendances
        WHERE MemberID = 2 AND ClassID <> @BoxingClassID;

        -- Nếu có nhiều hơn 1 dòng ở lớp Boxing thì chỉ giữ lại 1 dòng đang tham gia
        ;WITH BoxingDup AS (
            SELECT EnrollmentID,
                   ROW_NUMBER() OVER (
                       ORDER BY CASE WHEN AttendanceStatus <> N'Cancelled' THEN 0 ELSE 1 END,
                                EnrollmentDate DESC, EnrollmentID DESC
                   ) AS rn
            FROM dbo.ClassEnrollments
            WHERE MemberID = 2 AND ClassID = @BoxingClassID
        )
        DELETE FROM BoxingDup WHERE rn > 1;

        IF EXISTS (SELECT 1 FROM dbo.ClassEnrollments WHERE MemberID = 2 AND ClassID = @BoxingClassID)
        BEGIN
            UPDATE dbo.ClassEnrollments
            SET AttendanceStatus = CASE WHEN AttendanceStatus = N'Cancelled' THEN N'Attended' ELSE AttendanceStatus END
            WHERE MemberID = 2 AND ClassID = @BoxingClassID;
        END
        ELSE
        BEGIN
            INSERT INTO dbo.ClassEnrollments (ClassID, MemberID, EnrollmentDate, AttendanceStatus, Note)
            VALUES (@BoxingClassID, 2, '2026-12-08T19:51:42', N'Attended', N'Hội viên đăng ký tham gia lớp tập nhóm');
        END
    END
END;

-- ============================================================================
-- 3. THỐNG NHẤT 100% TRẠNG THÁI GÓI TẬP: 'Đang hoạt động' VÀ 'Hết hạn'
-- ============================================================================
UPDATE dbo.Memberships
SET Status = CASE
        WHEN CAST(EndDate AS DATE) >= @CutoffDate
             AND ISNULL(Status, N'') NOT IN (N'Hết hạn', N'Háº¿t háº¡n', N'Expired', N'Cancelled', N'Đã hủy')
        THEN N'Đang hoạt động'
        ELSE N'Hết hạn'
    END,
    PriceAtPurchase = CASE WHEN PriceAtPurchase > 0 THEN PriceAtPurchase ELSE Price END;

-- ============================================================================
-- 4. CHUẨN HÓA TÊN GÓI TẬP & LỊCH SỬ GÓI TẬP CỦA HV00002 (1 GÓI KIM CƯƠNG ACTIVE + 3 GÓI HẾT HẠN)
-- ============================================================================
UPDATE dbo.Packages SET PackageName = N'Gói Đồng (Basic 1 Tháng)', Duration = 30, IsPTPackage = 0, TotalPTSessions = 0 WHERE PackageID = 1 AND PackageName IN (N'Classic', N'Basic', N'Gói Đồng');
UPDATE dbo.Packages SET PackageName = N'Gói Bạc (Standard 3 Tháng)', Duration = 90, IsPTPackage = 0, TotalPTSessions = 0 WHERE PackageID = 2 AND PackageName IN (N'Silver', N'Standard', N'Gói Bạc');
UPDATE dbo.Packages SET PackageName = N'Gói Vàng (VIP 6 Tháng kèm PT)', Duration = 180, IsPTPackage = 1, TotalPTSessions = 24 WHERE PackageID = 3 AND PackageName IN (N'Gold', N'Platinum', N'Gói Vàng');
UPDATE dbo.Packages SET PackageName = N'Gói Kim Cương (VVIP 1 Năm kèm PT)', Duration = 365, IsPTPackage = 1, TotalPTSessions = 48 WHERE PackageID = 4 AND PackageName IN (N'VIP Diamond', N'Diamond', N'Gói Kim Cương');

DECLARE @DiamondPkgID INT = (
    SELECT TOP 1 PackageID
    FROM dbo.Packages
    WHERE Status = 1 AND (PackageName LIKE N'%Kim Cương%' OR PackageName LIKE N'%Diamond%')
    ORDER BY CASE WHEN PackageName LIKE N'%Kim Cương%' THEN 0 ELSE 1 END, Price DESC, PackageID DESC
);
IF @DiamondPkgID IS NULL
    SELECT TOP 1 @DiamondPkgID = PackageID FROM dbo.Packages ORDER BY Price DESC, PackageID DESC;

DECLARE @HV2KeepActive INT = NULL;
DECLARE @HV2Exp1 INT = NULL, @HV2Exp2 INT = NULL, @HV2Exp3 INT = NULL;

IF EXISTS (SELECT 1 FROM dbo.Members WHERE MemberID = 2)
BEGIN
    SELECT TOP 1 @HV2KeepActive = MembershipID
    FROM dbo.Memberships
    WHERE MemberID = 2 AND Status = N'Đang hoạt động'
    ORDER BY CASE WHEN MembershipID = 18 THEN 0 ELSE 1 END,
             CASE WHEN PackageID = @DiamondPkgID THEN 0 ELSE 1 END,
             UsedPTSessions DESC, EndDate DESC, MembershipID DESC;

    IF @HV2KeepActive IS NULL
    BEGIN
        SELECT TOP 1 @HV2KeepActive = MembershipID
        FROM dbo.Memberships
        WHERE MemberID = 2
        ORDER BY EndDate DESC, MembershipID DESC;
    END

    IF @HV2KeepActive IS NOT NULL AND @DiamondPkgID IS NOT NULL
    BEGIN
        DECLARE @DiamondPrice DECIMAL(18,2) = ISNULL((SELECT Price FROM dbo.Packages WHERE PackageID = @DiamondPkgID), 8000000);
        UPDATE dbo.Memberships
        SET PackageID = @DiamondPkgID,
            BranchID = 1,
            StartDate = '2026-07-01T00:00:00',
            EndDate = '2027-07-01T00:00:00',
            Status = N'Đang hoạt động',
            UsedPTSessions = CASE WHEN UsedPTSessions > 0 THEN UsedPTSessions ELSE 22 END,
            Price = CASE WHEN PackageID = @DiamondPkgID THEN Price ELSE @DiamondPrice END,
            PriceAtPurchase = CASE WHEN PackageID = @DiamondPkgID AND PriceAtPurchase > 0 THEN PriceAtPurchase ELSE @DiamondPrice END
        WHERE MembershipID = @HV2KeepActive;
    END

    -- Chọn tối đa 3 gói hết hạn ngắn hạn của HV00002 để xếp lịch sử nối tiếp đẹp trước 01/07/2026
    DECLARE @HV2ExpiredPick TABLE (Ord INT IDENTITY(1,1), MembershipID INT, Duration INT);
    INSERT INTO @HV2ExpiredPick (MembershipID, Duration)
    SELECT TOP 3 ms.MembershipID, ISNULL(p.Duration, 30)
    FROM dbo.Memberships ms
    LEFT JOIN dbo.Packages p ON ms.PackageID = p.PackageID
    WHERE ms.MemberID = 2
      AND ms.Status = N'Hết hạn'
      AND (@HV2KeepActive IS NULL OR ms.MembershipID <> @HV2KeepActive)
    ORDER BY ISNULL(p.Duration, 30) ASC,
             ms.RegisterDate ASC, ms.MembershipID ASC;

    SELECT @HV2Exp1 = MembershipID FROM @HV2ExpiredPick WHERE Ord = 1;
    SELECT @HV2Exp2 = MembershipID FROM @HV2ExpiredPick WHERE Ord = 2;
    SELECT @HV2Exp3 = MembershipID FROM @HV2ExpiredPick WHERE Ord = 3;

    IF @HV2Exp1 IS NOT NULL
    BEGIN
        DECLARE @D1 INT = (SELECT Duration FROM @HV2ExpiredPick WHERE Ord = 1);
        IF @D1 > 90 SET @D1 = 30;
        DECLARE @S1 DATE = '2026-01-08';
        DECLARE @E1 DATE = DATEADD(DAY, @D1, @S1);
        UPDATE dbo.Memberships SET StartDate = @S1, EndDate = @E1, Status = N'Hết hạn' WHERE MembershipID = @HV2Exp1;

        IF @HV2Exp2 IS NOT NULL
        BEGIN
            DECLARE @D2 INT = (SELECT Duration FROM @HV2ExpiredPick WHERE Ord = 2);
            IF @D2 > 90 SET @D2 = 30;
            DECLARE @S2 DATE = DATEADD(DAY, 4, @E1);
            DECLARE @E2 DATE = DATEADD(DAY, @D2, @S2);
            UPDATE dbo.Memberships SET StartDate = @S2, EndDate = @E2, Status = N'Hết hạn' WHERE MembershipID = @HV2Exp2;

            IF @HV2Exp3 IS NOT NULL
            BEGIN
                DECLARE @D3 INT = (SELECT Duration FROM @HV2ExpiredPick WHERE Ord = 3);
                IF @D3 > 90 SET @D3 = 90;
                DECLARE @S3 DATE = DATEADD(DAY, 4, @E2);
                DECLARE @E3 DATE = DATEADD(DAY, @D3, @S3);
                IF @E3 >= '2026-06-28'
                BEGIN
                    SET @E3 = '2026-06-25';
                    SET @S3 = DATEADD(DAY, -@D3, @E3);
                END
                UPDATE dbo.Memberships SET StartDate = @S3, EndDate = @E3, Status = N'Hết hạn' WHERE MembershipID = @HV2Exp3;
            END
        END
    END
END;

-- ============================================================================
-- 5. MỖI TÀI KHOẢN TỐI ĐA 1 GÓI 'Đang hoạt động'
--    ĐẨY CÁC GÓI CÒN HẠN DƯ SANG HỘI VIÊN KHÁC / HỘI VIÊN MỚI (TRỪ KHÁNH HƯNG & THU HÀ)
-- ============================================================================
DECLARE @SurplusActive TABLE (
    Seq INT IDENTITY(1,1),
    MembershipID INT,
    BranchID INT,
    StartDate DATETIME2
);

-- 5a. Gom các gói 'Đang hoạt động' dư từ HV00002 và tất cả các hội viên khác
;WITH ActiveRanked AS (
    SELECT ms.MembershipID,
           ms.MemberID,
           ISNULL(ms.BranchID, ISNULL(m.BranchID, 1)) AS EffectiveBranchID,
           ms.StartDate,
           ROW_NUMBER() OVER (
               PARTITION BY ms.MemberID
               ORDER BY
                   CASE WHEN ms.MemberID = 2 AND ms.MembershipID = @HV2KeepActive THEN 0
                        WHEN ms.MemberID = 2 THEN 99
                        ELSE 1 END,
                   CASE WHEN EXISTS (SELECT 1 FROM dbo.Schedules s WHERE s.MemberID = ms.MemberID)
                             AND ISNULL(p.IsPTPackage, 0) = 1 THEN 0 ELSE 1 END,
                   ISNULL(p.IsPTPackage, 0) DESC,
                   ms.UsedPTSessions DESC,
                   ms.EndDate DESC,
                   ms.MembershipID DESC
           ) AS rn
    FROM dbo.Memberships ms
    JOIN dbo.Members m ON ms.MemberID = m.MemberID
    LEFT JOIN dbo.Packages p ON ms.PackageID = p.PackageID
    WHERE ms.Status = N'Đang hoạt động'
)
INSERT INTO @SurplusActive (MembershipID, BranchID, StartDate)
SELECT MembershipID, EffectiveBranchID, StartDate
FROM ActiveRanked
WHERE rn > 1
ORDER BY EffectiveBranchID, MembershipID;

-- 5b. Ưu tiên gán cho các hội viên hiện có đang chưa có gói 'Đang hoạt động' nào
--     (TUYỆT ĐỐI TRỪ HV00002, Khánh Hưng và Thu Hà)
DECLARE @FreeExisting TABLE (
    RowId INT IDENTITY(1,1),
    MemberID INT,
    BranchID INT,
    Used BIT DEFAULT 0
);

INSERT INTO @FreeExisting (MemberID, BranchID)
SELECT m.MemberID, ISNULL(m.BranchID, 1)
FROM dbo.Members m
WHERE m.MemberID <> 2
  AND m.FullName NOT LIKE N'%Khánh Hưng%'
  AND m.FullName NOT LIKE N'%Thu Hà%'
  AND NOT EXISTS (
      SELECT 1 FROM dbo.Memberships ms
      WHERE ms.MemberID = m.MemberID AND ms.Status = N'Đang hoạt động'
  )
ORDER BY m.MemberID;

-- Bảng họ tên tiếng Việt tự nhiên để tạo thêm tài khoản hội viên mới (không chứa 'Hưng' hay 'Hà')
DECLARE @Surnames TABLE (Id INT, Val NVARCHAR(20));
INSERT INTO @Surnames VALUES
(0,N'Nguyễn'),(1,N'Trần'),(2,N'Lê'),(3,N'Phạm'),(4,N'Hoàng'),
(5,N'Huỳnh'),(6,N'Phan'),(7,N'Vũ'),(8,N'Võ'),(9,N'Đặng'),
(10,N'Bùi'),(11,N'Đỗ'),(12,N'Hồ'),(13,N'Ngô'),(14,N'Dương'),
(15,N'Lý'),(16,N'Trương'),(17,N'Đinh'),(18,N'Lâm'),(19,N'Mai');

DECLARE @MidMale TABLE (Id INT, Val NVARCHAR(20));
INSERT INTO @MidMale VALUES
(0,N'Minh'),(1,N'Quốc'),(2,N'Gia'),(3,N'Hoàng'),(4,N'Đức'),
(5,N'Tuấn'),(6,N'Anh'),(7,N'Thanh'),(8,N'Bảo'),(9,N'Thành');

DECLARE @FirstMale TABLE (Id INT, Val NVARCHAR(20));
INSERT INTO @FirstMale VALUES
(0,N'Khoa'),(1,N'Tuấn'),(2,N'Nam'),(3,N'Phúc'),(4,N'Khang'),
(5,N'Thịnh'),(6,N'Đạt'),(7,N'Long'),(8,N'Huy'),(9,N'Kiệt'),
(10,N'Quân'),(11,N'Vinh'),(12,N'Sơn'),(13,N'Bách'),(14,N'Khôi');

DECLARE @MidFemale TABLE (Id INT, Val NVARCHAR(20));
INSERT INTO @MidFemale VALUES
(0,N'Thị'),(1,N'Ngọc'),(2,N'Phương'),(3,N'Thanh'),(4,N'Bảo'),
(5,N'Khánh'),(6,N'Mỹ'),(7,N'Thảo'),(8,N'Mai'),(9,N' Quỳnh');

DECLARE @FirstFemale TABLE (Id INT, Val NVARCHAR(20));
INSERT INTO @FirstFemale VALUES
(0,N'Linh'),(1,N'Anh'),(2,N'Vy'),(3,N'Trâm'),(4,N'Nhi'),
(5,N'Châu'),(6,N'Hân'),(7,N'Ngân'),(8,N'Trang'),(9,N'Duyên'),
(10,N'Quỳnh'),(11,N'Mai'),(12,N'Lan'),(13,N'Hương'),(14,N'Thảo');

DECLARE @SurplusCnt INT = (SELECT COUNT(*) FROM @SurplusActive);
DECLARE @sIdx INT = 1;
DECLARE @NameSeed INT = 1;

WHILE @sIdx <= @SurplusCnt
BEGIN
    DECLARE @CurMsID INT, @CurBrID INT, @CurStart DATETIME2;
    SELECT @CurMsID = MembershipID, @CurBrID = BranchID, @CurStart = StartDate
    FROM @SurplusActive WHERE Seq = @sIdx;

    DECLARE @TargetMemID INT;
    DECLARE @FreeRowId INT;
    SET @TargetMemID = NULL;
    SET @FreeRowId = NULL;

    SELECT TOP 1 @FreeRowId = RowId, @TargetMemID = MemberID
    FROM @FreeExisting
    WHERE Used = 0
    ORDER BY CASE WHEN BranchID = @CurBrID THEN 0 ELSE 1 END, RowId;

    IF @TargetMemID IS NOT NULL
    BEGIN
        UPDATE @FreeExisting SET Used = 1 WHERE RowId = @FreeRowId;
        UPDATE dbo.Memberships SET MemberID = @TargetMemID WHERE MembershipID = @CurMsID;
    END
    ELSE
    BEGIN
        -- Tạo mới 1 Account + 1 Member chuẩn 1-1
        DECLARE @IsFemale BIT = CASE WHEN (@NameSeed % 2) = 0 THEN 1 ELSE 0 END;
        DECLARE @Sur NVARCHAR(20) = (SELECT Val FROM @Surnames WHERE Id = (@NameSeed * 7) % 20);
        DECLARE @Mid NVARCHAR(20), @Fir NVARCHAR(20), @Gen NVARCHAR(10);

        IF @IsFemale = 1
        BEGIN
            SET @Gen = N'Nữ';
            SET @Mid = LTRIM((SELECT Val FROM @MidFemale WHERE Id = (@NameSeed * 3) % 10));
            SET @Fir = (SELECT Val FROM @FirstFemale WHERE Id = (@NameSeed * 11) % 15);
        END
        ELSE
        BEGIN
            SET @Gen = N'Nam';
            SET @Mid = (SELECT Val FROM @MidMale WHERE Id = (@NameSeed * 3) % 10);
            SET @Fir = (SELECT Val FROM @FirstMale WHERE Id = (@NameSeed * 11) % 15);
        END

        DECLARE @GenFullName NVARCHAR(100) = CONCAT(@Sur, N' ', @Mid, N' ', @Fir);
        DECLARE @NextNum INT = (SELECT ISNULL(MAX(MemberID), 0) + 1 FROM dbo.Members);
        DECLARE @NewUsername NVARCHAR(50) = CONCAT(N'hv_2026_', RIGHT('0000' + CAST(@NextNum AS VARCHAR(10)), 4));
        WHILE EXISTS (SELECT 1 FROM dbo.Accounts WHERE Username = @NewUsername)
        BEGIN
            SET @NextNum = @NextNum + 1;
            SET @NewUsername = CONCAT(N'hv_2026_', RIGHT('0000' + CAST(@NextNum AS VARCHAR(10)), 4));
        END

        DECLARE @NewEmail NVARCHAR(100) = CONCAT(@NewUsername, N'@quanlygym.vn');
        WHILE EXISTS (SELECT 1 FROM dbo.Accounts WHERE Email = @NewEmail)
        BEGIN
            SET @NextNum = @NextNum + 1;
            SET @NewEmail = CONCAT(N'hv_2026_', RIGHT('0000' + CAST(@NextNum AS VARCHAR(10)), 4), N'@quanlygym.vn');
        END

        DECLARE @NewPhone NVARCHAR(15) = CONCAT(N'09', CAST((@CurBrID % 9) + 1 AS VARCHAR(1)), RIGHT('0000000' + CAST(1000000 + @NextNum * 37 AS VARCHAR(10)), 7));
        DECLARE @NewAddr NVARCHAR(255) = CASE @CurBrID
            WHEN 1 THEN N'Quận 1, TP. HCM'
            WHEN 2 THEN N'Quận Bình Thạnh, TP. HCM'
            ELSE N'Quận 7, TP. HCM'
        END;
        DECLARE @CreatedTime DATETIME2 = ISNULL(@CurStart, '2026-08-01');

        INSERT INTO dbo.Accounts (Username, PasswordHash, Role, Status, CreatedAt, Email)
        VALUES (@NewUsername, @DefaultHash, N'Member', 1, @CreatedTime, @NewEmail);

        DECLARE @CreatedAccID INT = SCOPE_IDENTITY();

        INSERT INTO dbo.Members (MemberCode, QrCardId, AccountID, FullName, Gender, DateOfBirth, Phone, Email, Address, Avatar, CreatedAt, BranchID)
        VALUES (
            N'',
            NEWID(),
            @CreatedAccID,
            @GenFullName,
            @Gen,
            DATEADD(DAY, -((@NameSeed * 53) % 3600), CAST('2004-06-15' AS DATE)),
            @NewPhone,
            @NewEmail,
            @NewAddr,
            N'',
            @CreatedTime,
            @CurBrID
        );

        DECLARE @CreatedMemID INT = SCOPE_IDENTITY();
        UPDATE dbo.Members
        SET MemberCode = CONCAT(N'HV', RIGHT('00000' + CAST(@CreatedMemID AS VARCHAR(10)), 5))
        WHERE MemberID = @CreatedMemID;

        UPDATE dbo.Memberships
        SET MemberID = @CreatedMemID
        WHERE MembershipID = @CurMsID;

        SET @NameSeed = @NameSeed + 1;
    END

    SET @sIdx = @sIdx + 1;
END;

-- ============================================================================
-- 6. PHÂN BỔ CÁC GÓI 'Hết hạn' DƯ THỪA & SẮP XẾP THỜI GIAN NỐI TIẾP HỢP LÝ
--    (KHÔNG ĐẨY VÀO HV00002, KHÁNH HƯNG VÀ THU HÀ)
-- ============================================================================
DECLARE @SurplusExpired TABLE (
    Seq INT IDENTITY(1,1),
    MembershipID INT,
    BranchID INT
);

-- 6a. Gom toàn bộ gói 'Hết hạn' dư của HV00002 (ngoài 3 gói đã chọn)
--     và các gói 'Hết hạn' vượt quá 2 gói/người ở các hội viên khác
;WITH ExpiredRanked AS (
    SELECT ms.MembershipID,
           ms.MemberID,
           ISNULL(ms.BranchID, ISNULL(m.BranchID, 1)) AS EffectiveBranchID,
           ROW_NUMBER() OVER (
               PARTITION BY ms.MemberID
               ORDER BY ms.RegisterDate DESC, ms.EndDate DESC, ms.MembershipID DESC
           ) AS rn
    FROM dbo.Memberships ms
    JOIN dbo.Members m ON ms.MemberID = m.MemberID
    WHERE ms.Status = N'Hết hạn'
      AND ms.MemberID <> 2
)
INSERT INTO @SurplusExpired (MembershipID, BranchID)
SELECT ms.MembershipID, ISNULL(ms.BranchID, 1)
FROM dbo.Memberships ms
WHERE ms.MemberID = 2
  AND ms.Status = N'Hết hạn'
  AND ms.MembershipID NOT IN (ISNULL(@HV2Exp1, -1), ISNULL(@HV2Exp2, -1), ISNULL(@HV2Exp3, -1))
UNION ALL
SELECT MembershipID, EffectiveBranchID
FROM ExpiredRanked
WHERE rn > 2;

-- 6b. Chia đều các gói 'Hết hạn' dư sang các hội viên hợp lệ đang có ít hơn 2 gói hết hạn
DECLARE @ExpTargets TABLE (
    TargetIdx INT IDENTITY(1,1),
    MemberID INT,
    BranchID INT,
    ExpCount INT
);

INSERT INTO @ExpTargets (MemberID, BranchID, ExpCount)
SELECT m.MemberID,
       ISNULL(m.BranchID, 1),
       (SELECT COUNT(*) FROM dbo.Memberships ms WHERE ms.MemberID = m.MemberID AND ms.Status = N'Hết hạn'
        AND ms.MembershipID NOT IN (SELECT MembershipID FROM @SurplusExpired))
FROM dbo.Members m
WHERE m.MemberID <> 2
  AND m.FullName NOT LIKE N'%Khánh Hưng%'
  AND m.FullName NOT LIKE N'%Thu Hà%';

DECLARE @ExpTotal INT = (SELECT COUNT(*) FROM @SurplusExpired);
DECLARE @eIdx INT = 1;

WHILE @eIdx <= @ExpTotal
BEGIN
    DECLARE @EMsID INT, @EBrID INT;
    SELECT @EMsID = MembershipID, @EBrID = BranchID FROM @SurplusExpired WHERE Seq = @eIdx;

    DECLARE @PickedRow INT, @PickedMem INT;
    SET @PickedRow = NULL;
    SET @PickedMem = NULL;
    SELECT TOP 1 @PickedRow = TargetIdx, @PickedMem = MemberID
    FROM @ExpTargets
    ORDER BY ExpCount ASC,
             CASE WHEN BranchID = @EBrID THEN 0 ELSE 1 END,
             TargetIdx ASC;

    IF @PickedMem IS NOT NULL
    BEGIN
        UPDATE dbo.Memberships SET MemberID = @PickedMem WHERE MembershipID = @EMsID;
        UPDATE @ExpTargets SET ExpCount = ExpCount + 1 WHERE TargetIdx = @PickedRow;
    END

    SET @eIdx = @eIdx + 1;
END;

-- 6c. Sắp xếp lại StartDate -> EndDate của các gói 'Hết hạn' trên từng hội viên (trừ HV00002 đã xếp chuẩn)
--     sao cho nối tiếp nhau theo dòng thời gian, không chồng lấn và kết thúc trước gói 'Đang hoạt động'
DECLARE @TimelineMembers TABLE (Seq INT IDENTITY(1,1), MemberID INT);
INSERT INTO @TimelineMembers (MemberID)
SELECT DISTINCT MemberID
FROM dbo.Memberships
WHERE Status = N'Hết hạn' AND MemberID <> 2
ORDER BY MemberID;

DECLARE @MemExpList TABLE (Ord INT, MembershipID INT, Duration INT);
DECLARE @tmIdx INT = 1, @tmCnt INT = (SELECT COUNT(*) FROM @TimelineMembers);
WHILE @tmIdx <= @tmCnt
BEGIN
    DECLARE @TMemberID INT;
    SET @TMemberID = (SELECT MemberID FROM @TimelineMembers WHERE Seq = @tmIdx);
    DECLARE @ActiveStartDate DATE;
    SET @ActiveStartDate = (
        SELECT MIN(CAST(StartDate AS DATE))
        FROM dbo.Memberships
        WHERE MemberID = @TMemberID AND Status = N'Đang hoạt động'
    );

    DECLARE @CursorBefore DATE;
    SET @CursorBefore = CASE
        WHEN @ActiveStartDate IS NOT NULL AND @ActiveStartDate <= '2026-12-24' THEN @ActiveStartDate
        ELSE '2026-12-20'
    END;

    DELETE FROM @MemExpList;

    INSERT INTO @MemExpList (Ord, MembershipID, Duration)
    SELECT ROW_NUMBER() OVER (ORDER BY ms.RegisterDate DESC, ms.EndDate DESC, ms.MembershipID DESC),
           ms.MembershipID,
           CASE WHEN ISNULL(p.Duration, 30) > 180 THEN 180 WHEN ISNULL(p.Duration, 30) < 15 THEN 30 ELSE p.Duration END
    FROM dbo.Memberships ms
    LEFT JOIN dbo.Packages p ON ms.PackageID = p.PackageID
    WHERE ms.MemberID = @TMemberID AND ms.Status = N'Hết hạn';

    DECLARE @meIdx INT, @meCnt INT;
    SET @meIdx = 1;
    SET @meCnt = (SELECT COUNT(*) FROM @MemExpList);
    WHILE @meIdx <= @meCnt
    BEGIN
        DECLARE @MeMsID INT, @MeDur INT;
        SELECT @MeMsID = MembershipID, @MeDur = Duration FROM @MemExpList WHERE Ord = @meIdx;

        DECLARE @AdjEnd DATE = DATEADD(DAY, -3, @CursorBefore);
        DECLARE @AdjStart DATE = DATEADD(DAY, -@MeDur, @AdjEnd);

        UPDATE dbo.Memberships
        SET StartDate = @AdjStart,
            EndDate = @AdjEnd,
            Status = N'Hết hạn'
        WHERE MembershipID = @MeMsID;

        SET @CursorBefore = @AdjStart;
        SET @meIdx = @meIdx + 1;
    END

    SET @tmIdx = @tmIdx + 1;
END;

-- ============================================================================
-- 7. BỔ SUNG CHỈ SỐ INBODY CƠ BẢN CHO HỘI VIÊN MỚI TẠO (NẾU CHƯA CÓ)
-- ============================================================================
INSERT INTO [dbo].[Progresses]
    ([MemberID], [PTID], [RecordDate], [Height], [Weight], [BodyFat], [MuscleMass], [BMI], [Chest], [Waist], [Hip], [Arm], [Thigh], [Note])
SELECT
    m.[MemberID],
    1,
    '2026-12-20T00:00:00.000',
    CAST(165.0 + (m.[MemberID] % 15) AS decimal(5,2)),
    CAST(58.0 + (m.[MemberID] % 20) AS decimal(5,2)),
    CAST(18.0 + (m.[MemberID] % 10) AS decimal(5,2)),
    CAST(26.0 + (m.[MemberID] % 12) AS decimal(5,2)),
    CAST(ROUND((58.0 + (m.[MemberID] % 20)) / POWER((165.0 + (m.[MemberID] % 15)) / 100.0, 2), 2) AS decimal(5,2)),
    CAST(88.0 + (m.[MemberID] % 12) AS decimal(5,2)),
    CAST(72.0 + (m.[MemberID] % 14) AS decimal(5,2)),
    CAST(90.0 + (m.[MemberID] % 10) AS decimal(5,2)),
    CAST(29.0 + (m.[MemberID] % 7) AS decimal(5,2)),
    CAST(50.0 + (m.[MemberID] % 9) AS decimal(5,2)),
    N'Chỉ số đo InBody định kỳ'
FROM [dbo].[Members] m
WHERE NOT EXISTS (
    SELECT 1 FROM [dbo].[Progresses] p WHERE p.[MemberID] = m.[MemberID]
);
");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
        }
    }
}
