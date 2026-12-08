using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using QuanLyGym.DAL.Entities;

namespace QuanLyGym.DAL.Configurations
{
    public class IncidentConfiguration : IEntityTypeConfiguration<Incident>
    {
        public void Configure(EntityTypeBuilder<Incident> builder)
        {
            // Trạng thái chuẩn hóa chỉ gồm 2 giá trị: "New" (Mới gửi) | "Acknowledged" (Đã tiếp nhận)
            builder.HasData(
                new Incident { IncidentID = 1, EquipmentID = 1, Category = "Equipment", BranchID = 1, ReportedBy = 1, ReportDate = new DateTime(2026, 2, 10), Description = "Máy chạy bộ phát ra tiếng kêu lạ ở băng tải khi đạt tốc độ trên 12km/h", Status = "Acknowledged", ResolvedDate = new DateTime(2026, 2, 11), Note = "Đã tiếp nhận, kỹ thuật viên đã siết lại ốc và căn chỉnh tâm băng chuyền" },
                new Incident { IncidentID = 2, EquipmentID = 3, Category = "Equipment", BranchID = 1, ReportedBy = 2, ReportDate = new DateTime(2026, 3, 12), Description = "Đệm da ghế đẩy ngực bị rách nhẹ ở góc mép", Status = "Acknowledged", ResolvedDate = new DateTime(2026, 3, 14), Note = "Đã tiếp nhận và bọc lại lớp da simili mới" },
                new Incident { IncidentID = 3, EquipmentID = 4, Category = "Equipment", BranchID = 1, ReportedBy = 2, ReportDate = new DateTime(2026, 4, 5), Description = "Cáp kéo xô có hiện tượng sờn vỏ nhựa bảo vệ", Status = "Acknowledged", ResolvedDate = new DateTime(2026, 4, 6), Note = "Đã tiếp nhận và thay cáp mới an toàn" },
                new Incident { IncidentID = 4, EquipmentID = 5, Category = "Equipment", BranchID = 1, ReportedBy = 3, ReportDate = new DateTime(2026, 5, 20), Description = "Màn hình xe đạp không nhận tín hiệu nhịp tim từ tay cầm", Status = "Acknowledged", ResolvedDate = new DateTime(2026, 5, 21), Note = "Đã tiếp nhận và nối lại dây cảm biến" },
                new Incident { IncidentID = 5, EquipmentID = 6, Category = "Equipment", BranchID = 2, ReportedBy = 4, ReportDate = new DateTime(2026, 6, 18), Description = "Khóa chốt an toàn máy Leg Press bị rít khó gạt", Status = "Acknowledged", ResolvedDate = new DateTime(2026, 6, 19), Note = "Đã tiếp nhận, đã tra dầu bôi trơn trục chốt" },
                new Incident { IncidentID = 6, EquipmentID = 7, Category = "Equipment", BranchID = 2, ReportedBy = 4, ReportDate = new DateTime(2026, 7, 22), Description = "Ròng rọc dàn cáp đôi xoay không đều gây cọ xát", Status = "Acknowledged", ResolvedDate = new DateTime(2026, 7, 23), Note = "Đã tiếp nhận và thay vòng bi ròng rọc" },
                new Incident { IncidentID = 7, EquipmentID = 8, Category = "Equipment", BranchID = 2, ReportedBy = 5, ReportDate = new DateTime(2026, 8, 30), Description = "Bàn đạp máy trượt tuyết phát ra tiếng cót két khi đạp nhanh", Status = "Acknowledged", ResolvedDate = new DateTime(2026, 8, 31), Note = "Đã tiếp nhận, đã siết ốc trục cam" },
                new Incident { IncidentID = 8, EquipmentID = 9, Category = "Equipment", BranchID = 3, ReportedBy = 1, ReportDate = new DateTime(2026, 9, 14), Description = "Quả tạ 15kg bị lỏng ốc đầu ren cao su", Status = "Acknowledged", ResolvedDate = new DateTime(2026, 9, 15), Note = "Đã tiếp nhận và cố định khóa ren" },
                new Incident { IncidentID = 9, EquipmentID = 7, Category = "Equipment", BranchID = 2, ReportedBy = 4, ReportDate = new DateTime(2026, 10, 22), Description = "Chốt chọn mức tạ bị cong nhẹ do hội viên thả tạ rơi tự do", Status = "Acknowledged", ResolvedDate = new DateTime(2026, 11, 15), Note = "Đã tiếp nhận và thay chốt selector pin mới" },
                new Incident { IncidentID = 10, EquipmentID = 10, Category = "Equipment", BranchID = 3, ReportedBy = 6, ReportDate = new DateTime(2026, 10, 25), Description = "Dây kéo tay cầm máy chèo thuyền bị xoắn nhẹ cần căn lại", Status = "Acknowledged", ResolvedDate = new DateTime(2026, 10, 26), Note = "Đã tiếp nhận và căn chỉnh lại dây kéo" },
                new Incident { IncidentID = 11, EquipmentID = 5, Category = "Equipment", BranchID = 1, ReportedBy = 2, ReportDate = new DateTime(2026, 11, 20), Description = "Yên xe đạp tập xoay bị lỏng ốc vít nâng hạ", Status = "Acknowledged", ResolvedDate = new DateTime(2026, 11, 21), Note = "Đã tiếp nhận và thay núm vặn khóa chốt mới" },
                new Incident { IncidentID = 12, EquipmentID = 1, Category = "Equipment", BranchID = 1, ReportedBy = 1, ReportDate = new DateTime(2026, 11, 26), Description = "Thảm máy chạy bộ 1 bị trượt nhẹ khi chạy tốc độ cao", Status = "New", ResolvedDate = null, Note = "Chờ quản lý chi nhánh tiếp nhận và sắp lịch bảo trì" },

                // Dữ liệu mẫu từ hội viên (cả Báo hỏng thiết bị & Phản ánh dịch vụ)
                new Incident { IncidentID = 13, EquipmentID = 1, Category = "Equipment", BranchID = 1, ReportedBy = 7, ReportDate = new DateTime(2026, 11, 24, 18, 15, 0), Description = "[Phát tiếng ồn] Băng tải máy chạy bộ số 1 kêu nhẹ khi tăng tốc trên 10km/h.", Status = "Acknowledged", ResolvedDate = new DateTime(2026, 11, 25, 9, 0, 0), Note = "Quản lý chi nhánh Quận 1 đã tiếp nhận và chuyển bộ phận kỹ thuật kiểm tra." },
                new Incident { IncidentID = 14, EquipmentID = null, Category = "Service", ServiceTopic = "Locker & Phòng xông hơi", BranchID = 1, Rating = 3, ReportedBy = 7, ReportDate = new DateTime(2026, 11, 27, 19, 30, 0), Description = "Khu vực tủ Locker nam số 14 khó mở khóa thẻ từ vào khung giờ cao điểm buổi tối.", Status = "New", ResolvedDate = null, Note = "" },
                new Incident { IncidentID = 15, EquipmentID = null, Category = "Service", ServiceTopic = "Vệ sinh & Không gian", BranchID = 1, Rating = 5, ReportedBy = 8, ReportDate = new DateTime(2026, 11, 25, 17, 20, 0), Description = "Phòng tập rất sạch sẽ và thoáng mát, tuy nhiên mong bổ sung thêm khăn giấy ở khu vực Cardio.", Status = "Acknowledged", ResolvedDate = new DateTime(2026, 11, 26, 8, 30, 0), Note = "Cảm ơn góp ý của bạn! Chi nhánh đã bổ sung thêm 2 hộp khăn giấy ở khu Cardio." }
            );
        }
    }
}
