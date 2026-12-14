using System;
using System.Drawing;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Linq;
using System.Windows.Forms;
using System.Windows.Forms.DataVisualization.Charting;
using Microsoft.EntityFrameworkCore;
using QuanLyGym.BLL.Services;
using QuanLyGym.DAL;

namespace QuanLyGym.UI.Forms.Admin
{
    /// <summary>Báo cáo tổng hợp tài chính, đọc trực tiếp từ Memberships và EquipmentMaintenances.</summary>
    public sealed class ucAdminGeneralReport : UserControl
    {
        private readonly Color _blue = Color.FromArgb(37, 99, 235);
        private readonly Color _cyan = Color.FromArgb(6, 182, 212);
        private readonly Color _red = Color.FromArgb(239, 68, 68);
        private readonly Color _green = Color.FromArgb(22, 145, 92);
        private readonly Color _surface = Color.FromArgb(24, 24, 27);
        private readonly Color _surface2 = Color.FromArgb(28, 28, 32);
        private readonly Color _muted = Color.FromArgb(161, 161, 170);
        private readonly TableLayoutPanel _root = new();
        private readonly NumericUpDown _year = new();
        private readonly ComboBox _month = new();
        private readonly ComboBox _branch = new();
        private readonly Dictionary<int, string> _branches = new();
        private readonly Label _lblPackage = new();
        private readonly Label _lblShop = new();
        private readonly Label _lblMaintenance = new();
        private readonly Label _lblNet = new();
        private readonly Chart _chart = new();
        private readonly DataGridView _grid = new();

        public ucAdminGeneralReport()
        {
            Dock = DockStyle.Fill; BackColor = Color.FromArgb(10, 10, 12); Padding = new Padding(22, 18, 22, 12);
            BuildLayout(); LoadBranches(); LoadReport(DateTime.Now.Year, null, null);
        }

        private void BuildLayout()
        {
            _root.Dock = DockStyle.Fill; _root.ColumnCount = 1; _root.RowCount = 5;
            _root.RowStyles.Add(new RowStyle(SizeType.Absolute, 72)); _root.RowStyles.Add(new RowStyle(SizeType.Absolute, 86));
            _root.RowStyles.Add(new RowStyle(SizeType.Absolute, 112)); _root.RowStyles.Add(new RowStyle(SizeType.Absolute, 330)); _root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            Controls.Add(_root);

            var header = new Panel { Dock = DockStyle.Fill };
            var title = new Label { Text = "◉  BÁO CÁO DOANH THU", Font = new Font("Segoe UI", 19, FontStyle.Bold), ForeColor = Color.White, AutoSize = true, Location = new Point(0, 2) };
            var sub = new Label { Text = "Tổng hợp doanh thu gói tập và chi phí bảo trì theo dữ liệu thực tế", ForeColor = _muted, AutoSize = true, Location = new Point(2, 37) };
            var export = new Button { Text = "📊  Xuất Excel", Width = 125, Height = 34, Anchor = AnchorStyles.Top | AnchorStyles.Right, BackColor = _green, ForeColor = Color.White, FlatStyle = FlatStyle.Flat, Location = new Point(Width - 145, 8) };
            export.Click += (_, _) => ExportReport(); header.Resize += (_, _) => export.Left = header.ClientSize.Width - export.Width - 8;
            header.Controls.Add(title); header.Controls.Add(sub); header.Controls.Add(export); _root.Controls.Add(header, 0, 0);

            var filters = new FlowLayoutPanel { Dock = DockStyle.Fill, BackColor = _surface, Padding = new Padding(14, 14, 8, 10), WrapContents = false };
            filters.Controls.Add(new Label { Text = "Năm thống kê", AutoSize = true, ForeColor = _muted, Padding = new Padding(0, 7, 5, 0) });
            _year.Minimum = 2020; _year.Maximum = 2100; _year.Value = DateTime.Now.Year; _year.Width = 90; _year.BackColor = Color.FromArgb(39, 39, 42); _year.ForeColor = Color.White; filters.Controls.Add(_year);
            filters.Controls.Add(new Label { Text = "Tháng", AutoSize = true, ForeColor = _muted, Padding = new Padding(18, 7, 5, 0) });
            ConfigureCombo(_month, 145); _month.Items.Add("-- Cả năm --"); for (int i = 1; i <= 12; i++) _month.Items.Add($"Tháng {i}"); _month.SelectedIndex = 0; filters.Controls.Add(_month);
            filters.Controls.Add(new Label { Text = "Chi nhánh", AutoSize = true, ForeColor = _muted, Padding = new Padding(18, 7, 5, 0) });
            ConfigureCombo(_branch, 190); filters.Controls.Add(_branch);
            var btn = new Button { Text = "🔎  Lọc dữ liệu", Width = 145, Height = 30, BackColor = _blue, ForeColor = Color.White, FlatStyle = FlatStyle.Flat, Margin = new Padding(20, 0, 0, 0) }; btn.Click += (_, _) => LoadReport((int)_year.Value, _month.SelectedIndex == 0 ? null : _month.SelectedIndex, SelectedBranchId()); filters.Controls.Add(btn);
            _root.Controls.Add(filters, 0, 1);

            var cards = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 4, RowCount = 1, Padding = new Padding(0, 12, 0, 12), BackColor = Color.FromArgb(10, 10, 12) }; for (int i = 0; i < 4; i++) cards.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25));
            cards.Controls.Add(Card("THU GÓI TẬP", _lblPackage, _blue), 0, 0); cards.Controls.Add(Card("THU SHOP / POS", _lblShop, _cyan), 1, 0); cards.Controls.Add(Card("CHI PHÍ BẢO TRÌ", _lblMaintenance, _red), 2, 0); cards.Controls.Add(Card("TỔNG THU RÒNG", _lblNet, _green), 3, 0); _root.Controls.Add(cards, 0, 2);

            var chartPanel = new Panel { Dock = DockStyle.Fill, BackColor = _surface, Padding = new Padding(16, 10, 16, 8) }; chartPanel.Controls.Add(_chart); _chart.Dock = DockStyle.Fill; _chart.BackColor = _surface; _chart.ChartAreas.Add(new ChartArea("main") { BackColor = _surface }); _chart.Legends.Add(new Legend { Docking = Docking.Top, Alignment = StringAlignment.Center, ForeColor = Color.White, BackColor = _surface }); _chart.Titles.Add(new Title("BIỂU ĐỒ THU – CHI THEO THÁNG", Docking.Top, new Font("Segoe UI", 10, FontStyle.Bold), Color.White)); _root.Controls.Add(chartPanel, 0, 3);
            var detail = new Panel { Dock = DockStyle.Fill, BackColor = _surface, Padding = new Padding(16, 8, 16, 0) }; var detailTitle = new Label { Text = "▤  LỊCH SỬ THU – CHI", Dock = DockStyle.Top, Height = 32, ForeColor = Color.White, Font = new Font("Segoe UI", 11, FontStyle.Bold), Padding = new Padding(0, 2, 0, 0) }; detail.Controls.Add(_grid); detail.Controls.Add(detailTitle); _grid.Dock = DockStyle.Fill; ConfigureGrid(); _grid.CellContentClick += GridCellContentClick; _root.Controls.Add(detail, 0, 4);
        }

        private Panel Card(string caption, Label value, Color accent)
        {
            var p = new Panel { Dock = DockStyle.Fill, BackColor = _surface, Margin = new Padding(0, 0, 10, 0), Padding = new Padding(14, 9, 8, 5) }; p.Paint += (_, e) => { using var pen = new Pen(accent, 3); e.Graphics.DrawLine(pen, 0, 0, 0, p.Height); };
            p.Controls.Add(new Label { Text = caption, ForeColor = _muted, Font = new Font("Segoe UI", 8.5f, FontStyle.Bold), AutoSize = true, Location = new Point(12, 10) }); value.Font = new Font("Segoe UI", 16, FontStyle.Bold); value.ForeColor = accent; value.AutoSize = true; value.Location = new Point(12, 32); p.Controls.Add(value); return p;
        }

        private static void ConfigureCombo(ComboBox combo, int width)
        {
            combo.DropDownStyle = ComboBoxStyle.DropDownList; combo.Width = width; combo.Height = 30; combo.BackColor = Color.FromArgb(39, 39, 42); combo.ForeColor = Color.White; combo.FlatStyle = FlatStyle.Flat;
        }

        private void LoadBranches()
        {
            try
            {
                using var db = new AppDbContext(); _branch.Items.Clear(); _branches.Clear(); _branch.Items.Add("-- Tất cả chi nhánh --");
                foreach (var b in db.Branches.AsNoTracking().OrderBy(x => x.BranchName)) { _branches[b.BranchID] = b.BranchName; _branch.Items.Add(b.BranchName); }
                _branch.SelectedIndex = 0;
            }
            catch { if (_branch.Items.Count == 0) _branch.Items.Add("-- Tất cả chi nhánh --"); _branch.SelectedIndex = 0; }
        }

        private int? SelectedBranchId() => _branch.SelectedIndex <= 0 ? null : _branches.Keys.ElementAtOrDefault(_branch.SelectedIndex - 1);

        private void ConfigureGrid()
        {
            _grid.BackgroundColor = _surface; _grid.BorderStyle = BorderStyle.None; _grid.AllowUserToAddRows = false; _grid.ReadOnly = true; _grid.RowHeadersVisible = false; _grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill; _grid.EnableHeadersVisualStyles = false; _grid.ColumnHeadersDefaultCellStyle = new DataGridViewCellStyle { BackColor = _surface2, ForeColor = _muted, Font = new Font("Segoe UI", 8, FontStyle.Bold) }; _grid.DefaultCellStyle = new DataGridViewCellStyle { BackColor = _surface, ForeColor = Color.White, SelectionBackColor = Color.FromArgb(39, 39, 42), SelectionForeColor = Color.White }; _grid.GridColor = Color.FromArgb(45, 45, 50); _grid.Columns.Add("Date", "THỜI GIAN"); _grid.Columns.Add("Source", "NGUỒN"); _grid.Columns.Add("Code", "MÃ CHỨNG TỪ"); _grid.Columns.Add("Customer", "KHÁCH HÀNG / THIẾT BỊ"); _grid.Columns.Add("Branch", "CHI NHÁNH"); _grid.Columns.Add("Description", "DIỄN GIẢI"); _grid.Columns.Add("Amount", "SỐ TIỀN"); _grid.Columns.Add("Status", "TRẠNG THÁI"); _grid.Columns.Add(new DataGridViewButtonColumn { Name = "Detail", HeaderText = "CHI TIẾT", Text = "Xem", UseColumnTextForButtonValue = true, AutoSizeMode = DataGridViewAutoSizeColumnMode.None, Width = 65 });
        }

        public void ReloadFromDatabase() => LoadReport((int)_year.Value, _month.SelectedIndex == 0 ? null : _month.SelectedIndex, SelectedBranchId());

        private void ExportReport()
        {
            using var dialog = new SaveFileDialog { Filter = "Excel (*.xls)|*.xls", FileName = $"BaoCao_TongHop_GymFit_{DateTime.Now:yyyyMMdd_HHmm}.xls" };
            if (dialog.ShowDialog(FindForm()) != DialogResult.OK) return;
            try { File.WriteAllText(dialog.FileName, RevenueService.Instance.GenerateRevenueOnlyExcelHtml((int)_year.Value), Encoding.UTF8); MessageBox.Show("Đã xuất báo cáo doanh thu.", "Báo cáo", MessageBoxButtons.OK, MessageBoxIcon.Information); }
            catch (Exception ex) { MessageBox.Show($"Không thể xuất báo cáo: {ex.Message}", "Báo cáo", MessageBoxButtons.OK, MessageBoxIcon.Error); }
        }

        private void LoadReport(int year, int? month, int? branchId)
        {
            try
            {
                using var db = new AppDbContext();
                var memberships = db.Memberships.AsNoTracking().Include(x => x.Member).Include(x => x.Package).Include(x => x.Branch).Where(x => x.RegisterDate.Year == year && (!month.HasValue || x.RegisterDate.Month == month.Value) && (!branchId.HasValue || x.BranchID == branchId.Value)).ToList();
                var maintenance = db.EquipmentMaintenances.AsNoTracking().Include(x => x.Equipment).ThenInclude(x => x!.Room).ThenInclude(x => x!.Branch).Where(x => x.MaintenanceDate.Year == year && (!month.HasValue || x.MaintenanceDate.Month == month.Value) && (!branchId.HasValue || (x.Equipment != null && x.Equipment.Room != null && x.Equipment.Room.BranchID == branchId.Value))).OrderByDescending(x => x.MaintenanceDate).ToList();
                decimal packageTotal = memberships.Sum(x => x.PriceAtPurchase > 0 ? x.PriceAtPurchase : x.Price), cost = maintenance.Sum(x => x.Cost), net = packageTotal - cost;
                _lblPackage.Text = $"+{packageTotal:N0} ₫"; _lblShop.Text = "+0 ₫"; _lblMaintenance.Text = $"-{cost:N0} ₫"; _lblNet.Text = $"{net:N0} ₫";
                DrawChart(db, year, branchId); _grid.Rows.Clear(); foreach (var x in memberships.OrderByDescending(x => x.RegisterDate)) _grid.Rows.Add(x.RegisterDate.ToString("dd/MM/yyyy"), "Gói tập", $"#{x.MembershipID:D5}", x.Member?.FullName ?? "Hội viên", x.Branch?.BranchName ?? "Chưa phân chi nhánh", $"Đăng ký {x.Package?.PackageName ?? "gói tập"}", $"+{(x.PriceAtPurchase > 0 ? x.PriceAtPurchase : x.Price):N0} ₫", "Thành công", "Xem"); foreach (var x in maintenance) _grid.Rows.Add(x.MaintenanceDate.ToString("dd/MM/yyyy"), "Bảo trì", $"#MT-{x.MaintenanceID:D4}", x.Equipment?.EquipmentName ?? "Thiết bị", x.Equipment?.Room?.Branch?.BranchName ?? "Chưa phân chi nhánh", x.Description, $"-{x.Cost:N0} ₫", x.Status, "Xem");
            }
            catch (Exception ex) { System.Diagnostics.Debug.WriteLine($"[GeneralReport] {ex.Message}"); }
        }

        private void DrawChart(AppDbContext db, int year, int? branchId)
        {
            _chart.Series.Clear(); var a = _chart.ChartAreas["main"]; a.AxisX.Interval = 1; a.AxisX.MajorGrid.Enabled = false; a.AxisX.LabelStyle.ForeColor = _muted; a.AxisX.LineColor = Color.FromArgb(63, 63, 70); a.AxisY.LabelStyle.ForeColor = _muted; a.AxisY.LineColor = Color.FromArgb(63, 63, 70); a.AxisY.MajorGrid.LineColor = Color.FromArgb(55, 55, 60); a.AxisY.LabelStyle.Format = "N0"; a.AxisY.Title = "Triệu VNĐ"; a.AxisY.TitleForeColor = _muted;
            var package = new Series("Thu Gói tập") { ChartType = SeriesChartType.Column, Color = _blue }; var maint = new Series("Chi Bảo trì") { ChartType = SeriesChartType.Column, Color = _red };
            var ms = db.Memberships.AsNoTracking().Where(x => x.RegisterDate.Year == year && (!branchId.HasValue || x.BranchID == branchId.Value)).ToList(); var mt = db.EquipmentMaintenances.AsNoTracking().Include(x => x.Equipment).ThenInclude(x => x!.Room).Where(x => x.MaintenanceDate.Year == year && (!branchId.HasValue || (x.Equipment != null && x.Equipment.Room != null && x.Equipment.Room.BranchID == branchId.Value))).ToList();
            package.IsXValueIndexed = true; maint.IsXValueIndexed = true; for (int m = 1; m <= 12; m++) { decimal revenue = ms.Where(x => x.RegisterDate.Month == m).Sum(x => x.PriceAtPurchase > 0 ? x.PriceAtPurchase : x.Price); decimal cost = mt.Where(x => x.MaintenanceDate.Month == m).Sum(x => x.Cost); int pIndex = package.Points.AddXY($"T{m}", revenue / 1000000m); int cIndex = maint.Points.AddXY($"T{m}", cost / 1000000m); package.Points[pIndex].ToolTip = $"Tháng {m}\nThu gói tập: {revenue:N0} ₫"; maint.Points[cIndex].ToolTip = $"Tháng {m}\nChi bảo trì: {cost:N0} ₫"; } _chart.Series.Add(package); _chart.Series.Add(maint);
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
