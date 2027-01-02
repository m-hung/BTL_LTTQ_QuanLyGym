using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using Microsoft.EntityFrameworkCore;
using QuanLyGym.BLL.Models;
using QuanLyGym.DAL;
using QuanLyGym.DAL.Entities;

namespace QuanLyGym.BLL.Services
{
    public class RevenueService
    {
        private static RevenueService? _instance;
        public static RevenueService Instance => _instance ??= new RevenueService();

        /// <summary>
        /// Lấy tổng quan các chỉ số doanh thu & quy mô hệ thống từ Database.
        /// Sử dụng bảng Memberships (cột PriceAtPurchase & BranchID).
        /// </summary>
        public RevenueSummaryDto GetRevenueSummary(int? year = null)
        {
            try
            {
                using var db = new AppDbContext();

                var query = db.Memberships.AsNoTracking()
                    .Where(m => m.Status == "Active" || m.Status == "Đang hoạt động" ||
                                m.Status == "Expired" || m.Status == "Hết hạn");
                if (year.HasValue)
                {
                    query = query.Where(m => m.RegisterDate.Year == year.Value || m.CreatedAt.Year == year.Value);
                }

                // Tổng doanh thu tính từ PriceAtPurchase (hoặc Price nếu PriceAtPurchase <= 0)
                decimal totalRevenue = query.Sum(m => m.PriceAtPurchase > 0 ? m.PriceAtPurchase : m.Price);

                int totalMembers = db.Members.Count();
                int activeMembers = db.Memberships
                    .Where(m => m.Status == "Đang hoạt động" || m.Status == "Active")
                    .Select(m => m.MemberID)
                    .Distinct()
                    .Count();

                int totalBranches = db.Branches.Count();
                int activeBranches = db.Branches.Count(b => b.Status);
                int totalStaff = db.Staffs.Count();

                var roleGroups = db.Staffs.AsNoTracking()
                    .Where(s => s.Status)
                    .GroupBy(s => s.Role)
                    .Select(g => new { Role = g.Key, Count = g.Count() })
                    .OrderByDescending(x => x.Count)
                    .ToList();
                string roleSummary = string.Join(", ", roleGroups.Select(r => $"{r.Count} {r.Role}"));
                if (string.IsNullOrWhiteSpace(roleSummary))
                {
                    roleSummary = $"{totalStaff} nhân sự";
                }

                return new RevenueSummaryDto
                {
                    TotalRevenue = totalRevenue,
                    TotalMembers = totalMembers,
                    ActiveMembers = activeMembers,
                    TotalBranches = totalBranches,
                    ActiveBranches = activeBranches,
                    TotalStaff = totalStaff,
                    StaffRoleSummary = roleSummary
                };
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[RevenueService.GetRevenueSummary] Error: {ex.Message}");
                return new RevenueSummaryDto();
            }
        }

        /// <summary>
        /// Lấy doanh thu theo từng tháng trong năm từ bảng Memberships (cột PriceAtPurchase).
        /// </summary>
        public List<MonthlyRevenueDto> GetMonthlyRevenue(int year)
        {
            var result = new List<MonthlyRevenueDto>();
            for (int m = 1; m <= 12; m++)
            {
                result.Add(new MonthlyRevenueDto
                {
                    Month = m,
                    Label = $"T{m}/{year % 100}",
                    Revenue = 0
                });
            }

            try
            {
                using var db = new AppDbContext();

                var memberships = db.Memberships
                    .AsNoTracking()
                    .Where(m => (m.Status == "Active" || m.Status == "Đang hoạt động" ||
                                 m.Status == "Expired" || m.Status == "Hết hạn") &&
                                (m.RegisterDate.Year == year || m.CreatedAt.Year == year))
                    .Select(m => new
                    {
                        Month = m.RegisterDate.Year == year ? m.RegisterDate.Month : m.CreatedAt.Month,
                        Amount = m.PriceAtPurchase > 0 ? m.PriceAtPurchase : m.Price
                    })
                    .ToList();

                foreach (var group in memberships.GroupBy(x => x.Month))
                {
                    var item = result.FirstOrDefault(r => r.Month == group.Key);
                    if (item != null)
                    {
                        item.Revenue = group.Sum(x => x.Amount);
                    }
                }

            }
            catch (Exception ex)
            {
                Console.WriteLine($"[RevenueService.GetMonthlyRevenue] Error: {ex.Message}");
            }

            return result;
        }

        /// <summary>
        /// Lấy chi tiết doanh thu theo từng tháng của một chi nhánh cụ thể từ Database.
        /// Sử dụng bảng Memberships (cột BranchID & PriceAtPurchase).
        /// </summary>
        public List<BranchMonthlyRevenueDetailDto> GetMonthlyRevenueByBranch(int branchId, int? year = null)
        {
            int targetYear = year ?? DateTime.Now.Year;
            var result = new List<BranchMonthlyRevenueDetailDto>();
            for (int m = 1; m <= 12; m++)
            {
                result.Add(new BranchMonthlyRevenueDetailDto
                {
                    Month = m,
                    MonthLabel = $"Tháng {m:D2}/{targetYear % 100}",
                    Revenue = 0,
                    MembershipCount = 0,
                    TopPackage = "-",
                    SharePercent = 0
                });
            }

            try
            {
                using var db = new AppDbContext();

                var query = db.Memberships
                    .AsNoTracking()
                    .Include(m => m.Package)
                    .Where(m => m.BranchID == branchId &&
                        (m.Status == "Active" || m.Status == "Đang hoạt động" ||
                         m.Status == "Expired" || m.Status == "Hết hạn"));

                var list = query
                    .Where(m => m.RegisterDate.Year == targetYear || m.CreatedAt.Year == targetYear)
                    .ToList();

                foreach (var group in list.GroupBy(m => m.RegisterDate.Year == targetYear ? m.RegisterDate.Month : (m.CreatedAt.Year == targetYear ? m.CreatedAt.Month : m.RegisterDate.Month)))
                {
                    var item = result.FirstOrDefault(r => r.Month == group.Key);
                    if (item != null)
                    {
                        item.Revenue = group.Sum(m => m.PriceAtPurchase > 0 ? m.PriceAtPurchase : m.Price);
                        item.MembershipCount = group.Count();
                        var topPkg = group
                            .GroupBy(m => m.Package != null ? m.Package.PackageName : "Gói tập")
                            .OrderByDescending(g => g.Count())
                            .FirstOrDefault();
                        if (topPkg != null)
                        {
                            item.TopPackage = topPkg.Key;
                        }
                    }
                }

                decimal totalRev = result.Sum(r => r.Revenue);
                if (totalRev > 0)
                {
                    foreach (var r in result)
                    {
                        r.SharePercent = (double)Math.Round((r.Revenue / totalRev) * 100, 1);
                    }
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[RevenueService.GetMonthlyRevenueByBranch] Error: {ex.Message}");
            }

            return result;
        }

        /// <summary>
        /// Lấy doanh thu theo từng chi nhánh bằng cách JOIN bảng Branches với Memberships
        /// dựa trên cột BranchID và tính tổng cột PriceAtPurchase.
        /// </summary>
        public List<BranchRevenueDto> GetRevenueByBranch()
        {
            try
            {
                using var db = new AppDbContext();

                var branches = db.Branches.AsNoTracking().ToList();
                var memberships = db.Memberships
                    .AsNoTracking()
                    .Where(m => m.Status == "Active" || m.Status == "Đang hoạt động" ||
                                m.Status == "Expired" || m.Status == "Hết hạn")
                    .Select(m => new
                    {
                        m.BranchID,
                        m.MemberID,
                        Amount = m.PriceAtPurchase > 0 ? m.PriceAtPurchase : m.Price
                    })
                    .ToList();

                var staffs = db.Staffs.AsNoTracking().ToList();

                var list = new List<BranchRevenueDto>();
                foreach (var b in branches)
                {
                    var branchMemberships = memberships.Where(m => m.BranchID == b.BranchID).ToList();
                    decimal totalRev = branchMemberships.Sum(m => m.Amount);
                    int memberCount = branchMemberships.Select(m => m.MemberID).Distinct().Count();
                    if (memberCount == 0)
                    {
                        memberCount = db.Members.Count(m => m.BranchID == b.BranchID);
                    }

                    int staffCount = staffs.Count(s => s.BranchID == b.BranchID);

                    string shortName = b.BranchName
                        .Replace("QuanLyGym ", "")
                        .Replace("GymFit ", "");

                    list.Add(new BranchRevenueDto
                    {
                        BranchId = b.BranchID,
                        BranchName = b.BranchName,
                        ShortName = shortName,
                        Revenue = totalRev,
                        MemberCount = memberCount,
                        StaffCount = staffCount,
                        Status = b.Status
                    });
                }

                return list;
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[RevenueService.GetRevenueByBranch] Error: {ex.Message}");
                return new List<BranchRevenueDto>();
            }
        }

        /// <summary>
        /// Lấy số lượng hội viên mới đăng ký theo từng tháng.
        /// </summary>
        public List<MonthlyNewMembersDto> GetNewMembersByMonth(int year)
        {
            var result = new List<MonthlyNewMembersDto>();
            for (int m = 1; m <= 12; m++)
            {
                result.Add(new MonthlyNewMembersDto
                {
                    Month = m,
                    Label = $"T{m}",
                    Count = 0
                });
            }

            try
            {
                using var db = new AppDbContext();

                var members = db.Members
                    .AsNoTracking()
                    .Where(m => m.CreatedAt.Year == year)
                    .Select(m => m.CreatedAt.Month)
                    .ToList();

                foreach (var group in members.GroupBy(m => m))
                {
                    var item = result.FirstOrDefault(r => r.Month == group.Key);
                    if (item != null)
                    {
                        item.Count = group.Count();
                    }
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[RevenueService.GetNewMembersByMonth] Error: {ex.Message}");
            }

            return result;
        }

        /// <summary>
        /// Lấy danh sách hội viên sắp hết hạn thẻ tập (trong vòng N ngày tới).
        /// </summary>
        public List<BranchMonthlyNewMembersDto> GetNewMembersByBranchAndMonth(int year)
        {
            try
            {
                using var db = new AppDbContext();
                var members = db.Members.AsNoTracking().Include(m => m.Branch)
                    .Where(m => m.CreatedAt.Year == year)
                    .Select(m => new { Month = m.CreatedAt.Month, BranchName = m.Branch != null ? m.Branch.BranchName : "Chưa phân chi nhánh" })
                    .ToList();
                return members.GroupBy(x => new { x.Month, x.BranchName })
                    .Select(g => new BranchMonthlyNewMembersDto
                    {
                        Month = g.Key.Month,
                        Label = $"T{g.Key.Month}",
                        BranchName = g.Key.BranchName.Replace("QuanLyGym ", "").Replace("GymFit ", ""),
                        Count = g.Count()
                    }).OrderBy(x => x.Month).ThenBy(x => x.BranchName).ToList();
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[RevenueService.GetNewMembersByBranchAndMonth] Error: {ex.Message}");
                return new List<BranchMonthlyNewMembersDto>();
            }
        }

        public List<ExpiringMembershipDto> GetExpiringMemberships(int withinDays = 30)
        {
            try
            {
                using var db = new AppDbContext();

                DateTime today = DateTime.Today;
                DateTime threshold = today.AddDays(withinDays);

                var list = db.Memberships
                    .AsNoTracking()
                    .Include(m => m.Member)
                    .Include(m => m.Branch)
                    .Include(m => m.Package)
                .Where(m => m.EndDate >= today && m.EndDate <= threshold && (m.Status == "Đang hoạt động" || m.Status == "Active"))
                    .OrderBy(m => m.EndDate)
                    .Take(15)
                    .Select(m => new ExpiringMembershipDto
                    {
                        MemberName = m.Member != null ? m.Member.FullName : "Hội viên",
                        BranchName = m.Branch != null ? m.Branch.BranchName.Replace("QuanLyGym ", "").Replace("GymFit ", "") : "Cơ sở",
                        PackageName = m.Package != null ? m.Package.PackageName : "Gói tập",
                        EndDate = m.EndDate,
                        DaysRemaining = (int)Math.Max(0, (m.EndDate.Date - today).TotalDays)
                    })
                    .ToList();

                return list;
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[RevenueService.GetExpiringMemberships] Error: {ex.Message}");
                return new List<ExpiringMembershipDto>();
            }
        }

        /// <summary>
        /// Xuất báo cáo tổng quan doanh thu từ Database ra định dạng CSV.
        /// </summary>
        public string GenerateRevenueReportCsv(int year)
        {
            var sb = new StringBuilder();
            var summary = GetRevenueSummary(year);
            var monthly = GetMonthlyRevenue(year);
            var branches = GetRevenueByBranch();
            var expiring = GetExpiringMemberships(30);

            sb.AppendLine("=== BÁO CÁO TỔNG QUAN HỆ THỐNG PHÒNG GYM ===");
            sb.AppendLine($"Thời gian xuất báo cáo,{DateTime.Now:dd/MM/yyyy HH:mm:ss}");
            sb.AppendLine();

            sb.AppendLine("=== 1. CHỈ SỐ DOANH THU & QUY MÔ ===");
            sb.AppendLine("Chỉ số,Giá trị");
            sb.AppendLine($"Tổng doanh thu năm {year},{summary.TotalRevenue:N0} VNĐ");
            sb.AppendLine($"Tổng hội viên,{summary.TotalMembers:N0} người");
            sb.AppendLine($"Hội viên đang hoạt động,{summary.ActiveMembers:N0} người");
            sb.AppendLine($"Tổng số chi nhánh,{summary.TotalBranches:N0} cơ sở ({summary.ActiveBranches} đang mở)");
            sb.AppendLine($"Đội ngũ nhân sự,{summary.TotalStaff:N0} người");
            sb.AppendLine();

            sb.AppendLine($"=== 2. DOANH THU THEO THÁNG NĂM {year} (BẢNG MEMBERSHIPS - CỘT PRICEATPURCHASE) ===");
            sb.AppendLine("Tháng,Doanh thu (VNĐ),Doanh thu (Triệu đ)");
            decimal totalYear = 0;
            foreach (var m in monthly.Where(x => x.Revenue > 0))
            {
                sb.AppendLine($"{m.Label},{m.Revenue:N0},{m.RevenueInMillions:N2}");
                totalYear += m.Revenue;
            }
            sb.AppendLine($"Tổng cộng,{totalYear:N0},{(double)(totalYear / 1_000_000m):N2}");
            sb.AppendLine();

            sb.AppendLine("=== 3. DOANH THU THEO CHI NHÁNH (BẢNG MEMBERSHIPS - CỘT BRANCHID & PRICEATPURCHASE) ===");
            sb.AppendLine("Mã CN,Tên chi nhánh,Số hội viên,Số nhân viên,Doanh thu (VNĐ),Doanh thu (Triệu đ)");
            decimal totalBranchRev = 0;
            foreach (var b in branches)
            {
                sb.AppendLine($"CN-{b.BranchId},{b.BranchName},{b.MemberCount},{b.StaffCount},{b.Revenue:N0},{b.RevenueInMillions:N2}");
                totalBranchRev += b.Revenue;
            }
            sb.AppendLine($"Tổng cộng toàn hệ thống,,, ,{totalBranchRev:N0},{(double)(totalBranchRev / 1_000_000m):N2}");
            sb.AppendLine();

            sb.AppendLine("=== 4. DANH SÁCH HỘI VIÊN SẮP HẾT HẠN THẺ TẬP ===");
            sb.AppendLine("Họ và tên,Chi nhánh,Gói tập,Ngày hết hạn,Thời hạn còn lại");
            foreach (var exp in expiring)
            {
                sb.AppendLine($"{exp.MemberName},{exp.BranchName},{exp.PackageName},{exp.EndDate:dd/MM/yyyy},{exp.DaysRemaining} ngày");
            }

            return sb.ToString();
        }

        public string GenerateRevenueReportExcelHtml(int year)
        {
            string E(string? value) => System.Net.WebUtility.HtmlEncode(value ?? "");
            var summary = GetRevenueSummary(year);
            var monthly = GetMonthlyRevenue(year);
            var branches = GetRevenueByBranch();
            var expiring = GetExpiringMemberships(15);
            var packages = GetPackageDistribution();
            var newMembers = GetNewMembersByBranchAndMonth(year);
            var sb = new StringBuilder();

            sb.AppendLine("<!DOCTYPE html><html><head><meta charset='utf-8'><style>");
            sb.AppendLine("body{font-family:Segoe UI,Arial;color:#202124;font-size:10pt}h1{color:#17365D;font-size:20pt;margin:0 0 4px}h2{background:#1F4E78;color:#fff;padding:8px;font-size:12pt;margin:18px 0 0}table{border-collapse:collapse;width:100%;margin-bottom:12px}th{background:#D9EAF7;color:#17365D;font-weight:bold;border:1px solid #9FBAD0;padding:6px;text-align:left}td{border:1px solid #D0D7DE;padding:6px}tr:nth-child(even){background:#F6F9FC}.number{text-align:right}.money{color:#087F23;font-weight:bold;text-align:right}.meta{color:#666;font-style:italic}.kpi td{background:#EEF5FB;font-weight:bold}.total td{background:#E2F0D9;font-weight:bold}</style></head><body>");
            sb.AppendLine($"<h1>BÁO CÁO TỔNG QUAN HỆ THỐNG GYMFIT</h1><div class='meta'>Năm báo cáo: {year} · Xuất lúc: {DateTime.Now:dd/MM/yyyy HH:mm}</div>");
            sb.AppendLine("<h2>1. Chỉ số doanh thu và quy mô</h2><table class='kpi'><tr><th>Chỉ số</th><th>Giá trị</th></tr>");
            sb.AppendLine($"<tr><td>Tổng doanh thu năm {year}</td><td class='money'>{summary.TotalRevenue:N0} VNĐ</td></tr><tr><td>Tổng hội viên</td><td class='number'>{summary.TotalMembers:N0}</td></tr><tr><td>Hội viên đang hoạt động</td><td class='number'>{summary.ActiveMembers:N0}</td></tr><tr><td>Chi nhánh</td><td class='number'>{summary.TotalBranches:N0} ({summary.ActiveBranches} đang mở)</td></tr><tr><td>Nhân sự</td><td class='number'>{summary.TotalStaff:N0}</td></tr></table>");

            sb.AppendLine($"<h2>2. Doanh thu theo tháng năm {year}</h2><table><tr><th>Tháng</th><th>Doanh thu (VNĐ)</th><th>Doanh thu (triệu VNĐ)</th></tr>");
            foreach (var item in monthly) sb.AppendLine($"<tr><td>{E(item.Label)}</td><td class='money'>{item.Revenue:N0}</td><td class='number'>{item.RevenueInMillions:N2}</td></tr>");
            sb.AppendLine($"<tr class='total'><td>Tổng cộng</td><td class='money'>{monthly.Sum(x => x.Revenue):N0}</td><td class='number'>{monthly.Sum(x => x.RevenueInMillions):N2}</td></tr></table>");

            sb.AppendLine("<h2>3. Doanh thu theo chi nhánh</h2><table><tr><th>Mã CN</th><th>Chi nhánh</th><th>Hội viên</th><th>Nhân sự</th><th>Doanh thu (VNĐ)</th><th>Doanh thu (triệu VNĐ)</th></tr>");
            foreach (var item in branches) sb.AppendLine($"<tr><td>CN-{item.BranchId:D2}</td><td>{E(item.BranchName)}</td><td class='number'>{item.MemberCount}</td><td class='number'>{item.StaffCount}</td><td class='money'>{item.Revenue:N0}</td><td class='number'>{item.RevenueInMillions:N2}</td></tr>");
            sb.AppendLine("</table>");

            sb.AppendLine("<h2>4. Phân bổ gói tập</h2><table><tr><th>Gói tập</th><th>Số hội viên</th><th>Tỷ trọng</th><th>Doanh thu</th></tr>");
            foreach (var item in packages) sb.AppendLine($"<tr><td>{E(item.PackageName)}</td><td class='number'>{item.MemberCount}</td><td class='number'>{item.Percentage:N1}%</td><td class='money'>{item.Revenue:N0}</td></tr>");
            sb.AppendLine("</table>");

            sb.AppendLine("<h2>5. Hội viên mới theo chi nhánh và tháng</h2><table><tr><th>Tháng</th><th>Chi nhánh</th><th>Số hội viên mới</th></tr>");
            foreach (var item in newMembers) sb.AppendLine($"<tr><td>{E(item.Label)}</td><td>{E(item.BranchName)}</td><td class='number'>{item.Count}</td></tr>");
            sb.AppendLine("</table>");

            sb.AppendLine("<h2>6. Hội viên sắp hết hạn (15 ngày tới)</h2><table><tr><th>Hội viên</th><th>Chi nhánh</th><th>Gói tập</th><th>Ngày hết hạn</th><th>Còn lại</th></tr>");
            foreach (var item in expiring) sb.AppendLine($"<tr><td>{E(item.MemberName)}</td><td>{E(item.BranchName)}</td><td>{E(item.PackageName)}</td><td>{item.EndDate:dd/MM/yyyy}</td><td class='number'>{item.DaysRemaining} ngày</td></tr>");
            if (expiring.Count == 0) sb.AppendLine("<tr><td colspan='5'>Không có hội viên sắp hết hạn.</td></tr>");
            sb.AppendLine("</table></body></html>");
            return sb.ToString();
        }

        public string GenerateRevenueOnlyExcelHtml(int year, int? month = null, int? branchId = null)
        {
            string E(string? value) => System.Net.WebUtility.HtmlEncode(value ?? "");
            using var db = new AppDbContext();
            var membershipsQuery = db.Memberships.AsNoTracking()
                .Include(x => x.Member)
                .Include(x => x.Package)
                .Include(x => x.Branch)
                .Where(x => (x.Status == "Active" || x.Status == "Đang hoạt động" ||
                             x.Status == "Expired" || x.Status == "Hết hạn") &&
                            x.RegisterDate.Year == year);

            var maintenancesQuery = db.EquipmentMaintenances.AsNoTracking()
                .Include(x => x.Equipment).ThenInclude(x => x!.Room).ThenInclude(x => x!.Branch)
                .Where(x => x.MaintenanceDate.Year == year);

            var staffsQuery = db.Staffs.AsNoTracking()
                .Include(x => x.Branch)
                .Where(x => x.Status);

            if (month.HasValue)
            {
                membershipsQuery = membershipsQuery.Where(x => x.RegisterDate.Month == month.Value);
                maintenancesQuery = maintenancesQuery.Where(x => x.MaintenanceDate.Month == month.Value);
            }

            string branchFilterLabel = "Tất cả chi nhánh";
            if (branchId.HasValue)
            {
                membershipsQuery = membershipsQuery.Where(x => x.BranchID == branchId.Value);
                maintenancesQuery = maintenancesQuery.Where(x => x.Equipment != null && x.Equipment.Room != null && x.Equipment.Room.BranchID == branchId.Value);
                staffsQuery = staffsQuery.Where(x => x.BranchID == branchId.Value);
                branchFilterLabel = db.Branches.AsNoTracking().Where(b => b.BranchID == branchId.Value).Select(b => b.BranchName).FirstOrDefault() ?? $"Chi nhánh #{branchId.Value}";
            }

            var memberships = membershipsQuery.OrderByDescending(x => x.RegisterDate).ToList();
            var maintenances = maintenancesQuery.OrderByDescending(x => x.MaintenanceDate).ToList();
            var staffs = staffsQuery.ToList();

            decimal monthlyStaffSalary = staffs.Sum(x => x.BaseSalary);
            var monthly = Enumerable.Range(1, 12)
                .Where(m => !month.HasValue || m == month.Value)
                .Select(m =>
                {
                    decimal rev = memberships.Where(x => x.RegisterDate.Month == m).Sum(x => x.PriceAtPurchase > 0 ? x.PriceAtPurchase : x.Price);
                    decimal maint = maintenances.Where(x => x.MaintenanceDate.Month == m).Sum(x => x.Cost);
                    decimal sal = monthlyStaffSalary;
                    return new
                    {
                        Month = m,
                        Label = $"T{m}/{year % 100}",
                        Revenue = rev,
                        Maintenance = maint,
                        Salary = sal,
                        Net = rev - maint - sal
                    };
                }).ToList();

            var branches = memberships
                .GroupBy(x => new { Id = x.BranchID ?? 0, Name = x.Branch?.BranchName ?? "Chưa phân chi nhánh" })
                .Select(g => new
                {
                    BranchId = g.Key.Id,
                    BranchName = g.Key.Name,
                    MemberCount = g.Select(x => x.MemberID).Distinct().Count(),
                    Revenue = g.Sum(x => x.PriceAtPurchase > 0 ? x.PriceAtPurchase : x.Price)
                })
                .OrderByDescending(x => x.Revenue)
                .ToList();

            var packages = memberships
                .GroupBy(x => x.Package?.PackageName ?? "Gói tập")
                .Select(g => new
                {
                    PackageName = g.Key,
                    MemberCount = g.Count(),
                    Revenue = g.Sum(x => x.PriceAtPurchase > 0 ? x.PriceAtPurchase : x.Price)
                })
                .OrderByDescending(x => x.Revenue)
                .ToList();

            decimal packageTotal = memberships.Sum(x => x.PriceAtPurchase > 0 ? x.PriceAtPurchase : x.Price);
            decimal maintenanceTotal = maintenances.Sum(x => x.Cost);
            decimal staffSalaryTotal = staffs.Sum(x => x.BaseSalary) * (month.HasValue ? 1m : 12m);
            decimal netTotal = packageTotal - maintenanceTotal - staffSalaryTotal;

            string periodTitle = month.HasValue ? $"THÁNG {month.Value:D2}/{year}" : $"CẢ NĂM {year}";
            var sb = new StringBuilder();
            sb.AppendLine("<!DOCTYPE html><html><head><meta charset='utf-8'><style>");
            sb.AppendLine("body{font-family:Calibri,Arial;color:#1F2937;font-size:11pt;margin:20px 0;width:100%;min-width:1200px}.company{font-size:12pt;font-weight:bold;color:#17365D}.address{color:#4B5563}.title{text-align:center;color:#17365D;font-size:20pt;font-weight:bold;padding:16px 0 5px;width:100%}.period{text-align:center;font-weight:bold;color:#374151;padding-bottom:16px;width:100%}.cards{width:100%;margin-bottom:18px}.cards td{background:#E2F0D9;border:1px solid #A9D18E;text-align:center;padding:9px;font-weight:bold}.cards .value{font-size:15pt;color:#087F23}.section{background:#1F3F8F;color:white;font-size:12pt;font-weight:bold;text-align:center;padding:7px;margin-top:16px;width:100%}table{border-collapse:collapse;width:100%;min-width:1200px;margin-bottom:12px;table-layout:fixed}th{background:#D9EAD3;color:#17365D;border:1px solid #9BBB89;padding:7px;text-align:center;font-weight:bold}td{border:1px solid #C9D6C3;padding:6px;vertical-align:top;word-wrap:break-word}tr:nth-child(even){background:#F6FAF4}.number{text-align:right}.money{color:#087F23;font-weight:bold;text-align:right}.cost{color:#C00000;font-weight:bold;text-align:right}.total td{background:#D9E2F3;font-weight:bold}.detail th:nth-child(1){width:5%}.detail th:nth-child(2){width:10%}.detail th:nth-child(3){width:9%}.detail th:nth-child(4){width:10%}.detail th:nth-child(5){width:15%}.detail th:nth-child(6){width:14%}.detail th:nth-child(7){width:24%}.detail th:nth-child(8){width:13%}.desc{color:#4B5563;font-size:10pt;font-style:italic;margin:4px 0 8px}.note{color:#6B7280;font-size:9pt;margin-top:16px;text-align:center;width:100%}</style></head><body>");
            sb.AppendLine("<div class='company'>GYMFIT</div><div class='address'>Hệ thống quản lý phòng tập</div>");
            sb.AppendLine($"<div class='title'>BÁO CÁO DOANH THU HỢP NHẤT GYMFIT ({periodTitle})</div><div class='period'>Chi nhánh: {E(branchFilterLabel)} | Ngày xuất báo cáo: {DateTime.Now:dd/MM/yyyy HH:mm}</div>");
            int totalDocs = memberships.Count + maintenances.Count + staffs.Count;
            sb.AppendLine("<table width='100%' class='cards'><tr><td>TỔNG THU GÓI TẬP</td><td>TỔNG CHI BẢO TRÌ</td><td>TỔNG CHI LƯƠNG NV</td><td>TỔNG THU RÒNG</td><td>SỐ CHỨNG TỪ</td></tr>");
            sb.AppendLine($"<tr><td class='value'>{packageTotal:N0} VNĐ</td><td class='cost'>-{maintenanceTotal:N0} VNĐ</td><td class='cost'>-{staffSalaryTotal:N0} VNĐ</td><td class='value'>{netTotal:N0} VNĐ</td><td class='value'>{totalDocs}</td></tr></table>");
            sb.AppendLine("<table width='100%'><tr><th colspan='3' class='section'>1. TỔNG HỢP TÀI CHÍNH KỲ BÁO CÁO</th></tr><tr><th>Nội dung</th><th>Số lượng</th><th>Giá trị (VNĐ)</th></tr>");
            sb.AppendLine($"<tr><td>Tổng thu bán gói tập (Memberships)</td><td class='number'>{memberships.Count}</td><td class='money'>{packageTotal:N0}</td></tr><tr><td>Tổng chi phí sửa chữa / bảo trì máy</td><td class='number'>{maintenances.Count}</td><td class='cost'>-{maintenanceTotal:N0}</td></tr><tr><td>Tổng chi phí lương nhân viên ({(month.HasValue ? "1 tháng" : "12 tháng")})</td><td class='number'>{staffs.Count}</td><td class='cost'>-{staffSalaryTotal:N0}</td></tr><tr class='total'><td>TỔNG THU RÒNG HỢP NHẤT</td><td class='number'>{totalDocs}</td><td class='money'>{netTotal:N0}</td></tr></table>");
            sb.AppendLine("<table width='100%'><tr><td style='border:none'>&nbsp;</td></tr></table>");
            sb.AppendLine("<table width='100%'><tr><th colspan='5' class='section'>2. DOANH THU – CHI PHÍ THEO THÁNG</th></tr><tr><th>Tháng</th><th>Thu gói tập (VNĐ)</th><th>Chi bảo trì (VNĐ)</th><th>Chi lương NV (VNĐ)</th><th>Thu ròng (VNĐ)</th></tr>");
            foreach (var item in monthly) sb.AppendLine($"<tr><td>{E(item.Label)}</td><td class='money'>{item.Revenue:N0}</td><td class='cost'>-{item.Maintenance:N0}</td><td class='cost'>-{item.Salary:N0}</td><td class='{(item.Net < 0 ? "cost" : "money")}'>{item.Net:N0}</td></tr>");
            sb.AppendLine($"<tr class='total'><td>TỔNG CỘNG</td><td class='money'>{monthly.Sum(x => x.Revenue):N0}</td><td class='cost'>-{monthly.Sum(x => x.Maintenance):N0}</td><td class='cost'>-{monthly.Sum(x => x.Salary):N0}</td><td class='{(monthly.Sum(x => x.Net) < 0 ? "cost" : "money")}'>{monthly.Sum(x => x.Net):N0}</td></tr></table>");
            sb.AppendLine("<table width='100%'><tr><td style='border:none'>&nbsp;</td></tr></table>");
            sb.AppendLine("<table width='100%'><tr><th colspan='4' class='section'>3. DOANH THU THEO CHI NHÁNH</th></tr><tr><th>Mã chi nhánh</th><th>Chi nhánh</th><th>Hội viên</th><th>Doanh thu (VNĐ)</th></tr>"); foreach (var item in branches) sb.AppendLine($"<tr><td>{(item.BranchId > 0 ? $"CN-{item.BranchId:D2}" : "-")}</td><td>{E(item.BranchName)}</td><td class='number'>{item.MemberCount}</td><td class='money'>{item.Revenue:N0}</td></tr>"); sb.AppendLine("</table>");
            sb.AppendLine("<table width='100%'><tr><td style='border:none'>&nbsp;</td></tr></table>");
            sb.AppendLine("<table width='100%' class='detail'><tr><th colspan='8' class='section'>4. SỔ CHI TIẾT THU – CHI</th></tr><tr><th>STT</th><th>Thời gian</th><th>Nguồn</th><th>Mã chứng từ</th><th>Khách hàng / Thiết bị / NV</th><th>Chi nhánh</th><th>Nội dung / Diễn giải</th><th>Số tiền (VNĐ)</th></tr>");
            int stt = 1;
            var salaryMonths = month.HasValue ? new[] { month.Value } : Enumerable.Range(1, 12).ToArray();
            var staffDetailRows = salaryMonths.SelectMany(m =>
            {
                var endOfMonth = new DateTime(year, m, DateTime.DaysInMonth(year, m));
                return staffs.Select(x => new
                {
                    Date = endOfMonth,
                    DateText = endOfMonth.ToString("dd/MM/yyyy"),
                    Source = "Lương NV",
                    Code = $"#NV-{x.StaffID:D4}",
                    Name = x.FullName,
                    Branch = x.Branch?.BranchName ?? "Chưa phân chi nhánh",
                    Description = $"Lương tháng {m:D2}/{year}",
                    Amount = x.BaseSalary,
                    Cost = true
                });
            });
            var detailRows = memberships
                .Select(x => new { Date = x.RegisterDate, DateText = x.RegisterDate.ToString("dd/MM/yyyy"), Source = "Gói tập", Code = $"#{x.MembershipID:D5}", Name = x.Member?.FullName ?? "Hội viên", Branch = x.Branch?.BranchName ?? "Chưa phân chi nhánh", Description = $"Đăng ký gói: {x.Package?.PackageName ?? "Gói tập"}", Amount = x.PriceAtPurchase > 0 ? x.PriceAtPurchase : x.Price, Cost = false })
                .Concat(maintenances.Select(x => new { Date = x.MaintenanceDate, DateText = x.MaintenanceDate.ToString("dd/MM/yyyy"), Source = "Bảo trì", Code = $"#MT-{x.MaintenanceID:D4}", Name = x.Equipment?.EquipmentName ?? "Thiết bị", Branch = x.Equipment?.Room?.Branch?.BranchName ?? "Chưa phân chi nhánh", Description = x.Description, Amount = x.Cost, Cost = true }))
                .Concat(staffDetailRows)
                .OrderByDescending(x => x.Date);
            foreach (var x in detailRows)
            {
                sb.AppendLine($"<tr><td class='number'>{stt++}</td><td>{E(x.DateText)}</td><td>{x.Source}</td><td>{E(x.Code)}</td><td>{E(x.Name)}</td><td>{E(x.Branch)}</td><td>{E(x.Description)}</td><td class='{(x.Cost ? "cost" : "money")}'>{(x.Cost ? "-" : "+")}{x.Amount:N0}</td></tr>");
            }
            sb.AppendLine($"<tr class='total'><td colspan='7'>TỔNG CỘNG DOANH THU RÒNG</td><td class='{(netTotal < 0 ? "cost" : "money")}'>{netTotal:N0}</td></tr></table><table width='100%'><tr><td style='border:none'>&nbsp;</td></tr></table><table width='100%'><tr><th colspan='4' class='section'>5. DOANH THU THEO GÓI TẬP</th></tr><tr><th>Gói tập</th><th>Số lượt</th><th>Doanh thu (VNĐ)</th><th>Tỷ trọng</th></tr>");
            foreach (var item in packages.Where(x => x.Revenue > 0))
            {
                double share = packageTotal > 0 ? (double)(item.Revenue / packageTotal * 100m) : 0;
                sb.AppendLine($"<tr><td>{E(item.PackageName)}</td><td class='number'>{item.MemberCount}</td><td class='money'>{item.Revenue:N0}</td><td class='number'>{share:N1}%</td></tr>");
            }
            sb.AppendLine("</table><div class='note'>Báo cáo được tổng hợp trực tiếp từ dữ liệu giao dịch trong cơ sở dữ liệu GymFit.</div></body></html>");
            return sb.ToString();
        }

        public List<KeyValuePair<int, string>> GetBranchOptions()
        {
            try
            {
                using var db = new AppDbContext();
                return db.Branches.AsNoTracking()
                    .OrderBy(x => x.BranchName)
                    .Select(x => new KeyValuePair<int, string>(x.BranchID, x.BranchName))
                    .ToList();
            }
            catch
            {
                return new List<KeyValuePair<int, string>>();
            }
        }

        public (decimal PackageTotal, decimal MaintenanceCost, decimal StaffSalaryCost, decimal NetTotal, List<(int Month, decimal Revenue, decimal Cost, decimal StaffSalary)> MonthlySeries, List<(string Date, string Source, string Code, string Customer, string Branch, string Description, string Amount, string Status)> Rows) GetGeneralReportData(int year, int? month, int? branchId)
        {
            using var db = new AppDbContext();
            var msYear = db.Memberships.AsNoTracking()
                .Include(x => x.Member)
                .Include(x => x.Package)
                .Include(x => x.Branch)
                .Where(x => (x.Status == "Active" || x.Status == "Đang hoạt động" ||
                             x.Status == "Expired" || x.Status == "Hết hạn") &&
                            x.RegisterDate.Year == year && (!branchId.HasValue || x.BranchID == branchId.Value))
                .ToList();

            var mtYear = db.EquipmentMaintenances.AsNoTracking()
                .Include(x => x.Equipment).ThenInclude(x => x!.Room).ThenInclude(x => x!.Branch)
                .Where(x => x.MaintenanceDate.Year == year && (!branchId.HasValue || (x.Equipment != null && x.Equipment.Room != null && x.Equipment.Room.BranchID == branchId.Value)))
                .ToList();

            var staffs = db.Staffs.AsNoTracking()
                .Include(x => x.Branch)
                .Where(x => x.Status && (!branchId.HasValue || x.BranchID == branchId.Value))
                .ToList();

            var msFiltered = month.HasValue ? msYear.Where(x => x.RegisterDate.Month == month.Value).ToList() : msYear;
            var mtFiltered = month.HasValue ? mtYear.Where(x => x.MaintenanceDate.Month == month.Value).ToList() : mtYear;

            decimal packageTotal = msFiltered.Sum(x => x.PriceAtPurchase > 0 ? x.PriceAtPurchase : x.Price);
            decimal cost = mtFiltered.Sum(x => x.Cost);
            decimal monthlySalary = staffs.Sum(x => x.BaseSalary);
            decimal staffSalaryCost = monthlySalary * (month.HasValue ? 1m : 12m);
            decimal net = packageTotal - cost - staffSalaryCost;

            var monthlySeries = Enumerable.Range(1, 12)
                .Select(m => (
                    Month: m,
                    Revenue: msYear.Where(x => x.RegisterDate.Month == m).Sum(x => x.PriceAtPurchase > 0 ? x.PriceAtPurchase : x.Price),
                    Cost: mtYear.Where(x => x.MaintenanceDate.Month == m).Sum(x => x.Cost),
                    StaffSalary: monthlySalary
                ))
                .ToList();

            var rows = new List<(string Date, string Source, string Code, string Customer, string Branch, string Description, string Amount, string Status)>();
            foreach (var x in msFiltered.OrderByDescending(x => x.RegisterDate))
            {
                rows.Add((
                    x.RegisterDate.ToString("dd/MM/yyyy"),
                    "Gói tập",
                    $"#{x.MembershipID:D5}",
                    x.Member?.FullName ?? "Hội viên",
                    x.Branch?.BranchName ?? "Chưa phân chi nhánh",
                    $"Đăng ký {x.Package?.PackageName ?? "gói tập"}",
                    $"+{(x.PriceAtPurchase > 0 ? x.PriceAtPurchase : x.Price):N0} ₫",
                    "Thành công"
                ));
            }
            foreach (var x in mtFiltered.OrderByDescending(x => x.MaintenanceDate))
            {
                rows.Add((
                    x.MaintenanceDate.ToString("dd/MM/yyyy"),
                    "Bảo trì",
                    $"#MT-{x.MaintenanceID:D4}",
                    x.Equipment?.EquipmentName ?? "Thiết bị",
                    x.Equipment?.Room?.Branch?.BranchName ?? "Chưa phân chi nhánh",
                    x.Description,
                    $"-{x.Cost:N0} ₫",
                    x.Status
                ));
            }

            var salaryMonths = month.HasValue ? new[] { month.Value } : Enumerable.Range(1, 12).ToArray();
            foreach (int m in salaryMonths.OrderByDescending(m => m))
            {
                var endOfMonth = new DateTime(year, m, DateTime.DaysInMonth(year, m));
                foreach (var s in staffs.OrderByDescending(x => x.BaseSalary))
                {
                    rows.Add((
                        endOfMonth.ToString("dd/MM/yyyy"),
                        "Lương NV",
                        $"#NV-{s.StaffID:D4}",
                        s.FullName,
                        s.Branch?.BranchName ?? "Chưa phân chi nhánh",
                        $"Lương tháng {m:D2}/{year}",
                        $"-{s.BaseSalary:N0} ₫",
                        "Đã tính"
                    ));
                }
            }

            return (packageTotal, cost, staffSalaryCost, net, monthlySeries, rows);
        }

        /// <summary>
        /// Lấy danh sách lịch đặt tập với PT gần nhất từ Database (bảng Schedules).
        /// </summary>
        public List<RecentPTScheduleDto> GetRecentPTSchedules(int count = 5)
        {
            try
            {
                using var db = new AppDbContext();
                return db.Schedules.AsNoTracking()
                    .Include(s => s.Member)
                    .Include(s => s.PT)
                    .Include(s => s.Branch)
                    .Include(s => s.Room)
                        .ThenInclude(r => r.Branch)
                    .OrderByDescending(s => s.TrainingDate)
                    .ThenByDescending(s => s.StartTime)
                    .Take(count)
                    .Select(s => new RecentPTScheduleDto
                    {
                        ScheduleId = s.ScheduleID,
                        MemberName = s.Member != null ? s.Member.FullName : "Hội viên",
                        PTName = s.PT != null ? s.PT.FullName : "HLV",
                        BranchName = s.Branch != null
                            ? s.Branch.BranchName.Replace("QuanLyGym ", "").Replace("GymFit ", "")
                            : (s.Room != null && s.Room.Branch != null ? s.Room.Branch.BranchName.Replace("QuanLyGym ", "").Replace("GymFit ", "") : "Chưa phân chi nhánh"),
                        TrainingDate = s.TrainingDate,
                        StartTime = s.StartTime,
                        EndTime = s.EndTime,
                        Status = s.Status
                    })
                    .ToList();
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[RevenueService.GetRecentPTSchedules] Error: {ex.Message}");
                return new List<RecentPTScheduleDto>();
            }
        }

        /// <summary>
        /// Lấy danh sách giao dịch / đơn mua gói tập gần nhất từ Database (bảng Memberships).
        /// </summary>
        public List<RecentTransactionDto> GetRecentTransactions(int count = 5)
        {
            try
            {
                using var db = new AppDbContext();
                var list = db.Memberships.AsNoTracking()
                    .Include(m => m.Member)
                        .ThenInclude(member => member!.Branch)
                    .Include(m => m.Package)
                    .Include(m => m.Branch)
                    .Where(m => m.Status == "Active" || m.Status == "Đang hoạt động" ||
                                m.Status == "Expired" || m.Status == "Hết hạn")
                    .OrderByDescending(m => m.RegisterDate)
                    .ThenByDescending(m => m.MembershipID)
                    .Take(count)
                    .ToList();

                var result = new List<RecentTransactionDto>();
                foreach (var m in list)
                {
                    result.Add(new RecentTransactionDto
                    {
                        MembershipId = m.MembershipID,
                        BranchName = m.Branch != null
                            ? m.Branch.BranchName.Replace("QuanLyGym ", "").Replace("GymFit ", "")
                            : (m.Member != null && m.Member.Branch != null ? m.Member.Branch.BranchName.Replace("QuanLyGym ", "").Replace("GymFit ", "") : "Chưa phân chi nhánh"),
                        CustomerName = m.Member != null ? m.Member.FullName : "Khách hàng",
                        PackageName = m.Package != null ? m.Package.PackageName : "Gói tập Gym",
                        PurchaseDate = m.RegisterDate != default ? m.RegisterDate : m.CreatedAt,
                        PaymentMethod = "Chưa lưu trong CSDL",
                        Amount = m.PriceAtPurchase > 0 ? m.PriceAtPurchase : m.Price,
                        Status = (m.Status == "Đang hoạt động" || m.Status == "Active") ? "Đang hoạt động" : (m.Status == "Hết hạn" || m.Status == "Expired" ? "Hết hạn" : m.Status)
                    });
                }
                return result;
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[RevenueService.GetRecentTransactions] Error: {ex.Message}");
                return new List<RecentTransactionDto>();
            }
        }

        /// <summary>
        /// Lấy tỷ trọng phân bổ hội viên theo từng gói tập từ Database (bảng Memberships & Packages).
        /// </summary>
        public List<PackageDistributionDto> GetPackageDistribution()
        {
            try
            {
                using var db = new AppDbContext();
                var packages = db.Packages.AsNoTracking().ToList();
                var memberships = db.Memberships.AsNoTracking()
                    .Where(m => m.Status == "Active" || m.Status == "Đang hoạt động" ||
                                m.Status == "Expired" || m.Status == "Hết hạn")
                    .ToList();

                var result = new List<PackageDistributionDto>();
                int totalMemberships = memberships.Count;

                foreach (var pkg in packages)
                {
                    var mList = memberships.Where(m => m.PackageID == pkg.PackageID).ToList();
                    int count = mList.Count;
                    decimal rev = mList.Sum(m => m.PriceAtPurchase > 0 ? m.PriceAtPurchase : m.Price);
                    double percent = totalMemberships > 0 ? Math.Round((double)count / totalMemberships * 100, 1) : 0;

                    result.Add(new PackageDistributionDto
                    {
                        PackageName = pkg.PackageName,
                        MemberCount = count,
                        Percentage = percent,
                        Revenue = rev
                    });
                }

                return result.OrderByDescending(x => x.MemberCount).ToList();
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[RevenueService.GetPackageDistribution] Error: {ex.Message}");
                return new List<PackageDistributionDto>();
            }
        }
    }
}
