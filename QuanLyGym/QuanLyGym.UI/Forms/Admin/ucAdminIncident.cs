using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using QuanLyGym.BLL.Models;
using QuanLyGym.BLL.Services;

namespace QuanLyGym.UI.Forms.Admin
{
    public class ucAdminIncident : UserControl
    {
        // =====================================================================
        // MÀU SẮC CHỦ ĐẠO (DARK GYM THEME)
        // =====================================================================
        private static readonly Color PageBg = Color.FromArgb(244, 246, 250);
        private static readonly Color CardBg = Color.White;
        private static readonly Color ItemBg = Color.White;
        private static readonly Color BorderColor = Color.FromArgb(226, 232, 240);
        private static readonly Color TextColor = Color.FromArgb(15, 23, 42);
        private static readonly Color MutedColor = Color.FromArgb(100, 116, 139);

        private static readonly Color Orange = Color.FromArgb(249, 115, 22);
        private static readonly Color Blue = Color.FromArgb(37, 99, 235);
        private static readonly Color Cyan = Color.FromArgb(2, 132, 199);
        private static readonly Color Green = Color.FromArgb(22, 163, 74);
        private static readonly Color Yellow = Color.FromArgb(217, 119, 6);
        private static readonly Color Red = Color.FromArgb(220, 38, 38);

        public event Action? OnIncidentsChanged;

        // =====================================================================
        // STATE & DATA
        // =====================================================================
        private List<IncidentDto> _allIncidents = new();
        private List<IncidentDto> _filteredIncidents = new();
        private List<BranchLookupDto> _branches = new();
        private IncidentDto? _selectedIncident;
        private bool _suppressEvents;

        private string _quickTab = "All"; // "All" | "New" | "Equipment" | "Service"

        // KPI LABELS
        private Panel _cardKpiNew = null!;
        private Label _lblKpiNewVal = null!;
        private Label _lblKpiNewSub = null!;
        private Label _lblKpiEquipVal = null!;
        private Label _lblKpiEquipSub = null!;
        private Label _lblKpiServiceVal = null!;
        private Label _lblKpiServiceSub = null!;
        private Label _lblKpiRatingVal = null!;
        private Label _lblKpiRatingSub = null!;

        // FILTER CONTROLS
        private Button _btnTabAll = null!;
        private Button _btnTabNew = null!;
        private Button _btnTabEquipment = null!;
        private Button _btnTabService = null!;
        private TextBox _txtSearch = null!;
        private ComboBox _cboBranch = null!;
        private ComboBox _cboRating = null!;
        private CheckBox _chkDateFilter = null!;
        private DateTimePicker _dtpFrom = null!;
        private DateTimePicker _dtpTo = null!;

        // GRID & FOOTER
        private DataGridView _grid = null!;
        private Label _lblFooterCount = null!;

        // DETAIL PANEL CONTROLS (RIGHT)
        private Panel _pnlDetailEmpty = null!;
        private Panel _pnlDetailContent = null!;
        private Label _lblDetailCode = null!;
        private Label _lblDetailCatBadge = null!;
        private Label _lblDetailStatusBadge = null!;
        private Label _lblDetailRatingBadge = null!;
        private Label _lblDetailBranch = null!;
        private Label _lblDetailTarget = null!;
        private Label _lblDetailEquipState = null!;
        private Label _lblDetailReporter = null!;
        private Label _lblDetailReportDate = null!;
        private Label _lblDetailResolvedDate = null!;
        private TextBox _txtDetailDescription = null!;
        private TextBox _txtAdminNote = null!;
        private CheckBox _chkSendNotification = null!;
        private Button _btnAcknowledge = null!;
        private Button _btnCreateMaintenance = null!;

        private sealed class RatingFilterOption
        {
            public int? Value { get; set; }
            public string Text { get; set; } = string.Empty;
            public override string ToString() => Text;
        }

        public ucAdminIncident()
        {
            DoubleBuffered = true;
            BuildUI();
            ReloadFromDatabase();
        }

        public void ReloadFromDatabase(int? preserveIncidentId = null)
        {
            try
            {
                _suppressEvents = true;
                int? targetSelectId = preserveIncidentId ?? _selectedIncident?.IncidentID;

                _branches = EquipmentService.Instance.GetBranchLookups();
                _allIncidents = IncidentService.Instance.GetIncidents();

                PopulateBranchCombo();
                UpdateKpisAndTabs();
                _suppressEvents = false;

                ApplyFilterAndRender(targetSelectId);
            }
            catch (Exception ex)
            {
                _suppressEvents = false;
                System.Diagnostics.Debug.WriteLine($"[ucAdminIncident.ReloadFromDatabase] Error: {ex.Message}");
            }
        }

        public void SelectIncidentById(int incidentId, bool switchToAllIfHidden = true)
        {
            if (incidentId <= 0) return;

            if (switchToAllIfHidden && _filteredIncidents.All(x => x.IncidentID != incidentId))
            {
                ResetAllFilters(false);
                _quickTab = "All";
                UpdateTabVisuals();
                ApplyFilterAndRender(incidentId);
                return;
            }

            SelectGridRowById(incidentId);
        }

        public void FilterPendingNew()
        {
            ResetAllFilters(false);
            SwitchTab("New");
        }

        private void BuildUI()
        {
            BackColor = PageBg;
            Dock = DockStyle.Fill;
            Padding = new Padding(16, 12, 16, 12);

            var pnlHeader = BuildHeaderBar();
            var pnlGap1 = new Panel { Dock = DockStyle.Top, Height = 10, BackColor = Color.Transparent };

            var pnlKpis = BuildKpiRow();
            var pnlGap2 = new Panel { Dock = DockStyle.Top, Height = 10, BackColor = Color.Transparent };

            var pnlToolbar = BuildToolbar();
            var pnlGap3 = new Panel { Dock = DockStyle.Top, Height = 10, BackColor = Color.Transparent };

            var pnlWorkspace = BuildWorkspace();
            var pnlFooter = BuildFooter();

            Controls.Add(pnlWorkspace);
            Controls.Add(pnlFooter);
            Controls.Add(pnlGap3);
            Controls.Add(pnlToolbar);
            Controls.Add(pnlGap2);
            Controls.Add(pnlKpis);
            Controls.Add(pnlGap1);
            Controls.Add(pnlHeader);
        }

        // =====================================================================
        // 1. HEADER BAR
        // =====================================================================
        private Panel BuildHeaderBar()
        {
            var pnl = new Panel
            {
                Dock = DockStyle.Top,
                Height = 54,
                BackColor = CardBg,
                Padding = new Padding(16, 8, 16, 8)
            };
            pnl.Paint += (s, e) =>
            {
                using var p = new Pen(BorderColor);
                e.Graphics.DrawRectangle(p, 0, 0, pnl.Width - 1, pnl.Height - 1);
            };

            var flpLeft = new FlowLayoutPanel
            {
                Dock = DockStyle.Left,
                AutoSize = true,
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = false,
                BackColor = Color.Transparent
            };

            var lblTitle = new Label
            {
                Text = "🚨 QUẢN LÝ SỰ CỐ & PHẢN HỒI",
                Font = new Font("Segoe UI", 12F, FontStyle.Bold),
                ForeColor = TextColor,
                AutoSize = true,
                UseMnemonic = false,
                Margin = new Padding(0, 8, 12, 0)
            };
            var lblSub = new Label
            {
                Text = "|   Tiếp nhận báo hỏng thiết bị, đánh giá dịch vụ từ hội viên & chuyển lịch bảo trì",
                Font = new Font("Segoe UI", 8.5F),
                ForeColor = MutedColor,
                AutoSize = true,
                UseMnemonic = false,
                Margin = new Padding(0, 11, 0, 0)
            };
            flpLeft.Controls.Add(lblTitle);
            flpLeft.Controls.Add(lblSub);
            pnl.Controls.Add(flpLeft);

            var flpRight = new FlowLayoutPanel
            {
                Dock = DockStyle.Right,
                AutoSize = true,
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = false,
                BackColor = Color.Transparent
            };

            var btnRefresh = new Button
            {
                Text = "🔄 Làm mới",
                Font = new Font("Segoe UI", 8.8F, FontStyle.Bold),
                ForeColor = TextColor,
                BackColor = ItemBg,
                Size = new Size(130, 36),
                FlatStyle = FlatStyle.Flat,
                Cursor = Cursors.Hand,
                UseMnemonic = false,
                Margin = new Padding(0, 1, 0, 0)
            };
            btnRefresh.FlatAppearance.BorderColor = BorderColor;
            btnRefresh.FlatAppearance.MouseOverBackColor = Color.FromArgb(241, 245, 249);
            btnRefresh.Click += (s, e) => ReloadFromDatabase();
            flpRight.Controls.Add(btnRefresh);

            pnl.Controls.Add(flpRight);
            return pnl;
        }

        // =====================================================================
        // 2. KPI CARDS ROW (4 CARDS)
        // =====================================================================
        private TableLayoutPanel BuildKpiRow()
        {
            var tbl = new TableLayoutPanel
            {
                Dock = DockStyle.Top,
                Height = 84,
                RowCount = 1,
                ColumnCount = 4,
                BackColor = Color.Transparent,
                Margin = new Padding(0)
            };

            tbl.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25f));
            tbl.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25f));
            tbl.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25f));
            tbl.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25f));

            _cardKpiNew = CreateKpiCard("CHỜ TIẾP NHẬN (NEW)", "0 ca", "Sự cố & phản hồi chưa xử lý", Red, out _lblKpiNewVal, out _lblKpiNewSub, true);
            var cardEquip = CreateKpiCard("SỰ CỐ THIẾT BỊ", "0 báo cáo", "0 ca đang chờ tiếp nhận", Orange, out _lblKpiEquipVal, out _lblKpiEquipSub);
            var cardService = CreateKpiCard("PHẢN HỒI DỊCH VỤ", "0 góp ý", "0 góp ý đang chờ tiếp nhận", Cyan, out _lblKpiServiceVal, out _lblKpiServiceSub);
            var cardRating = CreateKpiCard("ĐIỂM ĐÁNH GIÁ TB", "0.0 ★", "Từ 0 phản hồi có đánh giá", Yellow, out _lblKpiRatingVal, out _lblKpiRatingSub);

            tbl.Controls.Add(_cardKpiNew, 0, 0);
            tbl.Controls.Add(cardEquip, 1, 0);
            tbl.Controls.Add(cardService, 2, 0);
            tbl.Controls.Add(cardRating, 3, 0);

            return tbl;
        }

        private Panel CreateKpiCard(
            string title,
            string initVal,
            string sub,
            Color valColor,
            out Label outVal,
            out Label outSub,
            bool highlightAccent = false)
        {
            var pnl = new Panel
            {
                BackColor = highlightAccent ? Color.FromArgb(254, 242, 242) : CardBg,
                Dock = DockStyle.Fill,
                Margin = new Padding(3),
                Padding = new Padding(12, 8, 12, 8)
            };
            pnl.Paint += (s, e) =>
            {
                Color border = highlightAccent && _lblKpiNewVal != null && !_lblKpiNewVal.Text.StartsWith("0 ")
                    ? Color.FromArgb(252, 165, 165)
                    : BorderColor;
                using var p = new Pen(border, 1f);
                e.Graphics.DrawRectangle(p, 0, 0, pnl.Width - 1, pnl.Height - 1);
            };

            var lblTitle = new Label
            {
                Text = title,
                Font = new Font("Segoe UI", 7.5F, FontStyle.Bold),
                ForeColor = highlightAccent ? Color.FromArgb(185, 28, 28) : MutedColor,
                Dock = DockStyle.Top,
                Height = 16
            };

            var lblVal = new Label
            {
                Text = initVal,
                Font = new Font("Segoe UI", 14F, FontStyle.Bold),
                ForeColor = valColor,
                Dock = DockStyle.Top,
                Height = 27
            };
            outVal = lblVal;

            var lblSub = new Label
            {
                Text = sub,
                Font = new Font("Segoe UI", 7.5F),
                ForeColor = Color.FromArgb(100, 116, 139),
                Dock = DockStyle.Top,
                Height = 16
            };
            outSub = lblSub;

            pnl.Controls.Add(lblSub);
            pnl.Controls.Add(lblVal);
            pnl.Controls.Add(lblTitle);

            return pnl;
        }

        // =====================================================================
        // 3. TOOLBAR (QUICK TABS + DETAILED FILTERS)
        // =====================================================================
        private Panel BuildToolbar()
        {
            var pnl = new Panel
            {
                Dock = DockStyle.Top,
                Height = 92,
                BackColor = CardBg,
                Padding = new Padding(12, 8, 12, 8)
            };
            pnl.Paint += (s, e) =>
            {
                using var p = new Pen(BorderColor);
                e.Graphics.DrawRectangle(p, 0, 0, pnl.Width - 1, pnl.Height - 1);
            };

            // Row 1: Quick Tabs (left) & Search + Reset (right)
            var pnlRow1 = new Panel
            {
                Dock = DockStyle.Top,
                Height = 38,
                BackColor = Color.Transparent
            };

            var flpTabs = new FlowLayoutPanel
            {
                Dock = DockStyle.Left,
                AutoSize = true,
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = false,
                BackColor = Color.Transparent
            };

            _btnTabAll = CreateFilterTab("Tất cả", true, (s, e) => SwitchTab("All"));
            _btnTabNew = CreateFilterTab("● Chờ tiếp nhận", false, (s, e) => SwitchTab("New"));
            _btnTabEquipment = CreateFilterTab("⚙ Thiết bị", false, (s, e) => SwitchTab("Equipment"));
            _btnTabService = CreateFilterTab("★ Dịch vụ", false, (s, e) => SwitchTab("Service"));

            flpTabs.Controls.Add(_btnTabAll);
            flpTabs.Controls.Add(_btnTabNew);
            flpTabs.Controls.Add(_btnTabEquipment);
            flpTabs.Controls.Add(_btnTabService);
            pnlRow1.Controls.Add(flpTabs);

            var flpSearch = new FlowLayoutPanel
            {
                Dock = DockStyle.Right,
                AutoSize = true,
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = false,
                BackColor = Color.Transparent
            };

            var pnlSearchBox = new Panel
            {
                Size = new Size(280, 32),
                BackColor = ItemBg,
                Margin = new Padding(0, 1, 8, 0),
                Padding = new Padding(8, 5, 8, 4)
            };
            pnlSearchBox.Paint += (s, e) =>
            {
                using var p = new Pen(BorderColor);
                e.Graphics.DrawRectangle(p, 0, 0, pnlSearchBox.Width - 1, pnlSearchBox.Height - 1);
            };

            var lblSearchIcon = new Label
            {
                Text = "🔍",
                Font = new Font("Segoe UI Emoji", 8.8F),
                ForeColor = MutedColor,
                Dock = DockStyle.Left,
                Width = 22,
                TextAlign = ContentAlignment.MiddleLeft
            };

            _txtSearch = new TextBox
            {
                BorderStyle = BorderStyle.None,
                BackColor = ItemBg,
                ForeColor = TextColor,
                Font = new Font("Segoe UI", 9F),
                Dock = DockStyle.Fill,
                PlaceholderText = "Tìm mô tả, tên/mã máy, người gửi..."
            };
            _txtSearch.TextChanged += (s, e) =>
            {
                if (!_suppressEvents) ApplyFilterAndRender();
            };
            pnlSearchBox.Controls.Add(_txtSearch);
            pnlSearchBox.Controls.Add(lblSearchIcon);
            flpSearch.Controls.Add(pnlSearchBox);

            var btnReset = new Button
            {
                Text = "↺ Đặt lại",
                Font = new Font("Segoe UI", 8.5F, FontStyle.Bold),
                ForeColor = MutedColor,
                BackColor = ItemBg,
                Size = new Size(88, 32),
                FlatStyle = FlatStyle.Flat,
                Cursor = Cursors.Hand,
                Margin = new Padding(0, 1, 0, 0)
            };
            btnReset.FlatAppearance.BorderColor = BorderColor;
            btnReset.FlatAppearance.MouseOverBackColor = Color.FromArgb(241, 245, 249);
            btnReset.Click += (s, e) => ResetAllFilters(true);
            flpSearch.Controls.Add(btnReset);

            pnlRow1.Controls.Add(flpSearch);

            // Row 2: Branch, Star Rating, Date Range
            var pnlRow2 = new Panel
            {
                Dock = DockStyle.Bottom,
                Height = 36,
                BackColor = Color.Transparent,
                Padding = new Padding(0, 4, 0, 0)
            };

            var flpDetails = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = false,
                BackColor = Color.Transparent
            };

            flpDetails.Controls.Add(new Label
            {
                Text = "Chi nhánh:",
                Font = new Font("Segoe UI", 8.5F, FontStyle.Bold),
                ForeColor = MutedColor,
                AutoSize = true,
                Margin = new Padding(0, 7, 6, 0)
            });

            _cboBranch = new ComboBox
            {
                Size = new Size(195, 28),
                BackColor = ItemBg,
                ForeColor = TextColor,
                Font = new Font("Segoe UI", 8.5F),
                DropDownStyle = ComboBoxStyle.DropDownList,
                FlatStyle = FlatStyle.Flat,
                Margin = new Padding(0, 2, 16, 0)
            };
            _cboBranch.SelectedIndexChanged += (s, e) =>
            {
                if (!_suppressEvents) ApplyFilterAndRender();
            };
            flpDetails.Controls.Add(_cboBranch);

            flpDetails.Controls.Add(new Label
            {
                Text = "Mức sao (Dịch vụ):",
                Font = new Font("Segoe UI", 8.5F, FontStyle.Bold),
                ForeColor = MutedColor,
                AutoSize = true,
                Margin = new Padding(0, 7, 6, 0)
            });

            _cboRating = new ComboBox
            {
                Size = new Size(175, 28),
                BackColor = ItemBg,
                ForeColor = TextColor,
                Font = new Font("Segoe UI", 8.5F),
                DropDownStyle = ComboBoxStyle.DropDownList,
                FlatStyle = FlatStyle.Flat,
                Margin = new Padding(0, 2, 16, 0)
            };
            _cboRating.Items.AddRange(new object[]
            {
                new RatingFilterOption { Value = null, Text = "Tất cả mức sao" },
                new RatingFilterOption { Value = 0, Text = "Có đánh giá sao (★)" },
                new RatingFilterOption { Value = 5, Text = "★★★★★ (5 sao)" },
                new RatingFilterOption { Value = 4, Text = "★★★★☆ (4 sao)" },
                new RatingFilterOption { Value = 3, Text = "★★★☆☆ (3 sao)" },
                new RatingFilterOption { Value = 2, Text = "★★☆☆☆ (2 sao)" },
                new RatingFilterOption { Value = 1, Text = "★☆☆☆☆ (1 sao)" }
            });
            _cboRating.SelectedIndex = 0;
            _cboRating.SelectedIndexChanged += (s, e) =>
            {
                if (!_suppressEvents) ApplyFilterAndRender();
            };
            flpDetails.Controls.Add(_cboRating);

            _chkDateFilter = new CheckBox
            {
                Text = "Khoảng thời gian:",
                Font = new Font("Segoe UI", 8.5F, FontStyle.Bold),
                ForeColor = MutedColor,
                AutoSize = true,
                Checked = false,
                Cursor = Cursors.Hand,
                Margin = new Padding(0, 6, 6, 0)
            };
            _chkDateFilter.CheckedChanged += (s, e) =>
            {
                _dtpFrom.Enabled = _chkDateFilter.Checked;
                _dtpTo.Enabled = _chkDateFilter.Checked;
                if (!_suppressEvents) ApplyFilterAndRender();
            };
            flpDetails.Controls.Add(_chkDateFilter);

            _dtpFrom = new DateTimePicker
            {
                Size = new Size(118, 28),
                Font = new Font("Segoe UI", 8.5F),
                Format = DateTimePickerFormat.Custom,
                CustomFormat = "dd/MM/yyyy",
                Value = DateTime.Today.AddMonths(-2),
                Enabled = false,
                Margin = new Padding(0, 2, 6, 0)
            };
            _dtpFrom.ValueChanged += (s, e) =>
            {
                if (!_suppressEvents && _chkDateFilter.Checked) ApplyFilterAndRender();
            };
            flpDetails.Controls.Add(_dtpFrom);

            flpDetails.Controls.Add(new Label
            {
                Text = "→",
                Font = new Font("Segoe UI", 9F, FontStyle.Bold),
                ForeColor = MutedColor,
                AutoSize = true,
                Margin = new Padding(0, 6, 6, 0)
            });

            _dtpTo = new DateTimePicker
            {
                Size = new Size(118, 28),
                Font = new Font("Segoe UI", 8.5F),
                Format = DateTimePickerFormat.Custom,
                CustomFormat = "dd/MM/yyyy",
                Value = DateTime.Today,
                Enabled = false,
                Margin = new Padding(0, 2, 0, 0)
            };
            _dtpTo.ValueChanged += (s, e) =>
            {
                if (!_suppressEvents && _chkDateFilter.Checked) ApplyFilterAndRender();
            };
            flpDetails.Controls.Add(_dtpTo);

            pnlRow2.Controls.Add(flpDetails);

            pnl.Controls.Add(pnlRow2);
            pnl.Controls.Add(pnlRow1);
            return pnl;
        }

        private Button CreateFilterTab(string text, bool active, EventHandler onClick)
        {
            var btn = new Button
            {
                Text = text,
                Font = new Font("Segoe UI", 8.5F, FontStyle.Bold),
                ForeColor = active ? Orange : MutedColor,
                BackColor = active ? Color.FromArgb(255, 247, 237) : Color.White,
                FlatStyle = FlatStyle.Flat,
                Height = 32,
                AutoSize = true,
                Cursor = Cursors.Hand,
                Margin = new Padding(0, 1, 6, 0),
                Padding = new Padding(10, 0, 10, 0)
            };
            btn.FlatAppearance.BorderColor = active ? Orange : BorderColor;
            btn.FlatAppearance.BorderSize = 1;
            btn.Click += onClick;
            return btn;
        }

        private void SwitchTab(string tabKey)
        {
            _quickTab = tabKey;
            UpdateTabVisuals();
            ApplyFilterAndRender();
        }

        private void UpdateTabVisuals()
        {
            SetTabStyle(_btnTabAll, _quickTab == "All", Orange);
            SetTabStyle(_btnTabNew, _quickTab == "New", Red);
            SetTabStyle(_btnTabEquipment, _quickTab == "Equipment", Orange);
            SetTabStyle(_btnTabService, _quickTab == "Service", Cyan);
        }

        private static void SetTabStyle(Button btn, bool active, Color activeColor)
        {
            btn.ForeColor = active ? activeColor : MutedColor;
            btn.BackColor = active ? Color.FromArgb(28, activeColor.R, activeColor.G, activeColor.B) : Color.White;
            btn.FlatAppearance.BorderColor = active ? activeColor : BorderColor;
        }

        private void ResetAllFilters(bool rerender)
        {
            _suppressEvents = true;
            _quickTab = "All";
            _txtSearch.Text = string.Empty;
            if (_cboBranch.Items.Count > 0) _cboBranch.SelectedIndex = 0;
            if (_cboRating.Items.Count > 0) _cboRating.SelectedIndex = 0;
            _chkDateFilter.Checked = false;
            _dtpFrom.Enabled = false;
            _dtpTo.Enabled = false;
            _dtpFrom.Value = DateTime.Today.AddMonths(-2);
            _dtpTo.Value = DateTime.Today;
            UpdateTabVisuals();
            _suppressEvents = false;

            if (rerender) ApplyFilterAndRender();
        }

        private void PopulateBranchCombo()
        {
            int prevBranchId = (_cboBranch.SelectedItem is BranchLookupDto prev) ? prev.BranchID : 0;

            _cboBranch.Items.Clear();
            _cboBranch.Items.Add(new BranchLookupDto { BranchID = 0, BranchName = "Tất cả chi nhánh" });
            foreach (var b in _branches)
            {
                _cboBranch.Items.Add(b);
            }
            _cboBranch.DisplayMember = "BranchName";
            _cboBranch.ValueMember = "BranchID";

            var match = _branches.FirstOrDefault(b => b.BranchID == prevBranchId);
            if (match != null) _cboBranch.SelectedItem = match;
            else _cboBranch.SelectedIndex = 0;
        }

        // =====================================================================
        // 4. WORKSPACE (LEFT DATA GRID + RIGHT DETAIL PANEL)
        // =====================================================================
        private Panel BuildWorkspace()
        {
            var pnl = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = Color.Transparent
            };

            var pnlGrid = BuildGridContainer();
            var pnlGap = new Panel { Dock = DockStyle.Right, Width = 10, BackColor = Color.Transparent };
            var pnlDetail = BuildDetailPanel();

            pnl.Controls.Add(pnlGrid);
            pnl.Controls.Add(pnlGap);
            pnl.Controls.Add(pnlDetail);

            return pnl;
        }

        private Panel BuildGridContainer()
        {
            var pnl = new Panel
            {
                BackColor = CardBg,
                Dock = DockStyle.Fill,
                Padding = new Padding(1)
            };
            pnl.Paint += (s, e) =>
            {
                using var p = new Pen(BorderColor, 1f);
                e.Graphics.DrawRectangle(p, 0, 0, pnl.Width - 1, pnl.Height - 1);
            };

            _grid = new DataGridView
            {
                Dock = DockStyle.Fill,
                BackgroundColor = CardBg,
                BorderStyle = BorderStyle.None,
                CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal,
                GridColor = BorderColor,
                EnableHeadersVisualStyles = false,
                AllowUserToAddRows = false,
                AllowUserToDeleteRows = false,
                AllowUserToResizeRows = false,
                ReadOnly = true,
                SelectionMode = DataGridViewSelectionMode.FullRowSelect,
                MultiSelect = false,
                RowHeadersVisible = false,
                AutoGenerateColumns = false,
                RowTemplate = { Height = 44 },
                AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill
            };

            _grid.ColumnHeadersDefaultCellStyle.BackColor = Color.FromArgb(248, 250, 252);
            _grid.ColumnHeadersDefaultCellStyle.ForeColor = MutedColor;
            _grid.ColumnHeadersDefaultCellStyle.SelectionBackColor = Color.FromArgb(248, 250, 252);
            _grid.ColumnHeadersDefaultCellStyle.SelectionForeColor = MutedColor;
            _grid.ColumnHeadersDefaultCellStyle.Font = new Font("Segoe UI", 8F, FontStyle.Bold);
            _grid.ColumnHeadersDefaultCellStyle.Padding = new Padding(8, 0, 8, 0);
            _grid.ColumnHeadersHeight = 38;
            _grid.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing;

            _grid.DefaultCellStyle.BackColor = CardBg;
            _grid.DefaultCellStyle.ForeColor = TextColor;
            _grid.DefaultCellStyle.Font = new Font("Segoe UI", 8.8F);
            _grid.DefaultCellStyle.SelectionBackColor = Color.FromArgb(239, 246, 255);
            _grid.DefaultCellStyle.SelectionForeColor = TextColor;
            _grid.DefaultCellStyle.Padding = new Padding(8, 0, 8, 0);

            _grid.Columns.Add(new DataGridViewTextBoxColumn
            {
                Name = "colId",
                HeaderText = "MÃ",
                FillWeight = 42,
                MinimumWidth = 54,
                DefaultCellStyle = { ForeColor = Cyan, Font = new Font("Segoe UI", 8.8F, FontStyle.Bold), Alignment = DataGridViewContentAlignment.MiddleCenter },
                HeaderCell = { Style = { Alignment = DataGridViewContentAlignment.MiddleCenter } }
            });

            _grid.Columns.Add(new DataGridViewTextBoxColumn
            {
                Name = "colCategory",
                HeaderText = "PHÂN LOẠI",
                FillWeight = 76,
                MinimumWidth = 96,
                HeaderCell = { Style = { Alignment = DataGridViewContentAlignment.MiddleCenter } }
            });

            _grid.Columns.Add(new DataGridViewTextBoxColumn
            {
                Name = "colBranch",
                HeaderText = "CHI NHÁNH",
                FillWeight = 95,
                MinimumWidth = 115,
                DefaultCellStyle = { ForeColor = MutedColor }
            });

            _grid.Columns.Add(new DataGridViewTextBoxColumn
            {
                Name = "colTarget",
                HeaderText = "ĐỐI TƯỢNG",
                FillWeight = 135,
                MinimumWidth = 160,
                DefaultCellStyle = { ForeColor = TextColor, Font = new Font("Segoe UI", 8.8F, FontStyle.Bold) }
            });

            _grid.Columns.Add(new DataGridViewTextBoxColumn
            {
                Name = "colRating",
                HeaderText = "ĐÁNH GIÁ",
                FillWeight = 62,
                MinimumWidth = 76,
                DefaultCellStyle = { Alignment = DataGridViewContentAlignment.MiddleCenter },
                HeaderCell = { Style = { Alignment = DataGridViewContentAlignment.MiddleCenter } }
            });

            _grid.Columns.Add(new DataGridViewTextBoxColumn
            {
                Name = "colReporter",
                HeaderText = "NGƯỜI GỬI",
                FillWeight = 105,
                MinimumWidth = 130,
                DefaultCellStyle = { ForeColor = TextColor }
            });

            _grid.Columns.Add(new DataGridViewTextBoxColumn
            {
                Name = "colDate",
                HeaderText = "NGÀY GỬI",
                FillWeight = 82,
                MinimumWidth = 105,
                DefaultCellStyle = { ForeColor = MutedColor, Alignment = DataGridViewContentAlignment.MiddleCenter },
                HeaderCell = { Style = { Alignment = DataGridViewContentAlignment.MiddleCenter } }
            });

            _grid.Columns.Add(new DataGridViewTextBoxColumn
            {
                Name = "colStatus",
                HeaderText = "TRẠNG THÁI",
                FillWeight = 92,
                MinimumWidth = 118,
                HeaderCell = { Style = { Alignment = DataGridViewContentAlignment.MiddleCenter } }
            });

            _grid.CellPainting += Grid_CellPainting;
            _grid.SelectionChanged += Grid_SelectionChanged;

            pnl.Controls.Add(_grid);
            return pnl;
        }

        private Panel BuildDetailPanel()
        {
            var pnlOuter = new Panel
            {
                Dock = DockStyle.Right,
                Width = 415,
                BackColor = CardBg,
                Padding = new Padding(14)
            };
            pnlOuter.Paint += (s, e) =>
            {
                using var p = new Pen(BorderColor, 1f);
                e.Graphics.DrawRectangle(p, 0, 0, pnlOuter.Width - 1, pnlOuter.Height - 1);
            };

            // Empty State
            _pnlDetailEmpty = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = Color.Transparent,
                Visible = true
            };
            var lblEmpty = new Label
            {
                Text = "Chọn một sự cố hoặc phản hồi\ntừ bảng danh sách để xem chi tiết và xử lý.",
                Font = new Font("Segoe UI", 9.5F),
                ForeColor = MutedColor,
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleCenter
            };
            _pnlDetailEmpty.Controls.Add(lblEmpty);
            pnlOuter.Controls.Add(_pnlDetailEmpty);

            // Content State
            _pnlDetailContent = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = Color.Transparent,
                AutoScroll = true,
                Visible = false
            };

            // Header Row
            var pnlDetailHeader = new Panel
            {
                Dock = DockStyle.Top,
                Height = 32,
                BackColor = Color.Transparent
            };
            var lblDetailTitle = new Label
            {
                Text = "📋 CHI TIẾT & XỬ LÝ",
                Font = new Font("Segoe UI", 10.5F, FontStyle.Bold),
                ForeColor = TextColor,
                Dock = DockStyle.Left,
                AutoSize = true,
                TextAlign = ContentAlignment.MiddleLeft
            };
            _lblDetailCode = new Label
            {
                Text = "#0",
                Font = new Font("Consolas", 11F, FontStyle.Bold),
                ForeColor = Cyan,
                Dock = DockStyle.Right,
                AutoSize = true,
                TextAlign = ContentAlignment.MiddleRight
            };
            pnlDetailHeader.Controls.Add(_lblDetailCode);
            pnlDetailHeader.Controls.Add(lblDetailTitle);

            // Badges Strip
            var flpBadges = new FlowLayoutPanel
            {
                Dock = DockStyle.Top,
                Height = 34,
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = false,
                BackColor = Color.Transparent,
                Padding = new Padding(0, 4, 0, 4)
            };
            _lblDetailCatBadge = CreatePillLabel(Orange);
            _lblDetailStatusBadge = CreatePillLabel(Red);
            _lblDetailRatingBadge = CreatePillLabel(Yellow);
            flpBadges.Controls.Add(_lblDetailCatBadge);
            flpBadges.Controls.Add(_lblDetailStatusBadge);
            flpBadges.Controls.Add(_lblDetailRatingBadge);

            // Metadata Info Card
            var pnlMeta = new Panel
            {
                Dock = DockStyle.Top,
                Height = 148,
                BackColor = ItemBg,
                Padding = new Padding(10, 8, 10, 8)
            };
            pnlMeta.Paint += (s, e) =>
            {
                using var p = new Pen(BorderColor);
                e.Graphics.DrawRectangle(p, 0, 0, pnlMeta.Width - 1, pnlMeta.Height - 1);
            };

            var tblMeta = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 2,
                RowCount = 6,
                BackColor = Color.Transparent
            };
            tblMeta.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 108f));
            tblMeta.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            for (int r = 0; r < 6; r++)
                tblMeta.RowStyles.Add(new RowStyle(SizeType.Absolute, 21f));

            AddMetaRow(tblMeta, 0, "Chi nhánh:", out _lblDetailBranch, TextColor, true);
            AddMetaRow(tblMeta, 1, "Đối tượng:", out _lblDetailTarget, TextColor, true);
            AddMetaRow(tblMeta, 2, "Tình trạng máy:", out _lblDetailEquipState, Cyan, false);
            AddMetaRow(tblMeta, 3, "Người gửi:", out _lblDetailReporter, TextColor, false);
            AddMetaRow(tblMeta, 4, "Ngày gửi:", out _lblDetailReportDate, MutedColor, false);
            AddMetaRow(tblMeta, 5, "Tiếp nhận lúc:", out _lblDetailResolvedDate, MutedColor, false);

            pnlMeta.Controls.Add(tblMeta);

            // Description Section
            var pnlDescSection = new Panel
            {
                Dock = DockStyle.Top,
                Height = 114,
                BackColor = Color.Transparent,
                Padding = new Padding(0, 10, 0, 0)
            };
            var lblDescCap = new Label
            {
                Text = "NỘI DUNG BÁO HỎNG / PHẢN ÁNH",
                Font = new Font("Segoe UI", 7.8F, FontStyle.Bold),
                ForeColor = MutedColor,
                Dock = DockStyle.Top,
                Height = 18
            };
            var pnlDescBox = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = ItemBg,
                Padding = new Padding(8, 6, 8, 6)
            };
            pnlDescBox.Paint += (s, e) =>
            {
                using var p = new Pen(BorderColor);
                e.Graphics.DrawRectangle(p, 0, 0, pnlDescBox.Width - 1, pnlDescBox.Height - 1);
            };
            _txtDetailDescription = new TextBox
            {
                Dock = DockStyle.Fill,
                Multiline = true,
                ReadOnly = true,
                BorderStyle = BorderStyle.None,
                BackColor = ItemBg,
                ForeColor = TextColor,
                Font = new Font("Segoe UI", 9F),
                ScrollBars = ScrollBars.Vertical
            };
            pnlDescBox.Controls.Add(_txtDetailDescription);
            pnlDescSection.Controls.Add(pnlDescBox);
            pnlDescSection.Controls.Add(lblDescCap);

            // Admin Note Section
            var pnlNoteSection = new Panel
            {
                Dock = DockStyle.Top,
                Height = 140,
                BackColor = Color.Transparent,
                Padding = new Padding(0, 10, 0, 0)
            };
            var lblNoteCap = new Label
            {
                Text = "PHẢN HỒI CỦA QUẢN LÝ (NOTE)",
                Font = new Font("Segoe UI", 7.8F, FontStyle.Bold),
                ForeColor = Orange,
                Dock = DockStyle.Top,
                Height = 18
            };
            var lblNoteHint = new Label
            {
                Text = "Hội viên sẽ đọc trực tiếp nội dung này trong lịch sử sự cố.",
                Font = new Font("Segoe UI", 7.5F, FontStyle.Italic),
                ForeColor = MutedColor,
                Dock = DockStyle.Top,
                Height = 16
            };
            var pnlNoteBox = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = ItemBg,
                Padding = new Padding(8, 6, 8, 6)
            };
            pnlNoteBox.Paint += (s, e) =>
            {
                using var p = new Pen(BorderColor);
                e.Graphics.DrawRectangle(p, 0, 0, pnlNoteBox.Width - 1, pnlNoteBox.Height - 1);
            };
            _txtAdminNote = new TextBox
            {
                Dock = DockStyle.Fill,
                Multiline = true,
                MaxLength = 500,
                BorderStyle = BorderStyle.None,
                BackColor = ItemBg,
                ForeColor = TextColor,
                Font = new Font("Segoe UI", 9F),
                ScrollBars = ScrollBars.Vertical,
                PlaceholderText = "Nhập hướng xử lý hoặc phản hồi gửi tới hội viên..."
            };
            pnlNoteBox.Controls.Add(_txtAdminNote);
            pnlNoteSection.Controls.Add(pnlNoteBox);
            pnlNoteSection.Controls.Add(lblNoteHint);
            pnlNoteSection.Controls.Add(lblNoteCap);

            // Notification Opt-in & Actions Section
            var pnlActions = new Panel
            {
                Dock = DockStyle.Top,
                Height = 128,
                BackColor = Color.Transparent,
                Padding = new Padding(0, 8, 0, 0)
            };

            _chkSendNotification = new CheckBox
            {
                Text = "🔔 Gửi thông báo phản hồi về tài khoản hội viên",
                Font = new Font("Segoe UI", 8.2F),
                ForeColor = Color.FromArgb(51, 65, 85),
                Dock = DockStyle.Top,
                Height = 24,
                Checked = true,
                Cursor = Cursors.Hand
            };

            var pnlBtnGap1 = new Panel { Dock = DockStyle.Top, Height = 6, BackColor = Color.Transparent };

            _btnAcknowledge = new Button
            {
                Text = "✅ Tiếp nhận & Phản hồi",
                Font = new Font("Segoe UI", 9.5F, FontStyle.Bold),
                ForeColor = Color.White,
                BackColor = Orange,
                Dock = DockStyle.Top,
                Height = 38,
                FlatStyle = FlatStyle.Flat,
                Cursor = Cursors.Hand
            };
            _btnAcknowledge.FlatAppearance.BorderSize = 0;
            _btnAcknowledge.FlatAppearance.MouseOverBackColor = Color.FromArgb(234, 88, 12);
            _btnAcknowledge.Click += BtnAcknowledge_Click;

            var pnlBtnGap2 = new Panel { Dock = DockStyle.Top, Height = 8, BackColor = Color.Transparent };

            _btnCreateMaintenance = new Button
            {
                Text = "🔧 Tạo phiếu bảo trì thiết bị",
                Font = new Font("Segoe UI", 9F, FontStyle.Bold),
                ForeColor = Color.FromArgb(29, 78, 216),
                BackColor = Color.FromArgb(239, 246, 255),
                Dock = DockStyle.Top,
                Height = 38,
                FlatStyle = FlatStyle.Flat,
                Cursor = Cursors.Hand,
                Visible = false
            };
            _btnCreateMaintenance.FlatAppearance.BorderColor = Blue;
            _btnCreateMaintenance.FlatAppearance.BorderSize = 1;
            _btnCreateMaintenance.FlatAppearance.MouseOverBackColor = Color.FromArgb(219, 234, 254);
            _btnCreateMaintenance.Click += BtnCreateMaintenance_Click;

            pnlActions.Controls.Add(_btnCreateMaintenance);
            pnlActions.Controls.Add(pnlBtnGap2);
            pnlActions.Controls.Add(_btnAcknowledge);
            pnlActions.Controls.Add(pnlBtnGap1);
            pnlActions.Controls.Add(_chkSendNotification);

            // Stack bottom-to-top for DockStyle.Top
            _pnlDetailContent.Controls.Add(pnlActions);
            _pnlDetailContent.Controls.Add(pnlNoteSection);
            _pnlDetailContent.Controls.Add(pnlDescSection);
            _pnlDetailContent.Controls.Add(pnlMeta);
            _pnlDetailContent.Controls.Add(flpBadges);
            _pnlDetailContent.Controls.Add(pnlDetailHeader);

            pnlOuter.Controls.Add(_pnlDetailContent);
            return pnlOuter;
        }

        private static Label CreatePillLabel(Color accentColor)
        {
            return new Label
            {
                AutoSize = true,
                Font = new Font("Segoe UI", 8F, FontStyle.Bold),
                ForeColor = accentColor,
                BackColor = Color.FromArgb(241, 245, 249),
                Padding = new Padding(8, 3, 8, 3),
                Margin = new Padding(0, 0, 6, 0)
            };
        }

        private static void AddMetaRow(TableLayoutPanel tbl, int row, string caption, out Label valueLabel, Color valColor, bool bold)
        {
            var lblCap = new Label
            {
                Text = caption,
                Font = new Font("Segoe UI", 8.2F),
                ForeColor = MutedColor,
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleLeft
            };
            valueLabel = new Label
            {
                Text = "-",
                Font = new Font("Segoe UI", 8.5F, bold ? FontStyle.Bold : FontStyle.Regular),
                ForeColor = valColor,
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleLeft,
                AutoEllipsis = true
            };
            tbl.Controls.Add(lblCap, 0, row);
            tbl.Controls.Add(valueLabel, 1, row);
        }

        // =====================================================================
        // 5. FOOTER
        // =====================================================================
        private Panel BuildFooter()
        {
            var pnl = new Panel
            {
                Dock = DockStyle.Bottom,
                Height = 26,
                BackColor = Color.Transparent,
                Padding = new Padding(4, 4, 4, 0)
            };

            _lblFooterCount = new Label
            {
                Text = "Hiển thị 0 sự cố & phản hồi",
                Font = new Font("Segoe UI", 8.2F),
                ForeColor = MutedColor,
                Dock = DockStyle.Left,
                AutoSize = true
            };
            pnl.Controls.Add(_lblFooterCount);

            var lblHint = new Label
            {
                Text = "💡 Sự cố thiết bị có thể mở nhanh Phiếu bảo trì • Phản hồi sẽ tự động thông báo tới hội viên",
                Font = new Font("Segoe UI", 8F, FontStyle.Italic),
                ForeColor = Color.FromArgb(148, 163, 184),
                Dock = DockStyle.Right,
                AutoSize = true
            };
            pnl.Controls.Add(lblHint);

            return pnl;
        }

        // =====================================================================
        // FILTERING, KPI & RENDERING
        // =====================================================================
        private void UpdateKpisAndTabs()
        {
            var summary = IncidentService.Instance.GetSummary(_allIncidents);

            _lblKpiNewVal.Text = $"{summary.NewCount} ca";
            _lblKpiNewVal.ForeColor = summary.NewCount > 0 ? Red : Green;
            _lblKpiNewSub.Text = summary.NewCount > 0
                ? "Cần quản lý xem và tiếp nhận ngay"
                : "Tất cả sự cố & phản hồi đã xử lý";
            _cardKpiNew.BackColor = summary.NewCount > 0 ? Color.FromArgb(254, 242, 242) : CardBg;
            _cardKpiNew.Invalidate();

            _lblKpiEquipVal.Text = $"{summary.EquipmentCount} báo cáo";
            _lblKpiEquipSub.Text = $"{summary.EquipmentNewCount} ca đang chờ tiếp nhận";

            _lblKpiServiceVal.Text = $"{summary.ServiceCount} góp ý";
            _lblKpiServiceSub.Text = $"{summary.ServiceNewCount} góp ý đang chờ tiếp nhận";

            _lblKpiRatingVal.Text = summary.RatedCount > 0 ? $"{summary.AverageRating:F1} ★" : "- ★";
            _lblKpiRatingSub.Text = $"Từ {summary.RatedCount} phản hồi có đánh giá";

            _btnTabAll.Text = $"Tất cả ({summary.TotalCount})";
            _btnTabNew.Text = $"🔴 Chờ tiếp nhận ({summary.NewCount})";
            _btnTabEquipment.Text = $"🔧 Thiết bị ({summary.EquipmentCount})";
            _btnTabService.Text = $"⭐ Dịch vụ ({summary.ServiceCount})";
        }

        private void ApplyFilterAndRender(int? preferIncidentId = null)
        {
            int? selectedBranchId = (_cboBranch.SelectedItem is BranchLookupDto b && b.BranchID > 0)
                ? b.BranchID
                : null;

            int? ratingFilter = (_cboRating.SelectedItem is RatingFilterOption rOpt)
                ? rOpt.Value
                : null;

            DateTime? fromDate = _chkDateFilter.Checked ? _dtpFrom.Value.Date : null;
            DateTime? toDate = _chkDateFilter.Checked ? _dtpTo.Value.Date : null;
            if (fromDate.HasValue && toDate.HasValue && fromDate.Value > toDate.Value)
            {
                (fromDate, toDate) = (toDate, fromDate);
            }

            var filter = new IncidentFilterDto
            {
                QuickTab = _quickTab,
                BranchID = selectedBranchId,
                RatingFilter = ratingFilter,
                FromDate = fromDate,
                ToDate = toDate,
                SearchKeyword = _txtSearch.Text.Trim()
            };

            _filteredIncidents = IncidentService.Instance.GetIncidents(filter);

            _grid.SelectionChanged -= Grid_SelectionChanged;
            _grid.Rows.Clear();

            foreach (var item in _filteredIncidents)
            {
                int rowIdx = _grid.Rows.Add(
                    item.CodeDisplay,
                    item.CategoryDisplay,
                    item.BranchName,
                    item.TargetDisplay,
                    item.RatingDisplay,
                    item.ReporterDisplay,
                    item.ReportDateDisplay,
                    item.StatusDisplay
                );
                _grid.Rows[rowIdx].Tag = item;
            }
            _grid.SelectionChanged += Grid_SelectionChanged;

            int targetId = preferIncidentId ?? _selectedIncident?.IncidentID ?? 0;
            if (targetId > 0 && SelectGridRowById(targetId))
            {
                // selected target row
            }
            else if (_grid.Rows.Count > 0)
            {
                _grid.Rows[0].Selected = true;
                UpdateDetailPanel(_grid.Rows[0].Tag as IncidentDto);
            }
            else
            {
                UpdateDetailPanel(null);
            }

            int pendingInFiltered = _filteredIncidents.Count(x => x.IsNew);
            _lblFooterCount.Text = $"Hiển thị {_filteredIncidents.Count} / {_allIncidents.Count} sự cố & phản hồi  •  {pendingInFiltered} ca chờ tiếp nhận";
        }

        private bool SelectGridRowById(int incidentId)
        {
            foreach (DataGridViewRow row in _grid.Rows)
            {
                if (row.Tag is IncidentDto dto && dto.IncidentID == incidentId)
                {
                    row.Selected = true;
                    if (row.Cells.Count > 0 && row.Visible)
                        _grid.CurrentCell = row.Cells[0];
                    UpdateDetailPanel(dto);
                    return true;
                }
            }
            return false;
        }

        private void Grid_SelectionChanged(object? sender, EventArgs e)
        {
            if (_grid.SelectedRows.Count > 0 && _grid.SelectedRows[0].Tag is IncidentDto item)
            {
                UpdateDetailPanel(item);
            }
            else
            {
                UpdateDetailPanel(null);
            }
        }

        private void UpdateDetailPanel(IncidentDto? item)
        {
            _selectedIncident = item;
            if (item == null)
            {
                _pnlDetailContent.Visible = false;
                _pnlDetailEmpty.Visible = true;
                return;
            }

            _pnlDetailEmpty.Visible = false;
            _pnlDetailContent.Visible = true;

            _lblDetailCode.Text = item.CodeDisplay;

            // Category Pill
            if (item.IsEquipment)
            {
                _lblDetailCatBadge.Text = "🔧 Báo hỏng thiết bị";
                _lblDetailCatBadge.ForeColor = Color.FromArgb(234, 88, 12);
                _lblDetailCatBadge.BackColor = Color.FromArgb(255, 247, 237);
            }
            else
            {
                _lblDetailCatBadge.Text = "⭐ Phản hồi dịch vụ";
                _lblDetailCatBadge.ForeColor = Color.FromArgb(3, 105, 161);
                _lblDetailCatBadge.BackColor = Color.FromArgb(224, 242, 254);
            }

            // Status Pill
            if (item.IsNew)
            {
                _lblDetailStatusBadge.Text = "● Chờ tiếp nhận (New)";
                _lblDetailStatusBadge.ForeColor = Color.FromArgb(185, 28, 28);
                _lblDetailStatusBadge.BackColor = Color.FromArgb(254, 226, 226);
            }
            else
            {
                _lblDetailStatusBadge.Text = "✓ Đã tiếp nhận";
                _lblDetailStatusBadge.ForeColor = Color.FromArgb(21, 128, 61);
                _lblDetailStatusBadge.BackColor = Color.FromArgb(220, 252, 231);
            }

            // Rating Pill
            if (item.Rating.HasValue && item.Rating.Value >= 1 && item.Rating.Value <= 5)
            {
                _lblDetailRatingBadge.Visible = true;
                _lblDetailRatingBadge.Text = $"{new string('★', item.Rating.Value)}{new string('☆', 5 - item.Rating.Value)} ({item.Rating.Value}/5)";
                _lblDetailRatingBadge.ForeColor = Color.FromArgb(180, 83, 9);
                _lblDetailRatingBadge.BackColor = Color.FromArgb(254, 243, 199);
            }
            else
            {
                _lblDetailRatingBadge.Visible = false;
            }

            _lblDetailBranch.Text = item.BranchName;
            _lblDetailTarget.Text = item.TargetDisplay;

            if (item.IsEquipment)
            {
                string eqState = !string.IsNullOrWhiteSpace(item.EquipmentStatus) ? item.EquipmentStatus : "Chưa rõ";
                string roomInfo = !string.IsNullOrWhiteSpace(item.RoomName) ? $" • {item.RoomName}" : string.Empty;
                _lblDetailEquipState.Text = $"{eqState}{roomInfo}";
                _lblDetailEquipState.ForeColor = eqState == "Tốt" ? Green : (eqState == "Hỏng hóc" ? Red : Yellow);
            }
            else
            {
                _lblDetailEquipState.Text = "Không áp dụng (Dịch vụ)";
                _lblDetailEquipState.ForeColor = MutedColor;
            }

            _lblDetailReporter.Text = !string.IsNullOrWhiteSpace(item.ReporterPhone)
                ? $"{item.ReporterDisplay} • {item.ReporterPhone}"
                : item.ReporterDisplay;

            _lblDetailReportDate.Text = item.ReportDateDisplay;
            _lblDetailResolvedDate.Text = item.ResolvedDateDisplay;
            _lblDetailResolvedDate.ForeColor = item.IsNew ? Yellow : Green;

            _txtDetailDescription.Text = item.Description;
            _txtAdminNote.Text = item.Note;

            if (item.IsNew)
            {
                _btnAcknowledge.Text = "✅ Tiếp nhận & Phản hồi";
                _btnAcknowledge.BackColor = Orange;
            }
            else
            {
                _btnAcknowledge.Text = "💾 Cập nhật phản hồi";
                _btnAcknowledge.BackColor = Color.FromArgb(22, 163, 74);
            }

            _btnCreateMaintenance.Visible = item.IsEquipment && item.EquipmentID.HasValue && item.EquipmentID.Value > 0;
        }

        // =====================================================================
        // CUSTOM GRID PAINTING (PILL BADGES & STARS)
        // =====================================================================
        private void Grid_CellPainting(object? sender, DataGridViewCellPaintingEventArgs e)
        {
            if (e.RowIndex < 0 || e.Graphics == null) return;
            if (_grid.Rows[e.RowIndex].Tag is not IncidentDto item) return;

            if (e.ColumnIndex == _grid.Columns["colCategory"].Index)
            {
                e.PaintBackground(e.ClipBounds, true);
                Color bg = item.IsEquipment ? Color.FromArgb(255, 247, 237) : Color.FromArgb(224, 242, 254);
                Color border = item.IsEquipment ? Color.FromArgb(253, 186, 116) : Color.FromArgb(125, 211, 252);
                Color fg = item.IsEquipment ? Color.FromArgb(234, 88, 12) : Color.FromArgb(3, 105, 161);
                string label = item.IsEquipment ? "🔧 Thiết bị" : "⭐ Dịch vụ";
                DrawPill(e.Graphics, e.CellBounds, bg, border, fg, label, 92);
                e.Handled = true;
                return;
            }

            if (e.ColumnIndex == _grid.Columns["colRating"].Index)
            {
                e.PaintBackground(e.ClipBounds, true);
                string text = item.Rating.HasValue && item.Rating.Value >= 1
                    ? $"{item.Rating.Value} ★"
                    : "—";
                Color fg = item.Rating.HasValue
                    ? (item.Rating.Value >= 4 ? Green : (item.Rating.Value == 3 ? Yellow : Red))
                    : MutedColor;
                using var brush = new SolidBrush(fg);
                using var font = new Font("Segoe UI", 8.8F, item.Rating.HasValue ? FontStyle.Bold : FontStyle.Regular);
                var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
                e.Graphics.DrawString(text, font, brush, e.CellBounds, sf);
                e.Handled = true;
                return;
            }

            if (e.ColumnIndex == _grid.Columns["colStatus"].Index)
            {
                e.PaintBackground(e.ClipBounds, true);
                Color bg = item.IsNew ? Color.FromArgb(254, 226, 226) : Color.FromArgb(220, 252, 231);
                Color border = item.IsNew ? Color.FromArgb(252, 165, 165) : Color.FromArgb(134, 239, 172);
                Color fg = item.IsNew ? Color.FromArgb(185, 28, 28) : Color.FromArgb(21, 128, 61);
                string label = item.IsNew ? "● Mới (New)" : "✓ Đã tiếp nhận";
                DrawPill(e.Graphics, e.CellBounds, bg, border, fg, label, 108);
                e.Handled = true;
            }
        }

        private static void DrawPill(Graphics g, Rectangle cellBounds, Color bg, Color border, Color fg, string text, int maxWidth)
        {
            int w = Math.Min(maxWidth, cellBounds.Width - 10);
            int h = 25;
            int x = cellBounds.X + (cellBounds.Width - w) / 2;
            int y = cellBounds.Y + (cellBounds.Height - h) / 2;
            var rect = new Rectangle(x, y, w, h);

            using (var brush = new SolidBrush(bg))
                g.FillRectangle(brush, rect);
            using (var pen = new Pen(border, 1f))
                g.DrawRectangle(pen, rect);
            using (var brush = new SolidBrush(fg))
            using (var font = new Font("Segoe UI", 8F, FontStyle.Bold))
            {
                var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
                g.DrawString(text, font, brush, rect, sf);
            }
        }

        // =====================================================================
        // ACTIONS: ACKNOWLEDGE & CREATE MAINTENANCE
        // =====================================================================
        private void BtnAcknowledge_Click(object? sender, EventArgs e)
        {
            if (_selectedIncident == null) return;

            int id = _selectedIncident.IncidentID;
            string note = _txtAdminNote.Text.Trim();
            bool sendNotif = _chkSendNotification.Checked;

            var (success, message) = IncidentService.Instance.AcknowledgeIncident(id, note, sendNotif);
            if (!success)
            {
                MessageBox.Show(message, "Lỗi cập nhật", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }

            ReloadFromDatabase(id);
            OnIncidentsChanged?.Invoke();
            MessageBox.Show(message, "Thành công", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }

        private void BtnCreateMaintenance_Click(object? sender, EventArgs e)
        {
            if (_selectedIncident == null || !_selectedIncident.IsEquipment || !_selectedIncident.EquipmentID.HasValue)
                return;

            var inc = _selectedIncident;
            var initialTicket = new EquipmentMaintenanceDto
            {
                MaintenanceID = 0,
                EquipmentID = inc.EquipmentID.Value,
                EquipmentCode = inc.EquipmentCode,
                EquipmentName = inc.EquipmentName,
                BranchID = inc.BranchID,
                BranchName = inc.BranchName,
                RoomName = inc.RoomName,
                MaintenanceDate = DateTime.Now,
                NextMaintenanceDate = DateTime.Now.AddMonths(6),
                Cost = 500000,
                Status = "Đang xử lý",
                Description = $"[Sự cố {inc.CodeDisplay}] {inc.Description}"
            };

            using var dlg = new frmMaintenanceEdit(initialTicket);
            if (dlg.ShowDialog() == DialogResult.OK)
            {
                var created = dlg.ResultItem;
                var (success, msg) = IncidentService.Instance.LinkMaintenanceAndAcknowledge(
                    inc.IncidentID,
                    created.MaintenanceID,
                    created.Status,
                    _txtAdminNote.Text.Trim(),
                    updateEquipmentStatus: true,
                    sendNotification: _chkSendNotification.Checked);

                if (!success)
                {
                    MessageBox.Show(msg, "Cảnh báo", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
                else
                {
                    MessageBox.Show(
                        $"Đã tạo phiếu bảo trì #{created.MaintenanceID} cho \"{created.EquipmentName} ({created.EquipmentCode})\" và chuyển sự cố {inc.CodeDisplay} sang trạng thái Đã tiếp nhận.",
                        "Liên kết bảo trì thành công",
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Information);
                }

                ReloadFromDatabase(inc.IncidentID);
                OnIncidentsChanged?.Invoke();
            }
        }
    }
}
