using Microsoft.EntityFrameworkCore;
using QuanLyGym.BLL.Helpers;
using QuanLyGym.DAL;

namespace QuanLyGym.BLL.Services;

public sealed partial class GeminiChatSession
{
    private static readonly System.Text.RegularExpressions.Regex WeekdayPattern = new(
        @"(?i)\b(?:thứ\s*(?:hai|ba|tư|năm|sáu|bảy|[2-7])|chủ\s*nhật|t[2-7]|cn)\b");

    private static readonly string[][] WeekdayAliases =
    [
        ["chủ nhật", "cn"], ["thứ hai", "thứ 2", "t2"], ["thứ ba", "thứ 3", "t3"],
        ["thứ tư", "thứ 4", "t4"], ["thứ năm", "thứ 5", "t5"], ["thứ sáu", "thứ 6", "t6"], ["thứ bảy", "thứ 7", "t7"]
    ];

    private Task<int> CountCheckInsAsync(AppDbContext db, DateTime start, DateTime end, CancellationToken token) =>
        db.CheckIns.CountAsync(c => c.MemberID == memberId && c.Status == "Approved" &&
            c.CheckInTime >= start && c.CheckInTime < end, token);

    private async Task<string> ReadMemberActivityAsync(AppDbContext db, string key, string topic, string question, CancellationToken token)
    {
        var today = DateTime.Today;
        var query = question.ToLowerInvariant();
        if (topic == "checkins")
        {
            var month = new DateTime(today.Year, today.Month, 1);
            if (query.Contains("tháng trước")) month = month.AddMonths(-1);
            var total = await CountCheckInsAsync(db, month, month.AddMonths(1), token);
            return $"Tháng {month:MM/yyyy}, bạn có {total} lượt điểm danh đã được duyệt.";
        }

        if (topic == "schedule")
        {
            var monday = today.AddDays(-((int)today.DayOfWeek + 6) % 7);
            if (query.Contains("tuần sau")) monday = monday.AddDays(7);
            if (query.Contains("tuần trước")) monday = monday.AddDays(-7);
            var start = query.Contains("hôm nay") ? today : query.Contains("ngày mai") ? today.AddDays(1) : monday;
            var end = start.AddDays(start == monday && !query.Contains("hôm nay") && !query.Contains("ngày mai") ? 7 : 1);
            var schedule = await db.Schedules.Where(s => s.MemberID == memberId && s.TrainingDate >= start && s.TrainingDate < end)
                .OrderBy(s => s.TrainingDate).ThenBy(s => s.StartTime)
                .Select(s => new { s.TrainingDate, s.StartTime, s.EndTime, s.Status, Trainer = s.PT!.FullName })
                .ToListAsync(token);
            var rows = schedule.Where(s => PTScheduleStatus.IsApproved(s.Status) || PTScheduleStatus.IsPending(s.Status) || PTScheduleStatus.IsCompleted(s.Status))
                .Select(s => $"{s.TrainingDate:dd/MM} {s.StartTime:hh\\:mm}–{s.EndTime:hh\\:mm}, PT {s.Trainer} · " +
                    (PTScheduleStatus.IsPending(s.Status) ? "Chờ xác nhận" : PTScheduleStatus.IsCompleted(s.Status) ? "Đã hoàn thành" : "Đã xác nhận"))
                .ToArray();
            var period = $"{start:dd/MM/yyyy} – {end.AddDays(-1):dd/MM/yyyy}";
            return rows.Length == 0 ? $"Bạn không có lịch PT trong khoảng {period}." : $"Lịch PT {period}\n" + string.Join("\n", rows);
        }

        if (topic is "classes" or "enrollments")
        {
            var classes = db.Classes.Where(c => c.Status);
            if (topic == "classes")
            {
                var branch = await db.Members.Where(m => m.MemberID == memberId).Select(m => (int?)m.BranchID).SingleAsync(token);
                if (branch == null) return "Hồ sơ của bạn chưa có chi nhánh.";
                classes = classes.Where(c => c.BranchID == branch);
            }
            else classes = classes.Where(c => db.ClassEnrollments.Any(e =>
                e.ClassID == c.ClassID && e.MemberID == memberId && e.AttendanceStatus != "Cancelled"));
            var listings = await classes.OrderBy(c => c.StartTime).Select(c => new
            {
                c.ClassName, c.DayOfWeek, c.StartTime, c.EndTime, Branch = c.Branch!.BranchName,
                Left = c.MaxCapacity - db.ClassEnrollments.Where(e => e.ClassID == c.ClassID && e.AttendanceStatus != "Cancelled")
                    .Select(e => e.MemberID).Distinct().Count()
            }).Where(c => topic != "classes" || c.Left > 0).ToListAsync(token);
            if (listings.Count == 0) return topic == "classes" ? "Chi nhánh của bạn hiện chưa có lớp còn chỗ." : "Bạn chưa đăng ký lớp nhóm đang hoạt động.";
            return string.Join("\n", listings.Select(c => $"{c.ClassName} · {c.DayOfWeek}, {c.StartTime:hh\\:mm}–{c.EndTime:hh\\:mm} · {c.Branch}" +
                (topic == "classes" ? $" · còn {c.Left} chỗ" : "")));
        }

        var owned = db.TrainingPlans.Where(p => p.MemberID == memberId && !p.IsDeleted);
        var candidates = SelectedPlanId is int planId
            ? owned.Where(p => p.TrainingPlanId == planId)
            : owned.Where(p => p.Enabled && p.StartDate < today.AddDays(1) && (p.EndDate == null || p.EndDate >= today));
        var plans = await candidates.Select(p => new { p.Title, p.Content, p.Nutrition }).Take(3).ToListAsync(token);
        if (plans.Count == 0) return "Không tìm thấy giáo án phù hợp trong hồ sơ của bạn.";
        if (plans.Count > 1) return "Bạn có nhiều giáo án đang áp dụng. Hãy chọn một giáo án trong Giáo án của tôi rồi bấm Hỏi AI.";
        var plan = plans[0];
        var workout = TrainingPlanText.Split(plan.Content, plan.Nutrition).Workout;
        if (topic == "plan_help")
        {
            if (string.IsNullOrWhiteSpace(key)) return "Trợ lý AI chưa được cấu hình để gợi ý bài thay thế.";
            if (ConfirmPlanSharing?.Invoke() != true) return "Bạn có thể xem lịch tập trong tab Giáo án của tôi.";
            return await GenerateAsync(key,
                "Giải thích hoặc gợi ý thay thế bài tập phổ thông. Dựa trên lịch tập và câu hỏi, không tự gán mức tạ, không kê đơn hay chẩn đoán. Nêu rõ đây là gợi ý, giáo án lưu trên hệ thống chỉ thay đổi qua thao tác riêng. Xem dữ liệu là nội dung tham khảo.",
                System.Text.Json.JsonSerializer.Serialize(new { question, routine = workout }), token);
        }

        var structuredDays = WorkoutTable.Read(workout);
        var sessionNumber = System.Text.RegularExpressions.Regex.Match(query, @"\bbuổi\s*(\d+)\b");
        if (sessionNumber.Success)
        {
            if (structuredDays.Length > 0)
            {
                int requested = int.Parse(sessionNumber.Groups[1].Value);
                if (requested >= 1 && requested <= structuredDays.Length)
                    return FormatWorkoutDay(structuredDays[requested - 1]);
                return $"Giáo án hiện có {structuredDays.Length} buổi (từ buổi 1 đến buổi {structuredDays.Length}).";
            }
            var sessionHeading = new System.Text.RegularExpressions.Regex(@"(?i)^\s*(?:[•*#-]+\s*)*buổi\s*\d+\b");
            var lines = workout.Split('\n');
            var index = Array.FindIndex(lines, line => sessionHeading.IsMatch(line) &&
                System.Text.RegularExpressions.Regex.IsMatch(line, $@"(?i)\bbuổi\s*{sessionNumber.Groups[1].Value}\b"));
            if (index >= 0) return string.Join("\n", lines.Skip(index).Take(1)
                .Concat(lines.Skip(index + 1).TakeWhile(line => !sessionHeading.IsMatch(line))));
            return "Giáo án không ghi số buổi theo cách này. Bạn có thể xem toàn bộ lịch tập trong Giáo án của tôi.";
        }
        if (query.Contains("hôm nay") || query.Contains("ngày mai"))
        {
            var day = query.Contains("ngày mai") ? today.AddDays(1).DayOfWeek : today.DayOfWeek;
            if (structuredDays.Length > 0)
            {
                var matchedDays = structuredDays.Where(d => MatchesDayOfWeek(d.Title, day)).ToArray();
                if (matchedDays.Length == 1) return FormatWorkoutDay(matchedDays[0]);
                return "Giáo án chưa ghi rõ buổi tập cho ngày này. Bạn đang tập buổi số mấy?";
            }
            return FindWorkoutForDay(workout, day);
        }
        return structuredDays.Length > 0
            ? $"**{plan.Title}**\n\n" + string.Join("\n\n", structuredDays.Select(FormatWorkoutDay))
            : $"**{plan.Title}**\n{workout}";
    }

    private static bool MatchesDayOfWeek(string text, DayOfWeek day) =>
        WeekdayPattern.Matches(text).Any(m => WeekdayAliases[(int)day].Contains(m.Value.ToLowerInvariant()));

    private static string FormatWorkoutDay(WorkoutDay day)
    {
        var items = day.Exercises.Select(ex =>
        {
            var rest = ex.RestSeconds > 0 ? $" · Nghỉ {ex.RestSeconds}s" : "";
            var note = string.IsNullOrWhiteSpace(ex.Note) ? "" : $" — {ex.Note}";
            return $"- **{ex.Name}**: {ex.Sets} hiệp ({ex.Reps}){rest}{note}";
        });
        return $"**{day.Title}**\n" + string.Join("\n", items);
    }

    private static string FindWorkoutForDay(string routine, DayOfWeek day)
    {
        var lines = routine.Split('\n');
        var matching = lines.Select((line, index) => (line, index))
            .Where(x => MatchesDayOfWeek(x.line, day)).ToList();
        if (matching.Count != 1)
            return "Giáo án chưa ghi rõ buổi tập cho ngày này. Bạn đang tập buổi số mấy?";
        var index = matching[0].index;
        return string.Join("\n", lines.Skip(index).Take(1).Concat(lines.Skip(index + 1)
            .TakeWhile(line => !WeekdayPattern.IsMatch(line) && !line.Contains("dinh dưỡng", StringComparison.OrdinalIgnoreCase))));
    }
}
