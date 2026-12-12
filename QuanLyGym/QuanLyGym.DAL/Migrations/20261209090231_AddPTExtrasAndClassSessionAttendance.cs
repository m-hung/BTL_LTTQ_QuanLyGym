using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace QuanLyGym.DAL.Migrations
{
    /// <inheritdoc />
    public partial class AddPTExtrasAndClassSessionAttendance : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "AvatarPath",
                table: "PTs",
                type: "nvarchar(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Bio",
                table: "PTs",
                type: "nvarchar(1000)",
                maxLength: 1000,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "ClassSessionAttendances",
                columns: table => new
                {
                    AttendanceID = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    ClassID = table.Column<int>(type: "int", nullable: false),
                    MemberID = table.Column<int>(type: "int", nullable: false),
                    MarkedByPTID = table.Column<int>(type: "int", nullable: true),
                    SessionDate = table.Column<DateTime>(type: "date", nullable: false),
                    AttendanceStatus = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Note = table.Column<string>(type: "nvarchar(255)", maxLength: 255, nullable: false),
                    MarkedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ClassSessionAttendances", x => x.AttendanceID);
                    table.CheckConstraint("CK_ClassSessionAttendances_Status", "[AttendanceStatus] IN (N'Attended', N'Absent', N'Excused')");
                    table.ForeignKey(
                        name: "FK_ClassSessionAttendances_Classes_ClassID",
                        column: x => x.ClassID,
                        principalTable: "Classes",
                        principalColumn: "ClassID",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_ClassSessionAttendances_Members_MemberID",
                        column: x => x.MemberID,
                        principalTable: "Members",
                        principalColumn: "MemberID",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ClassSessionAttendances_PTs_MarkedByPTID",
                        column: x => x.MarkedByPTID,
                        principalTable: "PTs",
                        principalColumn: "PTID",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.UpdateData(
                table: "PTs",
                keyColumn: "PTID",
                keyValue: 1,
                columns: new[] { "AvatarPath", "Bio" },
                values: new object[] { null, null });

            migrationBuilder.UpdateData(
                table: "PTs",
                keyColumn: "PTID",
                keyValue: 2,
                columns: new[] { "AvatarPath", "Bio" },
                values: new object[] { null, null });

            migrationBuilder.UpdateData(
                table: "PTs",
                keyColumn: "PTID",
                keyValue: 3,
                columns: new[] { "AvatarPath", "Bio" },
                values: new object[] { null, null });

            migrationBuilder.UpdateData(
                table: "PTs",
                keyColumn: "PTID",
                keyValue: 4,
                columns: new[] { "AvatarPath", "Bio" },
                values: new object[] { null, null });

            migrationBuilder.UpdateData(
                table: "PTs",
                keyColumn: "PTID",
                keyValue: 5,
                columns: new[] { "AvatarPath", "Bio" },
                values: new object[] { null, null });

            migrationBuilder.UpdateData(
                table: "PTs",
                keyColumn: "PTID",
                keyValue: 6,
                columns: new[] { "AvatarPath", "Bio" },
                values: new object[] { null, null });

            migrationBuilder.UpdateData(
                table: "PTs",
                keyColumn: "PTID",
                keyValue: 7,
                columns: new[] { "AvatarPath", "Bio" },
                values: new object[] { null, null });

            migrationBuilder.UpdateData(
                table: "PTs",
                keyColumn: "PTID",
                keyValue: 8,
                columns: new[] { "AvatarPath", "Bio" },
                values: new object[] { null, null });

            migrationBuilder.UpdateData(
                table: "PTs",
                keyColumn: "PTID",
                keyValue: 9,
                columns: new[] { "AvatarPath", "Bio" },
                values: new object[] { null, null });

            migrationBuilder.UpdateData(
                table: "PTs",
                keyColumn: "PTID",
                keyValue: 10,
                columns: new[] { "AvatarPath", "Bio" },
                values: new object[] { null, null });

            migrationBuilder.UpdateData(
                table: "PTs",
                keyColumn: "PTID",
                keyValue: 11,
                columns: new[] { "AvatarPath", "Bio" },
                values: new object[] { null, null });

            migrationBuilder.UpdateData(
                table: "PTs",
                keyColumn: "PTID",
                keyValue: 12,
                columns: new[] { "AvatarPath", "Bio" },
                values: new object[] { null, null });

            migrationBuilder.CreateIndex(
                name: "IX_ClassSessionAttendances_ClassID_MemberID_SessionDate",
                table: "ClassSessionAttendances",
                columns: new[] { "ClassID", "MemberID", "SessionDate" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ClassSessionAttendances_MarkedByPTID",
                table: "ClassSessionAttendances",
                column: "MarkedByPTID");

            migrationBuilder.CreateIndex(
                name: "IX_ClassSessionAttendances_MemberID",
                table: "ClassSessionAttendances",
                column: "MemberID");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ClassSessionAttendances");

            migrationBuilder.DropColumn(
                name: "AvatarPath",
                table: "PTs");

            migrationBuilder.DropColumn(
                name: "Bio",
                table: "PTs");
        }
    }
}
