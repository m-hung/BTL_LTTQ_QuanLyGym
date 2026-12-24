using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using QuanLyGym.BLL.Services;
using PlanView = QuanLyGym.BLL.Services.TrainingPlanService.PlanView;
using TrainerOption = QuanLyGym.BLL.Services.TrainingPlanService.TrainerOption;
using QuanLyGym.UI.Helpers;
using QuanLyGym.UI.Forms.PT;
using QuanLyGym.UI.Utils;
using QuanLyGym.UI.Services;

namespace QuanLyGym.UI.Forms.Chat;

internal sealed class TrainingPlansView : UserControl
{
    private readonly bool reviewing;
    private readonly TrainingPlanService service;
    public event Action? PlanReviewed;
    private readonly int memberId;
    private readonly ListBox list = new() { Dock = DockStyle.Fill, DisplayMember = nameof(PlanView.Title) };
    private readonly ComboBox source = new() { DropDownStyle = ComboBoxStyle.DropDownList };
    private readonly ComboBox status = new() { DropDownStyle = ComboBoxStyle.DropDownList };
    private readonly Label selection = new() { Dock = DockStyle.Top, Height = 72, AutoEllipsis = true };
    private readonly Label active = new() { Dock = DockStyle.Top, Height = 38, AutoEllipsis = true };
    private readonly TabPage workout = new("Lịch tập");
    private readonly RichTextBox nutrition = PlanReader();
    private readonly FlowLayoutPanel actions = new() { Dock = DockStyle.Bottom, AutoSize = true };
    private readonly Label queueSummary = new() { Dock = DockStyle.Top, Height = 38, TextAlign = ContentAlignment.MiddleLeft };
    private readonly Label planHeading = new() { Dock = DockStyle.Top, Height = 36, AutoEllipsis = true, TextAlign = ContentAlignment.MiddleLeft };
    private List<PlanView> plans = [];

    public TrainingPlansView(bool reviewing, int reviewerPtId = 0)
    {
        this.reviewing = reviewing;
        memberId = reviewing ? 0 : MemberService.Instance.CurrentMemberId;
        service = new TrainingPlanService(UserSession.AccountID, memberId, reviewerPtId);
        Padding = new Padding(12);
        var tabs = new TabControl { Dock = DockStyle.Fill };
        tabs.TabPages.Add(workout);
        tabs.TabPages.Add("Dinh dưỡng");
        tabs.TabPages[1].Controls.Add(nutrition);
        var split = new SplitContainer { Dock = DockStyle.Fill, Width = 800, SplitterDistance = 250 };
        split.Panel1.Controls.Add(list);
        split.Panel2.Controls.Add(tabs);
        split.Panel2.Controls.Add(selection);
        split.Panel2.Controls.Add(actions);
        if (reviewing) ApplyReviewAppearance(split, tabs);
        Controls.Add(split);
        var filters = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true };
        AddButton(filters, "Làm mới", RefreshPlans);
        if (!reviewing)
        {
            source.Items.AddRange(["Tất cả nguồn", "AI tạo", "HLV/Admin giao"]);
            status.Items.AddRange(["Tất cả trạng thái", "Đang áp dụng", "Chờ PT duyệt", "Đã được PT duyệt", "Ngừng áp dụng", "Sắp áp dụng", "Hết hạn"]);
            source.SelectedIndex = status.SelectedIndex = 0;
            filters.Controls.AddRange([source, status]);
            AddButton(filters, "Tạo lộ trình mới với AI", () => Create());
            var legacyPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "QuanLyGym", "TrainingPlans", UserSession.AccountID.ToString());
            if (Directory.Exists(legacyPath))
                AddButton(filters, "Xem bản lưu cũ", () => ShowLegacyPlans(legacyPath));
            source.SelectedIndexChanged += (_, _) => ApplyFilters();
            status.SelectedIndexChanged += (_, _) => ApplyFilters();
            Controls.Add(active);
        }
        Controls.Add(filters);
        list.SelectedIndexChanged += (_, _) => ShowSelection();
    }

    private void ApplyReviewAppearance(SplitContainer split, TabControl tabs)
    {
        if (!reviewing)
        {
            BackColor = split.BackColor = QuanLyGym.UI.Utils.UITheme.Background;
            ForeColor = QuanLyGym.UI.Utils.UITheme.TextDark;
            Padding = new Padding(16);
            split.SplitterWidth = 12;
            split.FixedPanel = FixedPanel.Panel1;
            split.Panel1MinSize = 220;
            split.Panel1.BackColor = split.Panel2.BackColor = Color.White;
            split.Panel1.Padding = new Padding(8);
            split.Panel2.Padding = new Padding(12);
            list.BackColor = Color.White;
            list.ForeColor = QuanLyGym.UI.Utils.UITheme.TextDark;
            selection.ForeColor = QuanLyGym.UI.Utils.UITheme.TextDark;
            active.ForeColor = QuanLyGym.UI.Utils.UITheme.Primary;
            nutrition.BackColor = Color.White;
            nutrition.ForeColor = QuanLyGym.UI.Utils.UITheme.TextDark;
            foreach (TabPage tab in tabs.TabPages)
            {
                tab.BackColor = Color.White;
                tab.ForeColor = QuanLyGym.UI.Utils.UITheme.TextDark;
            }
            foreach (Control c in Controls)
            {
                if (c is FlowLayoutPanel flp)
                {
                    flp.BackColor = QuanLyGym.UI.Utils.UITheme.Background;
                    foreach (Control child in flp.Controls)
                    {
                        if (child is Button btn)
                        {
                            btn.BackColor = QuanLyGym.UI.Utils.UITheme.Primary;
                            btn.ForeColor = Color.White;
                            btn.FlatStyle = FlatStyle.Flat;
                            btn.FlatAppearance.BorderSize = 0;
                        }
                        else if (child is ComboBox cb)
                        {
                            cb.BackColor = Color.White;
                            cb.ForeColor = QuanLyGym.UI.Utils.UITheme.TextDark;
                        }
                    }
                }
            }
            return;
        }
        BackColor = split.BackColor = PTUITheme.BgDark;
        ForeColor = PTUITheme.TextWhite;
        Padding = new Padding(16);
        split.SplitterWidth = 12;
        split.FixedPanel = FixedPanel.Panel1;
        split.Panel1MinSize = 220;
        split.Panel1.BackColor = split.Panel2.BackColor = PTUITheme.CardBg;
        split.Panel1.Padding = new Padding(8);
        split.Panel2.Padding = new Padding(12);

        queueSummary.Text = "Giáo án chờ duyệt";
        queueSummary.ForeColor = PTUITheme.PrimaryLime;
        queueSummary.Font = PTUITheme.FontSection;
        queueSummary.Padding = new Padding(8, 0, 0, 0);
        split.Panel1.Controls.Add(queueSummary);
        list.BorderStyle = BorderStyle.None;
        list.BackColor = PTUITheme.CardBg;
        list.ForeColor = PTUITheme.TextWhite;
        list.DrawMode = DrawMode.OwnerDrawFixed;
        list.ItemHeight = (int)Math.Ceiling(54 * DeviceDpi / 96.0);
        list.IntegralHeight = false;
        list.DrawItem += DrawPendingPlan;

        planHeading.Font = PTUITheme.FontTitle;
        planHeading.ForeColor = PTUITheme.TextWhite;
        planHeading.Padding = new Padding(8, 0, 0, 0);
        selection.ForeColor = PTUITheme.TextMuted;
        selection.Font = PTUITheme.FontRegular;
        selection.Padding = new Padding(8, 2, 0, 0);
        selection.Height = 52;
        split.Panel2.Controls.Add(planHeading);
        split.Panel2.Controls.SetChildIndex(planHeading, split.Panel2.Controls.Count - 1);
        actions.Padding = new Padding(0, 8, 0, 0);
        foreach (TabPage tab in tabs.TabPages)
        {
            tab.BackColor = PTUITheme.CardBg;
            tab.Padding = new Padding(6);
        }
        PTUITheme.StyleReviewTabs(tabs);
        nutrition.BorderStyle = BorderStyle.None;
        nutrition.BackColor = PTUITheme.CardBg;
        nutrition.ForeColor = PTUITheme.TextWhite;
    }

    private void DrawPendingPlan(object? sender, DrawItemEventArgs e)
    {
        if (e.Index < 0 || list.Items[e.Index] is not PlanView plan) return;
        bool selected = (e.State & DrawItemState.Selected) != 0;
        using var background = new SolidBrush(selected ? PTUITheme.LimeDark : PTUITheme.CardBg);
        e.Graphics.FillRectangle(background, e.Bounds);
        if (selected)
        {
            using var accent = new SolidBrush(PTUITheme.PrimaryLime);
            e.Graphics.FillRectangle(accent, e.Bounds.Left, e.Bounds.Top, 3, e.Bounds.Height);
        }

        int half = e.Bounds.Height / 2;
        var heading = new Rectangle(e.Bounds.Left + 10, e.Bounds.Top, e.Bounds.Width - 18, half);
        var subline = new Rectangle(heading.X, heading.Bottom - 2, heading.Width, half);
        const TextFormatFlags style = TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix;
        TextRenderer.DrawText(e.Graphics, plan.Title, PTUITheme.FontBold, heading,
            selected ? PTUITheme.PrimaryLime : PTUITheme.TextWhite, style);
        TextRenderer.DrawText(e.Graphics, plan.MemberName ?? "Hội viên", PTUITheme.FontSub, subline, PTUITheme.TextMuted, style);
        if ((e.State & DrawItemState.Focus) != 0) e.DrawFocusRectangle();
    }

    public void FocusByKeyword(string keyword)
    {
        if (string.IsNullOrWhiteSpace(keyword)) return;
        string kw = keyword.Trim();
        for (int i = 0; i < list.Items.Count; i++)
        {
            if (list.Items[i] is PlanView plan &&
                plan.Title.Contains(kw, StringComparison.OrdinalIgnoreCase))
            {
                list.SelectedIndex = i;
                return;
            }
        }
    }

    public void RefreshPlans() => Run(() =>
    {
        int? id = (list.SelectedItem as PlanView)?.TrainingPlanId;
        plans = reviewing ? service.PendingPlans() : service.MemberPlans();
        ApplyFilters(id);
    });

    private static string ApplicationState(PlanView plan) =>
        !plan.Enabled ? "Ngừng áp dụng" :
        plan.StartDate.Date > DateTime.Today ? "Sắp áp dụng" :
        TrainingPlanService.IsActive(plan, DateTime.Today) ? "Đang áp dụng" : "Hết hạn";

    private static string ReviewState(PlanView plan) => plan.ReviewStatus switch
    {
        TrainingPlanService.Pending => "Chờ PT duyệt",
        TrainingPlanService.Approved => "Đã được PT duyệt",
        _ => ""
    };

    private void ApplyFilters(int? id = null)
    {
        var current = plans.Where(p => TrainingPlanService.IsActive(p, DateTime.Today)).ToList();
        var visible = plans.Where(p =>
            (source.SelectedIndex <= 0 || (source.SelectedIndex == 1) == (p.Source == "AI")) &&
            (status.SelectedIndex <= 0 || status.Text == ReviewState(p) || status.Text == ApplicationState(p))).ToList();
        if (reviewing) queueSummary.Text = $"Đang chờ duyệt ({visible.Count})";
        list.DataSource = visible;
        var selected = visible.FirstOrDefault(p => p.TrainingPlanId == id)
            ?? visible.FirstOrDefault(p => current.Contains(p));
        if (selected != null) list.SelectedItem = selected;
        active.Text = current.Count == 0 ? "Hiện chưa có giáo án đang áp dụng." :
            "Đang áp dụng · " + string.Join(", ", current.Select(p => p.Title));
        ShowSelection();
    }

    private void ShowSelection()
    {
        while (actions.Controls.Count > 0) actions.Controls[0].Dispose();
        var plan = list.SelectedItem as PlanView;
        var sections = TrainingPlanText.Split(plan?.Content ?? "", plan?.Nutrition ?? "");
        while (workout.Controls.Count > 0) workout.Controls[0].Dispose();
        workout.Controls.Add(WorkoutReader(sections.Workout, reviewing));
        RenderPlan(nutrition, plan != null && sections.Nutrition.Length == 0
            ? "Giáo án này chưa có hướng dẫn dinh dưỡng." : sections.Nutrition);
        if (plan == null)
        {
            planHeading.Text = reviewing ? "Chưa chọn giáo án" : "";
            selection.Text = reviewing ? "Hiện không có giáo án chờ bạn duyệt." : "Không có giáo án phù hợp.";
            return;
        }
        var owner = reviewing ? plan.MemberName : plan.TrainerName;
        var dates = $"{plan.StartDate:dd/MM/yyyy} – {plan.EndDate?.ToString("dd/MM/yyyy") ?? "Không giới hạn"}";
        selection.Text = string.Join("\r\n", plan.Title, $"{plan.Goal} · {plan.Source} {owner} · {dates}",
            $"{ApplicationState(plan)}  {ReviewState(plan)}", plan.ReviewNote);
        if (reviewing)
        {
            planHeading.Text = plan.Title;
            selection.Text = string.Join("\r\n", $"{owner}  ·  {plan.Goal}  ·  {plan.Source}",
                $"{dates}  ·  {ReviewState(plan)}");
            AddButton(actions, "Duyệt giữ nguyên", () => Review(plan, false), primary: true);
            AddButton(actions, "Chỉnh sửa rồi duyệt", () => Review(plan, true));
            return;
        }
        AddButton(actions, "Hỏi AI về giáo án này", () =>
        {
            using var chat = new frmChatbot();
            chat.UseTrainingPlan(plan.TrainingPlanId);
            chat.ShowDialog(this);
        });
        if (plan.Source != "AI") return;
        var days = WorkoutTable.Read(sections.Workout);
        if (days.Length == 0 || days.Any(day => day.Exercises.Any(exercise => !WorkoutTable.HasExactTargets(exercise))))
            AddButton(actions, "Tạo bản chi tiết theo hiệp", () => Create(plan));
        if (plan.ReviewStatus == TrainingPlanService.Pending)
        {
            AddButton(actions, "Rút yêu cầu", () => Update(plan, "withdraw"));
            return;
        }
        AddButton(actions, "Yêu cầu PT duyệt", () => Request(plan));
        AddButton(actions, plan.Enabled ? "Tắt áp dụng" : "Bật áp dụng", () => Update(plan, "toggle"));
        AddButton(actions, "Xóa", () =>
        {
            if (MessageBox.Show(this, "Xóa giáo án đã chọn?", "Giáo án", MessageBoxButtons.YesNo) == DialogResult.Yes)
                Update(plan, "delete");
        });
    }

    private void Create(PlanView? basedOn = null) => Run(() =>
    {
        var member = MemberService.Instance;
        var session = new GeminiChatSession(UserSession.Role, UserSession.AccountID, memberId);
        var previousWorkout = basedOn == null ? null : TrainingPlanText.Split(basedOn.Content, basedOn.Nutrition).Workout;
        using var form = new TrainingPlanForm(session, member.GetLatestProgress(), member.GetCurrentMember(),
            previousWorkout, basedOn?.Goal);
        if (form.ShowDialog(this) != DialogResult.OK || form.Plan == null) return;
        int? id = SaveDraftFromPreview(form.Goal, form.Content, form.Nutrition);
        if (id == null) return;
        source.SelectedIndex = 0;
        status.SelectedIndex = 0;
        RefreshPlans();
        ApplyFilters(id);
    });

    private int? SaveDraftFromPreview(string goal, string content, string nutritionText)
    {
        using var preview = new Form { Text = "Xem trước giáo án AI", Size = new Size(780, 620), StartPosition = FormStartPosition.CenterParent };
        var tabs = new TabControl { Dock = DockStyle.Fill };
        tabs.TabPages.Add("Lịch tập");
        tabs.TabPages.Add("Dinh dưỡng");
        var meals = PlanReader();
        var sections = TrainingPlanText.Split(content, nutritionText);
        RenderPlan(meals, sections.Nutrition);
        tabs.TabPages[0].Controls.Add(WorkoutReader(sections.Workout));
        tabs.TabPages[1].Controls.Add(meals);
        int? savedId = null;
        var footer = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill, AutoSize = true, WrapContents = false, Padding = new Padding(10, 8, 10, 8)
        };
        var save = new Button { Text = "Lưu giáo án", AutoSize = true, Padding = new Padding(8, 4, 8, 4) };
        var send = new Button { Text = "Lưu và gửi PT duyệt", AutoSize = true, Padding = save.Padding };
        UITheme.StyleSecondaryButton(save);
        UITheme.StylePrimaryButton(send);
        void Save(int? reviewerId)
        {
            savedId = service.SaveDraft(goal, content, nutritionText, reviewerId);
            preview.DialogResult = DialogResult.OK;
        }

        save.Click += (_, _) => Run(() => Save(null), preview);
        send.Click += (_, _) => Run(() =>
        {
            var reviewerId = PickTrainer(preview);
            if (reviewerId != null) Save(reviewerId);
        }, preview);
        footer.Controls.AddRange([save, send]);

        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2 };
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.Controls.Add(tabs, 0, 0);
        layout.Controls.Add(footer, 0, 1);
        preview.Controls.Add(layout);
        preview.ShowDialog(this);
        return savedId;
    }

    private void ShowLegacyPlans(string directory) => Run(() =>
    {
        var files = Directory.GetFiles(directory, "*.md").OrderByDescending(Path.GetFileName).ToArray();
        using var form = new Form { Text = "Lộ trình đã lưu trên máy", Size = new Size(760, 560), StartPosition = FormStartPosition.CenterParent };
        var choices = new ComboBox { Dock = DockStyle.Top, DropDownStyle = ComboBoxStyle.DropDownList };
        choices.Items.AddRange(files.Select(f => $"Lộ trình {File.GetCreationTime(f):dd/MM/yyyy HH:mm}").ToArray());
        var reader = Reader("Chưa có bản lưu trên máy.");
        choices.SelectedIndexChanged += (_, _) => Run(() =>
        {
            if (choices.SelectedIndex >= 0) reader.Text = File.ReadAllText(files[choices.SelectedIndex]);
        });
        if (files.Length > 0) choices.SelectedIndex = 0;
        form.Controls.Add(reader);
        form.Controls.Add(choices);
        form.ShowDialog(this);
    });

    private static Control WorkoutReader(string text, bool ptTheme = false)
    {
        var days = WorkoutTable.Read(text);
        if (days.Length > 0) return new WorkoutTableView(days, editable: false, ptTheme: ptTheme);

        var reader = PlanReader();
        if (ptTheme)
        {
            reader.BackColor = PTUITheme.CardBg;
            reader.ForeColor = PTUITheme.TextWhite;
            reader.BorderStyle = BorderStyle.None;
        }
        RenderPlan(reader, text);
        return reader;
    }

    private static RichTextBox PlanReader() => new()
    {
        Dock = DockStyle.Fill, ReadOnly = true, BackColor = Color.White,
        ForeColor = Color.FromArgb(30, 41, 59), DetectUrls = false,
        Font = new Font("Segoe UI", 10), ScrollBars = RichTextBoxScrollBars.Vertical
    };

    private static void RenderPlan(RichTextBox reader, string text)
    {
        reader.Clear();
        using var bold = new Font(reader.Font, FontStyle.Bold);
        using var italic = new Font(reader.Font, FontStyle.Italic);
        var lines = text.TrimEnd().Split('\n').Where(line => line.Trim() is not ("-" or "*" or "•")).ToArray();
        for (int index = 0; index < lines.Length; index++)
        {
            var line = lines[index].Trim();

            bool bullet = Regex.IsMatch(line, @"^[-*•]\s+");
            line = Regex.Replace(line, @"^[-*•]\s+", "");
            bool heading = Regex.IsMatch(line, @"^(?:#{1,6}\s+|\*\*\s*\d+[.)])");
            line = Regex.Replace(line, @"^#{1,6}\s+", "");
            bool day = Regex.IsMatch(line, @"^(?:\*\*)?(?:thứ\s|chủ nhật|buổi\s)", RegexOptions.IgnoreCase);
            reader.SelectionIndent = 12;
            reader.SelectionHangingIndent = 0;
            reader.SelectionBullet = bullet || (day && !heading);
            foreach (var part in Regex.Split(line, @"(\*\*[^*]+\*\*|(?<!\*)\*[^*]+\*(?!\*))"))
            {
                bool strong = part.StartsWith("**") && part.EndsWith("**") && part.Length > 4;
                bool emphasis = !strong && part.StartsWith('*') && part.EndsWith('*') && part.Length > 2;
                reader.SelectionFont = strong || heading || day ? bold : emphasis ? italic : reader.Font;
                reader.SelectedText = strong ? part[2..^2] : emphasis ? part[1..^1] : part;
            }
            if (index < lines.Length - 1) reader.SelectedText = "\n";
        }
        reader.Select(0, 0);
        reader.ScrollToCaret();
    }

    private static TextBox Reader(string text) =>
        new() { Text = text, Dock = DockStyle.Fill, ReadOnly = true, Multiline = true, ScrollBars = ScrollBars.Vertical };

    private void Update(PlanView plan, string action) => Run(() =>
    {
        service.UpdateMemberPlan(plan.TrainingPlanId, action);
        RefreshPlans();
    });

    private void Request(PlanView plan) => Run(() =>
    {
        int? ptId = PickTrainer(this);
        if (ptId == null) return;
        service.RequestReview(plan.TrainingPlanId, ptId.Value);
        RefreshPlans();
    });

    private int? PickTrainer(IWin32Window owner)
    {
        var trainers = service.Trainers();
        if (trainers.Count == 0)
        {
            MessageBox.Show(owner, "Bạn chưa có lịch PT đã xác nhận hoặc hoàn thành để chọn người duyệt.");
            return null;
        }
        using var form = new Form { Text = "Chọn PT duyệt giáo án", Width = 420, Height = 160, StartPosition = FormStartPosition.CenterParent };
        var options = new ComboBox { Dock = DockStyle.Top, DropDownStyle = ComboBoxStyle.DropDownList, DataSource = trainers, DisplayMember = nameof(TrainerOption.FullName) };
        var send = new Button { Dock = DockStyle.Bottom, Text = "Gửi yêu cầu", DialogResult = DialogResult.OK };
        form.Controls.Add(options);
        form.Controls.Add(send);
        form.AcceptButton = send;
        return form.ShowDialog(owner) == DialogResult.OK && options.SelectedItem is TrainerOption pt ? pt.PTID : null;
    }

    private void Review(PlanView plan, bool edit) => Run(() =>
    {
        using var form = new Form
        {
            Text = edit ? "Chỉnh sửa rồi duyệt" : "Duyệt giữ nguyên",
            Size = new Size(860, 600), MinimumSize = new Size(640, 440),
            StartPosition = FormStartPosition.CenterParent, Padding = new Padding(12),
            BackColor = PTUITheme.BgDark, ForeColor = PTUITheme.TextWhite, Font = PTUITheme.FontRegular
        };
        var days = WorkoutTable.Read(plan.Content);
        var grid = days.Length > 0 ? new WorkoutTableView(days, edit, ptTheme: true) : null;
        using var content = new TextBox
        {
            Text = plan.Content, Multiline = true, Dock = DockStyle.Fill, ReadOnly = !edit,
            ScrollBars = ScrollBars.Vertical, BackColor = PTUITheme.InputBg, ForeColor = PTUITheme.TextWhite
        };
        string? revisedContent = null;
        var note = new TextBox
        {
            Dock = DockStyle.Fill, PlaceholderText = "Nhận xét của PT (tùy chọn)", MaxLength = 300,
            BackColor = PTUITheme.InputBg, ForeColor = PTUITheme.TextWhite
        };
        var approve = new Button { Text = "Duyệt giáo án", AutoSize = true };
        var cancel = new Button { Text = "Hủy", AutoSize = true, DialogResult = DialogResult.Cancel };
        PTUITheme.StyleReviewButton(approve, primary: true);
        PTUITheme.StyleReviewButton(cancel);
        approve.Click += (_, _) =>
        {
            if (edit && grid != null)
            {
                if (!grid.TryRead(out var updated))
                {
                    MessageBox.Show(form, "Kiểm tra tên bài, số hiệp (1–20) và nghỉ (0–600 giây). Điền đúng một mục tiêu cho mỗi hiệp, ví dụ 10 lần; 10 lần; 8 lần.");
                    return;
                }
                revisedContent = WorkoutTable.Write(updated);
            }
            else if (edit)
            {
                if (string.IsNullOrWhiteSpace(content.Text))
                {
                    MessageBox.Show(form, "Hãy nhập nội dung lịch tập.");
                    return;
                }
                revisedContent = content.Text.Trim();
            }
            form.DialogResult = DialogResult.OK;
        };
        var footer = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, FlowDirection = FlowDirection.RightToLeft };
        footer.Controls.AddRange([approve, cancel]);
        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3 };
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        Control editor = (Control?)grid ?? (edit ? content : WorkoutReader(TrainingPlanText.Split(plan.Content, plan.Nutrition).Workout, ptTheme: true));
        layout.Controls.Add(editor, 0, 0);
        layout.Controls.Add(note, 0, 1);
        layout.Controls.Add(footer, 0, 2);
        form.Controls.Add(layout);
        form.CancelButton = cancel;
        if (form.ShowDialog(this) != DialogResult.OK) return;
        service.Approve(plan, revisedContent, note.Text.Trim());
        PlanReviewed?.Invoke();
        RefreshPlans();
    });

    private void Run(Action action, IWin32Window? owner = null)
    {
        try { action(); }
        catch (DbUpdateConcurrencyException)
        {
            MessageBox.Show(owner ?? this, "Giáo án này đã được xử lý hoặc thay đổi ở cửa sổ khác. Danh sách sẽ được làm mới.", "Giáo án",
                MessageBoxButtons.OK, MessageBoxIcon.Information);
            try
            {
                plans = reviewing ? service.PendingPlans() : service.MemberPlans();
                ApplyFilters();
            }
            catch { }
        }
        catch (Exception ex) { MessageBox.Show(owner ?? this, ex.GetBaseException().Message, "Giáo án"); }
    }

    private void AddButton(Control container, string caption, Action action, bool primary = false)
    {
        var button = new Button { Text = caption, AutoSize = true };
        if (reviewing) PTUITheme.StyleReviewButton(button, primary);
        button.Click += (_, _) => action();
        container.Controls.Add(button);
    }
}

