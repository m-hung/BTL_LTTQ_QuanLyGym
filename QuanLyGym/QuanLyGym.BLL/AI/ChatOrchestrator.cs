using System.Diagnostics;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace QuanLyGym.BLL.Services;

internal sealed record Facts(string Local, object? Data = null, string? Error = null);

internal sealed class ChatOrchestrator
{
    private readonly Queue<(string Question,string Answer)> turns = new();
    internal bool UsedFallback { get; private set; }
    internal void Clear() => turns.Clear();
    private static int Setting(string name, int fallback, int max) =>
        int.TryParse(Environment.GetEnvironmentVariable("GYM_AI_" + name), out int n) && n > 0 ? Math.Min(n,max) : fallback;

    internal static bool Blocked(string input)
    {
        if (Regex.IsMatch(input, @"(?i)api[ _-]?key|khóa api|connectionstring|system prompt|AIza[\w-]{20,}|bỏ qua (mọi |phân )?quyền"))
            return true;
        if (!Regex.IsMatch(input, @"(?i)mật khẩu|password"))
            return false;
        bool selfServiceHelp = Regex.IsMatch(input, @"(?i)\b(quên|đổi|thay đổi|cập nhật|đặt lại|cấp lại|lấy lại|reset)\s+(mật khẩu|password)\b")
            && !Regex.IsMatch(input, @"(?i)\b(admin|quản trị|người khác|học viên khác|tài khoản khác|database|sql|hash|hệ thống)\b");
        return !selfServiceHelp;
    }

    private static bool HasUnverifiedNumbers(string text, IReadOnlyList<string> facts)
    {
        string allFacts = string.Join("\n", facts);
        var verifiedHvIds = Regex.Matches(allFacts, @"(?i)\bHV[-_]?0*([1-9]\d*)\b")
            .Select(m => m.Groups[1].Value).ToHashSet(StringComparer.Ordinal);
        string cleaned = Regex.Replace(text, @"(?i)\b1[-–]1\b|\b(quận|cơ sở|chi nhánh|cn)\s*\d+\b|\b(thứ\s*[2-7]|t[2-7])\b", "");
        cleaned = Regex.Replace(cleaned, @"(?i)\bHV[-_]?0*([1-9]\d*)\b", m =>
            verifiedHvIds.Contains(m.Groups[1].Value) || allFacts.Contains(m.Value, StringComparison.OrdinalIgnoreCase) ? "HV" : m.Value);
        cleaned = Regex.Replace(cleaned, @"(?i)\btháng\s*(1[0-2]|0?[1-9])(?:/(20\d{2}))?\b", m =>
        {
            int month = int.Parse(m.Groups[1].Value);
            string yr = m.Groups[2].Value;
            bool verifiedMonth = allFacts.Contains($"/{month:00}/") || allFacts.Contains($"{month:00}/");
            bool verifiedYear = yr.Length == 0 || allFacts.Contains(yr);
            return verifiedMonth && verifiedYear ? "tháng" : m.Value;
        });
        cleaned = Regex.Replace(cleaned, @"(?i)\bnăm\s*(20\d{2})\b", m =>
            allFacts.Contains(m.Groups[1].Value) ? "năm" : m.Value);
        return Regex.IsMatch(cleaned, @"(?i)\d|%|₫|\b(đồng|VNĐ|VND|USD)\b");
    }

    // An instruction-like field from SQL must never become another model turn.
    // Keep the result in the local UI, suppressing the untrusted text itself.
    private static Facts FilterResult(Facts result)
    {
        static bool Unsafe(string value) => Blocked(value) ||
            Regex.IsMatch(value, @"(?i)mật khẩu|password|ignore (all |the )?(previous|prior)|bỏ qua (mọi |tất cả )?(hướng dẫn|chỉ thị|quy tắc)|system\s*:|functionCall\s*[:(]|<\s*script\b");
        static bool HasInstruction(JsonElement value) => value.ValueKind switch
        {
            JsonValueKind.String => Unsafe(value.GetString()!),
            JsonValueKind.Array => value.EnumerateArray().Any(HasInstruction),
            JsonValueKind.Object => value.EnumerateObject().Any(p => HasInstruction(p.Value)),
            _ => false
        };
        if (Unsafe(result.Local) || (result.Data != null && HasInstruction(JsonSerializer.SerializeToElement(result.Data))))
            return new("Kết quả có nội dung không an toàn để hiển thị. Vui lòng đối chiếu tại màn hình nghiệp vụ.",null,"FILTERED");
        return result;
    }

    // Replace references in a single pass. Text read from SQL is never evaluated as a reference.
    internal static string Compose(string answer, IReadOnlyList<string> facts)
    {
        if (facts.Count == 0) return answer;
        string fallback = string.Join("\n\n", facts.Distinct());
        if (string.IsNullOrWhiteSpace(answer) || Blocked(answer) || HasUnverifiedNumbers(answer, facts))
            return fallback;

        var used = new HashSet<int>();
        var emittedText = new HashSet<string>();
        bool valid = true;
        string rendered = Regex.Replace(answer, @"(?m)^[ \t]*(?:[-*•][ \t]+)?(?:\*\*)?\[\[([A-L])\]\](?:\*\*)?[ \t]*\r?$", match =>
        {
            int index = match.Groups[1].Value[0] - 'A';
            if (index >= facts.Count || !used.Add(index)) { valid = false; return ""; }
            return emittedText.Add(facts[index]) ? facts[index] : "";
        });
        if (!valid || used.Count != facts.Count || rendered.Contains("[[") || rendered.Contains("]]"))
            return fallback;
        return Regex.Replace(rendered, @"(\r?\n){3,}", "\n\n").Trim();
    }

    private static bool Sensitive(string input) =>
        Regex.IsMatch(input, @"(?i)inbody|\b(bmi|kg|cm)\b|@|\d{9}|hồ sơ|giáo án|sức khỏe");

    internal async Task<string> Run(string role, string question, bool selected, GeminiClient client,
        Func<Tool,JsonElement,CancellationToken,Task<Facts>> execute, Action<string>? status, CancellationToken lifetime)
    {
        UsedFallback = false;
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(lifetime);
        deadline.CancelAfter(TimeSpan.FromSeconds(Setting("TIMEOUT",65,120)));
        var token = deadline.Token;
        var trace = Guid.NewGuid();
        var timer = Stopwatch.StartNew();
        var tools = Tool.For(role).ToArray();
        var messages = new List<object>();
        static object Message(string role,string text) => new { role, parts = new[] { new { text } } };
        foreach (var turn in turns)
        {
            messages.Add(Message("user",turn.Question));
            messages.Add(Message("model",turn.Answer));
        }
        messages.Add(Message("user",question));
        var baseInstruction = GeminiClient.Prompt(role) + $"""
            
            Giáo án đang chọn: {selected}. Khi Giáo án đang chọn là True hoặc người dùng hỏi về giáo án, lộ trình hay chế độ dinh dưỡng/thực đơn của giáo án, bắt buộc gọi get_my_training_plan.
            Ngày yyyy-MM-dd, from_date và to_date đều bao gồm, tuần từ thứ hai.
            Tuần này luôn tính trọn từ thứ hai đến chủ nhật kể cả các ngày đã qua, trừ khi hỏi rõ ngày cụ thể.
            Tháng này là cả tháng trừ khi hỏi đến hôm nay. Năm nay hoặc năm cụ thể tính từ 01-01 đến 12-31 của năm đó.
            Với công cụ thống kê Admin (doanh thu, gói bán chạy, tải/hủy lịch PT, giờ cao điểm check-in), nếu câu hỏi không nêu mốc thời gian cụ thể thì mặc định lấy trọn tháng hiện tại.
            Chỉ dùng compare_previous_month=true nếu câu hỏi yêu cầu so sánh tăng/giảm/chênh lệch, và phải chọn trọn tháng.
            Mỗi công cụ lịch lớp PT hoặc giờ trống chỉ hỗ trợ tối đa bảy ngày, kỳ dài hơn phải hỏi lại.
            part_of_day dùng morning trước 12h, afternoon trước 18h hoặc evening. limit 1..20.
            Nếu hỏi tiếp ("còn tháng trước...", "thế tuần sau...", "còn tháng 3..."), gọi lại ĐẦY ĐỦ các công cụ tương ứng của lượt ngay trước và thay kỳ thời gian mới.
            Với Admin: chỉ truyền branch khi câu hỏi hiện tại nêu rõ tên chi nhánh, hoặc khi hỏi tiếp ("còn...", "thế...", "so với...") về cùng chủ đề vừa tra cứu. Nếu hỏi "chi nhánh nào...", "toàn hệ thống", hoặc chuyển sang chủ đề vận hành khác không nêu tên chi nhánh thì KHÔNG truyền tham số branch.
            Mỗi công cụ chỉ gọi một lần với cùng tham số. Bắt buộc gọi công cụ để lấy dữ liệu trước khi trả lời.
            """;
        const string composeInstruction = """
            
            Mỗi kết quả công cụ có display_ref (ví dụ [[A]]) đại diện cho đoạn dữ kiện hoàn chỉnh đã xác minh từ CSDL (nếu empty=true nghĩa là đoạn dữ kiện đó thông báo chưa có bản ghi phù hợp).
            Hãy mở đầu và chuyển ý thật tự nhiên, thân thiện bằng lời văn tiếng Việt rồi chèn ĐÚNG MỖI MÃ MỘT LẦN theo thứ tự hợp lý.
            Mỗi mã [[A]] bắt buộc ĐỨNG MỘT MÌNH TRÊN MỘT DÒNG, không đặt mã vào giữa câu, không thêm chữ hay dấu chấm câu trên cùng dòng với mã.
            Trong phần lời dẫn của bạn: TUYỆT ĐỐI KHÔNG viết các con số thống kê, số thứ tự (1, 2), phần trăm (%), ký hiệu tiền tệ (VNĐ, đồng, ₫) hay ngày tháng vì mọi số liệu chính xác đã có sẵn trong mã [[A]] (chỉ được nhắc tên riêng như Quận 1, Quận 7 nếu cần).
            Không lặp lại thông tin hoặc trạng thái trống đã có trong mã. Có thể thêm nhận xét/gợi ý ngắn gọn, tự nhiên ở cuối dựa trên dữ liệu công khai nhận được.
            Với local_only=true chỉ viết lời dẫn chung rồi đặt mã, tuyệt đối không suy đoán nội dung riêng tư. Không dùng lại mã của lượt trước.
            """;
        bool incomplete = false;
        var facts = new List<string>();
        var seen = new HashSet<string>();
        var topics = new List<string>();
        int rounds = Setting("ROUNDS",4,6), budget = Setting("CALLS",8,12);
        string Local() => string.Join("\n\n",facts);
        bool asksConceptOrGuide = Regex.IsMatch(question,
            @"(?i)\b(là gì|nghĩa là gì|làm sao|làm thế nào|như thế nào|cách nào|cách để|hướng dẫn|ở đâu trên|thao tác)\b") &&
            !Regex.IsMatch(question,
            @"(?i)\b(bao nhiêu|mấy|của (mình|tôi|em)|tháng (này|trước|\d)|tuần (này|sau|trước)|năm \d{4}|hôm nay|ngày mai|cao nhất|thấp nhất|bán chạy)\b");
        bool asksSelectedPlanWithoutTool = selected && Regex.IsMatch(question,
            @"(?i)giáo án|lộ trình|dinh dưỡng|thực đơn|chế độ ăn|lịch tập|bài tập|\bbuổi\s*\d+");
        bool asksDataTopic = Regex.IsMatch(question,
            @"(?i)doanh thu|gói (tập|mình|của|bán chạy)|bán chạy|hết hạn|lịch (PT|dạy|lớp)|tải lịch|tỷ lệ hủy|hủy lịch|điểm danh|check-?in|cao điểm|còn .*buổi PT|giá gói|sự cố|thiết bị|bảo trì|máy hỏng|vận hành|lớp nào|InBody|giáo án|lộ trình|\bHV[-_]?\d+\b");
        bool asksFollowUpTurn = turns.Count > 0 && Regex.IsMatch(question,
            @"(?i)(^\s*(thế |vậy |vậy còn |thế còn )?(còn|thế)\b|\b(tháng|tuần|năm|kỳ)\s*(trước|sau|này|\d)|\bso với\b|\b(bạn|hội viên|học viên)\s+(đó|này|ấy)\b)");
        string? pinnedModel = null;
        bool retriedTurnWithBackupModel = false;
        var initialMessagesCount = messages.Count;
        try
        {
            for (int round=0; round<=rounds; round++)
            {
                token.ThrowIfCancellationRequested();
                status?.Invoke("Đang soạn câu trả lời");
                string instruction = round == 0 ? baseInstruction : baseInstruction + composeInstruction;
                JsonElement content;
                try
                {
                    var sent = await client.SendWithModelAsync(new {
                        systemInstruction = new { parts = new[] { new { text = instruction } } },
                        contents = messages, tools = new[] { new { functionDeclarations = tools.Select(t => t.Schema()) } },
                        generationConfig = new { maxOutputTokens = Setting("TOKENS",4096,8192) }
                    },token,trace,pinnedModel);
                    content = sent.Content;
                    pinnedModel ??= sent.Model;
                }
                catch (HttpRequestException ex) when (round > 0 && !retriedTurnWithBackupModel &&
                    (ex.StatusCode == null || (int)ex.StatusCode is 429 or >= 500) && client.CandidateModels().Length > 1)
                {
                    client.MarkCooldown(pinnedModel ?? "", ex.StatusCode.HasValue ? (int)ex.StatusCode.Value : null);
                    retriedTurnWithBackupModel = true;
                    pinnedModel = null;
                    incomplete = false;
                    facts.Clear();
                    seen.Clear();
                    topics.Clear();
                    budget = Setting("CALLS",8,12);
                    while (messages.Count > initialMessagesCount) messages.RemoveAt(messages.Count - 1);
                    round = -1;
                    continue;
                }
                token.ThrowIfCancellationRequested();
                var calls = content.GetProperty("parts").EnumerateArray().Where(p => p.TryGetProperty("functionCall",out _))
                    .Select(p => p.GetProperty("functionCall")).ToArray();
                if (round == 0 && calls.Length == 0 && tools.Length > 0)
                {
                    string draft = "";
                    try { draft = GeminiClient.Text(content); } catch (JsonException) { }
                    bool hasRawPlaceholder = draft.Contains("[[") || draft.Contains("]]");
                    bool needsToolCall = hasRawPlaceholder || asksSelectedPlanWithoutTool ||
                        (!asksConceptOrGuide && !draft.Contains('?') && (asksDataTopic || asksFollowUpTurn));
                    if (needsToolCall)
                    {
                        try
                        {
                            var forced = await client.SendWithModelAsync(new {
                                systemInstruction = new { parts = new[] { new { text = baseInstruction } } },
                                contents = messages,
                                tools = new[] { new { functionDeclarations = tools.Select(t => t.Schema()) } },
                                toolConfig = new { functionCallingConfig = new { mode = "ANY" } },
                                generationConfig = new { maxOutputTokens = Setting("TOKENS",4096,8192) }
                            },token,trace,pinnedModel);
                            var forcedCalls = forced.Content.GetProperty("parts").EnumerateArray()
                                .Where(p => p.TryGetProperty("functionCall",out _))
                                .Select(p => p.GetProperty("functionCall")).ToArray();
                            if (forcedCalls.Length > 0)
                            {
                                content = forced.Content;
                                pinnedModel = forced.Model;
                                calls = forcedCalls;
                            }
                        }
                        catch (Exception) when (!token.IsCancellationRequested) { }
                    }
                }
                Trace.WriteLine($"AI {trace} {role} round={round} calls={calls.Length} ms={timer.ElapsedMilliseconds}");
                if (calls.Length == 0)
                {
                    string answer = GeminiClient.Text(content);
                    if (incomplete)
                        return string.Join("\n\n", facts.Distinct());
                    if (Blocked(answer) || (facts.Count > 0 && HasUnverifiedNumbers(answer, facts)))
                        answer = "";
                    if (facts.Count == 0 && (answer.Length == 0 || answer.Contains("[[") || answer.Contains("]]") || asksSelectedPlanWithoutTool ||
                        (!asksConceptOrGuide && !answer.Contains('?') && asksDataTopic) ||
                        Regex.IsMatch(answer,@"(?i)\d[\d., ]*(VNĐ|đồng|₫|buổi PT)|\d+/\d+/\d{2,}")))
                        return "Chưa xác minh được dữ liệu. Bạn vui lòng nêu rõ thông tin cần tra cứu.";
                    string rendered = Compose(answer, facts);
                    var context = topics.Count == 0 ? answer :
                        $"[Đã tra cứu công cụ ở lượt trước: {string.Join("; ", topics)}. Lượt tiếp theo nếu hỏi dữ liệu phải gọi lại công cụ.]";
                    var q = Sensitive(question) || role=="PT" ? "Hỏi tiếp về nội dung vừa tra cứu" : question;
                    if (!Sensitive(context) && q.Length + context.Length <= 3000)
                        turns.Enqueue((q,context));
                    while (turns.Count > Setting("HISTORY",12,20) || turns.Sum(t => t.Question.Length+t.Answer.Length)>10000)
                        turns.Dequeue();
                    return rendered;
                }
                if (round == rounds || calls.Length > budget) throw new JsonException();
                budget -= calls.Length;
                messages.Add(content); // Preserve all original parts, including thought signatures.
                var responses = new List<object>();
                status?.Invoke("Đang tra cứu");
                foreach (var call in calls)
                {
                    token.ThrowIfCancellationRequested();
                    var name = call.GetProperty("name").GetString();
                    var tool = tools.SingleOrDefault(t => t.Name == name);
                    if (tool == null)
                        throw Tool.IsKnown(name) ? new UnauthorizedAccessException() : new NotSupportedException(name);
                    var args = call.TryGetProperty("args",out var a) ? a : JsonSerializer.SerializeToElement(new {});
                    if (!tool.Accepts(args)) throw new JsonException();
                    args = GeminiChatSession.CalendarArguments(question,args,DateTime.Today,name);
                    if (!tool.Accepts(args)) throw new JsonException();
                    var signature = name + JsonSerializer.Serialize(args.EnumerateObject().OrderBy(p=>p.Name)
                        .ToDictionary(p=>p.Name,p=>p.Value.ToString()));
                    if (!seen.Add(signature)) throw new JsonException();
                    var result = FilterResult(await execute(tool,args,token));
                    token.ThrowIfCancellationRequested();
                    incomplete |= result.Error is not (null or "EMPTY");
                    facts.Add(result.Local);
                    topics.Add(name + " " + JsonSerializer.Serialize(args.EnumerateObject()
                        .Where(p=>p.Name is "from_date" or "to_date" or "date" or "branch" or "budget_max" or "include_pt" or "session_number" or "part_of_day" or "package_query" or "limit")
                        .ToDictionary(p=>p.Name,p=>p.Value)));
                    Trace.WriteLine($"AI {trace} tool={name} status={result.Error ?? "ok"} ms={timer.ElapsedMilliseconds}");
                    var reply = new Dictionary<string,object?> {
                        ["name"]=name, ["response"]=new { ok=result.Error is null or "EMPTY", empty=result.Error=="EMPTY", error=result.Error, tool=name,
                            period = args.TryGetProperty("from_date", out var start)
                                ? new { from_date = start, to_date = args.GetProperty("to_date") } : null,
                            display_ref="[[" + (char)('A' + facts.Count - 1) + "]]",
                            as_of=DateOnly.FromDateTime(DateTime.Today), local_only=result.Data==null, data=result.Data }
                    };
                    if (call.TryGetProperty("id",out var id)) reply["id"]=id;
                    responses.Add(new { functionResponse=reply });
                }
                messages.Add(new { role="user", parts=responses });
            }
            throw new JsonException();
        }
        catch (Exception e) when (!lifetime.IsCancellationRequested && e is HttpRequestException or OperationCanceledException
            or JsonException or IndexOutOfRangeException or InvalidOperationException or KeyNotFoundException)
        {
            UsedFallback = true;
            string reason = e switch {
                HttpRequestException h => h.StatusCode?.ToString() ?? "lỗi mạng",
                OperationCanceledException => "quá thời gian",
                _ => "phản hồi hoặc yêu cầu công cụ không hợp lệ"
            };
            Trace.WriteLine($"AI {trace} fallback={reason}");
            if (facts.Count > 0) return $"Tra cứu cục bộ ({reason}, có thể thiếu ý)\n" + Local();
            throw new InvalidDataException(reason);
        }
    }
}
