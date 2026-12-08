using System;

namespace QuanLyGym.BLL.DTOs.PT
{
    public class PTMemberSummaryDto
    {
        public int MemberID { get; set; }
        public string MemberCode { get; set; } = string.Empty;
        public string Initials { get; set; } = string.Empty;
        public string FullName { get; set; } = string.Empty;
        public string Phone { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;
        public string PackageName { get; set; } = string.Empty;

        /// <summary>Số buổi đã hoàn thành với PT này (Status == Completed).</summary>
        public int SessionsTaughtByPT { get; set; }

        /// <summary>Tổng số buổi PT của gói đang sử dụng.</summary>
        public int TotalPTSessions { get; set; }

        /// <summary>Số buổi PT đã dùng trong gói.</summary>
        public int UsedPTSessions { get; set; }

        /// <summary>Số buổi PT còn lại trong gói.</summary>
        public int RemainingPTSessions { get; set; }

        /// <summary>Ngày tập gần nhất của hội viên với PT.</summary>
        public DateTime? LastTrainingDate { get; set; }

        public string Goal { get; set; } = string.Empty;
        public int ColorIndex { get; set; }
    }
}
