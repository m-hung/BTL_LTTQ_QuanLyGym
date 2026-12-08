using System;
using System.Collections.Generic;

namespace QuanLyGym.BLL.DTOs.PT
{
    public class ProgressPointDto
    {
        public int ProgressID { get; set; }
        public DateTime RecordDate { get; set; }
        public decimal Height { get; set; }
        public decimal Weight { get; set; }
        public decimal BodyFat { get; set; }
        public decimal MuscleMass { get; set; }
        public decimal BMI { get; set; }
        public decimal Chest { get; set; }
        public decimal Waist { get; set; }
        public decimal Hip { get; set; }
        public decimal Arm { get; set; }
        public decimal Thigh { get; set; }
        public string Note { get; set; } = string.Empty;
    }

    public class PTMemberPhysicalDto
    {
        public int MemberID { get; set; }
        public string MemberCode { get; set; } = string.Empty;
        public string FullName { get; set; } = string.Empty;
        public string Initials { get; set; } = string.Empty;
        public string Phone { get; set; } = string.Empty;
        public string PackageName { get; set; } = string.Empty;
        public int ColorIndex { get; set; }

        public bool HasProgress { get; set; }
        public decimal CurrentWeight { get; set; }
        public decimal Height { get; set; }
        public decimal BodyFat { get; set; }
        public decimal MuscleMass { get; set; }
        public decimal Waist { get; set; }
        public decimal Chest { get; set; }
        public decimal Hip { get; set; }
        public decimal Arm { get; set; }
        public decimal Thigh { get; set; }
        public decimal BMI { get; set; }
        public string BmiStatus { get; set; } = "Chưa có dữ liệu";
        public DateTime? LastRecordedDate { get; set; }

        public string BenchPressPR { get; set; } = "--";
        public string SquatPR { get; set; } = "--";
        public string DeadliftPR { get; set; } = "--";
        public string Note { get; set; } = string.Empty;

        public List<ProgressPointDto> History { get; set; } = new List<ProgressPointDto>();
    }

    public class SaveProgressInputDto
    {
        public int MemberID { get; set; }
        public int PTID { get; set; }
        public decimal Weight { get; set; }
        public decimal Height { get; set; }
        public decimal BodyFat { get; set; }
        public decimal MuscleMass { get; set; }
        public decimal Waist { get; set; }
        public decimal Chest { get; set; }
        public decimal Hip { get; set; }
        public decimal Arm { get; set; }
        public decimal Thigh { get; set; }
        public string? BenchPressPR { get; set; }
        public string? SquatPR { get; set; }
        public string? DeadliftPR { get; set; }
        public string? Note { get; set; }
    }
}
