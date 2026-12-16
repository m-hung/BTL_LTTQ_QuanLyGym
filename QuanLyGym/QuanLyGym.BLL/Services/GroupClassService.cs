using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.EntityFrameworkCore;
using QuanLyGym.BLL.Models;
using QuanLyGym.DAL;
using QuanLyGym.DAL.Entities;

namespace QuanLyGym.BLL.Services
{
    public class GroupClassService
    {
        private static GroupClassService? _instance;
        public static GroupClassService Instance => _instance ??= new GroupClassService();

        private static bool _initialized = false;
        private static readonly object _initLock = new object();

        private static void EnsureTablesSql(AppDbContext db)
        {
            const string sql = @"
IF OBJECT_ID('dbo.Classes', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.Classes (
        ClassID INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
        ClassName NVARCHAR(100) NOT NULL,
        ClassType NVARCHAR(50) NOT NULL,
        BranchID INT NOT NULL FOREIGN KEY REFERENCES dbo.Branches(BranchID),
        RoomID INT NOT NULL FOREIGN KEY REFERENCES dbo.Rooms(RoomID),
        PTID INT NOT NULL FOREIGN KEY REFERENCES dbo.PTs(PTID),
        DayOfWeek NVARCHAR(50) NOT NULL,
        StartTime TIME(7) NOT NULL,
        EndTime TIME(7) NOT NULL,
        MaxCapacity INT NOT NULL DEFAULT 25,
        Description NVARCHAR(500) NULL,
        Status BIT NOT NULL DEFAULT 1
    );
END

IF OBJECT_ID('dbo.ClassEnrollments', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.ClassEnrollments (
        EnrollmentID INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
        ClassID INT NOT NULL FOREIGN KEY REFERENCES dbo.Classes(ClassID) ON DELETE CASCADE,
        MemberID INT NOT NULL FOREIGN KEY REFERENCES dbo.Members(MemberID),
        EnrollmentDate DATETIME2(7) NOT NULL,
        AttendanceStatus NVARCHAR(20) NOT NULL DEFAULT 'Attended'
            CHECK (AttendanceStatus IN ('Registered', 'Attended', 'Absent', 'Cancelled')),
        Note NVARCHAR(255) NULL
    );
END";
            db.Database.ExecuteSqlRaw(sql);
        }

        /// <summary>
        /// Đảm bảo bảng Classes & ClassEnrollments tồn tại và có dữ liệu liên kết thực tế với Rooms, PTs, Branches, Members
        /// </summary>
        public void EnsureInitialized()
        {
            if (_initialized) return;
            lock (_initLock)
            {
                if (_initialized) return;
                try
                {
                    RoomService.Instance.EnsureInitialRooms();

                    using var db = new AppDbContext();
                    EnsureTablesSql(db);

                    if (!db.Classes.Any())
                    {
                        var rooms = db.Rooms.AsNoTracking().ToList();
                        var pts = db.PTs.AsNoTracking().ToList();
                        var branches = db.Branches.AsNoTracking().ToList();

                        if (rooms.Count > 0 && pts.Count > 0 && branches.Count > 0)
                        {
                            Room FindRoom(string keyword, int fallbackIdx) =>
                                rooms.FirstOrDefault(r => r.RoomName.Contains(keyword, StringComparison.OrdinalIgnoreCase))
                                ?? rooms.ElementAtOrDefault(fallbackIdx)
                                ?? rooms.First();

                            QuanLyGym.DAL.Entities.PT FindPT(string keyword, int fallbackIdx) =>
                                pts.FirstOrDefault(p => p.Specialization.Contains(keyword, StringComparison.OrdinalIgnoreCase) || p.FullName.Contains(keyword, StringComparison.OrdinalIgnoreCase))
                                ?? pts.ElementAtOrDefault(fallbackIdx)
                                ?? pts.First();

                            var roomYoga = FindRoom("Yoga", 4);
                            var roomBoxing = FindRoom("Boxing", 2);
                            var roomGym = FindRoom("Trung Tâm", 1);
                            var roomCardio = FindRoom("Cardio", 0);

                            var ptYoga = FindPT("Pilates", 1);
                            var ptBoxing = FindPT("Vũ Hoàng Long", 4);
                            var ptGym = FindPT("Powerlifting", 2);
                            var ptCardio = FindPT("Cardio", 3);
                            var ptNam = FindPT("Tăng cơ", 0);

                            var seedClasses = new List<Class>
                            {
                                new Class
                                {
                                    ClassName = "Pilates Trị Liệu Tư Thế & Giảm Đau Cột Sống",
                                    ClassType = "Pilates",
                                    BranchID = roomYoga.BranchID ?? branches[0].BranchID,
                                    RoomID = roomYoga.RoomID,
                                    PTID = ptYoga.PTID,
                                    DayOfWeek = "Thứ 7 - Chủ Nhật",
                                    StartTime = new TimeSpan(8, 30, 0),
                                    EndTime = new TimeSpan(10, 0, 0),
                                    MaxCapacity = 6,
                                    Description = "Phương pháp cân chỉnh khung xương chậu, cải thiện gù lưng cổ rùa và làm săn chắc cơ bụng cốt lõi Core.",
                                    Status = true
                                },
                                new Class
                                {
                                    ClassName = "Kickfit Tự Vệ & Cardio Boxing (Combat Zone)",
                                    ClassType = "Boxing",
                                    BranchID = roomBoxing.BranchID ?? branches[0].BranchID,
                                    RoomID = roomBoxing.RoomID,
                                    PTID = ptBoxing.PTID,
                                    DayOfWeek = "Thứ 3 - 5 - CN",
                                    StartTime = new TimeSpan(19, 30, 0),
                                    EndTime = new TimeSpan(20, 45, 0),
                                    MaxCapacity = 15,
                                    Description = "Sự kết hợp hoàn hảo giữa đấm bốc boxing, cùi chỏ muay thai và bài tập thể lực rèn luyện phản xạ nhanh nhẹn.",
                                    Status = true
                                },
                                new Class
                                {
                                    ClassName = "BodyPump – Rèn Luyện Sức Bền Cơ Bắp Toàn Thân",
                                    ClassType = "BodyPump",
                                    BranchID = roomGym.BranchID ?? branches[0].BranchID,
                                    RoomID = roomGym.RoomID,
                                    PTID = ptGym.PTID,
                                    DayOfWeek = "Thứ 2 - 4 - 6",
                                    StartTime = new TimeSpan(18, 30, 0),
                                    EndTime = new TimeSpan(19, 45, 0),
                                    MaxCapacity = 8,
                                    Description = "Tập luyện với thanh đòn tạ theo giai điệu bài hát sôi động tăng mật độ xương và săn chắc toàn bộ nhóm cơ.",
                                    Status = true
                                },
                                new Class
                                {
                                    ClassName = "Spinning RPM – Đua Xe Đạp Trong Nhà Đốt Mỡ Cấp Tốc",
                                    ClassType = "Spinning",
                                    BranchID = roomCardio.BranchID ?? branches[0].BranchID,
                                    RoomID = roomCardio.RoomID,
                                    PTID = ptCardio.PTID,
                                    DayOfWeek = "Thứ 3 - 5 - 7",
                                    StartTime = new TimeSpan(18, 0, 0),
                                    EndTime = new TimeSpan(19, 15, 0),
                                    MaxCapacity = 25,
                                    Description = "Âm nhạc bùng nổ kết hợp các bài leo dốc, chạy nước rút cường độ cao giúp tiêu hao 600 - 800 kcal mỗi buổi tập.",
                                    Status = true
                                },
                                new Class
                                {
                                    ClassName = "Hatha Yoga & Thiền Định Phục Hồi Năng Lượng",
                                    ClassType = "Yoga",
                                    BranchID = roomYoga.BranchID ?? branches[0].BranchID,
                                    RoomID = roomYoga.RoomID,
                                    PTID = ptNam.PTID,
                                    DayOfWeek = "Thứ 2 - 4 - 6",
                                    StartTime = new TimeSpan(7, 0, 0),
                                    EndTime = new TimeSpan(8, 15, 0),
                                    MaxCapacity = 20,
                                    Description = "Chuỗi động tác kéo giãn kết hợp hít thở sâu giúp giải tỏa căng thẳng, phục hồi cơ bắp và cải thiện giấc ngủ.",
                                    Status = true
                                }
                            };

                            db.Classes.AddRange(seedClasses);
                            db.SaveChanges();
                        }
                    }

                    if (!db.ClassEnrollments.Any())
                    {
                        var classes = db.Classes.OrderBy(c => c.ClassID).ToList();
                        var members = db.Members.OrderBy(m => m.MemberID).ToList();

                        if (classes.Count > 0 && members.Count > 0)
                        {
                            var enrollments = new List<ClassEnrollment>();
                            string[] sampleNotes =
                            {
                                "Đã xác nhận lịch tại quầy",
                                "Tập phản xạ & sức bền",
                                "Mượn găng tập phòng gym",
                                "Đăng ký buổi tối",
                                "Tăng thể lực & đốt mỡ",
                                "Đăng ký qua lễ tân",
                                "Học kỹ thuật cơ bản",
                                "Đặt chỗ thân thiết"
                            };

                            var baseDate = DateTime.Today;

                            void SeedForClass(Class cls, int activeCount, int attendedCount, int cancelledCount, int memberOffset)
                            {
                                for (int i = 0; i < activeCount; i++)
                                {
                                    var mem = members[(memberOffset + i) % members.Count];
                                    bool attended = i < attendedCount;
                                    enrollments.Add(new ClassEnrollment
                                    {
                                        ClassID = cls.ClassID,
                                        MemberID = mem.MemberID,
                                        EnrollmentDate = baseDate.AddDays(-(i % 4)),
                                        AttendanceStatus = attended ? "Attended" : "Absent",
                                        Note = sampleNotes[(memberOffset + i) % sampleNotes.Length]
                                    });
                                }

                                for (int i = 0; i < cancelledCount; i++)
                                {
                                    var mem = members[(memberOffset + activeCount + i) % members.Count];
                                    enrollments.Add(new ClassEnrollment
                                    {
                                        ClassID = cls.ClassID,
                                        MemberID = mem.MemberID,
                                        EnrollmentDate = baseDate.AddDays(-2),
                                        AttendanceStatus = "Cancelled",
                                        Note = "Báo vắng trước buổi học"
                                    });
                                }
                            }

                            if (classes.Count >= 1) SeedForClass(classes[0], 6, 3, 0, 0);
                            if (classes.Count >= 2) SeedForClass(classes[1], 8, 2, 1, 3);
                            if (classes.Count >= 3) SeedForClass(classes[2], 8, 4, 0, 6);
                            if (classes.Count >= 4) SeedForClass(classes[3], 10, 3, 1, 9);
                            if (classes.Count >= 5) SeedForClass(classes[4], 7, 2, 0, 12);

                            db.ClassEnrollments.AddRange(enrollments);
                            db.SaveChanges();
                        }
                    }

                    _initialized = true;
                }
                catch (Exception ex)
                {
                    System.Diagnostics.Debug.WriteLine($"[GroupClassService.EnsureInitialized] Error: {ex.Message}");
                }
            }
        }

        // =====================================================================
        // CLASSES CRUD & QUERIES
        // =====================================================================
        public List<GroupClassDto> GetGroupClasses(GroupClassFilterDto? filter = null)
        {
            EnsureInitialized();

            using var db = new AppDbContext();
            var query = db.Classes
                .Include(c => c.PT)
                .Include(c => c.Room)
                .Include(c => c.Branch)
                .AsNoTracking()
                .AsQueryable();

            if (filter != null)
            {
                if (!string.IsNullOrWhiteSpace(filter.Keyword))
                {
                    string kw = filter.Keyword.Trim().ToLower();
                    query = query.Where(c =>
                        c.ClassName.ToLower().Contains(kw) ||
                        c.ClassType.ToLower().Contains(kw) ||
                        c.Description.ToLower().Contains(kw) ||
                        c.DayOfWeek.ToLower().Contains(kw) ||
                        (c.PT != null && c.PT.FullName.ToLower().Contains(kw)) ||
                        (c.Room != null && c.Room.RoomName.ToLower().Contains(kw))
                    );
                }

                if (filter.PTID.HasValue && filter.PTID.Value > 0)
                    query = query.Where(c => c.PTID == filter.PTID.Value);

                if (filter.RoomID.HasValue && filter.RoomID.Value > 0)
                    query = query.Where(c => c.RoomID == filter.RoomID.Value);

                if (filter.BranchID.HasValue && filter.BranchID.Value > 0)
                    query = query.Where(c => c.BranchID == filter.BranchID.Value);
            }

            var list = query.OrderBy(c => c.ClassID).ToList();
            var activeCounts = db.ClassEnrollments
                .AsNoTracking()
                .Where(e => e.AttendanceStatus != "Cancelled")
                .GroupBy(e => e.ClassID)
                .Select(g => new { ClassID = g.Key, Count = g.Count() })
                .ToDictionary(x => x.ClassID, x => x.Count);

            var dtos = list.Select(c =>
            {
                int current = activeCounts.TryGetValue(c.ClassID, out int cnt) ? cnt : 0;
                return new GroupClassDto
                {
                    ClassID = c.ClassID,
                    ClassName = c.ClassName,
                    ClassType = string.IsNullOrWhiteSpace(c.ClassType) ? GuessClassType(c.ClassName) : c.ClassType,
                    Description = c.Description,
                    PTID = c.PTID,
                    PTName = c.PT?.FullName ?? "Chưa phân công",
                    PTSpecialization = c.PT?.Specialization ?? "Huấn luyện viên chuyên môn",
                    RoomID = c.RoomID,
                    RoomName = c.Room?.RoomName ?? "Phòng Studio",
                    BranchID = c.BranchID,
                    BranchName = c.Branch?.BranchName ?? "Toàn hệ thống",
                    ScheduleDays = c.DayOfWeek,
                    StartTime = c.StartTime,
                    EndTime = c.EndTime,
                    CurrentCount = current,
                    MaxCapacity = c.MaxCapacity,
                    IsActive = c.Status
                };
            }).ToList();

            if (filter != null && !string.IsNullOrWhiteSpace(filter.Status) && filter.Status != "Tất cả")
            {
                dtos = dtos.Where(d => d.StatusText == filter.Status).ToList();
            }

            return dtos;
        }

        public GroupClassSummaryDto GetClassSummary()
        {
            var all = GetGroupClasses();
            return new GroupClassSummaryDto
            {
                TotalClasses = all.Count,
                OpenClasses = all.Count(c => c.StatusText == "Mở ĐK"),
                FullClasses = all.Count(c => c.StatusText == "Đã đầy"),
                ClosedClasses = all.Count(c => c.StatusText == "Đã đóng")
            };
        }

        public (bool Success, string Message, int ClassID) AddGroupClass(GroupClassDto dto)
        {
            if (string.IsNullOrWhiteSpace(dto.ClassName))
                return (false, "Tên lớp học không được để trống.", 0);
            if (dto.RoomID <= 0)
                return (false, "Vui lòng chọn phòng tập / studio.", 0);
            if (dto.PTID <= 0)
                return (false, "Vui lòng chọn huấn luyện viên (PT) đứng lớp.", 0);
            if (dto.MaxCapacity <= 0)
                return (false, "Sĩ số tối đa phải lớn hơn 0.", 0);
            if (dto.EndTime <= dto.StartTime)
                return (false, "Giờ kết thúc phải sau giờ bắt đầu.", 0);

            try
            {
                EnsureInitialized();
                using var db = new AppDbContext();
                var room = db.Rooms.Find(dto.RoomID);
                if (room == null)
                    return (false, "Phòng tập đã chọn không tồn tại.", 0);

                int branchId = dto.BranchID > 0
                    ? dto.BranchID
                    : (room.BranchID ?? db.Branches.Select(b => b.BranchID).FirstOrDefault());

                var entity = new Class
                {
                    ClassName = dto.ClassName.Trim(),
                    ClassType = string.IsNullOrWhiteSpace(dto.ClassType) ? GuessClassType(dto.ClassName) : dto.ClassType.Trim(),
                    Description = dto.Description?.Trim() ?? string.Empty,
                    PTID = dto.PTID,
                    RoomID = dto.RoomID,
                    BranchID = branchId,
                    DayOfWeek = string.IsNullOrWhiteSpace(dto.ScheduleDays) ? "Thứ 2 - 4 - 6" : dto.ScheduleDays.Trim(),
                    StartTime = dto.StartTime,
                    EndTime = dto.EndTime,
                    MaxCapacity = dto.MaxCapacity,
                    Status = dto.IsActive
                };

                db.Classes.Add(entity);
                db.SaveChanges();
                return (true, "Tạo lớp học mới thành công!", entity.ClassID);
            }
            catch (Exception ex)
            {
                return (false, $"Lỗi khi tạo lớp học: {ex.Message}", 0);
            }
        }

        public (bool Success, string Message) UpdateGroupClass(GroupClassDto dto)
        {
            if (dto.ClassID <= 0)
                return (false, "Mã lớp học không hợp lệ.");
            if (string.IsNullOrWhiteSpace(dto.ClassName))
                return (false, "Tên lớp học không được để trống.");
            if (dto.PTID <= 0)
                return (false, "Vui lòng chọn huấn luyện viên (PT) đứng lớp.");
            if (dto.MaxCapacity <= 0)
                return (false, "Sĩ số tối đa phải lớn hơn 0.");
            if (dto.EndTime <= dto.StartTime)
                return (false, "Giờ kết thúc phải sau giờ bắt đầu.");

            try
            {
                using var db = new AppDbContext();
                var entity = db.Classes.Find(dto.ClassID);
                if (entity == null)
                    return (false, "Không tìm thấy lớp học cần cập nhật.");

                var room = db.Rooms.Find(dto.RoomID);

                entity.ClassName = dto.ClassName.Trim();
                entity.ClassType = string.IsNullOrWhiteSpace(dto.ClassType) ? GuessClassType(dto.ClassName) : dto.ClassType.Trim();
                entity.Description = dto.Description?.Trim() ?? string.Empty;
                entity.PTID = dto.PTID;
                entity.RoomID = dto.RoomID;
                if (dto.BranchID > 0) entity.BranchID = dto.BranchID;
                else if (room?.BranchID != null) entity.BranchID = room.BranchID.Value;
                entity.DayOfWeek = string.IsNullOrWhiteSpace(dto.ScheduleDays) ? entity.DayOfWeek : dto.ScheduleDays.Trim();
                entity.StartTime = dto.StartTime;
                entity.EndTime = dto.EndTime;
                entity.MaxCapacity = dto.MaxCapacity;
                entity.Status = dto.IsActive;

                db.SaveChanges();
                return (true, "Cập nhật thông tin lớp học thành công!");
            }
            catch (Exception ex)
            {
                return (false, $"Lỗi cập nhật: {ex.Message}");
            }
        }

        public (bool Success, string Message) UpdateClassActiveStatus(int classId, bool isActive)
        {
            try
            {
                using var db = new AppDbContext();
                var entity = db.Classes.Find(classId);
                if (entity == null)
                    return (false, "Không tìm thấy lớp học.");

                entity.Status = isActive;
                db.SaveChanges();
                return (true, isActive ? "Đã mở đăng ký lớp học!" : "Đã đóng đăng ký lớp học!");
            }
            catch (Exception ex)
            {
                return (false, $"Lỗi: {ex.Message}");
            }
        }

        public (bool Success, string Message) DeleteGroupClass(int classId)
        {
            try
            {
                using var db = new AppDbContext();
                var entity = db.Classes.Find(classId);
                if (entity == null)
                    return (false, "Không tìm thấy lớp học cần xóa.");

                db.Classes.Remove(entity);
                db.SaveChanges();
                return (true, "Đã xóa lớp học và danh sách đăng ký liên quan!");
            }
            catch (Exception ex)
            {
                return (false, $"Lỗi khi xóa: {ex.Message}");
            }
        }

        // =====================================================================
        // ENROLLMENTS & 1-CLICK ATTENDANCE
        // =====================================================================
        public List<ClassRegistrationDto> GetEnrollments(ClassAttendanceFilterDto? filter = null)
        {
            EnsureInitialized();

            using var db = new AppDbContext();
            var query = db.ClassEnrollments
                .Include(e => e.Member)
                    .ThenInclude(m => m!.Branch)
                .Include(e => e.Class)
                    .ThenInclude(c => c!.PT)
                .Include(e => e.Class)
                    .ThenInclude(c => c!.Room)
                .Include(e => e.Class)
                    .ThenInclude(c => c!.Branch)
                .AsNoTracking()
                .AsQueryable();

            if (filter != null)
            {
                if (!string.IsNullOrWhiteSpace(filter.Keyword))
                {
                    string kw = filter.Keyword.Trim().ToLower();
                    query = query.Where(e =>
                        (e.Member != null && (e.Member.FullName.ToLower().Contains(kw) || e.Member.Phone.ToLower().Contains(kw))) ||
                        (e.Class != null && e.Class.ClassName.ToLower().Contains(kw)) ||
                        e.Note.ToLower().Contains(kw)
                    );
                }

                if (filter.ClassID.HasValue && filter.ClassID.Value > 0)
                    query = query.Where(e => e.ClassID == filter.ClassID.Value);

                if (!string.IsNullOrWhiteSpace(filter.Status) && filter.Status != "Tất cả")
                    query = query.Where(e => e.AttendanceStatus == filter.Status);

                if (filter.SpecificDate.HasValue)
                {
                    var d = filter.SpecificDate.Value.Date;
                    query = query.Where(e => e.EnrollmentDate.Date == d);
                }
            }

            return query
                .OrderByDescending(e => e.EnrollmentDate)
                .ThenByDescending(e => e.EnrollmentID)
                .Select(e => new ClassRegistrationDto
                {
                    EnrollmentID = e.EnrollmentID,
                    ClassID = e.ClassID,
                    ClassName = e.Class != null ? e.Class.ClassName : "Lớp học nhóm",
                    ScheduleDisplay = e.Class != null
                        ? $"{e.Class.DayOfWeek} ({e.Class.StartTime:hh\\:mm} - {e.Class.EndTime:hh\\:mm})"
                        : "",
                    PTName = e.Class != null && e.Class.PT != null ? e.Class.PT.FullName : "Chưa phân công",
                    RoomName = e.Class != null && e.Class.Room != null ? e.Class.Room.RoomName : "Phòng Studio",
                    BranchName = e.Class != null && e.Class.Branch != null ? e.Class.Branch.BranchName : "",
                    MemberID = e.MemberID,
                    MemberName = e.Member != null ? e.Member.FullName : "Hội viên",
                    MemberPhone = e.Member != null ? e.Member.Phone : "",
                    MemberEmail = e.Member != null ? e.Member.Email : "",
                    MemberGender = e.Member != null ? e.Member.Gender : "",
                    MemberDateOfBirth = e.Member != null ? e.Member.DateOfBirth : null,
                    MemberAddress = e.Member != null ? e.Member.Address : "",
                    MemberBranchName = e.Member != null && e.Member.Branch != null ? e.Member.Branch.BranchName : "",
                    EnrollmentDate = e.EnrollmentDate,
                    AttendanceStatus = e.AttendanceStatus,
                    Note = e.Note
                })
                .ToList();
        }

        public ClassAttendanceSummaryDto GetAttendanceSummary(int? classId = null)
        {
            EnsureInitialized();

            using var db = new AppDbContext();
            var query = db.ClassEnrollments.AsNoTracking().AsQueryable();
            if (classId.HasValue && classId.Value > 0)
                query = query.Where(e => e.ClassID == classId.Value);

            var statuses = query.Select(e => e.AttendanceStatus).ToList();
            return new ClassAttendanceSummaryDto
            {
                TotalEnrollments = statuses.Count,
                AttendedCount = statuses.Count(s => s == "Attended"),
                AbsentOrWaitingCount = statuses.Count(s => s == "Absent"),
                CancelledCount = statuses.Count(s => s == "Cancelled")
            };
        }

        public (bool Success, string Message) RegisterMemberToClass(int classId, int memberId, string note)
        {
            if (classId <= 0) return (false, "Vui lòng chọn lớp học nhóm.");
            if (memberId <= 0) return (false, "Vui lòng chọn học viên.");

            try
            {
                EnsureInitialized();
                using var db = new AppDbContext();
                var cls = db.Classes.Find(classId);
                if (cls == null)
                    return (false, "Lớp học không tồn tại.");

                if (!cls.Status)
                    return (false, "Lớp học này hiện đã đóng đăng ký.");

                bool alreadyActive = db.ClassEnrollments.Any(e =>
                    e.ClassID == classId && e.MemberID == memberId && e.AttendanceStatus != "Cancelled");
                if (alreadyActive)
                    return (false, "Hội viên này đã có tên trong danh sách tham gia lớp.");

                int currentActive = db.ClassEnrollments.Count(e => e.ClassID == classId && e.AttendanceStatus != "Cancelled");
                if (currentActive >= cls.MaxCapacity)
                    return (false, $"Lớp học đã đạt sĩ số tối đa ({currentActive}/{cls.MaxCapacity}).");

                var enrollment = new ClassEnrollment
                {
                    ClassID = classId,
                    MemberID = memberId,
                    EnrollmentDate = DateTime.Now,
                    AttendanceStatus = "Absent",
                    Note = string.IsNullOrWhiteSpace(note) ? "Đăng ký tại quầy lễ tân" : note.Trim()
                };

                db.ClassEnrollments.Add(enrollment);
                db.SaveChanges();
                return (true, "Đăng ký học viên vào lớp thành công!");
            }
            catch (Exception ex)
            {
                return (false, $"Lỗi đăng ký: {ex.Message}");
            }
        }

        public (bool Success, string Message) UpdateAttendanceStatus(int enrollmentId, string newStatus)
        {
            try
            {
                using var db = new AppDbContext();
                var enrollment = db.ClassEnrollments.Find(enrollmentId);
                if (enrollment == null)
                    return (false, "Không tìm thấy lượt đăng ký.");

                var cls = db.Classes.Find(enrollment.ClassID);
                if (cls != null && enrollment.AttendanceStatus == "Cancelled" && newStatus != "Cancelled")
                {
                    int currentActive = db.ClassEnrollments.Count(e => e.ClassID == cls.ClassID && e.AttendanceStatus != "Cancelled");
                    if (currentActive >= cls.MaxCapacity)
                        return (false, $"Không thể khôi phục vì lớp '{cls.ClassName}' đã đầy sĩ số ({currentActive}/{cls.MaxCapacity}).");
                }

                enrollment.AttendanceStatus = newStatus;
                db.SaveChanges();
                return (true, "Đã cập nhật trạng thái điểm danh.");
            }
            catch (Exception ex)
            {
                return (false, $"Lỗi điểm danh: {ex.Message}");
            }
        }

        public (bool Success, string Message) DeleteEnrollment(int enrollmentId)
        {
            try
            {
                using var db = new AppDbContext();
                var enrollment = db.ClassEnrollments.Find(enrollmentId);
                if (enrollment == null)
                    return (false, "Không tìm thấy lượt đăng ký.");

                db.ClassEnrollments.Remove(enrollment);
                db.SaveChanges();
                return (true, "Đã xóa lượt đăng ký khỏi danh sách!");
            }
            catch (Exception ex)
            {
                return (false, $"Lỗi khi xóa: {ex.Message}");
            }
        }

        // =====================================================================
        // LOOKUPS FOR DROPDOWNS
        // =====================================================================
        public List<GroupClassLookupDto> GetClassLookups()
        {
            EnsureInitialized();
            using var db = new AppDbContext();

            var classes = db.Classes
                .Include(c => c.Room)
                .Include(c => c.Branch)
                .AsNoTracking()
                .OrderBy(c => c.ClassName)
                .ToList();

            var counts = db.ClassEnrollments
                .AsNoTracking()
                .Where(e => e.AttendanceStatus != "Cancelled")
                .GroupBy(e => e.ClassID)
                .Select(g => new { ClassID = g.Key, Count = g.Count() })
                .ToDictionary(x => x.ClassID, x => x.Count);

            return classes.Select(c => new GroupClassLookupDto
            {
                ClassID = c.ClassID,
                ClassName = c.ClassName,
                ScheduleDisplay = $"{c.DayOfWeek} ({c.StartTime:hh\\:mm} - {c.EndTime:hh\\:mm})",
                RoomName = c.Room?.RoomName ?? "",
                CurrentCount = counts.TryGetValue(c.ClassID, out int cnt) ? cnt : 0,
                MaxCapacity = c.MaxCapacity,
                IsActive = c.Status
            }).ToList();
        }

        public List<PTLookupDto> GetPTLookups()
        {
            using var db = new AppDbContext();
            return db.PTs
                .AsNoTracking()
                .Where(p => p.Status)
                .OrderBy(p => p.FullName)
                .Select(p => new PTLookupDto
                {
                    PTID = p.PTID,
                    FullName = p.FullName,
                    Specialization = p.Specialization
                })
                .ToList();
        }

        public List<RoomLookupDto> GetRoomLookups()
        {
            RoomService.Instance.EnsureInitialRooms();
            using var db = new AppDbContext();
            return db.Rooms
                .Include(r => r.Branch)
                .AsNoTracking()
                .Where(r => r.Status)
                .OrderBy(r => r.RoomName)
                .Select(r => new RoomLookupDto
                {
                    RoomID = r.RoomID,
                    RoomName = r.RoomName,
                    BranchID = r.BranchID,
                    BranchName = r.Branch != null ? r.Branch.BranchName : ""
                })
                .ToList();
        }

        public List<MemberLookupDto> GetMemberLookups()
        {
            using var db = new AppDbContext();
            return db.Members
                .AsNoTracking()
                .OrderBy(m => m.FullName)
                .Select(m => new MemberLookupDto
                {
                    MemberID = m.MemberID,
                    FullName = m.FullName,
                    Phone = m.Phone
                })
                .ToList();
        }

        public static string GuessClassType(string className)
        {
            string lower = (className ?? string.Empty).ToLower();
            if (lower.Contains("pilates")) return "Pilates";
            if (lower.Contains("box") || lower.Contains("kickfit") || lower.Contains("combat")) return "Boxing";
            if (lower.Contains("bodypump") || lower.Contains("tạ") || lower.Contains("strength")) return "BodyPump";
            if (lower.Contains("spin") || lower.Contains("đạp xe") || lower.Contains("cardio")) return "Spinning";
            if (lower.Contains("zumba") || lower.Contains("dance")) return "Zumba";
            if (lower.Contains("hiit")) return "HIIT";
            return "Yoga";
        }
    }
}
