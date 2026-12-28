using Microsoft.EntityFrameworkCore;
using QuanLyGym.DAL;
using QuanLyGym.DAL.Entities;

namespace QuanLyGym.BLL.Services
{
    public sealed record QrCheckInBranch(int Id, string Name)
    {
        public override string ToString() => Name;
    }

    public sealed record QrCheckInVisit(string Name, string Code, string Package, DateTime Time, string Method, string Status = "Approved");

    public enum QrCheckInStatus { Accepted, InvalidCode, InvalidAccount, InvalidBranch, InvalidMembership, WrongBranch, Duplicate, ExpiredMembership, NoMembership }

    public sealed record QrCheckInMember(string Name, string Code, string Method, string? Package = null, DateTime? EndDate = null);
    public sealed record QrCheckInResult(QrCheckInStatus Status, string Detail, QrCheckInVisit? Visit = null, QrCheckInMember? Member = null);

    public sealed class QrCheckInService
    {
        private const string Prefix = "GYM-";
        private const string CameraMethod = "Camera QR";
        private const string ManualMethod = "Nhập mã / USB";

        public static string FormatCode(Guid code) => $"{Prefix}{code:N}".ToUpperInvariant();

        public async Task<List<QrCheckInBranch>> GetBranchesAsync()
        {
            using var db = new AppDbContext();
            return await db.Branches.AsNoTracking().Where(branch => branch.Status)
                .OrderBy(branch => branch.BranchID)
                .Select(branch => new QrCheckInBranch(branch.BranchID, branch.BranchName)).ToListAsync();
        }

        public async Task<List<QrCheckInVisit>> GetTodayAsync(int branchId)
        {
            using var db = new AppDbContext();
            DateTime today = DateTime.Today;
            DateTime tomorrow = today.AddDays(1);
            var rows = await db.CheckIns.AsNoTracking()
                .Where(row => row.BranchID == branchId && row.CheckInTime >= today && row.CheckInTime < tomorrow &&
                    (row.Method == CameraMethod || row.Method == ManualMethod))
                .OrderByDescending(row => row.CheckInTime).ThenByDescending(row => row.CheckInID)
                .Select(row => new { row.Member!.FullName, row.Member.QrCardId, row.Note, row.CheckInTime, row.Method, row.Status })
                .ToListAsync();
            return rows.Select(row => new QrCheckInVisit(row.FullName, FormatCode(row.QrCardId), row.Note,
                row.CheckInTime, row.Method!, row.Status ?? "Approved")).ToList();
        }

        public async Task<QrCheckInResult> CheckInAsync(int adminId, int branchId, string input, bool fromCamera)
        {
            string code = (input ?? string.Empty).Trim();
            Guid cardId = Guid.Empty;
            string? memberCodeLookup = null;
            int? parsedMemberId = null;

            if (code.StartsWith(Prefix, StringComparison.OrdinalIgnoreCase))
            {
                string raw = code[Prefix.Length..].Trim();
                if (!Guid.TryParse(raw, out cardId) || cardId == Guid.Empty)
                    return new(QrCheckInStatus.InvalidCode, "Dùng mã QR hoặc mã thẻ trên thẻ tập của hội viên.");
            }
            else if (Guid.TryParse(code, out Guid parsedGuid) && parsedGuid != Guid.Empty)
            {
                cardId = parsedGuid;
            }
            else if (!string.IsNullOrWhiteSpace(code))
            {
                memberCodeLookup = code.ToUpperInvariant();
                var hvMatch = System.Text.RegularExpressions.Regex.Match(memberCodeLookup, @"^HV[-_ ]*0*([1-9]\d*)$");
                if (hvMatch.Success && int.TryParse(hvMatch.Groups[1].Value, out int hvId))
                {
                    parsedMemberId = hvId;
                    memberCodeLookup = $"HV{hvId:D5}";
                }
            }
            else
            {
                return new(QrCheckInStatus.InvalidCode, "Dùng mã QR hoặc mã thẻ trên thẻ tập của hội viên.");
            }

            string rawCodeUpper = code.ToUpperInvariant();
            using var db = new AppDbContext();
            var adminOk = await db.Accounts.AsNoTracking()
                .AnyAsync(a => a.AccountID == adminId && a.Role == "Admin" && a.Status);
            if (!adminOk)
                return new(QrCheckInStatus.InvalidAccount, "Tài khoản hiện tại không có quyền check-in tại quầy.");

            var branchName = await db.Branches.AsNoTracking()
                .Where(b => b.BranchID == branchId && b.Status)
                .Select(b => b.BranchName)
                .FirstOrDefaultAsync();
            if (branchName == null)
                return new(QrCheckInStatus.InvalidBranch, "Chọn một chi nhánh đang hoạt động.");

            var memberRow = await db.Members.AsNoTracking()
                .Where(item => cardId != Guid.Empty
                    ? item.QrCardId == cardId
                    : (item.MemberCode == rawCodeUpper || item.MemberCode == memberCodeLookup || (parsedMemberId.HasValue && item.MemberID == parsedMemberId.Value)))
                .OrderByDescending(item => item.MemberCode == rawCodeUpper)
                .ThenBy(item => item.MemberID)
                .Select(item => new
                {
                    item.MemberID,
                    item.MemberCode,
                    item.FullName,
                    item.QrCardId,
                    MemberActive = item.Account == null || item.Account.Status
                })
                .FirstOrDefaultAsync();

            if (memberRow == null)
                return new(QrCheckInStatus.InvalidCode, "Không tìm thấy thẻ hội viên.");
            if (!memberRow.MemberActive)
                return new(QrCheckInStatus.InvalidAccount, $"{memberRow.FullName} · Tài khoản hội viên đã bị khóa.");

            int memberId = memberRow.MemberID;
            if (cardId == Guid.Empty)
                cardId = memberRow.QrCardId;
            string displayCode = cardId != Guid.Empty
                ? FormatCode(cardId)
                : (!string.IsNullOrWhiteSpace(memberRow.MemberCode) ? memberRow.MemberCode : $"HV{memberId:D5}");


            await using var transaction = await db.Database.BeginTransactionAsync();
            string lockKey = $"QuanLyGym:QrCheckIn:{memberId}";
            await db.Database.ExecuteSqlInterpolatedAsync($@"
DECLARE @result int;
EXEC @result = sys.sp_getapplock @Resource = {lockKey}, @LockMode = 'Exclusive', @LockOwner = 'Transaction', @LockTimeout = 5000;
IF @result < 0 THROW 51001, 'Could not lock check-in.', 1;");

            DateTime now = DateTime.Now;
            DateTime today = now.Date;
            DateTime tomorrow = today.AddDays(1);
            DateTime earliest = now.AddMinutes(-5);
            var membership = await db.Memberships
                .Where(item => item.MemberID == memberId &&
                    (item.Status == "Đang hoạt động" || item.Status == "Hoạt động" || item.Status == "Active" || item.Status == "Hoáº¡t Ä‘á»™ng") &&
                    item.StartDate < tomorrow && item.EndDate >= today)
                .Select(item => new
                {
                    item.MembershipID,
                    item.EndDate,
                    PackageName = item.Package!.PackageName,
                    AtBranch = item.BranchID == branchId || item.BranchID == null || (item.Package != null && (item.Package.BranchID == null || item.Package.BranchID == branchId)),
                    Previous = db.CheckIns.Where(visit => visit.MemberID == memberId && visit.Status == "Approved" &&
                        visit.PTID == null && visit.CheckInTime >= earliest && visit.CheckInTime <= now)
                        .Max(visit => (DateTime?)visit.CheckInTime)
                })
                .OrderByDescending(item => item.AtBranch)
                .ThenByDescending(item => item.EndDate).ThenByDescending(item => item.MembershipID)
                .FirstOrDefaultAsync();
            string method = fromCamera ? CameraMethod : ManualMethod;
            var memberDetails = new QrCheckInMember(memberRow.FullName, displayCode, method);
            if (membership == null)
            {
                var latest = await db.Memberships
                    .Where(item => item.MemberID == memberId)
                    .OrderByDescending(item => item.EndDate >= today)
                    .ThenByDescending(item => item.EndDate).ThenByDescending(item => item.MembershipID)
                    .Select(item => new { item.EndDate, item.Status, PackageName = item.Package!.PackageName })
                    .FirstOrDefaultAsync();
                if (latest == null)
                {
                    const string note = "Chưa có gói tập";
                    db.CheckIns.Add(new CheckIn
                    {
                        MemberID = memberId,
                        BranchID = branchId,
                        CheckInTime = now,
                        Status = "Rejected",
                        Method = method,
                        Note = note
                    });
                    await db.SaveChangesAsync();
                    await transaction.CommitAsync();
                    var rejectedVisit = new QrCheckInVisit(memberRow.FullName, displayCode, note, now, method, "Rejected");
                    return new(QrCheckInStatus.NoMembership, "Hội viên cần đăng ký gói tập trước khi vào.", rejectedVisit, memberDetails);
                }

                memberDetails = memberDetails with { Package = latest.PackageName, EndDate = latest.EndDate };
                bool isExpired = latest.EndDate < today;
                bool isPending = string.Equals(latest.Status, "Pending", StringComparison.OrdinalIgnoreCase);
                string invalidNote = isExpired
                    ? $"{latest.PackageName} (Hết hạn)"
                    : isPending
                        ? $"{latest.PackageName} (Chưa thanh toán)"
                        : $"{latest.PackageName} (Không hợp lệ)";
                db.CheckIns.Add(new CheckIn
                {
                    MemberID = memberId,
                    BranchID = branchId,
                    CheckInTime = now,
                    Status = "Rejected",
                    Method = method,
                    Note = invalidNote
                });
                await db.SaveChangesAsync();
                await transaction.CommitAsync();
                var invalidVisit = new QrCheckInVisit(memberRow.FullName, displayCode, invalidNote, now, method, "Rejected");
                string invalidMessage = isPending
                    ? "Gói tập chưa thanh toán."
                    : "Gói tập chưa bắt đầu hoặc hiện không hoạt động.";
                return isExpired
                    ? new(QrCheckInStatus.ExpiredMembership, "Hướng dẫn hội viên gia hạn gói tập.", invalidVisit, memberDetails)
                    : new(QrCheckInStatus.InvalidMembership, invalidMessage, invalidVisit, memberDetails);
            }

            memberDetails = memberDetails with { Package = membership.PackageName, EndDate = membership.EndDate };
            if (membership.Previous is DateTime recent)
                return new(QrCheckInStatus.Duplicate, $"Đã vào cửa lúc {recent:HH:mm:ss}. Vui lòng đợi đủ 5 phút.", Member: memberDetails);

            string packageName = membership.PackageName;


            db.CheckIns.Add(new CheckIn
            {
                MemberID = memberId,
                BranchID = branchId,
                CheckInTime = now,
                Status = "Approved",
                Method = method,
                Note = packageName
            });
            await db.SaveChangesAsync();
            await transaction.CommitAsync();
            var visit = new QrCheckInVisit(memberRow.FullName, displayCode, packageName, now, method);
            return new(QrCheckInStatus.Accepted, $"Gói tập còn hiệu lực. Đã ghi nhận lượt vào tại {branchName}.", visit, memberDetails);
        }
    }
}
