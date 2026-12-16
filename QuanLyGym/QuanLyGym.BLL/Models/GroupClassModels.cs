using System;
using System.Collections.Generic;

namespace QuanLyGym.BLL.Models
{
    public class GroupClassDto
    {
        public int ClassID { get; set; }
        public string ClassCode => $"#CLS-{ClassID}";

        public string ClassName { get; set; } = string.Empty;
        public string ClassType { get; set; } = "Yoga";
        public string Description { get; set; } = string.Empty;

        public int PTID { get; set; }
        public string PTName { get; set; } = string.Empty;
        public string PTSpecialization { get; set; } = string.Empty;

        public int RoomID { get; set; }
        public string RoomName { get; set; } = string.Empty;

        public int BranchID { get; set; }
        public string BranchName { get; set; } = string.Empty;

        public string ScheduleDays { get; set; } = "Thứ 2 - 4 - 6";
        public TimeSpan StartTime { get; set; } = new TimeSpan(18, 0, 0);
        public TimeSpan EndTime { get; set; } = new TimeSpan(19, 15, 0);

        public string ScheduleDisplay => $"{ScheduleDays} ({StartTime:hh\\:mm} - {EndTime:hh\\:mm})";
        public string ClassTypeDisplay => $"Phân loại: {ClassType}";

        public int CurrentCount { get; set; }
        public int MaxCapacity { get; set; } = 20;
        public int PercentFull => MaxCapacity > 0
            ? Math.Min(100, (int)Math.Round(CurrentCount * 100.0 / MaxCapacity))
            : 0;
        public string CapacityDisplay => $"{CurrentCount} / {MaxCapacity}";

        public bool IsActive { get; set; } = true;
        public string StatusText => !IsActive
            ? "Đã đóng"
            : (CurrentCount >= MaxCapacity ? "Đã đầy" : "Mở ĐK");
    }

    public class GroupClassSummaryDto
    {
        public int TotalClasses { get; set; }
        public int OpenClasses { get; set; }
        public int FullClasses { get; set; }
        public int ClosedClasses { get; set; }
    }

    public class GroupClassFilterDto
    {
        public string Keyword { get; set; } = string.Empty;
        public int? PTID { get; set; }
        public int? RoomID { get; set; }
        public int? BranchID { get; set; }
        public string Status { get; set; } = "Tất cả"; // "Tất cả", "Mở ĐK", "Đã đầy", "Đã đóng"
    }

    public class ClassRegistrationDto
    {
        public int EnrollmentID { get; set; }
        public string RegCode => $"#{EnrollmentID}";

        public int ClassID { get; set; }
        public string ClassName { get; set; } = string.Empty;
        public string ScheduleDisplay { get; set; } = string.Empty;

        public string PTName { get; set; } = string.Empty;
        public string RoomName { get; set; } = string.Empty;
        public string BranchName { get; set; } = string.Empty;

        public int MemberID { get; set; }
        public string MemberName { get; set; } = string.Empty;
        public string MemberPhone { get; set; } = string.Empty;
        public string MemberEmail { get; set; } = string.Empty;
        public string MemberGender { get; set; } = string.Empty;
        public DateTime? MemberDateOfBirth { get; set; }
        public string MemberAddress { get; set; } = string.Empty;
        public string MemberBranchName { get; set; } = string.Empty;

        public DateTime EnrollmentDate { get; set; } = DateTime.Now;
        public string EnrollmentDateDisplay => EnrollmentDate.ToString("dd/MM/yyyy");

        public string AttendanceStatus { get; set; } = "Absent"; // "Attended", "Absent", "Cancelled"
        public string StatusDisplay => AttendanceStatus switch
        {
            "Attended" => "Đã có mặt",
            "Cancelled" => "Đã hủy",
            _ => "Chờ / Vắng"
        };

        public string Note { get; set; } = string.Empty;
    }

    public class ClassAttendanceSummaryDto
    {
        public int TotalEnrollments { get; set; }
        public int AttendedCount { get; set; }
        public int AbsentOrWaitingCount { get; set; }
        public int CancelledCount { get; set; }
    }

    public class ClassAttendanceFilterDto
    {
        public string Keyword { get; set; } = string.Empty;
        public int? ClassID { get; set; }
        public string Status { get; set; } = "Tất cả"; // "Tất cả", "Attended", "Absent", "Cancelled"
        public DateTime? SpecificDate { get; set; }
    }

    public class GroupClassLookupDto
    {
        public int ClassID { get; set; }
        public string ClassName { get; set; } = string.Empty;
        public string ScheduleDisplay { get; set; } = string.Empty;
        public string RoomName { get; set; } = string.Empty;
        public int CurrentCount { get; set; }
        public int MaxCapacity { get; set; }
        public bool IsActive { get; set; }
        public string StatusText => !IsActive ? "Đã đóng" : (CurrentCount >= MaxCapacity ? "Đã đầy" : "Mở ĐK");
        public string DisplayText => $"{ClassName} ({CurrentCount}/{MaxCapacity})";
    }
}
