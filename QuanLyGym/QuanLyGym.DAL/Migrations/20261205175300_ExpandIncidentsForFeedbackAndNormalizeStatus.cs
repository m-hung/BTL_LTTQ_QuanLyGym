using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace QuanLyGym.DAL.Migrations
{
    /// <inheritdoc />
    public partial class ExpandIncidentsForFeedbackAndNormalizeStatus : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Incidents_Equipments_EquipmentID",
                table: "Incidents");

            migrationBuilder.AlterColumn<int>(
                name: "EquipmentID",
                table: "Incidents",
                type: "int",
                nullable: true,
                oldClrType: typeof(int),
                oldType: "int");

            migrationBuilder.AddColumn<int>(
                name: "BranchID",
                table: "Incidents",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Category",
                table: "Incidents",
                type: "nvarchar(30)",
                maxLength: 30,
                nullable: false,
                defaultValue: "Equipment");

            migrationBuilder.AddColumn<int>(
                name: "Rating",
                table: "Incidents",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ServiceTopic",
                table: "Incidents",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.UpdateData(
                table: "Incidents",
                keyColumn: "IncidentID",
                keyValue: 1,
                columns: new[] { "BranchID", "Category", "Note", "Rating", "ServiceTopic", "Status" },
                values: new object[] { 1, "Equipment", "Đã tiếp nhận, kỹ thuật viên đã siết lại ốc và căn chỉnh tâm băng chuyền", null, null, "Acknowledged" });

            migrationBuilder.UpdateData(
                table: "Incidents",
                keyColumn: "IncidentID",
                keyValue: 2,
                columns: new[] { "BranchID", "Category", "Note", "Rating", "ServiceTopic", "Status" },
                values: new object[] { 1, "Equipment", "Đã tiếp nhận và bọc lại lớp da simili mới", null, null, "Acknowledged" });

            migrationBuilder.UpdateData(
                table: "Incidents",
                keyColumn: "IncidentID",
                keyValue: 3,
                columns: new[] { "BranchID", "Category", "Note", "Rating", "ServiceTopic", "Status" },
                values: new object[] { 1, "Equipment", "Đã tiếp nhận và thay cáp mới an toàn", null, null, "Acknowledged" });

            migrationBuilder.UpdateData(
                table: "Incidents",
                keyColumn: "IncidentID",
                keyValue: 4,
                columns: new[] { "BranchID", "Category", "Note", "Rating", "ServiceTopic", "Status" },
                values: new object[] { 1, "Equipment", "Đã tiếp nhận và nối lại dây cảm biến", null, null, "Acknowledged" });

            migrationBuilder.UpdateData(
                table: "Incidents",
                keyColumn: "IncidentID",
                keyValue: 5,
                columns: new[] { "BranchID", "Category", "Note", "Rating", "ServiceTopic", "Status" },
                values: new object[] { 2, "Equipment", "Đã tiếp nhận, đã tra dầu bôi trơn trục chốt", null, null, "Acknowledged" });

            migrationBuilder.UpdateData(
                table: "Incidents",
                keyColumn: "IncidentID",
                keyValue: 6,
                columns: new[] { "BranchID", "Category", "Note", "Rating", "ServiceTopic", "Status" },
                values: new object[] { 2, "Equipment", "Đã tiếp nhận và thay vòng bi ròng rọc", null, null, "Acknowledged" });

            migrationBuilder.UpdateData(
                table: "Incidents",
                keyColumn: "IncidentID",
                keyValue: 7,
                columns: new[] { "BranchID", "Category", "Note", "Rating", "ServiceTopic", "Status" },
                values: new object[] { 2, "Equipment", "Đã tiếp nhận, đã siết ốc trục cam", null, null, "Acknowledged" });

            migrationBuilder.UpdateData(
                table: "Incidents",
                keyColumn: "IncidentID",
                keyValue: 8,
                columns: new[] { "BranchID", "Category", "Note", "Rating", "ServiceTopic", "Status" },
                values: new object[] { 3, "Equipment", "Đã tiếp nhận và cố định khóa ren", null, null, "Acknowledged" });

            migrationBuilder.UpdateData(
                table: "Incidents",
                keyColumn: "IncidentID",
                keyValue: 9,
                columns: new[] { "BranchID", "Category", "Note", "Rating", "ServiceTopic", "Status" },
                values: new object[] { 2, "Equipment", "Đã tiếp nhận và thay chốt selector pin mới", null, null, "Acknowledged" });

            migrationBuilder.UpdateData(
                table: "Incidents",
                keyColumn: "IncidentID",
                keyValue: 10,
                columns: new[] { "BranchID", "Category", "Note", "Rating", "ServiceTopic", "Status" },
                values: new object[] { 3, "Equipment", "Đã tiếp nhận và căn chỉnh lại dây kéo", null, null, "Acknowledged" });

            migrationBuilder.UpdateData(
                table: "Incidents",
                keyColumn: "IncidentID",
                keyValue: 11,
                columns: new[] { "BranchID", "Category", "Note", "Rating", "ServiceTopic", "Status" },
                values: new object[] { 1, "Equipment", "Đã tiếp nhận và thay núm vặn khóa chốt mới", null, null, "Acknowledged" });

            migrationBuilder.UpdateData(
                table: "Incidents",
                keyColumn: "IncidentID",
                keyValue: 12,
                columns: new[] { "BranchID", "Category", "Note", "Rating", "ServiceTopic", "Status" },
                values: new object[] { 1, "Equipment", "Chờ quản lý chi nhánh tiếp nhận và sắp lịch bảo trì", null, null, "New" });

            migrationBuilder.InsertData(
                table: "Incidents",
                columns: new[] { "IncidentID", "BranchID", "Category", "Description", "EquipmentID", "Note", "Rating", "ReportDate", "ReportedBy", "ResolvedDate", "ServiceTopic", "Status" },
                values: new object[,]
                {
                    { 13, 1, "Equipment", "[Phát tiếng ồn] Băng tải máy chạy bộ số 1 kêu nhẹ khi tăng tốc trên 10km/h.", 1, "Quản lý chi nhánh Quận 1 đã tiếp nhận và chuyển bộ phận kỹ thuật kiểm tra.", null, new DateTime(2026, 11, 24, 18, 15, 0, 0, DateTimeKind.Unspecified), 7, new DateTime(2026, 11, 25, 9, 0, 0, 0, DateTimeKind.Unspecified), null, "Acknowledged" },
                    { 14, 1, "Service", "Khu vực tủ Locker nam số 14 khó mở khóa thẻ từ vào khung giờ cao điểm buổi tối.", null, "", 3, new DateTime(2026, 11, 27, 19, 30, 0, 0, DateTimeKind.Unspecified), 7, null, "Locker & Phòng xông hơi", "New" },
                    { 15, 1, "Service", "Phòng tập rất sạch sẽ và thoáng mát, tuy nhiên mong bổ sung thêm khăn giấy ở khu vực Cardio.", null, "Cảm ơn góp ý của bạn! Chi nhánh đã bổ sung thêm 2 hộp khăn giấy ở khu Cardio.", 5, new DateTime(2026, 11, 25, 17, 20, 0, 0, DateTimeKind.Unspecified), 8, new DateTime(2026, 11, 26, 8, 30, 0, 0, DateTimeKind.Unspecified), "Vệ sinh & Không gian", "Acknowledged" }
                });

            migrationBuilder.CreateIndex(
                name: "IX_Incidents_BranchID",
                table: "Incidents",
                column: "BranchID");

            migrationBuilder.AddForeignKey(
                name: "FK_Incidents_Branches_BranchID",
                table: "Incidents",
                column: "BranchID",
                principalTable: "Branches",
                principalColumn: "BranchID",
                onDelete: ReferentialAction.SetNull);

            migrationBuilder.AddForeignKey(
                name: "FK_Incidents_Equipments_EquipmentID",
                table: "Incidents",
                column: "EquipmentID",
                principalTable: "Equipments",
                principalColumn: "EquipmentID",
                onDelete: ReferentialAction.SetNull);

            // Chuẩn hóa toàn bộ dữ liệu cũ về đúng 2 trạng thái: New | Acknowledged
            migrationBuilder.Sql(@"
                UPDATE Incidents
                SET Status = CASE
                    WHEN Status IN (N'Resolved', N'Acknowledged') THEN N'Acknowledged'
                    ELSE N'New'
                END
                WHERE Status NOT IN (N'New', N'Acknowledged') OR Status IS NULL;

                IF NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = 'CK_Incidents_Status')
                BEGIN
                    ALTER TABLE Incidents ADD CONSTRAINT CK_Incidents_Status CHECK (Status IN (N'New', N'Acknowledged'));
                END
            ");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(@"
                IF EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = 'CK_Incidents_Status')
                BEGIN
                    ALTER TABLE Incidents DROP CONSTRAINT CK_Incidents_Status;
                END
            ");
            migrationBuilder.DropForeignKey(
                name: "FK_Incidents_Branches_BranchID",
                table: "Incidents");

            migrationBuilder.DropForeignKey(
                name: "FK_Incidents_Equipments_EquipmentID",
                table: "Incidents");

            migrationBuilder.DropIndex(
                name: "IX_Incidents_BranchID",
                table: "Incidents");

            migrationBuilder.DeleteData(
                table: "Incidents",
                keyColumn: "IncidentID",
                keyValue: 13);

            migrationBuilder.DeleteData(
                table: "Incidents",
                keyColumn: "IncidentID",
                keyValue: 14);

            migrationBuilder.DeleteData(
                table: "Incidents",
                keyColumn: "IncidentID",
                keyValue: 15);

            migrationBuilder.DropColumn(
                name: "BranchID",
                table: "Incidents");

            migrationBuilder.DropColumn(
                name: "Category",
                table: "Incidents");

            migrationBuilder.DropColumn(
                name: "Rating",
                table: "Incidents");

            migrationBuilder.DropColumn(
                name: "ServiceTopic",
                table: "Incidents");

            migrationBuilder.AlterColumn<int>(
                name: "EquipmentID",
                table: "Incidents",
                type: "int",
                nullable: false,
                defaultValue: 0,
                oldClrType: typeof(int),
                oldType: "int",
                oldNullable: true);

            migrationBuilder.UpdateData(
                table: "Incidents",
                keyColumn: "IncidentID",
                keyValue: 1,
                columns: new[] { "Note", "Status" },
                values: new object[] { "Đã siết lại ốc và căn chỉnh tâm băng chuyền", "Resolved" });

            migrationBuilder.UpdateData(
                table: "Incidents",
                keyColumn: "IncidentID",
                keyValue: 2,
                columns: new[] { "Note", "Status" },
                values: new object[] { "Đã bọc lại lớp da simili cao cấp mới", "Resolved" });

            migrationBuilder.UpdateData(
                table: "Incidents",
                keyColumn: "IncidentID",
                keyValue: 3,
                columns: new[] { "Note", "Status" },
                values: new object[] { "Đã thay cáp mới an toàn tuyệt đối", "Resolved" });

            migrationBuilder.UpdateData(
                table: "Incidents",
                keyColumn: "IncidentID",
                keyValue: 4,
                columns: new[] { "Note", "Status" },
                values: new object[] { "Đã nối lại dây cảm biến bị tuột bên trong", "Resolved" });

            migrationBuilder.UpdateData(
                table: "Incidents",
                keyColumn: "IncidentID",
                keyValue: 5,
                columns: new[] { "Note", "Status" },
                values: new object[] { "Đã tra dầu bôi trơn và vệ sinh trục chốt", "Resolved" });

            migrationBuilder.UpdateData(
                table: "Incidents",
                keyColumn: "IncidentID",
                keyValue: 6,
                columns: new[] { "Note", "Status" },
                values: new object[] { "Đã thay vòng bi ròng rọc bên trái", "Resolved" });

            migrationBuilder.UpdateData(
                table: "Incidents",
                keyColumn: "IncidentID",
                keyValue: 7,
                columns: new[] { "Note", "Status" },
                values: new object[] { "Đã siết ốc trục cam và tra mỡ chịu nhiệt", "Resolved" });

            migrationBuilder.UpdateData(
                table: "Incidents",
                keyColumn: "IncidentID",
                keyValue: 8,
                columns: new[] { "Note", "Status" },
                values: new object[] { "Đã dùng keo khóa ren vặn chặt cố định", "Resolved" });

            migrationBuilder.UpdateData(
                table: "Incidents",
                keyColumn: "IncidentID",
                keyValue: 9,
                columns: new[] { "Note", "Status" },
                values: new object[] { "Đã thay chốt tạ selector pin mới chính hãng", "Resolved" });

            migrationBuilder.UpdateData(
                table: "Incidents",
                keyColumn: "IncidentID",
                keyValue: 10,
                columns: new[] { "Note", "Status" },
                values: new object[] { "Đã tháo căn chỉnh và tra dầu mượt mà", "Resolved" });

            migrationBuilder.UpdateData(
                table: "Incidents",
                keyColumn: "IncidentID",
                keyValue: 11,
                columns: new[] { "Note", "Status" },
                values: new object[] { "Kỹ thuật viên đã thay núm vặn khóa chốt mới", "Resolved" });

            migrationBuilder.UpdateData(
                table: "Incidents",
                keyColumn: "IncidentID",
                keyValue: 12,
                columns: new[] { "Note", "Status" },
                values: new object[] { "Đang lên lịch bảo dưỡng tổng thể trong tháng 12", "In Progress" });

            migrationBuilder.AddForeignKey(
                name: "FK_Incidents_Equipments_EquipmentID",
                table: "Incidents",
                column: "EquipmentID",
                principalTable: "Equipments",
                principalColumn: "EquipmentID",
                onDelete: ReferentialAction.Cascade);
        }
    }
}
