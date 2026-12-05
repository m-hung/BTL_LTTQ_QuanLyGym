using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using QuanLyGym.BLL.DTOs.PT;
using QuanLyGym.BLL.Helpers;
using QuanLyGym.BLL.Models;
using QuanLyGym.DAL.Entities;

namespace QuanLyGym.BLL.Services.PT
{
    /// <summary>
    /// Đọc/ghi trực tiếp chỉ số InBody và lịch sử thể chất vào bảng Progresses
    /// để đồng bộ tức thì giữa phân hệ PT và phân hệ Member.
    /// </summary>
    public class PTProgressService
    {
        private readonly PTDataStore _store = PTDataStore.Instance;
        private readonly PTMemberService _memberService = new PTMemberService();

        private static readonly Regex PrTagRegex = new Regex(
            @"\[PR:\s*Bench=(?<bench>[^|\]]+?)\s*\|\s*Squat=(?<squat>[^|\]]+?)\s*\|\s*Deadlift=(?<deadlift>[^\]]+?)\s*\]",
            RegexOptions.Compiled | RegexOptions.IgnoreCase);

        public List<PTMemberPhysicalDto> GetMemberPhysicalList(int ptId = 1)
        {
            return _store.ExecuteLocked(() =>
            {
                if (!_store.IsDatabaseAvailable())
                    return new List<PTMemberPhysicalDto>();

                try
                {
                    using var db = _store.CreateDbContext();

                    // Lấy danh sách hội viên thuộc PT từ Schedules
                    var membersBySchedule = _memberService.GetMembersByPT(ptId);
                    var memberMap = membersBySchedule.ToDictionary(m => m.MemberID);

                    // Bổ sung các hội viên từng được PT này đo InBody (nếu chưa có trong Schedules)
                    var extraMemberIds = db.Progresses
                        .AsNoTracking()
                        .Where(p => p.PTID == ptId)
                        .Select(p => p.MemberID)
                        .Distinct()
                        .ToList()
                        .Where(id => !memberMap.ContainsKey(id))
                        .ToList();

                    if (extraMemberIds.Count > 0)
                    {
                        var extraMembers = db.Members
                            .AsNoTracking()
                            .Where(m => extraMemberIds.Contains(m.MemberID))
                            .ToList();

                        var extraMemberships = db.Memberships
                            .AsNoTracking()
                            .Include(m => m.Package)
                            .Where(m => extraMemberIds.Contains(m.MemberID))
                            .ToList()
                            .GroupBy(m => m.MemberID)
                            .ToDictionary(g => g.Key, g => g.OrderByDescending(x => x.EndDate).FirstOrDefault());

                        int colorIdx = memberMap.Count;
                        foreach (var m in extraMembers)
                        {
                            extraMemberships.TryGetValue(m.MemberID, out var ms);
                            memberMap[m.MemberID] = new PTMemberSummaryDto
                            {
                                MemberID = m.MemberID,
                                MemberCode = $"HV{m.MemberID:D3}",
                                FullName = m.FullName,
                                Initials = PTDisplayHelper.Initials(m.FullName),
                                Phone = m.Phone ?? string.Empty,
                                Email = m.Email ?? string.Empty,
                                PackageName = ms?.Package?.PackageName ?? "Chưa đăng ký gói PT",
                                ColorIndex = colorIdx++ % 6
                            };
                        }
                    }

                    var allMemberIds = memberMap.Keys.ToList();
                    if (allMemberIds.Count == 0)
                        return new List<PTMemberPhysicalDto>();

                    var allProgresses = db.Progresses
                        .AsNoTracking()
                        .Where(p => allMemberIds.Contains(p.MemberID))
                        .OrderBy(p => p.RecordDate)
                        .ThenBy(p => p.ProgressID)
                        .ToList()
                        .GroupBy(p => p.MemberID)
                        .ToDictionary(g => g.Key, g => g.ToList());

                    var result = new List<PTMemberPhysicalDto>();
                    foreach (var m in memberMap.Values)
                    {
                        allProgresses.TryGetValue(m.MemberID, out var hist);
                        result.Add(BuildPhysicalDto(m, hist ?? new List<Progress>()));
                    }

                    return result
                        .OrderByDescending(x => x.LastRecordedDate ?? DateTime.MinValue)
                        .ThenBy(x => x.FullName)
                        .ToList();
                }
                catch
                {
                    return new List<PTMemberPhysicalDto>();
                }
            });
        }

        public PTMemberPhysicalDto? GetMemberPhysicalById(int memberId, int ptId = 1)
        {
            return GetMemberPhysicalList(ptId).FirstOrDefault(x => x.MemberID == memberId);
        }

        public ServiceResult<PTMemberPhysicalDto> SaveNewMeasurement(SaveProgressInputDto input)
        {
            if (input.MemberID <= 0)
                return ServiceResult<PTMemberPhysicalDto>.Fail("Chưa chọn hội viên cần cập nhật chỉ số.");
            if (input.Weight <= 0 || input.Weight > 300)
                return ServiceResult<PTMemberPhysicalDto>.Fail("Cân nặng phải nằm trong khoảng 1 – 300 kg.");
            if (input.Height <= 0 || input.Height > 250)
                return ServiceResult<PTMemberPhysicalDto>.Fail("Chiều cao phải nằm trong khoảng 1 – 250 cm.");
            if (input.BodyFat < 0 || input.BodyFat > 70)
                return ServiceResult<PTMemberPhysicalDto>.Fail("Tỷ lệ mỡ (Body Fat) phải từ 0% đến 70%.");
            if (input.MuscleMass < 0 || input.MuscleMass > 150)
                return ServiceResult<PTMemberPhysicalDto>.Fail("Khối lượng cơ phải từ 0 đến 150 kg.");
            if (input.Waist < 0 || input.Waist > 250)
                return ServiceResult<PTMemberPhysicalDto>.Fail("Vòng eo phải từ 0 đến 250 cm.");

            return _store.ExecuteLocked(() =>
            {
                if (!_store.IsDatabaseAvailable())
                    return ServiceResult<PTMemberPhysicalDto>.Fail("Không thể kết nối cơ sở dữ liệu SQL Server.");

                try
                {
                    using var db = _store.CreateDbContext();

                    var latest = db.Progresses
                        .AsNoTracking()
                        .Where(p => p.MemberID == input.MemberID)
                        .OrderByDescending(p => p.RecordDate)
                        .ThenByDescending(p => p.ProgressID)
                        .FirstOrDefault();

                    decimal heightM = input.Height / 100m;
                    decimal bmi = heightM > 0 ? Math.Round(input.Weight / (heightM * heightM), 1) : 0m;

                    // Giữ lại các vòng đo cũ nếu lần đo mới không nhập
                    decimal chest = input.Chest > 0 ? input.Chest : (latest?.Chest ?? 0m);
                    decimal hip = input.Hip > 0 ? input.Hip : (latest?.Hip ?? 0m);
                    decimal arm = input.Arm > 0 ? input.Arm : (latest?.Arm ?? 0m);
                    decimal thigh = input.Thigh > 0 ? input.Thigh : (latest?.Thigh ?? 0m);

                    // Giữ lại PR cũ nếu không truyền mới
                    var (oldBench, oldSquat, oldDeadlift) = ExtractPR(latest?.Note);
                    string bench = !string.IsNullOrWhiteSpace(input.BenchPressPR) ? input.BenchPressPR.Trim() : oldBench;
                    string squat = !string.IsNullOrWhiteSpace(input.SquatPR) ? input.SquatPR.Trim() : oldSquat;
                    string deadlift = !string.IsNullOrWhiteSpace(input.DeadliftPR) ? input.DeadliftPR.Trim() : oldDeadlift;

                    string mergedNote = MergePrIntoNote(input.Note, bench, squat, deadlift);

                    var entity = new Progress
                    {
                        MemberID = input.MemberID,
                        PTID = input.PTID > 0 ? input.PTID : 1,
                        RecordDate = DateTime.Now,
                        Weight = Math.Round(input.Weight, 2),
                        Height = Math.Round(input.Height, 2),
                        BodyFat = Math.Round(input.BodyFat, 2),
                        MuscleMass = Math.Round(input.MuscleMass, 2),
                        BMI = bmi,
                        Chest = Math.Round(chest, 2),
                        Waist = Math.Round(input.Waist, 2),
                        Hip = Math.Round(hip, 2),
                        Arm = Math.Round(arm, 2),
                        Thigh = Math.Round(thigh, 2),
                        Note = mergedNote.Length > 500 ? mergedNote.Substring(0, 500) : mergedNote
                    };

                    db.Progresses.Add(entity);
                    db.SaveChanges();

                    _store.NotifyChanged();

                    var updated = GetMemberPhysicalById(input.MemberID, entity.PTID);
                    return ServiceResult<PTMemberPhysicalDto>.Ok(
                        updated!,
                        "Đã lưu kết quả đo InBody mới vào hệ thống và đồng bộ sang hồ sơ hội viên.");
                }
                catch (Exception ex)
                {
                    return ServiceResult<PTMemberPhysicalDto>.Fail($"Lỗi khi lưu chỉ số InBody: {ex.Message}");
                }
            });
        }

        public ServiceResult<PTMemberPhysicalDto> UpdatePersonalRecords(
            int memberId, int ptId, string benchPR, string squatPR, string deadliftPR)
        {
            if (memberId <= 0)
                return ServiceResult<PTMemberPhysicalDto>.Fail("Chưa chọn hội viên cần cập nhật PR.");

            string b = string.IsNullOrWhiteSpace(benchPR) ? "--" : benchPR.Trim();
            string s = string.IsNullOrWhiteSpace(squatPR) ? "--" : squatPR.Trim();
            string d = string.IsNullOrWhiteSpace(deadliftPR) ? "--" : deadliftPR.Trim();

            return _store.ExecuteLocked(() =>
            {
                if (!_store.IsDatabaseAvailable())
                    return ServiceResult<PTMemberPhysicalDto>.Fail("Không thể kết nối cơ sở dữ liệu SQL Server.");

                try
                {
                    using var db = _store.CreateDbContext();

                    var latest = db.Progresses
                        .Where(p => p.MemberID == memberId)
                        .OrderByDescending(p => p.RecordDate)
                        .ThenByDescending(p => p.ProgressID)
                        .FirstOrDefault();

                    if (latest != null)
                    {
                        string cleanNote = StripPrTag(latest.Note);
                        string merged = MergePrIntoNote(cleanNote, b, s, d);
                        latest.Note = merged.Length > 500 ? merged.Substring(0, 500) : merged;
                    }
                    else
                    {
                        return ServiceResult<PTMemberPhysicalDto>.Fail(
                            "Hội viên chưa có lần đo InBody nào. Vui lòng nhập và lưu chỉ số đo cơ bản (cân nặng, chiều cao...) trước khi cập nhật PR.");
                    }

                    db.SaveChanges();
                    _store.NotifyChanged();

                    var updated = GetMemberPhysicalById(memberId, ptId);
                    return ServiceResult<PTMemberPhysicalDto>.Ok(
                        updated!,
                        "Đã lưu kỷ lục mức tạ (PR - 1RM) vào cơ sở dữ liệu.");
                }
                catch (Exception ex)
                {
                    return ServiceResult<PTMemberPhysicalDto>.Fail($"Lỗi khi lưu PR: {ex.Message}");
                }
            });
        }

        private static PTMemberPhysicalDto BuildPhysicalDto(PTMemberSummaryDto member, List<Progress> history)
        {
            var latest = history.LastOrDefault();

            string bench = "--";
            string squat = "--";
            string deadlift = "--";

            // Tìm bản ghi gần nhất có lưu tag PR
            for (int i = history.Count - 1; i >= 0; i--)
            {
                var (b, s, d) = ExtractPR(history[i].Note);
                if (b != "--" || s != "--" || d != "--")
                {
                    bench = b;
                    squat = s;
                    deadlift = d;
                    break;
                }
            }

            decimal bmi = latest?.BMI ?? 0m;
            if (latest != null && bmi <= 0 && latest.Height > 0 && latest.Weight > 0)
            {
                decimal hM = latest.Height / 100m;
                bmi = Math.Round(latest.Weight / (hM * hM), 1);
            }

            return new PTMemberPhysicalDto
            {
                MemberID = member.MemberID,
                MemberCode = member.MemberCode,
                FullName = member.FullName,
                Initials = member.Initials,
                Phone = member.Phone,
                PackageName = member.PackageName,
                ColorIndex = member.ColorIndex,
                HasProgress = latest != null && (latest.Weight > 0 || latest.Height > 0 || latest.BodyFat > 0 || latest.MuscleMass > 0),
                CurrentWeight = latest?.Weight ?? 0m,
                Height = latest?.Height ?? 0m,
                BodyFat = latest?.BodyFat ?? 0m,
                MuscleMass = latest?.MuscleMass ?? 0m,
                Waist = latest?.Waist ?? 0m,
                Chest = latest?.Chest ?? 0m,
                Hip = latest?.Hip ?? 0m,
                Arm = latest?.Arm ?? 0m,
                Thigh = latest?.Thigh ?? 0m,
                BMI = bmi,
                BmiStatus = latest != null && bmi > 0 ? GetBmiStatus(bmi) : "Chưa có dữ liệu",
                LastRecordedDate = latest?.RecordDate,
                BenchPressPR = bench,
                SquatPR = squat,
                DeadliftPR = deadlift,
                Note = StripPrTag(latest?.Note),
                History = history.Select(p => new ProgressPointDto
                {
                    ProgressID = p.ProgressID,
                    RecordDate = p.RecordDate,
                    Height = p.Height,
                    Weight = p.Weight,
                    BodyFat = p.BodyFat,
                    MuscleMass = p.MuscleMass,
                    BMI = p.BMI,
                    Chest = p.Chest,
                    Waist = p.Waist,
                    Hip = p.Hip,
                    Arm = p.Arm,
                    Thigh = p.Thigh,
                    Note = p.Note
                }).ToList()
            };
        }

        private static string GetBmiStatus(decimal bmi)
        {
            if (bmi < 18.5m) return "Thiếu cân";
            if (bmi < 25.0m) return "Chuẩn";
            if (bmi < 30.0m) return "Thừa cân";
            return "Béo phì";
        }

        private static (string Bench, string Squat, string Deadlift) ExtractPR(string? note)
        {
            if (string.IsNullOrWhiteSpace(note))
                return ("--", "--", "--");

            var m = PrTagRegex.Match(note);
            if (!m.Success)
                return ("--", "--", "--");

            return (
                m.Groups["bench"].Value.Trim(),
                m.Groups["squat"].Value.Trim(),
                m.Groups["deadlift"].Value.Trim());
        }

        private static string StripPrTag(string? note)
        {
            if (string.IsNullOrWhiteSpace(note))
                return string.Empty;
            return PrTagRegex.Replace(note, string.Empty).Trim();
        }

        private static string MergePrIntoNote(string? note, string bench, string squat, string deadlift)
        {
            string clean = StripPrTag(note);
            bool hasAnyPr = bench != "--" || squat != "--" || deadlift != "--";
            if (!hasAnyPr)
                return clean;

            string tag = $"[PR: Bench={bench} | Squat={squat} | Deadlift={deadlift}]";
            return string.IsNullOrWhiteSpace(clean) ? tag : $"{clean} {tag}";
        }
    }
}
