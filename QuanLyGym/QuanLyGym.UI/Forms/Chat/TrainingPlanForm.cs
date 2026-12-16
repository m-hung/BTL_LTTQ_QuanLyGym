using System.Globalization;
using QuanLyGym.UI.Utils;
using QuanLyGym.BLL.Services;
using QuanLyGym.DAL.Entities;

namespace QuanLyGym.UI.Forms.Chat;

internal sealed class TrainingPlanForm : Form
{
    private readonly TableLayoutPanel fields = new() { Dock = DockStyle.Top, AutoSize = true, ColumnCount = 2, Padding = new Padding(14) };
    private readonly Dictionary<string, TextBox> numbers = new();

    private readonly CheckBox consent = new() { AutoSize = true, Text = "Tôi đồng ý gửi số đo và lựa chọn trong biểu mẫu đến dịch vụ Trợ lý AI trực tuyến để tạo lộ trình." };
    private readonly Button submit = new() { Text = "Bắt đầu phân tích", AutoSize = true, Enabled = false };
    private readonly CancellationTokenSource lifetime = new();
    public string Goal { get; private set; } = "";
    public string? Plan { get; private set; }
    public string Content { get; private set; } = "";
    public string Nutrition { get; private set; } = "";

    public TrainingPlanForm(GeminiChatSession session, Progress? latest, QuanLyGym.DAL.Entities.Member? member, string? previousWorkout = null, string? previousGoal = null)
    {
        Text = "Tạo lộ trình cùng AI";
        StartPosition = FormStartPosition.CenterParent;
        Size = new Size(940, 760);
        MinimumSize = new Size(640, 480);
        Font = new Font("Segoe UI", 10);
        ForeColor = UITheme.TextDark;
        BackColor = UITheme.Background;
        fields.BackColor = UITheme.CardBg;
        AutoScaleMode = AutoScaleMode.Dpi;
        var scroll = new Panel { Dock = DockStyle.Fill, AutoScroll = true, Padding = new Padding(12) };
        scroll.Controls.Add(fields);
        fields.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        fields.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        Heading(latest == null ? "Số đo của bạn (có thể bỏ trống)" : $"Xác nhận số đo InBody ngày {latest.RecordDate:dd/MM/yyyy}");
        Number("Chiều cao (cm)", latest?.Height);
        Number("Cân nặng (kg)", latest?.Weight);
        Number("Tỷ lệ mỡ (%)", latest?.BodyFat);
        Number("Khối lượng cơ (kg)", latest?.MuscleMass);
        var birth = new DateTimePicker { ShowCheckBox = true, Format = DateTimePickerFormat.Short, MaxDate = DateTime.Today };
        if (member != null && member.DateOfBirth >= birth.MinDate && member.DateOfBirth <= birth.MaxDate)
            birth.Value = member.DateOfBirth;
        else birth.Checked = false;
        AddField("Ngày sinh", birth);
        var gender = Choice("Giới tính", ["Bỏ qua", "Nam", "Nữ", "Khác"]);
        if (member != null && gender.Items.Contains(member.Gender)) gender.SelectedItem = member.Gender;
        Heading("Lịch tập và dinh dưỡng");
        var goal = Choice("Mục tiêu", ["Giảm mỡ", "Tăng cơ", "Giữ dáng", "Tăng thể lực"]);
        if (previousGoal != null && goal.Items.Contains(previousGoal)) goal.SelectedItem = previousGoal;
        if (!string.IsNullOrWhiteSpace(previousWorkout))
            consent.Text = "Tôi đồng ý gửi biểu mẫu và lịch tập cũ đến Trợ lý AI để tạo một bản chi tiết mới.";
        var experience = Choice("Kinh nghiệm", ["Mới bắt đầu", "Dưới 6 tháng", "Từ 6 tháng trở lên"]);
        var count = Choice("Số buổi mỗi tuần", ["2", "3", "4", "5"]);
        count.SelectedIndex = 1;
        var duration = Choice("Thời lượng mỗi buổi", ["30 phút", "45 phút", "60 phút", "90 phút"]);
        duration.SelectedIndex = 1;
        var days = Checks("Ngày có thể tập (có thể để AI xếp)", ["T2","T3","T4","T5","T6","T7","CN"]);
        var activity = Choice("Vận động ngoài giờ tập", ["Ngồi nhiều", "Đi lại vừa phải", "Lao động chân tay"]);
        var diet = Choice("Chế độ ăn", ["Ăn bình thường", "Ăn chay", "Eat clean"]);
        var allergies = Checks("Dị ứng thực phẩm", ["Hải sản","Sữa","Đậu phộng","Trứng","Gluten"]);
        var injuries = Checks("Vùng cần tránh khi tập", ["Lưng","Gối","Vai"]);
        var health = Checks("Tình trạng cần lưu ý", ["Tim mạch / huyết áp","Đang mang thai"]);
        var notes = new TextBox { Width = 270, MaxLength = 500 };
        AddField("Yêu cầu khác (tùy chọn)", notes);
        var cancel = new Button { Text = "Đóng", AutoSize = true, DialogResult = DialogResult.Cancel };
        UITheme.StylePrimaryButton(submit);
        UITheme.StyleSecondaryButton(cancel);
        var actions = new FlowLayoutPanel { Dock = DockStyle.Bottom, AutoSize = true, Padding = new Padding(10) };
        consent.CheckedChanged += (_, _) => submit.Enabled = consent.Checked;
        actions.Controls.AddRange([consent, submit, cancel]);
        Controls.Add(scroll);
        Controls.Add(actions);
        CancelButton = cancel;
        FormClosed += (_, _) => lifetime.Cancel();
        Disposed += (_, _) => lifetime.Dispose();
        submit.Click += async (_, _) =>
        {
            var measurements = new List<string>();
            foreach (var (label, box) in numbers)
            {
                if (string.IsNullOrWhiteSpace(box.Text)) continue;
                if (!decimal.TryParse(box.Text.Trim().Replace(',', '.'), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var value)
                    || value <= 0 || (label.Contains('%') && value > 100))
                {
                    MessageBox.Show(this, $"Vui lòng kiểm tra {label.ToLowerInvariant()}.");
                    box.Focus();
                    return;
                }
                measurements.Add($"{label}: {value}");
            }
            var selectedDays = Selected(days);
            if (selectedDays.Length > 0 && selectedDays.Length < int.Parse(count.Text))
            {
                MessageBox.Show(this, "Hãy chọn đủ ngày cho số buổi mỗi tuần, hoặc bỏ chọn ngày để AI xếp lịch.");
                return;
            }
            if (birth.Checked)
            {
                var today = DateTime.Today;
                int age = today.Year - birth.Value.Year;
                if (birth.Value.Date.AddYears(age) > today) age--;
                measurements.Add($"Tuổi: {age}");
            }
            if (gender.SelectedIndex > 0) measurements.Add($"Giới tính: {gender.Text}");
            var availability = $"{count.Text} buổi/tuần, {duration.Text}/buổi. Ngày có thể tập: {string.Join(", ", selectedDays)}";
            var details = string.Join("\n", measurements.Concat(new[] { $"Vận động: {activity.Text}", $"Chế độ ăn: {diet.Text}",
                $"Dị ứng: {string.Join(", ", Selected(allergies))}", $"Vùng tránh tập: {string.Join(", ", Selected(injuries))}",
                $"Sức khỏe: {string.Join(", ", Selected(health))}", notes.Text.Trim() }));
            fields.Enabled = consent.Enabled = submit.Enabled = false;
            submit.Text = "Đang phân tích…";
            try
            {
                Goal = goal.Text;
                var draft = await session.CreateTrainingPlanAsync(goal.Text, experience.Text, availability, details, lifetime.Token, previousWorkout);
                Content = draft.Content;
                Nutrition = draft.Nutrition;
                Plan = draft.Preview;
                if (!IsDisposed && !lifetime.IsCancellationRequested) DialogResult = DialogResult.OK;
            }
            catch (Exception) when (IsDisposed || !Visible) { }
            catch (Exception ex) { MessageBox.Show(this, ex.Message, "Chưa tạo được lộ trình"); }
            finally
            {
                if (!IsDisposed && Visible)
                {
                    fields.Enabled = consent.Enabled = submit.Enabled = true;
                    submit.Text = "Bắt đầu phân tích";
                }
            }
        };
    }

    private void Heading(string text)
    {
        var label = new Label { Text = text, AutoSize = true, ForeColor = UITheme.PrimaryDark, Font = UITheme.FontSection, Margin = new Padding(6, 12, 6, 6) };
        fields.Controls.Add(label);
        fields.SetColumnSpan(label, 2);
    }

    private void AddField(string title, Control input)
    {
        var group = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, AutoSize = true, Dock = DockStyle.Fill, Padding = new Padding(3) };
        group.Controls.Add(new Label { Text = title, AutoSize = true });
        group.Controls.Add(input);
        fields.Controls.Add(group);
    }

    private void Number(string label, decimal? value)
    {
        var box = new TextBox { Width = 165, Text = value > 0 ? value.Value.ToString("0.##") : "" };
        numbers.Add(label, box);
        AddField(label, box);
    }

    private ComboBox Choice(string label, string[] items)
    {
        var combo = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 200 };
        combo.Items.AddRange(items);
        combo.SelectedIndex = 0;
        AddField(label, combo);
        return combo;
    }

    private FlowLayoutPanel Checks(string label, string[] options)
    {
        var panel = new FlowLayoutPanel { AutoSize = true, MaximumSize = new Size(280, 0) };
        foreach (var option in options)
            panel.Controls.Add(new CheckBox { Text = option, AutoSize = true });
        AddField(label, panel);
        return panel;
    }

    private static string[] Selected(Control panel) => panel.Controls.OfType<CheckBox>().Where(c => c.Checked).Select(c => c.Text).ToArray();
}
