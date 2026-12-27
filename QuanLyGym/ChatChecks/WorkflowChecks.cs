using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using QuanLyGym.BLL.Services;
using QuanLyGym.UI.Forms.Chat;
using QuanLyGym.UI.Forms.Common;
using System.Security.Cryptography;
using QuanLyGym.UI.Helpers;

internal static class WorkflowChecks
{
    private static async Task OnUiThread(Func<Task> body)
    {
        var done = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var thread = new Thread(() =>
        {
            using var context = new ApplicationContext();
            using var dispatcher = new Control();
            dispatcher.CreateControl();
            dispatcher.BeginInvoke(new Action(async () =>
            {
                try { await body(); done.TrySetResult(); }
                catch (Exception ex) { done.TrySetException(ex); }
                finally { context.ExitThread(); }
            }));
            Application.Run(context);
        }) { IsBackground = true };
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        await done.Task.WaitAsync(TimeSpan.FromSeconds(90));
    }

    private static IEnumerable<Control> All(Control root) =>
        root.Controls.Cast<Control>().SelectMany(child => All(child).Prepend(child));

    private static void SignIn(int id, string role, Action<bool,string> check)
    {
        UserSession.Clear();
        using var db = new SandboxDb();
        var identity = db.Accounts.Single(a=>a.AccountID==id);
        var credential = Convert.ToHexString(RandomNumberGenerator.GetBytes(16));
        identity.PasswordHash = PasswordHasher.Hash(credential);
        db.SaveChanges();
        using var login = new frmLogin(new AuthService(() => new SandboxDb()))
        {
            ShowInTaskbar = false, Opacity = 0, StartPosition = FormStartPosition.Manual,
            Location = new Point(-24000,-24000)
        };
        var submit = All(login).OfType<Button>().Single(c=>c.Name=="btnDangNhap");
        var password = All(login).Single(c=>c.Name=="txtMatKhau");
        var rejected = false;
        login.Shown += (_,_) =>
        {
            All(login).Single(c=>c.Name=="txtTenDangNhap").Text=identity.Username;
            password.Text = Guid.NewGuid().ToString("N");
            submit.PerformClick();
            rejected = UserSession.AccountID==0 && All(login).Single(c=>c.Name=="lblLoi").Text.Contains("không đúng");
            password.Text = credential;
            submit.PerformClick();
            if (login.DialogResult!=DialogResult.OK) login.Close();
        };
        var result = login.ShowDialog();
        check(rejected,role+" incorrect password leaves session empty");
        check(result==DialogResult.OK && UserSession.AccountID==id && UserSession.Role==role,role+" WinForms login");
    }

    private static string[][] Expected(string role) => role switch
    {
        "Member" => [["FixtureBranch"],[DateTime.Today.AddDays(5).ToString("dd/MM/yyyy")],["4 buổi PT"],
                     ["18:00","Demo PT","Đã xác nhận"],["Fixture Yoga","25/25"],["0 lượt điểm danh"],["61","BMI"]],
        "PT" => [["Demo","18:00","Đã xác nhận"],["Fixture Yoga"],["Khoảng chưa có lịch","tự xác nhận"],["4/7","Demo Pack"]],
        _ => [["Tóm tắt vận hành"],["Giá trị đăng ký gói","FixtureBranch"],["Gói bán chạy"],["lượt đăng ký","hết hạn"],
              ["Thiết bị và bảo trì"],["sự cố chưa xử lý"],["Lịch và tỷ lệ hủy"],["Lớp có ít đăng ký","Khung giờ có nhiều check-in"]]
    };

    internal static async Task Run(int account, int member, int coach, int trainer, int admin, Action<bool,string> check)
    {
        // This entire process is the test runner. No real API key is needed for these checks.
        string? initial = Environment.GetEnvironmentVariable("GEMINI_API_KEY");
        var fake = new Fake();
        using var http = new HttpClient(fake);
        GeminiChatSession Session(string role, int id) => new(role,id,member)
        {
            TrainerId = trainer, OpenChatDb = () => new SandboxDb(),
            ClientFactory = _ => new GeminiClient(http,"test")
        };
        void Model(object part) => fake.Queue.Enqueue(JsonSerializer.Serialize(new
        {
            candidates = new[] { new { content = new { role = "model", parts = new[] { part } } } }
        }));
        string Draft(string reps) => JsonSerializer.Serialize(new {
            days = new[] { new { title = "Thứ Hai", exercises = new[] {
                new { name = "Squat", sets = 2, reps, restSeconds = 60, note = "Demo" }
            } } }, nutrition = "Demo menu"
        });
        try
        {
            Environment.SetEnvironmentVariable("GEMINI_API_KEY","test");
            var user = Session("Member", account);
            var pt = Session("PT", coach);
            Model(new { text = Draft("8 lần") });
            try { await user.CreateTrainingPlanAsync("Demo","Demo","Demo","Demo",default); throw new Exception("Invalid targets accepted"); }
            catch (InvalidOperationException) { check(true,"R01 reject incomplete workout targets"); }
            Model(new { text = Draft("8 lần; 7 lần") });
            var draft = await user.CreateTrainingPlanAsync("Demo","Demo","Demo","Demo",default);
            check(fake.Bodies.Last().Contains("application/json") && WorkoutTable.Read(draft.Content).Length==1,"R01 member JSON");
            var owner = new TrainingPlanService(account,member) { OpenChatDb=()=>new SandboxDb() };
            var reviewer = new TrainingPlanService(coach,0,trainer) { OpenChatDb=()=>new SandboxDb() };
            var id = owner.SaveDraft("Demo",draft.Content,draft.Nutrition,trainer);
            var pending = reviewer.PendingPlans().Single(p => p.TrainingPlanId==id);
            check(pending.Content==draft.Content && pending.ReviewStatus==TrainingPlanService.Pending,"R01 save and request review");
            reviewer.Approve(pending,null,"Demo");
            check(owner.MemberPlans().Single(p=>p.TrainingPlanId==id).ReviewStatus==TrainingPlanService.Approved,"R01 trainer approval");
            Model(new { text = Draft("8 lần; 7 lần") });
            var assigned = await pt.DraftTrainerPlanAsync(member,"Demo",default);
            int assignedId = await pt.SaveTrainerPlanAsync(member,"Demo","Demo",assigned.Content,assigned.Nutrition,default);
            check(owner.MemberPlans().Any(p => p.TrainingPlanId==assignedId && p.Source=="HLV"),"R01 trainer assignment");
            using var verify = new SandboxDb();
            check(await verify.Notifications.AnyAsync(n=>n.AccountID==account && n.Title=="PT đã giao giáo án"),"R01 recipient");
            user.SelectedPlanId = assignedId;
            var tool = Tool.For("Member").Single(t=>t.Name=="get_my_training_plan");
            var local = await user.ExecuteAsync(tool,JsonSerializer.SerializeToElement(new {session_number=1}),"Buổi 1",default);
            check(local.Local.Contains("Squat") && local.Data==null,"M08 own plan local");
            var nutritionOnly = await user.ExecuteAsync(tool,JsonSerializer.SerializeToElement(new {}),"Chế độ dinh dưỡng trong giáo án này thế nào?",default);
            check(nutritionOnly.Local.Contains("Demo menu") && nutritionOnly.Data==null,"M08 own plan nutrition local");
            var nutritionWithAdvice = await user.ExecuteAsync(tool,JsonSerializer.SerializeToElement(new {advice=true}),"Chế độ dinh dưỡng trong giáo án này của mình như thế nào?",default);
            check(nutritionWithAdvice.Local.Contains("Demo menu") && fake.Bodies.Count==3,"M08 nutrition view works even when advice=true");
            var nutritionWithDate = await user.ExecuteAsync(tool,JsonSerializer.SerializeToElement(new {date=DateTime.Today.ToString("yyyy-MM-dd")}),"Chế độ dinh dưỡng trong giáo án này của mình như thế nào?",default);
            check(nutritionWithDate.Local.Contains("Demo menu"),"M08 nutrition view works even when date passed");
            bool asked=false;
            user.ConfirmPlanSharing = () => { asked=true; return false; };
            var noShare = await user.ExecuteAsync(tool,JsonSerializer.SerializeToElement(new {advice=true}),"Đổi bài",default);
            check(asked && !noShare.Local.Contains("Squat") && fake.Bodies.Count==3,"M08 decline sharing");
            user.ConfirmPlanSharing = () => true;
            Model(new { text = "Gợi ý bài thay thế" });
            var shared = await user.ExecuteAsync(tool,JsonSerializer.SerializeToElement(new {advice=true}),"Đổi bài",default);
            check(shared.Local.Contains("thay thế") && fake.Bodies.Last().Contains("Squat") &&
                !fake.Bodies.Last().Contains("Demo menu") && owner.MemberPlans().Single(p=>p.TrainingPlanId==assignedId).Content==assigned.Content,
                "M08 opt-in sends only workout and does not edit plan");
            user.SelectedPlanId = int.MaxValue;
            var missing = await user.ExecuteAsync(tool,JsonSerializer.SerializeToElement(new {}),"Giáo án",default);
            check(!missing.Local.Contains("Squat"),"M08 invalid selection");
            await OnUiThread(async () =>
            {
                Control.CheckForIllegalCrossThreadCalls = true;
                using var table = new WorkoutTableView(WorkoutTable.Read(draft.Content),true,true);
                check(table.TryRead(out var days) && WorkoutTable.Write(days)==draft.Content,"R01 editable table roundtrip");
                var grid = All(table).OfType<DataGridView>().Single();
                grid.Rows[0].Cells[2].Value = "8 lần";
                check(!table.TryRead(out _),"R01 reject edited incomplete targets");
                using var view = new WorkoutTableView(WorkoutTable.Read(draft.Content),false);
                var preview = All(view).OfType<DataGridView>().Single();
                check(preview.ReadOnly && preview.Rows[0].Cells[2].Value?.ToString()?.Contains("Hiệp 2: 7 lần")==true,"R01 read-only preview");

                Environment.SetEnvironmentVariable("GEMINI_API_KEY",null);
                foreach(var (role,who) in new[]{("Member",account),("PT",coach),("Admin",admin)})
                {
                    SignIn(who,role,check);
                    var expected=Expected(role);
                    var session=Session(UserSession.Role,UserSession.AccountID);
                    using var chat = new ucChatbot(session) { Width=900, Height=650 };
                    chat.CreateControl();
                    check(!All(chat).Single(c=>c.Name=="lblStatus").Visible && All(chat).Single(c=>c.Name=="lblStatus").Text=="","E01 "+role+" status badge hidden");
                    var greeting = All(chat).Single(c => c.Text.Contains("• ")).Text;
                    var suggestions = greeting.Split('\n').Where(x=>x.StartsWith("• ")).ToArray();
                    check(suggestions.Length==(role=="Member"?7:role=="Admin"?8:4),"R02 "+role+" suggestions");
                    var send=All(chat).Single(c=>c.Name=="btnSend");
                    var messages=All(chat).Single(c=>c.Name=="pnlChatContainer");
                    int index=0;
                    foreach(string suggestion in suggestions)
                    {
                        int before = messages.Controls.Count;
                        await chat.AskAsync(suggestion[2..].Replace("[họ tên đầy đủ]","Demo"));
                        check(send.Enabled && messages.Controls.Count==before+2 &&
                            All(messages).Count(c=>c.Text.StartsWith("Tra cứu cơ bản"))==before/2+1,
                            "R02 "+role+" "+suggestion);
                        string reply=All(messages.Controls[messages.Controls.Count-1]).Single(c=>c.Text.StartsWith("Tra cứu cơ bản")).Text;
                        check(expected[index++].All(part=>reply.Contains(part,StringComparison.OrdinalIgnoreCase)),"R02 content "+role+" "+suggestion);
                    }
                }
                Environment.SetEnvironmentVariable("GEMINI_API_KEY","test");
                check((await pt.ReplyAsync("Doanh thu toàn hệ thống?",default)).Contains("chỉ tra cứu"),"P05 deny before Gemini");
                var adminSession = Session("Admin",admin);
                Model(new { functionCall=new { name="invented_member_tool",args=new {} } });
                string unknownReply = await adminSession.ReplyAsync("Tra cứu ngoài danh mục",default);
                check(unknownReply.Contains("chưa hỗ trợ") && !unknownReply.Contains("hết hiệu lực") && !unknownReply.Contains("vượt quyền"),"A06 unknown tool friendly message");
                Model(new { functionCall=new { name="get_my_memberships",args=new {} } });
                string crossRoleReply = await adminSession.ReplyAsync("Gói của tôi",default);
                check(crossRoleReply.Contains("chưa hỗ trợ") && !crossRoleReply.Contains("hết hiệu lực") && !crossRoleReply.Contains("vượt quyền"),"A06 cross-role tool friendly message when session valid");
                UserSession.Role="Member";
                UserSession.AccountID=account;
                var online=Session("Member",account);
                using var control = new ucChatbot(online);
                control.CreateControl();
                check(!All(control).Single(c=>c.Name=="lblStatus").Visible && All(control).Single(c=>c.Name=="lblStatus").Text=="","E01 status badge hidden on open");
                Model(new { functionCall=new { name="get_my_memberships",args=new {} } });
                Model(new { text="Còn 99 buổi" });
                await control.AskAsync("Còn mấy buổi PT?");
                check(All(control).Any(c=>c.Text.Contains("4/7")) && !All(control).Any(c=>c.Text.Contains("99 buổi")),"R03 UI numeric guard");
                check(online.LastMode=="Gemini trực tuyến" && !All(control).Single(c=>c.Name=="lblStatus").Visible,"E01 online mode active without badge");
                var denied = Session("Member",account);
                denied.ConfirmOnline=()=>false;
                int callsBefore = fake.Bodies.Count;
                check((await denied.ReplyAsync("Gói mình hết hạn?",default)).StartsWith("Tra cứu cơ bản") &&
                      callsBefore==fake.Bodies.Count,"S04 local choice bypasses Gemini");
                var noDb = new GeminiChatSession("Member",account,member)
                {
                    OpenChatDb = ()=>throw new InvalidOperationException("PRIVATE_CONNECTION"),
                    ClientFactory = _ => throw new Exception("No HTTP expected")
                };
                using var offline = new ucChatbot(noDb);
                offline.CreateControl();
                await offline.AskAsync("Gói mình");
                check(All(offline).Single(c=>c.Name=="btnSend").Enabled &&
                    All(offline).Any(c=>c.Text.Contains("Không đọc được dữ liệu")) &&
                    All(offline).All(c=>!c.Text.Contains("PRIVATE_CONNECTION")),"E01 SQL unavailable restores input");
                using var switched = new ucChatbot(Session("Member",account));
                switched.CreateControl();
                var completion = new TaskCompletionSource<string>();
                switched.CustomAiHandler = _ => completion.Task;
                var pendingReply = switched.AskAsync("Thử đổi phiên");
                UserSession.AccountID=admin;
                completion.SetResult("PREVIOUS_SESSION");
                await pendingReply;
                check(!All(switched).Any(c=>c.Text.Contains("PREVIOUS_SESSION")),"S04 discard response after identity change");
                UserSession.AccountID=account;
                fake.WaitForCancellation=true;
                var task=control.AskAsync("Xin chào");
                await fake.Started.Task.WaitAsync(TimeSpan.FromSeconds(10));
                check(!All(control).Single(c=>c.Name=="btnSend").Enabled,"E04 UI locked");
                control.Dispose();
                await task.WaitAsync(TimeSpan.FromSeconds(5));
                check(fake.Cancelled,"E04 dispose cancels HTTP");
                control.Dispose();
                check(control.IsDisposed && online.ConfirmOnline==null,"E04 repeat disposal");
            });
        }
        finally { Environment.SetEnvironmentVariable("GEMINI_API_KEY",initial); }
    }
}
