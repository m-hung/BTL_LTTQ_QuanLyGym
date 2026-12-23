using Microsoft.EntityFrameworkCore;
using QuanLyGym.DAL.Entities;

namespace QuanLyGym.DAL
{
    public class AppDbContext : DbContext
    {
        public DbSet<Branch> Branches { get; set; }
        public DbSet<Account> Accounts { get; set; }
        public DbSet<TrainingPlan> TrainingPlans { get; set; }
        public DbSet<Member> Members { get; set; }
        public DbSet<PT> PTs { get; set; }
        public DbSet<Staff> Staffs { get; set; }
        public DbSet<Package> Packages { get; set; }
        public DbSet<Membership> Memberships { get; set; }
        public DbSet<Room> Rooms { get; set; }
        public DbSet<Equipment> Equipments { get; set; }
        public DbSet<EquipmentMaintenance> EquipmentMaintenances { get; set; }
        public DbSet<Incident> Incidents { get; set; }
        public DbSet<Schedule> Schedules { get; set; }
        public DbSet<CheckIn> CheckIns { get; set; }
        public DbSet<CheckInImage> CheckInImages { get; set; }
        public DbSet<Progress> Progresses { get; set; }
        public DbSet<PasswordReset> PasswordResets { get; set; }
        public DbSet<Class> Classes { get; set; }
        public DbSet<ClassEnrollment> ClassEnrollments { get; set; }
        public DbSet<ClassSessionAttendance> ClassSessionAttendances { get; set; }
        public DbSet<Notification> Notifications { get; set; }
        public DbSet<NotificationRead> NotificationReads { get; set; }

        private static string? _resolvedConnectionString;
        private static readonly object _lock = new object();

        public static string GetResolvedConnectionString()
        {
            if (_resolvedConnectionString != null)
                return _resolvedConnectionString;

            lock (_lock)
            {
                if (_resolvedConnectionString != null)
                    return _resolvedConnectionString;

                // 1. Kiểm tra file dbconfig.txt (nếu người dùng muốn cấu hình server riêng)
                try
                {
                    string configPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "dbconfig.txt");
                    if (File.Exists(configPath))
                    {
                        string customServer = File.ReadAllText(configPath).Trim();
                        if (!string.IsNullOrWhiteSpace(customServer))
                        {
                            bool isFullConnStr = customServer.Contains(";");
                            string customConnStr = isFullConnStr
                                ? customServer
                                : $@"Server={customServer};Database=QuanLyGymFullDB;Trusted_Connection=True;TrustServerCertificate=True;";
                            string testConnStr = isFullConnStr
                                ? customConnStr + ";Connect Timeout=2;"
                                : $@"Server={customServer};Database=master;Trusted_Connection=True;TrustServerCertificate=True;Connect Timeout=2;";

                            using var conn = new Microsoft.Data.SqlClient.SqlConnection(testConnStr);
                            conn.Open();
                            _resolvedConnectionString = customConnStr;
                            return _resolvedConnectionString;
                        }
                    }
                }
                catch
                {
                    // Tiếp tục thử dò tự động nếu file cấu hình không hợp lệ
                }

                // 2. Danh sách các instance phổ biến trên máy tính cá nhân
                string[] candidateServers = {
                    @".\SQLEXPRESS",
                    @".",
                    @"localhost",
                    @"(localdb)\mssqllocaldb",
                    @"127.0.0.1"
                };

                // Ưu tiên instance đã có sẵn database QuanLyGymFullDB
                foreach (var server in candidateServers)
                {
                    string testDbConnStr = $@"Server={server};Database=QuanLyGymFullDB;Trusted_Connection=True;TrustServerCertificate=True;Connect Timeout=2;";
                    try
                    {
                        using var conn = new Microsoft.Data.SqlClient.SqlConnection(testDbConnStr);
                        conn.Open();
                        _resolvedConnectionString = $@"Server={server};Database=QuanLyGymFullDB;Trusted_Connection=True;TrustServerCertificate=True;";
                        return _resolvedConnectionString;
                    }
                    catch
                    {
                        // Thử tiếp server khác
                    }
                }

                // Nếu database chưa được tạo (chạy Update-Database lần đầu), dò server đang chạy qua master
                foreach (var server in candidateServers)
                {
                    string testMasterConnStr = $@"Server={server};Database=master;Trusted_Connection=True;TrustServerCertificate=True;Connect Timeout=2;";
                    try
                    {
                        using var conn = new Microsoft.Data.SqlClient.SqlConnection(testMasterConnStr);
                        conn.Open();
                        _resolvedConnectionString = $@"Server={server};Database=QuanLyGymFullDB;Trusted_Connection=True;TrustServerCertificate=True;";
                        return _resolvedConnectionString;
                    }
                    catch
                    {
                        // Thử tiếp server khác
                    }
                }

                // 3. Fallback mặc định
                _resolvedConnectionString = @"Server=.\SQLEXPRESS;Database=QuanLyGymFullDB;Trusted_Connection=True;TrustServerCertificate=True;";
                return _resolvedConnectionString;
            }
        }

        protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
        {
            if (!optionsBuilder.IsConfigured)
            {
                optionsBuilder.UseSqlServer(
                    GetResolvedConnectionString(),
                    sqlServerOptions => sqlServerOptions.CommandTimeout(180) // Tăng thời gian chờ lên 180 giây
                );
            }

            optionsBuilder.ConfigureWarnings(warnings =>
                warnings.Ignore(Microsoft.EntityFrameworkCore.Diagnostics.RelationalEventId.PendingModelChangesWarning));
        }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);

            // 1. Cấu hình OnDelete chặn lỗi vòng lặp khóa ngoại
            modelBuilder.Entity<Progress>().HasOne(p => p.PT).WithMany().HasForeignKey(p => p.PTID).OnDelete(DeleteBehavior.Restrict);
            modelBuilder.Entity<Schedule>().HasOne(s => s.PT).WithMany().HasForeignKey(s => s.PTID).OnDelete(DeleteBehavior.Restrict);
            modelBuilder.Entity<CheckIn>().HasOne(c => c.PT).WithMany().HasForeignKey(c => c.PTID).OnDelete(DeleteBehavior.Restrict);
            modelBuilder.Entity<Incident>().HasOne(i => i.Account).WithMany().HasForeignKey(i => i.ReportedBy).OnDelete(DeleteBehavior.Restrict);
            modelBuilder.Entity<Incident>().HasOne(i => i.Equipment).WithMany().HasForeignKey(i => i.EquipmentID).OnDelete(DeleteBehavior.SetNull);
            modelBuilder.Entity<Incident>().HasOne(i => i.Branch).WithMany().HasForeignKey(i => i.BranchID).OnDelete(DeleteBehavior.SetNull);
            modelBuilder.Entity<Incident>().Property(i => i.Category).HasDefaultValue("Equipment");
            modelBuilder.Entity<Staff>().HasOne(s => s.PT).WithMany().HasForeignKey(s => s.PTID).OnDelete(DeleteBehavior.SetNull);
            modelBuilder.Entity<NotificationRead>().HasIndex(nr => new { nr.NotificationID, nr.AccountID }).IsUnique();
            modelBuilder.Entity<NotificationRead>().HasOne(nr => nr.Notification).WithMany().HasForeignKey(nr => nr.NotificationID).OnDelete(DeleteBehavior.Cascade);
            modelBuilder.Entity<NotificationRead>().HasOne(nr => nr.Account).WithMany().HasForeignKey(nr => nr.AccountID).OnDelete(DeleteBehavior.NoAction);
            modelBuilder.Entity<Staff>().HasOne(s => s.Branch).WithMany().HasForeignKey(s => s.BranchID).OnDelete(DeleteBehavior.Restrict);
            modelBuilder.Entity<Class>().HasOne(c => c.PT).WithMany().HasForeignKey(c => c.PTID).OnDelete(DeleteBehavior.Restrict);
            modelBuilder.Entity<Class>().HasOne(c => c.Branch).WithMany().HasForeignKey(c => c.BranchID).OnDelete(DeleteBehavior.Restrict);
            modelBuilder.Entity<Class>().HasOne(c => c.Room).WithMany().HasForeignKey(c => c.RoomID).OnDelete(DeleteBehavior.Restrict);
            modelBuilder.Entity<ClassEnrollment>().HasOne(e => e.Class).WithMany().HasForeignKey(e => e.ClassID).OnDelete(DeleteBehavior.Cascade);
            modelBuilder.Entity<ClassEnrollment>().HasOne(e => e.Member).WithMany().HasForeignKey(e => e.MemberID).OnDelete(DeleteBehavior.Restrict);
            modelBuilder.Entity<ClassSessionAttendance>(entity =>
            {
                entity.ToTable(t => t.HasCheckConstraint(
                    "CK_ClassSessionAttendances_Status",
                    "[AttendanceStatus] IN (N'Attended', N'Absent', N'Excused')"));
                entity.HasOne(a => a.Class).WithMany().HasForeignKey(a => a.ClassID).OnDelete(DeleteBehavior.Cascade);
                entity.HasOne(a => a.Member).WithMany().HasForeignKey(a => a.MemberID).OnDelete(DeleteBehavior.Restrict);
                entity.HasOne(a => a.MarkedByPT).WithMany().HasForeignKey(a => a.MarkedByPTID).OnDelete(DeleteBehavior.SetNull);
                entity.HasIndex(a => new { a.ClassID, a.MemberID, a.SessionDate }).IsUnique();
            });
            modelBuilder.Entity<Notification>().HasOne(n => n.Account).WithMany().HasForeignKey(n => n.AccountID).OnDelete(DeleteBehavior.Cascade);
            modelBuilder.Entity<Notification>().HasOne(n => n.Branch).WithMany().HasForeignKey(n => n.BranchID).OnDelete(DeleteBehavior.SetNull);

            // 2. TỰ ĐỘNG NẠP TẤT CẢ SEED DATA TỪ THƯ MỤC CONFIGURATIONS
            modelBuilder.Entity<Member>().Property(member => member.QrCardId).HasDefaultValueSql("NEWID()");
            modelBuilder.Entity<Member>().HasIndex(member => member.QrCardId).IsUnique();

            modelBuilder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);
        }

        public override int SaveChanges()
        {
            var newMembers = ChangeTracker.Entries<Member>()
                .Where(e => e.State == EntityState.Added && string.IsNullOrWhiteSpace(e.Entity.MemberCode))
                .Select(e => e.Entity)
                .ToList();

            int result = base.SaveChanges();

            if (newMembers.Count > 0)
            {
                foreach (var m in newMembers)
                {
                    if (m.MemberID > 0 && string.IsNullOrWhiteSpace(m.MemberCode))
                        m.MemberCode = $"HV{m.MemberID:D5}";
                }
                base.SaveChanges();
            }

            return result;
        }
    }
}
