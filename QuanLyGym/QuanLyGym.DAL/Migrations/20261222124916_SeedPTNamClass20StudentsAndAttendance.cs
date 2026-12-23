using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace QuanLyGym.DAL.Migrations
{
    /// <inheritdoc />
    public partial class SeedPTNamClass20StudentsAndAttendance : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(@"
DECLARE @ClassID INT = (
    SELECT TOP 1 c.ClassID
    FROM Classes c
    JOIN Staffs s ON c.PTID = s.StaffID
    WHERE s.FullName LIKE N'%Nguyễn Văn Nam%'
    ORDER BY c.ClassID
);
DECLARE @PTID INT = (
    SELECT TOP 1 StaffID
    FROM Staffs
    WHERE FullName LIKE N'%Nguyễn Văn Nam%'
    ORDER BY StaffID
);

IF @ClassID IS NOT NULL AND @PTID IS NOT NULL
BEGIN
    DECLARE @CurrentCount INT = (SELECT COUNT(DISTINCT MemberID) FROM ClassEnrollments WHERE ClassID = @ClassID AND AttendanceStatus <> N'Đã hủy');
    DECLARE @Needed INT = 20 - @CurrentCount;

    IF @Needed > 0
    BEGIN
        INSERT INTO ClassEnrollments (ClassID, MemberID, EnrollmentDate, AttendanceStatus, Note)
        SELECT TOP (@Needed) @ClassID, m.MemberID, '2026-10-28', N'Đang theo học', N'Đăng ký lớp Boxing & Kickfit'
        FROM Members m
        WHERE m.MemberID NOT IN (SELECT MemberID FROM ClassEnrollments WHERE ClassID = @ClassID)
        ORDER BY m.MemberID;
    END

    ;WITH Dates AS (
        SELECT CAST('2026-11-02' AS DATE) AS d
        UNION ALL
        SELECT DATEADD(DAY, 1, d) FROM Dates WHERE d < '2026-12-21'
    ),
    SessionDates AS (
        SELECT d AS SessionDate FROM Dates WHERE DATEPART(WEEKDAY, d) IN (2, 4, 6)
    ),
    EnrolledMembers AS (
        SELECT DISTINCT TOP 20 MemberID FROM ClassEnrollments WHERE ClassID = @ClassID AND AttendanceStatus <> N'Đã hủy' ORDER BY MemberID
    )
    INSERT INTO ClassSessionAttendances (ClassID, MemberID, MarkedByPTID, SessionDate, AttendanceStatus, Note, MarkedAt)
    SELECT
        @ClassID,
        em.MemberID,
        @PTID,
        sd.SessionDate,
        CASE
            WHEN (ABS(CHECKSUM(em.MemberID, sd.SessionDate)) % 10) < 8 THEN N'Attended'
            WHEN (ABS(CHECKSUM(em.MemberID, sd.SessionDate)) % 10) = 8 THEN N'Excused'
            ELSE N'Absent'
        END,
        N'',
        DATEADD(HOUR, 19, CAST(sd.SessionDate AS DATETIME2))
    FROM EnrolledMembers em
    CROSS JOIN SessionDates sd
    WHERE NOT EXISTS (
        SELECT 1 FROM ClassSessionAttendances a
        WHERE a.ClassID = @ClassID AND a.MemberID = em.MemberID AND a.SessionDate = sd.SessionDate
    )
    OPTION (MAXRECURSION 100);
END
");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {

        }
    }
}
