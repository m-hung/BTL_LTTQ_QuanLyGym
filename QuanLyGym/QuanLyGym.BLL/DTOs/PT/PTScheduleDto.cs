using System;

namespace QuanLyGym.BLL.DTOs.PT
{
    public class PTScheduleItemDto
    {
        public int ScheduleID { get; set; }
        public int MemberID { get; set; }
        public string MemberCode { get; set; } = string.Empty;
        public string MemberName { get; set; } = string.Empty;
        public string MemberInitials { get; set; } = string.Empty;
        public string Phone { get; set; } = string.Empty;
        public string ProgressText { get; set; } = string.Empty;

        public DateTime TrainingDate { get; set; }
        public TimeSpan StartTime { get; set; }
        public TimeSpan EndTime { get; set; }
        public string RoomName { get; set; } = string.Empty;
        public string TrainingType { get; set; } = string.Empty;
        public string Note { get; set; } = string.Empty;
        public string Status { get; set; } = string.Empty;

        public bool IsCompleted { get; set; }
        public bool IsPending { get; set; }
    }

    public class PTWeekTopStatsDto
    {
        public DateTime WeekMonday { get; set; }
        public string WorkShiftTitle { get; set; } = "Ca Sáng";
        public string WorkShiftTime { get; set; } = "08:00 – 16:00";
        public int TodayTotal { get; set; }
        public int TodayCompleted { get; set; }
        public int WeekSessionCount { get; set; }
        public double WeekTotalHours { get; set; }
    }
}
