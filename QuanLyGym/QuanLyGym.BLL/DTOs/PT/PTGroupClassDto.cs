using System;
using System.Collections.Generic;
using System.Linq;

namespace QuanLyGym.BLL.DTOs.PT
{
    public class PTGroupClassSummaryDto
    {
        public int ClassID { get; set; }
        public string ClassName { get; set; } = string.Empty;
        public string ClassType { get; set; } = string.Empty;
        public int BranchID { get; set; }
        public string BranchName { get; set; } = string.Empty;
        public int RoomID { get; set; }
        public string RoomName { get; set; } = string.Empty;
        public int PTID { get; set; }
        public string DayOfWeek { get; set; } = string.Empty;
        public TimeSpan StartTime { get; set; }
        public TimeSpan EndTime { get; set; }
        public int MaxCapacity { get; set; }
        public string Description { get; set; } = string.Empty;
        public bool Status { get; set; } = true;

        public int EnrolledCount { get; set; }
        public int TodayAttendedCount { get; set; }
        public int TodayMarkedCount { get; set; }
        public bool IsScheduledToday { get; set; }

        public string TimeSlotDisplay => $"{StartTime:hh\\:mm} - {EndTime:hh\\:mm}";
        public string ScheduleDisplay => string.IsNullOrWhiteSpace(DayOfWeek)
            ? TimeSlotDisplay
            : $"{DayOfWeek}  |  {TimeSlotDisplay}";
        public string LocationDisplay => string.IsNullOrWhiteSpace(BranchName)
            ? RoomName
            : $"{RoomName} • {BranchName}";
        public string CapacityDisplay => $"{EnrolledCount}/{MaxCapacity}";
        public int OccupancyPercent => MaxCapacity > 0
            ? Math.Min(100, (int)Math.Round(EnrolledCount * 100.0 / MaxCapacity))
            : 0;
        public string StatusDisplay => Status ? "Đang hoạt động" : "Tạm ngưng";
    }

    public class PTSessionRosterItemDto
    {
        public int MemberID { get; set; }
        public string MemberCode { get; set; } = string.Empty;
        public string MemberName { get; set; } = string.Empty;
        public string Phone { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;
        public DateTime EnrollmentDate { get; set; }

        public int? AttendanceID { get; set; }
        public string AttendanceStatus { get; set; } = "Unmarked"; // Unmarked | Attended | Absent | Excused
        public string Note { get; set; } = string.Empty;
        public DateTime? MarkedAt { get; set; }

        public string EnrollmentDateDisplay => EnrollmentDate.ToString("dd/MM/yyyy");
        public string StatusLabel => AttendanceStatus switch
        {
            "Attended" => "Có mặt",
            "Absent" => "Vắng",
            "Excused" => "Có phép",
            _ => "Chưa điểm danh"
        };
    }

    public class PTSessionRosterResultDto
    {
        public PTGroupClassSummaryDto ClassInfo { get; set; } = new PTGroupClassSummaryDto();
        public DateTime SessionDate { get; set; }
        public bool IsScheduledOnDate { get; set; }
        public string DayMismatchWarning { get; set; } = string.Empty;
        public List<PTSessionRosterItemDto> Members { get; set; } = new List<PTSessionRosterItemDto>();

        public int TotalEnrolled => Members.Count;
        public int AttendedCount => Members.Count(m => string.Equals(m.AttendanceStatus, "Attended", StringComparison.Ordinal));
        public int AbsentCount => Members.Count(m => string.Equals(m.AttendanceStatus, "Absent", StringComparison.Ordinal));
        public int ExcusedCount => Members.Count(m => string.Equals(m.AttendanceStatus, "Excused", StringComparison.Ordinal));
        public int UnmarkedCount => Members.Count(m => string.Equals(m.AttendanceStatus, "Unmarked", StringComparison.Ordinal));
        public int MarkedCount => TotalEnrolled - UnmarkedCount;

        public double AttendanceRatePercent => TotalEnrolled > 0
            ? Math.Round(AttendedCount * 100.0 / TotalEnrolled, 1)
            : 0;
    }

    public class PTAttendanceSaveItemDto
    {
        public int MemberID { get; set; }
        public string AttendanceStatus { get; set; } = "Unmarked";
        public string? Note { get; set; }
    }

    public class PTSessionHistoryDto
    {
        public DateTime SessionDate { get; set; }
        public int AttendedCount { get; set; }
        public int AbsentCount { get; set; }
        public int ExcusedCount { get; set; }
        public int TotalMarked { get; set; }
        public DateTime LastMarkedAt { get; set; }

        public string SessionDateDisplay => SessionDate.ToString("dd/MM/yyyy");
        public string SummaryDisplay =>
            $"{SessionDateDisplay} — Có mặt: {AttendedCount} | Vắng: {AbsentCount} | Có phép: {ExcusedCount}";

        public override string ToString() => SummaryDisplay;
    }

    public class PTGroupClassKpiDto
    {
        public int TotalClasses { get; set; }
        public int TodayClasses { get; set; }
        public int TotalEnrolledMembers { get; set; }
        public int TodayAttendedCount { get; set; }
    }
}
