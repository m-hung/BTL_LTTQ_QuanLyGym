using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using QuanLyGym.BLL.Helpers;
using QuanLyGym.BLL.Services.PT;
using QuanLyGym.DAL;

namespace QuanLyGym.BLL.Services;

public sealed partial class GeminiChatSession
{
    // Keep the same calendar-month boundary as StaffPeriod for unqualified monthly reports.
    internal static DateTime ReportEnd(string question, DateTime from, DateTime exclusiveEnd, DateTime today)
    {
        var month = new DateTime(today.Year, today.Month, 1);
        if (from != month || exclusiveEnd != today.AddDays(1)) return exclusiveEnd;
        var text = System.Text.RegularExpressions.Regex.Replace(
            NormalizeStaffText(question), @"\b(quan|co so|chi nhanh|cn)\s*\d+\b", "");
        return text.Contains("thang nay") &&
            !System.Text.RegularExpressions.Regex.IsMatch(text, @"\b(den|toi|tinh|ngay|hien tai|hom nay|tu dau|nay la|\d+)\b")
            ? month.AddMonths(1) : exclusiveEnd;
    }

    // Apply calendar semantics before deduplication so SQL, tool responses and memory use one period.
    internal static JsonElement CalendarArguments(string question, JsonElement args, DateTime today, string? toolName = null)
    {
        if (!args.TryGetProperty("from_date", out var start)) return args;
        var from = start.GetDateTime();
        var to = args.GetProperty("to_date").GetDateTime();
        var text = NormalizeStaffText(question);
        if (System.Text.RegularExpressions.Regex.IsMatch(text,
            @"\b(hom nay|ngay mai|tu nay|con lai|cuoi tuan|dau tuan|thu (hai|ba|tu|nam|sau|bay|[2-7])|chu nhat|cn|t[2-7]|\d{1,2}[/-]\d{1,2})\b"))
            return args;

        var monday = today.AddDays(-(((int)today.DayOfWeek + 6) % 7));
        var sunday = monday.AddDays(6);
        if (text.Contains("tuan nay") && (from == today || from == monday) && (to == today || to == sunday))
        {
            from = monday;
            to = sunday;
        }
        else if (text.Contains("thang nay") && !text.Contains("tuan nay"))
        {
            to = ReportEnd(question,from,to.AddDays(1),today).AddDays(-1);
        }
        else if (question != "Demo" && from == today && to == today &&
            toolName is "get_branch_revenue" or "get_popular_packages" or "get_pt_load" or "get_pt_cancellations" or "get_checkin_peaks" &&
            !System.Text.RegularExpressions.Regex.IsMatch(text, @"\b(hom qua|tuan|thang|nam|quy|ky|ngay|20\d{2})\b"))
        {
            var monthStart = new DateTime(today.Year, today.Month, 1);
            from = monthStart;
            to = monthStart.AddMonths(1).AddDays(-1);
        }
        if (from == start.GetDateTime() && to == args.GetProperty("to_date").GetDateTime()) return args;
        var normalized = args.EnumerateObject().ToDictionary(p=>p.Name,p=>p.Value);
        normalized["from_date"] = JsonSerializer.SerializeToElement(DateOnly.FromDateTime(from));
        normalized["to_date"] = JsonSerializer.SerializeToElement(DateOnly.FromDateTime(to));
        return JsonSerializer.SerializeToElement(normalized);
    }

    internal static bool RequestsComparison(string question) =>
        System.Text.RegularExpressions.Regex.IsMatch(NormalizeStaffText(question),
            @"\b(so (sanh|voi)|chenh( lech)?|tang|giam|bien dong|thay doi|hon kem|compare|difference|vs)\b");

    private int? lastStudent;
    private int? lastAdminMember;
    private readonly ChatOrchestrator chat = new();
    public Action<string>? ProgressChanged { get; set; }

    internal Func<AppDbContext> OpenChatDb { get; init; } = () => new AppDbContext();

    internal async Task<Facts> ExecuteAsync(Tool tool, JsonElement args, string question, CancellationToken token)
    {
        using var db = OpenChatDb();
        if (tool.Role != role || !Tool.For(role).Contains(tool) || !tool.Accepts(args) || !await AuthorizedAsync(db, token))
            throw new UnauthorizedAccessException();
        string? Str(string key) => args.TryGetProperty(key,out var v) ? v.GetString()?.Trim() : null;
        int Int(string key,int fallback) => args.TryGetProperty(key,out var v) ? v.GetInt32() : fallback;
        bool Flag(string key) => args.TryGetProperty(key,out var v) && v.GetBoolean();
        DateTime Date(string key) => args.TryGetProperty(key,out var v) ? v.GetDateTime() : DateTime.Today;
        var from = Date("from_date");
        var to = Date("to_date").AddDays(1);
        string period = FormatPeriod(from,to);
        string? branch = Str("branch"), query = Str("query"), part = Str("part_of_day");
        int limit = Int("limit",10);
        var day = Str("date")==null ? (DateTime?)null : Date("date");

        Facts Rows<T>(List<T> rows,Func<T,string> format,bool share=false,string title="",string emptyMessage="Chưa ghi nhận dữ liệu phù hợp với điều kiện tra cứu.")
        {
            if (rows.Count==0) return new(title + emptyMessage,null,"EMPTY");
            return new(title + string.Join("\n",rows.Select(format)),share ? rows : null);
        }

        static bool MatchesBranchFilter(string? dbBranch, string? branchFilter)
        {
            if (string.IsNullOrWhiteSpace(branchFilter)) return true;
            string normFilter = NormalizeStaffText(branchFilter);
            if (System.Text.RegularExpressions.Regex.IsMatch(
                normFilter, @"^(toan he thong|he thong|tat ca(\s+chi nhanh|\s+co so)?|all|chung)$"))
                return true;
            if (string.IsNullOrWhiteSpace(dbBranch)) return false;
            string normDb = NormalizeStaffText(dbBranch);
            string shortFilter = System.Text.RegularExpressions.Regex.Replace(
                normFilter, @"^(quanlygym|titangym|gymfit|chi nhanh|co so|cn)\s+", "").Trim();
            string shortDb = System.Text.RegularExpressions.Regex.Replace(
                normDb, @"^(quanlygym|titangym|gymfit|chi nhanh|co so|cn)\s+", "").Trim();
            return normDb.Contains(normFilter, StringComparison.Ordinal) ||
                (shortFilter.Length > 0 && (normDb.Contains(shortFilter, StringComparison.Ordinal) || shortDb.Contains(shortFilter, StringComparison.Ordinal)));
        }

        static bool MatchesSearchTokens(string rawTarget, string? rawQuery, HashSet<string> stopWords, bool dropLeadingMay = false)
        {
            if (string.IsNullOrWhiteSpace(rawQuery)) return true;
            string repairedTarget = rawTarget
                .Replace("MA\uFFFDy", "Máy", StringComparison.OrdinalIgnoreCase)
                .Replace("KA\uFFFDo", "Kéo", StringComparison.OrdinalIgnoreCase)
                .Replace("ĐA\uFFFDi", "Đùi", StringComparison.OrdinalIgnoreCase)
                .Replace("GA\uFFFDnh", "Gánh", StringComparison.OrdinalIgnoreCase);
            string normTarget = NormalizeStaffText(repairedTarget).Replace("\uFFFD", "");
            if (normTarget.Contains("giam mo", StringComparison.Ordinal)) normTarget += " giam can";
            if (normTarget.Contains("tang co", StringComparison.Ordinal)) normTarget += " tang can";
            if (normTarget.Contains("1 nam", StringComparison.Ordinal) || normTarget.Contains("365", StringComparison.Ordinal)) normTarget += " 12 thang 1 nam";
            if (normTarget.Contains("6 thang", StringComparison.Ordinal) || normTarget.Contains("180", StringComparison.Ordinal)) normTarget += " nua nam 6 thang";

            var tokens = System.Text.RegularExpressions.Regex.Split(NormalizeStaffText(rawQuery), @"[^a-z0-9]+")
                .Where(t => t.Length > 0 && !stopWords.Contains(t))
                .ToList();
            if (dropLeadingMay && tokens.Count > 1)
                tokens.RemoveAll(t => t == "may");
            if (tokens.Count == 0) return true;
            return tokens.All(t => normTarget.Contains(t, StringComparison.Ordinal));
        }

        switch(tool.Name)
        {
            case "get_my_memberships":
            {
                var packages = await Memberships(db,memberId).ReadCompleteAsync(token,100);
                var filter = Str("package_query");
                if (filter != null)
                {
                    var pkgStop = new HashSet<string>(StringComparer.Ordinal)
                    {
                        "goi", "tap", "cua", "minh", "toi", "em", "hien", "tai", "dang", "dung", "active", "con", "han", "dang", "hoat", "dong"
                    };
                    var tokens = System.Text.RegularExpressions.Regex.Split(NormalizeStaffText(filter), @"[^a-z0-9]+")
                        .Where(t => t.Length > 0 && !pkgStop.Contains(t)).ToList();
                    if (tokens.Count == 1 && tokens[0] == "pt")
                    {
                        var ptOnly = packages.Where(p => p.IsPTPackage).ToList();
                        packages = ptOnly;
                    }
                    else if (tokens.Count > 0)
                    {
                        packages.RemoveAll(p => !MatchesSearchTokens(p.PackageName, filter, pkgStop));
                    }
                    else if (packages.Any(p => p.Current))
                    {
                        packages.RemoveAll(p => !p.Current);
                    }
                }
                else if (packages.Any(p=>p.Current)) packages.RemoveAll(p=>!p.Current);
                return Rows(packages, p =>
                {
                    string place = p.BranchName == null ? "" : $" tại {p.BranchName}";
                    string validity = p.Current ? $"có hiệu lực từ {p.StartDate:dd/MM/yyyy} đến {p.EndDate:dd/MM/yyyy}"
                        : p.EndDate.Date < DateTime.Today ? $"đã hết hạn ngày {p.EndDate:dd/MM/yyyy}"
                        : $"sẽ có hiệu lực từ {p.StartDate:dd/MM/yyyy} đến {p.EndDate:dd/MM/yyyy}";
                    string balance = !p.IsPTPackage ? "Gói này không kèm PT." :
                        p.Current ? $"Bạn còn {p.Remaining}/{p.TotalPTSessions} buổi PT." :
                        $"{p.Remaining}/{p.TotalPTSessions} buổi PT chưa dùng.";
                    string pkgTitle = p.PackageName.StartsWith("Gói ", StringComparison.OrdinalIgnoreCase) ? p.PackageName : $"Gói {p.PackageName}";
                    return $"{pkgTitle}{place} {validity}. {balance}";
                }, true, emptyMessage: "Hiện chưa có gói tập đang hoạt động phù hợp trong hồ sơ của bạn.");
            }
            case "get_available_packages":
            {
                var packages = db.Packages.Where(p=>p.Status);
                if (args.TryGetProperty("budget_max",out var max))
                {
                    var budget=max.GetDecimal();
                    packages=packages.Where(p=>p.Price<=budget);
                }
                if (args.TryGetProperty("include_pt",out var pt))
                {
                    bool withPt=pt.GetBoolean();
                    packages=packages.Where(p=>p.IsPTPackage==withPt);
                }
                var allCandidates = await packages.OrderBy(p=>p.Price).ThenBy(p=>p.PackageID)
                    .Select(p=>new { p.PackageName,p.Price,p.Duration,p.TotalPTSessions,p.IsPTPackage,p.Benefits,p.Description,p.BranchID,Branch=p.Branch != null ? p.Branch.BranchName : null })
                    .ReadCompleteAsync(token, 500);

                var filtered = allCandidates;
                string? sharedBranchLabel = null;
                if (branch != null)
                {
                    var byBranch = filtered.Where(p => p.BranchID == null || MatchesBranchFilter(p.Branch, branch)).ToList();
                    if (byBranch.Count > 0)
                    {
                        filtered = byBranch;
                    }
                    else
                    {
                        var activeBranches = await db.Branches.AsNoTracking().Where(b => b.Status)
                            .Select(b => new { b.BranchID, b.BranchName }).ReadCompleteAsync(token, 100);
                        var matchedBranch = activeBranches.FirstOrDefault(b => MatchesBranchFilter(b.BranchName, branch));
                        bool branchHasDedicatedPackages = matchedBranch != null &&
                            await db.Packages.AsNoTracking().AnyAsync(p => p.Status && p.BranchID == matchedBranch.BranchID, token);
                        if (matchedBranch != null && !branchHasDedicatedPackages)
                            sharedBranchLabel = $"{matchedBranch.BranchName} (Bảng giá chung)";
                        else
                            filtered = byBranch;
                    }
                }

                if (query != null)
                {
                    var pkgQueryStop = new HashSet<string>(StringComparer.Ordinal)
                    {
                        "goi", "tap", "phong", "gym", "bang", "gia", "co", "nhung", "nao", "cac", "danh", "sach", "loai", "dang", "ban"
                    };
                    filtered = filtered.Where(p => MatchesSearchTokens($"{p.PackageName} {p.Benefits} {p.Description}", query, pkgQueryStop)).ToList();
                }

                var data = filtered.Take(limit).ToList();
                return Rows(data, p => $"{p.PackageName} · {sharedBranchLabel ?? p.Branch ?? "Toàn hệ thống"} · {p.Price:#,##0.##} VNĐ/{p.Duration} ngày · " +
                    (p.IsPTPackage ? $"{p.TotalPTSessions} buổi PT" : "không kèm PT") + $"\n{p.Benefits} {p.Description}".TrimEnd(),
                    true, emptyMessage: "Hiện chưa có gói tập đang mở bán khớp với tiêu chí lọc bạn chọn.");
            }
            case "get_trainers":
            {
                var allTrainers = await db.PTs.AsNoTracking().Where(p => p.Status)
                    .OrderBy(p => p.FullName)
                    .Select(p => new { p.FullName, p.Specialization, p.Experience, Branch = p.Branch != null ? p.Branch.BranchName : "" })
                    .ReadCompleteAsync(token, 500);
                var ptStop = new HashSet<string>(StringComparer.Ordinal)
                {
                    "pt", "hlv", "huan", "luyen", "vien", "trainer", "coach", "danh", "sach", "cac", "nhung", "co", "ai", "nao", "day", "chuyen"
                };
                var matchedTrainers = allTrainers
                    .Where(p => MatchesBranchFilter(p.Branch, branch) &&
                                MatchesSearchTokens($"{p.FullName} {p.Specialization}", query, ptStop))
                    .Take(limit).ToList();
                return Rows(matchedTrainers,
                    p => $"{p.FullName} · {p.Specialization}" + (p.Experience > 0 ? $" ({p.Experience} năm KN)" : "") + $" · {p.Branch}",
                    true, emptyMessage: "Hiện chưa tìm thấy huấn luyện viên (PT) đang hoạt động khớp với tiêu chí tra cứu.");
            }
            case "get_branches":
            {
                var allBranches = await db.Branches.AsNoTracking().Where(b => b.Status)
                    .OrderBy(b => b.BranchName)
                    .Select(b => new { b.BranchName, b.Address, b.Phone, b.OpenTime, b.CloseTime })
                    .ReadCompleteAsync(token, 200);
                var branchStop = new HashSet<string>(StringComparer.Ordinal)
                {
                    "chi", "nhanh", "co", "so", "phong", "tap", "gym", "quanlygym", "titangym", "dia", "chi", "o", "dau", "danh", "sach", "cac", "nhung", "nao"
                };
                var matchedBranches = allBranches
                    .Where(b => MatchesSearchTokens($"{b.BranchName} {b.Address}", query, branchStop))
                    .Take(limit).ToList();
                return Rows(matchedBranches,
                    b => $"{b.BranchName} · {b.Address} · {b.Phone} · {Clock(b.OpenTime)}–{Clock(b.CloseTime)}",
                    true, emptyMessage: "Hiện chưa tìm thấy chi nhánh nào đang hoạt động khớp với từ khóa tra cứu.");
            }
            case "get_equipment":
            {
                var allEquipments = await db.Equipments.AsNoTracking()
                    .OrderBy(e => e.EquipmentName)
                    .Select(e => new
                    {
                        e.EquipmentName,
                        e.EquipmentCode,
                        e.Status,
                        RoomName = e.Room != null ? e.Room.RoomName : "",
                        Branch = e.Room != null && e.Room.Branch != null ? e.Room.Branch.BranchName : ""
                    })
                    .ReadCompleteAsync(token, 2000);
                var eqStop = new HashSet<string>(StringComparer.Ordinal)
                {
                    "thiet", "bi", "dung", "cu", "tap", "phong", "gym", "danh", "sach", "cac", "nhung", "loai", "co", "khong", "nao", "dang", "trang", "thai"
                };
                var matchedEquipments = allEquipments
                    .Where(e => MatchesBranchFilter(e.Branch, branch) &&
                                MatchesSearchTokens($"{e.EquipmentName} {e.EquipmentCode} {e.Status} {EquipmentService.NormalizeStatus(e.Status)} {e.RoomName}", query, eqStop, dropLeadingMay: true))
                    .Take(limit).ToList();
                return Rows(matchedEquipments,
                    e => $"{e.EquipmentName} · {e.Branch} · {e.Status}",
                    true, emptyMessage: "Hiện chưa tìm thấy thiết bị nào khớp với tiêu chí tra cứu.");
            }
            case "get_my_checkins":
                int count=await CountCheckInsAsync(db,from,to,token);
                return new($"{period} · {count} lượt điểm danh đã duyệt",new { period,approved=count });
            case "get_my_schedule":
            case "get_trainer_schedule":
            {
                var schedules=db.Schedules.Where(s=>s.TrainingDate>=from && s.TrainingDate<to);
                schedules=role=="PT" ? schedules.Where(s=>s.PTID==TrainerId) : schedules.Where(s=>s.MemberID==memberId);
                var start=TimeSpan.FromHours(part=="evening" ? 18 : part=="afternoon" ? 12 : 0);
                var end=TimeSpan.FromHours(part=="morning" ? 12 : 18);
                schedules=schedules.Where(s=>s.StartTime>=start);
                if (part is "morning" or "afternoon") schedules=schedules.Where(s=>s.StartTime<end);
                bool trainer=role=="PT";
                var rows=await schedules.OrderBy(s=>s.TrainingDate).ThenBy(s=>s.StartTime)
                    .Select(s=>new { s.TrainingDate,s.StartTime,s.EndTime,s.Status,Name=trainer?s.Member!.FullName:s.PT!.FullName,
                        Room=trainer?s.Room!.RoomName:null }).Take(201).ToListAsync(token);
                if (rows.Count>200) return new("Hãy chọn kỳ ngắn hơn.",null,"LIMIT");
                rows.RemoveAll(s=>trainer ? PTScheduleStatus.IsCancelled(s.Status) :
                    !(PTScheduleStatus.IsApproved(s.Status)||PTScheduleStatus.IsCompleted(s.Status)||PTScheduleStatus.IsPending(s.Status)));
                if (rows.Count == 0) return new($"Không có lịch PT phù hợp trong kỳ {period}.", null, "EMPTY");
                return Rows(rows,s=>$"{s.TrainingDate:dd/MM} {Clock(s.StartTime)}–{Clock(s.EndTime)} · {(string.IsNullOrWhiteSpace(s.Room) ? s.Name : $"{s.Name} · {s.Room}")} · " +
                    (PTScheduleStatus.IsCompleted(s.Status)?"Đã hoàn thành":PTScheduleStatus.IsApproved(s.Status)?"Đã xác nhận":
                     PTScheduleStatus.IsPending(s.Status)?"Chờ xác nhận":s.Status),title:$"Lịch PT · {period}\n");
            }
            case "get_available_classes":
            case "get_my_enrollments":
                return new(await ReadMemberActivityAsync(db,"",tool.Name=="get_available_classes"?"classes":"enrollments",question,token,day,limit));
            case "get_my_training_plan":
                return new(await ReadMemberActivityAsync(db,Flag("advice")?RequiredKey():"",
                    Flag("advice")?"plan_help":"training_plan",
                    args.TryGetProperty("session_number",out var num)?$"buổi {num} {question}":question,token,day));
            case "calculate_bmi":
                decimal height=args.GetProperty("height_cm").GetDecimal()/100m;
                decimal weight=args.GetProperty("weight_kg").GetDecimal();
                decimal bmi=Math.Round(weight/(height*height),1);
                return new($"BMI = {weight} kg / ({height} m)² ≈ {bmi:0.0} kg/m². Đây là chỉ số tham khảo.",
                    new { height_m=height, weight_kg=weight, bmi });
            case "get_student_sessions":
            case "get_student_progress":
            case "get_my_inbody":
            {
                int owner=memberId;
                if (role=="PT")
                {
                    var name=Str("student_name");
                    if (name!=null)
                    {
                        string normalizedName = NormalizeStaffText(name);
                        string normalizedQuestion = NormalizeStaffText(question);
                        bool isPronoun = System.Text.RegularExpressions.Regex.IsMatch(
                            normalizedName, @"^(ban|hoc vien|hv|anh|chi|em|nguoi)(\s+(do|nay|ay|vua roi))?$");
                        if (!(isPronoun && lastStudent != null))
                        {
                            var assigned=await db.Schedules.Where(s=>s.PTID==TrainerId)
                                .Select(s=>new { s.MemberID,s.Status,FullName=s.Member!.FullName }).Distinct().ReadCompleteAsync(token,500);
                            var validStudents=assigned.Where(s=>PTScheduleStatus.IsApproved(s.Status)||PTScheduleStatus.IsCompleted(s.Status))
                                .Select(s=>new { s.MemberID,s.FullName }).DistinctBy(s=>s.MemberID).ToList();
                            var exact=validStudents.Where(s=>NormalizeStaffText(s.FullName)==normalizedName).ToArray();
                            var matched=exact.Length>0 ? exact : validStudents.Where(s=>HasName(NormalizeStaffText(s.FullName),normalizedName)).ToArray();

                            bool nameInQuestion = HasName(normalizedQuestion,normalizedName) ||
                                (matched.Length==1 && NormalizeStaffText(matched[0].FullName).Split(' ',StringSplitOptions.RemoveEmptyEntries)
                                    .Where(w=>w.Length>=2 && !w.StartsWith('(')).Any(w=>HasName(normalizedQuestion,w)));
                            bool asksFollowUp = !System.Text.RegularExpressions.Regex.IsMatch(
                                normalizedQuestion, @"\bhoc vien\s+(?!(do|nay|ay|vua roi)\b)[a-z]{2,}");
                            bool matchesCurrentContext = lastStudent != null && asksFollowUp &&
                                matched.Length == 1 && matched[0].MemberID == lastStudent.Value;

                            if (!nameInQuestion && !matchesCurrentContext)
                            {
                                lastStudent = null;
                                return new("Hãy nhập đầy đủ tên học viên.",null,"AMBIGUOUS");
                            }
                            lastStudent = null;
                            if (matched.Length>1)
                                return new($"Có nhiều học viên trùng tên ({string.Join(", ",matched.Select(m=>m.FullName))}). Bạn vui lòng nhập đầy đủ họ tên nhé.",null,"AMBIGUOUS");
                            if (matched.Length==1) lastStudent=matched[0].MemberID;
                        }
                    }
                    if (lastStudent==null) return new("Cần xác định duy nhất một học viên có ca đã xác nhận hoặc hoàn thành. Hãy nhập họ tên đầy đủ.",null,"AMBIGUOUS");
                    owner=lastStudent.Value;
                    try { await RequireTrainerStudentAsync(db,owner,token); }
                    catch (InvalidOperationException)
                    {
                        lastStudent = null;
                        throw new UnauthorizedAccessException();
                    }
                    if (tool.Name=="get_student_sessions")
                    {
                        var plans=await Memberships(db,owner).ReadCompleteAsync(token,100);
                        return Rows(plans.Where(p=>p.IsPTPackage && p.Current).ToList(),
                            p =>
                            {
                                string pkgLabel = p.PackageName.StartsWith("Gói ", StringComparison.OrdinalIgnoreCase) ? p.PackageName : $"gói {p.PackageName}";
                                return $"Học viên còn {p.Remaining}/{p.TotalPTSessions} buổi PT trong {pkgLabel}, có hiệu lực đến {p.EndDate:dd/MM/yyyy}.";
                            }, emptyMessage: "Học viên hiện không có gói tập kèm PT đang còn hiệu lực.");
                    }
                }
                var records=await db.Progresses.Where(p=>p.MemberID==owner).OrderByDescending(p=>p.RecordDate).ThenByDescending(p=>p.ProgressID)
                    .Select(p=>new { p.RecordDate,p.Weight,p.BMI,p.BodyFat,p.MuscleMass }).Take(Int("limit",5)).ToListAsync(token);
                if (records.Count == 0)
                    return new(role == "PT" ? "Học viên này hiện chưa có bản ghi đo chỉ số thể chất (InBody)." : "Bạn hiện chưa có bản ghi đo chỉ số thể chất (InBody).", null, "EMPTY");
                var measurements = Rows(records,p=>$"{p.RecordDate:dd/MM/yyyy} · {p.Weight} kg · BMI {p.BMI} · mỡ {p.BodyFat}% · cơ {p.MuscleMass} kg");
                if (records.Count < 2) return measurements;
                var first = records[^1];
                var last = records[0];
                if (role != "Member")
                    return new(measurements.Local + $"\nThay đổi từ lần đầu đến gần nhất: cân nặng {last.Weight-first.Weight:+0.##;-0.##;0} kg, cơ {last.MuscleMass-first.MuscleMass:+0.##;-0.##;0} kg, mỡ {last.BodyFat-first.BodyFat:+0.##;-0.##;0} điểm %.");
                var visits = await CountCheckInsAsync(db, first.RecordDate.Date, last.RecordDate.Date.AddDays(1), token);
                return new(measurements.Local + $"\nThay đổi từ lần đầu đến lần cuối: cân nặng {last.Weight-first.Weight:+0.##;-0.##;0} kg, cơ {last.MuscleMass-first.MuscleMass:+0.##;-0.##;0} kg, mỡ {last.BodyFat-first.BodyFat:+0.##;-0.##;0} điểm %. Điểm danh đã duyệt: {visits}.");
            }
            case "get_trainer_classes":
            case "get_trainer_open_windows":
                return new(await ReadTrainerCalendarAsync(db,new StaffIntent(tool.Name=="get_trainer_classes"?"class_schedule":"open_windows",
                    Range:(from,to)),token));
            case "get_member_membership":
                if (role != "Admin") throw new UnauthorizedAccessException();
                return await ReadAdminMemberMembershipAsync(db, Str("member_query"), question, token);
            default:
                if (role!="Admin") throw new UnauthorizedAccessException();
                string action=tool.Name=="get_open_incidents"?"incidents":tool.Name[4..];
                string normalizedAdminQ = NormalizeStaffText(question);
                string? effectiveBranch = branch;
                if (effectiveBranch != null && question != "Demo")
                {
                    string normBranch = NormalizeStaffText(effectiveBranch);
                    bool isAllScope = System.Text.RegularExpressions.Regex.IsMatch(
                        normBranch, @"^(toan he thong|he thong|tat ca(\s+chi nhanh|\s+co so)?|all|chung)$");
                    bool asksWhichBranch = System.Text.RegularExpressions.Regex.IsMatch(
                        normalizedAdminQ, @"\b(chi nhanh|co so)\s+nao\b|\btoan he thong\b|\btat ca\s+(chi nhanh|co so)\b");
                    bool mentionsBranchInQ = HasName(normalizedAdminQ, normBranch) ||
                        HasName(normalizedAdminQ, System.Text.RegularExpressions.Regex.Replace(normBranch, @"^(quanlygym|gymfit|chi nhanh|co so)\s+", "")) ||
                        System.Text.RegularExpressions.Regex.IsMatch(normalizedAdminQ, @"\b(quan|co so|chi nhanh|cn)\s+[a-z0-9]+\b");
                    bool isFollowUpQ = System.Text.RegularExpressions.Regex.IsMatch(
                        normalizedAdminQ, @"(^\s*(the |vay |vay con |the con )?(con|the)\b|\bso voi\b|\b(chi nhanh|co so)\s+(do|nay|ay)\b|\b(o|tai)\s+do\b)");
                    if (isAllScope || asksWhichBranch || (!mentionsBranchInQ && !isFollowUpQ))
                        effectiveBranch = null;
                }
                object? aggregate = null;
                var intent=new StaffIntent(action,Branch:effectiveBranch,Days:Int("days",7),Range:(from,to),Limit:limit,Compare:Flag("compare_previous_month") && RequestsComparison(question), Publish:value=>aggregate=value);
                string report = await ReadAdminMetricsAsync(db,intent,NormalizeStaffText(effectiveBranch ?? ""),"",token);
                return new(report,aggregate);
        }
    }
}
