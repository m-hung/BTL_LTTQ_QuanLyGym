using Microsoft.EntityFrameworkCore;
using QuanLyGym.DAL;
using QuanLyGym.DAL.Entities;
using System.Globalization;
using System.Net;
using System.Security.Cryptography;
using System.Text;

namespace QuanLyGym.BLL.Services;

public sealed class MembershipPurchaseOption
{
    public Package Package { get; init; } = null!;
    public Membership? CurrentMembership { get; init; }
    public bool IsUpgrade { get; init; }
    public decimal AmountDue { get; init; }
}

public sealed class MembershipPaymentSession
{
    public int MembershipID { get; init; }
    public decimal Amount { get; init; }
    public string PaymentUrl { get; init; } = string.Empty;
}

/// <summary>
/// Nghiệp vụ mua/nâng cấp gói dùng chung cho member, admin và PT.
/// Bản ghi Pending được tạo trong Memberships; sau khi VNPay xác nhận thành công,
/// bản ghi này trở thành Active và các màn hình PT tự đọc được gói mới từ cùng nguồn dữ liệu.
/// </summary>
public sealed class MembershipPurchaseService
{
    private static readonly Lazy<MembershipPurchaseService> _instance = new(() => new MembershipPurchaseService());
    public static MembershipPurchaseService Instance => _instance.Value;
    private MembershipPurchaseService() { }

    private static int TierRank(Package package)
    {
        string name = package.PackageName ?? string.Empty;
        if (name.Contains("diamond", StringComparison.OrdinalIgnoreCase) ||
            name.Contains("kim cương", StringComparison.OrdinalIgnoreCase) ||
            name.Contains("vip", StringComparison.OrdinalIgnoreCase)) return 4;
        if (name.Contains("gold", StringComparison.OrdinalIgnoreCase) ||
            name.Contains("vàng", StringComparison.OrdinalIgnoreCase)) return 3;
        if (name.Contains("silver", StringComparison.OrdinalIgnoreCase) ||
            name.Contains("bạc", StringComparison.OrdinalIgnoreCase)) return 2;
        return 1;
    }

    public Membership? GetCurrentMembership(int memberId)
    {
        if (memberId <= 0) return null;
        using var db = new AppDbContext();
        var today = DateTime.Today;
        return db.Memberships.AsNoTracking().Include(m => m.Package)
            .Where(m => m.MemberID == memberId &&
                (m.Status == "Active" || m.Status == "Đang hoạt động") &&
                m.EndDate >= today)
            .OrderByDescending(m => m.EndDate).ThenByDescending(m => m.MembershipID)
            .FirstOrDefault();
    }

    public List<MembershipPurchaseOption> GetOptions(int memberId)
    {
        using var db = new AppDbContext();
        var current = GetCurrentMembership(memberId);
        var packages = db.Packages.AsNoTracking().Where(p => p.Status).OrderBy(p => p.Price).ToList();

        // Xác định cấp gói theo hạng (Diamond > Gold > Silver > Classic),
        // vì dữ liệu cũ có thể có giá niêm yết thay đổi giữa các đợt seed.
        if (current != null)
        {
            int currentRank = TierRank(current.Package!);
            packages = packages
                .Where(p => TierRank(p) > currentRank ||
                            (TierRank(p) == currentRank && p.Price > current.Package!.Price))
                .Where(p => p.Price > current.Package!.Price)
                .ToList();
        }

        return packages.Select(p => new MembershipPurchaseOption
        {
            Package = p,
            CurrentMembership = current,
            IsUpgrade = current != null,
            AmountDue = current == null ? p.Price : Math.Max(0m, p.Price - current.Package!.Price)
        }).ToList();
    }

    public bool CreatePaymentSession(int memberId, int packageId, out MembershipPaymentSession? session, out string message)
    {
        session = null;
        message = string.Empty;
        try
        {
            using var db = new AppDbContext();
            var member = db.Members.Find(memberId);
            var package = db.Packages.FirstOrDefault(p => p.PackageID == packageId && p.Status);
            if (member == null) { message = "Không tìm thấy hồ sơ hội viên."; return false; }
            if (package == null) { message = "Gói tập không tồn tại hoặc đã ngừng bán."; return false; }

            var today = DateTime.Today;
            var current = db.Memberships.Include(m => m.Package)
                .Where(m => m.MemberID == memberId &&
                    (m.Status == "Active" || m.Status == "Đang hoạt động") &&
                    m.EndDate >= today)
                .OrderByDescending(m => m.EndDate).ThenByDescending(m => m.MembershipID)
                .FirstOrDefault();
            // Đơn Pending cũ chưa thanh toán không được chặn member mua lại.
            // Đóng các phiên cũ trước khi tạo phiên VNPay mới để tránh đơn treo.
            var pending = db.Memberships.Where(m => m.MemberID == memberId && m.Status == "Pending").ToList();
            foreach (var oldPending in pending) oldPending.Status = "Cancelled";

            decimal amount = current == null ? package.Price : package.Price - current.Package!.Price;
            if (current != null && amount <= 0)
            {
                message = "Chỉ có thể nâng cấp lên gói có giá cao hơn gói hiện tại.";
                return false;
            }

            var now = DateTime.Now;
            var newMembership = new Membership
            {
                MemberID = memberId,
                PackageID = package.PackageID,
                Price = amount,
                PriceAtPurchase = amount,
                RegisterDate = now,
                StartDate = now,
                EndDate = now.AddDays(package.Duration > 0 ? package.Duration : 30),
                UsedPTSessions = 0,
                Status = "Pending",
                BranchID = member.BranchID,
                CreatedAt = now
            };
            db.Memberships.Add(newMembership);
            db.SaveChanges();

            session = new MembershipPaymentSession
            {
                MembershipID = newMembership.MembershipID,
                Amount = amount,
                PaymentUrl = string.Empty
            };
            message = $"Đã tạo phiên thanh toán mô phỏng cho gói {package.PackageName}.";
            return true;
        }
        catch (Exception ex)
        {
            message = "Không thể mở thanh toán VNPay: " + ex.Message;
            return false;
        }
    }

    // Giữ API cũ cho các màn hình khác, nhưng giờ chỉ tạo phiên thanh toán.
    public bool RequestPurchase(int memberId, int packageId, out string message) =>
        CreatePaymentSession(memberId, packageId, out _, out message);

    public bool CompleteLocalPayment(int membershipId, out string message)
    {
        message = string.Empty;
        try
        {
            using var db = new AppDbContext();
            var membership = db.Memberships.Include(m => m.Member).Include(m => m.Package)
                .FirstOrDefault(m => m.MembershipID == membershipId && m.Status == "Pending");
            if (membership == null) { message = "Giao dịch không tồn tại hoặc đã được xử lý."; return false; }

            var today = DateTime.Today;
            var oldMemberships = db.Memberships.Where(m => m.MemberID == membership.MemberID &&
                m.MembershipID != membership.MembershipID &&
                (m.Status == "Active" || m.Status == "Đang hoạt động") &&
                m.EndDate >= today).ToList();
            foreach (var old in oldMemberships) old.Status = "Hết hạn";
            membership.Status = "Active";
            membership.StartDate = DateTime.Now;
            membership.EndDate = membership.StartDate.AddDays(membership.Package?.Duration > 0 ? membership.Package.Duration : 30);
            db.SaveChanges();
            NotificationService.Instance.CreateNotification(membership.Member?.AccountID,
                "Thanh toán thành công", $"Gói {membership.Package?.PackageName} đã được kích hoạt tự động.",
                "System", "Member", membership.BranchID);
            NotificationService.Instance.NotifyAdmins(
                "Member đã mua/nâng cấp gói tập",
                $"Hội viên {membership.Member?.FullName} đã thanh toán thành công gói {membership.Package?.PackageName}. Dữ liệu hội viên và doanh thu đã được cập nhật.",
                "System", membership.BranchID);
            NotificationService.Instance.CreateNotification(
                null,
                "Cập nhật gói tập hội viên",
                $"Hội viên {membership.Member?.FullName} đã kích hoạt gói {membership.Package?.PackageName}. PT phụ trách có thể tải lại tab Hội viên để xem số buổi mới.",
                "System", "PT", membership.BranchID);
            message = $"Thanh toán thành công. Gói {membership.Package?.PackageName} đã được kích hoạt.";
            return true;
        }
        catch (Exception ex) { message = "Không thể xác nhận thanh toán: " + ex.Message; return false; }
    }

    public bool CompleteVnPayPayment(string returnUrl, out string message)
    {
        message = string.Empty;
        try
        {
            var values = ParseQuery(new Uri(returnUrl).Query);
            if (!VerifyVnPaySignature(values)) { message = "Chữ ký phản hồi VNPay không hợp lệ."; return false; }
            if (!values.TryGetValue("vnp_TxnRef", out var txnRef) || !int.TryParse(txnRef, out var membershipId))
            { message = "Không xác định được giao dịch gói tập."; return false; }
            if (!values.TryGetValue("vnp_ResponseCode", out var responseCode) || responseCode != "00" ||
                (values.TryGetValue("vnp_TransactionStatus", out var txStatus) && txStatus != "00"))
            { message = "Thanh toán chưa thành công hoặc đã bị hủy."; return false; }

            using var db = new AppDbContext();
            var membership = db.Memberships.Include(m => m.Member).Include(m => m.Package)
                .FirstOrDefault(m => m.MembershipID == membershipId && m.Status == "Pending");
            if (membership == null) { message = "Giao dịch đã được xử lý hoặc không tồn tại."; return false; }
            if (!values.TryGetValue("vnp_Amount", out var amountText) ||
                !long.TryParse(amountText, out var amountInVndCents) ||
                amountInVndCents != decimal.ToInt64(membership.PriceAtPurchase * 100m))
            { message = "Số tiền giao dịch không khớp với đơn hàng."; return false; }

            var today = DateTime.Today;
            var oldMemberships = db.Memberships.Where(m => m.MemberID == membership.MemberID &&
                m.MembershipID != membership.MembershipID &&
                (m.Status == "Active" || m.Status == "Đang hoạt động") &&
                m.StartDate <= today && m.EndDate >= today).ToList();
            foreach (var old in oldMemberships) old.Status = "Hết hạn";
            membership.Status = "Active";
            membership.StartDate = DateTime.Now;
            membership.EndDate = membership.StartDate.AddDays(membership.Package?.Duration > 0 ? membership.Package.Duration : 30);
            db.SaveChanges();
            NotificationService.Instance.CreateNotification(membership.Member?.AccountID,
                "Thanh toán thành công", $"Gói {membership.Package?.PackageName} đã được kích hoạt tự động.",
                "System", "Member", membership.BranchID);
            message = $"Thanh toán thành công. Gói {membership.Package?.PackageName} đã được kích hoạt.";
            return true;
        }
        catch (Exception ex) { message = "Không thể xác nhận thanh toán: " + ex.Message; return false; }
    }

    public void CancelPaymentSession(int membershipId)
    {
        try
        {
            using var db = new AppDbContext();
            var membership = db.Memberships.FirstOrDefault(m => m.MembershipID == membershipId && m.Status == "Pending");
            if (membership == null) return;
            membership.Status = "Cancelled";
            db.SaveChanges();
        }
        catch { /* Không làm hỏng thao tác đóng cửa sổ thanh toán. */ }
    }

    private static string BuildVnPayUrl(string txnRef, decimal amount, string packageName)
    {
        var tmnCode = GetSetting("QUANLYGYM_VNPAY_TMN_CODE", "VnPayTmnCode");
        var secret = GetSetting("QUANLYGYM_VNPAY_HASH_SECRET", "VnPayHashSecret");
        var returnUrl = GetSetting("QUANLYGYM_VNPAY_RETURN_URL", "VnPayReturnUrl") ?? "https://localhost/quanlygym-vnpay-return";
        if (string.IsNullOrWhiteSpace(tmnCode) || string.IsNullOrWhiteSpace(secret))
            throw new InvalidOperationException("Chưa cấu hình VNPay Sandbox. Hãy tạo file vnpay.config cạnh file .exe và điền VnPayTmnCode, VnPayHashSecret.");

        var now = DateTime.Now;
        var p = new SortedDictionary<string, string>(StringComparer.Ordinal)
        {
            ["vnp_Version"] = "2.1.0", ["vnp_Command"] = "pay", ["vnp_TmnCode"] = tmnCode,
            ["vnp_Amount"] = decimal.ToInt64(amount * 100m).ToString(CultureInfo.InvariantCulture),
            ["vnp_CreateDate"] = now.ToString("yyyyMMddHHmmss"), ["vnp_CurrCode"] = "VND",
            ["vnp_IpAddr"] = "127.0.0.1", ["vnp_Locale"] = "vn", ["vnp_OrderType"] = "other",
            ["vnp_OrderInfo"] = $"Thanh toan goi tap {packageName} - {txnRef}",
            ["vnp_ReturnUrl"] = returnUrl, ["vnp_TxnRef"] = txnRef,
            ["vnp_ExpireDate"] = now.AddMinutes(15).ToString("yyyyMMddHHmmss")
        };
        string signData = string.Join("&", p.Select(x => $"{x.Key}={WebUtility.UrlEncode(x.Value)}"));
        string secureHash;
        using (var hmac = new HMACSHA512(Encoding.UTF8.GetBytes(secret)))
            secureHash = Convert.ToHexString(hmac.ComputeHash(Encoding.UTF8.GetBytes(signData))).ToLowerInvariant();
        return "https://sandbox.vnpayment.vn/paymentv2/vpcpay.html?" + signData + "&vnp_SecureHash=" + secureHash;
    }

    private static Dictionary<string, string> ParseQuery(string query) => query.TrimStart('?').Split('&', StringSplitOptions.RemoveEmptyEntries)
        .Select(x => x.Split('=', 2)).Where(x => x.Length == 2)
        .ToDictionary(x => WebUtility.UrlDecode(x[0]), x => WebUtility.UrlDecode(x[1]), StringComparer.OrdinalIgnoreCase);

    private static bool VerifyVnPaySignature(Dictionary<string, string> values)
    {
        var secret = GetSetting("QUANLYGYM_VNPAY_HASH_SECRET", "VnPayHashSecret");
        if (string.IsNullOrWhiteSpace(secret) || !values.TryGetValue("vnp_SecureHash", out var supplied)) return false;
        var data = values.Where(x => x.Key.StartsWith("vnp_", StringComparison.OrdinalIgnoreCase) &&
                !x.Key.Equals("vnp_SecureHash", StringComparison.OrdinalIgnoreCase) &&
                !x.Key.Equals("vnp_SecureHashType", StringComparison.OrdinalIgnoreCase))
            .OrderBy(x => x.Key, StringComparer.Ordinal)
            .Select(x => $"{x.Key}={WebUtility.UrlEncode(x.Value)}");
        using var hmac = new HMACSHA512(Encoding.UTF8.GetBytes(secret));
        var expected = Convert.ToHexString(hmac.ComputeHash(Encoding.UTF8.GetBytes(string.Join("&", data)))).ToLowerInvariant();
        return CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(expected), Encoding.UTF8.GetBytes(supplied.ToLowerInvariant()));
    }

    private static string? GetSetting(string environmentName, string fileKey)
    {
        var value = Environment.GetEnvironmentVariable(environmentName);
        if (!string.IsNullOrWhiteSpace(value)) return value.Trim();
        try
        {
            var path = Path.Combine(AppContext.BaseDirectory, "vnpay.config");
            if (!File.Exists(path)) return null;
            return File.ReadLines(path)
                .Select(line => line.Trim())
                .Where(line => line.Length > 0 && !line.StartsWith('#'))
                .Select(line => line.Split('=', 2))
                .Where(parts => parts.Length == 2 && parts[0].Trim().Equals(fileKey, StringComparison.OrdinalIgnoreCase))
                .Select(parts => parts[1].Trim())
                .FirstOrDefault();
        }
        catch { return null; }
    }

    private static void EnsureVnPayConfigured()
    {
        var tmnCode = GetSetting("QUANLYGYM_VNPAY_TMN_CODE", "VnPayTmnCode");
        var secret = GetSetting("QUANLYGYM_VNPAY_HASH_SECRET", "VnPayHashSecret");
        if (string.IsNullOrWhiteSpace(tmnCode) || string.IsNullOrWhiteSpace(secret) ||
            tmnCode.Contains("YOUR_", StringComparison.OrdinalIgnoreCase) ||
            secret.Contains("YOUR_", StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException(
                "Chưa cấu hình VNPay Sandbox. Tạo vnpay.config cạnh file .exe, điền VnPayTmnCode và VnPayHashSecret được cấp tại sandbox.vnpayment.vn/devreg.");
        }
    }

}
