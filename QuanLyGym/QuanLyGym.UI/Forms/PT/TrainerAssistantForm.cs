using QuanLyGym.BLL.Services;
using QuanLyGym.UI.Forms.Chat;
using QuanLyGym.UI.Helpers;

namespace QuanLyGym.UI.Forms.PT;

internal sealed class TrainerAssistantForm : Form
{
    private readonly GeminiChatSession session;
    private readonly int memberId;
    private readonly CancellationTokenSource lifetime = new();
    private readonly TextBox summary = TextField(true);
    private readonly TextBox title = TextField(false);
    private readonly TextBox goal = TextField(false);
    private readonly TextBox nutrition = TextField(true);
    private readonly CheckBox shareSummary = new()
    {
        AutoSize = true, Text = "Đồng ý gửi chênh lệch InBody và số buổi tập để AI diễn giải."
    };
    private readonly CheckBox shareDraft = new()
    {
        AutoSize = true, Text = "Đồng ý gửi yêu cầu và chỉ số InBody gần nhất để tạo bản nháp."
    };
    private readonly TextBox brief = TextField(true);
    private readonly Button generate = ActionButton("Tạo bản nháp", true);
    private readonly Button save = ActionButton("Lưu và giao cho học viên", true);
    private readonly TabPage draftPage = new("Soạn giáo án");
    private WorkoutTableView? editor;
    private bool busy;

    public TrainerAssistantForm(int ptId, int memberId)
    {
        this.memberId = memberId;
        session = new GeminiChatSession(UserSession.Role, UserSession.AccountID) { TrainerId = ptId };
        Text = "Trợ lý AI cho PT";
        StartPosition = FormStartPosition.CenterParent;
        Size = new Size(1020, 740);
        MinimumSize = new Size(680, 520);
        BackColor = PTUITheme.BgDark;
        ForeColor = PTUITheme.TextWhite;
        Font = PTUITheme.FontRegular;
        Padding = new Padding(12);
        AutoScaleMode = AutoScaleMode.Dpi;

        var tabs = new TabControl { Dock = DockStyle.Fill };
        PTUITheme.StyleReviewTabs(tabs);
        var summaryPage = new TabPage("Tóm tắt & Đề xuất") { BackColor = PTUITheme.CardBg };
        var refresh = ActionButton("Tóm tắt & Đề xuất", true);
        var controls = new FlowLayoutPanel { Dock = DockStyle.Bottom, AutoSize = true, Padding = new Padding(8) };
        controls.Controls.AddRange([refresh, shareSummary]);
        summary.ReadOnly = true;
        summaryPage.Controls.Add(summary);
        summaryPage.Controls.Add(controls);
        refresh.Click += async (_, _) => await LoadSummaryAsync();
        tabs.TabPages.Add(summaryPage);
        tabs.TabPages.Add(draftPage);
        Controls.Add(tabs);
        Shown += async (_, _) => await LoadSummaryAsync();
        FormClosed += (_, _) => lifetime.Cancel();
        Disposed += (_, _) => lifetime.Dispose();

        title.MaxLength = goal.MaxLength = 200;
        brief.MaxLength = 1200;
        brief.PlaceholderText = "Ví dụ: Tăng cơ 4 buổi/tuần, 45 phút/buổi, ưu tiên bài thân trên.";
        nutrition.PlaceholderText = "Dinh dưỡng";
        generate.Click += async (_, _) => await GenerateDraftAsync();
        save.Click += async (_, _) => await SaveAsync();
        RenderDraftPage();
    }

    private async Task LoadSummaryAsync() => await RunAsync(async token =>
    {
        try
        {
            var result = await session.SummarizeTrainerStudentAsync(memberId, shareSummary.Checked, token);
            if (!token.IsCancellationRequested)
            {
                summary.Text = result;
                draftPage.Enabled = true;
            }
        }
        catch (InvalidOperationException ex)
        {
            if (!token.IsCancellationRequested)
            {
                summary.Text = ex.Message;
                draftPage.Enabled = false;
                MessageBox.Show(this, ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
        }
    });

    private async Task GenerateDraftAsync()
    {
        if (!shareDraft.Checked || string.IsNullOrWhiteSpace(brief.Text))
        {
            MessageBox.Show(this, "Nhập yêu cầu và xác nhận trước khi gửi thông tin để tạo bản nháp.", Text);
            return;
        }
        if (editor != null && MessageBox.Show(this, "Thay bản nháp đang chỉnh bằng bản mới?", Text,
                MessageBoxButtons.YesNo) != DialogResult.Yes) return;
        await RunAsync(async token =>
        {
            var draft = await session.DraftTrainerPlanAsync(memberId, brief.Text.Trim(), token);
            token.ThrowIfCancellationRequested();
            var days = WorkoutTable.Read(draft.Content);
            if (days.Length == 0) throw new InvalidOperationException("Trợ lý chưa tạo được bảng bài tập hợp lệ.");
            // Detach reusable inputs before replacing the layout that currently owns them.
            foreach (Control input in new Control[] { brief, shareDraft, generate, title, goal, nutrition, save, editor! })
                if (input != null) input.Parent?.Controls.Remove(input);
            editor?.Dispose();
            editor = new WorkoutTableView(days, editable: true, ptTheme: true);
            title.Text = "Giáo án PT";
            goal.Text = brief.Text.Trim().Length <= 200 ? brief.Text.Trim() : "";
            nutrition.Text = draft.Nutrition;
            RenderDraftPage();
        });
    }

    private async Task SaveAsync()
    {
        if (editor?.TryRead(out var days) != true)
        {
            MessageBox.Show(this, "Kiểm tra số hiệp, mục tiêu từng hiệp và thời gian nghỉ.", Text);
            return;
        }
        await RunAsync(async token =>
        {
            await session.SaveTrainerPlanAsync(memberId, title.Text, goal.Text, WorkoutTable.Write(days), nutrition.Text, token);
            if (!token.IsCancellationRequested)
            {
                MessageBox.Show(this, "Đã lưu và thông báo cho hội viên.", Text);
                Close();
            }
        });
    }

    private async Task RunAsync(Func<CancellationToken, Task> action)
    {
        if (busy) return;
        busy = true;
        var token = lifetime.Token;
        UseWaitCursor = true;
        try { await action(token); }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { }
        catch (Exception ex)
        {
            if (!token.IsCancellationRequested)
            {
                string message = ex is InvalidOperationException ? ex.Message : "Chưa thực hiện được yêu cầu. Vui lòng thử lại.";
                System.Diagnostics.Debug.WriteLine(ex);
                MessageBox.Show(this, message, Text);
            }
        }
        finally
        {
            busy = false;
            if (!IsDisposed) UseWaitCursor = false;
        }
    }

    private void RenderDraftPage()
    {
        while (draftPage.Controls.Count > 0) draftPage.Controls[0].Dispose();
        draftPage.BackColor = PTUITheme.CardBg;
        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, Padding = new Padding(8) };
        void Row(Control control, SizeType mode, float value)
        {
            int index = layout.RowCount++;
            layout.RowStyles.Add(new RowStyle(mode, value));
            layout.Controls.Add(control, 0, index);
        }
        var inputBar = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true };
        inputBar.Controls.AddRange([generate, shareDraft]);
        Row(brief, editor == null ? SizeType.Percent : SizeType.Absolute, editor == null ? 100 : 68);
        Row(inputBar, SizeType.AutoSize, 0);
        if (editor != null)
        {
            title.PlaceholderText = "Tên giáo án";
            goal.PlaceholderText = "Mục tiêu";
            Row(title, SizeType.AutoSize, 0);
            Row(goal, SizeType.AutoSize, 0);
            Row(editor, SizeType.Percent, 100);
            Row(nutrition, SizeType.Absolute, 84);
            var footer = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true };
            footer.Controls.Add(save);
            Row(footer, SizeType.AutoSize, 0);
        }
        draftPage.Controls.Add(layout);
    }

    private static TextBox TextField(bool multiline) => new()
    {
        Dock = DockStyle.Fill, Multiline = multiline,
        ScrollBars = multiline ? ScrollBars.Vertical : ScrollBars.None,
        BackColor = PTUITheme.InputBg, ForeColor = PTUITheme.TextWhite, BorderStyle = BorderStyle.FixedSingle
    };

    private static Button ActionButton(string text, bool primary)
    {
        var button = new Button { Text = text, AutoSize = true };
        PTUITheme.StyleReviewButton(button, primary);
        return button;
    }
}

