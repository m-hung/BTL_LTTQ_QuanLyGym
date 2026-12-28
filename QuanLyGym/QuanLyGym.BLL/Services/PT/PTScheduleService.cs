using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.EntityFrameworkCore;
using QuanLyGym.BLL.DTOs.PT;
using QuanLyGym.BLL.Helpers;
using QuanLyGym.BLL.Models;

namespace QuanLyGym.BLL.Services.PT
{
    /// <summary>
    /// Quản lý lịch làm việc và ca tập 1-1 của PT trực tiếp từ SQL Server (bảng Schedules, Staffs, Memberships).
    /// </summary>
    public class PTScheduleService
    {
        private readonly PTDataStore _store = PTDataStore.Instance;

        public List<PTScheduleItemDto> GetWeekSchedules(int ptId, DateTime weekMonday)
        {
            return _store.ExecuteLocked(() =>
            {
                if (!_store.IsDatabaseAvailable())
                    return new List<PTScheduleItemDto>();

                try
                {
                    using var db = _store.CreateDbContext();
                    DateTime start = weekMonday.Date;
                    DateTime end = start.AddDays(6);

                    var rawSchedules = db.Schedules
                        .AsNoTracking()
                        .Include(s => s.Member)
                        .Include(s => s.Room)
                        .Where(s => s.PTID == ptId && s.TrainingDate.Date >= start && s.TrainingDate.Date <= end)
                        .OrderBy(s => s.TrainingDate)
                        .ThenBy(s => s.StartTime)
                        .ToList()
                        .Where(s => !PTScheduleStatus.IsCancelled(s.Status))
                        .ToList();

                    if (rawSchedules.Count == 0)
                        return new List<PTScheduleItemDto>();

                    var memberIds = rawSchedules.Select(s => s.MemberID).Distinct().ToList();
                    var membershipsByMember = db.Memberships
                        .AsNoTracking()
                        .Include(m => m.Package)
                        .Where(m => memberIds.Contains(m.MemberID))
                        .ToList()
                        .GroupBy(m => m.MemberID)
                        .ToDictionary(g => g.Key, g => g
                            .OrderByDescending(m => string.Equals(m.Status, "Đang hoạt động", StringComparison.OrdinalIgnoreCase) || string.Equals(m.Status, "Active", StringComparison.OrdinalIgnoreCase))
                            .ThenByDescending(m => m.Package != null && (m.Package.IsPTPackage || m.Package.TotalPTSessions > 0))
                            .ThenByDescending(m => m.EndDate)
                            .FirstOrDefault());

                    var list = new List<PTScheduleItemDto>();
                    foreach (var s in rawSchedules)
                    {
                        membershipsByMember.TryGetValue(s.MemberID, out var ms);
                        int total = ms?.Package?.TotalPTSessions ?? 0;
                        int used = ms?.UsedPTSessions ?? 0;
                        string progText = total > 0
                            ? $"Tiến độ: {used} / {total} Buổi"
                            : "Gói tập tự do / Không giới hạn";

                        string fullName = s.Member?.FullName ?? $"Hội viên #{s.MemberID}";
                        list.Add(new PTScheduleItemDto
                        {
                            ScheduleID = s.ScheduleID,
                            MemberID = s.MemberID,
                            MemberCode = $"HV{s.MemberID:D3}",
                            MemberName = fullName,
                            MemberInitials = PTDisplayHelper.Initials(fullName),
                            Phone = s.Member?.Phone ?? string.Empty,
                            ProgressText = progText,
                            TrainingDate = s.TrainingDate.Date,
                            StartTime = s.StartTime,
                            EndTime = s.EndTime,
                            RoomName = s.Room?.RoomName ?? "Khu PT 1-1",
                            TrainingType = string.IsNullOrWhiteSpace(s.TrainingType) ? "Huấn luyện cá nhân 1-1" : s.TrainingType,
                            Note = s.Note ?? string.Empty,
                            Status = s.Status ?? string.Empty,
                            IsCompleted = PTScheduleStatus.IsCompleted(s.Status),
                            IsPending = PTScheduleStatus.IsPending(s.Status)
                        });
                    }

                    return list;
                }
                catch
                {
                    return new List<PTScheduleItemDto>();
                }
            });
        }

        public PTWeekTopStatsDto GetTopStats(int ptId, DateTime weekMonday)
        {
            return _store.ExecuteLocked(() =>
            {
                var dto = new PTWeekTopStatsDto
                {
                    WeekMonday = weekMonday.Date
                };

                if (!_store.IsDatabaseAvailable())
                    return dto;

                try
                {
                    using var db = _store.CreateDbContext();

                    // Lấy ca trực cố định từ bảng Staffs nếu có
                    var staff = db.Staffs.AsNoTracking().FirstOrDefault(st => st.PTID == ptId);
                    if (staff != null && !string.IsNullOrWhiteSpace(staff.WorkShift))
                    {
                        ParseWorkShift(staff.WorkShift, out string title, out string timeRange);
                        dto.WorkShiftTitle = title;
                        dto.WorkShiftTime = timeRange;
                    }

                    DateTime start = weekMonday.Date;
                    DateTime end = start.AddDays(6);
                    DateTime today = DateTime.Today;

                    var allRelevant = db.Schedules
                        .AsNoTracking()
                        .Where(s => s.PTID == ptId &&
                                    ((s.TrainingDate.Date >= start && s.TrainingDate.Date <= end) || s.TrainingDate.Date == today))
                        .ToList()
                        .Where(s => !PTScheduleStatus.IsCancelled(s.Status))
                        .ToList();

                    var todayList = allRelevant.Where(s => s.TrainingDate.Date == today).ToList();
                    dto.TodayTotal = todayList.Count;
                    dto.TodayCompleted = todayList.Count(s => PTScheduleStatus.IsCompleted(s.Status));

                    var weekList = allRelevant.Where(s => s.TrainingDate.Date >= start && s.TrainingDate.Date <= end).ToList();
                    dto.WeekSessionCount = weekList.Count;
                    dto.WeekTotalHours = Math.Round(weekList.Sum(s => Math.Max(0, (s.EndTime - s.StartTime).TotalHours)), 1);
                }
                catch { }

                return dto;
            });
        }

        public ServiceResult<bool> CompleteSession(int scheduleId, int ptId)
        {
            var res = _store.ExecuteLocked(() =>
            {
                if (!_store.IsDatabaseAvailable())
                    return ServiceResult<bool>.Fail("Không thể kết nối cơ sở dữ liệu.");

                try
                {
                    using var db = _store.CreateDbContext();
                    var booking = db.Schedules.FirstOrDefault(s => s.ScheduleID == scheduleId && s.PTID == ptId);
                    if (booking == null)
                        return ServiceResult<bool>.Fail("Không tìm thấy ca tập này.");

                    if (PTScheduleStatus.IsCancelled(booking.Status))
                        return ServiceResult<bool>.Fail("Ca tập đã bị hủy, không thể điểm danh hoàn thành.");

                    if (PTScheduleStatus.IsCompleted(booking.Status))
                        return ServiceResult<bool>.Fail("Buổi tập này đã được đánh dấu hoàn thành trước đó.");

                    booking.Status = PTScheduleStatus.DbCompleted;

                    // Cộng thêm 1 buổi đã sử dụng vào gói tập PT Active của hội viên
                    var activeMembership = db.Memberships
                        .Include(m => m.Package)
                        .Where(m => m.MemberID == booking.MemberID && m.Status == "Đang hoạt động")
                        .OrderByDescending(m => m.Package != null && (m.Package.IsPTPackage || m.Package.TotalPTSessions > 0))
                        .ThenByDescending(m => m.EndDate)
                        .FirstOrDefault();

                    if (activeMembership != null && activeMembership.Package != null && activeMembership.Package.TotalPTSessions > 0)
                    {
                        if (activeMembership.UsedPTSessions < activeMembership.Package.TotalPTSessions)
                        {
                            activeMembership.UsedPTSessions += 1;
                        }
                    }

                    db.SaveChanges();
                    return ServiceResult<bool>.Ok(true, "Đã xác nhận hoàn thành buổi tập và cập nhật số buổi đã dùng của hội viên!");
                }
                catch (Exception ex)
                {
                    return ServiceResult<bool>.Fail($"Lỗi khi cập nhật buổi tập: {ex.Message}");
                }
            });

            if (res.Success) _store.NotifyChanged();
            return res;
        }

        public ServiceResult<bool> UpdateSession(
            int scheduleId, int ptId, DateTime newDate, TimeSpan newStart, TimeSpan newEnd, string? newTrainingType, string? newNote)
        {
            if (newEnd <= newStart)
                return ServiceResult<bool>.Fail("Giờ kết thúc phải sau giờ bắt đầu.");

            var res = _store.ExecuteLocked(() =>
            {
                if (!_store.IsDatabaseAvailable())
                    return ServiceResult<bool>.Fail("Không thể kết nối cơ sở dữ liệu.");

                try
                {
                    using var db = _store.CreateDbContext();
                    var booking = db.Schedules.FirstOrDefault(s => s.ScheduleID == scheduleId && s.PTID == ptId);
                    if (booking == null)
                        return ServiceResult<bool>.Fail("Không tìm thấy ca tập cần sửa.");

                    if (PTScheduleStatus.IsCancelled(booking.Status))
                        return ServiceResult<bool>.Fail("Không thể sửa ca tập đã hủy.");

                    // Kiểm tra trùng giờ với các ca khác của PT trong ngày mới
                    var sameDay = db.Schedules
                        .AsNoTracking()
                        .Where(s => s.ScheduleID != scheduleId && s.PTID == ptId && s.TrainingDate.Date == newDate.Date)
                        .ToList();

                    bool conflict = sameDay.Any(s =>
                        !PTScheduleStatus.IsCancelled(s.Status) &&
                        s.StartTime < newEnd &&
                        newStart < s.EndTime);

                    if (conflict)
                        return ServiceResult<bool>.Fail($"Khung giờ {newStart:hh\\:mm}–{newEnd:hh\\:mm} ngày {newDate:dd/MM/yyyy} bị trùng với một ca dạy khác của bạn.");

                    booking.TrainingDate = newDate.Date;
                    booking.StartTime = newStart;
                    booking.EndTime = newEnd;
                    if (!string.IsNullOrWhiteSpace(newTrainingType))
                        booking.TrainingType = newTrainingType.Trim();
                    booking.Note = (newNote ?? string.Empty).Trim();

                    db.SaveChanges();
                    return ServiceResult<bool>.Ok(true, "Đã cập nhật thời gian & nội dung buổi tập thành công!");
                }
                catch (Exception ex)
                {
                    return ServiceResult<bool>.Fail($"Lỗi khi sửa lịch: {ex.Message}");
                }
            });

            if (res.Success) _store.NotifyChanged();
            return res;
        }

        public ServiceResult<bool> CancelSession(int scheduleId, int ptId, string? reason = null)
        {
            var res = _store.ExecuteLocked(() =>
            {
                if (!_store.IsDatabaseAvailable())
                    return ServiceResult<bool>.Fail("Không thể kết nối cơ sở dữ liệu.");

                try
                {
                    using var db = _store.CreateDbContext();
                    var booking = db.Schedules.FirstOrDefault(s => s.ScheduleID == scheduleId && s.PTID == ptId);
                    if (booking == null)
                        return ServiceResult<bool>.Fail("Không tìm thấy ca tập cần hủy.");

                    if (PTScheduleStatus.IsCompleted(booking.Status))
                        return ServiceResult<bool>.Fail("Buổi tập đã hoàn thành, không thể hủy.");

                    booking.Status = PTScheduleStatus.DbCancelled;
                    if (!string.IsNullOrWhiteSpace(reason))
                        booking.Note = reason.Trim();

                    db.SaveChanges();
                    return ServiceResult<bool>.Ok(true, "Đã hủy ca hẹn thành công và giải phóng khung giờ trống.");
                }
                catch (Exception ex)
                {
                    return ServiceResult<bool>.Fail($"Lỗi khi hủy ca hẹn: {ex.Message}");
                }
            });

            if (res.Success) _store.NotifyChanged();
            return res;
        }

        private static void ParseWorkShift(string workShift, out string title, out string timeRange)
        {
            string raw = workShift.Trim();

            // Dạng phổ biến trong DB: "Ca cố định: 08:00 - 16:00 (Thứ 2 - CN)"
            var timeMatch = System.Text.RegularExpressions.Regex.Match(raw, @"(\d{1,2}:\d{2})\s*[-–]\s*(\d{1,2}:\d{2})");
            string daysText = string.Empty;
            int openIdx = raw.IndexOf('(');
            int closeIdx = raw.IndexOf(')');
            if (openIdx >= 0 && closeIdx > openIdx)
            {
                daysText = raw.Substring(openIdx + 1, closeIdx - openIdx - 1)
                    .Replace("Thứ 2", "T2")
                    .Replace("Thứ 7", "T7")
                    .Trim();
            }

            if (timeMatch.Success)
            {
                string startStr = timeMatch.Groups[1].Value;
                string endStr = timeMatch.Groups[2].Value;
                int startHour = int.TryParse(startStr.Split(':')[0], out int h) ? h : 8;

                title = startHour < 12 ? "Ca Sáng" : (startHour < 18 ? "Ca Chiều" : "Ca Tối");
                timeRange = string.IsNullOrEmpty(daysText)
                    ? $"{startStr} – {endStr}"
                    : $"{startStr} – {endStr} • {daysText}";
                return;
            }

            if (openIdx > 0 && closeIdx > openIdx)
            {
                title = raw.Substring(0, openIdx).Trim().TrimEnd(':');
                timeRange = raw.Substring(openIdx + 1, closeIdx - openIdx - 1).Trim();
            }
            else
            {
                title = raw.Length <= 14 ? raw : "Ca Cố Định";
                timeRange = raw.Length <= 14 ? "T2 – CN" : raw;
            }
        }
    }
}
