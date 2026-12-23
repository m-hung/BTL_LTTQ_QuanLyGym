using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using QuanLyGym.DAL;
using QuanLyGym.DAL.Entities;

namespace QuanLyGym.BLL.Services
{
    /// <summary>
    /// Service xử lý nghiệp vụ cho AI Chatbot phòng Gym.
    /// Kết nối trực tiếp với SQL Server Database (AppDbContext) để lấy thông tin thực tế:
    /// - Huấn luyện viên cá nhân (PT)
    /// - Các gói tập & bảng giá (Packages)
    /// - Chi nhánh & Giờ hoạt động (Branches)
    /// - Thiết bị máy tập (Equipments)
    /// - Tính toán chỉ số BMI & đưa ra phác đồ tập luyện tương ứng
    /// </summary>
    public class ChatbotBLL
    {
        internal Func<AppDbContext> OpenChatDb { get; init; } = () => new AppDbContext();

        /// <summary>
        /// Xử lý câu hỏi của người dùng và trả về phản hồi thông minh dựa trên Database & logic Gym
        /// </summary>
        public async Task<string> ProcessUserMessageAsync(string prompt, CancellationToken token = default)
        {
            if (string.IsNullOrWhiteSpace(prompt))
            {
                return "Bạn vui lòng nhập câu hỏi nhé!";
            }

            string cleanPrompt = prompt.Trim();
            string lower = cleanPrompt.ToLower();
            string plain = string.Concat(lower.Replace('đ', 'd').Normalize(NormalizationForm.FormD)
                .Where(c => CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark));

            // 1. Kiểm tra yêu cầu Tính chỉ số BMI
            if (plain.Contains("bmi") || (plain.Contains("cao") && plain.Contains("nang")))
            {
                return await HandleBmiCalculationAsync(cleanPrompt,token);
            }

            if (lower.Contains("gói") || Regex.IsMatch(plain, @"\bgoi\b"))
                return await GetPackageInformationFromDbAsync(lower,token);

            // 2. Tra cứu thông tin Huấn luyện viên cá nhân (PT) trong Database
            if (Regex.IsMatch(plain, @"\b(pt|hlv)\b") || plain.Contains("huan luyen vien") || plain.Contains("thay day") || plain.Contains("co day"))
            {
                return await GetPtInformationFromDbAsync(lower,token);
            }

            // 3. Tra cứu Gói tập & Bảng giá trong Database
            if (plain.Contains("bang gia") || plain.Contains("hoc phi") || plain.Contains("chi phi") || plain.Contains("dang ky") || Regex.IsMatch(plain, @"\bgia\b"))
            {
                return await GetPackageInformationFromDbAsync(lower,token);
            }

            // 4. Tra cứu Chi nhánh, Địa chỉ, Giờ mở cửa trong Database
            if (plain.Contains("chi nhanh") || plain.Contains("dia chi") || plain.Contains("o dau") || plain.Contains("gio mo") || plain.Contains("mo cua") || plain.Contains("dong cua") || plain.Contains("sdt") || plain.Contains("lien he") || plain.Contains("hotline"))
            {
                return await GetBranchInformationFromDbAsync(token);
            }

            // 5. Tra cứu Trang thiết bị, Phòng tập trong Database
            if (plain.Contains("thiet bi") || plain.Contains("may tap") || plain.Contains("dung cu") || plain.Contains("phong tap"))
            {
                return await GetEquipmentInformationFromDbAsync(token);
            }

            // 6. Chào hỏi
            if (plain.Contains("chao") || plain.Contains("hello") || plain == "hi" || plain == "alo" || plain == "hey")
            {
                return "Chào bạn! 👋 Tôi là Trợ lý AI kết nối trực tiếp với hệ thống dữ liệu QuanLyGym.\n" +
                       "Tôi có thể hỗ trợ bạn:\n" +
                       "• 📊 Tính chỉ số BMI & tư vấn thể trạng (ví dụ: 'tính bmi cao 1m70 nặng 65kg')\n" +
                       "• 🏋️ Tra cứu danh sách & thông tin Huấn luyện viên (PT)\n" +
                       "• 💳 Tra cứu bảng giá & chi tiết các gói tập hiện có\n" +
                       "• 🏢 Xem địa chỉ chi nhánh, giờ mở cửa & cơ sở vật chất phòng tập\n" +
                       "• 🥗 Tư vấn lịch tập (Push-Pull-Legs, Upper/Lower) & dinh dưỡng tăng cơ/giảm mỡ.\n\n" +
                       "Bạn đang quan tâm đến nội dung nào?";
            }

            // 7. Kiến thức dinh dưỡng & Tập luyện
            if (plain.Contains("lich tap") || plain.Contains("tap gi") || plain.Contains("bai tap"))
            {
                return "💡 Gợi ý lịch tập phù hợp theo mục tiêu:\n" +
                       "1. Lịch Push - Pull - Legs (6 buổi/tuần): Tối ưu tăng cơ cho người tập trung cấp trở lên.\n" +
                       "2. Lịch Upper / Lower (4 buổi/tuần): Cân bằng tối ưu giữa thời gian và hiệu quả.\n" +
                       "3. Lịch Full Body (3 buổi/tuần): Phù hợp người mới bắt đầu (Beginner).\n\n" +
                       "👉 Bạn có thể kết hợp kèm cùng Huấn luyện viên PT tại phòng để được hướng dẫn form chuẩn nhất!";
            }

            if (plain.Contains("giam mo") || plain.Contains("giam can") || plain.Contains("cardio"))
            {
                return "🔥 Hướng dẫn Giảm mỡ chuẩn khoa học:\n" +
                       "• Nguyên lý: Calo nạp vào < Calo tiêu thụ (Thâm hụt 300 - 500 kcal/ngày).\n" +
                       "• Tập tạ kháng lực kết hợp 20 - 30 phút Cardio/HIIT sau buổi tập.\n" +
                       "• Bạn hãy gõ: 'tính bmi cao ... nặng ...' để tôi đo chính xác chỉ số cơ thể của bạn nhé!";
            }

            if (plain.Contains("tang co") || plain.Contains("protein") || plain.Contains("whey") || plain.Contains("dinh duong"))
            {
                return "🥩 Nguyên tắc Tăng cơ tối ưu:\n" +
                       "• Nạp đủ đạm: 1.6g - 2.2g Protein / mỗi kg trọng lượng cơ thể.\n" +
                       "• Progressive Overload (tăng tạ tịnh tiến theo thời gian).\n" +
                       "• Uống đủ 2 - 3 lít nước mỗi ngày và ngủ đủ 7 - 8 tiếng.";
            }

            // 8. Trả lời mặc định
            return $"Cảm ơn bạn đã hỏi về: \"{cleanPrompt}\".\n" +
                   "Hệ thống QuanLyGym luôn sẵn sàng hỗ trợ. Bạn có thể hỏi tôi về: 'Danh sách PT', 'Bảng giá gói tập', 'Địa chỉ chi nhánh' hoặc 'Tính BMI cao 1m70 nặng 65kg' nhé! 💪";
        }

        #region Nghiệp vụ Tính toán chỉ số BMI

        /// <summary>
        /// Phân tích và tính chỉ số BMI từ nội dung người dùng nhập
        /// </summary>
        private async Task<string> HandleBmiCalculationAsync(string text,CancellationToken token)
        {
            // Trích xuất chiều cao và cân nặng bằng Regex
            (double? heightCm, double? weightKg) = ExtractHeightAndWeight(text);

            if (!heightCm.HasValue || !weightKg.HasValue || heightCm is < 50 or > 260 || weightKg is < 10 or > 500)
            {
                return "📊 Hướng dẫn tính chỉ số BMI:\n" +
                       "Bạn vui lòng nhập theo cú pháp ví dụ:\n" +
                       "👉 \"tính bmi cao 1m70 nặng 65kg\" hoặc \"bmi 170cm 60kg\"\n\n" +
                       "Công thức chuẩn: BMI = Cân nặng (kg) / [Chiều cao (m)]²";
            }

            double hM = heightCm.Value / 100.0;
            double bmi = weightKg.Value / (hM * hM);
            double bmiRounded = Math.Round(bmi, 1);

            StringBuilder sb = new StringBuilder();
            sb.AppendLine("📋 KẾT QUẢ PHÂN TÍCH CHỈ SỐ BMI CỦA BẠN:");
            sb.AppendLine($"• Chiều cao: {heightCm.Value:0.#} cm ({hM:0.00} m)");
            sb.AppendLine($"• Cân nặng: {weightKg.Value:0.#} kg");
            sb.AppendLine($"• Chỉ số BMI: {bmiRounded:0.0}");
            sb.AppendLine("BMI chỉ là chỉ số tham khảo. Hãy trao đổi với chuyên gia nếu cần đánh giá sức khỏe cá nhân.");
            string recommendedPtSpecialty = bmi < 18.5 ? "Tăng cơ" : bmi > 22.9 ? "Giảm mỡ" : "Tăng cơ, Giảm mỡ";

            // Gợi ý PT từ Database phù hợp với thể trạng
            try
            {
                using var db = OpenChatDb();
                var ptMatch = await db.PTs
                    .Include(p => p.Branch)
                    .Where(p => p.Status && p.Specialization.Contains(recommendedPtSpecialty))
                    .FirstOrDefaultAsync(token);

                if (ptMatch != null)
                {
                    sb.AppendLine();
                    sb.AppendLine($"💡 Huấn luyện viên (PT) phù hợp với mục tiêu của bạn:");
                    sb.AppendLine($"• HLV: {ptMatch.FullName} (Chuyên môn: {ptMatch.Specialization}, {ptMatch.Experience} năm kinh nghiệm)");
                    sb.AppendLine($"• Hotline: {ptMatch.Phone} | Chi nhánh: {ptMatch.Branch?.BranchName ?? "Hệ thống"}");
                }
            }
            catch (Exception) when (!token.IsCancellationRequested)
            {
                // Bỏ qua lỗi DB nếu chưa kết nối được để vẫn trả về kết quả BMI cho người dùng
            }

            return sb.ToString().TrimEnd();
        }

        /// <summary>
        /// Trích xuất chiều cao (cm) và cân nặng (kg) từ câu tự nhiên
        /// </summary>
        private static (double? heightCm, double? weightKg) ExtractHeightAndWeight(string text)
        {
            double? height = null;
            double? weight = null;

            // Pattern nhận diện chiều cao: "cao 1m70", "cao 1.70m", "cao 170cm", "1m75", "175 cm"
            Match heightMatch = Regex.Match(
                text, 
                @"(?:cao\s*)?(?:(\d{1})[m,.](\d{1,2})|(\d{2,3})\s*(?:cm)?)", 
                RegexOptions.IgnoreCase);

            if (heightMatch.Success)
            {
                if (!string.IsNullOrEmpty(heightMatch.Groups[1].Value))
                {
                    // Dạng 1m70 hoặc 1.70
                    int meters = int.Parse(heightMatch.Groups[1].Value);
                    string cmPart = heightMatch.Groups[2].Value.PadRight(2, '0');
                    height = meters * 100 + int.Parse(cmPart);
                }
                else if (!string.IsNullOrEmpty(heightMatch.Groups[3].Value))
                {
                    // Dạng 170
                    double val = double.Parse(heightMatch.Groups[3].Value);
                    if (val > 100 && val < 250)
                    {
                        height = val;
                    }
                }
            }

            // Pattern nhận diện cân nặng: "nặng 65kg", "nặng 65", "65 kg", "65.5kg"
            Match weightMatch = Regex.Match(
                text, 
                @"nặng\s*(\d{2,3}(?:[.,]\d{1,2})?)",
                RegexOptions.IgnoreCase);

            // Tìm vị trí cân nặng không bị trùng với chiều cao
            foreach (Match m in Regex.Matches(text, @"(\d{2,3}(?:[.,]\d{1,2})?)\s*(?:kg|kí|cân)", RegexOptions.IgnoreCase))
            {
                if (double.TryParse(m.Groups[1].Value.Replace(',', '.'), NumberStyles.Any, CultureInfo.InvariantCulture, out double wVal))
                {
                    if (wVal >= 30 && wVal <= 250)
                    {
                        weight = wVal;
                        break;
                    }
                }
            }

            if (!weight.HasValue && weightMatch.Success &&
                double.TryParse(weightMatch.Groups[1].Value.Replace(',', '.'), NumberStyles.Number, CultureInfo.InvariantCulture, out var explicitWeight)
                && explicitWeight is >= 30 and <= 250)
                weight = explicitWeight;

            // Fallback nếu người dùng gõ số liền: "bmi 170 65" hoặc "cao 170 nặng 65"
            if (!height.HasValue || !weight.HasValue)
            {
                var numbers = Regex.Matches(height.HasValue && heightMatch.Success ? text.Remove(heightMatch.Index, heightMatch.Length) : text, @"\b(\d{2,3})\b")
                    .Cast<Match>()
                    .Select(m => double.Parse(m.Value))
                    .ToList();

                foreach (var num in numbers)
                {
                    if (num >= 130 && num <= 230 && !height.HasValue)
                    {
                        height = num;
                    }
                    else if (num >= 35 && num <= 180 && !weight.HasValue)
                    {
                        weight = num;
                    }
                }
            }

            return (height, weight);
        }

        #endregion

        #region Truy vấn Thông tin Database SQL Server (PT, Packages, Branches, Equipments)

        /// <summary>
        /// Lấy thông tin Huấn luyện viên PT trực tiếp từ bảng PTs trong SQL Server
        /// </summary>
        private async Task<string> GetPtInformationFromDbAsync(string query,CancellationToken token)
        {
            try
            {
                using var db = OpenChatDb();
                var pts = await db.PTs
                    .Include(p => p.Branch)
                    .Where(p => p.Status)
                    .Take(200).ToListAsync(token);

                if (pts == null || pts.Count == 0)
                {
                    return "Hiện tại hệ thống chưa cập nhật danh sách Huấn luyện viên (PT) nào khả dụng.";
                }

                // Nếu người dùng hỏi đích danh PT cụ thể
                var filtered = pts.Where(p => query.Contains(p.FullName.ToLower())).ToList();
                if (filtered.Any())
                {
                    pts = filtered;
                }

                StringBuilder sb = new StringBuilder();
                sb.AppendLine("🏋️‍♂️ DANH SÁCH HUẤN LUYỆN VIÊN (PT) ĐANG HOẠT ĐỘNG:");
                sb.AppendLine();

                int index = 1;
                foreach (var pt in pts)
                {
                    sb.AppendLine($"{index++}. HLV {pt.FullName} ({pt.Gender})");
                    sb.AppendLine($"   • Chuyên môn: {pt.Specialization}");
                    sb.AppendLine($"   • Kinh nghiệm: {pt.Experience} năm");
                    sb.AppendLine($"   • Liên hệ: {pt.Phone} | Email: {pt.Email}");
                    if (pt.Branch != null)
                    {
                        sb.AppendLine($"   • Cơ sở: {pt.Branch.BranchName} ({pt.Branch.Address})");
                    }
                    sb.AppendLine();
                }

                sb.AppendLine("👉 Bạn có thể đăng ký gói tập có kèm PT để được hướng dẫn giáo án 1-1 tối ưu nhất!");
                return sb.ToString().TrimEnd();
            }
            catch (Exception) when (!token.IsCancellationRequested)
            {
                return $"⚠️ Không thể kết nối đến cơ sở dữ liệu SQL Server.\n" +
                       "Vui lòng đảm bảo SQL Server (SQLEXPRESS) đang chạy và Database 'QuanLyGymFullDB' đã được tạo.";
            }
        }

        /// <summary>
        /// Lấy thông tin các Gói tập & Bảng giá trực tiếp từ bảng Packages trong SQL Server
        /// </summary>
        private async Task<string> GetPackageInformationFromDbAsync(string query,CancellationToken token)
        {
            try
            {
                using var db = OpenChatDb();
                var available = db.Packages.AsNoTracking().Include(p => p.Branch).Where(p => p.Status);
                if (Regex.IsMatch(query, @"\bpt\b"))
                {
                    var withPt = !Regex.IsMatch(query, @"\b(không|khong)\s+(kèm |kem |có |co )?pt\b");
                    available = available.Where(p => p.IsPTPackage == withPt);
                }
                int limit = query.Contains("rẻ nhất") || query.Contains("re nhat") ? 1 : 200;
                var packages = await available.OrderBy(p => p.Price).ThenBy(p => p.PackageID)
                    .Take(limit).ToListAsync(token);
                if (packages.Count == 0)
                {
                    return "Hiện tại hệ thống chưa có thông tin gói tập khả dụng.";
                }

                StringBuilder sb = new StringBuilder();
                sb.AppendLine("💳 BẢNG GIÁ & CÁC GÓI TẬP HIỆN CÓ TẠI PHÒNG GYM:");
                sb.AppendLine();

                int idx = 1;
                foreach (var pkg in packages)
                {
                    sb.AppendLine($"{idx++}. {pkg.PackageName.ToUpper()}");
                    sb.AppendLine($"   • Giá: {pkg.Price:N0} VNĐ");
                    sb.AppendLine($"   • Thời hạn: {pkg.Duration} ngày ({pkg.TotalPTSessions} buổi tập)");
                    if (!string.IsNullOrEmpty(pkg.Benefits))
                    {
                        sb.AppendLine($"   • Quyền lợi: {pkg.Benefits}");
                    }
                    if (!string.IsNullOrEmpty(pkg.Description))
                    {
                        sb.AppendLine($"   • Mô tả: {pkg.Description}");
                    }
                    sb.AppendLine();
                }

                sb.AppendLine("🎁 Đăng ký ngay hôm nay tại quầy Lễ tân hoặc liên hệ Hotline để nhận ưu đãi tập thử!");
                return sb.ToString().TrimEnd();
            }
            catch (Exception) when (!token.IsCancellationRequested)
            {
                return $"⚠️ Không thể kết nối cơ sở dữ liệu SQL Server.";
            }
        }

        /// <summary>
        /// Lấy thông tin Chi nhánh, Địa chỉ, Hotline và Giờ hoạt động từ bảng Branches
        /// </summary>
        private async Task<string> GetBranchInformationFromDbAsync(CancellationToken token)
        {
            try
            {
                using var db = OpenChatDb();
                var branches = await db.Branches
                    .Where(b => b.Status)
                    .Take(200).ToListAsync(token);

                if (branches == null || branches.Count == 0)
                {
                    return "Hiện chưa có thông tin chi nhánh trên hệ thống.";
                }

                StringBuilder sb = new StringBuilder();
                sb.AppendLine("🏢 HỆ THỐNG CHI NHÁNH PHÒNG GYM:");
                sb.AppendLine();

                foreach (var b in branches)
                {
                    sb.AppendLine($"📍 {b.BranchName}");
                    sb.AppendLine($"   • Địa chỉ: {b.Address}");
                    sb.AppendLine($"   • Hotline: {b.Phone} | Email: {b.Email}");
                    sb.AppendLine($"   • Giờ hoạt động: {b.OpenTime:hh\\:mm} - {b.CloseTime:hh\\:mm} hàng ngày");
                    sb.AppendLine();
                }

                return sb.ToString().TrimEnd();
            }
            catch (Exception) when (!token.IsCancellationRequested)
            {
                return $"⚠️ Lỗi kết nối cơ sở dữ liệu.";
            }
        }

        /// <summary>
        /// Lấy thông tin Trang thiết bị từ bảng Equipments
        /// </summary>
        private async Task<string> GetEquipmentInformationFromDbAsync(CancellationToken token)
        {
            try
            {
                using var db = OpenChatDb();
                var equipments = await db.Equipments
                    .Include(e => e.Room)
                    .Take(200).ToListAsync(token);

                if (equipments == null || equipments.Count == 0)
                {
                    return "Chưa có dữ liệu thiết bị phù hợp.";
                }

                int total = equipments.Count;
                int good = equipments.Count(e => e.Status == "Tốt");

                StringBuilder sb = new StringBuilder();
                sb.AppendLine("🏋️ TRANG THIẾT BỊ PHÒNG GYM:");
                sb.AppendLine($"• Tổng số máy tập hiện có: {total} thiết bị.");
                sb.AppendLine($"• Trạng thái hoạt động tốt: {good}/{total} thiết bị (được bảo trì định kỳ).");
                sb.AppendLine();
                sb.AppendLine("Một số thiết bị tiêu biểu:");

                foreach (var eq in equipments.Take(5))
                {
                    sb.AppendLine($"   - {eq.EquipmentName} (Mã: {eq.EquipmentCode}, Trạng thái: {eq.Status})");
                }

                return sb.ToString().TrimEnd();
            }
            catch (Exception) when (!token.IsCancellationRequested)
            {
                return $"⚠️ Lỗi kết nối cơ sở dữ liệu.";
            }
        }

        #endregion
    }
}
