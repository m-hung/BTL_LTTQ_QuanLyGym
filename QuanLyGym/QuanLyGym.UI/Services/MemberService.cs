using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using Microsoft.EntityFrameworkCore;
using QuanLyGym.BLL.Services;
using QuanLyGym.DAL;
using QuanLyGym.DAL.Entities;

namespace QuanLyGym.UI.Services
{
    public class CheckInMonthlyStats
    {
        public int TotalCount { get; set; }
        public int ApprovedCount { get; set; }
        public int PendingCount { get; set; }
        public int DistinctDaysCount { get; set; }
        public int StreakDays { get; set; }
    }

    public class GroupClassViewItem
    {
        public int ClassID { get; set; }
        public string ClassName { get; set; } = string.Empty;
        public string ClassType { get; set; } = string.Empty;
        public int BranchID { get; set; }
        public string BranchName { get; set; } = string.Empty;
        public string RoomName { get; set; } = string.Empty;
        public string PTName { get; set; } = string.Empty;
        public string DayOfWeek { get; set; } = string.Empty;
        public TimeSpan StartTime { get; set; }
        public TimeSpan EndTime { get; set; }
        public int MaxCapacity { get; set; }
        public int EnrolledCount { get; set; }
        public string Description { get; set; } = string.Empty;
        public bool IsEnrolledByMe { get; set; }
        public int? MyActiveEnrollmentID { get; set; }

        public string TimeDisplay => $"{StartTime:hh\\:mm} - {EndTime:hh\\:mm}";
        public int SlotsLeft => Math.Max(0, MaxCapacity - EnrolledCount);
        public bool IsFull => EnrolledCount >= MaxCapacity;
    }

    public class MemberService
    {
        private static MemberService? _instance;
        public static MemberService Instance => _instance ??= new MemberService();

        public int CurrentMemberId { get; set; } = 0;

        /// <summary>
        /// Gán CurrentMemberId theo tài khoản đang đăng nhập (AccountID -> MemberID).
        /// Trả về false nếu tài khoản chưa có hồ sơ hội viên (KHÔNG fallback sang MemberID = 1).
        /// </summary>
        public bool LoadCurrentMemberByAccount(int accountId)
        {
            if (accountId <= 0)
            {
                CurrentMemberId = 0;
                return false;
            }

            try
            {
                using var db = new AppDbContext();
                var memberId = db.Members
                    .Where(m => m.AccountID == accountId)
                    .Select(m => (int?)m.MemberID)
                    .FirstOrDefault();

                CurrentMemberId = memberId ?? 0;
                return memberId.HasValue;
            }
            catch
            {
                CurrentMemberId = 0;
                return false;
            }
        }

        public Member? GetCurrentMember()
        {
            if (CurrentMemberId <= 0) return null;
            try
            {
                using var db = new AppDbContext();
                return db.Members
                    .Include(m => m.Branch)
                    .Include(m => m.Account)
                    .FirstOrDefault(m => m.MemberID == CurrentMemberId);
            }
            catch
            {
                return null;
            }
        }

        public Membership? GetActiveMembership()
        {
            if (CurrentMemberId <= 0) return null;
            try
            {
                EnsurePackageBenefitsUpdated();
                using var db = new AppDbContext();
                var today = DateTime.Today;
                return db.Memberships
                    .Include(m => m.Package)
                    .Include(m => m.Branch)
                    .Where(m => m.MemberID == CurrentMemberId &&
                        (m.Status == "Đang hoạt động" || m.Status == "Active") &&
                        m.EndDate >= today)
                    .OrderByDescending(m => m.EndDate)
                    .ThenByDescending(m => m.MembershipID)
                    .FirstOrDefault();
            }
            catch
            {
                return null;
            }
        }

        public bool IsClassicMember()
        {
            try
            {
                var membership = GetActiveMembership();
                if (membership?.Package != null)
                {
                    return !membership.Package.IsPTPackage || membership.Package.TotalPTSessions == 0;
                }
                return true;
            }
            catch
            {
                return true;
            }
        }

        public List<Membership> GetMembershipHistory()
        {
            try
            {
                using var db = new AppDbContext();
                return db.Memberships
                    .Include(m => m.Package)
                    .Include(m => m.Branch)
                    .Where(m => m.MemberID == CurrentMemberId)
                    .OrderByDescending(m => m.Status == "Đang hoạt động" || m.Status == "Active")
                    .ThenByDescending(m => m.EndDate)
                    .ThenByDescending(m => m.StartDate)
                    .ThenByDescending(m => m.MembershipID)
                    .ToList();
            }
            catch
            {
                return new List<Membership>();
            }
        }

        /// <summary>
        /// Lấy lịch tập sắp tới với HLV (Bảng Schedules dành riêng cho tập cùng PT).
        /// </summary>
        private static List<Schedule> ReadScheduleDetails(IQueryable<Schedule> query)
        {
            var rows = query.AsNoTracking().Include(s => s.Room).Include(s => s.Branch)
                .Select(s => new
                {
                    Schedule = s,
                    Trainer = s.PT == null ? null : new PT { PTID = s.PTID, FullName = s.PT.FullName, Branch = s.PT.Branch }
                }).ToList();

            foreach (var row in rows)
                row.Schedule.PT = row.Trainer;
            return rows.Select(row => row.Schedule).ToList();
        }

        private static List<CheckIn> ReadCheckInDetails(IQueryable<CheckIn> query)
        {
            var rows = query.AsNoTracking().Include(c => c.Branch)
                .Select(c => new { CheckIn = c, TrainerName = c.PT == null ? null : c.PT.FullName })
                .ToList();

            foreach (var row in rows)
            {
                if (row.TrainerName != null)
                    row.CheckIn.PT = new PT { PTID = row.CheckIn.PTID.GetValueOrDefault(), FullName = row.TrainerName };
            }
            return rows.Select(row => row.CheckIn).ToList();
        }

        public List<Schedule> GetUpcomingSchedules()
        {
            try
            {
                using var db = new AppDbContext();
                return ReadScheduleDetails(db.Schedules
                    .Where(s => s.MemberID == CurrentMemberId && s.Status != "Cancelled")
                    .OrderBy(s => s.TrainingDate)
                    .ThenBy(s => s.StartTime));
            }
            catch
            {
                return new List<Schedule>();
            }
        }

        /// <summary>
        /// Lấy toàn bộ lịch tập (cả đã tập, đã xác nhận, chờ duyệt, đã hủy) từ Schedules.
        /// </summary>
        public List<Schedule> GetAllSchedules()
        {
            try
            {
                using var db = new AppDbContext();
                return ReadScheduleDetails(db.Schedules
                    .Where(s => s.MemberID == CurrentMemberId)
                    .OrderByDescending(s => s.TrainingDate)
                    .ThenByDescending(s => s.StartTime));
            }
            catch
            {
                return new List<Schedule>();
            }
        }

        /// <summary>
        /// Lấy buổi tập kế tiếp gần nhất với HLV từ bảng Schedules.
        /// </summary>
        public Schedule? GetNextSchedule()
        {
            try
            {
                using var db = new AppDbContext();
                return ReadScheduleDetails(db.Schedules
                    .Where(s => s.MemberID == CurrentMemberId && s.TrainingDate >= DateTime.Today && s.Status != "Cancelled")
                    .OrderBy(s => s.TrainingDate)
                    .ThenBy(s => s.StartTime)
                    .Take(1)).FirstOrDefault();
            }
            catch
            {
                return null;
            }
        }

        /// <summary>
        /// Lấy toàn bộ nhật ký điểm danh vào cửa (Bảng CheckIns - Cả tập tự do và tập có PT).
        /// </summary>
        public List<CheckIn> GetRecentCheckIns()
        {
            try
            {
                using var db = new AppDbContext();
                return ReadCheckInDetails(db.CheckIns
                    .Where(c => c.MemberID == CurrentMemberId)
                    .OrderByDescending(c => c.CheckInTime));
            }
            catch
            {
                return new List<CheckIn>();
            }
        }

        /// <summary>
        /// Lấy lượt check-in gần nhất của hội viên từ bảng CheckIns.
        /// </summary>
        public CheckIn? GetLatestCheckIn()
        {
            try
            {
                using var db = new AppDbContext();
                return ReadCheckInDetails(db.CheckIns
                    .Where(c => c.MemberID == CurrentMemberId)
                    .OrderByDescending(c => c.CheckInTime)
                    .Take(1)).FirstOrDefault();
            }
            catch
            {
                return null;
            }
        }

        /// <summary>
        /// Lấy danh sách điểm danh theo tháng chỉ định từ bảng CheckIns.
        /// </summary>
        public List<CheckIn> GetMonthlyCheckIns(int year, int month)
        {
            try
            {
                using var db = new AppDbContext();
                return ReadCheckInDetails(db.CheckIns
                    .Where(c => c.MemberID == CurrentMemberId && c.CheckInTime.Year == year && c.CheckInTime.Month == month)
                    .OrderByDescending(c => c.CheckInTime));
            }
            catch
            {
                return new List<CheckIn>();
            }
        }

        /// <summary>
        /// Thống kê điểm danh trong tháng (tổng số lần, đã duyệt, chờ duyệt, số ngày đã tập, chuỗi ngày liên tiếp).
        /// </summary>
        public CheckInMonthlyStats GetMonthlyCheckInStats(int year, int month)
        {
            try
            {
                var list = GetMonthlyCheckIns(year, month);
                var distinctDates = list.Select(c => c.CheckInTime.Date).Distinct().OrderByDescending(d => d).ToList();

                int streak = 0;
                DateTime checkDate = DateTime.Today;
                if (!distinctDates.Contains(checkDate))
                {
                    checkDate = checkDate.AddDays(-1);
                }
                while (distinctDates.Contains(checkDate))
                {
                    streak++;
                    checkDate = checkDate.AddDays(-1);
                }

                return new CheckInMonthlyStats
                {
                    TotalCount = list.Count,
                    ApprovedCount = list.Count(c => c.Status == "Approved"),
                    PendingCount = list.Count(c => c.Status == "Pending"),
                    DistinctDaysCount = distinctDates.Count,
                    StreakDays = streak
                };
            }
            catch
            {
                return new CheckInMonthlyStats();
            }
        }

        /// <summary>
        /// Lấy lần đo chỉ số InBody mới nhất.
        /// </summary>
        public Progress? GetLatestProgress()
        {
            try
            {
                using var db = new AppDbContext();
                return db.Progresses
                    .AsNoTracking()
                    .Where(p => p.MemberID == CurrentMemberId)
                    .OrderByDescending(p => p.RecordDate)
                    .ThenByDescending(p => p.ProgressID)
                    .FirstOrDefault();
            }
            catch
            {
                return null;
            }
        }

        public List<Progress> GetProgressHistory()
        {
            try
            {
                using var db = new AppDbContext();
                var rows = db.Progresses
                    .AsNoTracking()
                    .Where(p => p.MemberID == CurrentMemberId)
                    .OrderByDescending(p => p.RecordDate)
                    .ThenByDescending(p => p.ProgressID)
                    .Select(p => new { Measurement = p, TrainerName = p.PT == null ? null : p.PT.FullName })
                    .ToList();

                foreach (var row in rows)
                {
                    if (row.TrainerName != null)
                        row.Measurement.PT = new PT { PTID = row.Measurement.PTID, FullName = row.TrainerName };
                }
                return rows.Select(row => row.Measurement).ToList();
            }
            catch
            {
                return new List<Progress>();
            }
        }

        public bool SaveCheckIn(int? ptId, string note, string? imagePath)
        {
            if (CurrentMemberId <= 0) return false;
            try
            {
                using var db = new AppDbContext();
                var curMember = db.Members.Find(CurrentMemberId);
                if (curMember == null) return false;
                int branchId = curMember.BranchID ?? 1;

                var checkIn = new CheckIn
                {
                    MemberID = CurrentMemberId,
                    PTID = ptId,
                    CheckInTime = DateTime.Now,
                    Status = ptId.HasValue ? "Pending" : "Approved", // Tự do thì tự động Approved, có PT kèm thì chờ PT duyệt
                    Note = note,
                    BranchID = branchId
                };
                db.CheckIns.Add(checkIn);
                db.SaveChanges();

                if (!string.IsNullOrEmpty(imagePath))
                {
                    var img = new CheckInImage
                    {
                        CheckInID = checkIn.CheckInID,
                        ImagePath = imagePath
                    };
                    db.CheckInImages.Add(img);
                    db.SaveChanges();
                }
                return true;
            }
            catch
            {
                return false;
            }
        }

        public bool BookSchedule(DateTime date, TimeSpan start, TimeSpan end, string type, int ptId, int branchId, string note)
        {
            return BookSchedule(date, start, end, type, ptId, branchId, note, out _);
        }

        public bool BookSchedule(DateTime date, TimeSpan start, TimeSpan end, string type, int ptId, int branchId, string note, out string message)
        {
            try
            {
                if (CurrentMemberId <= 0)
                {
                    message = "Không tìm thấy hồ sơ hội viên đang đăng nhập.";
                    return false;
                }

                // 1. Chặn ngày / khung giờ trong quá khứ
                DateTime targetDate = date.Date;
                if (targetDate < DateTime.Today)
                {
                    message = "Không thể đặt lịch tập cho ngày trong quá khứ.";
                    return false;
                }
                if (start >= end)
                {
                    message = "Khung giờ tập không hợp lệ (giờ kết thúc phải sau giờ bắt đầu).";
                    return false;
                }
                if (targetDate == DateTime.Today && start <= DateTime.Now.TimeOfDay)
                {
                    message = "Khung giờ này đã qua trong ngày hôm nay. Vui lòng chọn khung giờ muộn hơn hoặc ngày khác.";
                    return false;
                }

                using var db = new AppDbContext();

                // 2. Kiểm tra gói tập Active còn hạn & số buổi PT còn lại
                var activeMemberships = db.Memberships
                    .Include(m => m.Package)
                    .Where(m => m.MemberID == CurrentMemberId && m.Status == "Đang hoạt động")
                    .OrderByDescending(m => m.EndDate)
                    .ThenByDescending(m => m.MembershipID)
                    .ToList();

                if (activeMemberships.Count == 0)
                {
                    message = "Bạn chưa có gói tập đang hoạt động (Active) để đặt lịch PT.";
                    return false;
                }

                var validMemberships = activeMemberships.Where(m => m.EndDate.Date >= DateTime.Today).ToList();
                if (validMemberships.Count == 0)
                {
                    var latestExpired = activeMemberships.First();
                    message = $"Gói tập của bạn đã hết hạn từ ngày {latestExpired.EndDate:dd/MM/yyyy}. Vui lòng gia hạn gói tập trước khi đặt lịch.";
                    return false;
                }

                var ptMemberships = validMemberships
                    .Where(m => m.Package != null && m.Package.IsPTPackage && m.Package.TotalPTSessions > 0)
                    .ToList();

                if (ptMemberships.Count == 0)
                {
                    message = "Gói tập hiện tại của bạn không bao gồm buổi tập kèm PT 1-1.";
                    return false;
                }

                // Chọn gói PT còn hạn bao trùm được ngày tập (ưu tiên gói còn buổi)
                var activeMembership = ptMemberships
                    .Where(m => m.EndDate.Date >= targetDate)
                    .OrderByDescending(m => (m.Package!.TotalPTSessions - m.UsedPTSessions) > 0)
                    .ThenByDescending(m => m.EndDate)
                    .FirstOrDefault();

                if (activeMembership == null)
                {
                    var maxEnd = ptMemberships.Max(m => m.EndDate.Date);
                    message = $"Ngày tập ({targetDate:dd/MM/yyyy}) vượt quá hạn sử dụng gói PT ({maxEnd:dd/MM/yyyy}).";
                    return false;
                }

                int totalSessions = activeMembership.Package!.TotalPTSessions;
                int usedSessions = activeMembership.UsedPTSessions;
                if (usedSessions >= totalSessions)
                {
                    message = $"Bạn đã sử dụng hết số buổi PT 1-1 của gói ({usedSessions}/{totalSessions} buổi).";
                    return false;
                }

                int upcomingBooked = db.Schedules.Count(s =>
                    s.MemberID == CurrentMemberId &&
                    s.TrainingDate >= DateTime.Today &&
                    (s.Status == "Pending" || s.Status == "Confirmed"));

                if (usedSessions + upcomingBooked >= totalSessions)
                {
                    message = $"Số buổi đã dùng ({usedSessions}) cộng với các buổi sắp tới đã đặt ({upcomingBooked}) đã đạt giới hạn {totalSessions} buổi của gói.";
                    return false;
                }

                // 3. Kiểm tra trùng lịch của chính hội viên (chồng chéo khung giờ)
                bool memberConflict = db.Schedules.Any(s =>
                    s.MemberID == CurrentMemberId &&
                    s.TrainingDate.Date == targetDate &&
                    s.Status != "Cancelled" &&
                    start < s.EndTime && end > s.StartTime);

                if (memberConflict)
                {
                    message = $"Bạn đã có lịch tập khác bị trùng khung giờ {start:hh\\:mm} - {end:hh\\:mm} ngày {targetDate:dd/MM/yyyy}.";
                    return false;
                }

                // 4. Kiểm tra PT tồn tại & có bận ca đó không (Schedules + Classes)
                var trainerName = db.PTs.Where(p => p.PTID == ptId && p.Status).Select(p => p.FullName).FirstOrDefault();
                if (trainerName == null)
                {
                    message = "Huấn luyện viên đã chọn hiện không khả dụng.";
                    return false;
                }

                bool ptScheduleConflict = db.Schedules.Any(s =>
                    s.PTID == ptId &&
                    s.TrainingDate.Date == targetDate &&
                    s.Status != "Cancelled" &&
                    start < s.EndTime && end > s.StartTime);

                if (ptScheduleConflict)
                {
                    message = $"HLV {trainerName} đã có lịch dạy khác trong khung giờ {start:hh\\:mm} - {end:hh\\:mm} ngày {targetDate:dd/MM/yyyy}. Vui lòng chọn giờ hoặc HLV khác.";
                    return false;
                }

                var ptClasses = db.Classes
                    .Where(c => c.PTID == ptId && c.Status && start < c.EndTime && end > c.StartTime)
                    .ToList();
                if (ptClasses.Any(c => IsDayInClassSchedule(targetDate.DayOfWeek, c.DayOfWeek)))
                {
                    message = $"HLV {trainerName} có lịch đứng lớp tập nhóm vào khung giờ {start:hh\\:mm} - {end:hh\\:mm} ngày {targetDate:dd/MM/yyyy}. Vui lòng chọn khung giờ khác.";
                    return false;
                }

                // 5. Chỉ lọc phòng thuộc đúng branchId và đang hoạt động (KHÔNG fallback sang chi nhánh khác)
                var room = db.Rooms
                    .Where(r => r.BranchID == branchId && r.Status)
                    .OrderBy(r => r.RoomID)
                    .FirstOrDefault();

                if (room == null)
                {
                    message = "Chi nhánh đã chọn hiện không có phòng tập nào đang hoạt động. Vui lòng chọn chi nhánh khác.";
                    return false;
                }

                var schedule = new Schedule
                {
                    MemberID = CurrentMemberId,
                    PTID = ptId,
                    RoomID = room.RoomID,
                    TrainingDate = targetDate,
                    StartTime = start,
                    EndTime = end,
                    TrainingType = type,
                    Status = "Pending",
                    Note = note,
                    BranchID = branchId
                };
                db.Schedules.Add(schedule);
                db.SaveChanges();
                // Thông báo cho PT khi hội viên đặt lịch mới
                var ptAccId = db.PTs.Where(p => p.PTID == ptId).Select(p => p.AccountID).FirstOrDefault();
                if (ptAccId > 0)
                {
                    string memberName = GetCurrentMember()?.FullName ?? "Hội viên";
                    QuanLyGym.BLL.Services.NotificationService.Instance.CreateNotification(
                        ptAccId,
                        "Yêu Cầu Đặt Lịch PT Mới",
                        $"{memberName} đã đặt lịch tập vào {date:dd/MM/yyyy} ({start:hh\\:mm} - {end:hh\\:mm}). Vui lòng kiểm tra và xác nhận.",
                        "Reminder",
                        "PT",
                        branchId);
                }

                message = "Gửi yêu cầu đặt lịch hẹn thành công!";
                return true;
            }
            catch (Exception ex)
            {
                message = "Không thể lưu lịch tập vào cơ sở dữ liệu: " + ex.Message;
                return false;
            }
        }

        private static bool IsDayInClassSchedule(DayOfWeek day, string? dayOfWeekText)
        {
            if (string.IsNullOrWhiteSpace(dayOfWeekText)) return false;
            string normalized = dayOfWeekText.ToLowerInvariant();
            return day switch
            {
                DayOfWeek.Monday => normalized.Contains("2"),
                DayOfWeek.Tuesday => normalized.Contains("3"),
                DayOfWeek.Wednesday => normalized.Contains("4"),
                DayOfWeek.Thursday => normalized.Contains("5"),
                DayOfWeek.Friday => normalized.Contains("6"),
                DayOfWeek.Saturday => normalized.Contains("7"),
                DayOfWeek.Sunday => normalized.Contains("cn") || normalized.Contains("chủ nhật") || normalized.Contains("chu nhat"),
                _ => false
            };
        }

        public bool CancelSchedule(int scheduleId, out string message)
        {
            try
            {
                if (CurrentMemberId <= 0)
                {
                    message = "Không tìm thấy hồ sơ hội viên đang đăng nhập.";
                    return false;
                }

                using var db = new AppDbContext();
                var sched = db.Schedules.FirstOrDefault(s => s.ScheduleID == scheduleId && s.MemberID == CurrentMemberId);
                if (sched == null)
                {
                    message = "Không tìm thấy lịch tập cần hủy.";
                    return false;
                }
                if (sched.Status == "Cancelled")
                {
                    message = "Lịch tập này đã được hủy trước đó.";
                    return false;
                }
                if (sched.Status == "Completed")
                {
                    message = "Không thể hủy buổi tập đã hoàn thành.";
                    return false;
                }
                if (sched.TrainingDate.Date < DateTime.Today ||
                    (sched.TrainingDate.Date == DateTime.Today && sched.StartTime <= DateTime.Now.TimeOfDay))
                {
                    message = "Không thể hủy buổi tập đã diễn ra trong quá khứ.";
                    return false;
                }

                sched.Status = "Cancelled";
                db.SaveChanges();

                var ptAccId = db.PTs.Where(p => p.PTID == sched.PTID).Select(p => p.AccountID).FirstOrDefault();
                if (ptAccId > 0)
                {
                    string memberName = GetCurrentMember()?.FullName ?? "Hội viên";
                    QuanLyGym.BLL.Services.NotificationService.Instance.CreateNotification(
                        ptAccId,
                        "Hội Viên Đã Hủy Lịch Tập",
                        $"{memberName} đã hủy lịch tập ngày {sched.TrainingDate:dd/MM/yyyy} ({sched.StartTime:hh\\:mm} - {sched.EndTime:hh\\:mm}).",
                        "Reminder",
                        "PT",
                        GetCurrentMember()?.BranchID);
                }

                message = "Đã hủy lịch tập thành công!";
                return true;
            }
            catch (Exception ex)
            {
                message = "Lỗi khi hủy lịch: " + ex.Message;
                return false;
            }
        }

        public bool SaveProgress(decimal weight, decimal height, decimal bodyFat, decimal muscle, decimal chest, decimal waist, decimal hip, decimal arm, decimal thigh, string note, int ptId = 1)
        {
            if (CurrentMemberId <= 0) return false;
            try
            {
                using var db = new AppDbContext();
                decimal bmi = height > 0 ? Math.Round(weight / ((height / 100) * (height / 100)), 1) : 0;
                var progress = new Progress
                {
                    MemberID = CurrentMemberId,
                    PTID = ptId > 0 ? ptId : 1,
                    RecordDate = DateTime.Now,
                    Height = height,
                    Weight = weight,
                    BodyFat = bodyFat,
                    MuscleMass = muscle,
                    BMI = bmi,
                    Chest = chest,
                    Waist = waist,
                    Hip = hip,
                    Arm = arm,
                    Thigh = thigh,
                    Note = note
                };
                db.Progresses.Add(progress);
                db.SaveChanges();
                return true;
            }
            catch
            {
                return false;
            }
        }

        public bool UpdateProfile(string fullName, string gender, DateTime dob, string phone, string email, string address)
        {
            try
            {
                using var db = new AppDbContext();
                var member = db.Members.Find(CurrentMemberId);
                if (member != null)
                {
                    member.FullName = fullName;
                    member.Gender = gender;
                    member.DateOfBirth = dob;
                    member.Phone = phone;
                    member.Email = email;
                    member.Address = address;
                    db.SaveChanges();
                    return true;
                }
                return false;
            }
            catch
            {
                return false;
            }
        }

        public bool UpdateAvatar(string sourceFilePath, out string savedPath, out string message)
        {
            savedPath = string.Empty;
            try
            {
                if (CurrentMemberId <= 0)
                {
                    message = "Không tìm thấy hồ sơ hội viên đang đăng nhập.";
                    return false;
                }
                if (string.IsNullOrWhiteSpace(sourceFilePath) || !File.Exists(sourceFilePath))
                {
                    message = "Tệp ảnh không tồn tại.";
                    return false;
                }

                var fileInfo = new FileInfo(sourceFilePath);
                if (fileInfo.Length > 5 * 1024 * 1024)
                {
                    message = "Kích thước ảnh tối đa là 5 MB. Vui lòng chọn ảnh nhỏ hơn.";
                    return false;
                }

                string ext = Path.GetExtension(sourceFilePath).ToLowerInvariant();
                if (ext != ".jpg" && ext != ".jpeg" && ext != ".png" && ext != ".bmp")
                {
                    message = "Định dạng ảnh không hợp lệ. Vui lòng chọn tệp JPG, PNG hoặc BMP.";
                    return false;
                }

                // Kiểm tra tệp ảnh hợp lệ thực sự
                using (var fs = new FileStream(sourceFilePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                using (var img = Image.FromStream(fs))
                {
                    if (img.Width <= 0 || img.Height <= 0)
                    {
                        message = "Tệp ảnh không hợp lệ.";
                        return false;
                    }
                }

                string avatarDir = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "QuanLyGym", "Avatars");
                Directory.CreateDirectory(avatarDir);

                string destFileName = $"member_{CurrentMemberId}_{DateTime.Now:yyyyMMddHHmmss}{ext}";
                string destPath = Path.Combine(avatarDir, destFileName);
                File.Copy(sourceFilePath, destPath, overwrite: true);

                using var db = new AppDbContext();
                var member = db.Members.Find(CurrentMemberId);
                if (member == null)
                {
                    message = "Không tìm thấy hồ sơ hội viên trong cơ sở dữ liệu.";
                    return false;
                }

                member.Avatar = destPath;
                db.SaveChanges();

                savedPath = destPath;
                message = "Đã cập nhật ảnh đại diện thành công!";
                return true;
            }
            catch (Exception ex)
            {
                message = "Không thể lưu ảnh đại diện: " + ex.Message;
                return false;
            }
        }

        public string? GetCurrentAvatarPath()
        {
            var member = GetCurrentMember();
            if (member == null || string.IsNullOrWhiteSpace(member.Avatar))
                return null;
            return File.Exists(member.Avatar) ? member.Avatar : null;
        }

        public bool ChangePassword(string oldPass, string newPass, out string message)
        {
            try
            {
                if (CurrentMemberId <= 0)
                {
                    message = "Không tìm thấy tài khoản người dùng đang đăng nhập.";
                    return false;
                }
                if (string.IsNullOrEmpty(oldPass))
                {
                    message = "Vui lòng nhập mật khẩu hiện tại.";
                    return false;
                }
                if (string.IsNullOrWhiteSpace(newPass) || newPass.Length < 6)
                {
                    message = "Mật khẩu mới phải có ít nhất 6 ký tự!";
                    return false;
                }

                using var db = new AppDbContext();
                var member = db.Members.Include(m => m.Account).FirstOrDefault(m => m.MemberID == CurrentMemberId);
                if (member?.Account == null)
                {
                    message = "Không tìm thấy tài khoản người dùng.";
                    return false;
                }

                string stored = member.Account.PasswordHash ?? string.Empty;
                bool isOldValid = PasswordHasher.IsHashed(stored)
                    ? PasswordHasher.Verify(oldPass, stored)
                    : string.Equals(stored, oldPass, StringComparison.Ordinal);

                if (!isOldValid)
                {
                    message = "Mật khẩu hiện tại không đúng!";
                    return false;
                }
                if (string.Equals(oldPass, newPass, StringComparison.Ordinal))
                {
                    message = "Mật khẩu mới không được trùng với mật khẩu hiện tại!";
                    return false;
                }

                member.Account.PasswordHash = PasswordHasher.Hash(newPass);
                db.SaveChanges();
                message = "Đổi mật khẩu thành công!";
                return true;
            }
            catch (Exception ex)
            {
                message = "Lỗi khi đổi mật khẩu: " + ex.Message;
                return false;
            }
        }

        /// <summary>
        /// Truy vấn danh sách toàn bộ Chi nhánh đang hoạt động trong hệ thống.
        /// </summary>
        public List<Branch> GetAllBranches()
        {
            try
            {
                using var db = new AppDbContext();
                return db.Branches
                    .Where(b => b.Status)
                    .OrderBy(b => b.BranchID)
                    .ToList();
            }
            catch
            {
                return new List<Branch>();
            }
        }

        /// <summary>
        /// Truy vấn danh sách toàn bộ Huấn luyện viên (PT) đang hoạt động trong hệ thống.
        /// </summary>
        public List<PT> GetAllPTs()
        {
            try
            {
                using var db = new AppDbContext();
                var active = db.PTs.AsNoTracking().Where(p => p.Status)
                    .OrderBy(p => p.BranchID).ThenBy(p => p.FullName);
                try
                {
                    return active.Include(p => p.Branch).ToList();
                }
                catch (Microsoft.Data.SqlClient.SqlException ex) when (ex.Number == 207 &&
                    (ex.Message.Contains("AvatarPath", StringComparison.OrdinalIgnoreCase) ||
                     ex.Message.Contains("Bio", StringComparison.OrdinalIgnoreCase)))
                {
                    return active.Select(p => new PT
                    {
                        PTID = p.PTID, AccountID = p.AccountID, FullName = p.FullName, Gender = p.Gender,
                        DateOfBirth = p.DateOfBirth, Phone = p.Phone, Email = p.Email,
                        Specialization = p.Specialization, Experience = p.Experience, Status = p.Status,
                        BranchID = p.BranchID, Branch = p.Branch
                    }).ToList();
                }
            }
            catch
            {
            }

            return GetDefaultPTs();
        }

        private List<PT> GetDefaultPTs()
        {
            return new List<PT>
            {
                new PT { PTID = 1, FullName = "Nguyễn Văn Nam", Gender = "Nam", DateOfBirth = new DateTime(1995, 5, 20), Phone = "0988.888.888", Email = "nam.nguyen@quanlygym.vn", Specialization = "Tăng cơ Hypertrophy & Dinh dưỡng", Experience = 6, Status = true, Branch = new Branch { BranchID = 1, BranchName = "Chi nhánh Cầu Giấy" } },
                new PT { PTID = 2, FullName = "Trần Thị Bích", Gender = "Nữ", DateOfBirth = new DateTime(1997, 8, 14), Phone = "0943.210.987", Email = "bich.tran@quanlygym.vn", Specialization = "Giảm mỡ Siết cơ & Pilates/Yoga", Experience = 5, Status = true, Branch = new Branch { BranchID = 1, BranchName = "Chi nhánh Cầu Giấy" } },
                new PT { PTID = 3, FullName = "Nguyễn Đức Minh", Gender = "Nam", DateOfBirth = new DateTime(1994, 3, 25), Phone = "0987.543.210", Email = "minh.duc@quanlygym.vn", Specialization = "Powerlifting & Thể hình chuyên nghiệp", Experience = 7, Status = true, Branch = new Branch { BranchID = 2, BranchName = "Chi nhánh Đống Đa" } },
                new PT { PTID = 4, FullName = "Phan Thị Thảo", Gender = "Nữ", DateOfBirth = new DateTime(1998, 11, 12), Phone = "0921.098.765", Email = "thao.phan@quanlygym.vn", Specialization = "Cardio HIIT & Định hình vóc dáng", Experience = 4, Status = true, Branch = new Branch { BranchID = 2, BranchName = "Chi nhánh Đống Đa" } },
                new PT { PTID = 5, FullName = "Vũ Hoàng Long", Gender = "Nam", DateOfBirth = new DateTime(1996, 9, 8), Phone = "0909.876.543", Email = "long.vu@quanlygym.vn", Specialization = "Phục hồi chức năng & Vận động", Experience = 5, Status = true, Branch = new Branch { BranchID = 3, BranchName = "Chi nhánh Quận 7" } }
            };
        }

        private static bool _benefitsChecked = false;

        /// <summary>
        /// Đảm bảo cột Benefits trong database luôn có đầy đủ các quyền lợi phong phú và quyền lợi chung.
        /// </summary>
        public void EnsurePackageBenefitsUpdated()
        {
            if (_benefitsChecked) return;
            try
            {
                using var db = new AppDbContext();
                bool modified = false;

                var p1 = db.Packages.Find(1);
                if (p1 != null && (!p1.Benefits.Contains("không giới hạn khung giờ toàn hệ thống") || !p1.Benefits.Contains("InBody")))
                {
                    p1.Benefits = "Tập luyện không giới hạn khung giờ toàn hệ thống, Sử dụng đầy đủ hệ thống máy tạ & Cardio, Đo & phân tích chỉ số InBody định kỳ, Trang bị Smart Locker tủ đồ cá nhân, Miễn phí phòng tắm nóng lạnh & tiện ích, Quẹt thẻ thông minh vào cửa tự động";
                    modified = true;
                }

                var p2 = db.Packages.Find(2);
                if (p2 != null)
                {
                    if (p2.IsPTPackage && p2.TotalPTSessions > 0)
                    {
                        string expected = $"{p2.TotalPTSessions} buổi tập 1-1 với Huấn luyện viên, Thiết lập lộ trình cá nhân hóa, Kiểm tra chỉ số InBody hàng tháng, Luyện tập tự do toàn hệ thống Titan Fitness, Miễn phí tủ đồ Smart Locker & nước uống";
                        if (p2.Benefits != expected) { p2.Benefits = expected; modified = true; }
                    }
                    else
                    {
                        string expected = "Tập luyện không giới hạn khung giờ trong 3 tháng toàn hệ thống, Sử dụng đầy đủ hệ thống máy tạ & Cardio cao cấp, Kiểm tra chỉ số InBody hàng tháng, Trang bị Smart Locker cá nhân & phòng tắm nóng lạnh, Miễn phí nước uống & khăn tập tại quầy";
                        string expectedDesc = "Gói tập tự do tiêu chuẩn 3 tháng tiết kiệm chi phí, phù hợp hội viên duy trì thói quen luyện tập đều đặn.";
                        if (p2.Benefits != expected || p2.Description.Contains("cùng HLV"))
                        {
                            p2.Benefits = expected;
                            p2.Description = expectedDesc;
                            modified = true;
                        }
                    }
                }

                var p3 = db.Packages.Find(3);
                if (p3 != null)
                {
                    int sessions = p3.TotalPTSessions > 0 ? p3.TotalPTSessions : 24;
                    string expected = $"{sessions} buổi tập 1-1 với Huấn luyện viên, Tư vấn dinh dưỡng chuyên sâu, Đo InBody định kỳ & theo sát vóc dáng, Sử dụng phòng xông hơi Sauna & Smart Locker riêng, Luyện tập tự do toàn hệ thống Titan Fitness, Miễn phí nước uống mỗi buổi tập";
                    if (p3.Benefits != expected) { p3.Benefits = expected; modified = true; }
                }

                var p4 = db.Packages.Find(4);
                if (p4 != null)
                {
                    int sessions = p4.TotalPTSessions > 0 ? p4.TotalPTSessions : 48;
                    string expected = $"{sessions} buổi tập 1-1 cùng Huấn luyện viên cao cấp, Bác sĩ dinh dưỡng & HLV theo sát 24/7, Full dịch vụ Sauna VIP & VIP Locker riêng biệt, Miễn phí khăn tập & nước uống mỗi buổi, Luyện tập tự do toàn hệ thống Titan Fitness, Cam kết cải thiện thể hình bằng văn bản";
                    if (p4.Benefits != expected) { p4.Benefits = expected; modified = true; }
                }

                if (modified)
                {
                    db.SaveChanges();
                }
                _benefitsChecked = true;
            }
            catch
            {
                // Bỏ qua nếu lỗi kết nối
            }
        }

        /// <summary>
        /// Truy vấn động danh sách các gói tập có HLV cá nhân (PT) đang hoạt động từ CSDL.
        /// </summary>
        public List<Package> GetPTPackages()
        {
            try
            {
                EnsurePackageBenefitsUpdated();
                using var db = new AppDbContext();
                var list = db.Packages
                    .Where(p => p.IsPTPackage && p.Status)
                    .OrderBy(p => p.Price)
                    .ToList();

                if (list != null && list.Count > 0)
                    return list;
            }
            catch
            {
            }

            return GetDefaultPTPackages();
        }

        /// <summary>
        /// Truy vấn động toàn bộ các gói tập đang mở (bao gồm cả Classic và gói PT).
        /// </summary>
        public List<Package> GetAllPackages()
        {
            try
            {
                EnsurePackageBenefitsUpdated();
                using var db = new AppDbContext();
                var list = db.Packages
                    .Where(p => p.Status)
                    .OrderBy(p => p.Price)
                    .ToList();

                if (list != null && list.Count > 0)
                    return list;
            }
            catch
            {
            }

            return GetDefaultAllPackages();
        }

        private List<Package> GetDefaultPTPackages()
        {
            return new List<Package>
            {
                new Package
                {
                    PackageID = 2,
                    PackageName = "Silver",
                    Duration = 90,
                    Price = 2800000,
                    TotalPTSessions = 12,
                    IsPTPackage = true,
                    Benefits = "12 buổi tập 1-1 với Huấn luyện viên, Thiết lập lộ trình cá nhân hóa, Kiểm tra chỉ số InBody hàng tháng, Luyện tập tự do toàn hệ thống Titan Fitness, Miễn phí tủ đồ Smart Locker & nước uống",
                    Description = "Gói rèn luyện chuyên sâu 3 tháng cùng HLV, phù hợp người mới bắt đầu cần định hướng.",
                    Status = true
                },
                new Package
                {
                    PackageID = 3,
                    PackageName = "Gold",
                    Duration = 90,
                    Price = 5800000,
                    TotalPTSessions = 24,
                    IsPTPackage = true,
                    Benefits = "24 buổi tập 1-1 với Huấn luyện viên, Tư vấn dinh dưỡng chuyên sâu, Đo InBody định kỳ & theo sát vóc dáng, Sử dụng phòng xông hơi Sauna & Smart Locker riêng, Luyện tập tự do toàn hệ thống Titan Fitness, Miễn phí nước uống mỗi buổi tập",
                    Description = "Gói nâng cao toàn diện giúp cải thiện thể hình nhanh chóng và thư giãn sau giờ tập.",
                    Status = true
                },
                new Package
                {
                    PackageID = 4,
                    PackageName = "VIP Diamond",
                    Duration = 90,
                    Price = 12500000,
                    TotalPTSessions = 36,
                    IsPTPackage = true,
                    Benefits = "36 buổi tập 1-1 cùng Huấn luyện viên cao cấp, Bác sĩ dinh dưỡng & HLV theo sát 24/7, Full dịch vụ Sauna VIP & VIP Locker riêng biệt, Miễn phí khăn tập & nước uống mỗi buổi, Luyện tập tự do toàn hệ thống Titan Fitness, Cam kết cải thiện thể hình bằng văn bản",
                    Description = "Gói tập thượng lưu cao cấp nhất, cam kết kết quả và trải nghiệm dịch vụ chuẩn 5 sao.",
                    Status = true
                }
            };
        }

        private List<Package> GetDefaultAllPackages()
        {
            var list = new List<Package>
            {
                new Package
                {
                    PackageID = 1,
                    PackageName = "Classic",
                    Duration = 30,
                    Price = 500000,
                    TotalPTSessions = 0,
                    IsPTPackage = false,
                    Benefits = "Tập luyện không giới hạn khung giờ toàn hệ thống, Sử dụng đầy đủ hệ thống máy tạ & Cardio, Đo & phân tích chỉ số InBody định kỳ, Trang bị Smart Locker tủ đồ cá nhân, Miễn phí phòng tắm nóng lạnh & tiện ích, Quẹt thẻ thông minh vào cửa tự động",
                    Description = "Gói tập tự do tiêu chuẩn dành cho hội viên muốn duy trì rèn luyện hàng ngày.",
                    Status = true
                }
            };
            list.AddRange(GetDefaultPTPackages());
            return list;
        }

        /// <summary>
        /// Tạo yêu cầu nâng cấp gói tập trên CSDL (ghi nhận vào bảng Memberships với trạng thái Pending).
        /// </summary>
        public bool RequestUpgradePackage(int packageId, out string message)
        {
            try
            {
                if (CurrentMemberId <= 0)
                {
                    message = "Không tìm thấy hồ sơ hội viên đang đăng nhập.";
                    return false;
                }

                using var db = new AppDbContext();
                var pkg = db.Packages.Find(packageId);
                if (pkg == null)
                {
                    message = "Gói tập không tồn tại trong hệ thống.";
                    return false;
                }

                var member = db.Members.Find(CurrentMemberId);
                if (member == null)
                {
                    message = "Không tìm thấy hồ sơ hội viên trong cơ sở dữ liệu.";
                    return false;
                }
                int branchId = member.BranchID ?? 1;

                var newMembership = new Membership
                {
                    MemberID = CurrentMemberId,
                    PackageID = packageId,
                    PriceAtPurchase = pkg.Price,
                    Price = pkg.Price,
                    RegisterDate = DateTime.Now,
                    StartDate = DateTime.Now,
                    EndDate = DateTime.Now.AddDays(pkg.Duration > 0 ? pkg.Duration : 90),
                    UsedPTSessions = 0,
                    Status = "Pending",
                    BranchID = branchId,
                    CreatedAt = DateTime.Now
                };

                db.Memberships.Add(newMembership);
                db.SaveChanges();

                int accId = GetCurrentAccountId();
                if (accId > 0)
                {
                    QuanLyGym.BLL.Services.NotificationService.Instance.CreateNotification(
                        accId,
                        "Gửi Yêu Cầu Gia Hạn / Nâng Cấp Gói Tập",
                        $"Yêu cầu gói {pkg.PackageName} ({pkg.Price:N0} đ) đã được ghi nhận thành công.",
                        "System",
                        "Member",
                        branchId);
                }

                message = $"Yêu cầu nâng cấp lên gói {pkg.PackageName} ({pkg.Price:N0} đ) đã được ghi nhận thành công trên hệ thống!\n\nLễ tân và Huấn luyện viên trưởng sẽ liên hệ với bạn trong vòng 15 phút.";
                return true;
            }
            catch (Exception ex)
            {
                message = "Đã xảy ra lỗi khi gửi yêu cầu nâng cấp: " + ex.Message;
                return false;
            }
        }

        // =========================================================================
        // ĐĂNG KÝ LỚP TẬP NHÓM (GROUP CLASSES)
        // =========================================================================

        public List<GroupClassViewItem> GetGroupClasses(int? branchId = null)
        {
            try
            {
                using var db = new AppDbContext();
                var query = db.Classes
                    .Include(c => c.Branch)
                    .Include(c => c.Room)
                    .Where(c => c.Status);

                if (branchId.HasValue && branchId.Value > 0)
                {
                    query = query.Where(c => c.BranchID == branchId.Value);
                }

                var classes = query
                    .OrderBy(c => c.BranchID)
                    .ThenBy(c => c.StartTime)
                    .ThenBy(c => c.ClassName)
                    .Select(c => new { Class = c, TrainerName = c.PT == null ? null : c.PT.FullName })
                    .ToList();

                var classIds = classes.Select(c => c.Class.ClassID).ToList();
                var activeEnrollments = db.ClassEnrollments
                    .Where(e => classIds.Contains(e.ClassID) && e.AttendanceStatus != "Cancelled")
                    .ToList();

                var result = new List<GroupClassViewItem>(classes.Count);
                foreach (var row in classes)
                {
                    var c = row.Class;
                    var classEnrolls = activeEnrollments.Where(e => e.ClassID == c.ClassID).ToList();
                    int enrolledDistinctMembers = classEnrolls.Select(e => e.MemberID).Distinct().Count();
                    var myEnroll = classEnrolls
                        .Where(e => e.MemberID == CurrentMemberId)
                        .OrderByDescending(e => e.EnrollmentDate)
                        .FirstOrDefault();

                    result.Add(new GroupClassViewItem
                    {
                        ClassID = c.ClassID,
                        ClassName = c.ClassName,
                        ClassType = c.ClassType,
                        BranchID = c.BranchID,
                        BranchName = c.Branch?.BranchName ?? "Chi nhánh",
                        RoomName = c.Room?.RoomName ?? "Phòng tập",
                        PTName = row.TrainerName ?? "Chưa phân công",
                        DayOfWeek = c.DayOfWeek,
                        StartTime = c.StartTime,
                        EndTime = c.EndTime,
                        MaxCapacity = c.MaxCapacity,
                        EnrolledCount = enrolledDistinctMembers,
                        Description = c.Description,
                        IsEnrolledByMe = myEnroll != null,
                        MyActiveEnrollmentID = myEnroll?.EnrollmentID
                    });
                }

                return result;
            }
            catch
            {
                return new List<GroupClassViewItem>();
            }
        }

        public List<ClassEnrollment> GetMyClassEnrollments()
        {
            try
            {
                using var db = new AppDbContext();
                return db.ClassEnrollments
                    .Include(e => e.Class!)
                        .ThenInclude(c => c.Branch)
                    .Include(e => e.Class!)
                        .ThenInclude(c => c.Room)
                    .Where(e => e.MemberID == CurrentMemberId)
                    .OrderByDescending(e => e.EnrollmentDate)
                    .ThenByDescending(e => e.EnrollmentID)
                    .ToList();
            }
            catch
            {
                return new List<ClassEnrollment>();
            }
        }

        public bool EnrollGroupClass(int classId, string note, out string message)
        {
            try
            {
                if (CurrentMemberId <= 0)
                {
                    message = "Không tìm thấy hồ sơ hội viên đang đăng nhập.";
                    return false;
                }

                using var db = new AppDbContext();

                // Kiểm tra gói tập Active còn hạn
                var activeMemberships = db.Memberships
                    .Where(m => m.MemberID == CurrentMemberId && m.Status == "Đang hoạt động")
                    .OrderByDescending(m => m.EndDate)
                    .ToList();

                if (activeMemberships.Count == 0)
                {
                    message = "Bạn cần có gói tập đang hoạt động (Active) để đăng ký lớp tập nhóm.";
                    return false;
                }
                if (!activeMemberships.Any(m => m.EndDate.Date >= DateTime.Today))
                {
                    var latestExpired = activeMemberships.First();
                    message = $"Gói tập của bạn đã hết hạn từ ngày {latestExpired.EndDate:dd/MM/yyyy}. Vui lòng gia hạn trước khi đăng ký lớp tập nhóm.";
                    return false;
                }

                var cls = db.Classes
                    .Include(c => c.Branch)
                    .FirstOrDefault(c => c.ClassID == classId && c.Status);

                if (cls == null)
                {
                    message = "Lớp tập nhóm không tồn tại hoặc đã ngừng mở.";
                    return false;
                }

                bool alreadyRegistered = db.ClassEnrollments.Any(e =>
                    e.ClassID == classId &&
                    e.MemberID == CurrentMemberId &&
                    e.AttendanceStatus != "Cancelled");

                if (alreadyRegistered)
                {
                    message = $"Bạn đã đăng ký tham gia \"{cls.ClassName}\" trước đó rồi.";
                    return false;
                }

                int currentMembers = db.ClassEnrollments
                    .Where(e => e.ClassID == classId && e.AttendanceStatus != "Cancelled")
                    .Select(e => e.MemberID)
                    .Distinct()
                    .Count();

                if (currentMembers >= cls.MaxCapacity)
                {
                    message = $"Lớp \"{cls.ClassName}\" đã đủ sĩ số tối đa ({cls.MaxCapacity} học viên).";
                    return false;
                }

                string cleanNote = string.IsNullOrWhiteSpace(note)
                    ? "Hội viên đăng ký tham gia lớp tập nhóm"
                    : note.Trim();
                if (cleanNote.Length > 255) cleanNote = cleanNote.Substring(0, 255);

                db.ClassEnrollments.Add(new ClassEnrollment
                {
                    ClassID = classId,
                    MemberID = CurrentMemberId,
                    EnrollmentDate = DateTime.Now,
                    AttendanceStatus = "Registered",
                    Note = cleanNote
                });
                db.SaveChanges();

                message = $"Đăng ký thành công lớp \"{cls.ClassName}\" ({cls.DayOfWeek}, {cls.StartTime:hh\\:mm} - {cls.EndTime:hh\\:mm}) tại {cls.Branch?.BranchName}!";
                return true;
            }
            catch (Exception ex)
            {
                message = "Không thể đăng ký lớp tập nhóm: " + ex.Message;
                return false;
            }
        }

        public bool CancelClassEnrollment(int enrollmentId, out string message)
        {
            try
            {
                using var db = new AppDbContext();
                var enroll = db.ClassEnrollments
                    .Include(e => e.Class)
                    .FirstOrDefault(e => e.EnrollmentID == enrollmentId && e.MemberID == CurrentMemberId);

                if (enroll == null)
                {
                    message = "Không tìm thấy lượt đăng ký lớp tập này.";
                    return false;
                }

                if (enroll.AttendanceStatus == "Cancelled")
                {
                    message = "Lượt đăng ký này đã được hủy trước đó.";
                    return false;
                }
                if (enroll.AttendanceStatus != "Registered")
                {
                    message = "Chỉ có thể hủy các lớp đang ở trạng thái Đã đăng ký (chưa điểm danh).";
                    return false;
                }

                enroll.AttendanceStatus = "Cancelled";
                if (string.IsNullOrWhiteSpace(enroll.Note) || !enroll.Note.Contains("hủy", StringComparison.OrdinalIgnoreCase))
                {
                    enroll.Note = "Hội viên đã hủy đăng ký lớp tập nhóm";
                }
                db.SaveChanges();

                message = $"Đã hủy đăng ký lớp \"{enroll.Class?.ClassName}\" thành công.";
                return true;
            }
            catch (Exception ex)
            {
                message = "Không thể hủy đăng ký: " + ex.Message;
                return false;
            }
        }

        // =========================================================================
        // THÔNG BÁO (NOTIFICATIONS)
        // =========================================================================

        public List<QuanLyGym.BLL.Services.NotificationViewItem> GetMyNotifications()
        {
            int accountId = GetCurrentAccountId();
            if (accountId <= 0) return new List<QuanLyGym.BLL.Services.NotificationViewItem>();
            int? branchId = GetCurrentMember()?.BranchID;
            QuanLyGym.BLL.Services.NotificationService.Instance.EnsureMemberDailyReminders(CurrentMemberId, accountId, branchId);
            return QuanLyGym.BLL.Services.NotificationService.Instance.GetNotifications(accountId, "Member", branchId);
        }

        public int GetUnreadNotificationCount()
        {
            int accountId = GetCurrentAccountId();
            if (accountId <= 0) return 0;
            int? branchId = GetCurrentMember()?.BranchID;
            QuanLyGym.BLL.Services.NotificationService.Instance.EnsureMemberDailyReminders(CurrentMemberId, accountId, branchId);
            return QuanLyGym.BLL.Services.NotificationService.Instance.GetUnreadCount(accountId, "Member", branchId);
        }

        public bool MarkNotificationAsRead(int notificationId)
        {
            int accountId = GetCurrentAccountId();
            if (accountId <= 0) return false;
            return QuanLyGym.BLL.Services.NotificationService.Instance.MarkAsRead(notificationId, accountId, "Member", GetCurrentMember()?.BranchID);
        }

        public int MarkAllNotificationsAsRead()
        {
            int accountId = GetCurrentAccountId();
            if (accountId <= 0) return 0;
            return QuanLyGym.BLL.Services.NotificationService.Instance.MarkAllAsRead(accountId, "Member", GetCurrentMember()?.BranchID);
        }

        public int DeleteReadNotifications()
        {
            int accountId = GetCurrentAccountId();
            if (accountId <= 0) return 0;
            return QuanLyGym.BLL.Services.NotificationService.Instance.DeleteReadNotifications(accountId);
        }

        // =========================================================================
        // BÁO HỎNG THIẾT BỊ & PHẢN ÁNH DỊCH VỤ (INCIDENTS)
        // =========================================================================

        public int GetCurrentAccountId()
        {
            if (CurrentMemberId > 0)
            {
                try
                {
                    using var db = new AppDbContext();
                    var member = db.Members.FirstOrDefault(m => m.MemberID == CurrentMemberId);
                    if (member != null && member.AccountID > 0)
                        return member.AccountID;
                }
                catch { }
            }

            return QuanLyGym.UI.Helpers.UserSession.AccountID > 0 ? QuanLyGym.UI.Helpers.UserSession.AccountID : 0;
        }

        public List<Room> GetRoomsByBranch(int? branchId = null)
        {
            try
            {
                using var db = new AppDbContext();
                var query = db.Rooms.Include(r => r.Branch).Where(r => r.Status);
                if (branchId.HasValue && branchId.Value > 0)
                {
                    query = query.Where(r => r.BranchID == branchId.Value);
                }
                return query.OrderBy(r => r.BranchID).ThenBy(r => r.RoomName).ToList();
            }
            catch
            {
                return new List<Room>();
            }
        }

        public List<Equipment> GetEquipmentsByFilter(int? branchId = null, int? roomId = null)
        {
            try
            {
                using var db = new AppDbContext();
                var query = db.Equipments
                    .Include(e => e.Room!)
                        .ThenInclude(r => r.Branch)
                    .AsQueryable();

                if (roomId.HasValue && roomId.Value > 0)
                {
                    query = query.Where(e => e.RoomID == roomId.Value);
                }
                else if (branchId.HasValue && branchId.Value > 0)
                {
                    query = query.Where(e => e.Room != null && e.Room.BranchID == branchId.Value);
                }

                return query.OrderBy(e => e.EquipmentCode).ThenBy(e => e.EquipmentName).ToList();
            }
            catch
            {
                return new List<Equipment>();
            }
        }

        public List<Incident> GetMyIncidents(string? categoryFilter = null)
        {
            try
            {
                int accountId = GetCurrentAccountId();
                using var db = new AppDbContext();
                var query = db.Incidents
                    .Include(i => i.Equipment!)
                        .ThenInclude(e => e.Room!)
                            .ThenInclude(r => r.Branch)
                    .Include(i => i.Branch)
                    .Where(i => i.ReportedBy == accountId);

                if (!string.IsNullOrWhiteSpace(categoryFilter) && categoryFilter != "All")
                {
                    query = query.Where(i => i.Category == categoryFilter);
                }

                return query
                    .OrderByDescending(i => i.ReportDate)
                    .ThenByDescending(i => i.IncidentID)
                    .ToList();
            }
            catch
            {
                return new List<Incident>();
            }
        }

        public bool SubmitEquipmentIncident(int branchId, int equipmentId, string description, out string message)
        {
            try
            {
                int accountId = GetCurrentAccountId();
                if (CurrentMemberId <= 0 || accountId <= 0)
                {
                    message = "Không tìm thấy tài khoản hội viên đang đăng nhập.";
                    return false;
                }

                string cleanDesc = (description ?? string.Empty).Trim();
                if (string.IsNullOrWhiteSpace(cleanDesc))
                {
                    message = "Vui lòng nhập mô tả tình trạng hỏng hóc của thiết bị.";
                    return false;
                }
                if (cleanDesc.Length > 500) cleanDesc = cleanDesc.Substring(0, 500);

                using var db = new AppDbContext();
                var eq = db.Equipments.Include(e => e.Room).FirstOrDefault(e => e.EquipmentID == equipmentId);
                if (eq == null)
                {
                    message = "Thiết bị đã chọn không tồn tại trong hệ thống.";
                    return false;
                }

                int resolvedBranchId = branchId > 0 ? branchId : (eq.Room?.BranchID ?? 1);

                db.Incidents.Add(new Incident
                {
                    EquipmentID = equipmentId,
                    Category = "Equipment",
                    ServiceTopic = null,
                    BranchID = resolvedBranchId,
                    Rating = null,
                    ReportedBy = accountId,
                    ReportDate = DateTime.Now,
                    Description = cleanDesc,
                    Status = "New",
                    ResolvedDate = null,
                    Note = string.Empty
                });
                db.SaveChanges();

                string memberName = GetCurrentMember()?.FullName ?? "Hội viên";
                QuanLyGym.BLL.Services.NotificationService.Instance.NotifyAdmins(
                    $"Báo hỏng thiết bị mới: {eq.EquipmentName}",
                    $"{memberName} vừa báo hỏng thiết bị {eq.EquipmentName} ({eq.EquipmentCode}). Nội dung: {cleanDesc}",
                    "Maintenance",
                    branchId);

                message = $"Đã gửi báo hỏng cho thiết bị \"{eq.EquipmentName} ({eq.EquipmentCode})\" thành công!\nBan quản lý chi nhánh sẽ tiếp nhận và kiểm tra sớm nhất.";
                return true;
            }
            catch (Exception ex)
            {
                message = "Không thể gửi báo hỏng thiết bị: " + ex.Message;
                return false;
            }
        }

        public bool SubmitServiceFeedback(int branchId, string serviceTopic, int? rating, string description, out string message)
        {
            try
            {
                int accountId = GetCurrentAccountId();
                if (CurrentMemberId <= 0 || accountId <= 0)
                {
                    message = "Không tìm thấy tài khoản hội viên đang đăng nhập.";
                    return false;
                }

                string cleanDesc = (description ?? string.Empty).Trim();
                if (string.IsNullOrWhiteSpace(cleanDesc))
                {
                    message = "Vui lòng nhập nội dung phản ánh dịch vụ.";
                    return false;
                }
                if (cleanDesc.Length > 500) cleanDesc = cleanDesc.Substring(0, 500);

                string cleanTopic = string.IsNullOrWhiteSpace(serviceTopic) ? "Góp ý khác" : serviceTopic.Trim();
                if (cleanTopic.Length > 100) cleanTopic = cleanTopic.Substring(0, 100);

                int? cleanRating = (rating.HasValue && rating.Value >= 1 && rating.Value <= 5) ? rating.Value : null;

                using var db = new AppDbContext();
                var branch = db.Branches.Find(branchId);

                db.Incidents.Add(new Incident
                {
                    EquipmentID = null,
                    Category = "Service",
                    ServiceTopic = cleanTopic,
                    BranchID = branch?.BranchID ?? 1,
                    Rating = cleanRating,
                    ReportedBy = accountId,
                    ReportDate = DateTime.Now,
                    Description = cleanDesc,
                    Status = "New",
                    ResolvedDate = null,
                    Note = string.Empty
                });
                db.SaveChanges();

                string memberName = GetCurrentMember()?.FullName ?? "Hội viên";
                QuanLyGym.BLL.Services.NotificationService.Instance.NotifyAdmins(
                    $"Phản ánh dịch vụ mới: {cleanTopic}",
                    $"{memberName} vừa gửi phản ánh về \"{cleanTopic}\". Nội dung: {cleanDesc}",
                    "System",
                    branchId);

                message = $"Đã gửi phản ánh dịch vụ chủ đề \"{cleanTopic}\" tới {branch?.BranchName ?? "chi nhánh"} thành công!\nCảm ơn đóng góp của bạn giúp Titan Gym phục vụ tốt hơn.";
                return true;
            }
            catch (Exception ex)
            {
                message = "Không thể gửi phản ánh dịch vụ: " + ex.Message;
                return false;
            }
        }
    }
}
