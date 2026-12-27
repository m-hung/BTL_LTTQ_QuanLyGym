using static QuanLyGym.BLL.Services.GeminiClient;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using QuanLyGym.DAL;

namespace QuanLyGym.BLL.Services;

public sealed partial class GeminiChatSession(string role, int accountId, int memberId = 0)
{
    private readonly Queue<(string Question, string Answer)> history = new();
    internal Func<string, GeminiClient> ClientFactory { get; init; } = key => new GeminiClient(key);

    private int trainer;
    private bool? online;
    public string? LastMode { get; private set; }
    public Func<bool>? ConfirmOnline { get; set; }
    public int TrainerId
    {
        get => trainer;
        set { if (trainer != value) Clear(); trainer = value; }
    }
    public int? SelectedPlanId { get; set; }
    public Func<bool>? ConfirmPlanSharing { get; set; }

    public void Clear()
    {
        LastMode = null;
        online = null;
        history.Clear();
        chat.Clear();
        lastStudent = null;
        lastAdminMember = null;
    }

    public async Task<string> ReplyAsync(string question, CancellationToken token)
    {
        LastMode = null;
        if (accountId <= 0 || role is not ("Member" or "Admin" or "PT"))
            return "Vui lòng đăng nhập lại để mở trợ lý.";
        var key = Environment.GetEnvironmentVariable("GEMINI_API_KEY") ?? string.Empty;
        try
        {
            using var auth = OpenChatDb();
            if (!await AuthorizedAsync(auth, token)) return "Phiên đăng nhập không hợp lệ.";
            if (question.Length > 4000 || ChatOrchestrator.Blocked(question))
                return "Vui lòng gửi câu hỏi ngắn, không chứa bí mật hoặc yêu cầu vượt quyền.";
            if (role == "PT" && RequestsAdminData(NormalizeStaffText(question)))
                return "Tài khoản PT chỉ tra cứu lịch dạy và học viên mình phụ trách.";
            var mode = "Tra cứu cơ bản";
            if (!string.IsNullOrWhiteSpace(key) && (online ??= ConfirmOnline?.Invoke() ?? true))
            {
                try
                {
                    var reply = await chat.Run(role, question, SelectedPlanId.HasValue, ClientFactory(key),
                        (tool,args,ct) => ExecuteAsync(tool,args,question,ct), ProgressChanged, token);
                    token.ThrowIfCancellationRequested();
                    LastMode = chat.UsedFallback ? "Tra cứu cục bộ" : "Gemini trực tuyến";
                    return reply;
                }
                catch (InvalidDataException e) { mode += $" ({e.Message})"; }
            }
            LastMode = "Tra cứu cơ bản";
            return mode + "\n" + await LocalReplyAsync(question,token);
        }
        catch (ChatQueryLimitException ex) { return ex.Message; }
        catch (NotSupportedException) { return UnsupportedScopeMessage(); }
        catch (UnauthorizedAccessException)
        {
            try
            {
                using var checkDb = OpenChatDb();
                if (!await AuthorizedAsync(checkDb, token))
                    return "Phiên đăng nhập đã hết hiệu lực. Vui lòng đăng nhập lại.";
            }
            catch (OperationCanceledException) when (token.IsCancellationRequested) { throw; }
            catch { return "Không xác minh được phiên đăng nhập hiện tại. Vui lòng thử lại."; }
            return UnsupportedScopeMessage();
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { throw; }
        catch (Exception) { return "Không đọc được dữ liệu hoặc dịch vụ tạm thời gián đoạn. Hãy thử lại."; }
    }

    private string UnsupportedScopeMessage() => role switch
    {
        "Admin" => "Trợ lý AI hiện chưa hỗ trợ tra cứu hoặc thao tác mục này trên khung chat. Bạn có thể hỏi về doanh thu, gói tập của hội viên (theo mã HV, tên hoặc SĐT), hội viên sắp hết hạn, gói bán chạy, thiết bị, sự cố, lịch PT, lớp nhóm hoặc check-in.",
        "PT" => "Tài khoản PT chỉ hỗ trợ tra cứu lịch dạy, lớp phụ trách, khung giờ trống và thông tin học viên đã có ca dạy hợp lệ với bạn.",
        _ => "Trợ lý Hội viên chỉ hỗ trợ tra cứu gói tập, lịch tập, điểm danh, InBody, giáo án của chính bạn và thông tin dịch vụ chung của phòng tập."
    };

    private async Task<string> LocalReplyAsync(string question,CancellationToken token)
    {
        const string key = "";
        var local = new ChatbotBLL { OpenChatDb = OpenChatDb };
        if (role is "Admin" or "PT") return await ReplyAsStaffAsync(question,key,token);
        try
        {
            string topic;
            {
                var q = question.ToLowerInvariant();
                var plain = NormalizeStaffText(q);
                if (plain.Contains("gia han") || (plain.Contains("goi minh") && plain.Contains("buoi") && plain.Contains("han"))) topic = "membership";
                else if (plain.Contains("inbody")) topic = "inbody";
                else if (q.Contains("check-in") || plain.Contains("check in") || plain.Contains("diem danh") || plain.Contains("di tap may buoi")) topic = "checkins";
                else if (plain.Contains("lop") && (plain.Contains("con cho") || plain.Contains("chi nhanh"))) topic = "classes";
                else if (plain.Contains("lop") && plain.Contains("dang ky")) topic = "enrollments";
                else if (plain.Contains("giao an") || plain.Contains("lo trinh") || (SelectedPlanId.HasValue && (plain.Contains("tap gi") || plain.Contains("dinh duong") || plain.Contains("thuc don") || plain.Contains("che do an") || plain.Contains("an uong") || System.Text.RegularExpressions.Regex.IsMatch(plain, @"\bbuoi\s+\d+\b")))) topic = "training_plan";
                else if (plain.Contains("lich") && (plain.Contains("pt") || plain.Contains("tuan"))) topic = "schedule";
                else if (plain.Contains("goi cua") || plain.Contains("goi tap cua") || plain.Contains("goi minh") ||
                    plain.Contains("het han") || plain.Contains("con bao nhieu buoi") || plain.Contains("con may buoi") ||
                    (history.LastOrDefault().Answer == MembershipContext && (plain.Contains("chi nhanh") || plain.Contains("con lai"))))
                    topic = plain.Contains("chi nhanh") || plain.Contains("o dau") ? "member_branch" :
                        plain.Contains("het han") || plain.Contains("thoi han") ? "member_expiry" :
                        plain.Contains("buoi") ? "member_sessions" : "membership";
                else if (SelectedPlanId.HasValue) topic = "plan_help";
                else return await local.ProcessUserMessageAsync(question,token);
            }
            using var db = OpenChatDb();
            if (role == "Member" && !await db.Members.AnyAsync(m => m.MemberID == memberId && m.AccountID == accountId, token))
                return "Không tìm thấy hồ sơ hội viên trong phiên hiện tại. Vui lòng đăng nhập lại.";
            string answer;
            string remembered;
            if (topic is "membership" or "member_branch" or "member_expiry" or "member_sessions" or "member_name")
            {
                answer = role == "Member" ? await ReadMembershipAsync(db, topic, question, token) : "Chức năng này dành cho tài khoản hội viên.";
                remembered = MembershipContext;
            }
            else if (topic is "schedule" or "enrollments" or "classes" or "checkins" or "training_plan" or "plan_help")
            {
                answer = role == "Member" ? await ReadMemberActivityAsync(db, key, topic, question, token)
                    : "Chức năng này dành cho tài khoản hội viên.";
                remembered = $"Đã xử lý yêu cầu cá nhân ({topic}).";
            }
            else if (topic == "inbody")
            {
                answer = "Trợ lý chỉ hỗ trợ xem lần đo gần nhất của chính tài khoản hội viên.";
                if (role == "Member")
                {
                    var measurements = await db.Progresses.Where(p => p.MemberID == memberId)
                        .OrderByDescending(p => p.RecordDate).ThenByDescending(p => p.ProgressID)
                        .Select(p => new { p.RecordDate, p.Weight, p.BMI, p.BodyFat, p.MuscleMass }).Take(5).ToListAsync(token);
                    if (measurements.Count == 0) answer = "Bạn chưa có bản ghi InBody.";
                    else
                    {
                        var rows = measurements.Select(p => $"{p.RecordDate:dd/MM/yyyy}: {p.Weight} kg, BMI {p.BMI}, mỡ {p.BodyFat}%, cơ {p.MuscleMass} kg");
                        var q = question.ToLowerInvariant();
                        bool compare = q.Contains("so sánh") || q.Contains("tiến độ") || q.Contains("lịch sử") || q.Contains("các lần");
                        answer = compare ? string.Join("\n", rows.Reverse()) : rows.First();
                        if (compare && measurements.Count > 1)
                        {
                            var first = measurements[^1]; var last = measurements[0];
                            var sessions = await CountCheckInsAsync(db, first.RecordDate.Date, last.RecordDate.Date.AddDays(1), token);
                            answer += $"\nThay đổi từ lần đầu đến lần cuối: cân nặng {last.Weight-first.Weight:+0.##;-0.##;0} kg, cơ {last.MuscleMass-first.MuscleMass:+0.##;-0.##;0} kg, mỡ {last.BodyFat-first.BodyFat:+0.##;-0.##;0} điểm %. Điểm danh đã duyệt trong khoảng này: {sessions}.";
                        }
                    }
                }
                remembered = "Đã xử lý yêu cầu InBody trên máy.";
            }
            else return await local.ProcessUserMessageAsync(question,token);
            token.ThrowIfCancellationRequested();
            history.Enqueue((question, remembered));
            if (history.Count > 6) history.Dequeue();
            return answer;
        }
        catch (HttpRequestException ex) when (ex.StatusCode == System.Net.HttpStatusCode.NotFound)
        {
            return "Trợ lý AI chưa có mô hình khả dụng. Vui lòng liên hệ quản trị viên để kiểm tra cấu hình.";
        }
        catch (HttpRequestException ex)
        {
            return $"Không kết nối được với Trợ lý AI ({ex.StatusCode?.ToString() ?? "lỗi mạng"}). Hãy kiểm tra cấu hình hoặc thử lại.";
        }
        catch (OperationCanceledException) when (!token.IsCancellationRequested)
        {
            return "Trợ lý AI phản hồi quá chậm. Bạn hãy thử lại.";
        }
        catch (Microsoft.Data.SqlClient.SqlException)
        {
            return "Chưa đọc được dữ liệu SQL Server. Bạn hãy thử lại sau.";
        }
    }

    private const string MembershipContext = "Đã tra cứu gói đăng ký cá nhân của hội viên.";

    private async Task<string> ReadMembershipAsync(AppDbContext db, string topic, string question, CancellationToken token)
    {
        var registration = await Memberships(db, memberId).ReadCompleteAsync(token);
        var today = DateTime.Today;
        var current = registration.Where(p => p.StartDate.Date <= today && p.EndDate.Date >= today).ToList();
        var named = registration.Where(p => p.PackageName.Length > 0 &&
            question.Contains(p.PackageName, StringComparison.CurrentCultureIgnoreCase)).ToList();
        if (named.Count > 0) registration = named;
        else if (current.Count > 0) registration = current;
        if (topic == "member_sessions")
        {
            var ptPackages = registration.Where(p => p.IsPTPackage).ToList();
            if (ptPackages.Count > 0) registration = ptPackages;
        }
        if (registration.Count == 0)
            return "Tài khoản của bạn chưa có gói tập nào được ghi nhận ở trạng thái Active.";

        return string.Join("\n\n", registration.Select(p => (registration.Count > 1 && topic != "membership" ? $"**{p.PackageName}**\n" : "") + FormatPackage(p.PackageName, p.BranchName, p.StartDate, p.EndDate, p.IsPTPackage, p.TotalPTSessions, p.UsedPTSessions)));

        string FormatPackage(string name, string? branchName, DateTime start, DateTime end, bool isPt, int total, int used)
        {
            var branch = branchName ?? "Chưa ghi nhận chi nhánh cho đăng ký này";
            if (topic == "member_branch")
            return branchName == null ? branch + "." : $"Bạn đã đăng ký tại {branch}.";
            if (topic == "member_name")
            return $"Gói của bạn là {name}.";
            if (topic == "member_expiry")
            return end.Date < DateTime.Today
                ? $"Gói của bạn đã hết hạn ngày {end:dd/MM/yyyy}."
                : $"Gói của bạn hết hạn ngày {end:dd/MM/yyyy}.";

            var dates = $"Từ {start:dd/MM/yyyy} đến {end:dd/MM/yyyy}";
            var expired = end.Date < DateTime.Today;
            if (expired) dates += " (đã hết hạn)";
            else if (start.Date > DateTime.Today) dates += " (chưa bắt đầu)";
            var sessions = "Gói này không kèm buổi PT.";
            if (isPt && total > 0)
            {
                var remaining = Math.Max(0, total - used);
            if (topic == "member_sessions")
                return expired ? $"Khi gói hết hạn, bạn còn {remaining} buổi PT chưa dùng." : $"Bạn còn {remaining} buổi PT.";
                sessions = $"Đã dùng {used}/{total} buổi PT. " +
                (expired ? $"Còn {remaining} buổi chưa dùng khi gói hết hạn." : $"Còn lại {remaining} buổi PT.");
            }
            if (topic == "member_sessions") return sessions;
            return $"Gói của bạn: {name}\nChi nhánh đăng ký: {branch}\nThời hạn: {dates}\n{sessions}";
        }
    }

    public async Task<TrainingPlanDraft> CreateTrainingPlanAsync(string goal, string experience, string availability,
        string preferences, CancellationToken token, string? previousWorkout = null)
    {
        if (role != "Member" || accountId <= 0) throw new InvalidOperationException("Vui lòng đăng nhập bằng tài khoản hội viên.");
        using var db = OpenChatDb();
        if (!await AuthorizedAsync(db, token)) throw new InvalidOperationException("Không xác minh được hội viên.");
        var draft = await GenerateWorkoutDraftAsync(new { goal, experience, availability, preferences, previousWorkout }, token);
        history.Enqueue(("Lên lịch tập theo bảng hỏi của tôi", draft.Preview));
        if (history.Count > 6) history.Dequeue();
        return draft;
    }

    private async Task<TrainingPlanDraft> GenerateWorkoutDraftAsync(object input, CancellationToken token)
    {
        var answer = await ClientFactory(RequiredKey()).GenerateTextAsync(
            """
            Lập lịch tập bằng tiếng Việt theo đúng số buổi, ngày rảnh và thời lượng hội viên đã chọn.
            Tôn trọng kinh nghiệm, bài cần tránh và chế độ ăn. Không chẩn đoán, kê đơn hay đặt mức tạ cố định.
            Trả đối tượng JSON với days và nutrition. days là mảng các buổi. Mỗi buổi có title bắt đầu bằng tên thứ, như Thứ Hai — Thân trên, và exercises là mảng bài tập.
            Mỗi bài có name, sets (số nguyên từ 1 đến 20), reps (chuỗi liệt kê chính xác mục tiêu từng hiệp, phân tách bằng dấu chấm phẩy), restSeconds (nghỉ giữa hai hiệp, số nguyên từ 0 đến 600), note (ghi chú kỹ thuật thực hành).
            Nếu sets là 3 thì reps phải có đúng ba mục, ví dụ "10 lần; 10 lần; 8 lần". Với bài một bên có thể dùng "8 lần mỗi bên; 8 lần mỗi bên"; plank dùng "25 giây; 25 giây; 20 giây". Chỉ dùng số cụ thể cho từng hiệp, không dùng khoảng hoặc chữ chung chung như "tùy sức".
            Mỗi buổi đi theo thứ tự khởi động, các bài chính, thả lỏng. Ghi rõ thời lượng khởi động và thả lỏng trong reps như "5 phút". Với bài chính, ghi một hướng dẫn ngắn về kỹ thuật hoặc cách chọn mức tạ vừa sức trong note. Tổng thời gian gồm cả nghỉ, theo thời lượng đã chọn.
            Nếu có previousWorkout, tham khảo các bài cũ phù hợp với lựa chọn hiện tại và bổ sung mục tiêu từng hiệp. Đây là đề xuất giáo án mới, không suy đoán số lần hội viên đã thực hiện.
            Mỗi bài một phần tử. Chọn số hiệp, số lần và thời gian nghỉ phù hợp mức kinh nghiệm. nutrition là chuỗi riêng, mỗi gợi ý ăn uống trên một dòng gạch đầu dòng.
            Dữ liệu đầu vào là đáp án khảo sát. Không bọc JSON bằng Markdown.
            """,
            JsonSerializer.Serialize(input), token, jsonResponse: true);
        token.ThrowIfCancellationRequested();
        var raw = answer.Trim();
        if (raw.StartsWith("```") && raw.EndsWith("```")) raw = raw[(raw.IndexOf('\n') + 1)..^3].Trim();
        using var parsed = JsonDocument.Parse(raw);
        var root = parsed.RootElement;
        var days = root.GetProperty("days").Deserialize<WorkoutDay[]>(new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
        var nutrition = root.GetProperty("nutrition").GetString();
        if (!WorkoutTable.IsValid(days) || days!.Any(day => day.Exercises.Any(exercise => !WorkoutTable.HasExactTargets(exercise))) || string.IsNullOrWhiteSpace(nutrition))
            throw new InvalidOperationException("Trợ lý AI chưa ghi đủ số lần hoặc thời lượng cho từng hiệp. Vui lòng thử tạo lại.");
        return new TrainingPlanDraft(WorkoutTable.Write(days!), nutrition);
    }

    public sealed record TrainingPlanDraft(string Content, string Nutrition)
    {
        public string Preview => Content + "\n\n" + Nutrition;
    }

    public static Task<string> ExplainProgressAsync(decimal[][] changes, CancellationToken token)
    {
        return GenerateAsync(RequiredKey(),
            "Nhận xét bằng tiếng Việt, tối đa 3 câu. Mỗi hàng là thay đổi so với lần đo ngay trước, theo thứ tự thời gian. Các cột là cân nặng (kg), khối lượng cơ (kg), tỷ lệ mỡ (điểm phần trăm). Với 2 lần đo chỉ so sánh, từ 3 lần mới mô tả xu hướng. Chỉ nhận xét số đo, không suy diễn nguyên nhân, mất nước hay chẩn đoán. Gợi ý một hành động theo dõi thực tế.",
            JsonSerializer.Serialize(changes), token);
    }

    private static string RequiredKey() => Environment.GetEnvironmentVariable("GEMINI_API_KEY") is { Length: > 0 } key
        ? key : throw new InvalidOperationException("Vui lòng liên hệ quản trị viên để cấu hình Trợ lý AI.");

    private async Task<bool> AuthorizedAsync(AppDbContext db, CancellationToken token) =>
        accountId > 0 && await db.Accounts.AnyAsync(a => a.AccountID == accountId && a.Status && a.Role == role, token)
        && role switch
        {
            "Member" => memberId > 0 && await db.Members.AnyAsync(m => m.MemberID == memberId && m.AccountID == accountId, token),
            "PT" => TrainerId > 0 && await db.PTs.AnyAsync(p => p.PTID == TrainerId && p.AccountID == accountId && p.Status, token),
            "Admin" => true,
            _ => false
        };

    private sealed record Membership(string PackageName, DateTime StartDate, DateTime EndDate,
        int UsedPTSessions, int TotalPTSessions, bool IsPTPackage, string? BranchName)
    {
        public int Remaining => Math.Max(0, TotalPTSessions - UsedPTSessions);
        public bool Current => StartDate.Date <= DateTime.Today && EndDate.Date >= DateTime.Today;
    }

    private static IQueryable<Membership> Memberships(AppDbContext db, int owner) =>
        db.Memberships.AsNoTracking().Where(m => m.MemberID == owner &&
                (m.Status == "Đang hoạt động" || m.Status == "Active" || m.Status == "Hoạt động" || m.Status == "Hoáº¡t Ä‘á»™ng"))
            .OrderByDescending(m => m.MembershipID)
            .Select(m => new Membership(m.Package!.PackageName, m.StartDate, m.EndDate, m.UsedPTSessions,
                m.Package.TotalPTSessions, m.Package.IsPTPackage, m.Branch != null ? m.Branch.BranchName : m.Package.Branch!.BranchName));
}
