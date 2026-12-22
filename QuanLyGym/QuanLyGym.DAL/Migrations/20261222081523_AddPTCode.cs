using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace QuanLyGym.DAL.Migrations
{
    /// <inheritdoc />
    public partial class AddPTCode : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "PTCode",
                table: "PTs",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "");

            migrationBuilder.UpdateData(
                table: "PTs",
                keyColumn: "PTID",
                keyValue: 1,
                column: "PTCode",
                value: "");

            migrationBuilder.UpdateData(
                table: "PTs",
                keyColumn: "PTID",
                keyValue: 2,
                column: "PTCode",
                value: "");

            migrationBuilder.UpdateData(
                table: "PTs",
                keyColumn: "PTID",
                keyValue: 3,
                column: "PTCode",
                value: "");

            migrationBuilder.UpdateData(
                table: "PTs",
                keyColumn: "PTID",
                keyValue: 4,
                column: "PTCode",
                value: "");

            migrationBuilder.UpdateData(
                table: "PTs",
                keyColumn: "PTID",
                keyValue: 5,
                column: "PTCode",
                value: "");

            migrationBuilder.UpdateData(
                table: "PTs",
                keyColumn: "PTID",
                keyValue: 6,
                column: "PTCode",
                value: "");

            migrationBuilder.UpdateData(
                table: "PTs",
                keyColumn: "PTID",
                keyValue: 7,
                column: "PTCode",
                value: "");

            migrationBuilder.UpdateData(
                table: "PTs",
                keyColumn: "PTID",
                keyValue: 8,
                column: "PTCode",
                value: "");

            migrationBuilder.UpdateData(
                table: "PTs",
                keyColumn: "PTID",
                keyValue: 9,
                column: "PTCode",
                value: "");

            migrationBuilder.UpdateData(
                table: "PTs",
                keyColumn: "PTID",
                keyValue: 10,
                column: "PTCode",
                value: "");

            migrationBuilder.UpdateData(
                table: "PTs",
                keyColumn: "PTID",
                keyValue: 11,
                column: "PTCode",
                value: "");

            migrationBuilder.UpdateData(
                table: "PTs",
                keyColumn: "PTID",
                keyValue: 12,
                column: "PTCode",
                value: "");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "PTCode",
                table: "PTs");
        }
    }
}
