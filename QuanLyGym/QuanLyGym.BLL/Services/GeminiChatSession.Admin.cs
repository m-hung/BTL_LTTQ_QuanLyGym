using static QuanLyGym.BLL.Services.GeminiClient;
using Microsoft.EntityFrameworkCore;
using QuanLyGym.BLL.Helpers;
using QuanLyGym.DAL;

namespace QuanLyGym.BLL.Services;

public sealed partial class GeminiChatSession
{
    private async Task<string> ReadAdminOperationsAsync(AppDbContext db, StaffIntent intent, int? branchId,
        string scope, string key, CancellationToken token)
    {
        var today = DateTime.Today;
        var (from, to) = intent.Range ?? StaffPeriod(intent.Period ?? "this_month");
        string period = FormatPeriod(from, to);
        switch (intent.Action)
        {
            case "popular_packages":
            {
                var rows = await db.Memberships.Where(m => (branchId == null || m.BranchID == branchId) &&
                        (m.RegisterDate == default ? m.CreatedAt : m.RegisterDate) >= from &&
                        (m.RegisterDate == default ? m.CreatedAt : m.RegisterDate) < to)
                    .GroupBy(m => new { m.PackageID, m.Package!.PackageName })
                    .Select(g => new { g.Key.PackageName, Count = g.Count() })
                    .OrderByDescending(p => p.Count).ThenBy(p => p.PackageName).Take(intent.Limit).ToListAsync(token);
                if (rows.Count > 0) intent.Publish?.Invoke(new { scope, period, rows });
                return AdminReport("Gói bán chạy theo lượt đăng ký", scope, period,
                    rows.Select(p => $"{p.PackageName}: {p.Count} lượt"));
            }
            case "pt_load":
            case "pt_cancellations":
            {
                var rows = await db.Schedules.Where(s => s.TrainingDate >= from && s.TrainingDate < to &&
                        (branchId == null || s.BranchID == branchId))
                    .Select(s => new { s.PTID, Name = s.PT!.FullName, s.Status, s.StartTime, s.EndTime }).ReadCompleteAsync(token, 20000);
                var stats = rows.GroupBy(s => new { s.PTID, s.Name }).Select(g =>
                {
                    var kept = g.Where(s => PTScheduleStatus.IsApproved(s.Status) || PTScheduleStatus.IsCompleted(s.Status)).ToList();
                    int cancelled = g.Count(s => PTScheduleStatus.IsCancelled(s.Status));
                    return new { g.Key.Name, Total = g.Count(), Kept = kept.Count, Cancelled = cancelled,
                        Hours = kept.Sum(s => Math.Max(0, (s.EndTime - s.StartTime).TotalHours)),
                        Rate = (decimal)cancelled / g.Count() };
                });
                stats = intent.Action == "pt_cancellations" ? stats.OrderByDescending(s => s.Rate).ThenByDescending(s => s.Total) :
                    stats.OrderByDescending(s => s.Hours).ThenByDescending(s => s.Kept);
                intent.Publish?.Invoke(new { scope, period, totals=stats.Take(10).Select(s => new { s.Total,s.Kept,s.Cancelled,s.Hours,s.Rate }) });
                return AdminReport("Lịch và tỷ lệ hủy của PT", scope, period, stats.Take(10)
                    .Select(s => $"{s.Name}: {s.Kept} ca đã xác nhận/hoàn thành, {s.Hours:0.##} giờ · hủy {s.Cancelled}/{s.Total} ({s.Rate:P0})") );
            }
            case "class_fill":
            {
                var classes = await db.Classes.Where(c => c.Status && (branchId == null || c.BranchID == branchId))
                    .Select(c => new { c.ClassName, c.MaxCapacity, Branch = c.Branch!.BranchName,
                        Enrolled = db.ClassEnrollments.Where(e => e.ClassID == c.ClassID && e.AttendanceStatus != "Cancelled")
                            .Select(e => e.MemberID).Distinct().Count() })
                    .OrderBy(c => c.Enrolled).ThenBy(c => c.ClassName).Take(10).ToListAsync(token);
                intent.Publish?.Invoke(new { scope, classes=classes });
                return AdminReport("Lớp có ít đăng ký nhất", scope, "Đăng ký hiện tại", classes.Select(c =>
                        $"{c.ClassName} · {c.Branch}: {c.Enrolled}/{c.MaxCapacity} chỗ" +
                        (c.MaxCapacity > 0 ? $" ({(decimal)c.Enrolled / c.MaxCapacity:P0})" : "")));
            }
            case "checkin_peaks":
            {
                var hours = await db.CheckIns.Where(c => c.Status == "Approved" && c.CheckInTime >= from && c.CheckInTime < to &&
                        (branchId == null || c.BranchID == branchId))
                    .GroupBy(c => new { c.BranchID, Name = c.Branch!.BranchName, Hour = c.CheckInTime.Hour })
                    .Select(g => new { g.Key.BranchID, g.Key.Name, g.Key.Hour, Count = g.Count() }).ReadCompleteAsync(token, 24000);
                intent.Publish?.Invoke(new { scope, period, peak=hours.OrderByDescending(h=>h.Count).Take(10).Select(h=>new { h.Name,h.Hour,h.Count }) });
                return AdminReport("Khung giờ có nhiều check-in đã duyệt nhất", scope, period, hours
                    .GroupBy(h => new { h.BranchID, h.Name }).Select(g =>
                        $"{g.Key.Name ?? "Chưa gán chi nhánh"}: " + string.Join(", ", g.Where(h => h.Count == g.Max(x => x.Count))
                            .OrderBy(h => h.Hour).Select(h => $"{h.Hour:00}:00–{h.Hour + 1:00}:00 ({h.Count} lượt)"))));
            }
        }

        var maintenance = db.EquipmentMaintenances.Where(m => (branchId == null || m.Equipment!.Room!.BranchID == branchId) &&
            !db.EquipmentMaintenances.Any(other => other.EquipmentID == m.EquipmentID &&
               (other.MaintenanceDate > m.MaintenanceDate ||
                other.MaintenanceDate == m.MaintenanceDate && other.MaintenanceID > m.MaintenanceID)));
        var issues = db.Incidents.Where(i => (branchId == null || (i.BranchID ?? i.Equipment!.Room!.BranchID) == branchId) &&
            i.Status != "Acknowledged" && i.Status != "Resolved");
        if (intent.Action == "incidents")
        {
            int count = await issues.CountAsync(token);
            intent.Publish?.Invoke(new { scope, openIssues=count });
            var recent = count == 0 ? [] : await issues.OrderByDescending(i => i.ReportDate).ThenByDescending(i => i.IncidentID).Take(10)
                .Select(i => new
                {
                    i.IncidentID, i.Category, i.ServiceTopic, i.ReportDate,
                    Equipment = i.Equipment != null ? i.Equipment.EquipmentName : null,
                    Branch = i.Branch != null ? i.Branch.BranchName : (i.Equipment != null && i.Equipment.Room != null && i.Equipment.Room.Branch != null ? i.Equipment.Room.Branch.BranchName : null)
                }).ToListAsync(token);
            string details = recent.Count == 0 ? "" : "\n" + string.Join("\n", recent.Select(i =>
                $"- #{i.IncidentID} · {(i.Equipment ?? i.ServiceTopic ?? (i.Category == "Equipment" ? "Thiết bị" : "Dịch vụ"))}" +
                (branchId == null && i.Branch != null ? $" ({i.Branch})" : "") + $" · ngày {i.ReportDate:dd/MM/yyyy}"));
            return $"{scope} · {count} sự cố chưa xử lý (chưa xác nhận hoặc đóng)." + details;
        }

        var equipment = await db.Equipments.Where(e => branchId == null || e.Room!.BranchID == branchId)
            .Select(e => new { e.EquipmentName, e.EquipmentCode, e.Status }).ReadCompleteAsync(token, 20000);
        var broken = equipment.Where(e => EquipmentService.NormalizeStatus(e.Status) == "Hỏng hóc").ToList();
        var flagged = equipment.Where(e => EquipmentService.NormalizeStatus(e.Status) == "Cần bảo trì").ToList();
        var soon = today.AddDays(8);
        var due = await maintenance.Where(m => m.MaintenanceDate < soon)
            .OrderBy(m => m.MaintenanceDate)
            .Select(m => new { m.MaintenanceDate, Name = m.Equipment!.EquipmentName, Code = m.Equipment.EquipmentCode }).ReadCompleteAsync(token, 20000);
        if (intent.Action == "equipment_alerts")
        {
            var rows = broken.Select(e => $"{e.EquipmentName} ({e.EquipmentCode}) · Đang hỏng")
                .Concat(flagged.Select(e => $"{e.EquipmentName} ({e.EquipmentCode}) · Cần bảo trì"))
                .Concat(due.Select(m => $"{m.Name} ({m.Code}) · {(m.MaintenanceDate < today ? "Quá hạn" : "Đến hạn")} {m.MaintenanceDate:dd/MM/yyyy}"));
            intent.Publish?.Invoke(new { scope, broken=broken.Count, flagged=flagged.Count, due=due.Count });
            return AdminReport("Thiết bị và bảo trì", scope, "Đến hết 7 ngày tới", rows.Take(30));
        }

        int openIssues = await issues.CountAsync(token);
        int expiring = await db.Memberships.Where(m => (branchId == null || m.BranchID == branchId) && (m.Status == "Đang hoạt động" || m.Status == "Active") &&
                m.StartDate < today.AddDays(1) && m.EndDate >= today && m.EndDate < today.AddDays(7))
            .Select(m => m.MemberID).Distinct().CountAsync(token);
        int overdue = due.Count(m => m.MaintenanceDate < today);
        int scheduledDue = due.Count - overdue;
        intent.Publish?.Invoke(new { scope, expiring, broken=broken.Count, flagged=flagged.Count, overdue, scheduledDue, openIssues });
        var priorities = new List<string>();
        if (broken.Count > 0 || overdue > 0) priorities.Add("Kiểm tra thiết bị hỏng và lịch bảo trì quá hạn trước.");
        if (openIssues > 0) priorities.Add("Rà soát và phân công xử lý sự cố còn mở.");
        if (scheduledDue > 0 || flagged.Count > 0) priorities.Add("Lên lịch bảo trì cho thiết bị cần xử lý.");
        if (expiring > 0) priorities.Add("Nhắc gia hạn cho hội viên sắp hết hạn trong kỳ.");
        string advice = priorities.Count > 0 ? "- " + string.Join("\n- ", priorities) : "Chưa có mục cần ưu tiên theo các chỉ số trên.";
        if (priorities.Count > 0 && !string.IsNullOrWhiteSpace(key))
        {
            try
            {
                var proposed = await GenerateAsync(key,
                    "Viết tối đa ba gạch đầu dòng tiếng Việt nêu việc quản lý phòng tập nên ưu tiên hôm nay. Dựa trên số tổng hợp được cung cấp, không nhắc lại số liệu, không thêm sự cố hoặc tình trạng giả định.",
                    System.Text.Json.JsonSerializer.Serialize(new { expiring, broken = broken.Count, flagged = flagged.Count, overdue, scheduledDue, openIssues }), token);
                if (!string.IsNullOrWhiteSpace(proposed)) advice = proposed;
            }
            catch (HttpRequestException) { }
            catch (OperationCanceledException) when (!token.IsCancellationRequested) { }
            catch (InvalidOperationException) { }
            catch (System.Text.Json.JsonException) { }
        }

        return $"Tóm tắt vận hành · {scope} · {today:dd/MM/yyyy}\n\n" +
            $"- Hội viên sắp hết hạn trong 7 ngày: {expiring}\n- Thiết bị hỏng: {broken.Count}\n" +
            $"- Thiết bị được đánh dấu cần bảo trì: {flagged.Count}\n- Bảo trì quá hạn: {overdue} · Sắp đến hạn: {scheduledDue}\n" +
            $"- Sự cố chưa xử lý: {openIssues}\n\n**Ưu tiên hôm nay**\n" +
            advice;
    }

    private static string AdminReport(string label, string scope, string period, IEnumerable<string> entries)
    {
        var rows = entries.ToArray();
        return $"{label} · {scope} · {period}\n" + (rows.Length > 0 ? "- " + string.Join("\n- ", rows) : "Không có dữ liệu phù hợp.");
    }
}
