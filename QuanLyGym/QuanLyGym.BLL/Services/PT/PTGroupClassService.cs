using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using QuanLyGym.BLL.DTOs.PT;
using QuanLyGym.BLL.Helpers;
using QuanLyGym.BLL.Models;
using QuanLyGym.DAL.Entities;

namespace QuanLyGym.BLL.Services.PT
{
    /// <summary>
    /// Nghiệp vụ Lớp học nhóm phụ trách & Điểm danh từng buổi học cho phân hệ PT.
    /// Đọc danh sách ghi danh từ ClassEnrollments (không ghi đè trạng thái của Admin/Member)
    /// và lưu điểm danh độc lập theo ngày vào bảng ClassSessionAttendances.
    /// </summary>
    public class PTGroupClassService
    {
        public const string StatusAttended = "Attended";
        public const string StatusAbsent = "Absent";
        public const string StatusExcused = "Excused";
        public const string StatusUnmarked = "Unmarked";
        public const string StatusCancelled = "Cancelled";
        public const int MaxNoteLength = 255;

        public static readonly string[] ClassTypeFilters =
        {
            "Tất cả",
            "Yoga",
            "Boxing",
            "Zumba",
            "Pilates",
            "Khác"
        };

        private static readonly HashSet<string> StandardClassTypes = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "Yoga",
            "Boxing",
            "Zumba",
            "Pilates"
        };

        private readonly PTDataStore _store = PTDataStore.Instance;

        /// <summary>
        /// Kiểm tra xem một ngày cụ thể có trùng với chuỗi thứ lặp hàng tuần của lớp (VD: "Thứ 2 - 4 - 6", "T3, T5, T7", "Chủ nhật") hay không.
        /// </summary>
        public static bool IsScheduledOnDate(string? dayOfWeekText, DateTime date)
        {
            if (string.IsNullOrWhiteSpace(dayOfWeekText))
                return false;

            string normalized = dayOfWeekText.Trim().ToLowerInvariant();
            if (normalized.Contains("hàng ngày") || normalized.Contains("hang ngay")
                || normalized.Contains("mỗi ngày") || normalized.Contains("moi ngay")
                || normalized.Contains("cả tuần") || normalized.Contains("ca tuan"))
            {
                return true;
            }

            if (date.DayOfWeek == DayOfWeek.Sunday)
            {
                return normalized.Contains("chủ nhật")
                    || normalized.Contains("chu nhat")
                    || Regex.IsMatch(normalized, @"(?<![a-z0-9])cn(?![a-z0-9])")
                    || Regex.IsMatch(normalized, @"(?<!\d)8(?!\d)");
            }

            int vietDayNumber = (int)date.DayOfWeek + 1; // Monday = 2 .. Saturday = 7
            if (Regex.IsMatch(normalized, $@"(?<!\d){vietDayNumber}(?!\d)"))
                return true;

            string wordMatch = date.DayOfWeek switch
            {
                DayOfWeek.Monday => "thứ hai",
                DayOfWeek.Tuesday => "thứ ba",
                DayOfWeek.Wednesday => "thứ tư",
                DayOfWeek.Thursday => "thứ năm",
                DayOfWeek.Friday => "thứ sáu",
                DayOfWeek.Saturday => "thứ bảy",
                _ => string.Empty
            };

            string asciiWordMatch = date.DayOfWeek switch
            {
                DayOfWeek.Monday => "thu hai",
                DayOfWeek.Tuesday => "thu ba",
                DayOfWeek.Wednesday => "thu tu",
                DayOfWeek.Thursday => "thu nam",
                DayOfWeek.Friday => "thu sau",
                DayOfWeek.Saturday => "thu bay",
                _ => string.Empty
            };

            return (!string.IsNullOrEmpty(wordMatch) && normalized.Contains(wordMatch))
                || (!string.IsNullOrEmpty(asciiWordMatch) && normalized.Contains(asciiWordMatch));
        }

        public static string? NormalizeAttendanceStatus(string? status)
        {
            if (string.IsNullOrWhiteSpace(status))
                return null;

            string trimmed = status.Trim();
            if (string.Equals(trimmed, StatusAttended, StringComparison.OrdinalIgnoreCase))
                return StatusAttended;
            if (string.Equals(trimmed, StatusAbsent, StringComparison.OrdinalIgnoreCase))
                return StatusAbsent;
            if (string.Equals(trimmed, StatusExcused, StringComparison.OrdinalIgnoreCase))
                return StatusExcused;
            if (string.Equals(trimmed, StatusUnmarked, StringComparison.OrdinalIgnoreCase))
                return StatusUnmarked;

            return null;
        }

        public static PTGroupClassKpiDto CalculateKpis(IEnumerable<PTGroupClassSummaryDto> classes)
        {
            var list = classes?.ToList() ?? new List<PTGroupClassSummaryDto>();
            return new PTGroupClassKpiDto
            {
                TotalClasses = list.Count,
                TodayClasses = list.Count(c => c.Status && c.IsScheduledToday),
                TotalEnrolledMembers = list.Where(c => c.Status).Sum(c => c.EnrolledCount),
                TodayAttendedCount = list.Sum(c => c.TodayAttendedCount)
            };
        }

        /// <summary>
        /// Lấy danh sách các lớp học nhóm do PT hiện tại phụ trách.
        /// </summary>
        public ServiceResult<List<PTGroupClassSummaryDto>> GetAssignedClasses(
            int ptId,
            string? keyword = null,
            string? classType = null,
            bool includeInactive = false)
        {
            if (ptId <= 0)
            {
                return ServiceResult<List<PTGroupClassSummaryDto>>.Fail(
                    "Không xác định được mã huấn luyện viên (PT) đang đăng nhập.");
            }

            if (!_store.IsDatabaseAvailable())
            {
                return ServiceResult<List<PTGroupClassSummaryDto>>.Fail(
                    "Không thể kết nối cơ sở dữ liệu để tải danh sách lớp phụ trách.");
            }

            try
            {
                using var db = _store.CreateDbContext();
                var query = db.Classes
                    .AsNoTracking()
                    .Include(c => c.Room)
                    .Include(c => c.Branch)
                    .Where(c => c.PTID == ptId);

                if (!includeInactive)
                {
                    query = query.Where(c => c.Status);
                }

                var entities = query.ToList();
                var classIds = entities.Select(c => c.ClassID).ToList();

                var enrolledByClass = new Dictionary<int, int>();
                var todayAttendedByClass = new Dictionary<int, int>();
                var todayMarkedByClass = new Dictionary<int, int>();

                if (classIds.Count > 0)
                {
                    enrolledByClass = db.ClassEnrollments
                        .AsNoTracking()
                        .Where(e => classIds.Contains(e.ClassID) && e.AttendanceStatus != StatusCancelled)
                        .GroupBy(e => e.ClassID)
                        .Select(g => new
                        {
                            ClassID = g.Key,
                            Count = g.Select(x => x.MemberID).Distinct().Count()
                        })
                        .ToDictionary(x => x.ClassID, x => x.Count);

                    DateTime today = DateTime.Today;
                    var todayRecords = db.ClassSessionAttendances
                        .AsNoTracking()
                        .Where(a => classIds.Contains(a.ClassID) && a.SessionDate == today)
                        .GroupBy(a => a.ClassID)
                        .Select(g => new
                        {
                            ClassID = g.Key,
                            AttendedCount = g.Count(x => x.AttendanceStatus == StatusAttended),
                            MarkedCount = g.Count()
                        })
                        .ToList();

                    foreach (var rec in todayRecords)
                    {
                        todayAttendedByClass[rec.ClassID] = rec.AttendedCount;
                        todayMarkedByClass[rec.ClassID] = rec.MarkedCount;
                    }
                }

                DateTime nowDate = DateTime.Today;
                var summaries = entities.Select(c => new PTGroupClassSummaryDto
                {
                    ClassID = c.ClassID,
                    ClassName = c.ClassName,
                    ClassType = c.ClassType,
                    BranchID = c.BranchID,
                    BranchName = c.Branch?.BranchName ?? string.Empty,
                    RoomID = c.RoomID,
                    RoomName = c.Room?.RoomName ?? string.Empty,
                    PTID = c.PTID,
                    DayOfWeek = c.DayOfWeek,
                    StartTime = c.StartTime,
                    EndTime = c.EndTime,
                    MaxCapacity = c.MaxCapacity,
                    Description = c.Description,
                    Status = c.Status,
                    EnrolledCount = enrolledByClass.TryGetValue(c.ClassID, out int enrolled) ? enrolled : 0,
                    TodayAttendedCount = todayAttendedByClass.TryGetValue(c.ClassID, out int att) ? att : 0,
                    TodayMarkedCount = todayMarkedByClass.TryGetValue(c.ClassID, out int mk) ? mk : 0,
                    IsScheduledToday = IsScheduledOnDate(c.DayOfWeek, nowDate)
                }).AsEnumerable();

                if (!string.IsNullOrWhiteSpace(classType) &&
                    !string.Equals(classType.Trim(), "Tất cả", StringComparison.OrdinalIgnoreCase))
                {
                    string typeFilter = classType.Trim();
                    if (string.Equals(typeFilter, "Khác", StringComparison.OrdinalIgnoreCase))
                    {
                        summaries = summaries.Where(c => !StandardClassTypes.Contains(c.ClassType));
                    }
                    else
                    {
                        summaries = summaries.Where(c => string.Equals(c.ClassType, typeFilter, StringComparison.OrdinalIgnoreCase));
                    }
                }

                if (!string.IsNullOrWhiteSpace(keyword))
                {
                    string kw = keyword.Trim();
                    summaries = summaries.Where(c =>
                        c.ClassName.Contains(kw, StringComparison.OrdinalIgnoreCase) ||
                        c.ClassType.Contains(kw, StringComparison.OrdinalIgnoreCase) ||
                        c.RoomName.Contains(kw, StringComparison.OrdinalIgnoreCase) ||
                        c.BranchName.Contains(kw, StringComparison.OrdinalIgnoreCase) ||
                        c.DayOfWeek.Contains(kw, StringComparison.OrdinalIgnoreCase));
                }

                var result = summaries
                    .OrderByDescending(c => c.Status)
                    .ThenByDescending(c => c.IsScheduledToday)
                    .ThenBy(c => c.StartTime)
                    .ThenBy(c => c.ClassName)
                    .ToList();

                return ServiceResult<List<PTGroupClassSummaryDto>>.Ok(result);
            }
            catch (Exception ex)
            {
                return ServiceResult<List<PTGroupClassSummaryDto>>.Fail(
                    "Không thể tải danh sách lớp phụ trách: " + ex.Message);
            }
        }

        /// <summary>
        /// Lấy chi tiết lớp học nhóm (xác thực quyền sở hữu của PT).
        /// </summary>
        public ServiceResult<PTGroupClassSummaryDto> GetClassDetail(int ptId, int classId)
        {
            if (ptId <= 0)
            {
                return ServiceResult<PTGroupClassSummaryDto>.Fail(
                    "Không xác định được mã huấn luyện viên (PT) đang đăng nhập.");
            }

            if (classId <= 0)
            {
                return ServiceResult<PTGroupClassSummaryDto>.Fail("Mã lớp học không hợp lệ.");
            }

            if (!_store.IsDatabaseAvailable())
            {
                return ServiceResult<PTGroupClassSummaryDto>.Fail(
                    "Không thể kết nối cơ sở dữ liệu để tải chi tiết lớp học.");
            }

            try
            {
                using var db = _store.CreateDbContext();
                var cls = db.Classes
                    .AsNoTracking()
                    .Include(c => c.Room)
                    .Include(c => c.Branch)
                    .FirstOrDefault(c => c.ClassID == classId);

                if (cls == null)
                {
                    return ServiceResult<PTGroupClassSummaryDto>.Fail("Không tìm thấy thông tin lớp học.");
                }

                if (cls.PTID != ptId)
                {
                    return ServiceResult<PTGroupClassSummaryDto>.Fail(
                        "Bạn không có quyền truy cập lớp học không thuộc quyền phụ trách.");
                }

                int enrolledCount = db.ClassEnrollments
                    .AsNoTracking()
                    .Where(e => e.ClassID == classId && e.AttendanceStatus != StatusCancelled)
                    .Select(e => e.MemberID)
                    .Distinct()
                    .Count();

                DateTime today = DateTime.Today;
                var todayAttendances = db.ClassSessionAttendances
                    .AsNoTracking()
                    .Where(a => a.ClassID == classId && a.SessionDate == today)
                    .Select(a => a.AttendanceStatus)
                    .ToList();

                var dto = new PTGroupClassSummaryDto
                {
                    ClassID = cls.ClassID,
                    ClassName = cls.ClassName,
                    ClassType = cls.ClassType,
                    BranchID = cls.BranchID,
                    BranchName = cls.Branch?.BranchName ?? string.Empty,
                    RoomID = cls.RoomID,
                    RoomName = cls.Room?.RoomName ?? string.Empty,
                    PTID = cls.PTID,
                    DayOfWeek = cls.DayOfWeek,
                    StartTime = cls.StartTime,
                    EndTime = cls.EndTime,
                    MaxCapacity = cls.MaxCapacity,
                    Description = cls.Description,
                    Status = cls.Status,
                    EnrolledCount = enrolledCount,
                    TodayAttendedCount = todayAttendances.Count(s => s == StatusAttended),
                    TodayMarkedCount = todayAttendances.Count,
                    IsScheduledToday = IsScheduledOnDate(cls.DayOfWeek, today)
                };

                return ServiceResult<PTGroupClassSummaryDto>.Ok(dto);
            }
            catch (Exception ex)
            {
                return ServiceResult<PTGroupClassSummaryDto>.Fail(
                    "Không thể tải chi tiết lớp học: " + ex.Message);
            }
        }

        /// <summary>
        /// Lấy danh sách học viên đang đăng ký lớp kèm trạng thái điểm danh theo ngày SessionDate.
        /// </summary>
        public ServiceResult<PTSessionRosterResultDto> GetSessionRoster(int ptId, int classId, DateTime sessionDate)
        {
            if (ptId <= 0)
            {
                return ServiceResult<PTSessionRosterResultDto>.Fail(
                    "Không xác định được mã huấn luyện viên (PT) đang đăng nhập.");
            }

            if (classId <= 0)
            {
                return ServiceResult<PTSessionRosterResultDto>.Fail("Vui lòng chọn một lớp học hợp lệ.");
            }

            DateTime targetDate = sessionDate.Date;
            if (targetDate > DateTime.Today)
            {
                return ServiceResult<PTSessionRosterResultDto>.Fail(
                    "Không thể xem hoặc điểm danh cho ngày trong tương lai.",
                    new Dictionary<string, string> { ["SessionDate"] = "Ngày điểm danh không được lớn hơn ngày hôm nay." });
            }

            if (!_store.IsDatabaseAvailable())
            {
                return ServiceResult<PTSessionRosterResultDto>.Fail(
                    "Không thể kết nối cơ sở dữ liệu để tải danh sách học viên.");
            }

            try
            {
                using var db = _store.CreateDbContext();
                var cls = db.Classes
                    .AsNoTracking()
                    .Include(c => c.Room)
                    .Include(c => c.Branch)
                    .FirstOrDefault(c => c.ClassID == classId);

                if (cls == null)
                {
                    return ServiceResult<PTSessionRosterResultDto>.Fail("Không tìm thấy lớp học được chọn.");
                }

                if (cls.PTID != ptId)
                {
                    return ServiceResult<PTSessionRosterResultDto>.Fail(
                        "Bạn không có quyền xem hoặc điểm danh lớp học không thuộc quyền phụ trách.");
                }

                // Danh sách học viên đăng ký active (loại bỏ Cancelled, gom distinct theo MemberID lấy ngày ĐK mới nhất)
                var rawEnrollments = db.ClassEnrollments
                    .AsNoTracking()
                    .Include(e => e.Member)
                    .Where(e => e.ClassID == classId && e.AttendanceStatus != StatusCancelled && e.Member != null)
                    .ToList();

                var distinctMembers = rawEnrollments
                    .GroupBy(e => e.MemberID)
                    .Select(g =>
                    {
                        var latest = g.OrderByDescending(x => x.EnrollmentDate).First();
                        return new
                        {
                            MemberID = g.Key,
                            Member = latest.Member!,
                            EnrollmentDate = latest.EnrollmentDate
                        };
                    })
                    .OrderBy(x => x.Member.FullName)
                    .ThenBy(x => x.MemberID)
                    .ToList();

                var sessionAttendances = db.ClassSessionAttendances
                    .AsNoTracking()
                    .Where(a => a.ClassID == classId && a.SessionDate == targetDate)
                    .ToList()
                    .ToDictionary(a => a.MemberID, a => a);

                DateTime today = DateTime.Today;
                var todayAttendances = targetDate == today
                    ? sessionAttendances.Values.Select(a => a.AttendanceStatus).ToList()
                    : db.ClassSessionAttendances
                        .AsNoTracking()
                        .Where(a => a.ClassID == classId && a.SessionDate == today)
                        .Select(a => a.AttendanceStatus)
                        .ToList();

                var classInfo = new PTGroupClassSummaryDto
                {
                    ClassID = cls.ClassID,
                    ClassName = cls.ClassName,
                    ClassType = cls.ClassType,
                    BranchID = cls.BranchID,
                    BranchName = cls.Branch?.BranchName ?? string.Empty,
                    RoomID = cls.RoomID,
                    RoomName = cls.Room?.RoomName ?? string.Empty,
                    PTID = cls.PTID,
                    DayOfWeek = cls.DayOfWeek,
                    StartTime = cls.StartTime,
                    EndTime = cls.EndTime,
                    MaxCapacity = cls.MaxCapacity,
                    Description = cls.Description,
                    Status = cls.Status,
                    EnrolledCount = distinctMembers.Count,
                    TodayAttendedCount = todayAttendances.Count(s => s == StatusAttended),
                    TodayMarkedCount = todayAttendances.Count,
                    IsScheduledToday = IsScheduledOnDate(cls.DayOfWeek, today)
                };

                var roster = new List<PTSessionRosterItemDto>(distinctMembers.Count);
                foreach (var m in distinctMembers)
                {
                    sessionAttendances.TryGetValue(m.MemberID, out var att);
                    roster.Add(new PTSessionRosterItemDto
                    {
                        MemberID = m.MemberID,
                        MemberCode = !string.IsNullOrWhiteSpace(m.Member.MemberCode) ? m.Member.MemberCode : $"HV{m.MemberID:D5}",
                        MemberName = m.Member.FullName,
                        Phone = m.Member.Phone,
                        Email = m.Member.Email,
                        EnrollmentDate = m.EnrollmentDate,
                        AttendanceID = att?.AttendanceID,
                        AttendanceStatus = att != null ? att.AttendanceStatus : StatusUnmarked,
                        Note = att?.Note ?? string.Empty,
                        MarkedAt = att?.MarkedAt
                    });
                }

                bool scheduledOnDate = IsScheduledOnDate(cls.DayOfWeek, targetDate);
                string mismatchWarning = scheduledOnDate
                    ? string.Empty
                    : $"Ngày {targetDate:dd/MM/yyyy} ({PTDisplayHelper.DayLong(targetDate)}) không trùng lịch cố định ({cls.DayOfWeek}). Bạn vẫn có thể chấm công buổi học bù nếu xác nhận.";

                var result = new PTSessionRosterResultDto
                {
                    ClassInfo = classInfo,
                    SessionDate = targetDate,
                    IsScheduledOnDate = scheduledOnDate,
                    DayMismatchWarning = mismatchWarning,
                    Members = roster
                };

                string message = roster.Count == 0
                    ? "Lớp học này hiện chưa có học viên đăng ký."
                    : string.Empty;

                return ServiceResult<PTSessionRosterResultDto>.Ok(result, message);
            }
            catch (Exception ex)
            {
                return ServiceResult<PTSessionRosterResultDto>.Fail(
                    "Không thể tải danh sách điểm danh buổi học: " + ex.Message);
            }
        }

        /// <summary>
        /// Lưu (upsert) điểm danh buổi học vào ClassSessionAttendances theo khóa duy nhất (ClassID, MemberID, SessionDate).
        /// Không thay đổi dữ liệu trong bảng ClassEnrollments.
        /// </summary>
        public ServiceResult<PTSessionRosterResultDto> SaveSessionAttendance(
            int ptId,
            int classId,
            DateTime sessionDate,
            List<PTAttendanceSaveItemDto>? items)
        {
            var errors = new Dictionary<string, string>();

            if (ptId <= 0)
            {
                errors["PTID"] = "Không xác định được huấn luyện viên đang đăng nhập.";
            }

            if (classId <= 0)
            {
                errors["ClassID"] = "Vui lòng chọn lớp học trước khi lưu điểm danh.";
            }

            DateTime targetDate = sessionDate.Date;
            if (targetDate > DateTime.Today)
            {
                errors["SessionDate"] = "Không thể điểm danh cho ngày trong tương lai.";
            }
            else if (targetDate < DateTime.Today)
            {
                errors["SessionDate"] = "Không thể điểm danh hoặc chỉnh sửa điểm danh cho ngày trong quá khứ. Chỉ được điểm danh cho buổi học hôm nay.";
            }

            if (items == null)
            {
                errors["Items"] = "Dữ liệu điểm danh không hợp lệ.";
            }

            if (errors.Count > 0)
            {
                return ServiceResult<PTSessionRosterResultDto>.Fail(errors.Values.First(), errors);
            }

            if (!_store.IsDatabaseAvailable())
            {
                return ServiceResult<PTSessionRosterResultDto>.Fail(
                    "Không thể kết nối cơ sở dữ liệu để lưu điểm danh.");
            }

            try
            {
                using var db = _store.CreateDbContext();

                var cls = db.Classes.AsNoTracking().FirstOrDefault(c => c.ClassID == classId);
                if (cls == null)
                {
                    return ServiceResult<PTSessionRosterResultDto>.Fail("Không tìm thấy lớp học được chọn.");
                }

                if (cls.PTID != ptId)
                {
                    return ServiceResult<PTSessionRosterResultDto>.Fail(
                        "Bạn không có quyền điểm danh lớp học không thuộc quyền phụ trách.");
                }

                if (!cls.Status)
                {
                    return ServiceResult<PTSessionRosterResultDto>.Fail(
                        "Lớp học đã tạm ngưng hoạt động, không thể lưu điểm danh.");
                }

                var activeMemberIds = db.ClassEnrollments
                    .AsNoTracking()
                    .Where(e => e.ClassID == classId && e.AttendanceStatus != StatusCancelled)
                    .Select(e => e.MemberID)
                    .Distinct()
                    .ToHashSet();

                if (activeMemberIds.Count == 0)
                {
                    return ServiceResult<PTSessionRosterResultDto>.Fail(
                        "Lớp học hiện chưa có học viên đăng ký, không thể lưu điểm danh.");
                }

                // Chuẩn hóa, kiểm tra trạng thái & độ dài ghi chú; bỏ qua dòng Unmarked
                var normalizedByMember = new Dictionary<int, (string Status, string Note)>();
                foreach (var raw in items!)
                {
                    if (raw == null || raw.MemberID <= 0)
                        continue;

                    if (!activeMemberIds.Contains(raw.MemberID))
                    {
                        return ServiceResult<PTSessionRosterResultDto>.Fail(
                            $"Học viên mã HV{raw.MemberID:D3} không nằm trong danh sách đang đăng ký của lớp này.");
                    }

                    string? normalizedStatus = NormalizeAttendanceStatus(raw.AttendanceStatus);
                    if (normalizedStatus == null)
                    {
                        return ServiceResult<PTSessionRosterResultDto>.Fail(
                            $"Trạng thái điểm danh \"{raw.AttendanceStatus}\" không hợp lệ. Chỉ chấp nhận: Attended, Absent hoặc Excused.");
                    }

                    if (normalizedStatus == StatusUnmarked)
                        continue;

                    string cleanNote = (raw.Note ?? string.Empty).Trim();
                    if (cleanNote.Length > MaxNoteLength)
                    {
                        return ServiceResult<PTSessionRosterResultDto>.Fail(
                            $"Ghi chú cho học viên HV{raw.MemberID:D3} vượt quá {MaxNoteLength} ký tự ({cleanNote.Length}/{MaxNoteLength}).");
                    }

                    normalizedByMember[raw.MemberID] = (normalizedStatus, cleanNote);
                }

                if (normalizedByMember.Count == 0)
                {
                    return ServiceResult<PTSessionRosterResultDto>.Fail(
                        "Vui lòng chọn trạng thái điểm danh (Có mặt / Vắng / Có phép) cho ít nhất 1 học viên trước khi lưu.");
                }

                using var transaction = db.Database.BeginTransaction();

                var existingMap = db.ClassSessionAttendances
                    .Where(a => a.ClassID == classId && a.SessionDate == targetDate)
                    .ToList()
                    .ToDictionary(a => a.MemberID, a => a);

                DateTime markedAt = DateTime.Now;
                int insertedCount = 0;
                int updatedCount = 0;

                foreach (var kvp in normalizedByMember)
                {
                    int memberId = kvp.Key;
                    string status = kvp.Value.Status;
                    string note = kvp.Value.Note;

                    if (existingMap.TryGetValue(memberId, out var existing))
                    {
                        existing.AttendanceStatus = status;
                        existing.MarkedByPTID = ptId;
                        existing.MarkedAt = markedAt;
                        existing.Note = note;
                        updatedCount++;
                    }
                    else
                    {
                        db.ClassSessionAttendances.Add(new ClassSessionAttendance
                        {
                            ClassID = classId,
                            MemberID = memberId,
                            MarkedByPTID = ptId,
                            SessionDate = targetDate,
                            AttendanceStatus = status,
                            Note = note,
                            MarkedAt = markedAt
                        });
                        insertedCount++;
                    }
                }

                db.SaveChanges();
                transaction.Commit();

                _store.NotifyChanged();

                var refreshed = GetSessionRoster(ptId, classId, targetDate);
                string summaryMsg = $"Đã lưu điểm danh ngày {targetDate:dd/MM/yyyy} cho {normalizedByMember.Count} học viên";
                if (insertedCount > 0 && updatedCount > 0)
                    summaryMsg += $" (thêm mới {insertedCount}, cập nhật {updatedCount}).";
                else if (insertedCount > 0)
                    summaryMsg += $" (thêm mới {insertedCount}).";
                else
                    summaryMsg += $" (cập nhật {updatedCount}).";

                if (refreshed.Success && refreshed.Data != null)
                {
                    return ServiceResult<PTSessionRosterResultDto>.Ok(refreshed.Data, summaryMsg);
                }

                return ServiceResult<PTSessionRosterResultDto>.Ok(new PTSessionRosterResultDto(), summaryMsg);
            }
            catch (DbUpdateException ex)
            {
                string detail = ex.InnerException?.Message ?? ex.Message;
                return ServiceResult<PTSessionRosterResultDto>.Fail(
                    "Lỗi ràng buộc cơ sở dữ liệu khi lưu điểm danh: " + detail);
            }
            catch (Exception ex)
            {
                return ServiceResult<PTSessionRosterResultDto>.Fail(
                    "Không thể lưu điểm danh buổi học: " + ex.Message);
            }
        }

        /// <summary>
        /// Lấy lịch sử các ngày đã từng điểm danh của lớp học (giảm dần theo ngày).
        /// </summary>
        public ServiceResult<List<PTSessionHistoryDto>> GetSessionHistory(int ptId, int classId, int take = 15)
        {
            if (ptId <= 0)
            {
                return ServiceResult<List<PTSessionHistoryDto>>.Fail(
                    "Không xác định được mã huấn luyện viên (PT) đang đăng nhập.");
            }

            if (classId <= 0)
            {
                return ServiceResult<List<PTSessionHistoryDto>>.Fail("Mã lớp học không hợp lệ.");
            }

            if (!_store.IsDatabaseAvailable())
            {
                return ServiceResult<List<PTSessionHistoryDto>>.Fail(
                    "Không thể kết nối cơ sở dữ liệu để tải lịch sử điểm danh.");
            }

            try
            {
                using var db = _store.CreateDbContext();
                var cls = db.Classes
                    .AsNoTracking()
                    .Where(c => c.ClassID == classId)
                    .Select(c => new { c.ClassID, c.PTID })
                    .FirstOrDefault();

                if (cls == null)
                {
                    return ServiceResult<List<PTSessionHistoryDto>>.Fail("Không tìm thấy lớp học được chọn.");
                }

                if (cls.PTID != ptId)
                {
                    return ServiceResult<List<PTSessionHistoryDto>>.Fail(
                        "Bạn không có quyền xem lịch sử điểm danh của lớp học này.");
                }

                int limit = Math.Clamp(take, 1, 60);
                var history = db.ClassSessionAttendances
                    .AsNoTracking()
                    .Where(a => a.ClassID == classId)
                    .GroupBy(a => a.SessionDate)
                    .Select(g => new PTSessionHistoryDto
                    {
                        SessionDate = g.Key,
                        AttendedCount = g.Count(x => x.AttendanceStatus == StatusAttended),
                        AbsentCount = g.Count(x => x.AttendanceStatus == StatusAbsent),
                        ExcusedCount = g.Count(x => x.AttendanceStatus == StatusExcused),
                        TotalMarked = g.Count(),
                        LastMarkedAt = g.Max(x => x.MarkedAt)
                    })
                    .OrderByDescending(h => h.SessionDate)
                    .Take(limit)
                    .ToList();

                return ServiceResult<List<PTSessionHistoryDto>>.Ok(history);
            }
            catch (Exception ex)
            {
                return ServiceResult<List<PTSessionHistoryDto>>.Fail(
                    "Không thể tải lịch sử điểm danh: " + ex.Message);
            }
        }
    }
}
