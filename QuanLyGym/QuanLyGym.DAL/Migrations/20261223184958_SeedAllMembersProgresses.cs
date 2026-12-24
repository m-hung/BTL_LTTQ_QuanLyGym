using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace QuanLyGym.DAL.Migrations
{
    /// <inheritdoc />
    public partial class SeedAllMembersProgresses : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(@"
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
