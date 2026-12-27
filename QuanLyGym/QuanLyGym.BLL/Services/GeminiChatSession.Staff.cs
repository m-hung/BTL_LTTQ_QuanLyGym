using System.Globalization;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using QuanLyGym.BLL.Helpers;
using QuanLyGym.DAL;

namespace QuanLyGym.BLL.Services;

public sealed partial class GeminiChatSession
{
    private sealed record StaffIntent(string? Action, string? Period = null, string? Branch = null, int? Days = null,
        (DateTime From, DateTime To)? Range = null, int Limit = 10, bool Compare = false, Action<object>? Publish = null);

    private static bool RequestsAdminData(string q) =>
        Regex.IsMatch(q, @"\b(doanh thu|loi nhuan|thu nhap he thong|bao cao tai chinh|so lieu van hanh)\b");

    private async Task<string> ReplyAsStaffAsync(string question, string key, CancellationToken token)
    {
        using var db = OpenChatDb();
        if (!await db.Accounts.AnyAsync(a => a.AccountID == accountId && a.Status && a.Role == role, token))
            return "Vai trò trong phiên không khớp với tài khoản đang hoạt động. Vui lòng đăng nhập lại.";
        if (role == "PT" && !await db.PTs.AnyAsync(p => p.PTID == TrainerId && p.AccountID == accountId && p.Status, token))
            return "Không xác minh được hồ sơ PT của phiên này. Vui lòng đăng nhập lại.";

        var q = NormalizeStaffText(question);
        var intent = MatchStaffIntent(q);
        if (role == "Admin" && intent.Action == "class_fill" && q.Contains("cao diem"))
        {
            var fill = await ReadAdminMetricsAsync(db,intent,q,key,token);
            var peaks = await ReadAdminMetricsAsync(db,intent with { Action = "checkin_peaks" },q,key,token);
            return fill + "\n\n" + peaks;
        }

        return (role, intent.Action) switch
        {
            ("Admin", "member_membership") => (await ReadAdminMemberMembershipAsync(db, null, question, token)).Local,
            ("Admin", "branch_revenue" or "expiring_members" or "popular_packages" or "equipment_alerts" or "incidents" or "pt_load" or "pt_cancellations" or "class_fill" or "checkin_peaks" or "operations_summary") =>
                await ReadAdminMetricsAsync(db, intent, q, key, token),
            ("PT", "class_schedule" or "open_windows") => await ReadTrainerCalendarAsync(db, intent, token),
            ("PT", "teaching_schedule") => await ReadTeachingScheduleAsync(db, intent.Period, token),
            ("PT", "remaining_sessions") => await ReadStudentSessionsAsync(db, q, token),
            _ => role == "Admin"
                ? "Trợ lý Admin hỗ trợ doanh thu, gói tập hội viên (theo mã HV, tên hoặc SĐT), gói bán chạy, thiết bị, sự cố, tải lịch PT, lớp nhóm và lưu lượng check-in. Ví dụ: AI Tóm tắt vận hành hôm nay."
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
            if (q.Contains("lop") && (q.Contains("it hoc vien") || q.Contains("lap day"))) return new StaffIntent("class_fill", period);
            if (q.Contains("cao diem")) return new StaffIntent("checkin_peaks", period);
            if (q.Contains("het han"))
            {
                var days = Regex.Match(q, @"\b(\d{1,3}) ngay\b");
                return new StaffIntent("expiring_members", Days: days.Success ? int.Parse(days.Groups[1].Value) : null);
            }
            if (q.Contains("doanh thu")) return new StaffIntent("branch_revenue", period);
            if (Regex.IsMatch(q, @"\bhv[-_ ]*\d+\b") || (q.Contains("goi") && (q.Contains("dang dung") || q.Contains("cua hoi vien") || q.Contains("cua hv"))))
                return new StaffIntent("member_membership");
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
        string? rawBranch = intent.Branch;
        if (rawBranch != null && Regex.IsMatch(NormalizeStaffText(rawBranch), @"^(toan he thong|he thong|tat ca(\s+chi nhanh|\s+co so)?|all|chung)$"))
            rawBranch = null;
        var branches = await db.Branches.Select(b => new { b.BranchID, b.BranchName }).ReadCompleteAsync(token);
        var named = branches.Where(b =>
            HasName(question, NormalizeStaffText(b.BranchName)) ||
            HasName(question, Regex.Replace(NormalizeStaffText(b.BranchName), @"^(quanlygym|gymfit|chi nhanh)\s+", "")) ||
            (rawBranch != null && NormalizeStaffText(b.BranchName) == NormalizeStaffText(rawBranch)))
            .ToList();
        if (named.Count == 0 && rawBranch != null)
            named = branches.Where(b => HasName(NormalizeStaffText(b.BranchName), NormalizeStaffText(rawBranch))).ToList();
        if (named.Count > 1) return "Bạn muốn xem chi nhánh nào? Hãy nhập một tên chi nhánh cụ thể.";
        if (named.Count == 0 && (rawBranch != null || Regex.IsMatch(question, @"\b(?:quan|co so)\s+\d+\b|\b(?:tai|o|cua) chi nhanh\b(?! (?:nao|bat ky))")))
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
            var active = query.Where(m =>
                (m.Status == "Đang hoạt động" || m.Status == "Active" || m.Status == "Hoạt động" || m.Status == "Hoáº¡t Ä‘á»™ng") &&
                m.StartDate < start.AddDays(1) && m.EndDate >= start && m.EndDate < end);
            int members = await active.Select(m => m.MemberID).Distinct().CountAsync(token);
            int registrations = await active.CountAsync(token);
            intent.Publish?.Invoke(new { scope, start, endExclusive=end, members, registrations });
            var details = registrations == 0 ? [] : await active.OrderBy(m => m.EndDate).ThenBy(m => m.MembershipID)
                .Take(Math.Min(intent.Limit, 10))
                .Select(m => new { Member = m.Member!.FullName, Package = m.Package!.PackageName, Branch = m.Branch!.BranchName, m.EndDate })
                .ToListAsync(token);
            string list = details.Count == 0 ? "" : "\n" + string.Join("\n", details.Select(d =>
                $"- {d.Member} · {d.Package}" + (branch == null && d.Branch != null ? $" ({d.Branch})" : "") + $" · hết hạn {d.EndDate:dd/MM/yyyy}"));
            return $"{scope} · {FormatPeriod(start, end)}\n{members} hội viên có gói sắp hết hạn ({registrations} lượt đăng ký)." + list;
        }

        var (from, to) = intent.Range ?? StaffPeriod(intent.Period ?? "this_month");
        var revenue = await query
            .Where(m => (m.RegisterDate == default ? m.CreatedAt : m.RegisterDate) >= from &&
                        (m.RegisterDate == default ? m.CreatedAt : m.RegisterDate) < to)
            .GroupBy(m => m.BranchID)
            .Select(group => new { BranchId = group.Key, Amount = group.Sum(m => m.PriceAtPurchase > 0 ? m.PriceAtPurchase : m.Price) })
            .OrderByDescending(x => x.Amount).ThenBy(x => x.BranchId).ReadCompleteAsync(token);
        var heading = $"Giá trị đăng ký gói (không phải xác nhận thanh toán) · {scope} · {FormatPeriod(from, to)}";
        if (revenue.Count == 0 && !intent.Compare) return heading + "\nKhông có lượt đăng ký gói trong kỳ.";
        var rows = revenue.Select(r => $"{branches.FirstOrDefault(b => b.BranchID == r.BranchId)?.BranchName ?? "Chưa gán chi nhánh"}: {r.Amount:#,##0.##} VNĐ");
        string result = heading + "\n" + (revenue.Count == 0 ? "Không có lượt đăng ký gói trong kỳ." : string.Join("\n", rows));
        if (!intent.Compare)
        {
            intent.Publish?.Invoke(new { scope, from, endExclusive=to, unit="VNĐ", metric="Giá trị đăng ký",
                rows = revenue.Take(20).Select(r => new { branch=branches.FirstOrDefault(b => b.BranchID == r.BranchId)?.BranchName,r.Amount }) });
            return result;
        }
        if (from.Day != 1 || to != from.AddMonths(1)) return result + "\nCần chọn một tháng đầy đủ để so sánh.";
        var previous = from.AddMonths(-1);
        var prior = await query.Where(m => (m.RegisterDate == default ? m.CreatedAt : m.RegisterDate) >= previous &&
            (m.RegisterDate == default ? m.CreatedAt : m.RegisterDate) < from)
            .SumAsync(m => m.PriceAtPurchase > 0 ? m.PriceAtPurchase : m.Price, token);
        var total = revenue.Sum(r => r.Amount);
        intent.Publish?.Invoke(new { scope, from, endExclusive=to, total, previous, prior, delta=total-prior, unit="VNĐ" });
        return result + $"\nTổng {scope}: {total:#,##0.##} VNĐ · tháng {previous:MM/yyyy}: {prior:#,##0.##} VNĐ · chênh lệch {total-prior:+#,##0.##;-#,##0.##;0} VNĐ";
    }

    private async Task<string> ReadTeachingScheduleAsync(AppDbContext db, string? period, CancellationToken token)
    {
        var (from, to) = StaffPeriod(period);
        var schedules = await db.Schedules.Where(s => s.PTID == TrainerId && s.TrainingDate >= from && s.TrainingDate < to)
            .OrderBy(s => s.TrainingDate).ThenBy(s => s.StartTime)
            .Select(s => new { s.TrainingDate, s.StartTime, s.EndTime, s.Status, Student = s.Member!.FullName, Room = s.Room!.RoomName })
            .ReadCompleteAsync(token);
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
            .Select(s => new { s.MemberID, s.Status, Name = s.Member!.FullName }).Distinct().ReadCompleteAsync(token, 10000);
        var valid = scheduled.Where(s => PTScheduleStatus.IsApproved(s.Status) || PTScheduleStatus.IsCompleted(s.Status))
            .DistinctBy(s => s.MemberID).ToList();
        var matches = valid.Where(s => HasName(question, NormalizeStaffText(s.Name))).ToList();
        if (matches.Count == 0)
        {
            matches = valid.Where(s => NormalizeStaffText(s.Name).Split(' ', StringSplitOptions.RemoveEmptyEntries)
                .Where(w => w.Length >= 2 && !w.StartsWith('(') && w is not ("hoc" or "vien" or "ban" or "con" or "may" or "bao" or "nhieu" or "buoi" or "pt"))
                .Any(w => HasName(question, w))).ToList();
        }
        if (matches.Count != 1)
            return matches.Count == 0
                ? "Hãy nhập họ tên đầy đủ của học viên đã có ca xác nhận hoặc hoàn thành với bạn."
                : "Có nhiều hồ sơ học viên phù hợp. Vui lòng mở hồ sơ tương ứng để đối chiếu.";
        var student = matches[0];
        var today = DateTime.Today;
        var plans = await db.Memberships
            .Where(m => m.MemberID == student.MemberID &&
                (m.Status == "Đang hoạt động" || m.Status == "Active" || m.Status == "Hoạt động" || m.Status == "Hoáº¡t Ä‘á»™ng") &&
                m.Package!.IsPTPackage && m.StartDate < today.AddDays(1) && m.EndDate >= today)
            .Select(m => new { m.Package!.PackageName, m.Package.TotalPTSessions, m.UsedPTSessions, m.EndDate })
            .ReadCompleteAsync(token);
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
