using System;
using System.Drawing;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Linq;
using System.Windows.Forms;
using System.Windows.Forms.DataVisualization.Charting;
using QuanLyGym.BLL.Services;

namespace QuanLyGym.UI.Forms.Admin
{
    /// <summary>Báo cáo tổng hợp tài chính, đọc trực tiếp từ Memberships và EquipmentMaintenances.</summary>
    public sealed class ucAdminGeneralReport : UserControl
    {
        private readonly Color _blue = Color.FromArgb(37, 99, 235);
        private readonly Color _red = Color.FromArgb(220, 38, 38);
        private readonly Color _amber = Color.FromArgb(217, 119, 6);
        private readonly Color _green = Color.FromArgb(22, 163, 74);
        private readonly Color _surface = Color.White;
        private readonly Color _surface2 = Color.FromArgb(248, 250, 252);
        private readonly Color _muted = Color.FromArgb(100, 116, 139);
        private readonly Color _textMain = Color.FromArgb(15, 23, 42);
        private readonly Color _border = Color.FromArgb(226, 232, 240);
        private readonly TableLayoutPanel _root = new();
        private readonly NumericUpDown _year = new();
        private readonly ComboBox _month = new();
        private readonly ComboBox _branch = new();
        private readonly Dictionary<int, string> _branches = new();
        private readonly Label _lblPackage = new();
        private readonly Label _lblMaintenance = new();
        private readonly Label _lblStaffSalary = new();
        private readonly Label _lblNet = new();
        private readonly Chart _chart = new();
        private readonly DataGridView _grid = new();
        private bool _isInitializing = true;

        public ucAdminGeneralReport()
        {
            Dock = DockStyle.Fill; BackColor = Color.FromArgb(244, 246, 250); Padding = new Padding(22, 18, 22, 12);
            BuildLayout(); LoadBranches(); _isInitializing = false; LoadReport(DateTime.Now.Year, null, null);
        }

        private void BuildLayout()
        {
            _root.Dock = DockStyle.Fill; _root.ColumnCount = 1; _root.RowCount = 5;
            _root.RowStyles.Add(new RowStyle(SizeType.Absolute, 72)); _root.RowStyles.Add(new RowStyle(SizeType.Absolute, 86));
            _root.RowStyles.Add(new RowStyle(SizeType.Absolute, 112)); _root.RowStyles.Add(new RowStyle(SizeType.Absolute, 330)); _root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            Controls.Add(_root);

            var header = new Panel { Dock = DockStyle.Fill };
            var title = new Label { Text = "◉  BÁO CÁO DOANH THU", Font = new Font("Segoe UI", 19, FontStyle.Bold), ForeColor = _textMain, AutoSize = true, Location = new Point(0, 2) };
            var sub = new Label { Text = "Tổng hợp doanh thu gói tập, chi phí bảo trì và lương nhân viên theo dữ liệu thực tế", ForeColor = _muted, AutoSize = true, Location = new Point(2, 37) };
            var export = new Button { Text = "📊  Xuất Excel", Width = 125, Height = 34, Anchor = AnchorStyles.Top | AnchorStyles.Right, BackColor = _green, ForeColor = Color.White, FlatStyle = FlatStyle.Flat, Location = new Point(Width - 145, 8) };
            export.FlatAppearance.BorderSize = 0;
            export.Click += (_, _) => ExportReport(); header.Resize += (_, _) => export.Left = header.ClientSize.Width - export.Width - 8;
            header.Controls.Add(title); header.Controls.Add(sub); header.Controls.Add(export); _root.Controls.Add(header, 0, 0);

            var filters = new FlowLayoutPanel { Dock = DockStyle.Fill, BackColor = _surface, Padding = new Padding(14, 14, 8, 10), WrapContents = false };
            filters.Controls.Add(new Label { Text = "Năm thống kê", AutoSize = true, ForeColor = _muted, Padding = new Padding(0, 7, 5, 0) });
            _year.Minimum = 2020; _year.Maximum = 2100; _year.Value = DateTime.Now.Year; _year.Width = 90; _year.BackColor = Color.White; _year.ForeColor = _textMain; filters.Controls.Add(_year);
            filters.Controls.Add(new Label { Text = "Tháng", AutoSize = true, ForeColor = _muted, Padding = new Padding(18, 7, 5, 0) });
            ConfigureCombo(_month, 145); _month.Items.Add("-- Cả năm --"); for (int i = 1; i <= 12; i++) _month.Items.Add($"Tháng {i}"); _month.SelectedIndex = 0; filters.Controls.Add(_month);
            filters.Controls.Add(new Label { Text = "Chi nhánh", AutoSize = true, ForeColor = _muted, Padding = new Padding(18, 7, 5, 0) });
            ConfigureCombo(_branch, 190); filters.Controls.Add(_branch);
            var btn = new Button { Text = "🔎  Lọc dữ liệu", Width = 145, Height = 30, BackColor = _blue, ForeColor = Color.White, FlatStyle = FlatStyle.Flat, Margin = new Padding(20, 0, 0, 0) };
            btn.FlatAppearance.BorderSize = 0;
            btn.Click += (_, _) => ReloadFromDatabase();
            _year.ValueChanged += (_, _) => { if (!_isInitializing) ReloadFromDatabase(); };
            _month.SelectedIndexChanged += (_, _) => { if (!_isInitializing) ReloadFromDatabase(); };
            _branch.SelectedIndexChanged += (_, _) => { if (!_isInitializing) ReloadFromDatabase(); };
            filters.Controls.Add(btn);
            _root.Controls.Add(filters, 0, 1);

            var cards = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 4, RowCount = 1, Padding = new Padding(0, 12, 0, 12), BackColor = Color.FromArgb(244, 246, 250) }; for (int i = 0; i < 4; i++) cards.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25f));
            cards.Controls.Add(Card("THU GÓI TẬP", _lblPackage, _blue), 0, 0); cards.Controls.Add(Card("CHI PHÍ BẢO TRÌ", _lblMaintenance, _red), 1, 0); cards.Controls.Add(Card("CHI PHÍ LƯƠNG NV", _lblStaffSalary, _amber), 2, 0); cards.Controls.Add(Card("TỔNG THU RÒNG", _lblNet, _green), 3, 0); _root.Controls.Add(cards, 0, 2);

            var chartPanel = new Panel { Dock = DockStyle.Fill, BackColor = _surface, Padding = new Padding(16, 10, 16, 8) }; chartPanel.Controls.Add(_chart); _chart.Dock = DockStyle.Fill; _chart.BackColor = _surface; _chart.ChartAreas.Add(new ChartArea("main") { BackColor = _surface }); _chart.Legends.Add(new Legend { Docking = Docking.Top, Alignment = StringAlignment.Center, ForeColor = Color.FromArgb(51, 65, 85), BackColor = _surface }); _chart.Titles.Add(new Title("BIỂU ĐỒ THU – CHI THEO THÁNG", Docking.Top, new Font("Segoe UI", 10, FontStyle.Bold), _textMain)); _root.Controls.Add(chartPanel, 0, 3);
            var detail = new Panel { Dock = DockStyle.Fill, BackColor = _surface, Padding = new Padding(16, 8, 16, 0) }; var detailTitle = new Label { Text = "▤  LỊCH SỬ THU – CHI", Dock = DockStyle.Top, Height = 32, ForeColor = _textMain, Font = new Font("Segoe UI", 11, FontStyle.Bold), Padding = new Padding(0, 2, 0, 0) }; detail.Controls.Add(_grid); detail.Controls.Add(detailTitle); _grid.Dock = DockStyle.Fill; ConfigureGrid(); _grid.CellContentClick += GridCellContentClick; _root.Controls.Add(detail, 0, 4);
        }

        private Panel Card(string caption, Label value, Color accent)
        {
            var p = new Panel { Dock = DockStyle.Fill, BackColor = _surface, Margin = new Padding(0, 0, 10, 0), Padding = new Padding(14, 9, 8, 5) }; p.Paint += (_, e) => { using var pen = new Pen(accent, 3); e.Graphics.DrawLine(pen, 0, 0, 0, p.Height); };
            p.Controls.Add(new Label { Text = caption, ForeColor = _muted, Font = new Font("Segoe UI", 8.5f, FontStyle.Bold), AutoSize = true, Location = new Point(12, 10) }); value.Font = new Font("Segoe UI", 16, FontStyle.Bold); value.ForeColor = accent; value.AutoSize = true; value.Location = new Point(12, 32); p.Controls.Add(value); return p;
        }

        private static void ConfigureCombo(ComboBox combo, int width)
        {
            combo.DropDownStyle = ComboBoxStyle.DropDownList; combo.Width = width; combo.Height = 30; combo.BackColor = Color.White; combo.ForeColor = Color.FromArgb(15, 23, 42); combo.FlatStyle = FlatStyle.Flat;
        }

        private void LoadBranches()
        {
            try
            {
                _branch.Items.Clear(); _branches.Clear(); _branch.Items.Add("-- Tất cả chi nhánh --");
                foreach (var b in RevenueService.Instance.GetBranchOptions()) { _branches[b.Key] = b.Value; _branch.Items.Add(b.Value); }
                _branch.SelectedIndex = 0;
            }
            catch { if (_branch.Items.Count == 0) _branch.Items.Add("-- Tất cả chi nhánh --"); _branch.SelectedIndex = 0; }
        }

        private int? SelectedBranchId() => _branch.SelectedIndex <= 0 ? null : _branches.Keys.ElementAtOrDefault(_branch.SelectedIndex - 1);

        private void ConfigureGrid()
        {
            _grid.BackgroundColor = _surface; _grid.BorderStyle = BorderStyle.None; _grid.AllowUserToAddRows = false; _grid.ReadOnly = true; _grid.RowHeadersVisible = false; _grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill; _grid.EnableHeadersVisualStyles = false; _grid.ColumnHeadersDefaultCellStyle = new DataGridViewCellStyle { BackColor = _surface2, ForeColor = _muted, SelectionBackColor = _surface2, SelectionForeColor = _muted, Font = new Font("Segoe UI", 8, FontStyle.Bold) }; _grid.DefaultCellStyle = new DataGridViewCellStyle { BackColor = _surface, ForeColor = _textMain, SelectionBackColor = Color.FromArgb(239, 246, 255), SelectionForeColor = _textMain }; _grid.GridColor = _border; _grid.Columns.Add("Date", "THỜI GIAN"); _grid.Columns.Add("Source", "NGUỒN"); _grid.Columns.Add("Code", "MÃ CHỨNG TỪ"); _grid.Columns.Add("Customer", "KHÁCH HÀNG / THIẾT BỊ"); _grid.Columns.Add("Branch", "CHI NHÁNH"); _grid.Columns.Add("Description", "DIỄN GIẢI"); _grid.Columns.Add("Amount", "SỐ TIỀN"); _grid.Columns["Amount"]!.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight; _grid.Columns["Amount"]!.HeaderCell.Style.Alignment = DataGridViewContentAlignment.MiddleRight; _grid.Columns.Add("Status", "TRẠNG THÁI"); _grid.Columns.Add(new DataGridViewButtonColumn { Name = "Detail", HeaderText = "CHI TIẾT", Text = "Xem", UseColumnTextForButtonValue = true, AutoSizeMode = DataGridViewAutoSizeColumnMode.None, Width = 65 });
        }

        public void ReloadFromDatabase() => LoadReport((int)_year.Value, _month.SelectedIndex == 0 ? null : _month.SelectedIndex, SelectedBranchId());

        private void ExportReport()
        {
            using var form = new Form
            {
                Text = "Tùy chọn xuất báo cáo doanh thu",
                Size = new Size(400, 255),
                StartPosition = FormStartPosition.CenterParent,
                FormBorderStyle = FormBorderStyle.FixedDialog,
                MaximizeBox = false,
                MinimizeBox = false,
                BackColor = _surface,
                ForeColor = _textMain
            };

            var lblYear = new Label { Text = "Năm thống kê:", AutoSize = true, ForeColor = _muted, Location = new Point(24, 24) };
            var numYear = new NumericUpDown { Minimum = 2020, Maximum = 2100, Value = _year.Value, Width = 210, Location = new Point(150, 20), BackColor = Color.White, ForeColor = _textMain };

            var lblMonth = new Label { Text = "Tháng:", AutoSize = true, ForeColor = _muted, Location = new Point(24, 66) };
            var cboMonth = new ComboBox { Location = new Point(150, 62) };
            ConfigureCombo(cboMonth, 210);
            foreach (var item in _month.Items) cboMonth.Items.Add(item);
            cboMonth.SelectedIndex = _month.SelectedIndex;

            var lblBranch = new Label { Text = "Chi nhánh:", AutoSize = true, ForeColor = _muted, Location = new Point(24, 108) };
            var cboBranch = new ComboBox { Location = new Point(150, 104) };
            ConfigureCombo(cboBranch, 210);
            foreach (var item in _branch.Items) cboBranch.Items.Add(item);
            cboBranch.SelectedIndex = _branch.SelectedIndex;

            var btnExport = new Button { Text = "Xuất báo cáo", Width = 120, Height = 34, BackColor = _green, ForeColor = Color.White, FlatStyle = FlatStyle.Flat, Location = new Point(115, 162), DialogResult = DialogResult.OK };
            var btnCancel = new Button { Text = "Hủy", Width = 90, Height = 34, BackColor = _surface2, ForeColor = _textMain, FlatStyle = FlatStyle.Flat, Location = new Point(245, 162), DialogResult = DialogResult.Cancel };
            btnCancel.FlatAppearance.BorderColor = Color.FromArgb(203, 213, 225);

            form.Controls.AddRange(new Control[] { lblYear, numYear, lblMonth, cboMonth, lblBranch, cboBranch, btnExport, btnCancel });
            form.AcceptButton = btnExport;
            form.CancelButton = btnCancel;

            if (form.ShowDialog(FindForm()) != DialogResult.OK) return;

            int exportYear = (int)numYear.Value;
            int? exportMonth = cboMonth.SelectedIndex <= 0 ? null : cboMonth.SelectedIndex;
            int? exportBranchId = cboBranch.SelectedIndex <= 0 ? null : _branches.Keys.ElementAtOrDefault(cboBranch.SelectedIndex - 1);

            using var dialog = new SaveFileDialog { Filter = "Excel (*.xls)|*.xls", FileName = $"BaoCao_TongHop_TitanGym_{exportYear}{(exportMonth.HasValue ? $"_T{exportMonth.Value:D2}" : "")}_{DateTime.Now:yyyyMMdd_HHmm}.xls" };
            if (dialog.ShowDialog(FindForm()) != DialogResult.OK) return;
            try
            {
                File.WriteAllText(dialog.FileName, RevenueService.Instance.GenerateRevenueOnlyExcelHtml(exportYear, exportMonth, exportBranchId), Encoding.UTF8);
                MessageBox.Show("Đã xuất báo cáo doanh thu.", "Báo cáo", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (Exception ex) { MessageBox.Show($"Không thể xuất báo cáo: {ex.Message}", "Báo cáo", MessageBoxButtons.OK, MessageBoxIcon.Error); }
        }

        private void LoadReport(int year, int? month, int? branchId)
        {
            try
            {
                var data = RevenueService.Instance.GetGeneralReportData(year, month, branchId);
                _lblPackage.Text = $"+{data.PackageTotal:N0} ₫"; _lblMaintenance.Text = $"-{data.MaintenanceCost:N0} ₫"; _lblStaffSalary.Text = $"-{data.StaffSalaryCost:N0} ₫"; _lblNet.Text = $"{data.NetTotal:N0} ₫";
                _lblNet.ForeColor = data.NetTotal < 0 ? _red : _green;
                DrawChart(data.MonthlySeries, month);
                _grid.Rows.Clear();
                foreach (var r in data.Rows)
                {
                    int idx = _grid.Rows.Add(r.Date, r.Source, r.Code, r.Customer, r.Branch, r.Description, r.Amount, r.Status, "Xem");
                    var amountCell = _grid.Rows[idx].Cells["Amount"];
                    amountCell.Style.ForeColor = r.Amount.StartsWith("-") ? _red : _green;
                    amountCell.Style.Font = new Font("Segoe UI", 9f, FontStyle.Bold);
                }
            }
            catch (Exception ex) { System.Diagnostics.Debug.WriteLine($"[GeneralReport] {ex.Message}"); }
        }

        private void DrawChart(List<(int Month, decimal Revenue, decimal Cost, decimal StaffSalary)> monthlySeries, int? selectedMonth)
        {
            _chart.Series.Clear(); var a = _chart.ChartAreas["main"]; a.AxisX.Interval = 1; a.AxisX.MajorGrid.Enabled = false; a.AxisX.LabelStyle.ForeColor = _muted; a.AxisX.LineColor = _border; a.AxisY.LabelStyle.ForeColor = _muted; a.AxisY.LineColor = _border; a.AxisY.MajorGrid.LineColor = Color.FromArgb(226, 232, 240); a.AxisY.LabelStyle.Format = "N0"; a.AxisY.Title = "Triệu VNĐ"; a.AxisY.TitleForeColor = _muted;
            var package = new Series("Thu Gói tập") { ChartType = SeriesChartType.Column, Color = _blue };
            var maint = new Series("Chi Bảo trì") { ChartType = SeriesChartType.Column, Color = _red };
            var salary = new Series("Chi Lương NV") { ChartType = SeriesChartType.Column, Color = _amber };
            var net = new Series("Thu ròng") { ChartType = SeriesChartType.Line, Color = _green, BorderWidth = 3, MarkerStyle = MarkerStyle.Circle, MarkerSize = 7 };
            package.IsXValueIndexed = true; maint.IsXValueIndexed = true; salary.IsXValueIndexed = true; net.IsXValueIndexed = true;
            foreach (var item in monthlySeries)
            {
                decimal netVal = item.Revenue - item.Cost - item.StaffSalary;
                int pIndex = package.Points.AddXY($"T{item.Month}", item.Revenue / 1000000m);
                int cIndex = maint.Points.AddXY($"T{item.Month}", item.Cost / 1000000m);
                int sIndex = salary.Points.AddXY($"T{item.Month}", item.StaffSalary / 1000000m);
                int nIndex = net.Points.AddXY($"T{item.Month}", netVal / 1000000m);
                package.Points[pIndex].ToolTip = $"Tháng {item.Month}\nThu gói tập: {item.Revenue:N0} ₫";
                maint.Points[cIndex].ToolTip = $"Tháng {item.Month}\nChi bảo trì: {item.Cost:N0} ₫";
                salary.Points[sIndex].ToolTip = $"Tháng {item.Month}\nChi lương NV: {item.StaffSalary:N0} ₫";
                net.Points[nIndex].ToolTip = $"Tháng {item.Month}\nThu ròng: {netVal:N0} ₫";

                if (selectedMonth.HasValue && item.Month != selectedMonth.Value)
                {
                    package.Points[pIndex].Color = Color.FromArgb(65, _blue);
                    maint.Points[cIndex].Color = Color.FromArgb(65, _red);
                    salary.Points[sIndex].Color = Color.FromArgb(65, _amber);
                }
                else if (selectedMonth.HasValue && item.Month == selectedMonth.Value)
                {
                    package.Points[pIndex].BorderColor = Color.FromArgb(15, 23, 42); package.Points[pIndex].BorderWidth = 2;
                    maint.Points[cIndex].BorderColor = Color.FromArgb(15, 23, 42); maint.Points[cIndex].BorderWidth = 2;
                    salary.Points[sIndex].BorderColor = Color.FromArgb(15, 23, 42); salary.Points[sIndex].BorderWidth = 2;
                    net.Points[nIndex].MarkerSize = 10;
                }
            }
            _chart.Series.Add(package); _chart.Series.Add(maint); _chart.Series.Add(salary); _chart.Series.Add(net);
        }

        private void GridCellContentClick(object? sender, DataGridViewCellEventArgs e)
        {
            if (e.RowIndex < 0 || e.ColumnIndex != _grid.Columns["Detail"].Index) return;
            var row = _grid.Rows[e.RowIndex];
            string Cell(string key) => Convert.ToString(row.Cells[key].Value) ?? string.Empty;
            MessageBox.Show($"Nguồn: {Cell("Source")}\nMã chứng từ: {Cell("Code")}\nKhách hàng/thiết bị: {Cell("Customer")}\nChi nhánh: {Cell("Branch")}\nDiễn giải: {Cell("Description")}\nSố tiền: {Cell("Amount")}\nTrạng thái: {Cell("Status")}", "Chi tiết thu – chi", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
    }
}
