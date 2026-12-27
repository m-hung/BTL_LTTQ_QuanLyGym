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
        public string RecipientDisplay { get; set; } = string.Empty;
        public bool IsRead { get; set; }
        public DateTime CreatedAt { get; set; }
    }

    public class NotificationBranchLookup
    {
        public int BranchID { get; set; }
        public string BranchName { get; set; } = string.Empty;
    }

    public class NotificationAccountLookup
    {
        public int AccountID { get; set; }
        public string DisplayText { get; set; } = string.Empty;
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

        public int DeleteReadNotifications(int accountId)
        {
            if (accountId <= 0) return 0;
            try
            {
                using var db = new AppDbContext();
                var readPersonal = db.Notifications
                    .Where(n => n.AccountID == accountId && n.IsRead)
                    .ToList();

                var readBroadcastIds = db.NotificationReads
                    .Where(nr => nr.AccountID == accountId)
                    .Select(nr => nr.NotificationID)
                    .Distinct()
                    .ToList();

                var readBroadcasts = readBroadcastIds.Count > 0
                    ? db.Notifications
                        .Where(n => n.AccountID == null && readBroadcastIds.Contains(n.NotificationID))
                        .ToList()
                    : new List<Notification>();

                int total = readPersonal.Count + readBroadcasts.Count;
                if (total == 0) return 0;

                if (readBroadcastIds.Count > 0)
                {
                    var relatedReads = db.NotificationReads
                        .Where(nr => readBroadcastIds.Contains(nr.NotificationID))
                        .ToList();
                    if (relatedReads.Count > 0)
                        db.NotificationReads.RemoveRange(relatedReads);
                }

                if (readPersonal.Count > 0)
                    db.Notifications.RemoveRange(readPersonal);
                if (readBroadcasts.Count > 0)
                    db.Notifications.RemoveRange(readBroadcasts);

                db.SaveChanges();
                return total;
            }
            catch
            {
                return 0;
            }
        }

        public List<NotificationBranchLookup> GetBranchesForLookup()
        {
            try
            {
                using var db = new AppDbContext();
                return db.Branches
                    .OrderBy(b => b.BranchName)
                    .Select(b => new NotificationBranchLookup
                    {
                        BranchID = b.BranchID,
                        BranchName = b.BranchName
                    })
                    .ToList();
            }
            catch
            {
                return new List<NotificationBranchLookup>();
            }
        }

        public List<NotificationAccountLookup> GetAccountsForLookup()
        {
            try
            {
                using var db = new AppDbContext();
                var memberLookup = db.Members
                    .Select(m => new { m.AccountID, m.MemberCode, m.FullName })
                    .AsEnumerable()
                    .GroupBy(m => m.AccountID)
                    .ToDictionary(g => g.Key, g => g.First());

                return db.Accounts
                    .OrderBy(a => a.Role)
                    .ThenBy(a => a.Username)
                    .AsEnumerable()
                    .Select(a =>
                    {
                        string display = memberLookup.TryGetValue(a.AccountID, out var mem) && !string.IsNullOrWhiteSpace(mem.MemberCode)
                            ? $"{mem.MemberCode} - {mem.FullName} ({a.Username})"
                            : $"{a.Username} ({a.Role})";
                        return new NotificationAccountLookup
                        {
                            AccountID = a.AccountID,
                            DisplayText = display
                        };
                    })
                    .ToList();
            }
            catch
            {
                return new List<NotificationAccountLookup>();
            }
        }

        public List<NotificationViewItem> GetRecentNotifications(
            int limit = 100,
            string? typeFilter = null,
            string? roleFilter = null,
            string? keyword = null)
        {
            try
            {
                using var db = new AppDbContext();
                var query = db.Notifications
                    .Include(n => n.Branch)
                    .Include(n => n.Account)
                    .AsQueryable();

                if (!string.IsNullOrWhiteSpace(typeFilter) && typeFilter != "All")
                {
                    query = query.Where(n => n.NotificationType == typeFilter);
                }

                if (!string.IsNullOrWhiteSpace(roleFilter) && roleFilter != "AllFilter")
                {
                    if (roleFilter == "Personal")
                        query = query.Where(n => n.AccountID != null);
                    else
                        query = query.Where(n => n.AccountID == null && n.TargetRole == roleFilter);
                }

                if (!string.IsNullOrWhiteSpace(keyword))
                {
                    string kw = keyword.Trim();
                    query = query.Where(n => n.Title.Contains(kw) || n.Content.Contains(kw));
                }

                var raw = query
                    .OrderByDescending(n => n.CreatedAt)
                    .ThenByDescending(n => n.NotificationID)
                    .Take(limit)
                    .ToList();

                var accountIds = raw.Where(n => n.AccountID.HasValue).Select(n => n.AccountID!.Value).Distinct().ToList();
                var memberLookup = accountIds.Count > 0
                    ? db.Members
                        .Where(m => accountIds.Contains(m.AccountID))
                        .Select(m => new { m.AccountID, m.MemberCode, m.FullName })
                        .AsEnumerable()
                        .GroupBy(m => m.AccountID)
                        .ToDictionary(g => g.Key, g => (g.First().MemberCode, g.First().FullName))
                    : new Dictionary<int, (string? MemberCode, string FullName)>();

                return raw.Select(n =>
                {
                    string roleText = string.IsNullOrWhiteSpace(n.TargetRole) ? "All" : n.TargetRole!;
                    string recipient = roleText;
                    if (n.AccountID.HasValue)
                    {
                        if (memberLookup.TryGetValue(n.AccountID.Value, out var mem) && !string.IsNullOrWhiteSpace(mem.MemberCode))
                            recipient = $"Cá nhân: {mem.MemberCode} - {mem.FullName}";
                        else if (n.Account != null)
                            recipient = $"Cá nhân: {n.Account.Username}";
                        else
                            recipient = $"Cá nhân (#{n.AccountID.Value})";
                    }

                    return new NotificationViewItem
                    {
                        NotificationID = n.NotificationID,
                        AccountID = n.AccountID,
                        BranchID = n.BranchID,
                        BranchName = n.AccountID.HasValue
                            ? "—"
                            : (n.Branch != null ? n.Branch.BranchName : "Tất cả chi nhánh"),
                        Title = n.Title,
                        Content = n.Content,
                        NotificationType = n.NotificationType,
                        TargetRole = roleText,
                        RecipientDisplay = recipient,
                        IsRead = n.IsRead,
                        CreatedAt = n.CreatedAt
                    };
                }).ToList();
            }
            catch
            {
                return new List<NotificationViewItem>();
            }
        }

        private static bool IsClassScheduledToday(string? dayOfWeekText, DayOfWeek today)
        {
            if (string.IsNullOrWhiteSpace(dayOfWeekText)) return false;
            string text = dayOfWeekText.Trim();
            if (today == DayOfWeek.Sunday)
            {
                return text.Contains("Chủ nhật", StringComparison.OrdinalIgnoreCase)
                    || text.Contains("CN", StringComparison.OrdinalIgnoreCase);
            }

            int vnDay = (int)today + 1; // Monday=1 -> 2, Saturday=6 -> 7
            return text.Contains(vnDay.ToString());
        }

        public bool CreateNotification(
            int? accountId,
            string title,
            string content,
            string notificationType = "System",
            string targetRole = "All",
            int? branchId = null)
        {
            return CreateNotification(accountId, title, content, notificationType, targetRole, branchId, out _);
        }

        public bool CreateNotification(
            int? accountId,
            string title,
            string content,
            string notificationType,
            string targetRole,
            int? branchId,
            out string errorMessage)
        {
            errorMessage = string.Empty;
            try
            {
                string safeTitle = (title ?? string.Empty).Trim();
                string safeContent = (content ?? string.Empty).Trim();
                if (string.IsNullOrEmpty(safeTitle) || string.IsNullOrEmpty(safeContent))
                {
                    errorMessage = "Tiêu đề và nội dung không được để trống.";
                    return false;
                }
                if (safeTitle.Length > 150) safeTitle = safeTitle.Substring(0, 150);
                if (safeContent.Length > 500) safeContent = safeContent.Substring(0, 500);

                // Khi gửi cá nhân, không gắn TargetRole broadcast hay BranchID gây hiểu nhầm
                string effectiveRole = accountId.HasValue
                    ? "Personal"
                    : (string.IsNullOrWhiteSpace(targetRole) ? "All" : targetRole);
                int? effectiveBranchId = accountId.HasValue ? null : branchId;

                using var db = new AppDbContext();
                db.Notifications.Add(new Notification
                {
                    AccountID = accountId,
                    BranchID = effectiveBranchId,
                    Title = safeTitle,
                    Content = safeContent,
                    NotificationType = string.IsNullOrWhiteSpace(notificationType) ? "System" : notificationType,
                    TargetRole = effectiveRole,
                    IsRead = false,
                    CreatedAt = DateTime.Now
                });
                db.SaveChanges();
                return true;
            }
            catch (Exception ex)
            {
                errorMessage = ex.InnerException?.Message ?? ex.Message;
                return false;
            }
        }

        public bool DeleteNotification(int notificationId, out string errorMessage)
        {
            errorMessage = string.Empty;
            if (notificationId <= 0)
            {
                errorMessage = "ID thông báo không hợp lệ.";
                return false;
            }

            try
            {
                using var db = new AppDbContext();
                var noti = db.Notifications.FirstOrDefault(n => n.NotificationID == notificationId);
                if (noti == null)
                {
                    errorMessage = "Không tìm thấy thông báo cần xóa.";
                    return false;
                }

                var reads = db.NotificationReads.Where(nr => nr.NotificationID == notificationId).ToList();
                if (reads.Count > 0)
                {
                    db.NotificationReads.RemoveRange(reads);
                }

                db.Notifications.Remove(noti);
                db.SaveChanges();
                return true;
            }
            catch (Exception ex)
            {
                errorMessage = ex.InnerException?.Message ?? ex.Message;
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
                    .Where(mp => mp.MemberID == memberId && (mp.Status == "Đang hoạt động" || mp.Status == "Active") && mp.EndDate >= today && mp.EndDate <= today.AddDays(7))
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

                    int classCount = db.ClassEnrollments
                        .Include(ce => ce.Class)
                        .Where(ce => ce.MemberID == memberId &&
                                     ce.AttendanceStatus == "Registered" &&
                                     ce.Class != null &&
                                     ce.Class.Status)
                        .AsEnumerable()
                        .Count(ce => IsClassScheduledToday(ce.Class!.DayOfWeek, today.DayOfWeek));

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

                var dueEquipments = db.Equipments
                    .Include(e => e.Room)
                        .ThenInclude(r => r!.Branch)
                    .Where(e => e.Status == "Cần bảo trì" || e.Status == "Hỏng")
                    .Select(e => new
                    {
                        e.EquipmentCode,
                        e.EquipmentName,
                        BranchName = e.Room != null && e.Room.Branch != null
                            ? e.Room.Branch.BranchName
                            : "Chưa rõ chi nhánh"
                    })
                    .ToList();

                if (dueEquipments.Count <= 0) return;

                var details = dueEquipments
                    .Take(5)
                    .Select(e => $"{e.EquipmentCode} - {e.EquipmentName} ({e.BranchName})");
                string detailText = string.Join("; ", details);
                if (dueEquipments.Count > 5)
                    detailText += $" và {dueEquipments.Count - 5} thiết bị khác";

                string content = $"Hiện có {dueEquipments.Count} thiết bị cần bảo trì/hỏng: {detailText}.";
                if (content.Length > 500) content = content.Substring(0, 497) + "...";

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
                            Content = content,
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
