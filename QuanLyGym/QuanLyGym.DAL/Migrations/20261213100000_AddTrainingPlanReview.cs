using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace QuanLyGym.DAL.Migrations;

[DbContext(typeof(AppDbContext))]
[Migration("20261213100000_AddTrainingPlanReview")]
public sealed class AddTrainingPlanReview : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) => migrationBuilder.Sql("""
        IF COL_LENGTH(N'dbo.TrainingPlans', N'ReviewStatus') IS NULL
            ALTER TABLE dbo.TrainingPlans ADD ReviewStatus nvarchar(20) NOT NULL DEFAULT N'';
        IF COL_LENGTH(N'dbo.TrainingPlans', N'ReviewedAt') IS NULL
            ALTER TABLE dbo.TrainingPlans ADD ReviewedAt datetime2 NULL;
        IF COL_LENGTH(N'dbo.TrainingPlans', N'ReviewNote') IS NULL
            ALTER TABLE dbo.TrainingPlans ADD ReviewNote nvarchar(500) NOT NULL DEFAULT N'';
        """);

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn("ReviewStatus", "TrainingPlans");
        migrationBuilder.DropColumn("ReviewedAt", "TrainingPlans");
        migrationBuilder.DropColumn("ReviewNote", "TrainingPlans");
    }
}
