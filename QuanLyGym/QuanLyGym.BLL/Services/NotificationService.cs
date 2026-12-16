using Microsoft.EntityFrameworkCore;
using QuanLyGym.DAL;
using QuanLyGym.DAL.Entities;

namespace QuanLyGym.BLL.Services
{
    public class NotificationViewItem
    {
        public int NotificationID { get; set; }
        public int? AccountID { get; set; }
        public int? BranchID { get; set; }
        public string? BranchName { get; set; }
        public string Title { get; set; } = string.Empty;
        public string Content { get; set; } = string.Empty;
        public string NotificationType { get; set; } = "System";
        public string TargetRole { get; set; } = "All";
        public bool IsRead { get; set; }
        public DateTime CreatedAt { get; set; }
    }

    public class NotificationService
    {
        private static readonly Lazy<NotificationService> _instance = new(() => new NotificationService());
        public static NotificationService Instance => _instance.Value;

        private NotificationService() { }

        private static IQueryable<Notification> FilterForAccount(
            AppDbContext db,
            int accountId,
            string role,
            int? branchId)
        {
            string normalizedRole = (role ?? "All").Trim();
            return db.Notifications.Where(n =>
                n.AccountID == accountId ||
                (n.AccountID == null &&
                 (n.BranchID == null || (branchId.HasValue && n.BranchID == branchId.Value)) &&
                 (string.IsNullOrEmpty(n.TargetRole) ||
                  n.TargetRole == "All" ||
                  n.TargetRole == normalizedRole)));
        }

        public List<NotificationViewItem> GetNotifications(int accountId, string role, int? branchId = null)
        {
            if (accountId <= 0) return new List<NotificationViewItem>();
            try
            {
                using var db = new AppDbContext();
                var readBroadcastIds = db.NotificationReads
                    .Where(nr => nr.AccountID == accountId)
                    .Select(nr => nr.NotificationID)
                    .ToHashSet();

                return FilterForAccount(db, accountId, role, branchId)
                    .Include(n => n.Branch)
                    .OrderByDescending(n => n.CreatedAt)
                    .ThenByDescending(n => n.NotificationID)
                    .AsEnumerable()
                    .Select(n => new NotificationViewItem
                    {
                        NotificationID = n.NotificationID,
                        AccountID = n.AccountID,
                        BranchID = n.BranchID,
                        BranchName = n.Branch?.BranchName,
                        Title = n.Title,
                        Content = n.Content,
                        NotificationType = n.NotificationType,
                        TargetRole = string.IsNullOrWhiteSpace(n.TargetRole) ? "All" : n.TargetRole!,
                        IsRead = n.AccountID.HasValue ? n.IsRead : readBroadcastIds.Contains(n.NotificationID),
                        CreatedAt = n.CreatedAt
                    })
                    .ToList();
            }
            catch
            {
                return new List<NotificationViewItem>();
            }
        }

        /// <summary>
        /// Đếm số thông báo chưa đọc trực tiếp bằng Count() trên DB.
        /// </summary>
        public int GetUnreadCount(int accountId, string role, int? branchId = null)
        {
            if (accountId <= 0) return 0;
            try
            {
                using var db = new AppDbContext();
                return FilterForAccount(db, accountId, role, branchId)
                    .Count(n => n.AccountID.HasValue
                        ? !n.IsRead
                        : !db.NotificationReads.Any(nr => nr.NotificationID == n.NotificationID && nr.AccountID == accountId));
            }
            catch
            {
                return 0;
            }
        }

        public bool MarkAsRead(int notificationId, int accountId, string role, int? branchId = null)
        {
            if (accountId <= 0 || notificationId <= 0) return false;
            try
            {
                using var db = new AppDbContext();
                var noti = FilterForAccount(db, accountId, role, branchId)
                    .FirstOrDefault(n => n.NotificationID == notificationId);

                if (noti == null) return false;

                if (noti.AccountID.HasValue)
                {
                    if (noti.IsRead) return false;
                    noti.IsRead = true;
                    db.SaveChanges();
                    return true;
                }
                else
                {
                    bool alreadyRead = db.NotificationReads
                        .Any(nr => nr.NotificationID == notificationId && nr.AccountID == accountId);
                    if (alreadyRead) return false;

                    db.NotificationReads.Add(new NotificationRead
                    {
                        NotificationID = notificationId,
                        AccountID = accountId,
                        ReadAt = DateTime.Now
                    });
                    db.SaveChanges();
                    return true;
                }
            }
            catch
            {
                return false;
            }
        }

        public int MarkAllAsRead(int accountId, string role, int? branchId = null)
        {
            if (accountId <= 0) return 0;
            try
            {
                using var db = new AppDbContext();
                var items = FilterForAccount(db, accountId, role, branchId).ToList();
                int changed = 0;

                var existingReads = db.NotificationReads
                    .Where(nr => nr.AccountID == accountId)
                    .Select(nr => nr.NotificationID)
                    .ToHashSet();

                foreach (var n in items)
                {
                    if (n.AccountID.HasValue)
                    {
                        if (!n.IsRead)
                        {
                            n.IsRead = true;
                            changed++;
                        }
                    }
                    else if (!existingReads.Contains(n.NotificationID))
                    {
                        db.NotificationReads.Add(new NotificationRead
                        {
                            NotificationID = n.NotificationID,
                            AccountID = accountId,
                            ReadAt = DateTime.Now
                        });
                        changed++;
                    }
                }

                if (changed > 0) db.SaveChanges();
                return changed;
            }
            catch
            {
                return 0;
            }
        }

        public bool CreateNotification(
            int? accountId,
            string title,
            string content,
            string notificationType = "System",
            string targetRole = "All",
            int? branchId = null)
        {
            try
            {
                string safeTitle = (title ?? string.Empty).Trim();
                string safeContent = (content ?? string.Empty).Trim();
                if (string.IsNullOrEmpty(safeTitle) || string.IsNullOrEmpty(safeContent)) return false;
                if (safeTitle.Length > 150) safeTitle = safeTitle.Substring(0, 150);
                if (safeContent.Length > 500) safeContent = safeContent.Substring(0, 500);

                using var db = new AppDbContext();
                db.Notifications.Add(new Notification
                {
                    AccountID = accountId,
                    BranchID = branchId,
                    Title = safeTitle,
                    Content = safeContent,
                    NotificationType = string.IsNullOrWhiteSpace(notificationType) ? "System" : notificationType,
                    TargetRole = string.IsNullOrWhiteSpace(targetRole) ? "All" : targetRole,
                    IsRead = false,
                    CreatedAt = DateTime.Now
                });
                db.SaveChanges();
                return true;
            }
            catch
            {
                return false;
            }
        }

        public void NotifyAdmins(string title, string content, string notificationType = "System", int? branchId = null)
        {
            try
            {
                using var db = new AppDbContext();
                var adminIds = db.Accounts
                    .Where(a => a.Role == "Admin")
                    .Select(a => a.AccountID)
                    .ToList();

                string safeTitle = (title ?? string.Empty).Trim();
                string safeContent = (content ?? string.Empty).Trim();
                if (string.IsNullOrEmpty(safeTitle) || string.IsNullOrEmpty(safeContent)) return;
                if (safeTitle.Length > 150) safeTitle = safeTitle.Substring(0, 150);
                if (safeContent.Length > 500) safeContent = safeContent.Substring(0, 500);

                foreach (int adminId in adminIds)
                {
                    db.Notifications.Add(new Notification
                    {
                        AccountID = adminId,
                        BranchID = branchId,
                        Title = safeTitle,
                        Content = safeContent,
                        NotificationType = notificationType,
                        TargetRole = "Admin",
                        IsRead = false,
                        CreatedAt = DateTime.Now
                    });
                }
                if (adminIds.Count > 0) db.SaveChanges();
            }
            catch { }
        }

        /// <summary>
        /// Tự sinh nhắc nhở cho Member: gói tập sắp hết hạn (<= 7 ngày) và lịch tập/lớp học hôm nay.
        /// </summary>
        public void EnsureMemberDailyReminders(int memberId, int accountId, int? branchId)
        {
            if (memberId <= 0 || accountId <= 0) return;
            try
            {
                using var db = new AppDbContext();
                DateTime today = DateTime.Today;
                DateTime tomorrow = today.AddDays(1);

                // 1. Gói tập sắp hết hạn (<= 7 ngày), tránh tạo trùng trong vòng 7 ngày
                var expiring = db.Memberships
                    .Include(mp => mp.Package)
                    .Where(mp => mp.MemberID == memberId && mp.Status == "Active" && mp.EndDate >= today && mp.EndDate <= today.AddDays(7))
                    .OrderBy(mp => mp.EndDate)
                    .FirstOrDefault();

                if (expiring != null)
                {
                    string pkgTitle = "Thông Báo Sắp Hết Hạn Thẻ Tập";
                    bool alreadySent = db.Notifications.Any(n =>
                        n.AccountID == accountId &&
                        n.Title == pkgTitle &&
                        n.CreatedAt >= today.AddDays(-7));

                    if (!alreadySent)
                    {
                        int daysLeft = Math.Max(0, (expiring.EndDate.Date - today).Days);
                        string pkgName = expiring.Package?.PackageName ?? "Gói tập";
                        db.Notifications.Add(new Notification
                        {
                            AccountID = accountId,
                            BranchID = branchId,
                            Title = pkgTitle,
                            Content = $"{pkgName} của bạn sẽ hết hạn sau {daysLeft} ngày ({expiring.EndDate:dd/MM/yyyy}). Hãy gia hạn sớm để không gián đoạn tập luyện.",
                            NotificationType = "Reminder",
                            TargetRole = "Member",
                            IsRead = false,
                            CreatedAt = DateTime.Now
                        });
                    }
                }

                // 2. Nhắc lịch tập PT / lớp học nhóm trong ngày hôm nay (tránh tạo trùng trong ngày)
                string dailyTitle = "Nhắc Lịch Tập Hôm Nay";
                bool hasDailyNotif = db.Notifications.Any(n =>
                    n.AccountID == accountId &&
                    n.Title == dailyTitle &&
                    n.CreatedAt >= today &&
                    n.CreatedAt < tomorrow);

                if (!hasDailyNotif)
                {
                    int ptCount = db.Schedules.Count(s =>
                        s.MemberID == memberId &&
                        s.Status == "Approved" &&
                        s.TrainingDate >= today &&
                        s.TrainingDate < tomorrow);

                    int classCount = db.ClassEnrollments.Count(ce =>
                        ce.MemberID == memberId &&
                        ce.AttendanceStatus == "Registered");

                    if (ptCount > 0 || classCount > 0)
                    {
                        db.Notifications.Add(new Notification
                        {
                            AccountID = accountId,
                            BranchID = branchId,
                            Title = dailyTitle,
                            Content = $"Hôm nay bạn có {ptCount} buổi tập PT đã duyệt và {classCount} lớp học nhóm đang hoạt động. Chúc bạn tập luyện hiệu quả!",
                            NotificationType = "Reminder",
                            TargetRole = "Member",
                            IsRead = false,
                            CreatedAt = DateTime.Now
                        });
                    }
                }

                db.SaveChanges();
            }
            catch { }
        }

        /// <summary>
        /// Tự sinh nhắc nhở đầu ngày cho PT về lịch dạy trong ngày.
        /// </summary>
        public void EnsurePTDailyReminders(int ptId, int accountId, int? branchId)
        {
            if (ptId <= 0 || accountId <= 0) return;
            try
            {
                using var db = new AppDbContext();
                DateTime today = DateTime.Today;
                DateTime tomorrow = today.AddDays(1);
                string dailyTitle = "Nhắc Nhở Lịch Dạy Hôm Nay";

                bool alreadySent = db.Notifications.Any(n =>
                    n.AccountID == accountId &&
                    n.Title == dailyTitle &&
                    n.CreatedAt >= today &&
                    n.CreatedAt < tomorrow);

                if (alreadySent) return;

                int approvedSessions = db.Schedules.Count(s =>
                    s.PTID == ptId &&
                    s.Status == "Approved" &&
                    s.TrainingDate >= today &&
                    s.TrainingDate < tomorrow);

                int pendingSessions = db.Schedules.Count(s =>
                    s.PTID == ptId &&
                    s.Status == "Pending" &&
                    s.TrainingDate >= today);

                if (approvedSessions > 0 || pendingSessions > 0)
                {
                    db.Notifications.Add(new Notification
                    {
                        AccountID = accountId,
                        BranchID = branchId,
                        Title = dailyTitle,
                        Content = $"Hôm nay bạn có {approvedSessions} buổi dạy PT đã xác nhận và {pendingSessions} yêu cầu đặt lịch đang chờ duyệt.",
                        NotificationType = "Reminder",
                        TargetRole = "PT",
                        IsRead = false,
                        CreatedAt = DateTime.Now
                    });
                    db.SaveChanges();
                }
            }
            catch { }
        }

        /// <summary>
        /// Tự sinh nhắc nhở cho Admin về thiết bị đến hạn bảo trì (tránh tạo trùng trong ngày).
        /// </summary>
        public void EnsureAdminMaintenanceReminders()
        {
            try
            {
                using var db = new AppDbContext();
                DateTime today = DateTime.Today;
                DateTime tomorrow = today.AddDays(1);
                string maintTitle = "Cảnh Báo Thiết Bị Cần Bảo Trì";

                int dueCount = db.Equipments.Count(e =>
                    e.Status == "Cần bảo trì" ||
                    e.Status == "Hỏng");

                if (dueCount <= 0) return;

                var adminIds = db.Accounts
                    .Where(a => a.Role == "Admin")
                    .Select(a => a.AccountID)
                    .ToList();

                foreach (int adminId in adminIds)
                {
                    bool alreadySent = db.Notifications.Any(n =>
                        n.AccountID == adminId &&
                        n.Title == maintTitle &&
                        n.CreatedAt >= today &&
                        n.CreatedAt < tomorrow);

                    if (!alreadySent)
                    {
                        db.Notifications.Add(new Notification
                        {
                            AccountID = adminId,
                            Title = maintTitle,
                            Content = $"Hiện có {dueCount} thiết bị đang ở trạng thái cần bảo trì/hỏng hoặc sắp đến hạn bảo trì trong 3 ngày tới.",
                            NotificationType = "Maintenance",
                            TargetRole = "Admin",
                            IsRead = false,
                            CreatedAt = DateTime.Now
                        });
                    }
                }
                db.SaveChanges();
            }
            catch { }
        }
    }
}
