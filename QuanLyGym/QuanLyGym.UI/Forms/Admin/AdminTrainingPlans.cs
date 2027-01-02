using Microsoft.EntityFrameworkCore;
using QuanLyGym.DAL;
using QuanLyGym.DAL.Entities;
using QuanLyGym.UI.Utils;

namespace QuanLyGym.UI.Forms.Admin;

internal sealed class AdminTrainingPlans : UserControl
{
    private readonly DataGridView grid = new() { Dock = DockStyle.Fill, ReadOnly = true, AllowUserToAddRows = false, MultiSelect = false, RowHeadersVisible = false, SelectionMode = DataGridViewSelectionMode.FullRowSelect, AutoGenerateColumns = false, AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill };
    private readonly TextBox search = new() { Width = 220, PlaceholderText = "Tìm giáo án, mục tiêu, hội viên…" };
    private readonly ComboBox source = Selector(), trainer = Selector();
    private readonly Label[] counters = new Label[4];
    private readonly Label empty = new() { Dock = DockStyle.Top, Height = 32, TextAlign = ContentAlignment.MiddleLeft };
    private List<TrainingPlan> plans = [];
    private List<Option> members = [], trainers = [];
    private sealed record Option(int Id, string Name) { public override string ToString() => Name; }
    private static ComboBox Selector() => new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 165 };
    private static string Status(TrainingPlan p) => !p.Enabled ? "Ngừng áp dụng" : p.StartDate.Date > DateTime.Today ? "Sắp áp dụng" : p.EndDate?.Date < DateTime.Today ? "Đã kết thúc" : "Đang áp dụng";

    public AdminTrainingPlans()
    {
        var bgLight = Color.FromArgb(244, 246, 250);
        var cardWhite = Color.White;
        var inputBg = Color.White;
        var headerBg = Color.FromArgb(248, 250, 252);
        var borderLight = Color.FromArgb(226, 232, 240);
        var orange = Color.FromArgb(249, 115, 22);
        var textMain = Color.FromArgb(15, 23, 42);
        var textSub = Color.FromArgb(100, 116, 139);

        Padding = new Padding(16);
        BackColor = bgLight;
        ForeColor = textMain;

        search.BackColor = inputBg;
        search.ForeColor = textMain;
        search.BorderStyle = BorderStyle.FixedSingle;
        search.Height = 30;
        foreach (var cbo in new[] { source, trainer })
        {
            cbo.BackColor = inputBg;
            cbo.ForeColor = textMain;
            cbo.FlatStyle = FlatStyle.Flat;
        }

        var tools = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, Padding = new Padding(0, 6, 0, 6), BackColor = Color.Transparent };
        source.Items.AddRange(["Tất cả nguồn", "AI", "HLV"]);
        source.SelectedIndex = 0;
        tools.Controls.AddRange([search, source, trainer]);
        foreach (var filter in new[] { source, trainer }) filter.SelectedIndexChanged += (_, _) => Filter();
        search.TextChanged += (_, _) => Filter();
        var actions = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, Padding = new Padding(0, 4, 0, 8), BackColor = Color.Transparent };
        foreach (var caption in new[] { "Tạo giáo án", "Xem", "Chỉnh sửa", "Xóa", "Làm mới" })
        {
            var isPrimary = caption == "Tạo giáo án";
            var button = new Button
            {
                Text = caption,
                AutoSize = true,
                Height = 32,
                Padding = new Padding(10, 0, 10, 0),
                FlatStyle = FlatStyle.Flat,
                BackColor = isPrimary ? orange : Color.White,
                ForeColor = isPrimary ? Color.White : Color.FromArgb(51, 65, 85),
                Cursor = Cursors.Hand
            };
            button.FlatAppearance.BorderSize = isPrimary ? 0 : 1;
            if (!isPrimary) button.FlatAppearance.BorderColor = Color.FromArgb(203, 213, 225);
            button.Click += (_, _) => Act(caption);
            actions.Controls.Add(button);
        }
        foreach (var column in new[] { "Tên giáo án", "Mục tiêu", "Nguồn", "Hội viên", "HLV phụ trách", "Thời gian áp dụng", "Trạng thái" })
            grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = column });

        grid.BackgroundColor = cardWhite;
        grid.BorderStyle = BorderStyle.None;
        grid.CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal;
        grid.GridColor = borderLight;
        grid.EnableHeadersVisualStyles = false;
        grid.ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.None;
        grid.ColumnHeadersDefaultCellStyle.BackColor = headerBg;
        grid.ColumnHeadersDefaultCellStyle.ForeColor = textSub;
        grid.ColumnHeadersDefaultCellStyle.Font = new Font("Segoe UI", 9.5f, FontStyle.Bold);
        grid.ColumnHeadersDefaultCellStyle.SelectionBackColor = headerBg;
        grid.ColumnHeadersHeight = 42;
        grid.RowTemplate.Height = 40;
        grid.DefaultCellStyle.BackColor = cardWhite;
        grid.DefaultCellStyle.ForeColor = Color.FromArgb(51, 65, 85);
        grid.DefaultCellStyle.SelectionBackColor = Color.FromArgb(239, 246, 255);
        grid.DefaultCellStyle.SelectionForeColor = textMain;
        grid.DefaultCellStyle.Padding = new Padding(10, 4, 10, 4);

        grid.CellDoubleClick += (_, e) => { if (e.RowIndex >= 0) Act("Xem"); };
        var header = new TableLayoutPanel { Dock = DockStyle.Top, Height = 76, ColumnCount = 4, BackColor = Color.Transparent };
        string[] captions = ["Tổng giáo án", "AI tạo", "HLV soạn", "Đang áp dụng"];
        for (int i = 0; i < captions.Length; i++)
        {
            header.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25));
            var card = new Panel { Dock = DockStyle.Fill, BackColor = cardWhite, Padding = new Padding(12, 6, 12, 6), Margin = new Padding(4) };
            counters[i] = new Label { Dock = DockStyle.Fill, Font = UITheme.FontSection, ForeColor = orange };
            card.Controls.Add(counters[i]);
            card.Controls.Add(new Label { Text = captions[i], Dock = DockStyle.Top, Height = 24, ForeColor = textSub });
            header.Controls.Add(card, i, 0);
        }
        Controls.Add(grid);
        Controls.Add(empty);
        Controls.Add(actions);
        Controls.Add(tools);
        Controls.Add(header);
    }

    public void Reload()
    {
        try
        {
            using var db = new AppDbContext();
            plans = db.TrainingPlans.AsNoTracking().Include(p => p.Member).Include(p => p.PT)
                .Where(p => !p.IsDeleted).OrderByDescending(p => p.TrainingPlanId).ToList();
            members = db.Members.OrderBy(m => m.FullName).Select(m => new Option(m.MemberID, $"{(string.IsNullOrEmpty(m.MemberCode) ? $"HV-{m.MemberID:D3}" : m.MemberCode)} - {m.FullName}")).ToList();
            trainers = db.PTs.OrderBy(t => t.FullName).Select(t => new Option(t.PTID, $"{(string.IsNullOrEmpty(t.PTCode) ? $"PT-{t.PTID:D3}" : t.PTCode)} - {t.FullName}")).ToList();
            Bind(trainer, trainers, "Tất cả HLV");
            int[] totals = [plans.Count, plans.Count(p => p.Source == "AI"), plans.Count(p => p.Source == "HLV"), plans.Count(p => Status(p) == "Đang áp dụng")];
            for (int i = 0; i < totals.Length; i++) counters[i].Text = totals[i].ToString();
            Filter();
        }
        catch (Exception ex) { MessageBox.Show(this, ex.GetBaseException().Message, "Chưa tải được giáo án"); }
    }

    private static void Bind(ComboBox box, List<Option> items, string first)
    {
        var selected = box.SelectedItem as Option;
        box.Items.Clear();
        box.Items.Add(new Option(0, first));
        box.Items.AddRange(items.ToArray());
        box.SelectedIndex = selected == null ? 0 : Math.Max(0, box.Items.IndexOf(selected));
    }

    private void Filter()
    {
        grid.Rows.Clear();
        var keyword = search.Text.Trim();
        foreach (var p in plans)
        {
            if (source.SelectedIndex > 0 && p.Source != source.Text ||
                trainer.SelectedItem is Option { Id: > 0 } t && p.PTID != t.Id) continue;
            var memberDisplay = p.Member != null ? $"{(string.IsNullOrEmpty(p.Member.MemberCode) ? $"HV-{p.Member.MemberID:D3}" : p.Member.MemberCode)} - {p.Member.FullName}" : "";
            var ptDisplay = p.PT != null ? $"{(string.IsNullOrEmpty(p.PT.PTCode) ? $"PT-{p.PT.PTID:D3}" : p.PT.PTCode)} - {p.PT.FullName}" : "Chưa gán";
            if (!string.Join(" ", p.Title, p.Goal, memberDisplay, ptDisplay).Contains(keyword, StringComparison.CurrentCultureIgnoreCase)) continue;
            int row = grid.Rows.Add(p.Title, p.Goal, p.Source, memberDisplay, ptDisplay,
                $"{p.StartDate:dd/MM/yyyy} – {p.EndDate?.ToString("dd/MM/yyyy") ?? "Chưa đặt"}", Status(p));
            grid.Rows[row].Tag = p;
        }
        empty.Visible = grid.Rows.Count == 0;
        empty.Text = plans.Count == 0 ? "Chưa có giáo án. Chọn Tạo giáo án để thêm bản đầu tiên." : "Không có giáo án phù hợp với bộ lọc.";
    }

    private void Act(string action)
    {
        if (action == "Làm mới") { Reload(); return; }
        var existing = grid.CurrentRow?.Tag as TrainingPlan;
        if (action != "Tạo giáo án" && existing == null) return;
        var plan = action == "Tạo giáo án" ? new TrainingPlan { Source = "HLV" } : existing!;
        bool isNew = plan.TrainingPlanId == 0;
        int originalMemberId = plan.MemberID;
        string originalSource = plan.Source;
        bool originalEnabled = plan.Enabled;
        try
        {
            using var db = new AppDbContext();
            if (!isNew) db.Entry(plan).State = EntityState.Unchanged;
            if (action == "Xóa")
            {
                if (MessageBox.Show(this, $"Xóa giáo án «{plan.Title}»?", "Xác nhận", MessageBoxButtons.YesNo) != DialogResult.Yes) return;
                plan.IsDeleted = true;
            }
            else
            {
                if (!Edit(db, plan, action == "Xem")) return;
                bool requiresActivePtPackage = plan.Source == "HLV" &&
                    (isNew || plan.MemberID != originalMemberId || originalSource != "HLV" || (!originalEnabled && plan.Enabled));
                if (requiresActivePtPackage && !MembersWithActivePtPackage(db).Contains(plan.MemberID))
                {
                    MessageBox.Show(this, "Hội viên đã chọn hiện không có gói tập kèm HLV còn hiệu lực.", "Chưa lưu được giáo án");
                    Reload();
                    return;
                }
            }
            if (isNew) db.TrainingPlans.Add(plan);
            db.SaveChanges();
        }
        catch (DbUpdateConcurrencyException)
        {
            MessageBox.Show(this, "Giáo án này đã được cập nhật ở cửa sổ khác. Danh sách sẽ được tải lại.", "Chưa lưu được thay đổi");
        }
        catch (Exception ex) { MessageBox.Show(this, ex.GetBaseException().Message, "Chưa lưu được thay đổi"); }
        Reload();
    }

    private static IQueryable<int> MembersWithActivePtPackage(AppDbContext db)
    {
        var today = DateTime.Today;
        var tomorrow = today.AddDays(1);
        return db.Memberships
            .Where(m => (m.Status == "Đang hoạt động" || m.Status == "Active") && m.StartDate < tomorrow && m.EndDate >= today &&
                m.Package != null && m.Package.IsPTPackage && m.Package.TotalPTSessions > 0)
            .Select(m => m.MemberID);
    }

    private bool Edit(AppDbContext db, TrainingPlan p, bool view)
    {
        using var form = new Form { Text = view ? "Chi tiết giáo án" : "Soạn giáo án", Size = new Size(760, 700), StartPosition = FormStartPosition.CenterParent };
        var fields = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, AutoScroll = true, Padding = new Padding(12) };
        fields.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 145));
        fields.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        void Field(string name, Control c)
        {
            fields.Controls.Add(new Label { Text = name, AutoSize = true, Margin = new Padding(3, 8, 3, 3) });
            c.Dock = DockStyle.Top;
            if (view && c is TextBox box) box.ReadOnly = true;
            else c.Enabled = !view;
            fields.Controls.Add(c);
        }
        var title = new TextBox { Text = p.Title, MaxLength = 200 };
        var goal = new TextBox { Text = p.Goal, MaxLength = 200 };
        var who = new ComboBox { DropDownStyle = ComboBoxStyle.DropDown, AutoCompleteMode = AutoCompleteMode.SuggestAppend, AutoCompleteSource = AutoCompleteSource.ListItems, Width = 165 };
        var coach = new ComboBox { DropDownStyle = ComboBoxStyle.DropDown, AutoCompleteMode = AutoCompleteMode.SuggestAppend, AutoCompleteSource = AutoCompleteSource.ListItems, Width = 165 };
        Bind(coach, trainers, "Chưa gán"); coach.SelectedItem = trainers.Find(t => t.Id == p.PTID) ?? coach.Items[0];
        var origin = Selector(); origin.Items.AddRange(["HLV", "AI"]); origin.SelectedItem = p.Source;
        var eligibleMembers = view ? null : MembersWithActivePtPackage(db).Distinct().ToHashSet();
        bool keepExistingMember = !view && p.TrainingPlanId != 0 && p.Source == "HLV" && p.MemberID > 0;
        void RefreshMemberChoices(int preferredMemberId)
        {
            var choices = eligibleMembers != null && origin.Text == "HLV"
                ? members.Where(m => eligibleMembers.Contains(m.Id) || (keepExistingMember && m.Id == p.MemberID))
                    .Select(m => !eligibleMembers.Contains(m.Id) ? new Option(m.Id, $"{m.Name} (hết hạn gói PT)") : m)
                    .ToArray()
                : members.ToArray();
            who.Items.Clear();
            who.Items.AddRange(choices);
            who.SelectedItem = choices.FirstOrDefault(m => m.Id == preferredMemberId);
        }
        RefreshMemberChoices(p.MemberID);
        origin.SelectedIndexChanged += (_, _) => RefreshMemberChoices((who.SelectedItem as Option)?.Id ?? 0);

        var start = new DateTimePicker { Value = p.StartDate, Format = DateTimePickerFormat.Short };
        var end = new DateTimePicker { ShowCheckBox = true, Value = p.EndDate ?? p.StartDate.AddMonths(3), Format = DateTimePickerFormat.Short, Checked = p.EndDate.HasValue };
        var active = new CheckBox { Text = "Cho phép áp dụng", Checked = p.Enabled };
        var routine = new TextBox { Text = p.Content, Multiline = true, Height = 155, ScrollBars = ScrollBars.Vertical };
        var nutrition = new TextBox { Text = p.Nutrition, Multiline = true, Height = 85, ScrollBars = ScrollBars.Vertical };
        Field("Tên giáo án", title); Field("Mục tiêu", goal); Field("Nguồn soạn", origin); Field("Hội viên", who);
        Field("HLV phụ trách", coach); Field("Ngày bắt đầu", start); Field("Ngày kết thúc", end); Field("Trạng thái", active);
        Field("Chi tiết lịch tập", routine); Field("Dinh dưỡng", nutrition);
        var done = new Button { Text = view ? "Đóng" : "Lưu giáo án", Dock = DockStyle.Bottom, Height = 38 };
        done.Click += (_, _) =>
        {
            if (view) { form.Close(); return; }
            if (origin.Text == "HLV" && who.SelectedItem == null)
            {
                var message = who.Items.Count == 0 ? "Hiện không có hội viên nào có gói tập kèm HLV còn hiệu lực." :
                    "Hãy chọn hội viên có gói tập kèm HLV còn hiệu lực.";
                MessageBox.Show(form, message);
                who.Focus();
                return;
            }
            if (who.SelectedItem is not Option selected || string.IsNullOrWhiteSpace(title.Text) || string.IsNullOrWhiteSpace(goal.Text) ||
                string.IsNullOrWhiteSpace(routine.Text) || end.Checked && end.Value.Date < start.Value.Date)
            { MessageBox.Show(form, "Hãy nhập tên, mục tiêu, nội dung, chọn hội viên và kiểm tra thời gian áp dụng."); return; }
            p.Title = title.Text.Trim(); p.Goal = goal.Text.Trim(); p.MemberID = selected.Id;
            p.PTID = coach.SelectedItem is Option { Id: > 0 } c ? c.Id : null;
            p.Source = origin.Text; p.StartDate = start.Value.Date; p.EndDate = end.Checked ? end.Value.Date : null;
            p.Enabled = active.Checked; p.Content = routine.Text.Trim(); p.Nutrition = nutrition.Text.Trim();
            form.DialogResult = DialogResult.OK;
        };
        form.Controls.Add(fields); form.Controls.Add(done);
        return form.ShowDialog(this) == DialogResult.OK;
    }
}
