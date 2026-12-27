using static QuanLyGym.BLL.Services.GeminiClient;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using QuanLyGym.BLL.Helpers;
using QuanLyGym.BLL.Services.PT;
using QuanLyGym.DAL;
using QuanLyGym.DAL.Entities;

namespace QuanLyGym.BLL.Services;

public sealed partial class GeminiChatSession
{
    private sealed record StudentMeasurement(DateTime Date, decimal Weight, decimal Muscle, decimal Fat, string Note);
    private sealed record StudentBalance(string Package, int Remaining, DateTime EndDate);
    private sealed record StudentPlan(string Title, string Content);
    private sealed record StudentSnapshot(string Name, StudentMeasurement[] Measurements,
        StudentBalance[] Balances, StudentPlan[] Plans, int Completed, DateTime? LastSession);

    private async Task<string> ReadTrainerCalendarAsync(AppDbContext db, StaffIntent intent, CancellationToken token)
    {
        var (from, to) = intent.Range ?? StaffPeriod(intent.Period ?? "this_week");
        if ((to - from).Days > 7) return "Hãy chọn một ngày hoặc một tuần để xem lịch lớp và khoảng chưa có lịch.";
        var classes = await db.Classes.Where(c => c.PTID == TrainerId && c.Status)
            .Select(c => new { c.ClassName, c.DayOfWeek, c.StartTime, c.EndTime }).ReadCompleteAsync(token);
        var days = Enumerable.Range(0, (to - from).Days).Select(offset => from.AddDays(offset)).ToArray();
        if (intent.Action == "class_schedule")
        {
            var rows = days.SelectMany(day => classes.Where(c => PTGroupClassService.IsScheduledOnDate(c.DayOfWeek, day))
                .OrderBy(c => c.StartTime).Select(c => $"{day:dd/MM} · {Clock(c.StartTime)}–{Clock(c.EndTime)} · {c.ClassName}"));
            var entries = rows.ToArray();
            return $"Lớp phụ trách · {FormatPeriod(from, to)}\n" +
                (entries.Length == 0 ? "Không có lớp trong khoảng này." : string.Join("\n", entries));
        }

        var branch = await db.PTs.Where(p => p.PTID == TrainerId && p.Branch != null && p.Branch.Status)
            .Select(p => new { p.Branch!.BranchName, p.Branch.OpenTime, p.Branch.CloseTime }).FirstOrDefaultAsync(token);
        if (branch == null || branch.CloseTime <= branch.OpenTime)
            return "Chưa có giờ mở cửa phù hợp cho chi nhánh của bạn để tính khoảng chưa có lịch.";
        var bookings = await db.Schedules.Where(s => s.PTID == TrainerId && s.TrainingDate >= from && s.TrainingDate < to)
            .Select(s => new { s.TrainingDate, s.StartTime, s.EndTime, s.Status }).ReadCompleteAsync(token);
        var now = DateTime.Now;
        var lines = new List<string>();
        foreach (var day in days.Where(d => d >= now.Date))
        {
            var occupied = bookings.Where(b => b.TrainingDate.Date == day && !PTScheduleStatus.IsCancelled(b.Status))
                .Select(b => (Start: b.StartTime, End: b.EndTime))
                .Concat(classes.Where(c => PTGroupClassService.IsScheduledOnDate(c.DayOfWeek, day))
                    .Select(c => (Start: c.StartTime, End: c.EndTime))).OrderBy(slot => slot.Start);
            var beginning = day == now.Date && now.TimeOfDay > branch.OpenTime ? now.TimeOfDay : branch.OpenTime;
            var gaps = new List<string>();
            foreach (var slot in occupied)
            {
                if (slot.Start >= branch.CloseTime) break;
                if (slot.End <= beginning) continue;
                if (slot.Start - beginning >= TimeSpan.FromMinutes(30)) gaps.Add($"{Clock(beginning)}–{Clock(slot.Start)}");
                if (slot.End > beginning) beginning = slot.End;
            }
            if (branch.CloseTime - beginning >= TimeSpan.FromMinutes(30)) gaps.Add($"{Clock(beginning)}–{Clock(branch.CloseTime)}");
            if (gaps.Count > 0) lines.Add($"{day:dd/MM}: {string.Join(", ", gaps)}");
        }

        return $"Khoảng chưa có lịch từ 30 phút · {branch.BranchName} · {FormatPeriod(from, to)}\n" +
            "Tính theo giờ mở cửa và lịch đã ghi nhận, PT cần tự xác nhận khả năng nhận ca.\n" +
            (lines.Count == 0 ? "Không thấy khoảng phù hợp." : string.Join("\n", lines));
    }

    private static string Clock(TimeSpan time) => time.ToString(@"hh\:mm");

    private async Task RequireTrainerStudentAsync(AppDbContext db, int studentId, CancellationToken token)
    {
        bool isTrainer = role == "PT" && await db.PTs.AnyAsync(p => p.PTID == TrainerId && p.AccountID == accountId &&
            p.Status && p.Account!.Status && p.Account.Role == "PT", token);
        if (!isTrainer) throw new InvalidOperationException("Không xác minh được tài khoản PT.");
        var statuses = await db.Schedules.Where(s => s.PTID == TrainerId && s.MemberID == studentId)
            .Select(s => s.Status).Distinct().ToListAsync(token);
        if (!statuses.Any(s => PTScheduleStatus.IsApproved(s) || PTScheduleStatus.IsCompleted(s)))
            throw new InvalidOperationException("Chỉ xem và soạn giáo án cho học viên có ca đã xác nhận hoặc hoàn thành với bạn.");
    }

    private async Task<StudentSnapshot> ReadTrainerStudentAsync(int studentId, CancellationToken token)
    {
        using var db = OpenChatDb();
        await RequireTrainerStudentAsync(db, studentId, token);
        var today = DateTime.Today;
        var name = await db.Members.Where(m => m.MemberID == studentId).Select(m => m.FullName).SingleAsync(token);
        var measurements = await db.Progresses.Where(p => p.MemberID == studentId)
            .OrderByDescending(p => p.RecordDate).ThenByDescending(p => p.ProgressID).Take(5)
            .Select(p => new StudentMeasurement(p.RecordDate, p.Weight, p.MuscleMass, p.BodyFat, p.Note)).ToArrayAsync(token);
        var balances = await db.Memberships.Where(m => m.MemberID == studentId &&
                (m.Status == "Đang hoạt động" || m.Status == "Active" || m.Status == "Hoạt động" || m.Status == "Hoáº¡t Ä‘á»™ng") &&
                m.StartDate < today.AddDays(1) && m.EndDate >= today && m.Package!.IsPTPackage)
            .Select(m => new StudentBalance(m.Package!.PackageName, Math.Max(0, m.Package.TotalPTSessions - m.UsedPTSessions), m.EndDate))
            .ToArrayAsync(token);
        var plans = await db.TrainingPlans.Where(p => p.MemberID == studentId && !p.IsDeleted && p.Enabled &&
                p.StartDate < today.AddDays(1) && (p.EndDate == null || p.EndDate >= today))
            .OrderByDescending(p => p.StartDate).ThenByDescending(p => p.TrainingPlanId).Take(3)
            .Select(p => new StudentPlan(p.Title, p.Content)).ToArrayAsync(token);
        var sessions = await db.Schedules.Where(s => s.PTID == TrainerId && s.MemberID == studentId && s.TrainingDate < today.AddDays(1))
            .Select(s => new { s.TrainingDate, s.Status }).ToListAsync(token);
        var completed = sessions.Where(s => PTScheduleStatus.IsCompleted(s.Status)).ToList();
        return new StudentSnapshot(name, measurements, balances, plans, completed.Count,
            completed.Select(s => (DateTime?)s.TrainingDate).Max());
    }

    public async Task<string> SummarizeTrainerStudentAsync(int studentId, bool useOnlineAi, CancellationToken token)
    {
        var data = await ReadTrainerStudentAsync(studentId, token);
        var latest = data.Measurements.FirstOrDefault();
        var first = data.Measurements.LastOrDefault();
        var facts = new List<string> { data.Name };
        if (latest == null) facts.Add("Chưa có bản ghi InBody.");
        else facts.Add($"InBody {latest.Date:dd/MM/yyyy}: {latest.Weight} kg · cơ {latest.Muscle} kg · mỡ {latest.Fat}%.");
        var changes = first != null && latest != null && data.Measurements.Length > 1
            ? new[] { latest.Weight - first.Weight, latest.Muscle - first.Muscle, latest.Fat - first.Fat } : null;
        if (changes != null)
            facts.Add($"So với {first!.Date:dd/MM/yyyy}: cân nặng {changes[0]:+0.##;-0.##;0} kg · cơ {changes[1]:+0.##;-0.##;0} kg · mỡ {changes[2]:+0.##;-0.##;0} điểm phần trăm.");
        facts.Add(data.Balances.Length == 0 ? "Chưa có gói PT còn hiệu lực." :
            string.Join("\n", data.Balances.Select(b => $"{b.Package}: còn {b.Remaining} buổi đến {b.EndDate:dd/MM/yyyy}.")));
        facts.Add($"Đã hoàn thành {data.Completed} ca với bạn" + (data.LastSession is DateTime last ? $" · gần nhất {last:dd/MM/yyyy}." : "."));
        facts.Add(data.Plans.Length == 0 ? "Chưa có giáo án đang áp dụng." : "Đang áp dụng: " +
            string.Join(", ", data.Plans.Select(p => p.Title)) + ".");
        var notes = data.Measurements.Where(m => !string.IsNullOrWhiteSpace(m.Note)).Select(m => $"{m.Date:dd/MM/yyyy} · {m.Note}").Take(3).ToArray();
        facts.Add(notes.Length == 0 ? "Chưa có ghi chú trong các lần đo đã đọc." : "Ghi chú đã lưu\n" + string.Join("\n", notes));

        string guidance = "Hỏi lại học viên về mức mệt, đau hoặc khó chịu trước buổi. Dùng buổi khởi động để kiểm tra kỹ thuật và chọn mức tải theo biểu hiện thực tế.";
        var key = Environment.GetEnvironmentVariable("GEMINI_API_KEY");
        if (useOnlineAi && !string.IsNullOrWhiteSpace(key))
        {
            try
            {
                var proposed = await GenerateAsync(key,
                    "Viết tối đa ba câu tiếng Việt để PT chuẩn bị buổi tập. Dựa trên mức thay đổi cân nặng, cơ, mỡ và số buổi hoàn thành. Không suy đoán chấn thương, kê mức tạ hoặc chẩn đoán. Chỉ nêu điều cần hỏi lại học viên và cách PT kiểm tra khả năng chịu tải.",
                    JsonSerializer.Serialize(new { changes, data.Completed, remaining = data.Balances.Sum(b => b.Remaining) }), token);
                if (!string.IsNullOrWhiteSpace(proposed)) guidance = proposed;
            }
            catch (HttpRequestException)
            {
                guidance += "\n(Chưa kết nối được Trợ lý AI trực tuyến, đang hiển thị gợi ý tiêu chuẩn.)";
            }
            catch (OperationCanceledException) when (!token.IsCancellationRequested)
            {
                guidance += "\n(Trợ lý AI phản hồi quá chậm, đang hiển thị gợi ý tiêu chuẩn.)";
            }
            catch (InvalidOperationException)
            {
                guidance += "\n(Chưa nhận được diễn giải AI trực tuyến, đang hiển thị gợi ý tiêu chuẩn.)";
            }
            catch (JsonException)
            {
                guidance += "\n(Chưa nhận được diễn giải AI trực tuyến, đang hiển thị gợi ý tiêu chuẩn.)";
            }
        }
        return string.Join("\n\n", facts) + "\n\nĐề xuất trước buổi\n" + guidance;
    }

    public async Task<TrainingPlanDraft> DraftTrainerPlanAsync(int studentId, string brief, CancellationToken token)
    {
        if (string.IsNullOrWhiteSpace(brief)) throw new InvalidOperationException("Hãy nhập yêu cầu chuyên môn.");
        var data = await ReadTrainerStudentAsync(studentId, token);
        var latest = data.Measurements.FirstOrDefault();
        return await GenerateWorkoutDraftAsync(new { request = brief,
            latest = latest == null ? null : new { latest.Weight, latest.Muscle, latest.Fat } }, token);
    }

    public async Task<int> SaveTrainerPlanAsync(int studentId, string title, string goal, string content, string nutrition, CancellationToken token)
    {
        using var db = OpenChatDb();
        await RequireTrainerStudentAsync(db, studentId, token);
        if (string.IsNullOrWhiteSpace(title) || title.Length > 200 || string.IsNullOrWhiteSpace(goal) || goal.Length > 200 ||
            WorkoutTable.Read(content).Length == 0 || string.IsNullOrWhiteSpace(nutrition))
            throw new InvalidOperationException("Hãy điền tên, mục tiêu, lịch tập hợp lệ và dinh dưỡng.");
        var today = DateTime.Today;
        if (!await db.Memberships.AnyAsync(m => m.MemberID == studentId && (m.Status == "Đang hoạt động" || m.Status == "Active") && m.Package!.IsPTPackage &&
            m.Package.TotalPTSessions > 0 && m.StartDate < today.AddDays(1) && m.EndDate >= today, token))
            throw new InvalidOperationException("Học viên cần có gói tập kèm PT còn hiệu lực để nhận giáo án.");
        var plan = new TrainingPlan
        {
            MemberID = studentId, PTID = TrainerId, Source = "HLV", Title = title.Trim(), Goal = goal.Trim(),
            Content = content, Nutrition = nutrition.Trim(), StartDate = today, Enabled = true,
        };
        int recipient = await db.Members.Where(m => m.MemberID == studentId).Select(m => m.AccountID).SingleAsync(token);
        db.TrainingPlans.Add(plan);
        db.Notifications.Add(new Notification
        {
            AccountID = recipient, Title = "PT đã giao giáo án", Content = plan.Title
        });
        await db.SaveChangesAsync(token);
        return plan.TrainingPlanId;
    }
}
