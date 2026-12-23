using Microsoft.EntityFrameworkCore;
using QuanLyGym.BLL.Models;
using QuanLyGym.DAL;

namespace QuanLyGym.BLL.Services
{
    public enum LoginStatus
    {
        Success,
        InvalidCredentials,  // Sai tên đăng nhập hoặc mật khẩu
        Locked               // Tài khoản bị khóa (Status = false)
    }

    public class LoginResult
    {
        public LoginStatus Status { get; set; }
        public int AccountID { get; set; }
        public string Username { get; set; } = string.Empty;
        public string Role { get; set; } = string.Empty;     // Admin / PT / Member
        public string? FullName { get; set; }               
    }

    /// Xử lý nghiệp vụ đăng nhập.
    public class AuthService
    {
        private readonly Func<AppDbContext> openDatabase;

        public AuthService() : this(() => new AppDbContext()) { }
        internal AuthService(Func<AppDbContext> openDatabase) => this.openDatabase = openDatabase;

        // Chuỗi băm giả để tốn thời gian tương đương khi tên đăng nhập không tồn tại
        private static readonly string DummyHash = PasswordHasher.Hash("dummy-password");

        private static bool ConstantTimeEquals(string a, string b) =>
            System.Security.Cryptography.CryptographicOperations.FixedTimeEquals(
                System.Text.Encoding.UTF8.GetBytes(a), System.Text.Encoding.UTF8.GetBytes(b));

        public LoginResult Login(string username, string password)
        {
            using var db = openDatabase();

            // Tìm theo tên đăng nhập rồi mới so mật khẩu (mật khẩu được lưu dạng băm)
            var account = db.Accounts.FirstOrDefault(a => a.Username == username);

            if (account == null)
            {
                // Vẫn tốn thời gian băm như bình thường để không lộ tên đăng nhập nào tồn tại
                PasswordHasher.Verify(password, DummyHash);
                return new LoginResult { Status = LoginStatus.InvalidCredentials };
            }

            if (PasswordHasher.IsHashed(account.PasswordHash))
            {
                if (!PasswordHasher.Verify(password, account.PasswordHash))
                    return new LoginResult { Status = LoginStatus.InvalidCredentials };

                // Nâng cấp dần nếu chuỗi băm cũ dùng ít vòng lặp hơn
                if (PasswordHasher.NeedsRehash(account.PasswordHash))
                {
                    account.PasswordHash = PasswordHasher.Hash(password);
                    db.SaveChanges();
                }
            }
            else
            {
                // Dữ liệu cũ còn lưu mật khẩu thường: so khớp rồi tự chuyển sang dạng băm
                if (!ConstantTimeEquals(password, account.PasswordHash))
                    return new LoginResult { Status = LoginStatus.InvalidCredentials };

                account.PasswordHash = PasswordHasher.Hash(password);
                db.SaveChanges();
            }

            if (!account.Status)
                return new LoginResult { Status = LoginStatus.Locked };

            account.LastLogin = DateTime.Now;
            db.SaveChanges();

            string? fullName = account.Role switch
            {
                "PT" => db.PTs.Where(p => p.AccountID == account.AccountID)
                              .Select(p => p.FullName).FirstOrDefault(),
                "Member" => db.Members.Where(m => m.AccountID == account.AccountID)
                                      .Select(m => m.FullName).FirstOrDefault(),
                _ => null
            };

            return new LoginResult
            {
                Status = LoginStatus.Success,
                AccountID = account.AccountID,
                Username = account.Username,
                Role = account.Role,
                FullName = fullName
            };
        }

        /// <summary>
        /// Đổi mật khẩu cho tài khoản đang đăng nhập (chuẩn PBKDF2-SHA256, tương thích ngược mật khẩu legacy).
        /// </summary>
        public ServiceResult ChangePassword(int accountId, string currentPassword, string newPassword, string confirmPassword)
        {
            var errors = new Dictionary<string, string>();
            currentPassword ??= string.Empty;
            newPassword ??= string.Empty;
            confirmPassword ??= string.Empty;

            if (string.IsNullOrEmpty(currentPassword))
                errors["CurrentPassword"] = "Vui lòng nhập mật khẩu hiện tại.";

            if (string.IsNullOrWhiteSpace(newPassword))
                errors["NewPassword"] = "Vui lòng nhập mật khẩu mới (không chỉ gồm khoảng trắng).";
            else if (newPassword.Length < 6)
                errors["NewPassword"] = "Mật khẩu mới phải có ít nhất 6 ký tự.";
            else if (newPassword.Length > 100)
                errors["NewPassword"] = "Mật khẩu mới tối đa 100 ký tự.";
            else if (!string.IsNullOrEmpty(currentPassword) && newPassword == currentPassword)
                errors["NewPassword"] = "Mật khẩu mới phải khác mật khẩu hiện tại.";

            if (string.IsNullOrEmpty(confirmPassword))
                errors["ConfirmPassword"] = "Vui lòng xác nhận mật khẩu mới.";
            else if (newPassword != confirmPassword)
                errors["ConfirmPassword"] = "Mật khẩu xác nhận không trùng khớp.";

            if (errors.Count > 0)
                return ServiceResult.Fail(errors.Values.First(), errors);

            if (accountId <= 0)
                return ServiceResult.Fail("Không xác định được tài khoản đang đăng nhập.");

            try
            {
                using var db = openDatabase();
                var account = db.Accounts.FirstOrDefault(a => a.AccountID == accountId);
                if (account == null)
                    return ServiceResult.Fail("Không tìm thấy tài khoản trong hệ thống.");

                if (!account.Status)
                    return ServiceResult.Fail("Tài khoản đang bị khóa, không thể đổi mật khẩu.");

                bool isCurrentValid = PasswordHasher.IsHashed(account.PasswordHash)
                    ? PasswordHasher.Verify(currentPassword, account.PasswordHash)
                    : ConstantTimeEquals(currentPassword, account.PasswordHash);

                if (!isCurrentValid)
                {
                    errors["CurrentPassword"] = "Mật khẩu hiện tại không đúng.";
                    return ServiceResult.Fail(errors["CurrentPassword"], errors);
                }

                account.PasswordHash = PasswordHasher.Hash(newPassword);
                db.SaveChanges();

                return ServiceResult.Ok("Đổi mật khẩu thành công! Vui lòng sử dụng mật khẩu mới cho lần đăng nhập tiếp theo.");
            }
            catch
            {
                return ServiceResult.Fail("Không thể kết nối cơ sở dữ liệu để đổi mật khẩu. Vui lòng kiểm tra kết nối SQL Server.");
            }
        }

        /// Kiểm tra email đã thuộc tài khoản nào chưa (dùng khi Admin tạo/sửa tài khoản).
        /// excludeAccountId: bỏ qua chính tài khoản đang được sửa.
        public bool IsEmailInUse(string email, int? excludeAccountId = null)
        {
            string e = (email ?? "").Trim().ToLowerInvariant();
            if (e == "") return false;

            using var db = openDatabase();
            return db.Accounts.Any(a => a.Email != null && a.Email.ToLower() == e
                                        && (excludeAccountId == null || a.AccountID != excludeAccountId));
        }
    }
}
