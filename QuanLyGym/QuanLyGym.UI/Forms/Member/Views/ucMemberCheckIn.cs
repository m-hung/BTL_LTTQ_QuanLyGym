using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Windows.Forms;
using QuanLyGym.DAL.Entities;
using QuanLyGym.UI.Services;
using QuanLyGym.UI.Utils;

namespace QuanLyGym.UI.Forms.Member.Views
{
    public class ucMemberCheckIn : UserControl
    {
        private class DayCellView
        {
            public Panel Panel = null!;
            public Label LblDayNum = null!;
            public Label[] EventLabels = new Label[3];
            public DateTime? Date;
            public List<CheckIn> DayCheckIns = new List<CheckIn>();
        }

        // Data & State
        private List<CheckIn> _checkIns = new List<CheckIn>();
        private DateTime _currentMonth = new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1);
        private DateTime? _selectedDate = null;
        private bool _isCalendarMode = true; // Mặc định: Dạng lịch

        // Stat Labels
        private Label lblTotalVal = null!;
        private Label lblApprovedVal = null!;
        private Label lblPendingVal = null!;
        private Label lblRateVal = null!;

        // History Card & Mode Controls
        private Button btnModeCalendar = null!;
        private Button btnModeExcel = null!;
        private Panel pnlViewContainer = null!;
        private Panel pnlCalendarView = null!;
        private Panel pnlExcelView = null!;

        // Calendar View Controls
        private TableLayoutPanel pnlCalendarGrid = null!;
        private readonly DayCellView[,] _gridCells = new DayCellView[6, 7];
        private Label lblMonthYear = null!;
        private Label lblSelectedDayDetail = null!;

        // Excel View Controls
        private DataGridView dgvHistory = null!;
        private Label lblExcelStats = null!;

        public ucMemberCheckIn()
        {
            EnableDoubleBuffer(this);
            InitializeComponent();
            LoadCheckInData();
            RefreshStatSummary();
            SwitchViewMode(true);
        }

        private static void EnableDoubleBuffer(Control c)
        {
            try
            {
                typeof(Control).GetProperty("DoubleBuffered", BindingFlags.NonPublic | BindingFlags.Instance)
                    ?.SetValue(c, true, null);
            }
            catch { }
        }

        private void InitializeComponent()
        {
            this.SuspendLayout();
            this.AutoScaleMode = AutoScaleMode.None;
            this.BackColor = UITheme.Background;
            this.Dock = DockStyle.Fill;
            this.AutoScroll = true;
            this.AutoScrollMinSize = new Size(960, 620);

            float scale = Math.Max(1.0f, (float)this.DeviceDpi / 96f);

            // Root TableLayoutPanel: 2 rows — Stats (Row 0), History Card full-width (Row 1)
            TableLayoutPanel pnlRoot = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 2,
                Padding = new Padding((int)(16 * scale), (int)(12 * scale), (int)(16 * scale), (int)(14 * scale)),
                BackColor = UITheme.Background
            };
            pnlRoot.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            int statHeight = (int)Math.Round(106f * scale);
            pnlRoot.RowStyles.Add(new RowStyle(SizeType.Absolute, statHeight));
            pnlRoot.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));

            // Row 0: Stat Cards Row
            TableLayoutPanel pnlStats = CreateStatSummary(scale);
            pnlStats.Dock = DockStyle.Fill;
            pnlStats.Margin = new Padding(0, 0, 0, (int)(8 * scale));
            pnlRoot.Controls.Add(pnlStats, 0, 0);

            // Row 1: Full-width History Card (Calendar / Excel)
            RoundedPanel cardHistory = CreateHistoryCard(scale);
            cardHistory.Dock = DockStyle.Fill;
            cardHistory.Margin = new Padding(0);
            pnlRoot.Controls.Add(cardHistory, 0, 1);

            this.Controls.Add(pnlRoot);
            this.ResumeLayout(true);
        }

        private TableLayoutPanel CreateStatSummary(float scale)
        {
            TableLayoutPanel table = new TableLayoutPanel
            {
                ColumnCount = 4,
                RowCount = 1,
                Dock = DockStyle.Fill
            };
            table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25f));
            table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25f));
            table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25f));
            table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25f));
            table.RowStyles.Clear();
            table.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));

            table.Controls.Add(CreateStatPill("TỔNG BUỔI ĐIỂM DANH", "0 Buổi", UITheme.Primary, scale, out lblTotalVal), 0, 0);
            table.Controls.Add(CreateStatPill("TỔNG BUỔI TẬP VỚI PT", "0 Buổi", UITheme.Success, scale, out lblApprovedVal), 1, 0);
            table.Controls.Add(CreateStatPill("ĐANG CHỜ DUYỆT", "0 Buổi", UITheme.Warning, scale, out lblPendingVal), 2, 0);
            table.Controls.Add(CreateStatPill("TỔNG BUỔI THAM GIA LỚP HỌC", "0 Buổi", UITheme.Secondary, scale, out lblRateVal), 3, 0);

            return table;
        }

        private RoundedPanel CreateStatPill(string label, string val, Color color, float scale, out Label outValLabel)
        {
            RoundedPanel card = new RoundedPanel
            {
                Dock = DockStyle.Fill,
                CornerRadius = 10,
                BackColor = UITheme.CardBg,
                BorderColor = UITheme.Border,
                Margin = new Padding((int)(4 * scale)),
                Padding = new Padding((int)(12 * scale), (int)(10 * scale), (int)(12 * scale), (int)(8 * scale))
            };

            FlowLayoutPanel flow = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                FlowDirection = FlowDirection.TopDown,
                WrapContents = false,
                BackColor = Color.Transparent
            };

            Label lbl = new Label
            {
                Text = label,
                Font = UITheme.FontSmallBold,
                ForeColor = UITheme.TextMuted,
                AutoSize = true,
                Margin = new Padding(0, 0, 0, (int)(2 * scale)),
                UseMnemonic = false
            };
            outValLabel = new Label
            {
                Text = val,
                Font = new Font("Segoe UI", 13.5f, FontStyle.Bold),
                ForeColor = color,
                AutoSize = true,
                Margin = new Padding(0),
                UseMnemonic = false
            };

            flow.Controls.Add(lbl);
            flow.Controls.Add(outValLabel);
            card.Controls.Add(flow);
            return card;
        }

        private RoundedPanel CreateHistoryCard(float scale)
        {
            RoundedPanel card = new RoundedPanel
            {
                CornerRadius = 12,
                BackColor = UITheme.CardBg,
                BorderColor = UITheme.Border,
                Padding = new Padding((int)(18 * scale))
            };

            // Top Bar: Title (Left) + Mode Switcher (Right)
            Panel pnlTopBar = new Panel
            {
                Dock = DockStyle.Top,
                Height = (int)Math.Round(42f * scale),
                Padding = new Padding(0, 0, 0, (int)(6 * scale))
            };

            Label lblTitle = new Label
            {
                Text = "📜 LỊCH SỬ ĐIỂM DANH & PHÊ DUYỆT",
                Font = UITheme.FontSection,
                ForeColor = UITheme.TextDark,
                Dock = DockStyle.Left,
                AutoSize = true,
                TextAlign = ContentAlignment.MiddleLeft,
                Padding = new Padding(0, (int)(6 * scale), 0, 0),
                UseMnemonic = false
            };

            FlowLayoutPanel pnlModeSwitcher = new FlowLayoutPanel
            {
                Dock = DockStyle.Right,
                AutoSize = true,
                WrapContents = false,
                FlowDirection = FlowDirection.LeftToRight,
                BackColor = Color.Transparent,
                Padding = new Padding(0)
            };

            int btnW = (int)Math.Round(122f * scale);
            int btnH = (int)Math.Round(34f * scale);

            btnModeCalendar = new Button
            {
                Text = "📅 Dạng lịch",
                Font = UITheme.FontSmallBold,
                Size = new Size(btnW, btnH),
                FlatStyle = FlatStyle.Flat,
                Cursor = Cursors.Hand,
                BackColor = UITheme.Primary,
                ForeColor = Color.White,
                Margin = new Padding(0, 0, (int)(6 * scale), 0),
                UseMnemonic = false
            };
            btnModeCalendar.FlatAppearance.BorderSize = 0;

            btnModeExcel = new Button
            {
                Text = "📊 Dạng Excel",
                Visible = false,
                Font = UITheme.FontSmallBold,
                Size = new Size(btnW, btnH),
                FlatStyle = FlatStyle.Flat,
                Cursor = Cursors.Hand,
                BackColor = Color.FromArgb(241, 245, 249),
                ForeColor = UITheme.TextRegular,
                Margin = new Padding(0),
                UseMnemonic = false
            };
            btnModeExcel.FlatAppearance.BorderSize = 0;

            btnModeCalendar.Click += (s, e) => SwitchViewMode(true);
            btnModeExcel.Click += (s, e) => SwitchViewMode(false);

            pnlModeSwitcher.Controls.Add(btnModeCalendar);
            pnlModeSwitcher.Controls.Add(btnModeExcel);

            pnlTopBar.Controls.Add(lblTitle);
            pnlTopBar.Controls.Add(pnlModeSwitcher);

            // View Container
            pnlViewContainer = new Panel { Dock = DockStyle.Fill };
            EnableDoubleBuffer(pnlViewContainer);

            pnlCalendarView = BuildCalendarView(scale);
            pnlCalendarView.Dock = DockStyle.Fill;
            EnableDoubleBuffer(pnlCalendarView);

            pnlExcelView = BuildExcelView(scale);
            pnlExcelView.Dock = DockStyle.Fill;
            EnableDoubleBuffer(pnlExcelView);
            pnlExcelView.Visible = false;

            pnlViewContainer.Controls.Add(pnlExcelView);
            pnlViewContainer.Controls.Add(pnlCalendarView);

            card.Controls.Add(pnlViewContainer);
            card.Controls.Add(pnlTopBar);

            return card;
        }

        private Panel BuildCalendarView(float scale)
        {
            Panel pnl = new Panel { Dock = DockStyle.Fill };

            // 1. Month Navigation & Legend Bar
            Panel pnlMonthNav = new Panel
            {
                Dock = DockStyle.Top,
                Height = (int)Math.Round(42f * scale),
                Padding = new Padding(0, (int)(2 * scale), 0, (int)(4 * scale))
            };

            FlowLayoutPanel pnlNavLeft = new FlowLayoutPanel
            {
                Dock = DockStyle.Left,
                AutoSize = true,
                WrapContents = false,
                FlowDirection = FlowDirection.LeftToRight,
                BackColor = Color.Transparent
            };

            int navBtnH = (int)Math.Round(32f * scale);

            Button btnPrev = new Button
            {
                Text = "◀ Tháng trước",
                Font = UITheme.FontSmallBold,
                Size = new Size((int)Math.Round(112f * scale), navBtnH),
                FlatStyle = FlatStyle.Flat,
                Cursor = Cursors.Hand,
                BackColor = Color.FromArgb(241, 245, 249),
                ForeColor = UITheme.TextRegular,
                Margin = new Padding(0, 0, (int)(6 * scale), 0),
                UseMnemonic = false
            };
            btnPrev.FlatAppearance.BorderSize = 0;
            btnPrev.Click += (s, e) =>
            {
                _currentMonth = _currentMonth.AddMonths(-1);
                _selectedDate = null;
                RenderCalendarMonth();
            };

            lblMonthYear = new Label
            {
                Text = $"Tháng {_currentMonth:MM / yyyy}",
                Font = UITheme.FontSubtitle,
                ForeColor = UITheme.Primary,
                TextAlign = ContentAlignment.MiddleCenter,
                AutoSize = false,
                Size = new Size((int)Math.Round(165f * scale), navBtnH),
                Margin = new Padding(0, 0, (int)(6 * scale), 0),
                UseMnemonic = false
            };

            Button btnNext = new Button
            {
                Text = "Tháng sau ▶",
                Font = UITheme.FontSmallBold,
                Size = new Size((int)Math.Round(112f * scale), navBtnH),
                FlatStyle = FlatStyle.Flat,
                Cursor = Cursors.Hand,
                BackColor = Color.FromArgb(241, 245, 249),
                ForeColor = UITheme.TextRegular,
                Margin = new Padding(0, 0, (int)(8 * scale), 0),
                UseMnemonic = false
            };
            btnNext.FlatAppearance.BorderSize = 0;
            btnNext.Click += (s, e) =>
            {
                _currentMonth = _currentMonth.AddMonths(1);
                _selectedDate = null;
                RenderCalendarMonth();
            };

            Button btnToday = new Button
            {
                Text = "Hôm nay",
                Font = UITheme.FontSmallBold,
                Size = new Size((int)Math.Round(82f * scale), navBtnH),
                FlatStyle = FlatStyle.Flat,
                Cursor = Cursors.Hand,
                BackColor = UITheme.PrimaryLight,
                ForeColor = UITheme.Primary,
                Margin = new Padding(0),
                UseMnemonic = false
            };
            btnToday.FlatAppearance.BorderSize = 0;
            btnToday.Click += (s, e) =>
            {
                _currentMonth = new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1);
                _selectedDate = DateTime.Today;
                RenderCalendarMonth();
            };

            pnlNavLeft.Controls.Add(btnPrev);
            pnlNavLeft.Controls.Add(lblMonthYear);
            pnlNavLeft.Controls.Add(btnNext);
            pnlNavLeft.Controls.Add(btnToday);

            FlowLayoutPanel pnlLegend = new FlowLayoutPanel
            {
                Dock = DockStyle.Right,
                AutoSize = true,
                WrapContents = false,
                FlowDirection = FlowDirection.LeftToRight,
                BackColor = Color.Transparent,
                Padding = new Padding(0, (int)(5 * scale), 0, 0)
            };

            pnlLegend.Controls.Add(CreateLegendItem("Đã duyệt", UITheme.Success, scale));
            pnlLegend.Controls.Add(CreateLegendItem("Chờ duyệt", UITheme.Warning, scale));
            pnlLegend.Controls.Add(CreateLegendItem("Hôm nay", Color.FromArgb(234, 179, 8), scale));

            pnlMonthNav.Controls.Add(pnlNavLeft);
            pnlMonthNav.Controls.Add(pnlLegend);

            // 2. Day-of-week Header
            TableLayoutPanel pnlWeekDays = new TableLayoutPanel
            {
                Dock = DockStyle.Top,
                Height = (int)Math.Round(30f * scale),
                ColumnCount = 7,
                RowCount = 1,
                BackColor = Color.FromArgb(248, 250, 252)
            };
            EnableDoubleBuffer(pnlWeekDays);
            for (int i = 0; i < 7; i++)
                pnlWeekDays.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f / 7f));
            pnlWeekDays.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));

            string[] dayHeaders = { "Thứ 2", "Thứ 3", "Thứ 4", "Thứ 5", "Thứ 6", "Thứ 7", "Chủ nhật" };
            for (int i = 0; i < 7; i++)
            {
                Label lblDay = new Label
                {
                    Text = dayHeaders[i],
                    Dock = DockStyle.Fill,
                    TextAlign = ContentAlignment.MiddleCenter,
                    Font = UITheme.FontSmallBold,
                    ForeColor = (i == 6) ? UITheme.Danger : UITheme.TextRegular,
                    UseMnemonic = false
                };
                pnlWeekDays.Controls.Add(lblDay, i, 0);
            }

            // 3. Calendar 6x7 Grid (42 reusable cells)
            pnlCalendarGrid = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 7,
                RowCount = 6,
                BackColor = Color.White,
                CellBorderStyle = TableLayoutPanelCellBorderStyle.Single
            };
            EnableDoubleBuffer(pnlCalendarGrid);

            for (int i = 0; i < 7; i++)
                pnlCalendarGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f / 7f));
            for (int i = 0; i < 6; i++)
                pnlCalendarGrid.RowStyles.Add(new RowStyle(SizeType.Percent, 100f / 6f));

            pnlCalendarGrid.SuspendLayout();

            int dayNumH = (int)Math.Round(18f * scale);
            int eventLblH = (int)Math.Round(19f * scale);

            for (int row = 0; row < 6; row++)
            {
                for (int col = 0; col < 7; col++)
                {
                    Panel cellPanel = new Panel
                    {
                        Dock = DockStyle.Fill,
                        BackColor = Color.White,
                        Margin = new Padding(0),
                        Padding = new Padding((int)(3 * scale))
                    };
                    EnableDoubleBuffer(cellPanel);

                    Label lblDayNum = new Label
                    {
                        Text = "",
                        Font = UITheme.FontSmallBold,
                        ForeColor = (col == 6) ? UITheme.Danger : UITheme.TextDark,
                        Dock = DockStyle.Top,
                        Height = dayNumH,
                        TextAlign = ContentAlignment.TopLeft,
                        UseMnemonic = false
                    };
                    cellPanel.Controls.Add(lblDayNum);

                    DayCellView cellView = new DayCellView
                    {
                        Panel = cellPanel,
                        LblDayNum = lblDayNum
                    };

                    for (int evIdx = 2; evIdx >= 0; evIdx--)
                    {
                        Label lblEvent = new Label
                        {
                            Dock = DockStyle.Top,
                            Height = eventLblH,
                            AutoEllipsis = true,
                            Margin = new Padding(0, 1, 0, 1),
                            Padding = new Padding(3, 0, 3, 0),
                            Font = new Font("Segoe UI", 7.8f, FontStyle.Bold),
                            TextAlign = ContentAlignment.MiddleLeft,
                            Visible = false,
                            Cursor = Cursors.Hand,
                            UseMnemonic = false
                        };

                        int capturedIndex = evIdx;
                        lblEvent.Click += (s, e) =>
                        {
                            if (cellView.Date.HasValue)
                            {
                                SelectCalendarDate(cellView.Date.Value, cellView.DayCheckIns, capturedIndex);
                            }
                        };

                        cellView.EventLabels[evIdx] = lblEvent;
                        cellPanel.Controls.Add(lblEvent);
                    }

                    cellPanel.Click += (s, e) => HandleDayCellClick(cellView);
                    lblDayNum.Click += (s, e) => HandleDayCellClick(cellView);

                    _gridCells[row, col] = cellView;
                    pnlCalendarGrid.Controls.Add(cellPanel, col, row);
                }
            }

            pnlCalendarGrid.ResumeLayout(false);

            // 4. Selected Day Detail Footer
            Panel pnlDetail = new Panel
            {
                Dock = DockStyle.Bottom,
                Height = (int)Math.Round(66f * scale),
                BackColor = UITheme.PrimaryLight,
                Padding = new Padding((int)(12 * scale), (int)(8 * scale), (int)(12 * scale), (int)(8 * scale))
            };

            lblSelectedDayDetail = new Label
            {
                Dock = DockStyle.Fill,
                Text = "💡 Bấm vào một ngày trên lịch để xem chi tiết các lượt điểm danh và trạng thái phê duyệt.",
                Font = UITheme.FontRegular,
                ForeColor = UITheme.TextDark,
                TextAlign = ContentAlignment.MiddleLeft,
                AutoEllipsis = true,
                UseMnemonic = false
            };
            pnlDetail.Controls.Add(lblSelectedDayDetail);

            pnl.Controls.Add(pnlCalendarGrid);
            pnl.Controls.Add(pnlDetail);
            pnl.Controls.Add(pnlWeekDays);
            pnl.Controls.Add(pnlMonthNav);

            return pnl;
        }

        private Panel CreateLegendItem(string text, Color dotColor, float scale)
        {
            FlowLayoutPanel flow = new FlowLayoutPanel
            {
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                WrapContents = false,
                FlowDirection = FlowDirection.LeftToRight,
                BackColor = Color.Transparent,
                Margin = new Padding((int)(12 * scale), 0, 0, 0),
                Padding = new Padding(0)
            };

            int dotSize = (int)Math.Round(10f * scale);
            Panel dot = new Panel
            {
                Size = new Size(dotSize, dotSize),
                BackColor = Color.Transparent,
                Margin = new Padding(0, (int)(4 * scale), (int)(5 * scale), 0)
            };
            dot.Paint += (s, e) =>
            {
                e.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                using var brush = new SolidBrush(dotColor);
                e.Graphics.FillEllipse(brush, 0, 0, dot.Width - 1, dot.Height - 1);
            };

            Label lbl = new Label
            {
                Text = text,
                Font = UITheme.FontSmallBold,
                ForeColor = UITheme.TextRegular,
                AutoSize = true,
                Margin = new Padding(0, (int)(1 * scale), 0, 0),
                UseMnemonic = false
            };

            flow.Controls.Add(dot);
            flow.Controls.Add(lbl);
            return flow;
        }

        private Panel BuildExcelView(float scale)
        {
            Panel pnl = new Panel { Dock = DockStyle.Fill };

            dgvHistory = new DataGridView { Dock = DockStyle.Fill };
            UITheme.StyleDataGridView(dgvHistory);
            dgvHistory.CellBorderStyle = DataGridViewCellBorderStyle.Single;
            dgvHistory.GridColor = Color.FromArgb(226, 232, 240);
            dgvHistory.ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.Single;
            dgvHistory.AlternatingRowsDefaultCellStyle.BackColor = Color.FromArgb(248, 250, 252);
            dgvHistory.ReadOnly = true;
            dgvHistory.RowTemplate.Height = (int)Math.Round(36f * scale);
            dgvHistory.ColumnHeadersHeight = (int)Math.Round(36f * scale);

            dgvHistory.Columns.Add(UITheme.CreateFillColumn("CheckInID", "Mã", 11f, 75));
            dgvHistory.Columns.Add(UITheme.CreateFillColumn("Date", "Ngày", 13f, 95));
            dgvHistory.Columns.Add(UITheme.CreateFillColumn("Time", "Giờ", 9f, 65));
            dgvHistory.Columns.Add(UITheme.CreateFillColumn("Branch", "Chi nhánh", 15f, 110));
            dgvHistory.Columns.Add(UITheme.CreateFillColumn("PT", "Hình thức / HLV", 19f, 130));
            dgvHistory.Columns.Add(UITheme.CreateFillColumn("Note", "Ghi chú buổi tập", 21f, 130));
            dgvHistory.Columns.Add(UITheme.CreateFillColumn("Status", "Trạng thái", 12f, 95));

            dgvHistory.CellFormatting += (s, e) =>
            {
                if (e.RowIndex < 0 || e.Value == null) return;
                if (dgvHistory.Columns[e.ColumnIndex].Name == "Status")
                {
                    string status = e.Value.ToString() ?? "";
                    if (status.Contains("Đã duyệt"))
                    {
                        e.CellStyle.ForeColor = UITheme.Success;
                        e.CellStyle.Font = UITheme.FontBold;
                    }
                    else if (status.Contains("Chờ duyệt"))
                    {
                        e.CellStyle.ForeColor = UITheme.Warning;
                        e.CellStyle.Font = UITheme.FontBold;
                    }
                }
            };

            // Footer bar for Excel mode: Record summary + Export CSV/Excel button
            Panel pnlFooter = new Panel
            {
                Dock = DockStyle.Bottom,
                Height = (int)Math.Round(44f * scale),
                Padding = new Padding(0, (int)(8 * scale), 0, 0)
            };

            lblExcelStats = new Label
            {
                Text = "Tổng số bản ghi: 0",
                Font = UITheme.FontSmallBold,
                ForeColor = UITheme.TextMuted,
                Dock = DockStyle.Left,
                AutoSize = true,
                TextAlign = ContentAlignment.MiddleLeft,
                Padding = new Padding(0, (int)(6 * scale), 0, 0),
                UseMnemonic = false
            };

            Button btnExportExcel = new Button
            {
                Text = "📥 Xuất file Excel (.csv)",
                Font = UITheme.FontSmallBold,
                Size = new Size((int)Math.Round(175f * scale), (int)Math.Round(34f * scale)),
                Dock = DockStyle.Right,
                BackColor = Color.FromArgb(22, 163, 74),
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Cursor = Cursors.Hand,
                UseMnemonic = false
            };
            btnExportExcel.FlatAppearance.BorderSize = 0;
            btnExportExcel.Click += (s, e) => ExportHistoryToExcelCsv();

            pnlFooter.Controls.Add(lblExcelStats);
            pnlFooter.Controls.Add(btnExportExcel);

            pnl.Controls.Add(dgvHistory);
            pnl.Controls.Add(pnlFooter);
            return pnl;
        }

        private void SwitchViewMode(bool calendarMode)
        {
            _isCalendarMode = calendarMode;

            pnlViewContainer.SuspendLayout();

            if (_isCalendarMode)
            {
                pnlExcelView.Visible = false;
                pnlCalendarView.Visible = true;
                btnModeCalendar.BackColor = UITheme.Primary;
                btnModeCalendar.ForeColor = Color.White;
                btnModeExcel.BackColor = Color.FromArgb(241, 245, 249);
                btnModeExcel.ForeColor = UITheme.TextRegular;
                RenderCalendarMonth();
            }
            else
            {
                pnlCalendarView.Visible = false;
                pnlExcelView.Visible = true;
                btnModeExcel.BackColor = UITheme.Primary;
                btnModeExcel.ForeColor = Color.White;
                btnModeCalendar.BackColor = Color.FromArgb(241, 245, 249);
                btnModeCalendar.ForeColor = UITheme.TextRegular;
                RenderExcelTable();
            }

            pnlViewContainer.ResumeLayout(true);
        }

        private void LoadCheckInData()
        {
            try
            {
                _checkIns = MemberService.Instance.GetRecentCheckIns();
            }
            catch
            {
                _checkIns = new List<CheckIn>();
            }
        }

        private void RenderExcelTable()
        {
            if (dgvHistory == null) return;
            dgvHistory.Rows.Clear();

            if (_checkIns.Count > 0)
            {
                foreach (var c in _checkIns)
                {
                    dgvHistory.Rows.Add(
                        $"#CK-{c.CheckInID:D3}",
                        c.CheckInTime.ToString("dd/MM/yyyy"),
                        c.CheckInTime.ToString("HH:mm"),
                        c.Branch?.BranchName ?? "Chi nhánh mặc định",
                        GetCheckInModeLabel(c),
                        GetCheckInNote(c),
                        GetStatusDisplay(c.Status)
                    );
                }
            }
            else
            {
                dgvHistory.Rows.Add("#--", "--", "--", "--", "Chưa có lượt điểm danh", "Chưa ghi nhận buổi tập nào", "--");
            }

            if (lblExcelStats != null)
            {
                int approved = _checkIns.Count(c => c.Status == "Approved");
                int pending = _checkIns.Count(c => c.Status == "Pending");
                lblExcelStats.Text = $"📊 Tổng: {_checkIns.Count} lượt điểm danh  |  ✅ Đã duyệt: {approved}  |  ⏳ Chờ duyệt: {pending}";
            }
        }

        private void RenderCalendarMonth()
        {
            if (pnlCalendarGrid == null) return;

            lblMonthYear.Text = $"Tháng {_currentMonth:MM / yyyy}";

            DateTime firstDayOfMonth = new DateTime(_currentMonth.Year, _currentMonth.Month, 1);
            int daysInMonth = DateTime.DaysInMonth(_currentMonth.Year, _currentMonth.Month);
            int startCol = ((int)firstDayOfMonth.DayOfWeek + 6) % 7; // Monday = 0, Sunday = 6

            var monthItems = _checkIns
                .Where(c => c.CheckInTime.Year == _currentMonth.Year && c.CheckInTime.Month == _currentMonth.Month)
                .OrderBy(c => c.CheckInTime)
                .ToList();

            var ptSessionsByDate = new Dictionary<DateTime, List<string>>();
            var pendingPtByDate = new Dictionary<DateTime, List<string>>();
            var approvedFuturePtByDate = new Dictionary<DateTime, List<string>>();
            var classAttByDate = new Dictionary<DateTime, List<(string Label, bool IsPresent)>>();
            try
            {
                int mId = MemberService.Instance.CurrentMemberId;
                if (mId > 0)
                {
                    using var db = new QuanLyGym.DAL.AppDbContext();
                    var pts = db.Schedules
                        .Where(s => s.MemberID == mId && s.TrainingDate.Year == _currentMonth.Year && s.TrainingDate.Month == _currentMonth.Month && (s.Status == "Completed" || s.Status == "Hoàn thành"))
                        .Select(s => new { s.TrainingDate, s.StartTime })
                        .ToList();
                    foreach (var p in pts)
                    {
                        var d = p.TrainingDate.Date;
                        if (!ptSessionsByDate.ContainsKey(d)) ptSessionsByDate[d] = new List<string>();
                        ptSessionsByDate[d].Add($"🏋️ {p.StartTime:hh\\:mm} Tập PT");
                    }

                    var pendingPts = db.Schedules
                        .Where(s => s.MemberID == mId && s.TrainingDate.Year == _currentMonth.Year && s.TrainingDate.Month == _currentMonth.Month && (s.Status == "Pending" || s.Status == "Chờ HLV duyệt"))
                        .Select(s => new { s.TrainingDate, s.StartTime })
                        .ToList();
                    foreach (var p in pendingPts)
                    {
                        var d = p.TrainingDate.Date;
                        if (!pendingPtByDate.ContainsKey(d)) pendingPtByDate[d] = new List<string>();
                        pendingPtByDate[d].Add($"⏳ {p.StartTime:hh\\:mm} Chờ PT duyệt");
                    }

                    var approvedPts = db.Schedules
                        .Where(s => s.MemberID == mId && s.TrainingDate >= DateTime.Today && s.TrainingDate.Year == _currentMonth.Year && s.TrainingDate.Month == _currentMonth.Month && (s.Status == "Confirmed" || s.Status == "Approved" || s.Status == "Scheduled" || s.Status == "Đã duyệt"))
                        .Select(s => new { s.TrainingDate, s.StartTime })
                        .ToList();
                    foreach (var p in approvedPts)
                    {
                        var d = p.TrainingDate.Date;
                        if (!approvedFuturePtByDate.ContainsKey(d)) approvedFuturePtByDate[d] = new List<string>();
                        approvedFuturePtByDate[d].Add($"✅ {p.StartTime:hh\\:mm} Hẹn PT (Đã duyệt)");
                    }

                    var cls = db.ClassSessionAttendances
                        .Where(a => a.MemberID == mId && a.SessionDate.Year == _currentMonth.Year && a.SessionDate.Month == _currentMonth.Month)
                        .Select(a => new { a.SessionDate, Status = a.AttendanceStatus })
                        .ToList();
                    foreach (var c in cls)
                    {
                        var d = c.SessionDate.Date;
                        bool present = c.Status == "Attended" || c.Status == "Present" || c.Status == "Có mặt";
                        if (!classAttByDate.ContainsKey(d)) classAttByDate[d] = new List<(string, bool)>();
                        classAttByDate[d].Add((present ? "✅ Lớp (Có mặt)" : "❌ Lớp (Vắng)", present));
                    }
                }
            }
            catch { }

            int currentDay = 1;
            DateTime today = DateTime.Today;

            pnlCalendarGrid.SuspendLayout();

            for (int row = 0; row < 6; row++)
            {
                for (int col = 0; col < 7; col++)
                {
                    var cell = _gridCells[row, col];
                    if (cell == null) continue;

                    if ((row == 0 && col < startCol) || (currentDay > daysInMonth))
                    {
                        cell.Date = null;
                        cell.DayCheckIns.Clear();
                        cell.LblDayNum.Text = "";
                        cell.Panel.BackColor = Color.FromArgb(250, 250, 252);
                        for (int i = 0; i < 3; i++)
                            cell.EventLabels[i].Visible = false;
                        continue;
                    }

                    DateTime cellDate = new DateTime(_currentMonth.Year, _currentMonth.Month, currentDay);
                    var dayCheckIns = monthItems.Where(c => c.CheckInTime.Date == cellDate.Date).ToList();

                    cell.Date = cellDate;
                    cell.DayCheckIns = dayCheckIns;
                    cell.LblDayNum.Text = currentDay.ToString();

                    bool isToday = (cellDate.Date == today);
                    bool isSelected = _selectedDate.HasValue && cellDate.Date == _selectedDate.Value.Date;

                    if (isSelected)
                        cell.Panel.BackColor = UITheme.PrimaryLight;
                    else if (isToday)
                        cell.Panel.BackColor = Color.FromArgb(254, 249, 195);
                    else
                        cell.Panel.BackColor = Color.White;

                    cell.LblDayNum.Font = (isToday || isSelected) ? UITheme.FontBold : UITheme.FontSmallBold;
                    cell.LblDayNum.ForeColor = (col == 6) ? UITheme.Danger : (isToday ? UITheme.PrimaryDark : UITheme.TextDark);

                    var extraEvents = new List<(string Text, Color Bg, Color Fg)>();
                    if (ptSessionsByDate.TryGetValue(cellDate.Date, out var ptList))
                    {
                        foreach (var ptTxt in ptList)
                            extraEvents.Add((ptTxt, Color.FromArgb(243, 232, 255), Color.FromArgb(107, 33, 168)));
                    }
                    if (pendingPtByDate.TryGetValue(cellDate.Date, out var pendList))
                    {
                        foreach (var pendTxt in pendList)
                            extraEvents.Add((pendTxt, Color.FromArgb(254, 243, 199), Color.FromArgb(180, 83, 9)));
                    }
                    if (approvedFuturePtByDate.TryGetValue(cellDate.Date, out var appList))
                    {
                        foreach (var appTxt in appList)
                            extraEvents.Add((appTxt, UITheme.PrimaryLight, UITheme.Primary));
                    }
                    if (classAttByDate.TryGetValue(cellDate.Date, out var clsList))
                    {
                        foreach (var cl in clsList)
                            extraEvents.Add((cl.Label, cl.IsPresent ? UITheme.SuccessLight : Color.FromArgb(254, 226, 226), cl.IsPresent ? UITheme.Success : UITheme.Danger));
                    }

                    int extraIdx = 0;
                    for (int i = 0; i < 3; i++)
                    {
                        if (i < dayCheckIns.Count)
                        {
                            if (i == 2 && dayCheckIns.Count > 3)
                            {
                                cell.EventLabels[i].Text = $"+{dayCheckIns.Count - 2} lượt khác...";
                                cell.EventLabels[i].BackColor = Color.FromArgb(241, 245, 249);
                                cell.EventLabels[i].ForeColor = UITheme.TextMuted;
                                cell.EventLabels[i].Visible = true;
                            }
                            else
                            {
                                var ci = dayCheckIns[i];
                                bool isApproved = ci.Status == "Approved";
                                bool isPending = ci.Status == "Pending";

                                Color pillBg = isPending
                                    ? UITheme.WarningLight
                                    : (isApproved ? UITheme.SuccessLight : UITheme.PrimaryLight);
                                Color pillText = isPending
                                    ? Color.FromArgb(180, 83, 9)
                                    : (isApproved ? UITheme.Success : UITheme.Primary);
                                string icon = isPending ? "⏳" : (isApproved ? "✓" : "•");
                                string shortMode = ci.PT != null ? $"PT {ci.PT.FullName}" : "Tự do";

                                cell.EventLabels[i].Text = $"{icon} {ci.CheckInTime:HH:mm} · {shortMode}";
                                cell.EventLabels[i].BackColor = pillBg;
                                cell.EventLabels[i].ForeColor = pillText;
                                cell.EventLabels[i].Visible = true;
                            }
                        }
                        else if (extraIdx < extraEvents.Count)
                        {
                            var ev = extraEvents[extraIdx++];
                            cell.EventLabels[i].Text = ev.Text;
                            cell.EventLabels[i].BackColor = ev.Bg;
                            cell.EventLabels[i].ForeColor = ev.Fg;
                            cell.EventLabels[i].Visible = true;
                        }
                        else
                        {
                            cell.EventLabels[i].Visible = false;
                        }
                    }

                    currentDay++;
                }
            }

            pnlCalendarGrid.ResumeLayout(true);

            // Update footer summary for current month if no specific date selected
            if (!_selectedDate.HasValue)
            {
                int monthApproved = monthItems.Count(c => c.Status == "Approved");
                int monthPending = monthItems.Count(c => c.Status == "Pending");
                lblSelectedDayDetail.Text = monthItems.Count > 0
                    ? $"📅 Tháng {_currentMonth:MM/yyyy}: {monthItems.Count} lượt điểm danh (Đã duyệt: {monthApproved} | Chờ duyệt: {monthPending}). Bấm vào một ngày để xem chi tiết."
                    : $"📅 Tháng {_currentMonth:MM/yyyy}: Chưa có lượt điểm danh nào. Bấm ◀ / ▶ để xem các tháng khác.";
            }
        }

        private void HandleDayCellClick(DayCellView cellView)
        {
            if (!cellView.Date.HasValue) return;
            SelectCalendarDate(cellView.Date.Value, cellView.DayCheckIns, 0);
        }

        private void SelectCalendarDate(DateTime date, List<CheckIn> dayCheckIns, int preferredIndex)
        {
            _selectedDate = date;
            RenderCalendarMonth();

            if (dayCheckIns.Count == 0)
            {
                var details = new List<string>();
                try
                {
                    int mId = MemberService.Instance.CurrentMemberId;
                    if (mId > 0)
                    {
                        using var db = new QuanLyGym.DAL.AppDbContext();
                        var dayPts = db.Schedules
                            .Where(s => s.MemberID == mId && s.TrainingDate.Date == date.Date)
                            .Select(s => new { s.StartTime, s.EndTime, s.TrainingType, s.Status })
                            .ToList();
                        foreach (var p in dayPts)
                        {
                            string st = p.Status switch
                            {
                                "Completed" => "Hoàn thành",
                                "Confirmed" => "Đã duyệt",
                                "Approved" => "Đã duyệt",
                                "Scheduled" => "Đã duyệt",
                                "Pending" => "Chờ HLV duyệt",
                                _ => p.Status ?? ""
                            };
                            details.Add($"🏋️ PT {p.StartTime:hh\\:mm}-{p.EndTime:hh\\:mm} ({p.TrainingType} - {st})");
                        }
                        var dayCls = db.ClassSessionAttendances
                            .Where(a => a.MemberID == mId && a.SessionDate.Date == date.Date)
                            .Select(a => new { a.AttendanceStatus })
                            .ToList();
                        foreach (var c in dayCls)
                        {
                            string st = (c.AttendanceStatus == "Attended" || c.AttendanceStatus == "Present" || c.AttendanceStatus == "Có mặt") ? "Có mặt" : "Vắng";
                            details.Add($"🎓 Lớp nhóm ({st})");
                        }
                    }
                }
                catch { }

                lblSelectedDayDetail.Text = details.Count > 0
                    ? $"📅 Ngày {date:dd/MM/yyyy}: {string.Join("  |  ", details)}"
                    : $"📅 Ngày {date:dd/MM/yyyy}: Không có lượt điểm danh nào.";
                return;
            }

            int idx = Math.Min(preferredIndex, dayCheckIns.Count - 1);
            var item = dayCheckIns[idx];
            string statusIcon = item.Status == "Approved" ? "✅" : (item.Status == "Pending" ? "⏳" : "•");
            string statusText = GetStatusDisplay(item.Status);
            string branch = item.Branch?.BranchName ?? "Chi nhánh mặc định";
            string extra = dayCheckIns.Count > 1 ? $"  (+{dayCheckIns.Count - 1} lượt khác trong ngày)" : "";

            lblSelectedDayDetail.Text =
                $"📅 Ngày {date:dd/MM/yyyy} lúc {item.CheckInTime:HH:mm} | Mã: #CK-{item.CheckInID:D3} | {GetCheckInModeLabel(item)} | Chi nhánh: {branch}{extra}\n" +
                $"📝 Ghi chú: {GetCheckInNote(item)}  |  Trạng thái: {statusIcon} {statusText}";
        }

        private void ExportHistoryToExcelCsv()
        {
            if (_checkIns.Count == 0)
            {
                MessageBox.Show("Chưa có dữ liệu điểm danh để xuất file.", "Thông báo", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            using SaveFileDialog sfd = new SaveFileDialog
            {
                Title = "Xuất nhật kí điểm danh ra file Excel",
                Filter = "Excel CSV (*.csv)|*.csv",
                FileName = $"NhatKiDiemDanh_{DateTime.Now:yyyyMMdd_HHmm}.csv"
            };

            if (sfd.ShowDialog() != DialogResult.OK) return;

            try
            {
                StringBuilder sb = new StringBuilder();
                sb.AppendLine("Mã,Ngày,Giờ,Chi nhánh,Hình thức / HLV,Ghi chú buổi tập,Trạng thái");
                foreach (var c in _checkIns)
                {
                    sb.AppendLine(string.Join(",",
                        EscapeCsv($"#CK-{c.CheckInID:D3}"),
                        EscapeCsv(c.CheckInTime.ToString("dd/MM/yyyy")),
                        EscapeCsv(c.CheckInTime.ToString("HH:mm")),
                        EscapeCsv(c.Branch?.BranchName ?? "Chi nhánh mặc định"),
                        EscapeCsv(GetCheckInModeLabel(c)),
                        EscapeCsv(GetCheckInNote(c)),
                        EscapeCsv(GetStatusDisplay(c.Status))
                    ));
                }

                // UTF-8 BOM để Microsoft Excel hiển thị đúng tiếng Việt có dấu
                File.WriteAllText(sfd.FileName, sb.ToString(), new UTF8Encoding(true));
                MessageBox.Show($"Đã xuất file thành công!\n{sfd.FileName}", "Xuất Excel", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show("Không thể xuất file: " + ex.Message, "Lỗi", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private static string EscapeCsv(string value)
        {
            if (string.IsNullOrEmpty(value)) return "\"\"";
            return $"\"{value.Replace("\"", "\"\"")}\"";
        }

        private static string GetCheckInModeLabel(CheckIn c)
        {
            return c.PT?.FullName != null
                ? $"HLV {c.PT.FullName}"
                : (c.PTID == null ? "Cổng tự do (Quẹt thẻ)" : "Quầy lễ tân");
        }

        private static string GetCheckInNote(CheckIn c)
        {
            return !string.IsNullOrEmpty(c.Note) ? c.Note : "Check-in tập luyện";
        }

        private static string GetStatusDisplay(string status)
        {
            return status == "Approved" ? "Đã duyệt" : (status == "Pending" ? "Chờ duyệt" : status);
        }

        private void RefreshStatSummary()
        {
            try
            {
                int pending = _checkIns.Count(c => c.Status == "Pending");
                int ptSessionsMonth = 0;
                int classAttendedMonth = 0;
                var activeDates = new HashSet<DateTime>(_checkIns
                    .Where(c => c.CheckInTime.Year == _currentMonth.Year && c.CheckInTime.Month == _currentMonth.Month)
                    .Select(c => c.CheckInTime.Date));

                int memberId = MemberService.Instance.CurrentMemberId;
                if (memberId > 0)
                {
                    using var db = new QuanLyGym.DAL.AppDbContext();
                    var ptDates = db.Schedules
                        .Where(s => s.MemberID == memberId && (s.Status == "Completed" || s.Status == "Hoàn thành"))
                        .Select(s => s.TrainingDate)
                        .ToList();
                    foreach (var d in ptDates.Where(d => d.Year == _currentMonth.Year && d.Month == _currentMonth.Month)) activeDates.Add(d.Date);
                    ptSessionsMonth = ptDates.Count(d => d.Year == _currentMonth.Year && d.Month == _currentMonth.Month);

                    var classAtts = db.ClassSessionAttendances
                        .Where(a => a.MemberID == memberId && (a.AttendanceStatus == "Attended" || a.AttendanceStatus == "Present" || a.AttendanceStatus == "Có mặt"))
                        .Select(a => a.SessionDate)
                        .ToList();
                    foreach (var d in classAtts.Where(d => d.Year == _currentMonth.Year && d.Month == _currentMonth.Month)) activeDates.Add(d.Date);
                    classAttendedMonth = classAtts.Count(d => d.Year == _currentMonth.Year && d.Month == _currentMonth.Month);
                }

                int daysInMonth = DateTime.DaysInMonth(_currentMonth.Year, _currentMonth.Month);
                int daysWithNoActivity = Math.Max(0, daysInMonth - activeDates.Count);
                int totalActiveDays = daysInMonth - daysWithNoActivity;
                if (lblTotalVal != null) lblTotalVal.Text = $"{totalActiveDays} Ngày";
                if (lblApprovedVal != null) lblApprovedVal.Text = $"{ptSessionsMonth} Buổi";
                if (lblPendingVal != null) lblPendingVal.Text = $"{pending} Buổi";
                if (lblRateVal != null) lblRateVal.Text = $"{classAttendedMonth} Buổi";
            }
            catch { }
        }
    }
}
