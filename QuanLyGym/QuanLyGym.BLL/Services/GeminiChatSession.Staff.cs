using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using QuanLyGym.BLL.Helpers;
using QuanLyGym.DAL;

namespace QuanLyGym.BLL.Services;

public sealed partial class GeminiChatSession
{
    private sealed record StaffIntent(string? Action, string? Period = null, string? Branch = null, int? Days = null);

    private async Task<string> ReplyAsStaffAsync(string question, string key, CancellationToken token)
    {
        using var db = new AppDbContext();
        if (!await db.Accounts.AnyAsync(a => a.AccountID == accountId && a.Status && a.Role == role, token))
            return "Vai trò trong phiên không khớp với tài khoản đang hoạt động. Vui lòng đăng nhập lại.";
        if (role == "PT" && !await db.PTs.AnyAsync(p => p.PTID == TrainerId && p.AccountID == accountId && p.Status, token))
            return "Không xác minh được hồ sơ PT của phiên này. Vui lòng đăng nhập lại.";

        var q = NormalizeStaffText(question);
        // Refuse cross-role analytics before any PT query or model call.
        if (role == "PT" && Regex.IsMatch(q, @"\b(doanh thu|loi nhuan|thu nhap he thong|bao cao tai chinh|so lieu van hanh)\b"))
            return "Tài khoản PT chỉ tra cứu lịch dạy và học viên mình phụ trách.";

        var intent = MatchStaffIntent(q);
        if (intent.Action == null && !string.IsNullOrWhiteSpace(key))
        {
            string actions = role == "Admin"
                ? "branch_revenue, expiring_members, popular_packages (gói bán chạy), equipment_alerts (thiết bị hỏng hoặc đến hạn), incidents (sự cố chưa xử lý), pt_load (tải lịch PT), pt_cancellations (tỷ lệ hủy), class_fill (lớp ít học viên), checkin_peaks (giờ cao điểm), operations_summary (tóm tắt hôm nay)"
                : "teaching_schedule (lịch dạy cá nhân), remaining_sessions (số buổi PT còn lại của học viên được nêu trong câu hỏi), class_schedule (lớp nhóm tôi phụ trách), open_windows (khoảng chưa có lịch trong giờ mở cửa)";
            try
            {
                var result = await GenerateAsync(key,
                    $"Chỉ phân loại câu hỏi theo các hành động {actions}. Trả JSON action, period, branch, days. " +
                    "period chỉ nhận today, tomorrow, this_week, next_week, last_week, this_month, last_month. " +
                    "branch là tên chi nhánh được nêu rõ hoặc null. days là số ngày hỏi về hết hạn hoặc null. " +
                    "Ngoài phạm vi dùng action unsupported. Không tạo SQL, không trả lời câu hỏi.",
                    JsonSerializer.Serialize(new { question }), token, jsonResponse: true);
                intent = JsonSerializer.Deserialize<StaffIntent>(result, new JsonSerializerOptions { PropertyNameCaseInsensitive = true }) ?? intent;
            }
            catch (JsonException) { /* Invalid model output has no executable action. */ }
        }

        if (intent.Period is not (null or "today" or "tomorrow" or "this_week" or "next_week" or "last_week" or "this_month" or "last_month"))
            return "Hãy nêu rõ khoảng thời gian, chẳng hạn hôm nay, tuần này, tháng này hoặc tháng trước.";

        return (role, intent.Action) switch
        {
            ("Admin", "branch_revenue" or "expiring_members" or "popular_packages" or "equipment_alerts" or "incidents" or "pt_load" or "pt_cancellations" or "class_fill" or "checkin_peaks" or "operations_summary") =>
                await ReadAdminMetricsAsync(db, intent, q, key, token),
            ("PT", "class_schedule" or "open_windows") => await ReadTrainerCalendarAsync(db, intent, token),
            ("PT", "teaching_schedule") => await ReadTeachingScheduleAsync(db, intent.Period, token),
            ("PT", "remaining_sessions") => await ReadStudentSessionsAsync(db, q, token),
            _ => role == "Admin"
                ? "Trợ lý Admin hỗ trợ doanh thu, gói tập, thiết bị, sự cố, tải lịch PT, lớp nhóm và lưu lượng check-in. Ví dụ: AI Tóm tắt vận hành hôm nay."
                : "Trợ lý PT hỗ trợ lịch dạy, lớp phụ trách, khoảng chưa có lịch và số buổi còn lại của học viên bạn phụ trách."
        };
    }

    private StaffIntent MatchStaffIntent(string q)
    {
        string? period = q.Contains("thang truoc") ? "last_month" : q.Contains("thang nay") ? "this_month" :
            q.Contains("tuan sau") ? "next_week" : q.Contains("tuan truoc") ? "last_week" : q.Contains("tuan nay") ? "this_week" :
            q.Contains("ngay mai") ? "tomorrow" : q.Contains("hom nay") ? "today" : null;
        if (role == "Admin")
        {
            if (q.Contains("tom tat") && q.Contains("van hanh")) return new StaffIntent("operations_summary");
            if (q.Contains("ban chay")) return new StaffIntent("popular_packages", period);
            if (q.Contains("bao tri") || q.Contains("may hong") || q.Contains("dang hong")) return new StaffIntent("equipment_alerts");
            if (q.Contains("su co") && (q.Contains("chua xu ly") || q.Contains("ton dong"))) return new StaffIntent("incidents");
            if (q.Contains("huy lich") || q.Contains("ti le huy") || q.Contains("ty le huy")) return new StaffIntent("pt_cancellations", period);
            if (q.Contains("qua tai") || q.Contains("tai lich")) return new StaffIntent("pt_load", period);
            if (q.Contains("lop") && (q.Contains("it hoc vien") || q.Contains("lap day"))) return new StaffIntent("class_fill");
            if (q.Contains("cao diem")) return new StaffIntent("checkin_peaks", period);
            if (q.Contains("het han"))
            {
                var days = Regex.Match(q, @"\b(\d{1,3}) ngay\b");
                return new StaffIntent("expiring_members", Days: days.Success ? int.Parse(days.Groups[1].Value) : null);
            }
            if (q.Contains("doanh thu")) return new StaffIntent("branch_revenue", period);
        }
        else
        {
            if (q.Contains("buoi") && (q.Contains("con lai") || q.Contains("con may") || q.Contains("con bao nhieu")))
                return new StaffIntent("remaining_sessions");
            if (q.Contains("slot") || q.Contains("gio trong") || q.Contains("khung gio trong") ||
                q.Contains("khoang trong") || q.Contains("lich trong") || q.Contains("ranh"))
                return new StaffIntent("open_windows", period ?? "this_week");
            if (q.Contains("lop") && (q.Contains("lich") || q.Contains("phu trach") || q.Contains("day")))
                return new StaffIntent("class_schedule", period ?? "this_week");
            if (Regex.IsMatch(q, @"\b(lich day|lich lam viec|lich pt|day nhung ca|day ca|ca nao|lich lop)\b"))
                return new StaffIntent("teaching_schedule", period);

        }
        return new StaffIntent(null);
    }

    private async Task<string> ReadAdminMetricsAsync(AppDbContext db, StaffIntent intent, string question, string key, CancellationToken token)
    {
        var branches = await db.Branches.Select(b => new { b.BranchID, b.BranchName }).ToListAsync(token);
        var named = branches.Where(b =>
            HasName(question, NormalizeStaffText(b.BranchName)) ||
            HasName(question, Regex.Replace(NormalizeStaffText(b.BranchName), @"^(quanlygym|gymfit|chi nhanh)\s+", "")) ||
            (intent.Branch != null && NormalizeStaffText(b.BranchName) == NormalizeStaffText(intent.Branch)))
            .ToList();
        if (named.Count > 1) return "Bạn muốn xem chi nhánh nào? Hãy nhập một tên chi nhánh cụ thể.";
        if (named.Count == 0 && (intent.Branch != null || Regex.IsMatch(question, @"\b(?:quan|co so)\s+\d+\b|\b(?:tai|o|cua) chi nhanh\b(?! (?:nao|bat ky))")))
            return "Chưa xác định được chi nhánh. Hãy nhập tên chi nhánh trong hệ thống.";
        var branch = named.FirstOrDefault();
        var query = db.Memberships.AsNoTracking();
        if (branch != null) query = query.Where(m => m.BranchID == branch.BranchID);
        string scope = branch?.BranchName ?? "Toàn hệ thống";

        if (intent.Action is not ("expiring_members" or "branch_revenue"))
            return await ReadAdminOperationsAsync(db, intent, branch?.BranchID, scope, key, token);

        if (intent.Action == "expiring_members")
        {
            int days = intent.Days ?? 7;
            if (days is < 1 or > 90) return "Hãy chọn khoảng từ 1 đến 90 ngày để kiểm tra gói sắp hết hạn.";
            var start = DateTime.Today;
            var end = start.AddDays(days);
            var active = query.Where(m => m.Status == "Active" && m.StartDate < start.AddDays(1) && m.EndDate >= start && m.EndDate < end);
            int members = await active.Select(m => m.MemberID).Distinct().CountAsync(token);
            int registrations = await active.CountAsync(token);
            return $"{scope} · {FormatPeriod(start, end)}\n{members} hội viên có gói sắp hết hạn ({registrations} lượt đăng ký).";
        }

        var (from, to) = StaffPeriod(intent.Period ?? "this_month");
        var revenue = await query
            .Where(m => (m.RegisterDate == default ? m.CreatedAt : m.RegisterDate) >= from &&
                        (m.RegisterDate == default ? m.CreatedAt : m.RegisterDate) < to)
            .GroupBy(m => m.BranchID)
            .Select(group => new { BranchId = group.Key, Amount = group.Sum(m => m.PriceAtPurchase > 0 ? m.PriceAtPurchase : m.Price) })
            .OrderByDescending(x => x.Amount).ThenBy(x => x.BranchId).ToListAsync(token);
        var heading = $"Doanh thu gói tập · {scope} · {FormatPeriod(from, to)}";
        if (revenue.Count == 0) return heading + "\nKhông có lượt đăng ký gói trong kỳ.";
        var rows = revenue.Select(r => $"{branches.FirstOrDefault(b => b.BranchID == r.BranchId)?.BranchName ?? "Chưa gán chi nhánh"}: {r.Amount:N0} VNĐ");
        return heading + "\n" + string.Join("\n", rows);
    }

    private async Task<string> ReadTeachingScheduleAsync(AppDbContext db, string? period, CancellationToken token)
    {
        var (from, to) = StaffPeriod(period);
        var schedules = await db.Schedules.Where(s => s.PTID == TrainerId && s.TrainingDate >= from && s.TrainingDate < to)
            .OrderBy(s => s.TrainingDate).ThenBy(s => s.StartTime)
            .Select(s => new { s.TrainingDate, s.StartTime, s.EndTime, s.Status, Student = s.Member!.FullName, Room = s.Room!.RoomName })
            .ToListAsync(token);
        var rows = schedules.Where(s => !PTScheduleStatus.IsCancelled(s.Status))
            .Select(s => $"{s.TrainingDate:dd/MM} {s.StartTime:hh\\:mm}–{s.EndTime:hh\\:mm} · {s.Student} · {s.Room} · " +
                (PTScheduleStatus.IsCompleted(s.Status) ? "Đã hoàn thành" :
                 PTScheduleStatus.IsApproved(s.Status) ? "Đã xác nhận" :
                 PTScheduleStatus.IsPending(s.Status) ? "Chờ xác nhận" : s.Status)).ToArray();
        var answer = $"Lịch dạy PT 1–1 · {FormatPeriod(from, to)}\n" +
            (rows.Length == 0 ? "Bạn không có ca 1–1 trong khoảng này." : string.Join("\n", rows));
        if ((to - from).Days <= 7)
            answer += "\n\n" + await ReadTrainerCalendarAsync(db,
                new StaffIntent("class_schedule", period ?? "today"), token);
        return answer;
    }

    private async Task<string> ReadStudentSessionsAsync(AppDbContext db, string question, CancellationToken token)
    {
        var scheduled = await db.Schedules.Where(s => s.PTID == TrainerId)
            .Select(s => new { s.MemberID, s.Status, Name = s.Member!.FullName }).Distinct().ToListAsync(token);
        var matches = scheduled.Where(s => PTScheduleStatus.IsApproved(s.Status) || PTScheduleStatus.IsCompleted(s.Status))
            .Where(s => HasName(question, NormalizeStaffText(s.Name))).DistinctBy(s => s.MemberID).ToList();
        if (matches.Count != 1)
            return matches.Count == 0
                ? "Hãy nhập họ tên đầy đủ của học viên đã có ca xác nhận hoặc hoàn thành với bạn."
                : "Có nhiều hồ sơ học viên phù hợp. Vui lòng mở hồ sơ tương ứng để đối chiếu.";
        var student = matches[0];
        var today = DateTime.Today;
        var plans = await db.Memberships
            .Where(m => m.MemberID == student.MemberID && m.Status == "Active" && m.Package!.IsPTPackage &&
                m.StartDate < today.AddDays(1) && m.EndDate >= today)
            .Select(m => new { m.Package!.PackageName, m.Package.TotalPTSessions, m.UsedPTSessions, m.EndDate })
            .ToListAsync(token);
        if (plans.Count == 0) return $"{student.Name} hiện không có gói kèm PT còn hiệu lực.";
        return $"{student.Name} · Số buổi còn lại theo gói\n" + string.Join("\n", plans.Select(p =>
            $"{p.PackageName}: còn {Math.Max(0, p.TotalPTSessions - p.UsedPTSessions)}/{p.TotalPTSessions} buổi PT · đến {p.EndDate:dd/MM/yyyy}"));
    }

    private static (DateTime From, DateTime To) StaffPeriod(string? period)
    {
        var today = DateTime.Today;
        var monday = today.AddDays(-(((int)today.DayOfWeek + 6) % 7));
        var month = new DateTime(today.Year, today.Month, 1);
        return period switch
        {
            "tomorrow" => (today.AddDays(1), today.AddDays(2)),
            "this_week" => (monday, monday.AddDays(7)),
            "last_week" => (monday.AddDays(-7), monday),
            "next_week" => (monday.AddDays(7), monday.AddDays(14)),
            "this_month" => (month, month.AddMonths(1)),
            "last_month" => (month.AddMonths(-1), month),
            _ => (today, today.AddDays(1))
        };
    }

    private static string FormatPeriod(DateTime from, DateTime to) =>
        to == from.AddDays(1) ? $"{from:dd/MM/yyyy}" : $"{from:dd/MM/yyyy} – {to.AddDays(-1):dd/MM/yyyy}";

    private static bool HasName(string question, string name) =>
        name.Length > 0 && Regex.IsMatch(question, $@"(?<!\w){Regex.Escape(name)}(?!\w)");

    private static string NormalizeStaffText(string text)
    {
        var decomposed = text.ToLowerInvariant().Replace('đ', 'd').Normalize(System.Text.NormalizationForm.FormD);
        var stripped = string.Concat(decomposed.Where(c => CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark));
        return Regex.Replace(stripped, @"\s+", " ").Trim();
    }
}
