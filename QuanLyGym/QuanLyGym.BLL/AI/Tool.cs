using System.Globalization;
using System.Text.Json;

namespace QuanLyGym.BLL.Services;

internal sealed record Tool(string Role, string Name, string Description, string Fields = "")
{
    private static readonly Tool[] Catalog =
    [
        new("Member","get_my_memberships","Gói Active của tôi, hiệu lực, chi nhánh và số buổi PT còn lại","package_query"),
        new("Member","get_available_packages","Gói đang bán theo giá tăng dần, ngân sách VNĐ, có PT","branch budget_max include_pt limit query"),
        new("Member","get_my_schedule","Lịch PT cá nhân và trạng thái","from_date! to_date! part_of_day"),
        new("Member","get_my_checkins","Số lượt điểm danh được duyệt","from_date! to_date!"),
        new("Member","get_available_classes","Lớp còn chỗ tại chi nhánh của tôi","date limit"),
        new("Member","get_my_enrollments","Các lớp nhóm đang đăng ký","date limit"),
        new("Member","get_my_inbody","Hiển thị số đo của tôi tại máy, tối đa năm lần","limit"),
        new("Member","get_my_training_plan","Đọc mục lịch tập và mục dinh dưỡng trong giáo án của tôi (theo buổi, ngày hoặc toàn bộ). Chỉ bật advice=true khi cần gợi ý đổi bài hoặc thay món","session_number date advice"),
        new("Member","calculate_bmi","BMI theo chiều cao cm và cân nặng kg đã nhập","height_cm! weight_kg!"),
        new("Member","get_trainers","PT đang hoạt động và chuyên môn","branch query limit"),
        new("Member","get_branches","Địa chỉ và giờ mở cửa chi nhánh","query limit"),
        new("Member","get_equipment","Tên và trạng thái thiết bị","branch query limit"),
        new("PT","get_trainer_schedule","Lịch dạy cá nhân PT","from_date! to_date! part_of_day"),
        new("PT","get_trainer_classes","Lớp phụ trách, tối đa bảy ngày","from_date! to_date!"),
        new("PT","get_trainer_open_windows","Khoảng chưa có lịch, tối đa bảy ngày, không đảm bảo rảnh","from_date! to_date!"),
        new("PT","get_student_sessions","Buổi PT và hạn gói của học viên đã có ca hợp lệ, bỏ tên khi hỏi tiếp","student_name"),
        new("PT","get_student_progress","Xem tiến độ học viên được phân công tại máy, bỏ tên khi hỏi tiếp","student_name limit"),
        new("Admin","get_branch_revenue","Giá trị đăng ký gói theo chi nhánh VNĐ. compare_previous_month cho so sánh tháng trước","branch from_date! to_date! compare_previous_month"),
        new("Admin","get_expiring_members","Hội viên và số gói sắp hết hạn trong 1 đến 90 ngày","branch days!"),
        new("Admin","get_popular_packages","Gói bán chạy theo lượt đăng ký","branch from_date! to_date! limit"),
        new("Admin","get_equipment_alerts","Máy hỏng và bảo trì đến hết bảy ngày tới","branch"),
        new("Admin","get_open_incidents","Sự cố chưa xác nhận hoặc đóng","branch"),
        new("Admin","get_pt_load","Số ca và giờ PT","branch from_date! to_date!"),
        new("Admin","get_pt_cancellations","Tỷ lệ hủy trên tổng số ca","branch from_date! to_date!"),
        new("Admin","get_class_fill","Mức lấp đầy lớp hiện tại","branch"),
        new("Admin","get_checkin_peaks","Giờ cao điểm check-in đã duyệt","branch from_date! to_date!"),
        new("Admin","get_operations_summary","Tóm tắt vận hành hôm nay","branch"),
        new("Admin","get_member_membership","Tra cứu gói tập, chi nhánh, thời hạn và số buổi PT còn lại của một hội viên theo mã HV (như HV00002, HV002), họ tên hoặc số điện thoại. Bỏ member_query khi hỏi tiếp về hội viên vừa tra cứu","member_query")
    ];
    internal static IEnumerable<Tool> For(string role) => Catalog.Where(t => t.Role == role);
    internal static bool IsKnown(string? name) => !string.IsNullOrWhiteSpace(name) && Catalog.Any(t => t.Name == name);
    private string[] Keys => Fields.Split(' ', StringSplitOptions.RemoveEmptyEntries);
    private static string Type(string key) => key switch
    {
        "days" or "limit" or "session_number" => "INTEGER",
        "height_cm" or "weight_kg" or "budget_max" => "NUMBER",
        "include_pt" or "advice" or "compare_previous_month" => "BOOLEAN",
        _ => "STRING"
    };
    internal object Schema()
    {
        var properties = Keys.ToDictionary(k => k.TrimEnd('!'), k => new { type = Type(k.TrimEnd('!')) });
        var required = Keys.Where(k => k.EndsWith('!')).Select(k => k.TrimEnd('!')).ToArray();
        return new { name = Name, description = Description, parameters = new { type = "OBJECT", properties, required } };
    }

    internal bool Accepts(JsonElement args)
    {
        if (args.ValueKind != JsonValueKind.Object) return false;
        var seen = new HashSet<string>();
        foreach (var p in args.EnumerateObject())
        {
            string k = p.Name;
            if (!seen.Add(k) || !(Keys.Contains(k) || Keys.Contains(k + "!"))) return false;
            var v = p.Value;
            bool valid = Type(k) switch
            {
                "BOOLEAN" => v.ValueKind is JsonValueKind.True or JsonValueKind.False,
                "INTEGER" => v.ValueKind == JsonValueKind.Number && v.TryGetInt32(out int i) && i >= 1 &&
                    i <= (k == "limit" ? (Name is "get_my_inbody" or "get_student_progress" ? 5 : 20) : 90),
                "NUMBER" => v.ValueKind == JsonValueKind.Number && v.TryGetDecimal(out decimal n) && k switch
                {
                    "height_cm" => n is >= 50 and <= 260,
                    "weight_kg" => n is >= 10 and <= 500,
                    _ => n is >= 0 and <= 1000000000
                },
                _ => v.ValueKind == JsonValueKind.String && v.GetString() is { Length: > 0 and <= 100 } s &&
                    !string.IsNullOrWhiteSpace(s) && !s.Any(char.IsControl) && k switch
                    {
                        "date" or "from_date" or "to_date" => DateTime.TryParseExact(s,"yyyy-MM-dd",
                            CultureInfo.InvariantCulture,DateTimeStyles.None,out var d) && d.Year is >= 2000 and <= 2100,
                        "part_of_day" => s is "morning" or "afternoon" or "evening",
                        _ => true
                    }
            };
            if (!valid) return false;
        }
        if (Keys.Any(k => k.EndsWith('!') && !seen.Contains(k.TrimEnd('!')))) return false;
        if (seen.Contains("session_number") && seen.Contains("date")) return false;
        if (!seen.Contains("from_date")) return true;
        int span = (args.GetProperty("to_date").GetDateTime() - args.GetProperty("from_date").GetDateTime()).Days;
        return span >= 0 && span < (Name is "get_trainer_classes" or "get_trainer_open_windows" ? 7 : 367);
    }
}
