using System.ComponentModel.DataAnnotations;

namespace QuanLyGym.DAL.Entities;

public class TrainingPlan
{
    public int TrainingPlanId { get; set; }
    public int MemberID { get; set; }
    public Member? Member { get; set; }
    public int? PTID { get; set; }
    public PT? PT { get; set; }
    [MaxLength(200)] public string Title { get; set; } = "";
    [MaxLength(200)] public string Goal { get; set; } = "";
    [MaxLength(20)] public string Source { get; set; } = "Admin";
    public bool IsDeleted { get; set; }
    public string Nutrition { get; set; } = "";
    public string Content { get; set; } = "";
    public DateTime StartDate { get; set; } = DateTime.Today;
    public DateTime? EndDate { get; set; }
    public bool Enabled { get; set; } = true;
    [MaxLength(20)] public string ReviewStatus { get; set; } = "";
    public DateTime? ReviewedAt { get; set; }
    [MaxLength(500)] public string ReviewNote { get; set; } = "";
    [Timestamp] public byte[] Version { get; set; } = [];
}
