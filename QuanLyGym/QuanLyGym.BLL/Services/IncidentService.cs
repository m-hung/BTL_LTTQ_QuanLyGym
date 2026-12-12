using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.EntityFrameworkCore;
using QuanLyGym.BLL.Models;
using QuanLyGym.DAL;
using QuanLyGym.DAL.Entities;

namespace QuanLyGym.BLL.Services
{
    public class IncidentService
    {
        private static IncidentService? _instance;
        public static IncidentService Instance => _instance ??= new IncidentService();

        public static string NormalizeStatus(string? status)
        {
            if (string.IsNullOrWhiteSpace(status)) return "New";
            string s = status.Trim();
            if (string.Equals(s, "Acknowledged", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(s, "Resolved", StringComparison.OrdinalIgnoreCase))
            {
                return "Acknowledged";
            }
            return "New";
        }

        public static string NormalizeCategory(string? category, int? equipmentId)
        {
            if (!string.IsNullOrWhiteSpace(category))
            {
                if (string.Equals(category.Trim(), "Service", StringComparison.OrdinalIgnoreCase))
                    return "Service";
                if (string.Equals(category.Trim(), "Equipment", StringComparison.OrdinalIgnoreCase))
                    return "Equipment";
            }
            return equipmentId.HasValue ? "Equipment" : "Service";
        }

        /// <summary>
        /// Truy xuất toàn bộ danh sách sự cố & phản hồi kèm thông tin thiết bị, chi nhánh và người gửi
        /// </summary>
        public List<IncidentDto> GetIncidents(IncidentFilterDto? filter = null)
        {
            try
            {
                using var db = new AppDbContext();

                var incidents = db.Incidents
                    .Include(i => i.Equipment)
                        .ThenInclude(e => e!.Room)
                            .ThenInclude(r => r!.Branch)
                    .Include(i => i.Branch)
                    .Include(i => i.Account)
                    .AsNoTracking()
                    .ToList();

                var memberLookup = db.Members
                    .AsNoTracking()
                    .Where(m => m.AccountID > 0)
                    .GroupBy(m => m.AccountID)
                    .ToDictionary(g => g.Key, g => g.First());

                var result = new List<IncidentDto>(incidents.Count);
                foreach (var inc in incidents)
                {
                    var eq = inc.Equipment;
                    int? resolvedBranchId = inc.BranchID ?? eq?.Room?.BranchID;
                    string branchName = inc.Branch?.BranchName
                        ?? eq?.Room?.Branch?.BranchName
                        ?? "Toàn hệ thống";

                    memberLookup.TryGetValue(inc.ReportedBy, out var member);
                    string username = inc.Account?.Username ?? $"user_{inc.ReportedBy}";
                    string fullName = member?.FullName ?? string.Empty;
                    string phone = member?.Phone ?? string.Empty;

                    string eqCode = eq != null && !string.IsNullOrWhiteSpace(eq.EquipmentCode)
                        ? eq.EquipmentCode
                        : (inc.EquipmentID.HasValue ? $"TB-{inc.EquipmentID.Value:D4}" : string.Empty);

                    result.Add(new IncidentDto
                    {
                        IncidentID = inc.IncidentID,
                        EquipmentID = inc.EquipmentID,
                        EquipmentCode = eqCode,
                        EquipmentName = eq?.EquipmentName ?? string.Empty,
                        EquipmentStatus = eq != null ? EquipmentService.NormalizeStatus(eq.Status) : string.Empty,
                        RoomName = eq?.Room?.RoomName ?? string.Empty,
                        Category = NormalizeCategory(inc.Category, inc.EquipmentID),
                        ServiceTopic = inc.ServiceTopic,
                        BranchID = resolvedBranchId,
                        BranchName = branchName,
                        Rating = inc.Rating,
                        ReportedBy = inc.ReportedBy,
                        ReporterUsername = username,
                        ReporterFullName = fullName,
                        ReporterPhone = phone,
                        ReportDate = inc.ReportDate,
                        Description = inc.Description ?? string.Empty,
                        Status = NormalizeStatus(inc.Status),
                        ResolvedDate = inc.ResolvedDate,
                        Note = inc.Note ?? string.Empty
                    });
                }

                if (filter != null)
                {
                    if (string.Equals(filter.QuickTab, "New", StringComparison.OrdinalIgnoreCase))
                    {
                        result = result.Where(x => x.IsNew).ToList();
                    }
                    else if (string.Equals(filter.QuickTab, "Equipment", StringComparison.OrdinalIgnoreCase))
                    {
                        result = result.Where(x => x.IsEquipment).ToList();
                    }
                    else if (string.Equals(filter.QuickTab, "Service", StringComparison.OrdinalIgnoreCase))
                    {
                        result = result.Where(x => !x.IsEquipment).ToList();
                    }

                    if (filter.BranchID.HasValue && filter.BranchID.Value > 0)
                    {
                        result = result.Where(x => x.BranchID == filter.BranchID.Value).ToList();
                    }

                    if (filter.RatingFilter.HasValue)
                    {
                        if (filter.RatingFilter.Value == 0)
                        {
                            result = result.Where(x => x.Rating.HasValue).ToList();
                        }
                        else if (filter.RatingFilter.Value >= 1 && filter.RatingFilter.Value <= 5)
                        {
                            result = result.Where(x => x.Rating == filter.RatingFilter.Value).ToList();
                        }
                    }

                    if (filter.FromDate.HasValue)
                    {
                        DateTime from = filter.FromDate.Value.Date;
                        result = result.Where(x => x.ReportDate.Date >= from).ToList();
                    }

                    if (filter.ToDate.HasValue)
                    {
                        DateTime to = filter.ToDate.Value.Date;
                        result = result.Where(x => x.ReportDate.Date <= to).ToList();
                    }

                    if (!string.IsNullOrWhiteSpace(filter.SearchKeyword))
                    {
                        string kw = filter.SearchKeyword.Trim().ToLowerInvariant();
                        result = result.Where(x =>
                            x.CodeDisplay.ToLowerInvariant().Contains(kw) ||
                            x.Description.ToLowerInvariant().Contains(kw) ||
                            x.TargetDisplay.ToLowerInvariant().Contains(kw) ||
                            x.BranchName.ToLowerInvariant().Contains(kw) ||
                            x.ReporterDisplay.ToLowerInvariant().Contains(kw) ||
                            x.Note.ToLowerInvariant().Contains(kw)
                        ).ToList();
                    }
                }

                return result
                    .OrderByDescending(x => x.IsNew)
                    .ThenByDescending(x => x.ReportDate)
                    .ThenByDescending(x => x.IncidentID)
                    .ToList();
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[IncidentService.GetIncidents] Error: {ex.Message}");
                return new List<IncidentDto>();
            }
        }

        /// <summary>
        /// Tổng hợp 4 KPI ở đầu trang Quản lý Sự cố & Phản hồi
        /// </summary>
        public IncidentSummaryDto GetSummary(IEnumerable<IncidentDto>? source = null)
        {
            var list = source?.ToList() ?? GetIncidents();
            var rated = list.Where(x => x.Rating.HasValue && x.Rating.Value >= 1 && x.Rating.Value <= 5).ToList();

            return new IncidentSummaryDto
            {
                TotalCount = list.Count,
                NewCount = list.Count(x => x.IsNew),
                EquipmentCount = list.Count(x => x.IsEquipment),
                EquipmentNewCount = list.Count(x => x.IsEquipment && x.IsNew),
                ServiceCount = list.Count(x => !x.IsEquipment),
                ServiceNewCount = list.Count(x => !x.IsEquipment && x.IsNew),
                RatedCount = rated.Count,
                AverageRating = rated.Count > 0 ? rated.Average(x => x.Rating!.Value) : 0.0
            };
        }

        public int GetNewIncidentCount()
        {
            try
            {
                using var db = new AppDbContext();
                return db.Incidents.Count(i => i.Status == "New" || (i.Status != "Acknowledged" && i.Status != "Resolved"));
            }
            catch
            {
                return 0;
            }
        }

        public List<IncidentDto> GetPendingNewIncidents(int maxCount = 6)
        {
            var list = GetIncidents(new IncidentFilterDto { QuickTab = "New" });
            return list.Take(maxCount).ToList();
        }

        /// <summary>
        /// Tiếp nhận sự cố / phản hồi, lưu ghi chú quản lý và tự động gửi thông báo về hội viên
        /// </summary>
        public (bool Success, string Message) AcknowledgeIncident(int incidentId, string? adminNote, bool sendNotification = true)
        {
            try
            {
                if (incidentId <= 0)
                    return (false, "Mã sự cố / phản hồi không hợp lệ.");

                using var db = new AppDbContext();
                var inc = db.Incidents
                    .Include(i => i.Equipment)
                        .ThenInclude(e => e!.Room)
                    .FirstOrDefault(i => i.IncidentID == incidentId);

                if (inc == null)
                    return (false, "Không tìm thấy bản ghi sự cố / phản hồi trong cơ sở dữ liệu.");

                string cleanNote = (adminNote ?? string.Empty).Trim();
                if (string.IsNullOrWhiteSpace(cleanNote))
                {
                    cleanNote = NormalizeCategory(inc.Category, inc.EquipmentID) == "Equipment"
                        ? "Ban quản lý đã tiếp nhận báo hỏng và đang sắp xếp bộ phận kỹ thuật kiểm tra thiết bị."
                        : "Ban quản lý đã tiếp nhận phản ánh và ghi nhận đóng góp của bạn.";
                }
                if (cleanNote.Length > 500)
                    cleanNote = cleanNote.Substring(0, 500);

                inc.Status = "Acknowledged";
                inc.ResolvedDate = DateTime.Now;
                inc.Note = cleanNote;

                if (sendNotification && inc.ReportedBy > 0)
                {
                    bool isEquip = NormalizeCategory(inc.Category, inc.EquipmentID) == "Equipment";
                    string targetName = isEquip
                        ? (inc.Equipment != null ? $"{inc.Equipment.EquipmentName} ({inc.Equipment.EquipmentCode})" : $"thiết bị #{inc.EquipmentID}")
                        : (!string.IsNullOrWhiteSpace(inc.ServiceTopic) ? inc.ServiceTopic! : "Dịch vụ phòng tập");

                    string title = isEquip
                        ? $"Phản hồi báo hỏng: {targetName}"
                        : $"Phản hồi góp ý: {targetName}";
                    if (title.Length > 150) title = title.Substring(0, 150);

                    string content = $"Sự cố/phản hồi #{inc.IncidentID} đã được quản lý tiếp nhận. Phản hồi: {cleanNote}";
                    if (content.Length > 500) content = content.Substring(0, 500);

                    db.Notifications.Add(new Notification
                    {
                        AccountID = inc.ReportedBy,
                        BranchID = inc.BranchID ?? inc.Equipment?.Room?.BranchID,
                        NotificationType = isEquip ? "Maintenance" : "System",
                        Title = title,
                        Content = content,
                        IsRead = false,
                        CreatedAt = DateTime.Now
                    });
                }

                db.SaveChanges();
                return (true, sendNotification
                    ? "Đã tiếp nhận xử lý, lưu phản hồi và gửi thông báo tới hội viên thành công!"
                    : "Đã tiếp nhận xử lý và lưu phản hồi thành công!");
            }
            catch (Exception ex)
            {
                return (false, $"Lỗi cập nhật xử lý sự cố: {ex.Message}");
            }
        }

        /// <summary>
        /// Liên kết sau khi tạo phiếu bảo trì từ sự cố thiết bị:
        /// đồng bộ trạng thái thiết bị (nếu chưa hoàn thành), chuyển sự cố sang Acknowledged và gửi thông báo cho hội viên.
        /// </summary>
        public (bool Success, string Message) LinkMaintenanceAndAcknowledge(
            int incidentId,
            int maintenanceId,
            string maintenanceStatus,
            string? adminNote = null,
            bool updateEquipmentStatus = true,
            bool sendNotification = true)
        {
            try
            {
                using var db = new AppDbContext();
                var inc = db.Incidents
                    .Include(i => i.Equipment)
                        .ThenInclude(e => e!.Room)
                    .FirstOrDefault(i => i.IncidentID == incidentId);

                if (inc == null)
                    return (false, "Không tìm thấy sự cố thiết bị để liên kết.");

                if (updateEquipmentStatus && inc.Equipment != null)
                {
                    string normalizedMaintStatus = MaintenanceService.NormalizeStatus(maintenanceStatus);
                    if (normalizedMaintStatus != "Hoàn thành")
                    {
                        inc.Equipment.Status = "Cần bảo trì";
                    }
                }

                string note = (adminNote ?? string.Empty).Trim();
                if (string.IsNullOrWhiteSpace(note))
                {
                    note = maintenanceId > 0
                        ? $"Đã tiếp nhận sự cố và tạo phiếu bảo trì #{maintenanceId} ({maintenanceStatus}) để kỹ thuật viên xử lý."
                        : "Đã tiếp nhận sự cố và lập lịch bảo trì cho thiết bị.";
                }
                else if (maintenanceId > 0 && !note.Contains($"#{maintenanceId}"))
                {
                    note = $"{note} (Đã lập phiếu bảo trì #{maintenanceId})";
                }
                if (note.Length > 500) note = note.Substring(0, 500);

                inc.Status = "Acknowledged";
                inc.ResolvedDate = DateTime.Now;
                inc.Note = note;

                if (sendNotification && inc.ReportedBy > 0)
                {
                    string eqLabel = inc.Equipment != null
                        ? $"{inc.Equipment.EquipmentName} ({inc.Equipment.EquipmentCode})"
                        : $"Thiết bị #{inc.EquipmentID}";

                    string title = $"Đã lập lịch bảo trì cho {eqLabel}";
                    if (title.Length > 150) title = title.Substring(0, 150);

                    string content = $"Báo hỏng #{inc.IncidentID} đã được tiếp nhận và tạo phiếu bảo trì #{maintenanceId}. Ghi chú: {note}";
                    if (content.Length > 500) content = content.Substring(0, 500);

                    db.Notifications.Add(new Notification
                    {
                        AccountID = inc.ReportedBy,
                        BranchID = inc.BranchID ?? inc.Equipment?.Room?.BranchID,
                        NotificationType = "Maintenance",
                        Title = title,
                        Content = content,
                        IsRead = false,
                        CreatedAt = DateTime.Now
                    });
                }

                db.SaveChanges();
                return (true, "Đã liên kết phiếu bảo trì, cập nhật trạng thái thiết bị và tiếp nhận sự cố thành công!");
            }
            catch (Exception ex)
            {
                return (false, $"Lỗi liên kết phiếu bảo trì: {ex.Message}");
            }
        }
    }
}
