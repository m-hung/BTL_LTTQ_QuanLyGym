using Microsoft.EntityFrameworkCore;
using QuanLyGym.DAL;
using QuanLyGym.DAL.Entities;
using QuanLyGym.BLL.Helpers;
using Trainer = QuanLyGym.DAL.Entities.PT;

namespace QuanLyGym.BLL.Services;

public sealed class TrainingPlanService(int accountId, int memberId, int reviewerPtId = 0)
{
    internal Func<AppDbContext> OpenChatDb { get; init; } = () => new AppDbContext();

    public const string Pending = "Pending";
    public const string Approved = "Approved";
    private const string ReviewNotificationTitle = "Giáo án chờ PT duyệt";

    private IQueryable<TrainingPlan> Mine(AppDbContext db) => db.TrainingPlans
        .Where(p => !p.IsDeleted && p.MemberID == memberId && p.Member!.AccountID == accountId);

    private IQueryable<TrainingPlan> WaitingForMe(AppDbContext db) => db.TrainingPlans
        .Where(p => !p.IsDeleted && p.ReviewStatus == Pending && p.PTID == reviewerPtId && p.PT!.AccountID == accountId && p.PT.Status);

    public sealed record PlanView(int TrainingPlanId, string Title, string Goal, string Source, string Content,
        string Nutrition, DateTime StartDate, DateTime? EndDate, bool Enabled, string ReviewStatus,
        string ReviewNote, string? MemberName, string? TrainerName, byte[] Version);

    public sealed record TrainerOption(int PTID, string FullName, int AccountID);

    private static IQueryable<PlanView> Project(IQueryable<TrainingPlan> plans) => plans.Select(p => new PlanView(
        p.TrainingPlanId, p.Title, p.Goal, p.Source, p.Content, p.Nutrition, p.StartDate, p.EndDate, p.Enabled,
        p.ReviewStatus, p.ReviewNote, p.Member!.FullName, p.PT == null ? null : p.PT.FullName, p.Version));

    public static bool IsActive(PlanView plan, DateTime today) =>
        plan.Enabled && plan.StartDate.Date <= today.Date && (plan.EndDate == null || plan.EndDate.Value.Date >= today.Date);

    public List<PlanView> MemberPlans()
    {
        using var db = OpenChatDb();
        return Project(Mine(db).OrderByDescending(p => p.TrainingPlanId)).ToList();
    }

    public List<PlanView> PendingPlans()
    {
        using var db = OpenChatDb();
        return Project(WaitingForMe(db).OrderBy(p => p.TrainingPlanId)).ToList();
    }

    private IQueryable<Notification> ReviewerNotifications(AppDbContext db) => db.Notifications
        .Where(n => n.AccountID == accountId && n.Title == ReviewNotificationTitle &&
            db.PTs.Any(p => p.PTID == reviewerPtId && p.AccountID == accountId && p.Status));

    public async Task<int> CountUnreadReviewNotificationsAsync(CancellationToken token)
    {
        await using var db = OpenChatDb();
        return await ReviewerNotifications(db).CountAsync(n => !n.IsRead, token);
    }

    public async Task<List<Notification>> RecentReviewNotificationsAsync(CancellationToken token)
    {
        await using var db = OpenChatDb();
        return await ReviewerNotifications(db).AsNoTracking()
            .OrderBy(n => n.IsRead).ThenByDescending(n => n.CreatedAt).ThenByDescending(n => n.NotificationID)
            .Take(8).ToListAsync(token);
    }

    public async Task MarkReviewNotificationsReadAsync(int? notificationId, CancellationToken token)
    {
        await using var db = OpenChatDb();
        var unread = ReviewerNotifications(db).Where(n => !n.IsRead);
        if (notificationId.HasValue) unread = unread.Where(n => n.NotificationID == notificationId.Value);
        await unread.ExecuteUpdateAsync(change => change.SetProperty(n => n.IsRead, true), token);
    }

    public int SaveDraft(string goal, string content, string nutrition, int? reviewerId = null)
    {
        using var db = OpenChatDb();
        if (memberId <= 0 || !db.Members.Any(m => m.MemberID == memberId && m.AccountID == accountId))
            throw new InvalidOperationException("Không tìm thấy hồ sơ hội viên hiện tại.");
        var plan = new TrainingPlan
        {
            MemberID = memberId, Source = "AI", Title = $"Lộ trình {goal.ToLowerInvariant()}",
            Goal = goal, Content = content, Nutrition = nutrition
        };
        if (reviewerId is int ptId) PrepareReviewRequest(db, plan, ptId);
        db.TrainingPlans.Add(plan);
        db.SaveChanges();
        return plan.TrainingPlanId;
    }

    private IQueryable<Trainer> EligibleTrainers(AppDbContext db)
    {
        var statuses = db.Schedules.Where(s => s.MemberID == memberId && s.Member!.AccountID == accountId)
            .Select(s => new { s.PTID, s.Status }).ToList();
        var ids = statuses.Where(s => PTScheduleStatus.IsApproved(s.Status) || PTScheduleStatus.IsCompleted(s.Status))
            .Select(s => s.PTID).Distinct().ToArray();
        return db.PTs.Where(p => p.Status && ids.Contains(p.PTID));
    }

    public List<TrainerOption> Trainers()
    {
        using var db = OpenChatDb();
        return EligibleTrainers(db)
            .OrderByDescending(p => p.FullName.Contains("Nam"))
            .ThenBy(p => p.FullName)
            .Select(p => new TrainerOption(p.PTID, p.FullName, p.AccountID))
            .ToList();
    }

    public void RequestReview(int id, int ptId)
    {
        using var db = OpenChatDb();
        var plan = FindOwnedAi(db, id);
        if (plan.ReviewStatus == Pending) throw new InvalidOperationException("Giáo án đang chờ PT duyệt.");
        PrepareReviewRequest(db, plan, ptId);
        db.SaveChanges();
    }

    private void PrepareReviewRequest(AppDbContext db, TrainingPlan plan, int ptId)
    {
        var pt = EligibleTrainers(db).Where(p => p.PTID == ptId).Select(p => new TrainerOption(p.PTID, p.FullName, p.AccountID)).SingleOrDefault()
            ?? throw new InvalidOperationException("PT đã chọn không có lịch được xác nhận với bạn.");
        plan.PTID = ptId;
        plan.ReviewStatus = Pending;
        plan.ReviewedAt = null;
        plan.ReviewNote = "";
        var memberName = db.Members.Where(m => m.MemberID == plan.MemberID).Select(m => m.FullName).Single();
        Notify(db, pt.AccountID, ReviewNotificationTitle, $"{memberName}: {plan.Title}");
    }

    public void UpdateMemberPlan(int id, string action)
    {
        using var db = OpenChatDb();
        var plan = FindOwnedAi(db, id);
        if (action == "withdraw")
        {
            if (plan.ReviewStatus != Pending) throw new InvalidOperationException("Yêu cầu đã được xử lý.");
            plan.ReviewStatus = "";
            plan.PTID = null;
        }
        else
        {
            if (plan.ReviewStatus == Pending) throw new InvalidOperationException("Hãy rút yêu cầu duyệt trước.");
            if (action == "delete") plan.IsDeleted = true;
            else plan.Enabled = !plan.Enabled;
        }
        db.SaveChanges();
    }

    public void Approve(PlanView selected, string? revisedContent, string note)
    {
        using var db = OpenChatDb();
        var plan = WaitingForMe(db).Include(p => p.Member).SingleOrDefault(p => p.TrainingPlanId == selected.TrainingPlanId)
            ?? throw new InvalidOperationException("Giáo án không còn chờ bạn duyệt.");
        db.Entry(plan).Property(p => p.Version).OriginalValue = selected.Version;
        if (revisedContent != null) plan.Content = revisedContent;
        plan.ReviewStatus = Approved;
        plan.ReviewedAt = DateTime.Now;
        plan.ReviewNote = note;
        string expectedContent = $"{plan.Member!.FullName}: {plan.Title}";
        if (expectedContent.Length > 500) expectedContent = expectedContent[..500];
        var unreadNotifications = db.Notifications
            .Where(n => n.AccountID == accountId && n.Title == ReviewNotificationTitle && !n.IsRead && n.Content == expectedContent)
            .ToList();
        foreach (var n in unreadNotifications)
            n.IsRead = true;
        Notify(db, plan.Member!.AccountID, "Đã được PT duyệt", plan.Title + (note.Length == 0 ? "" : "\n" + note));
        db.SaveChanges();
    }

    private TrainingPlan FindOwnedAi(AppDbContext db, int id) =>
        Mine(db).SingleOrDefault(p => p.TrainingPlanId == id && p.Source == "AI")
        ?? throw new InvalidOperationException("Giáo án AI không còn khả dụng.");

    private static void Notify(AppDbContext db, int recipientId, string title, string message) =>
        db.Notifications.Add(new Notification
        {
            AccountID = recipientId, Title = title, Content = message.Length > 500 ? message[..500] : message
        });
}
