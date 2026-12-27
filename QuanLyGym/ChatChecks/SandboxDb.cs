using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using QuanLyGym.DAL;
using QuanLyGym.DAL.Entities;
using QuanLyGym.BLL.Services;
using System.Text.Json;

internal sealed class SandboxDb : AppDbContext
{
    private static readonly string DatabaseName = "GymChatCheck_" + Guid.NewGuid().ToString("N");
    protected override void OnConfiguring(DbContextOptionsBuilder options)
    {
        var builder = new SqlConnectionStringBuilder
        {
            DataSource = @"(localdb)\MSSQLLocalDB", InitialCatalog = DatabaseName,
            IntegratedSecurity = true, TrustServerCertificate = true, ConnectTimeout = 10
        };
        options.UseSqlServer(builder.ConnectionString);
    }

    internal static async Task Run(Action<bool,string> check, bool compare = false)
    {
        using var db = new SandboxDb();
        if (await db.Database.CanConnectAsync()) throw new InvalidOperationException();
        try
        {
            await db.Database.EnsureCreatedAsync();
            var member = new Member { Account=new Account { Username="Demo" }, FullName="Demo", DateOfBirth=new(2000,1,1) };
            var admin = new Account { Username="Operations",Role="Admin" };
            var pt = new PT { Account=new Account { Username="Coach",Role="PT" }, FullName="Demo PT", DateOfBirth=new(2000,1,1) };
            var today=DateTime.Today;
            var plan=new Membership { Branch=new Branch { BranchName="FixtureBranch" }, Member=member, Package=new Package { PackageName="Demo Pack", IsPTPackage=true, TotalPTSessions=7 },
                StartDate=today, EndDate=today.AddDays(5),RegisterDate=today, PriceAtPurchase=123,Price=456,UsedPTSessions=3 };
            var schedule=new Schedule { Member=member, PT=pt, Room=new Room { RoomName="Studio" }, TrainingDate=today,
                StartTime=TimeSpan.FromHours(18),EndTime=TimeSpan.FromHours(19),Status="Confirmed" };
            db.AddRange(plan,admin,schedule);
            await db.SaveChangesAsync();
#if COMPARE_CHAT
            if (compare)
            {
                await Comparison.Run(member.AccountID,member.MemberID,pt.AccountID,pt.PTID,admin.AccountID);
                return;
            }
#endif
            var branch=plan.Branch!;
            branch.OpenTime=TimeSpan.FromHours(8);
            branch.CloseTime=TimeSpan.FromHours(20);
            member.Branch=pt.Branch=branch;
            plan.Package!.Branch=branch;
            plan.Package.Price=200;
            var other=new Member { Account=new Account { Username="Unassigned" }, FullName="Unassigned", DateOfBirth=new(2000,1,1) };
            db.AddRange(new Package { Branch=branch, PackageName="Basic",Price=100,Duration=30 },
                new Package { Branch=branch, PackageName="Retired",Price=1,Status=false },
                new Class { Branch=branch, PT=pt, Room=schedule.Room, ClassName="Fixture Yoga",DayOfWeek="Hàng ngày",
                    StartTime=TimeSpan.FromHours(10),EndTime=TimeSpan.FromHours(11) },
                new Progress { Member=other,PT=pt,Weight=87,RecordDate=today,Note="OTHER_PRIVATE" },
                new Progress { Member=member,PT=pt,Weight=61,RecordDate=today,Note="MY_PRIVATE" });
            await db.SaveChangesAsync();
            GeminiChatSession Session(string role,int account)=>new(role,account,member.MemberID)
                { TrainerId=pt.PTID, OpenChatDb=()=>new SandboxDb() };
            var user=Session("Member",member.AccountID);
            var trainer=Session("PT",pt.AccountID);
            var manager=Session("Admin",admin.AccountID);
            async Task<Facts> Read(GeminiChatSession session,string role,string name,object args,string question="Demo") =>
                await session.ExecuteAsync(Tool.For(role).Single(t=>t.Name==name),JsonSerializer.SerializeToElement(args),question,default);
            var dates=new { from_date=today.ToString("yyyy-MM-dd"), to_date=today.ToString("yyyy-MM-dd") };
            check((await Read(user,"Member","get_my_memberships",new {})).Local.Contains("4/7"),"SQL M03 balance");
            check((await Read(user,"Member","get_my_schedule",dates)).Local.Contains("Demo PT"),"SQL M06 schedule");
            check((await Read(manager,"Admin","get_branch_revenue",dates)).Local.Contains("123"),"SQL A01 purchase price");
            try { await db.Packages.Where(p=>p.BranchID==branch.BranchID).ReadCompleteAsync(default,1); throw new Exception("Partial query accepted"); }
            catch(ChatQueryLimitException) { check(true,"No partial ranking"); }
            var expiry=await Read(user,"Member","get_my_memberships",new {});
            check(expiry.Local.Contains(plan.EndDate.ToString("dd/MM/yyyy")),"M01 current expiry");
            var offers=await Read(user,"Member","get_available_packages",new { branch="FixtureBranch", limit=2 });
            check(offers.Local.StartsWith("Basic") && offers.Local.Contains("Demo Pack") && !offers.Local.Contains("Retired"),"M02 active price order");
            check(offers.Local.Contains("không kèm PT") && offers.Local.Contains("7 buổi PT"),"M07 benefits");
            var affordable=await Read(user,"Member","get_available_packages",new { branch="FixtureBranch",include_pt=true,budget_max=150 });
            check(affordable.Error=="EMPTY","M07 budget and PT filter");
            var measures=await Read(user,"Member","get_my_inbody",new {});
            check(measures.Data==null && measures.Local.Contains("61") && !measures.Local.Contains("87") &&
                !measures.Local.Contains("PRIVATE"),"M09 measurements isolated");
            var denied=await Read(trainer,"PT","get_student_progress",new { student_name="Unassigned" },"Unassigned");
            check(denied.Error=="AMBIGUOUS" && denied.Data==null && !denied.Local.Contains("87"),"P04 no access by measurement alone");
            var afternoon=await Read(trainer,"PT","get_trainer_schedule",new {dates.from_date,dates.to_date,part_of_day="afternoon"});
            var evening=await Read(trainer,"PT","get_trainer_schedule",new {dates.from_date,dates.to_date,part_of_day="evening"});
            check(afternoon.Error=="EMPTY" && evening.Local.Contains("18:00") && evening.Data==null,"P01 time filter");
            var tomorrow=today.AddDays(1).ToString("yyyy-MM-dd");
            var next=new { from_date=tomorrow,to_date=tomorrow };
            var classes=await Read(trainer,"PT","get_trainer_classes",next);
            var windows=await Read(trainer,"PT","get_trainer_open_windows",next);
            check(classes.Local.Contains("Fixture Yoga") && windows.Local.Contains("08:00–10:00") &&
                windows.Local.Contains("11:00–20:00") && windows.Local.Contains("tự xác nhận"),"P02 teaching gaps");
            var summary=await Read(manager,"Admin","get_operations_summary",new { branch="FixtureBranch" });
            check(summary.Local.Contains("Sự cố chưa xử lý: 0") && !summary.Local.Contains("phân công xử lý sự cố"),"A05 no invented incidents");
            var month = new DateTime(today.Year,today.Month,1);
            var comparison=await Read(manager,"Admin","get_branch_revenue",new {
                from_date=month.ToString("yyyy-MM-dd"),to_date=month.AddMonths(1).AddDays(-1).ToString("yyyy-MM-dd"),
                branch="FixtureBranch",compare_previous_month=true },"So với tháng trước tăng giảm bao nhiêu?");
            var single = await Read(manager,"Admin","get_branch_revenue",new {
                from_date=month.ToString("yyyy-MM-dd"),to_date=month.AddMonths(1).AddDays(-1).ToString("yyyy-MM-dd"),
                branch="FixtureBranch",compare_previous_month=true },"Còn tháng trước thì sao?");
            check(!single.Local.Contains("chênh lệch") && single.Local.Contains("FixtureBranch"),"SQL A02 no implicit comparison");
            var details = JsonSerializer.SerializeToElement(comparison.Data);
            check(details.GetProperty("scope").GetString()=="FixtureBranch" && details.GetProperty("delta").GetDecimal()==123m,"SQL A04 scope and delta");
            check(comparison.Local.Contains("+123") && comparison.Data!=null,"SQL A04 comparison");
            check((await Read(trainer,"PT","get_student_sessions",new { student_name="Demo" })).Local.Contains("4/7"),"SQL P03 student");
            check((await Read(trainer,"PT","get_student_sessions",new {})).Local.Contains("4/7"),"SQL P03 followup");
            check((await Read(trainer,"PT","get_student_sessions",new { student_name="Demo" },"Bạn đó khi nào hết hạn gói và chỉ số tiến độ gần đây thế nào?")).Local.Contains("4/7"),"SQL P03 followup resolved name");
            check((await Read(trainer,"PT","get_student_progress",new { student_name="Bạn đó" },"Bạn đó khi nào hết hạn gói và chỉ số tiến độ gần đây thế nào?")).Local.Contains("61"),"SQL P03 followup pronoun progress");
            check((await Read(trainer,"PT","get_student_sessions",new { student_name="Demo" },"Còn học viên Unassigned thì sao?")).Error=="AMBIGUOUS","SQL P03 block context leak on switch");
            check((await Read(trainer,"PT","get_student_sessions",new { student_name="Demo" })).Local.Contains("4/7"),"SQL P03 restore context");
            string expectedMemberCode = $"HV{member.MemberID:D5}";
            var byCode = await Read(manager,"Admin","get_member_membership",new { member_query=expectedMemberCode },$"{expectedMemberCode} đang dùng gói tập nào");
            check(byCode.Local.Contains("Demo") && byCode.Local.Contains("Demo Pack") && byCode.Local.Contains("4/7") && byCode.Data==null,"SQL A06 lookup member by HV5 code");
            var byShortCode = await Read(manager,"Admin","get_member_membership",new { member_query=$"HV{member.MemberID:D3}" });
            check(byShortCode.Local.Contains("Demo Pack"),"SQL A06 lookup member by HV3 code");
            var byFollowUp = await Read(manager,"Admin","get_member_membership",new { member_query="Bạn đó" },"Bạn đó còn mấy buổi PT?");
            check(byFollowUp.Local.Contains("4/7"),"SQL A06 followup pronoun");
            var noPackMember = await Read(manager,"Admin","get_member_membership",new { member_query="Unassigned" });
            check(noPackMember.Local.Contains("chưa đăng ký gói tập"),"SQL A06 member without package");
            var missingMember = await Read(manager,"Admin","get_member_membership",new { member_query="HV99999" });
            check(missingMember.Error=="EMPTY","SQL A06 unknown member code");
            var secondBranch = new Branch { BranchName="Quận 7", OpenTime=TimeSpan.FromHours(8), CloseTime=TimeSpan.FromHours(20), Status=true };
            var brokenEq = new Equipment { Room=new Room { Branch=branch, RoomName="Cardio" }, EquipmentCode="EQ-01", EquipmentName="Máy chạy bộ Pro", Status="Hư hỏng" };
            db.AddRange(secondBranch, brokenEq);
            await db.SaveChangesAsync();
            check((await Read(user,"Member","get_my_memberships",new { package_query="gói tập hiện tại" })).Local.Contains("Demo Pack"),"SQL M01 filler package_query preserved");
            check((await Read(user,"Member","get_available_packages",new { branch="quan 7", query="goi tap" })).Local.Contains("Demo Pack"),"SQL M02 shared package catalog across branches");
            check((await Read(user,"Member","get_equipment",new { query="may chay bo" })).Local.Contains("Máy chạy bộ Pro"),"SQL M05 accent-less equipment lookup");
            check((await Read(user,"Member","get_equipment",new { query="hỏng" })).Local.Contains("Máy chạy bộ Pro"),"SQL M05 equipment status lookup");
            check((await Read(user,"Member","get_branches",new { query="chi nhánh" })).Local.Contains("FixtureBranch"),"SQL M04 generic branch query");
            await WorkflowChecks.Run(member.AccountID,member.MemberID,pt.AccountID,pt.PTID,admin.AccountID,check);
            schedule.Status="Cancelled";
            await db.SaveChangesAsync();
            try { await Read(trainer,"PT","get_student_sessions",new {}); throw new Exception("assignment"); }
            catch(UnauthorizedAccessException) { check(true,"SQL revoked assignment"); }
            try { await Read(Session("Member",admin.AccountID),"Member","get_my_memberships",new {}); throw new Exception("identity"); }
            catch(UnauthorizedAccessException) { check(true,"SQL account mismatch"); }
            foreach(var role in new[]{"Member","Admin","PT"})
            foreach(var tool in Tool.For(role))
            {
                object args=tool.Fields.Contains("from_date")?dates:tool.Name switch
                {
                    "calculate_bmi"=>new { height_cm=170, weight_kg=65 },
                    "get_expiring_members"=>new { days=7 },
                    _=>new {}
                };
                trainer.Clear();
                var result=await Read(role=="Member"?user:role=="PT"?trainer:manager,role,tool.Name,args);
                check(!string.IsNullOrWhiteSpace(result.Local),"SQL " + tool.Name);
            }
        }
        finally
        {
            if(db.Database.GetDbConnection().Database==DatabaseName) await db.Database.EnsureDeletedAsync();
        }
    }
}
