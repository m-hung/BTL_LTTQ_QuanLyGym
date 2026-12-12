using System;

namespace QuanLyGym.BLL.Models
{
    public class IncidentDto
    {
        public int IncidentID { get; set; }
        public int? EquipmentID { get; set; }
        public string EquipmentCode { get; set; } = string.Empty;
        public string EquipmentName { get; set; } = string.Empty;
        public string EquipmentStatus { get; set; } = string.Empty;
        public string RoomName { get; set; } = string.Empty;

        public string Category { get; set; } = "Equipment"; // "Equipment" | "Service"
        public string? ServiceTopic { get; set; }

        public int? BranchID { get; set; }
        public string BranchName { get; set; } = string.Empty;

        public int? Rating { get; set; } // 1..5 sao

        public int ReportedBy { get; set; }
        public string ReporterUsername { get; set; } = string.Empty;
        public string ReporterFullName { get; set; } = string.Empty;
        public string ReporterPhone { get; set; } = string.Empty;

        public DateTime ReportDate { get; set; }
        public string Description { get; set; } = string.Empty;
        public string Status { get; set; } = "New"; // "New" | "Acknowledged"
        public DateTime? ResolvedDate { get; set; }
        public string Note { get; set; } = string.Empty;

        public bool IsEquipment => string.Equals(Category, "Equipment", StringComparison.OrdinalIgnoreCase);
        public bool IsNew => string.Equals(Status, "New", StringComparison.OrdinalIgnoreCase);

        public string CodeDisplay => $"#{IncidentID}";
        public string CategoryDisplay => IsEquipment ? "Thiết bị" : "Dịch vụ";

        public string TargetDisplay
        {
            get
            {
                if (IsEquipment)
                {
                    if (!string.IsNullOrWhiteSpace(EquipmentName))
                        return !string.IsNullOrWhiteSpace(EquipmentCode)
                            ? $"{EquipmentName} ({EquipmentCode})"
                            : EquipmentName;
                    return EquipmentID.HasValue ? $"Thiết bị #{EquipmentID.Value}" : "Thiết bị phòng tập";
                }
                return !string.IsNullOrWhiteSpace(ServiceTopic) ? ServiceTopic : "Phản ánh dịch vụ";
            }
        }

        public string RatingDisplay => Rating.HasValue && Rating.Value >= 1 && Rating.Value <= 5
            ? $"{new string('★', Rating.Value)} ({Rating.Value}/5)"
            : "-";

        public string ReporterDisplay
        {
            get
            {
                if (!string.IsNullOrWhiteSpace(ReporterFullName) &&
                    !string.Equals(ReporterFullName, ReporterUsername, StringComparison.OrdinalIgnoreCase))
                {
                    return $"{ReporterFullName} (@{ReporterUsername})";
                }
                return !string.IsNullOrWhiteSpace(ReporterUsername) ? ReporterUsername : $"TK #{ReportedBy}";
            }
        }

        public string ReportDateDisplay => ReportDate.ToString("dd/MM/yyyy HH:mm");
        public string ResolvedDateDisplay => ResolvedDate.HasValue
            ? ResolvedDate.Value.ToString("dd/MM/yyyy HH:mm")
            : "Chưa tiếp nhận";

        public string StatusDisplay => IsNew ? "Chờ tiếp nhận" : "Đã tiếp nhận";
    }

    public class IncidentFilterDto
    {
        public string QuickTab { get; set; } = "All"; // "All" | "New" | "Equipment" | "Service"
        public int? BranchID { get; set; }
        public int? RatingFilter { get; set; } // null = all, 0 = has rating, 1..5 = exact stars
        public DateTime? FromDate { get; set; }
        public DateTime? ToDate { get; set; }
        public string? SearchKeyword { get; set; }
    }

    public class IncidentSummaryDto
    {
        public int TotalCount { get; set; }
        public int NewCount { get; set; }
        public int EquipmentCount { get; set; }
        public int EquipmentNewCount { get; set; }
        public int ServiceCount { get; set; }
        public int ServiceNewCount { get; set; }
        public double AverageRating { get; set; }
        public int RatedCount { get; set; }
    }
}
