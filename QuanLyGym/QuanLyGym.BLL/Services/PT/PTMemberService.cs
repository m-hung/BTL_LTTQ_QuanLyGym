using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.EntityFrameworkCore;
using QuanLyGym.BLL.DTOs.PT;
using QuanLyGym.BLL.Helpers;

namespace QuanLyGym.BLL.Services.PT
{
    /// <summary>
    /// Truy vấn danh sách hội viên thực tế mà PT đang phụ trách từ database
    /// (dựa trên bảng Schedules, Members, Memberships, Packages và Progresses).
    /// </summary>
    public class PTMemberService
    {
        private readonly PTDataStore _store = PTDataStore.Instance;

        public List<PTMemberSummaryDto> GetMembersByPT(int ptId = 1)
        {
            return _store.ExecuteLocked(() =>
            {
                if (!_store.IsDatabaseAvailable())
                    return new List<PTMemberSummaryDto>();

                try
                {
                    using var db = _store.CreateDbContext();

                    var schedules = db.Schedules
                        .AsNoTracking()
                        .Include(s => s.Member)
                        .Where(s => s.PTID == ptId && s.Member != null)
                        .ToList();

                    var memberIds = schedules
                        .Select(s => s.MemberID)
                        .Distinct()
                        .ToList();

                    if (memberIds.Count == 0)
                        return new List<PTMemberSummaryDto>();

                    var membershipsByMember = db.Memberships
                        .AsNoTracking()
                        .Include(m => m.Package)
                        .Where(m => memberIds.Contains(m.MemberID))
                        .ToList()
                        .GroupBy(m => m.MemberID)
                        .ToDictionary(g => g.Key, g => g.ToList());

                    var latestProgressNotes = db.Progresses
                        .AsNoTracking()
                        .Where(p => memberIds.Contains(p.MemberID) && !string.IsNullOrWhiteSpace(p.Note))
                        .OrderByDescending(p => p.RecordDate)
                        .ThenByDescending(p => p.ProgressID)
                        .ToList()
                        .GroupBy(p => p.MemberID)
                        .ToDictionary(g => g.Key, g => g.First().Note);

                    var result = new List<PTMemberSummaryDto>();
                    int idx = 0;

                    foreach (var grp in schedules.GroupBy(s => s.MemberID))
                    {
                        var member = grp.First().Member!;
                        int memberId = member.MemberID;

                        // Số buổi đã hoàn thành với PT này (hỗ trợ cả tiếng Anh và tiếng Việt)
                        int completedCount = grp.Count(s => PTScheduleStatus.IsCompleted(s.Status));

                        // Ngày tập gần nhất: ưu tiên buổi đã hoàn thành, sau đó đến buổi đã diễn ra (<= hôm nay, không bị hủy)
                        DateTime today = DateTime.Today;
                        var completedSessions = grp.Where(s => PTScheduleStatus.IsCompleted(s.Status)).ToList();
                        var pastValidSessions = grp.Where(s =>
                            !PTScheduleStatus.IsCancelled(s.Status) &&
                            s.TrainingDate.Date <= today).ToList();

                        DateTime? lastDate = completedSessions.Count > 0
                            ? completedSessions.Max(s => s.TrainingDate)
                            : (pastValidSessions.Count > 0
                                ? pastValidSessions.Max(s => s.TrainingDate)
                                : (DateTime?)null);

                        // Lấy gói tập PT hiện hành (ưu tiên Active + có buổi PT)
                        membershipsByMember.TryGetValue(memberId, out var memShips);
                        var activePkg = memShips?
                            .OrderByDescending(m => string.Equals(m.Status, "Đang hoạt động", StringComparison.OrdinalIgnoreCase) || string.Equals(m.Status, "Active", StringComparison.OrdinalIgnoreCase))
                            .ThenByDescending(m => m.Package != null && (m.Package.IsPTPackage || m.Package.TotalPTSessions > 0))
                            .ThenByDescending(m => m.EndDate)
                            .FirstOrDefault();

                        int totalSessions = activePkg?.Package?.TotalPTSessions ?? 0;
                        int usedSessions = activePkg?.UsedPTSessions ?? 0;
                        int remainingSessions = totalSessions > 0
                            ? Math.Max(0, totalSessions - usedSessions)
                            : 0;

                        string packageName = activePkg?.Package?.PackageName ?? "Chưa đăng ký gói PT";

                        // Mục tiêu / ghi chú gần nhất từ lịch tập hoặc chỉ số InBody
                        string? latestScheduleNote = grp
                            .OrderByDescending(s => s.TrainingDate)
                            .ThenByDescending(s => s.ScheduleID)
                            .Select(s => string.IsNullOrWhiteSpace(s.Note) ? s.TrainingType : s.Note)
                            .FirstOrDefault(n => !string.IsNullOrWhiteSpace(n));

                        string goal = !string.IsNullOrWhiteSpace(latestScheduleNote)
                            ? latestScheduleNote
                            : (latestProgressNotes.TryGetValue(memberId, out var pNote) ? pNote : "Chưa có ghi chú mục tiêu.");

                        result.Add(new PTMemberSummaryDto
                        {
                            MemberID = memberId,
                            MemberCode = !string.IsNullOrWhiteSpace(member.MemberCode) ? member.MemberCode : $"HV{memberId:D5}",
                            Initials = PTDisplayHelper.Initials(member.FullName),
                            FullName = member.FullName,
                            Phone = member.Phone ?? string.Empty,
                            Email = member.Email ?? string.Empty,
                            PackageName = packageName,
                            SessionsTaughtByPT = completedCount,
                            TotalPTSessions = totalSessions,
                            UsedPTSessions = usedSessions,
                            RemainingPTSessions = remainingSessions,
                            LastTrainingDate = lastDate,
                            Goal = goal,
                            ColorIndex = idx++ % 6
                        });
                    }

                    return result
                        .OrderByDescending(m => m.LastTrainingDate ?? DateTime.MinValue)
                        .ThenBy(m => m.FullName)
                        .ToList();
                }
                catch
                {
                    return new List<PTMemberSummaryDto>();
                }
            });
        }
    }
}
