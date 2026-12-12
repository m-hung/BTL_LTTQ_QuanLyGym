using System;

namespace QuanLyGym.BLL.DTOs.PT
{
    public class PTBranchOptionDto
    {
        public int BranchID { get; set; }
        public string BranchName { get; set; } = string.Empty;
        public override string ToString() => BranchName;
    }

    public class PTRoomOptionDto
    {
        public int RoomID { get; set; }
        public int? BranchID { get; set; }
        public string RoomName { get; set; } = string.Empty;
        public override string ToString() => RoomName;
    }

    public class PTEquipmentOptionDto
    {
        public int EquipmentID { get; set; }
        public int RoomID { get; set; }
        public int? BranchID { get; set; }
        public string EquipmentName { get; set; } = string.Empty;
        public string EquipmentCode { get; set; } = string.Empty;
        public string RoomName { get; set; } = string.Empty;

        public string ResolvedCode =>
            string.IsNullOrWhiteSpace(EquipmentCode) ? $"EQ-{EquipmentID:D2}" : EquipmentCode;

        public string DisplayName => $"{EquipmentName} ({ResolvedCode})";

        public override string ToString() => DisplayName;
    }

    public class PTIncidentItemDto
    {
        public int IncidentID { get; set; }
        public int? EquipmentID { get; set; }
        public string EquipmentName { get; set; } = string.Empty;
        public string EquipmentCode { get; set; } = string.Empty;
        public string RoomName { get; set; } = string.Empty;
        public string Category { get; set; } = "Equipment"; // "Equipment" | "Service"
        public string? ServiceTopic { get; set; }
        public int? BranchID { get; set; }
        public string BranchName { get; set; } = string.Empty;
        public int? Rating { get; set; }
        public int ReportedBy { get; set; }
        public DateTime ReportDate { get; set; }
        public string Description { get; set; } = string.Empty;
        public string Status { get; set; } = "New"; // "New" | "Acknowledged"
        public DateTime? ResolvedDate { get; set; }
        public string Note { get; set; } = string.Empty;

        public bool IsService => string.Equals(Category, "Service", StringComparison.OrdinalIgnoreCase);
        public bool IsAcknowledged => string.Equals(Status, "Acknowledged", StringComparison.OrdinalIgnoreCase);
        public string IncidentCode => $"#INC-{IncidentID:D3}";
        public string CategoryLabel => IsService ? "Dịch vụ" : "Thiết bị";
        public string StatusLabel => IsAcknowledged ? "Đã tiếp nhận" : "Mới gửi";

        public string TargetLabel
        {
            get
            {
                if (IsService)
                {
                    string topic = string.IsNullOrWhiteSpace(ServiceTopic) ? "Góp ý dịch vụ" : ServiceTopic;
                    string branch = string.IsNullOrWhiteSpace(BranchName) ? "Chi nhánh" : BranchName;
                    return $"[Dịch vụ] {topic} - {branch}";
                }

                string eqName = string.IsNullOrWhiteSpace(EquipmentName) ? "Thiết bị phòng tập" : EquipmentName;
                string eqCode = !string.IsNullOrWhiteSpace(EquipmentCode)
                    ? EquipmentCode
                    : (EquipmentID.HasValue ? $"EQ-{EquipmentID.Value:D2}" : "N/A");
                return $"{eqName} ({eqCode})";
            }
        }
    }
}
