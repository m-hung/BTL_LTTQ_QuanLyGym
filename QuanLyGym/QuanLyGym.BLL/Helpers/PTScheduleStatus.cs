using System;

namespace QuanLyGym.BLL.Helpers
{
    /// <summary>
    /// Chuẩn hóa và kiểm tra trạng thái lịch tập thống nhất giữa các phân hệ PT, Member và Admin
    /// (hỗ trợ cả trạng thái tiếng Anh từ EF/Member lẫn tiếng Việt sau khi Admin chuẩn hóa).
    /// </summary>
    public static class PTScheduleStatus
    {
        public const string DbPending = "Pending";
        public const string DbConfirmed = "Confirmed";
        public const string DbCompleted = "Completed";
        public const string DbCancelled = "Cancelled";

        public static bool IsPending(string? status)
        {
            if (string.IsNullOrWhiteSpace(status)) return false;
            string s = status.Trim();
            return s.Equals("Pending", StringComparison.OrdinalIgnoreCase)
                || s.Equals("Chờ duyệt", StringComparison.OrdinalIgnoreCase);
        }

        public static bool IsApproved(string? status)
        {
            if (string.IsNullOrWhiteSpace(status)) return false;
            string s = status.Trim();
            return s.Equals("Confirmed", StringComparison.OrdinalIgnoreCase)
                || s.Equals("Scheduled", StringComparison.OrdinalIgnoreCase)
                || s.Equals("Approved", StringComparison.OrdinalIgnoreCase)
                || s.Equals("Đã duyệt", StringComparison.OrdinalIgnoreCase)
                || s.Equals("Đã xác nhận", StringComparison.OrdinalIgnoreCase);
        }

        public static bool IsCompleted(string? status)
        {
            if (string.IsNullOrWhiteSpace(status)) return false;
            string s = status.Trim();
            return s.Equals("Completed", StringComparison.OrdinalIgnoreCase)
                || s.Equals("Finished", StringComparison.OrdinalIgnoreCase)
                || s.Equals("Hoàn thành", StringComparison.OrdinalIgnoreCase);
        }

        public static bool IsCancelled(string? status)
        {
            if (string.IsNullOrWhiteSpace(status)) return false;
            string s = status.Trim();
            return s.Equals("Cancelled", StringComparison.OrdinalIgnoreCase)
                || s.Equals("Canceled", StringComparison.OrdinalIgnoreCase)
                || s.Equals("Đã hủy", StringComparison.OrdinalIgnoreCase)
                || s.Equals("Từ chối", StringComparison.OrdinalIgnoreCase);
        }
    }
}
