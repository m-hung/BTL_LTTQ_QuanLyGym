using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace QuanLyGym.DAL.Migrations
{
    /// <inheritdoc />
    public partial class SeedPTNam5MoreMembers : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(@"
IF NOT EXISTS (SELECT 1 FROM [dbo].[Schedules] WHERE [PTID] = 1 AND [MemberID] = 13)
    INSERT INTO [dbo].[Schedules] ([MemberID], [PTID], [RoomID], [TrainingDate], [StartTime], [EndTime], [TrainingType], [Status], [Note])
    VALUES (13, 1, 1, '2026-12-18T00:00:00.000', '08:00:00', '09:00:00', N'PT 1-1', N'Completed', N'Giảm mỡ bụng, tăng sức bền');

IF NOT EXISTS (SELECT 1 FROM [dbo].[Schedules] WHERE [PTID] = 1 AND [MemberID] = 21)
    INSERT INTO [dbo].[Schedules] ([MemberID], [PTID], [RoomID], [TrainingDate], [StartTime], [EndTime], [TrainingType], [Status], [Note])
    VALUES (21, 1, 1, '2026-12-19T00:00:00.000', '09:30:00', '10:30:00', N'PT 1-1', N'Completed', N'Tăng cơ thân trên');

IF NOT EXISTS (SELECT 1 FROM [dbo].[Schedules] WHERE [PTID] = 1 AND [MemberID] = 22)
    INSERT INTO [dbo].[Schedules] ([MemberID], [PTID], [RoomID], [TrainingDate], [StartTime], [EndTime], [TrainingType], [Status], [Note])
    VALUES (22, 1, 1, '2026-12-20T00:00:00.000', '14:00:00', '15:00:00', N'PT 1-1', N'Completed', N'Cải thiện thể lực & tim mạch');

IF NOT EXISTS (SELECT 1 FROM [dbo].[Schedules] WHERE [PTID] = 1 AND [MemberID] = 23)
    INSERT INTO [dbo].[Schedules] ([MemberID], [PTID], [RoomID], [TrainingDate], [StartTime], [EndTime], [TrainingType], [Status], [Note])
    VALUES (23, 1, 1, '2026-12-21T00:00:00.000', '16:00:00', '17:00:00', N'PT 1-1', N'Completed', N'Săn chắc toàn thân');

IF NOT EXISTS (SELECT 1 FROM [dbo].[Schedules] WHERE [PTID] = 1 AND [MemberID] = 24)
    INSERT INTO [dbo].[Schedules] ([MemberID], [PTID], [RoomID], [TrainingDate], [StartTime], [EndTime], [TrainingType], [Status], [Note])
    VALUES (24, 1, 1, '2026-12-22T00:00:00.000', '17:30:00', '18:30:00', N'PT 1-1', N'Completed', N'Tăng sức mạnh cơ chân và lưng');
");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {

        }
    }
}
