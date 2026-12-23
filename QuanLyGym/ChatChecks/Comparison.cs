#if COMPARE_CHAT
using System.Diagnostics;
using QuanLyGym.BLL.Services;

internal static class Comparison
{
    internal static int ModelCalls;
    internal static async Task Run(int memberAccount, int member, int coach, int pt, int admin)
    {
        if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("GEMINI_API_KEY")))
            throw new InvalidOperationException("GEMINI_API_KEY is required.");
        var samples = new[]
        {
            ("Member",memberAccount,"Còn mấy buổi PT và tuần này có lịch gì?", "Thế tuần sau?"),
            ("PT",coach,"Học viên Demo còn bao nhiêu buổi PT?", "Bạn đó hết hạn lúc nào?"),
            ("Admin",admin,"Doanh thu tháng này của chi nhánh FixtureBranch?", "Còn tháng trước thì sao?")
        };
        foreach (var (role,account,first,next) in samples)
        {
            var baseline = new BaselineSession(role,account,member) { TrainerId=pt };
            var current = new GeminiChatSession(role,account,member)
            {
                TrainerId=pt, OpenChatDb=()=>new SandboxDb(), ConfirmOnline=()=>true
            };
            int tools = 0;
            current.ProgressChanged = stage =>
            {
                if (stage=="Đang soạn câu trả lời") ModelCalls++;
                if (stage=="Đang tra cứu") tools++;
            };
            foreach (string question in new[]{first,next})
            foreach (bool old in new[]{true,false})
            {
                ModelCalls=tools=0;
                using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(90));
                var time = Stopwatch.StartNew();
                var reply = old ? await baseline.ReplyAsync(question,deadline.Token) :
                    await current.ReplyAsync(question,deadline.Token);
                Console.WriteLine($"{role}/{(old?"before":"after")} {time.ElapsedMilliseconds} ms, model={ModelCalls}, toolRounds={tools}, {(old?"baseline":current.LastMode)} | {question} | {reply.Replace("\n"," / ")}");
            }
        }
    }
}
#endif
