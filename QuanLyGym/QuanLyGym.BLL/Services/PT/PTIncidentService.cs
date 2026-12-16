using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.EntityFrameworkCore;
using QuanLyGym.BLL.DTOs.PT;
using QuanLyGym.BLL.Models;
using QuanLyGym.DAL.Entities;

namespace QuanLyGym.BLL.Services.PT
{
    /// <summary>
    /// Nghiệp vụ Báo hỏng thiết bị & Phản ánh dịch vụ cho phân hệ PT.
    /// Dùng chung bảng Incidents trong SQL Server với phân hệ Member, không phụ thuộc MemberService.
    /// </summary>
    public class PTIncidentService
    {
        public const int MaxDescriptionLength = 500;
        public const int MaxServiceTopicLength = 100;
        public const string CategoryEquipment = "Equipment";
        public const string CategoryService = "Service";
        public const string StatusNew = "New";
        public const string StatusAcknowledged = "Acknowledged";

        public static readonly string[] EquipmentTags =
        {
            "Phát tiếng ồn",
            "Kẹt / Rít cơ khí",
            "Hỏng màn hình / Điện",
            "Đứt cáp / Rách đệm",
            "Lỏng ốc / Rung lắc",
            "Khác"
        };

        public static readonly string[] ServiceTopics =
        {
            "Vệ sinh & Không gian",
            "Locker & Phòng xông hơi",
            "Lễ tân & CSKH",
            "Huấn luyện viên (PT)",
            "Âm thanh / Điều hòa",
            "Góp ý khác"
        };

        private readonly PTDataStore _store = PTDataStore.Instance;

        public static int GetIssueTagPrefixLength(string? issueTag)
        {
            string cleanTag = (issueTag ?? string.Empty).Trim();
            return string.IsNullOrEmpty(cleanTag) ? 0 : cleanTag.Length + 3; // "[{tag}] "
        }

        public static string BuildEquipmentDescription(string? issueTag, string description)
        {
            string cleanDesc = (description ?? string.Empty).Trim();
            string cleanTag = (issueTag ?? string.Empty).Trim();
            if (string.IsNullOrEmpty(cleanTag))
                return cleanDesc;
            return $"[{cleanTag}] {cleanDesc}";
        }

        public (int AccountID, int BranchID) GetPTAccountAndBranch(int ptId, int fallbackAccountId = 0)
        {
            if (_store.IsDatabaseAvailable())
            {
                try
                {
                    using var db = _store.CreateDbContext();
                    var pt = db.PTs
                        .AsNoTracking()
                        .Where(p => p.PTID == ptId)
                        .Select(p => new { p.AccountID, p.BranchID })
                        .FirstOrDefault();

                    if (pt != null)
                    {
                        int accId = pt.AccountID > 0 ? pt.AccountID : fallbackAccountId;
                        int brId = pt.BranchID.HasValue && pt.BranchID.Value > 0 ? pt.BranchID.Value : 1;
                        return (accId, brId);
                    }
                }
                catch { }
            }

            return (fallbackAccountId > 0 ? fallbackAccountId : _store.InMemoryProfile.AccountID, 1);
        }

        public List<PTBranchOptionDto> GetBranches()
        {
            if (!_store.IsDatabaseAvailable())
                return new List<PTBranchOptionDto>();

            try
            {
                using var db = _store.CreateDbContext();
                return db.Branches
                    .AsNoTracking()
                    .Where(b => b.Status)
                    .OrderBy(b => b.BranchID)
                    .Select(b => new PTBranchOptionDto
                    {
                        BranchID = b.BranchID,
                        BranchName = b.BranchName
                    })
                    .ToList();
            }
            catch
            {
                return new List<PTBranchOptionDto>();
            }
        }

        public List<PTRoomOptionDto> GetRoomsByBranch(int? branchId)
        {
            if (!_store.IsDatabaseAvailable())
                return new List<PTRoomOptionDto>();

            try
            {
                using var db = _store.CreateDbContext();
                var query = db.Rooms
                    .AsNoTracking()
                    .Where(r => r.Status);

                if (branchId.HasValue && branchId.Value > 0)
                {
                    query = query.Where(r => r.BranchID == branchId.Value);
                }

                return query
                    .OrderBy(r => r.BranchID)
                    .ThenBy(r => r.RoomName)
                    .Select(r => new PTRoomOptionDto
                    {
                        RoomID = r.RoomID,
                        BranchID = r.BranchID,
                        RoomName = r.RoomName
                    })
                    .ToList();
            }
            catch
            {
                return new List<PTRoomOptionDto>();
            }
        }

        public List<PTEquipmentOptionDto> GetEquipments(int? branchId, int? roomId)
        {
            if (!_store.IsDatabaseAvailable())
                return new List<PTEquipmentOptionDto>();

            try
            {
                using var db = _store.CreateDbContext();
                var query = db.Equipments
                    .AsNoTracking()
                    .Include(e => e.Room!)
                    .AsQueryable();

                if (roomId.HasValue && roomId.Value > 0)
                {
                    query = query.Where(e => e.RoomID == roomId.Value);
                }
                else if (branchId.HasValue && branchId.Value > 0)
                {
                    query = query.Where(e => e.Room != null && e.Room.BranchID == branchId.Value);
                }

                return query
                    .OrderBy(e => e.EquipmentCode)
                    .ThenBy(e => e.EquipmentName)
                    .Select(e => new PTEquipmentOptionDto
                    {
                        EquipmentID = e.EquipmentID,
                        RoomID = e.RoomID,
                        BranchID = e.Room != null ? e.Room.BranchID : null,
                        EquipmentName = e.EquipmentName,
                        EquipmentCode = e.EquipmentCode,
                        RoomName = e.Room != null ? e.Room.RoomName : string.Empty
                    })
                    .ToList();
            }
            catch
            {
                return new List<PTEquipmentOptionDto>();
            }
        }

        public List<PTIncidentItemDto> GetMyIncidents(int accountId, string categoryFilter = "All")
        {
            if (accountId <= 0 || !_store.IsDatabaseAvailable())
                return new List<PTIncidentItemDto>();

            try
            {
                using var db = _store.CreateDbContext();
                var query = db.Incidents
                    .AsNoTracking()
                    .Include(i => i.Equipment!)
                        .ThenInclude(e => e.Room!)
                            .ThenInclude(r => r.Branch)
                    .Include(i => i.Branch)
                    .Where(i => i.ReportedBy == accountId);

                if (!string.IsNullOrWhiteSpace(categoryFilter) &&
                    !string.Equals(categoryFilter, "All", StringComparison.OrdinalIgnoreCase))
                {
                    string normalizedCategory = string.Equals(categoryFilter, CategoryService, StringComparison.OrdinalIgnoreCase)
                        ? CategoryService
                        : CategoryEquipment;
                    query = query.Where(i => i.Category == normalizedCategory);
                }

                return query
                    .OrderByDescending(i => i.ReportDate)
                    .ThenByDescending(i => i.IncidentID)
                    .Select(i => MapToDto(i))
                    .ToList();
            }
            catch
            {
                return new List<PTIncidentItemDto>();
            }
        }

        public ServiceResult<PTIncidentItemDto> SubmitEquipmentIncident(
            int accountId,
            int branchId,
            int equipmentId,
            string? issueTag,
            string description)
        {
            var errors = new Dictionary<string, string>();

            if (accountId <= 0)
            {
                errors["AccountID"] = "Không xác định được tài khoản PT đang đăng nhập.";
            }

            if (equipmentId <= 0)
            {
                errors["EquipmentID"] = "Vui lòng chọn thiết bị gặp sự cố.";
            }

            string cleanDesc = (description ?? string.Empty).Trim();
            string finalDesc = BuildEquipmentDescription(issueTag, cleanDesc);

            if (string.IsNullOrWhiteSpace(cleanDesc))
            {
                errors["Description"] = "Vui lòng nhập mô tả tình trạng hỏng hóc của thiết bị.";
            }
            else if (finalDesc.Length > MaxDescriptionLength)
            {
                errors["Description"] =
                    $"Nội dung mô tả (bao gồm tag lỗi) đang dài {finalDesc.Length}/{MaxDescriptionLength} ký tự. Vui lòng rút gọn tối đa {MaxDescriptionLength} ký tự.";
            }

            if (errors.Count > 0)
            {
                return ServiceResult<PTIncidentItemDto>.Fail(errors.Values.First(), errors);
            }

            if (!_store.IsDatabaseAvailable())
            {
                return ServiceResult<PTIncidentItemDto>.Fail("Không thể kết nối cơ sở dữ liệu để gửi báo hỏng thiết bị.");
            }

            try
            {
                using var db = _store.CreateDbContext();

                bool accountExists = db.Accounts.AsNoTracking().Any(a => a.AccountID == accountId);
                if (!accountExists)
                {
                    errors["AccountID"] = "Tài khoản báo cáo không tồn tại trong hệ thống.";
                    return ServiceResult<PTIncidentItemDto>.Fail(errors["AccountID"], errors);
                }

                var eq = db.Equipments
                    .Include(e => e.Room!)
                        .ThenInclude(r => r.Branch)
                    .AsNoTracking()
                    .FirstOrDefault(e => e.EquipmentID == equipmentId);

                if (eq == null)
                {
                    errors["EquipmentID"] = "Thiết bị đã chọn không tồn tại trong hệ thống.";
                    return ServiceResult<PTIncidentItemDto>.Fail(errors["EquipmentID"], errors);
                }

                int? resolvedBranchId = null;
                string resolvedBranchName = string.Empty;

                if (branchId > 0)
                {
                    var selectedBranch = db.Branches.AsNoTracking().FirstOrDefault(b => b.BranchID == branchId);
                    if (selectedBranch != null)
                    {
                        resolvedBranchId = selectedBranch.BranchID;
                        resolvedBranchName = selectedBranch.BranchName;
                    }
                }

                if (!resolvedBranchId.HasValue && eq.Room?.BranchID is int roomBranchId && roomBranchId > 0)
                {
                    resolvedBranchId = roomBranchId;
                    resolvedBranchName = eq.Room.Branch?.BranchName ?? string.Empty;
                }

                var entity = new Incident
                {
                    EquipmentID = eq.EquipmentID,
                    Category = CategoryEquipment,
                    ServiceTopic = null,
                    BranchID = resolvedBranchId,
                    Rating = null,
                    ReportedBy = accountId,
                    ReportDate = DateTime.Now,
                    Description = finalDesc,
                    Status = StatusNew,
                    ResolvedDate = null,
                    Note = string.Empty
                };

                db.Incidents.Add(entity);
                db.SaveChanges();

                NotificationService.Instance.NotifyAdmins(
                    $"HLV báo hỏng thiết bị: {eq.EquipmentName}",
                    $"HLV vừa báo hỏng thiết bị {eq.EquipmentName} ({eq.EquipmentCode}). Nội dung: {cleanDesc}",
                    "Maintenance",
                    branchId);

                _store.NotifyChanged();

                string eqCode = string.IsNullOrWhiteSpace(eq.EquipmentCode) ? $"EQ-{eq.EquipmentID:D2}" : eq.EquipmentCode;
                var dto = new PTIncidentItemDto
                {
                    IncidentID = entity.IncidentID,
                    EquipmentID = eq.EquipmentID,
                    EquipmentName = eq.EquipmentName,
                    EquipmentCode = eq.EquipmentCode,
                    RoomName = eq.Room?.RoomName ?? string.Empty,
                    Category = entity.Category,
                    ServiceTopic = entity.ServiceTopic,
                    BranchID = entity.BranchID,
                    BranchName = resolvedBranchName,
                    Rating = entity.Rating,
                    ReportedBy = entity.ReportedBy,
                    ReportDate = entity.ReportDate,
                    Description = entity.Description,
                    Status = entity.Status,
                    ResolvedDate = entity.ResolvedDate,
                    Note = entity.Note
                };

                return ServiceResult<PTIncidentItemDto>.Ok(
                    dto,
                    $"Đã gửi báo hỏng cho thiết bị \"{eq.EquipmentName} ({eqCode})\" thành công!\nBan quản lý chi nhánh sẽ tiếp nhận và kiểm tra sớm nhất.");
            }
            catch (Exception ex)
            {
                return ServiceResult<PTIncidentItemDto>.Fail("Không thể gửi báo hỏng thiết bị: " + ex.Message);
            }
        }

        public ServiceResult<PTIncidentItemDto> SubmitServiceFeedback(
            int accountId,
            int branchId,
            string serviceTopic,
            int? rating,
            string description)
        {
            var errors = new Dictionary<string, string>();

            if (accountId <= 0)
            {
                errors["AccountID"] = "Không xác định được tài khoản PT đang đăng nhập.";
            }

            string cleanDesc = (description ?? string.Empty).Trim();
            if (string.IsNullOrWhiteSpace(cleanDesc))
            {
                errors["Description"] = "Vui lòng nhập nội dung phản ánh dịch vụ.";
            }
            else if (cleanDesc.Length > MaxDescriptionLength)
            {
                errors["Description"] =
                    $"Nội dung phản ánh đang dài {cleanDesc.Length}/{MaxDescriptionLength} ký tự. Vui lòng rút gọn tối đa {MaxDescriptionLength} ký tự.";
            }

            string cleanTopic = string.IsNullOrWhiteSpace(serviceTopic) ? "Góp ý khác" : serviceTopic.Trim();
            if (cleanTopic.Length > MaxServiceTopicLength)
            {
                errors["ServiceTopic"] = $"Chủ đề dịch vụ tối đa {MaxServiceTopicLength} ký tự.";
            }

            if (rating.HasValue && (rating.Value < 1 || rating.Value > 5))
            {
                errors["Rating"] = "Số sao đánh giá phải nằm trong khoảng từ 1 đến 5.";
            }

            if (errors.Count > 0)
            {
                return ServiceResult<PTIncidentItemDto>.Fail(errors.Values.First(), errors);
            }

            if (!_store.IsDatabaseAvailable())
            {
                return ServiceResult<PTIncidentItemDto>.Fail("Không thể kết nối cơ sở dữ liệu để gửi phản ánh dịch vụ.");
            }

            try
            {
                using var db = _store.CreateDbContext();

                bool accountExists = db.Accounts.AsNoTracking().Any(a => a.AccountID == accountId);
                if (!accountExists)
                {
                    errors["AccountID"] = "Tài khoản báo cáo không tồn tại trong hệ thống.";
                    return ServiceResult<PTIncidentItemDto>.Fail(errors["AccountID"], errors);
                }

                var branch = branchId > 0
                    ? db.Branches.AsNoTracking().FirstOrDefault(b => b.BranchID == branchId)
                    : null;
                branch ??= db.Branches.AsNoTracking().Where(b => b.Status).OrderBy(b => b.BranchID).FirstOrDefault();

                var entity = new Incident
                {
                    EquipmentID = null,
                    Category = CategoryService,
                    ServiceTopic = cleanTopic,
                    BranchID = branch?.BranchID,
                    Rating = rating,
                    ReportedBy = accountId,
                    ReportDate = DateTime.Now,
                    Description = cleanDesc,
                    Status = StatusNew,
                    ResolvedDate = null,
                    Note = string.Empty
                };

                db.Incidents.Add(entity);
                db.SaveChanges();

                NotificationService.Instance.NotifyAdmins(
                    $"HLV phản ánh dịch vụ: {cleanTopic}",
                    $"HLV vừa gửi phản ánh về \"{cleanTopic}\". Nội dung: {cleanDesc}",
                    "System",
                    branchId);

                _store.NotifyChanged();

                var dto = new PTIncidentItemDto
                {
                    IncidentID = entity.IncidentID,
                    EquipmentID = null,
                    Category = entity.Category,
                    ServiceTopic = entity.ServiceTopic,
                    BranchID = entity.BranchID,
                    BranchName = branch?.BranchName ?? string.Empty,
                    Rating = entity.Rating,
                    ReportedBy = entity.ReportedBy,
                    ReportDate = entity.ReportDate,
                    Description = entity.Description,
                    Status = entity.Status,
                    ResolvedDate = entity.ResolvedDate,
                    Note = entity.Note
                };

                return ServiceResult<PTIncidentItemDto>.Ok(
                    dto,
                    $"Đã gửi phản ánh dịch vụ chủ đề \"{cleanTopic}\" tới {branch?.BranchName ?? "chi nhánh"} thành công!\nCảm ơn đóng góp của bạn giúp Titan Gym phục vụ tốt hơn.");
            }
            catch (Exception ex)
            {
                return ServiceResult<PTIncidentItemDto>.Fail("Không thể gửi phản ánh dịch vụ: " + ex.Message);
            }
        }

        private static PTIncidentItemDto MapToDto(Incident i)
        {
            return new PTIncidentItemDto
            {
                IncidentID = i.IncidentID,
                EquipmentID = i.EquipmentID,
                EquipmentName = i.Equipment?.EquipmentName ?? string.Empty,
                EquipmentCode = i.Equipment?.EquipmentCode ?? string.Empty,
                RoomName = i.Equipment?.Room?.RoomName ?? string.Empty,
                Category = i.Category,
                ServiceTopic = i.ServiceTopic,
                BranchID = i.BranchID ?? i.Equipment?.Room?.BranchID,
                BranchName = i.Branch?.BranchName ?? i.Equipment?.Room?.Branch?.BranchName ?? string.Empty,
                Rating = i.Rating,
                ReportedBy = i.ReportedBy,
                ReportDate = i.ReportDate,
                Description = i.Description,
                Status = i.Status,
                ResolvedDate = i.ResolvedDate,
                Note = i.Note
            };
        }
    }
}
