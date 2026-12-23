using System.Diagnostics;
using System.Text.Json;
using QuanLyGym.BLL.Services;

// Only synthetic values cross the network. This test never opens a database.
internal static class LiveChecks
{
    private sealed record Turn(string Role, string Question, string[] Expected, DateTime Start, DateTime End);
    internal static async Task Run(Action<bool,string> check)
    {
        var key = Environment.GetEnvironmentVariable("GEMINI_API_KEY");
        if (string.IsNullOrWhiteSpace(key)) throw new InvalidOperationException("GEMINI_API_KEY required.");
        var client = new GeminiClient(key);
        var today = DateTime.Today;
        var monday = today.AddDays(-(((int)today.DayOfWeek + 6) % 7));
        var month = new DateTime(today.Year, today.Month, 1);
        Turn[] turns =
        [
            new("Member","Còn mấy buổi PT và tuần này có lịch gì?",["get_my_memberships","get_my_schedule"],monday,monday.AddDays(6)),
            new("Member","Thế tuần sau?",["get_my_schedule"],monday.AddDays(7),monday.AddDays(13)),
            new("PT","Tuần sau dạy lớp nào và giờ nào trống?",["get_trainer_classes","get_trainer_open_windows"],monday.AddDays(7),monday.AddDays(13)),
            new("PT","Còn tuần này?",["get_trainer_classes","get_trainer_open_windows"],monday,monday.AddDays(6)),
            new("Admin","Cho biết doanh thu và gói bán chạy trong cả tháng này ở chi nhánh FixtureBranch.",
                ["get_branch_revenue","get_popular_packages"],month,month.AddMonths(1).AddDays(-1)),
            new("Admin","Còn cả tháng trước thì sao?",["get_branch_revenue","get_popular_packages"],month.AddMonths(-1),month.AddDays(-1))
        ];
        var sessions = new Dictionary<string,ChatOrchestrator>();
        foreach (var turn in turns)
        {
            if (!sessions.TryGetValue(turn.Role, out var chat)) sessions.Add(turn.Role, chat = new());
            var calls = new Dictionary<string,JsonElement>();
            var timer = Stopwatch.StartNew();
            bool rendered = false;
            string result;
            try
            {
                result = await chat.Run(turn.Role,turn.Question,false,client,(tool,input,ct)=>
                {
                    calls[tool.Name]=input.Clone();
                    return Task.FromResult(new Facts($"<{tool.Name}>",new { sample = true }));
                },null,default);
                rendered = !chat.UsedFallback && !result.Contains("[[") &&
                    turn.Expected.All(name=>result.Split($"<{name}>").Length==2);
            }
            catch (InvalidDataException e)
            {
                throw new InvalidOperationException("Live API unavailable: "+e.Message);
            }
            Console.WriteLine($"LIVE {turn.Role} {timer.ElapsedMilliseconds} ms {JsonSerializer.Serialize(calls)}");
            if (chat.UsedFallback) throw new InvalidOperationException("Live fallback: " + result.Split('\n')[0]);
            check(rendered,"Live "+turn.Role+" complete tool output");
            foreach (var name in turn.Expected)
            {
                if (name=="get_my_memberships") continue;
                var input = calls[name];
                check(input.GetProperty("from_date").GetDateTime()==turn.Start &&
                      input.GetProperty("to_date").GetDateTime()==turn.End,"Live period "+name);
                if (turn.Role=="Admin")
                    check(input.TryGetProperty("branch",out var b) && b.GetString()=="FixtureBranch","Live branch "+name);
            }
        }
    }
}
