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
                    rows.Select(p => $"{p.PackageName}: {p.Count} lượt"),
                    "Chưa ghi nhận lượt đăng ký gói tập nào trong kỳ này.");
            }
            case "pt_load":
            case "pt_cancellations":
            {
                var rows = await db.Schedules.Where(s => s.TrainingDate >= from && s.TrainingDate < to &&
                        (branchId == null || (s.BranchID ?? s.PT!.BranchID) == branchId))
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
                    .Select(s => $"{s.Name}: {s.Kept} ca đã xác nhận/hoàn thành, {s.Hours:0.##} giờ · hủy {s.Cancelled}/{s.Total} ({s.Rate:P0})"),
                    "Chưa ghi nhận ca dạy PT nào trong kỳ này.");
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
                        (c.MaxCapacity > 0 ? $" ({(decimal)c.Enrolled / c.MaxCapacity:P0})" : "")),
                    "Hiện chưa có lớp tập nhóm nào đang hoạt động trong phạm vi này.");
            }
            case "checkin_peaks":
            {
                var hours = await db.CheckIns.Where(c => c.Status == "Approved" && c.CheckInTime >= from && c.CheckInTime < to &&
                        (branchId == null || (c.BranchID ?? c.Member!.BranchID) == branchId))
                    .GroupBy(c => new {
                        BranchID = c.BranchID ?? c.Member!.BranchID,
                        Name = c.Branch != null ? c.Branch.BranchName : c.Member!.Branch!.BranchName,
                        Hour = c.CheckInTime.Hour
                    })
                    .Select(g => new { g.Key.BranchID, g.Key.Name, g.Key.Hour, Count = g.Count() }).ReadCompleteAsync(token, 24000);
                intent.Publish?.Invoke(new { scope, period, peak=hours.OrderByDescending(h=>h.Count).Take(10).Select(h=>new { h.Name,h.Hour,h.Count }) });
                return AdminReport("Khung giờ có nhiều check-in đã duyệt nhất", scope, period, hours
                    .GroupBy(h => new { h.BranchID, h.Name }).Select(g =>
                        $"{g.Key.Name ?? "Chưa gán chi nhánh"}: " + string.Join(", ", g.Where(h => h.Count == g.Max(x => x.Count))
                            .OrderBy(h => h.Hour).Select(h => $"{h.Hour:00}:00–{h.Hour + 1:00}:00 ({h.Count} lượt)"))),
                    "Chưa ghi nhận lượt check-in đã duyệt nào trong kỳ này.");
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
            return AdminReport("Thiết bị và bảo trì", scope, "Đến hết 7 ngày tới", rows.Take(30),
                "Hiện không ghi nhận thiết bị hỏng hay lịch bảo trì đến hạn trong 7 ngày tới.");
        }

        int openIssues = await issues.CountAsync(token);
        int expiring = await db.Memberships.Where(m => (branchId == null || m.BranchID == branchId) &&
                (m.Status == "Đang hoạt động" || m.Status == "Active" || m.Status == "Hoạt động" || m.Status == "Hoáº¡t Ä‘á»™ng") &&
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

    private async Task<Facts> ReadAdminMemberMembershipAsync(AppDbContext db, string? rawQuery, string question, CancellationToken token)
    {
        string? candidate = string.IsNullOrWhiteSpace(rawQuery) ? null : rawQuery.Trim();
        if (candidate == null && question != "Demo")
        {
            var codeMatch = System.Text.RegularExpressions.Regex.Match(question, @"(?i)\bHV[-_ ]*\d+\b");
            if (codeMatch.Success) candidate = codeMatch.Value.Trim();
            else
            {
                var phoneMatch = System.Text.RegularExpressions.Regex.Match(
                    question.Replace(".", "").Replace("-", ""), @"\b(?:\+?84|0)\d{8,10}\b");
                if (phoneMatch.Success) candidate = phoneMatch.Value;
            }
        }

        int? targetId = null;
        if (candidate != null)
        {
            string normCandidate = NormalizeStaffText(candidate);
            bool isPronoun = System.Text.RegularExpressions.Regex.IsMatch(
                normCandidate, @"^(ban|hoc vien|hoi vien|khach|khach hang|anh|chi|em|nguoi)(\s+(do|nay|ay|vua roi))?$|^hv\s+(do|nay|ay|vua roi)$");
            if (isPronoun)
            {
                targetId = lastAdminMember;
            }
            else
            {
                var members = await db.Members.AsNoTracking()
                    .Select(m => new
                    {
                        m.MemberID,
                        m.MemberCode,
                        m.FullName,
                        m.Phone,
                        BranchName = m.Branch != null ? m.Branch.BranchName : null,
                        AccountActive = m.Account == null || m.Account.Status
                    })
                    .ReadCompleteAsync(token, 10000);

                static string FormatCode(int id, string? code) =>
                    !string.IsNullOrWhiteSpace(code) ? code.Trim() : $"HV{id:D5}";

                var codeRegex = System.Text.RegularExpressions.Regex.Match(
                    normCandidate, @"^(?:ma\s*(?:hoi vien|hv)?\s*)?hv[-_ ]*0*([1-9]\d*)$");
                string strippedDigits = System.Text.RegularExpressions.Regex.Replace(candidate, @"[\s.\-()]", "");

                var matched = members.Where(m =>
                    !string.IsNullOrWhiteSpace(m.MemberCode) &&
                    string.Equals(m.MemberCode.Trim(), candidate, StringComparison.OrdinalIgnoreCase)).ToList();

                if (matched.Count == 0 && codeRegex.Success && int.TryParse(codeRegex.Groups[1].Value, out int parsedId))
                {
                    matched = members.Where(m =>
                        m.MemberID == parsedId ||
                        (!string.IsNullOrWhiteSpace(m.MemberCode) &&
                         System.Text.RegularExpressions.Regex.Match(m.MemberCode.Trim(), @"(?i)^hv[-_ ]*0*([1-9]\d*)$") is { Success: true } cm &&
                         int.TryParse(cm.Groups[1].Value, out int cmId) && cmId == parsedId))
                        .ToList();
                }

                if (matched.Count == 0 && System.Text.RegularExpressions.Regex.IsMatch(strippedDigits, @"^\+?\d{7,15}$"))
                {
                    matched = members.Where(m =>
                    {
                        string phone = System.Text.RegularExpressions.Regex.Replace(m.Phone ?? "", @"[\s.\-()]", "");
                        return phone.Length > 0 && (phone.Equals(strippedDigits, StringComparison.OrdinalIgnoreCase) || phone.Contains(strippedDigits, StringComparison.OrdinalIgnoreCase));
                    }).ToList();
                }

                if (matched.Count == 0)
                {
                    string cleanedName = System.Text.RegularExpressions.Regex.Replace(
                        normCandidate, @"^(hoi vien|hoc vien|khach hang|ma)\s+", "").Trim();
                    if (cleanedName.Length >= 2)
                    {
                        var exactName = members.Where(m => NormalizeStaffText(m.FullName) == cleanedName).ToList();
                        matched = exactName.Count > 0
                            ? exactName
                            : members.Where(m => HasName(NormalizeStaffText(m.FullName), cleanedName)).ToList();
                    }
                }

                if (matched.Count == 0)
                {
                    lastAdminMember = null;
                    return new($"Không tìm thấy hội viên nào khớp với \"{candidate}\".", null, "EMPTY");
                }
                if (matched.Count > 1)
                {
                    lastAdminMember = null;
                    string preview = string.Join("; ", matched.Take(5).Select(m => $"{m.FullName} ({FormatCode(m.MemberID, m.MemberCode)})"));
                    return new($"Có {matched.Count} hội viên trùng khớp: {preview}. Bạn vui lòng nhập mã HV cụ thể nhé.", null, "AMBIGUOUS");
                }
                targetId = matched[0].MemberID;
            }
        }
        else
        {
            targetId = lastAdminMember;
        }

        if (targetId == null)
            return new("Hãy nhập mã hội viên (ví dụ HV00002), họ tên hoặc số điện thoại cần tra cứu.", null, "AMBIGUOUS");

        var target = await db.Members.AsNoTracking()
            .Where(m => m.MemberID == targetId.Value)
            .Select(m => new
            {
                m.MemberID,
                m.MemberCode,
                m.FullName,
                BranchName = m.Branch != null ? m.Branch.BranchName : null,
                AccountActive = m.Account == null || m.Account.Status
            })
            .SingleOrDefaultAsync(token);

        if (target == null)
        {
            lastAdminMember = null;
            return new("Không tìm thấy hồ sơ hội viên cần tra cứu.", null, "EMPTY");
        }

        lastAdminMember = target.MemberID;
        string displayCode = !string.IsNullOrWhiteSpace(target.MemberCode) ? target.MemberCode.Trim() : $"HV{target.MemberID:D5}";
        var today = DateTime.Today;
        var plans = await db.Memberships.AsNoTracking()
            .Where(m => m.MemberID == target.MemberID)
            .OrderByDescending(m => m.EndDate)
            .ThenByDescending(m => m.MembershipID)
            .Select(m => new
            {
                PackageName = m.Package != null ? m.Package.PackageName : "Gói tập",
                IsPT = m.Package != null && m.Package.IsPTPackage,
                TotalPT = m.Package != null ? m.Package.TotalPTSessions : 0,
                m.UsedPTSessions,
                m.StartDate,
                m.EndDate,
                m.Status,
                BranchName = m.Branch != null ? m.Branch.BranchName : (m.Package != null && m.Package.Branch != null ? m.Package.Branch.BranchName : null)
            })
            .ReadCompleteAsync(token, 100);

        static bool IsActiveStatus(string? status)
        {
            if (string.IsNullOrWhiteSpace(status)) return false;
            string norm = NormalizeStaffText(status);
            return norm is "active" or "dang hoat dong" or "hoat dong" || status.Contains("Hoáº¡t", StringComparison.Ordinal);
        }

        static string CleanStatusText(string? status) =>
            string.IsNullOrWhiteSpace(status) ? "Không hoạt động" :
            status.Contains("Háº¿t", StringComparison.Ordinal) ? "Hết hạn" :
            status.Contains("Hoáº¡t", StringComparison.Ordinal) ? "Đang hoạt động" : status.Trim();

        static string FormatPkgTitle(string name) =>
            name.StartsWith("Gói ", StringComparison.OrdinalIgnoreCase) ? name : $"Gói {name}";

        string header = $"Hội viên: {target.FullName} ({displayCode})" +
            (!string.IsNullOrWhiteSpace(target.BranchName) ? $" · Chi nhánh: {target.BranchName}" : "") +
            (!target.AccountActive ? " · Tài khoản đang khóa" : "");

        var currentActive = plans.Where(p => IsActiveStatus(p.Status) && p.StartDate.Date <= today && p.EndDate.Date >= today).ToList();
        if (currentActive.Count > 0)
        {
            var lines = currentActive.Select(p =>
            {
                string place = string.IsNullOrWhiteSpace(p.BranchName) ? "" : $" tại {p.BranchName}";
                string ptBalance = p.IsPT && p.TotalPT > 0
                    ? $" · Còn {Math.Max(0, p.TotalPT - p.UsedPTSessions)}/{p.TotalPT} buổi PT"
                    : " · Không kèm PT";
                return $"- Đang dùng: {FormatPkgTitle(p.PackageName)}{place} · Hiệu lực {p.StartDate:dd/MM/yyyy} – {p.EndDate:dd/MM/yyyy}{ptBalance}";
            });
            return new(header + "\n" + string.Join("\n", lines));
        }

        if (plans.Count > 0)
        {
            var latest = plans[0];
            string state = !IsActiveStatus(latest.Status)
                ? $"trạng thái {CleanStatusText(latest.Status)}"
                : latest.EndDate.Date < today
                    ? $"đã hết hạn ngày {latest.EndDate:dd/MM/yyyy}"
                    : $"chưa tới ngày bắt đầu ({latest.StartDate:dd/MM/yyyy} – {latest.EndDate:dd/MM/yyyy})";
            return new(header + $"\n- Hiện không có gói tập đang hoạt động. Gói gần nhất: {FormatPkgTitle(latest.PackageName)} ({state}).");
        }

        return new(header + "\n- Hiện chưa đăng ký gói tập nào.");
    }

    private static string AdminReport(string label, string scope, string period, IEnumerable<string> entries,
        string emptyMessage = "Chưa ghi nhận dữ liệu trong phạm vi và kỳ đã chọn.")
    {
        var rows = entries.ToArray();
        return $"{label} · {scope} · {period}\n" + (rows.Length > 0 ? "- " + string.Join("\n- ", rows) : emptyMessage);
    }
}
