using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace QuanLyGym.DAL.Migrations
{
    /// <inheritdoc />
    public partial class AddTrainingPlans : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                IF OBJECT_ID(N'dbo.TrainingPlans', N'U') IS NULL
                BEGIN
                    CREATE TABLE [dbo].[TrainingPlans] (
                        [TrainingPlanId] int NOT NULL IDENTITY,
                        [MemberID] int NOT NULL,
                        [PTID] int NULL,
                        [Title] nvarchar(200) NOT NULL,
                        [Goal] nvarchar(200) NOT NULL,
                        [Source] nvarchar(20) NOT NULL,
                        [IsDeleted] bit NOT NULL DEFAULT 0,
                        [Nutrition] nvarchar(max) NOT NULL DEFAULT N'',
                        [Content] nvarchar(max) NOT NULL,
                        [StartDate] datetime2 NOT NULL,
                        [EndDate] datetime2 NULL,
                        [Enabled] bit NOT NULL,
                        [Version] rowversion NOT NULL,
                        CONSTRAINT [PK_TrainingPlans] PRIMARY KEY ([TrainingPlanId]),
                        CONSTRAINT [FK_TrainingPlans_Members_MemberID] FOREIGN KEY ([MemberID]) REFERENCES [dbo].[Members] ([MemberID]) ON DELETE CASCADE,
                        CONSTRAINT [FK_TrainingPlans_PTs_PTID] FOREIGN KEY ([PTID]) REFERENCES [dbo].[PTs] ([PTID])
                    );
                    CREATE INDEX [IX_TrainingPlans_MemberID] ON [dbo].[TrainingPlans] ([MemberID]);
                    CREATE INDEX [IX_TrainingPlans_PTID] ON [dbo].[TrainingPlans] ([PTID]);
                END;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                IF OBJECT_ID(N'dbo.TrainingPlans', N'U') IS NOT NULL
                BEGIN
                    DROP TABLE [dbo].[TrainingPlans];
                END;
                """);
        }
    }
}
