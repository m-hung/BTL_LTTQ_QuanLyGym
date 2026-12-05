using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace QuanLyGym.DAL.Entities
{
    public class Incident
    {
        [Key]
        public int IncidentID { get; set; }

        public int? EquipmentID { get; set; }
        [ForeignKey("EquipmentID")]
        public Equipment? Equipment { get; set; }

        [Required]
        [StringLength(30)]
        public string Category { get; set; } = "Equipment"; // "Equipment" | "Service"

        [StringLength(100)]
        public string? ServiceTopic { get; set; }

        public int? BranchID { get; set; }
        [ForeignKey("BranchID")]
        public Branch? Branch { get; set; }

        public int? Rating { get; set; } // 1..5 sao (tùy chọn)

        public int ReportedBy { get; set; }
        [ForeignKey("ReportedBy")]
        public Account? Account { get; set; }

        public DateTime ReportDate { get; set; } = DateTime.Now;

        [StringLength(500)]
        public string Description { get; set; } = string.Empty;

        [StringLength(30)]
        public string Status { get; set; } = "New"; // Chỉ dùng "New" | "Acknowledged"

        public DateTime? ResolvedDate { get; set; }

        [StringLength(500)]
        public string Note { get; set; } = string.Empty;
    }
}
