using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace QuanLyGym.DAL.Entities
{
    public class ClassSessionAttendance
    {
        [Key]
        public int AttendanceID { get; set; }

        public int ClassID { get; set; }
        [ForeignKey("ClassID")]
        public Class? Class { get; set; }

        public int MemberID { get; set; }
        [ForeignKey("MemberID")]
        public Member? Member { get; set; }

        public int? MarkedByPTID { get; set; }
        [ForeignKey("MarkedByPTID")]
        public PT? MarkedByPT { get; set; }

        [Column(TypeName = "date")]
        public DateTime SessionDate { get; set; }

        [Required]
        [StringLength(20)]
        public string AttendanceStatus { get; set; } = "Attended"; // Attended | Absent | Excused

        [StringLength(255)]
        public string Note { get; set; } = string.Empty;

        public DateTime MarkedAt { get; set; } = DateTime.Now;
    }
}
