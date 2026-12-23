using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace QuanLyGym.DAL.Migrations
{
    /// <inheritdoc />
    public partial class AddLastLoginToAccount : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "LastLogin",
                table: "Accounts",
                type: "datetime2",
                nullable: true);

            migrationBuilder.UpdateData(
                table: "Accounts",
                keyColumn: "AccountID",
                keyValue: 1,
                column: "LastLogin",
                value: null);

            migrationBuilder.UpdateData(
                table: "Accounts",
                keyColumn: "AccountID",
                keyValue: 2,
                column: "LastLogin",
                value: null);

            migrationBuilder.UpdateData(
                table: "Accounts",
                keyColumn: "AccountID",
                keyValue: 3,
                column: "LastLogin",
                value: null);

            migrationBuilder.UpdateData(
                table: "Accounts",
                keyColumn: "AccountID",
                keyValue: 4,
                column: "LastLogin",
                value: null);

            migrationBuilder.UpdateData(
                table: "Accounts",
                keyColumn: "AccountID",
                keyValue: 5,
                column: "LastLogin",
                value: null);

            migrationBuilder.UpdateData(
                table: "Accounts",
                keyColumn: "AccountID",
                keyValue: 6,
                column: "LastLogin",
                value: null);

            migrationBuilder.UpdateData(
                table: "Accounts",
                keyColumn: "AccountID",
                keyValue: 7,
                column: "LastLogin",
                value: null);

            migrationBuilder.UpdateData(
                table: "Accounts",
                keyColumn: "AccountID",
                keyValue: 8,
                column: "LastLogin",
                value: null);

            migrationBuilder.UpdateData(
                table: "Accounts",
                keyColumn: "AccountID",
                keyValue: 9,
                column: "LastLogin",
                value: null);

            migrationBuilder.UpdateData(
                table: "Accounts",
                keyColumn: "AccountID",
                keyValue: 10,
                column: "LastLogin",
                value: null);

            migrationBuilder.UpdateData(
                table: "Accounts",
                keyColumn: "AccountID",
                keyValue: 11,
                column: "LastLogin",
                value: null);

            migrationBuilder.UpdateData(
                table: "Accounts",
                keyColumn: "AccountID",
                keyValue: 12,
                column: "LastLogin",
                value: null);

            migrationBuilder.UpdateData(
                table: "Accounts",
                keyColumn: "AccountID",
                keyValue: 13,
                column: "LastLogin",
                value: null);

            migrationBuilder.UpdateData(
                table: "Accounts",
                keyColumn: "AccountID",
                keyValue: 14,
                column: "LastLogin",
                value: null);

            migrationBuilder.UpdateData(
                table: "Accounts",
                keyColumn: "AccountID",
                keyValue: 15,
                column: "LastLogin",
                value: null);

            migrationBuilder.UpdateData(
                table: "Accounts",
                keyColumn: "AccountID",
                keyValue: 16,
                column: "LastLogin",
                value: null);

            migrationBuilder.UpdateData(
                table: "Accounts",
                keyColumn: "AccountID",
                keyValue: 17,
                column: "LastLogin",
                value: null);

            migrationBuilder.UpdateData(
                table: "Accounts",
                keyColumn: "AccountID",
                keyValue: 18,
                column: "LastLogin",
                value: null);

            migrationBuilder.UpdateData(
                table: "Accounts",
                keyColumn: "AccountID",
                keyValue: 19,
                column: "LastLogin",
                value: null);

            migrationBuilder.UpdateData(
                table: "Accounts",
                keyColumn: "AccountID",
                keyValue: 20,
                column: "LastLogin",
                value: null);

            migrationBuilder.UpdateData(
                table: "Accounts",
                keyColumn: "AccountID",
                keyValue: 21,
                column: "LastLogin",
                value: null);

            migrationBuilder.UpdateData(
                table: "Accounts",
                keyColumn: "AccountID",
                keyValue: 22,
                column: "LastLogin",
                value: null);

            migrationBuilder.UpdateData(
                table: "Accounts",
                keyColumn: "AccountID",
                keyValue: 23,
                column: "LastLogin",
                value: null);

            migrationBuilder.AddColumn<string>(
                name: "Supplier",
                table: "Equipments",
                type: "nvarchar(200)",
                maxLength: 200,
                nullable: false,
                defaultValue: "");

            migrationBuilder.UpdateData(
                table: "Equipments",
                keyColumn: "EquipmentID",
                keyValue: 1,
                column: "Supplier",
                value: "");

            migrationBuilder.UpdateData(
                table: "Equipments",
                keyColumn: "EquipmentID",
                keyValue: 2,
                column: "Supplier",
                value: "");

            migrationBuilder.UpdateData(
                table: "Equipments",
                keyColumn: "EquipmentID",
                keyValue: 3,
                column: "Supplier",
                value: "");

            migrationBuilder.UpdateData(
                table: "Equipments",
                keyColumn: "EquipmentID",
                keyValue: 4,
                column: "Supplier",
                value: "");

            migrationBuilder.UpdateData(
                table: "Equipments",
                keyColumn: "EquipmentID",
                keyValue: 5,
                column: "Supplier",
                value: "");

            migrationBuilder.UpdateData(
                table: "Equipments",
                keyColumn: "EquipmentID",
                keyValue: 6,
                column: "Supplier",
                value: "");

            migrationBuilder.UpdateData(
                table: "Equipments",
                keyColumn: "EquipmentID",
                keyValue: 7,
                column: "Supplier",
                value: "");

            migrationBuilder.UpdateData(
                table: "Equipments",
                keyColumn: "EquipmentID",
                keyValue: 8,
                column: "Supplier",
                value: "");

            migrationBuilder.UpdateData(
                table: "Equipments",
                keyColumn: "EquipmentID",
                keyValue: 9,
                column: "Supplier",
                value: "");

            migrationBuilder.UpdateData(
                table: "Equipments",
                keyColumn: "EquipmentID",
                keyValue: 10,
                column: "Supplier",
                value: "");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Supplier",
                table: "Equipments");

            migrationBuilder.DropColumn(
                name: "LastLogin",
                table: "Accounts");

            migrationBuilder.AddColumn<DateTime>(
                name: "NextMaintenanceDate",
                table: "EquipmentMaintenances",
                type: "datetime2",
                nullable: false,
                defaultValue: new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified));

            migrationBuilder.UpdateData(
                table: "EquipmentMaintenances",
                keyColumn: "MaintenanceID",
                keyValue: 1,
                column: "NextMaintenanceDate",
                value: new DateTime(2026, 7, 10, 0, 0, 0, 0, DateTimeKind.Unspecified));

            migrationBuilder.UpdateData(
                table: "EquipmentMaintenances",
                keyColumn: "MaintenanceID",
                keyValue: 2,
                column: "NextMaintenanceDate",
                value: new DateTime(2026, 8, 15, 0, 0, 0, 0, DateTimeKind.Unspecified));

            migrationBuilder.UpdateData(
                table: "EquipmentMaintenances",
                keyColumn: "MaintenanceID",
                keyValue: 3,
                column: "NextMaintenanceDate",
                value: new DateTime(2026, 9, 12, 0, 0, 0, 0, DateTimeKind.Unspecified));

            migrationBuilder.UpdateData(
                table: "EquipmentMaintenances",
                keyColumn: "MaintenanceID",
                keyValue: 4,
                column: "NextMaintenanceDate",
                value: new DateTime(2026, 10, 18, 0, 0, 0, 0, DateTimeKind.Unspecified));

            migrationBuilder.UpdateData(
                table: "EquipmentMaintenances",
                keyColumn: "MaintenanceID",
                keyValue: 5,
                column: "NextMaintenanceDate",
                value: new DateTime(2026, 11, 20, 0, 0, 0, 0, DateTimeKind.Unspecified));

            migrationBuilder.UpdateData(
                table: "EquipmentMaintenances",
                keyColumn: "MaintenanceID",
                keyValue: 6,
                column: "NextMaintenanceDate",
                value: new DateTime(2026, 12, 8, 0, 0, 0, 0, DateTimeKind.Unspecified));

            migrationBuilder.UpdateData(
                table: "EquipmentMaintenances",
                keyColumn: "MaintenanceID",
                keyValue: 7,
                column: "NextMaintenanceDate",
                value: new DateTime(2027, 1, 14, 0, 0, 0, 0, DateTimeKind.Unspecified));

            migrationBuilder.UpdateData(
                table: "EquipmentMaintenances",
                keyColumn: "MaintenanceID",
                keyValue: 8,
                column: "NextMaintenanceDate",
                value: new DateTime(2027, 2, 22, 0, 0, 0, 0, DateTimeKind.Unspecified));

            migrationBuilder.UpdateData(
                table: "EquipmentMaintenances",
                keyColumn: "MaintenanceID",
                keyValue: 9,
                column: "NextMaintenanceDate",
                value: new DateTime(2027, 3, 15, 0, 0, 0, 0, DateTimeKind.Unspecified));

            migrationBuilder.UpdateData(
                table: "EquipmentMaintenances",
                keyColumn: "MaintenanceID",
                keyValue: 10,
                column: "NextMaintenanceDate",
                value: new DateTime(2027, 4, 20, 0, 0, 0, 0, DateTimeKind.Unspecified));

            migrationBuilder.UpdateData(
                table: "EquipmentMaintenances",
                keyColumn: "MaintenanceID",
                keyValue: 11,
                column: "NextMaintenanceDate",
                value: new DateTime(2027, 5, 15, 0, 0, 0, 0, DateTimeKind.Unspecified));

            migrationBuilder.UpdateData(
                table: "EquipmentMaintenances",
                keyColumn: "MaintenanceID",
                keyValue: 12,
                column: "NextMaintenanceDate",
                value: new DateTime(2027, 6, 10, 0, 0, 0, 0, DateTimeKind.Unspecified));
        }
    }
}
