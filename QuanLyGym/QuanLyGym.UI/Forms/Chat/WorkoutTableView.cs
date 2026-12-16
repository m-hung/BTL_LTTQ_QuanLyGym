using QuanLyGym.BLL.Services;
using QuanLyGym.UI.Forms.PT;

namespace QuanLyGym.UI.Forms.Chat;

internal sealed class WorkoutTableView : TabControl
{
    private static readonly string[] Captions = ["Bài tập", "Hiệp", "Chi tiết từng hiệp", "Nghỉ giữa hiệp (giây)", "Ghi chú"];
    private static readonly float[] Widths = [27, 8, 26, 15, 24];

    public WorkoutTableView(WorkoutDay[] days, bool editable, bool ptTheme = false)
    {
        Dock = DockStyle.Fill;
        if (ptTheme) PTUITheme.StyleReviewTabs(this);
        foreach (var day in days)
        {
            var grid = new DataGridView
            {
                Dock = DockStyle.Fill, ReadOnly = !editable, AllowUserToAddRows = false,
                AllowUserToDeleteRows = false, RowHeadersVisible = false, MultiSelect = false,
                BackgroundColor = Color.White, BorderStyle = BorderStyle.None,
                AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
                AutoSizeRowsMode = DataGridViewAutoSizeRowsMode.AllCells,
                EditMode = DataGridViewEditMode.EditOnKeystrokeOrF2
            };
            if (ptTheme) PTUITheme.StyleReviewGrid(grid);
            grid.DefaultCellStyle.WrapMode = DataGridViewTriState.True;
            for (int i = 0; i < Captions.Length; i++)
                grid.Columns.Add(new DataGridViewTextBoxColumn
                {
                    HeaderText = Captions[i], FillWeight = Widths[i],
                    SortMode = DataGridViewColumnSortMode.NotSortable
                });

            foreach (var exercise in day.Exercises)
            {
                int row = grid.Rows.Add(exercise.Name, exercise.Sets.ToString(),
                    editable ? exercise.Reps : WorkoutTable.DescribeSets(exercise),
                    exercise.RestSeconds.ToString(), exercise.Note ?? "");
                grid.Rows[row].Tag = WorkoutTable.HasExactTargets(exercise);
            }
            var page = new TabPage(day.Title);
            if (ptTheme) page.BackColor = PTUITheme.CardBg;
            if (editable)
            {
                var guide = new Label
                {
                    Dock = DockStyle.Top, Height = 30,
                    Text = "Nhập mục tiêu theo hiệp, ví dụ 10 lần; 10 lần; 8 lần cho 3 hiệp."
                };
                page.Controls.Add(grid);
                if (ptTheme)
                {
                    guide.BackColor = PTUITheme.InputBg;
                    guide.ForeColor = PTUITheme.TextMuted;
                    guide.Font = PTUITheme.FontSub;
                    guide.Padding = new Padding(8, 4, 0, 0);
                }
                page.Controls.Add(guide);
            }
            else
            {
                page.Controls.Add(grid);
            }
            TabPages.Add(page);
        }
    }

    public bool TryRead(out WorkoutDay[] days)
    {
        days = [];
        var result = new List<WorkoutDay>();
        foreach (TabPage tab in TabPages)
        {
            var grid = (DataGridView)tab.Controls[0];
            if (!grid.EndEdit()) return false;
            var exercises = new List<WorkoutExercise>();
            foreach (DataGridViewRow row in grid.Rows)
            {
                string Value(int index) => Convert.ToString(row.Cells[index].Value)?.Trim() ?? "";
                if (!int.TryParse(Value(1), out int sets) || !int.TryParse(Value(3), out int rest)) return false;
                var exercise = new WorkoutExercise(Value(0), sets, Value(2), rest, Value(4));
                if ((row.Tag is true || exercise.Reps.Contains(';')) && !WorkoutTable.HasExactTargets(exercise)) return false;
                if (!WorkoutTable.ValidExercise(exercise)) return false;
                exercises.Add(exercise);
            }
            result.Add(new WorkoutDay(tab.Text, exercises.ToArray()));
        }
        days = result.ToArray();
        return WorkoutTable.IsValid(days);
    }
}
