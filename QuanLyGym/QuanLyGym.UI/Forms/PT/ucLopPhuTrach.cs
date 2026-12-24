using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;
using QuanLyGym.BLL.DTOs.PT;
using QuanLyGym.BLL.Services.PT;

namespace QuanLyGym.UI.Forms.PT
{
    public partial class ucLopPhuTrach : UserControl
    {
        private static readonly Color Amber = Color.FromArgb(245, 158, 11);
        private static readonly Color AmberDark = Color.FromArgb(48, 37, 16);
        private static readonly Color Purple = Color.FromArgb(168, 85, 247);
        private static readonly Color PurpleDark = Color.FromArgb(42, 26, 62);
        private static readonly Color GridBg = Color.FromArgb(20, 24, 33);
        private static readonly Color GridAltBg = Color.FromArgb(24, 29, 40);
        private static readonly Color GridHeaderBg = Color.FromArgb(28, 34, 46);
        private static readonly Color GridSelectBg = Color.FromArgb(35, 43, 58);
        private static readonly Color CardItemBg = Color.FromArgb(20, 24, 33);
        private static readonly Color CardItemHoverBg = Color.FromArgb(26, 32, 44);
        private static readonly Color CardItemSelectedBg = Color.FromArgb(27, 36, 24);
        private static readonly Color FooterBg = Color.FromArgb(18, 22, 30);
        private static readonly Font RosterBadgeFont = new Font("Segoe UI", 7.8f, FontStyle.Bold);

        private sealed class HistoryComboItem
        {
            public string Text { get; set; } = string.Empty;
            public DateTime? SessionDate { get; set; }
            public override string ToString() => Text;
        }

        private readonly PTGroupClassService _classService = new PTGroupClassService();
        private readonly ToolTip _toolTip = new ToolTip();
        private readonly System.Windows.Forms.Timer _toastTimer = new System.Windows.Forms.Timer { Interval = 4500 };
        private readonly int _ptId;

        // Data state
        private List<PTGroupClassSummaryDto> _allClasses = new List<PTGroupClassSummaryDto>();
        private List<PTGroupClassSummaryDto> _filteredClasses = new List<PTGroupClassSummaryDto>();
        private PTGroupClassSummaryDto? _selectedClass;
        private PTSessionRosterResultDto? _currentRoster;
        private List<PTSessionHistoryDto> _sessionHistory = new List<PTSessionHistoryDto>();
        private DateTime _selectedDate = DateTime.Today;
        private bool _hasUnsavedChanges;
        private bool _suppressEvents;
        private bool _isRelayouting;
        private bool _searchFocused;
        private bool _useCompactQuickPills;
        private int _fullQuickPillMinWidth = 244;
        private string? _lastErrorMessage;

        // KPI values
        private PTGroupClassKpiDto _kpi = new PTGroupClassKpiDto();

        // Top Toast Banner
        private PTUITheme.DoubleBufferedPanel pnlToast = null!;
        private Label lblToastText = null!;
        private Button btnCloseToast = null!;
        private Color _toastAccent = PTUITheme.Green;
        private Color _toastBg = PTUITheme.GreenDark;

        // Row 1: KPI Strip
        private readonly PTUITheme.DoubleBufferedPanel[] _kpiCards = new PTUITheme.DoubleBufferedPanel[4];

        // Row 2: Two main dark cards
        private PTUITheme.DoubleBufferedPanel cardClasses = null!;
        private PTUITheme.DoubleBufferedPanel cardRoster = null!;

        // Left Card Controls
        private Label lblClassesTitle = null!;
        private PTUITheme.DoubleBufferedPanel pnlSearchBox = null!;
        private TextBox txtClassSearch = null!;
        private ComboBox cboClassType = null!;
        private FlowLayoutPanel pnlClassList = null!;
        private Label lblClassEmpty = null!;
        private Button btnRetryLoad = null!;

        // Right Card Controls
        private Panel pnlClassHeader = null!;
        private Label lblSelectedClassName = null!;
        private Label lblSelectedClassMeta = null!;
        private Label lblClassStatusBadge = null!;
        private ComboBox cboHistory = null!;

        private Panel pnlActionToolbar = null!;
        private Label lblDateCaption = null!;
        private DateTimePicker dtpSessionDate = null!;
        private Button btnToday = null!;
        private Button btnMarkAllAttended = null!;
        private Button btnSaveAttendance = null!;
        private Button btnCancelAttendance = null!;

        private PTUITheme.DoubleBufferedPanel pnlWarningBanner = null!;
        private Label lblWarningText = null!;
        private Color _warningAccent = Amber;
        private Color _warningBg = AmberDark;

        private DataGridView dgvRoster = null!;
        private Label lblRosterEmpty = null!;

        private PTUITheme.DoubleBufferedPanel pnlSummaryFooter = null!;
        private Label lblSummaryStats = null!;
        private Label lblSaveState = null!;

        public ucLopPhuTrach() : this(1)
        {
        }

        public ucLopPhuTrach(int ptId)
        {
            _ptId = ptId > 0 ? ptId : 1;

            InitializeComponent();
            EnableDoubleBuffer(this);
            this.DoubleBuffered = true;
            this.ResizeRedraw = true;
            this.BackColor = PTUITheme.BgDark;
            this.Dock = DockStyle.Fill;

            BuildLayout();

            _toastTimer.Tick += (s, e) =>
            {
                _toastTimer.Stop();
                HideToast();
            };

            RefreshData();

            this.Load += (s, e) => RelayoutResponsive();
            this.SizeChanged += (s, e) => RelayoutResponsive();

            PTPortalSync.DataChanged += OnSharedDataChanged;
            this.Disposed += (s, e) =>
            {
                PTPortalSync.DataChanged -= OnSharedDataChanged;
                _toastTimer.Stop();
                _toastTimer.Dispose();
                _toolTip.Dispose();
            };
        }

        public void RefreshData()
        {
            if (IsDisposed) return;

            int? keepClassId = _selectedClass?.ClassID;
            LoadAssignedClasses(keepClassId);
            RelayoutResponsive();
        }

        private void OnSharedDataChanged()
        {
            if (IsDisposed) return;
            if (InvokeRequired)
            {
                BeginInvoke(new Action(OnSharedDataChanged));
                return;
            }

            if (!_hasUnsavedChanges)
            {
                RefreshData();
            }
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

        private static void StyleDarkComboBoxEllipsis(ComboBox cbo)
        {
            cbo.FlatStyle = FlatStyle.Flat;
            cbo.DropDownStyle = ComboBoxStyle.DropDownList;
            cbo.DrawMode = DrawMode.OwnerDrawFixed;
            cbo.BackColor = Color.FromArgb(20, 24, 33);
            cbo.ForeColor = Color.White;
            cbo.Font = PTUITheme.FontSmall;
            cbo.ItemHeight = 28;

            cbo.DrawItem += (s, e) =>
            {
                if (e.Index < 0) return;
                Graphics g = e.Graphics;
                bool isSelected = (e.State & DrawItemState.Selected) == DrawItemState.Selected;
                Color bg = isSelected ? Color.FromArgb(36, 44, 60) : Color.FromArgb(20, 24, 33);
                Color fg = isSelected ? PTUITheme.PrimaryLime : Color.White;

                using (var b = new SolidBrush(bg))
                {
                    g.FillRectangle(b, e.Bounds);
                }

                string text = cbo.Items[e.Index]?.ToString() ?? string.Empty;
                int rightReserve = (e.State & DrawItemState.ComboBoxEdit) == DrawItemState.ComboBoxEdit ? 24 : 10;
                Rectangle textRect = new Rectangle(
                    e.Bounds.X + 8,
                    e.Bounds.Y,
                    Math.Max(20, e.Bounds.Width - 8 - rightReserve),
                    e.Bounds.Height);

                TextRenderer.DrawText(
                    g,
                    text,
                    cbo.Font,
                    textRect,
                    fg,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
            };
        }

        private static PTUITheme.DoubleBufferedPanel CreateDarkCard()
        {
            var card = new PTUITheme.DoubleBufferedPanel
            {
                BackColor = PTUITheme.BgDark
            };
            card.Paint += (s, e) =>
            {
                Rectangle bounds = new Rectangle(0, 0, Math.Max(1, card.Width - 1), Math.Max(1, card.Height - 1));
                PTUITheme.DrawCard(e.Graphics, bounds, radius: 12, customBg: PTUITheme.CardBg, customBorder: PTUITheme.CardBorder);
            };
            return card;
        }

        private void BuildLayout()
        {
            this.SuspendLayout();
            this.AutoScaleMode = AutoScaleMode.None;
            this.AutoScroll = false;

            // 1. Toast notification banner (hidden by default)
            pnlToast = new PTUITheme.DoubleBufferedPanel
            {
                Visible = false,
                BackColor = PTUITheme.BgDark
            };
            pnlToast.Paint += (s, e) =>
            {
                Rectangle r = new Rectangle(0, 0, Math.Max(1, pnlToast.Width - 1), Math.Max(1, pnlToast.Height - 1));
                PTUITheme.DrawCard(e.Graphics, r, radius: 8, customBg: _toastBg, customBorder: _toastAccent);
            };

            lblToastText = new Label
            {
                Font = PTUITheme.FontSmallBold,
                ForeColor = PTUITheme.TextWhite,
                BackColor = Color.Transparent,
                AutoSize = false,
                TextAlign = ContentAlignment.MiddleLeft,
                AutoEllipsis = true,
                UseMnemonic = false
            };

            btnCloseToast = new Button
            {
                Text = "✕",
                Font = PTUITheme.FontSmallBold,
                ForeColor = PTUITheme.TextMuted,
                BackColor = Color.Transparent,
                FlatStyle = FlatStyle.Flat,
                Cursor = Cursors.Hand,
                UseMnemonic = false,
                UseCompatibleTextRendering = false
            };
            btnCloseToast.FlatAppearance.BorderSize = 0;
            btnCloseToast.FlatAppearance.MouseOverBackColor = Color.FromArgb(40, 255, 255, 255);
            btnCloseToast.Click += (s, e) => HideToast();

            pnlToast.Controls.Add(lblToastText);
            pnlToast.Controls.Add(btnCloseToast);
            this.Controls.Add(pnlToast);

            // 2. KPI Strip (4 cards)
            for (int i = 0; i < 4; i++)
            {
                int idx = i;
                var kpiCard = new PTUITheme.DoubleBufferedPanel
                {
                    BackColor = PTUITheme.BgDark
                };
                kpiCard.Paint += (s, e) => PaintKpiCard(e.Graphics, kpiCard.ClientRectangle, idx);
                _kpiCards[i] = kpiCard;
                this.Controls.Add(kpiCard);
            }

            // 3. Left Card (Assigned Classes)
            cardClasses = CreateClassesCard();
            this.Controls.Add(cardClasses);

            // 4. Right Card (Class Detail & Attendance Roster)
            cardRoster = CreateRosterCard();
            this.Controls.Add(cardRoster);

            this.ResumeLayout(false);
            RelayoutResponsive();
        }

        private void PaintKpiCard(Graphics g, Rectangle bounds, int index)
        {
            if (bounds.Width <= 4 || bounds.Height <= 4) return;

            g.SmoothingMode = SmoothingMode.AntiAlias;
            Rectangle cardRect = new Rectangle(0, 0, bounds.Width - 1, bounds.Height - 1);
            PTUITheme.DrawCard(g, cardRect, radius: 10, customBg: PTUITheme.CardBg, customBorder: PTUITheme.CardBorder);

            string title;
            string valueText;
            string subText;
            Color accent;

            switch (index)
            {
                case 0:
                    title = "TỔNG LỚP PHỤ TRÁCH";
                    valueText = _kpi.TotalClasses.ToString();
                    subText = "lớp được phân công";
                    accent = PTUITheme.PrimaryLime;
                    break;
                case 1:
                    title = "LỊCH DẠY HÔM NAY";
                    valueText = _kpi.TodayClasses.ToString();
                    subText = DateTime.Today.ToString("dd/MM");
                    accent = PTUITheme.Cyan;
                    break;
                case 2:
                    title = "TỔNG HỌC VIÊN ĐĂNG KÝ";
                    valueText = _kpi.TotalEnrolledMembers.ToString();
                    subText = "lượt đang hoạt động";
                    accent = PTUITheme.Green;
                    break;
                default:
                    title = "ĐÃ ĐIỂM DANH HÔM NAY";
                    valueText = _kpi.TodayAttendedCount.ToString();
                    subText = "học viên có mặt";
                    accent = Amber;
                    break;
            }

            // Left accent bar
            using (var bAccent = new SolidBrush(accent))
            {
                PTUITheme.FillRoundedRectangle(g, bAccent, new Rectangle(10, 12, 4, Math.Max(16, bounds.Height - 24)), 2);
            }

            int textX = 22;
            int textW = Math.Max(40, bounds.Width - textX - 10);

            using var titleFont = new Font("Segoe UI", 7.8f, FontStyle.Bold);
            using var valFont = new Font("Segoe UI", bounds.Width < 210 ? 16.5f : 19f, FontStyle.Bold);
            using var subFont = new Font("Segoe UI", 8f, FontStyle.Regular);

            Rectangle titleRect = new Rectangle(textX, 10, textW, 18);
            TextRenderer.DrawText(g, title, titleFont, titleRect, PTUITheme.TextDarkMuted,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);

            Size valSize = TextRenderer.MeasureText(g, valueText, valFont, Size.Empty, TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
            int valY = 30;
            Rectangle valRect = new Rectangle(textX, valY, Math.Min(textW, valSize.Width + 6), bounds.Height - valY - 8);
            TextRenderer.DrawText(g, valueText, valFont, valRect, accent,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);

            int subX = textX + valSize.Width + 10;
            int subW = bounds.Width - subX - 10;
            if (subW >= 54)
            {
                Rectangle subRect = new Rectangle(subX, valY + 6, subW, bounds.Height - valY - 12);
                TextRenderer.DrawText(g, subText, subFont, subRect, PTUITheme.TextDarkMuted,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
            }
        }

        private PTUITheme.DoubleBufferedPanel CreateClassesCard()
        {
            var card = CreateDarkCard();

            lblClassesTitle = new Label
            {
                Text = "DANH SÁCH LỚP PHỤ TRÁCH",
                Font = PTUITheme.FontSection,
                ForeColor = PTUITheme.TextWhite,
                BackColor = PTUITheme.CardBg,
                AutoSize = false,
                TextAlign = ContentAlignment.MiddleLeft,
                AutoEllipsis = true,
                UseMnemonic = false
            };

            pnlSearchBox = new PTUITheme.DoubleBufferedPanel
            {
                BackColor = PTUITheme.InputBg
            };
            pnlSearchBox.Paint += (s, e) =>
            {
                Rectangle r = new Rectangle(0, 0, Math.Max(1, pnlSearchBox.Width - 1), Math.Max(1, pnlSearchBox.Height - 1));
                Color border = _searchFocused ? PTUITheme.PrimaryLime : PTUITheme.InputBorder;
                using var p = new Pen(border, 1f);
                e.Graphics.DrawRectangle(p, r);
            };

            txtClassSearch = new TextBox
            {
                BorderStyle = BorderStyle.None,
                BackColor = PTUITheme.InputBg,
                ForeColor = PTUITheme.TextWhite,
                Font = PTUITheme.FontSmall,
                PlaceholderText = "Tìm tên lớp, phòng, lịch học..."
            };
            txtClassSearch.GotFocus += (s, e) => { _searchFocused = true; pnlSearchBox.Invalidate(); };
            txtClassSearch.LostFocus += (s, e) => { _searchFocused = false; pnlSearchBox.Invalidate(); };
            txtClassSearch.TextChanged += (s, e) =>
            {
                if (!_suppressEvents)
                    ApplyClassFiltersAndRender();
            };
            pnlSearchBox.Controls.Add(txtClassSearch);

            cboClassType = new ComboBox();
            StyleDarkComboBoxEllipsis(cboClassType);
            foreach (var t in PTGroupClassService.ClassTypeFilters)
            {
                cboClassType.Items.Add(t);
            }
            cboClassType.SelectedIndex = 0;
            cboClassType.SelectedIndexChanged += (s, e) =>
            {
                if (!_suppressEvents)
                    ApplyClassFiltersAndRender();
            };

            pnlClassList = new FlowLayoutPanel
            {
                FlowDirection = FlowDirection.TopDown,
                WrapContents = false,
                AutoScroll = false,
                BackColor = PTUITheme.CardBg,
                Padding = new Padding(0),
                Margin = new Padding(0)
            };
            pnlClassList.HorizontalScroll.Maximum = 0;
            pnlClassList.HorizontalScroll.Enabled = false;
            pnlClassList.HorizontalScroll.Visible = false;
            pnlClassList.AutoScroll = true;
            EnableDoubleBuffer(pnlClassList);

            lblClassEmpty = new Label
            {
                Text = "Chưa có lớp học nào được phân công.",
                Font = PTUITheme.FontSmall,
                ForeColor = PTUITheme.TextDarkMuted,
                BackColor = PTUITheme.CardBg,
                TextAlign = ContentAlignment.MiddleCenter,
                AutoSize = false,
                Visible = false,
                UseMnemonic = false
            };

            btnRetryLoad = new Button
            {
                Text = "Thử tải lại",
                Font = PTUITheme.FontSmallBold,
                BackColor = PTUITheme.InputBg,
                ForeColor = PTUITheme.PrimaryLime,
                FlatStyle = FlatStyle.Flat,
                Cursor = Cursors.Hand,
                Visible = false,
                UseMnemonic = false,
                UseCompatibleTextRendering = false
            };
            btnRetryLoad.FlatAppearance.BorderSize = 1;
            btnRetryLoad.FlatAppearance.BorderColor = PTUITheme.PrimaryLime;
            btnRetryLoad.Click += (s, e) => RefreshData();

            card.Controls.Add(lblClassesTitle);
            card.Controls.Add(pnlSearchBox);
            card.Controls.Add(cboClassType);
            card.Controls.Add(pnlClassList);
            card.Controls.Add(lblClassEmpty);
            card.Controls.Add(btnRetryLoad);

            return card;
        }

        private PTUITheme.DoubleBufferedPanel CreateRosterCard()
        {
            var card = CreateDarkCard();

            // 1. Selected Class Header
            pnlClassHeader = new Panel
            {
                BackColor = PTUITheme.CardBg
            };

            lblSelectedClassName = new Label
            {
                Text = "CHỌN LỚP HỌC ĐỂ ĐIỂM DANH",
                Font = PTUITheme.FontSection,
                ForeColor = PTUITheme.TextWhite,
                BackColor = PTUITheme.CardBg,
                AutoSize = false,
                TextAlign = ContentAlignment.MiddleLeft,
                AutoEllipsis = true,
                UseMnemonic = false
            };

            lblClassStatusBadge = new Label
            {
                Text = "",
                Font = PTUITheme.FontSmallBold,
                ForeColor = PTUITheme.PrimaryLime,
                BackColor = PTUITheme.LimeDark,
                AutoSize = false,
                TextAlign = ContentAlignment.MiddleCenter,
                Visible = false,
                UseMnemonic = false
            };

            lblSelectedClassMeta = new Label
            {
                Text = "Chọn một lớp ở danh sách bên trái để xem sĩ số và điểm danh học viên theo buổi.",
                Font = PTUITheme.FontSmall,
                ForeColor = PTUITheme.TextMuted,
                BackColor = PTUITheme.CardBg,
                AutoSize = false,
                TextAlign = ContentAlignment.MiddleLeft,
                AutoEllipsis = true,
                UseMnemonic = false
            };

            cboHistory = new ComboBox();
            StyleDarkComboBoxEllipsis(cboHistory);
            cboHistory.Items.Add(new HistoryComboItem { Text = "Lịch sử buổi học (0)", SessionDate = null });
            cboHistory.SelectedIndex = 0;
            cboHistory.SelectedIndexChanged += CboHistory_SelectedIndexChanged;

            pnlClassHeader.Controls.Add(lblSelectedClassName);
            pnlClassHeader.Controls.Add(lblClassStatusBadge);
            pnlClassHeader.Controls.Add(lblSelectedClassMeta);
            pnlClassHeader.Controls.Add(cboHistory);

            // 2. Session Controls Toolbar
            pnlActionToolbar = new Panel
            {
                BackColor = PTUITheme.CardBg
            };

            lblDateCaption = new Label
            {
                Text = "Ngày buổi tập:",
                Font = PTUITheme.FontSmallBold,
                ForeColor = PTUITheme.TextMuted,
                BackColor = PTUITheme.CardBg,
                AutoSize = true,
                TextAlign = ContentAlignment.MiddleLeft,
                UseMnemonic = false
            };

            dtpSessionDate = new DateTimePicker
            {
                Format = DateTimePickerFormat.Custom,
                CustomFormat = "dd/MM/yyyy",
                Value = DateTime.Today,
                Font = PTUITheme.FontSmallBold,
                CalendarMonthBackground = PTUITheme.CardBg,
                CalendarForeColor = PTUITheme.TextWhite,
                CalendarTitleBackColor = PTUITheme.BgSidebar,
                CalendarTitleForeColor = PTUITheme.PrimaryLime
            };
            dtpSessionDate.ValueChanged += DtpSessionDate_ValueChanged;

            btnToday = new Button
            {
                Text = "Hôm nay",
                Font = PTUITheme.FontSmallBold,
                BackColor = PTUITheme.InputBg,
                ForeColor = PTUITheme.TextMuted,
                FlatStyle = FlatStyle.Flat,
                Padding = Padding.Empty,
                AutoEllipsis = false,
                Cursor = Cursors.Hand,
                UseMnemonic = false,
                UseCompatibleTextRendering = false
            };
            btnToday.FlatAppearance.BorderSize = 1;
            btnToday.FlatAppearance.BorderColor = PTUITheme.CardBorder;
            btnToday.FlatAppearance.MouseOverBackColor = PTUITheme.CardHover;
            btnToday.Click += (s, e) =>
            {
                if (dtpSessionDate.Value.Date != DateTime.Today)
                {
                    if (!ConfirmDiscardIfDirty()) return;
                    dtpSessionDate.Value = DateTime.Today;
                }
            };

            btnMarkAllAttended = new Button
            {
                Text = "✓ Có mặt tất cả",
                Font = PTUITheme.FontSmallBold,
                BackColor = PTUITheme.GreenDark,
                ForeColor = PTUITheme.Green,
                FlatStyle = FlatStyle.Flat,
                Cursor = Cursors.Hand,
                UseMnemonic = false,
                UseCompatibleTextRendering = false
            };
            btnMarkAllAttended.FlatAppearance.BorderSize = 1;
            btnMarkAllAttended.FlatAppearance.BorderColor = PTUITheme.Green;
            btnMarkAllAttended.FlatAppearance.MouseOverBackColor = Color.FromArgb(28, 66, 40);
            btnMarkAllAttended.Click += BtnMarkAllAttended_Click;

            btnSaveAttendance = new Button
            {
                Text = "Lưu điểm danh",
                Font = PTUITheme.FontSmallBold,
                BackColor = PTUITheme.PrimaryLime,
                ForeColor = Color.Black,
                FlatStyle = FlatStyle.Flat,
                Cursor = Cursors.Hand,
                UseMnemonic = false,
                UseCompatibleTextRendering = false
            };
            btnSaveAttendance.FlatAppearance.BorderSize = 0;
            btnSaveAttendance.FlatAppearance.MouseOverBackColor = PTUITheme.LimeHover;
            btnSaveAttendance.Click += BtnSaveAttendance_Click;

            btnCancelAttendance = new Button
            {
                Text = "Hủy bỏ",
                Font = PTUITheme.FontSmallBold,
                BackColor = Color.FromArgb(40, 46, 62),
                ForeColor = PTUITheme.TextWhite,
                FlatStyle = FlatStyle.Flat,
                Cursor = Cursors.Hand,
                UseMnemonic = false,
                UseCompatibleTextRendering = false
            };
            btnCancelAttendance.FlatAppearance.BorderSize = 1;
            btnCancelAttendance.FlatAppearance.BorderColor = Color.FromArgb(70, 78, 100);
            btnCancelAttendance.FlatAppearance.MouseOverBackColor = Color.FromArgb(55, 62, 82);
            btnCancelAttendance.Click += BtnCancelAttendance_Click;

            pnlActionToolbar.Controls.Add(lblDateCaption);
            pnlActionToolbar.Controls.Add(dtpSessionDate);
            pnlActionToolbar.Controls.Add(btnToday);
            pnlActionToolbar.Controls.Add(btnMarkAllAttended);
            pnlActionToolbar.Controls.Add(btnCancelAttendance);
            pnlActionToolbar.Controls.Add(btnSaveAttendance);

            // 3. Warning Banner (Day mismatch or Paused class)
            pnlWarningBanner = new PTUITheme.DoubleBufferedPanel
            {
                Visible = false,
                BackColor = PTUITheme.CardBg
            };
            pnlWarningBanner.Paint += (s, e) =>
            {
                Rectangle r = new Rectangle(0, 0, Math.Max(1, pnlWarningBanner.Width - 1), Math.Max(1, pnlWarningBanner.Height - 1));
                PTUITheme.DrawCard(e.Graphics, r, radius: 6, customBg: _warningBg, customBorder: _warningAccent);
            };

            lblWarningText = new Label
            {
                Font = PTUITheme.FontSmall,
                ForeColor = PTUITheme.TextWhite,
                BackColor = Color.Transparent,
                AutoSize = false,
                TextAlign = ContentAlignment.MiddleLeft,
                UseMnemonic = false
            };
            pnlWarningBanner.Controls.Add(lblWarningText);

            // 4. Roster DataGridView (ScrollBars.Both: ẩn cuộn ngang khi đủ rộng, bật cuộn ngang khi cửa sổ hẹp/DPI cao)
            dgvRoster = BuildRosterGrid();

            lblRosterEmpty = new Label
            {
                Text = "Chọn một lớp học bên trái để xem danh sách học viên.",
                Font = PTUITheme.FontRegular,
                ForeColor = PTUITheme.TextDarkMuted,
                BackColor = GridBg,
                TextAlign = ContentAlignment.MiddleCenter,
                AutoSize = false,
                Visible = false,
                UseMnemonic = false
            };

            // 5. Summary Footer
            pnlSummaryFooter = new PTUITheme.DoubleBufferedPanel
            {
                BackColor = FooterBg
            };
            pnlSummaryFooter.Paint += (s, e) =>
            {
                using var p = new Pen(PTUITheme.CardBorder, 1f);
                e.Graphics.DrawRectangle(p, 0, 0, Math.Max(1, pnlSummaryFooter.Width - 1), Math.Max(1, pnlSummaryFooter.Height - 1));
            };

            lblSummaryStats = new Label
            {
                Text = "Có mặt: 0  |  Vắng: 0  |  Có phép: 0  |  Chưa chấm: 0",
                Font = PTUITheme.FontSmallBold,
                ForeColor = PTUITheme.TextMuted,
                BackColor = FooterBg,
                AutoSize = false,
                TextAlign = ContentAlignment.MiddleLeft,
                AutoEllipsis = true,
                UseMnemonic = false
            };

            lblSaveState = new Label
            {
                Text = "",
                Font = PTUITheme.FontSmallBold,
                ForeColor = PTUITheme.TextDarkMuted,
                BackColor = FooterBg,
                AutoSize = false,
                TextAlign = ContentAlignment.MiddleRight,
                AutoEllipsis = true,
                UseMnemonic = false
            };

            pnlSummaryFooter.Controls.Add(lblSummaryStats);
            pnlSummaryFooter.Controls.Add(lblSaveState);

            card.Controls.Add(pnlClassHeader);
            card.Controls.Add(pnlActionToolbar);
            card.Controls.Add(pnlWarningBanner);
            card.Controls.Add(dgvRoster);
            card.Controls.Add(lblRosterEmpty);
            card.Controls.Add(pnlSummaryFooter);
            lblRosterEmpty.BringToFront();

            return card;
        }

        private DataGridView BuildRosterGrid()
        {
            var grid = new DataGridView
            {
                ReadOnly = false,
                AllowUserToAddRows = false,
                AllowUserToDeleteRows = false,
                AllowUserToResizeRows = false,
                AllowUserToOrderColumns = false,
                AllowUserToResizeColumns = false,
                MultiSelect = false,
                RowHeadersVisible = false,
                SelectionMode = DataGridViewSelectionMode.FullRowSelect,
                AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.None,
                ScrollBars = ScrollBars.Both,
                ShowCellToolTips = true,
                BorderStyle = BorderStyle.None,
                CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal,
                ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.None,
                EnableHeadersVisualStyles = false,
                EditMode = DataGridViewEditMode.EditOnEnter,
                BackgroundColor = GridBg,
                GridColor = PTUITheme.CardBorder,
                ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing,
                ColumnHeadersHeight = Math.Max(38, TextRenderer.MeasureText("Ngày ĐK", PTUITheme.FontSmallBold).Height + 18)
            };
            EnableDoubleBuffer(grid);
            grid.RowTemplate.Height = 52;

            grid.ColumnHeadersDefaultCellStyle = new DataGridViewCellStyle
            {
                Alignment = DataGridViewContentAlignment.MiddleLeft,
                BackColor = GridHeaderBg,
                ForeColor = PTUITheme.PrimaryLime,
                SelectionBackColor = GridHeaderBg,
                SelectionForeColor = PTUITheme.PrimaryLime,
                Font = PTUITheme.FontSmallBold,
                Padding = new Padding(6, 0, 4, 0),
                WrapMode = DataGridViewTriState.False
            };

            grid.DefaultCellStyle = new DataGridViewCellStyle
            {
                Alignment = DataGridViewContentAlignment.MiddleLeft,
                BackColor = GridBg,
                ForeColor = PTUITheme.TextWhite,
                SelectionBackColor = GridSelectBg,
                SelectionForeColor = PTUITheme.TextWhite,
                Font = PTUITheme.FontSmall,
                Padding = new Padding(6, 0, 4, 0),
                WrapMode = DataGridViewTriState.False
            };

            grid.AlternatingRowsDefaultCellStyle = new DataGridViewCellStyle
            {
                BackColor = GridAltBg,
                ForeColor = PTUITheme.TextWhite,
                SelectionBackColor = GridSelectBg,
                SelectionForeColor = PTUITheme.TextWhite
            };

            var colStt = new DataGridViewTextBoxColumn
            {
                Name = "colStt",
                HeaderText = "STT",
                ReadOnly = true,
                AutoSizeMode = DataGridViewAutoSizeColumnMode.None,
                Width = 58,
                MinimumWidth = 56,
                SortMode = DataGridViewColumnSortMode.NotSortable
            };
            colStt.HeaderCell.Style.Alignment = DataGridViewContentAlignment.MiddleCenter;
            colStt.HeaderCell.Style.Padding = new Padding(4, 0, 4, 0);
            colStt.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter;
            colStt.DefaultCellStyle.Padding = new Padding(4, 0, 4, 0);
            colStt.DefaultCellStyle.Font = PTUITheme.FontSmallBold;
            colStt.DefaultCellStyle.ForeColor = PTUITheme.TextMuted;

            var colMember = new DataGridViewTextBoxColumn
            {
                Name = "colMember",
                HeaderText = "Học viên",
                ReadOnly = true,
                AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill,
                FillWeight = 55,
                MinimumWidth = 200,
                SortMode = DataGridViewColumnSortMode.NotSortable
            };

            var colEnrollDate = new DataGridViewTextBoxColumn
            {
                Name = "colEnrollDate",
                HeaderText = "Ngày ĐK",
                ReadOnly = true,
                AutoSizeMode = DataGridViewAutoSizeColumnMode.None,
                Width = 120,
                MinimumWidth = 115,
                SortMode = DataGridViewColumnSortMode.NotSortable
            };
            colEnrollDate.HeaderCell.Style.Alignment = DataGridViewContentAlignment.MiddleCenter;
            colEnrollDate.HeaderCell.Style.Padding = new Padding(4, 0, 4, 0);
            colEnrollDate.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter;
            colEnrollDate.DefaultCellStyle.Padding = new Padding(4, 0, 4, 0);
            colEnrollDate.DefaultCellStyle.ForeColor = PTUITheme.TextMuted;

            var colStatus = new DataGridViewTextBoxColumn
            {
                Name = "colStatus",
                HeaderText = "Trạng thái",
                ReadOnly = true,
                AutoSizeMode = DataGridViewAutoSizeColumnMode.None,
                Width = 126,
                MinimumWidth = 120,
                SortMode = DataGridViewColumnSortMode.NotSortable
            };
            colStatus.HeaderCell.Style.Alignment = DataGridViewContentAlignment.MiddleCenter;
            colStatus.HeaderCell.Style.Padding = new Padding(4, 0, 4, 0);

            var colQuickMark = new DataGridViewTextBoxColumn
            {
                Name = "colQuickMark",
                HeaderText = "Điểm danh nhanh",
                ReadOnly = true,
                AutoSizeMode = DataGridViewAutoSizeColumnMode.None,
                Width = 246,
                MinimumWidth = 240,
                SortMode = DataGridViewColumnSortMode.NotSortable
            };
            colQuickMark.HeaderCell.Style.Alignment = DataGridViewContentAlignment.MiddleCenter;
            colQuickMark.HeaderCell.Style.Padding = new Padding(4, 0, 4, 0);

            var colNote = new DataGridViewTextBoxColumn
            {
                Name = "colNote",
                HeaderText = "Ghi chú",
                ReadOnly = false,
                MaxInputLength = PTGroupClassService.MaxNoteLength,
                AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill,
                FillWeight = 45,
                MinimumWidth = 150,
                SortMode = DataGridViewColumnSortMode.NotSortable
            };

            grid.Columns.AddRange(colStt, colMember, colEnrollDate, colStatus, colQuickMark, colNote);

            grid.CellPainting += DgvRoster_CellPainting;
            grid.CellMouseClick += DgvRoster_CellMouseClick;
            grid.CellMouseMove += DgvRoster_CellMouseMove;
            grid.CellMouseLeave += (s, e) => grid.Cursor = Cursors.Default;
            grid.CellBeginEdit += DgvRoster_CellBeginEdit;
            grid.CellEndEdit += DgvRoster_CellEndEdit;
            grid.EditingControlShowing += DgvRoster_EditingControlShowing;

            return grid;
        }

        // =========================================================================
        // RESPONSIVE LAYOUT (1100x680 MinimumSize -> 1920x1080 Full HD)
        // =========================================================================
        private void RelayoutResponsive()
        {
            if (_isRelayouting || IsDisposed || cardClasses == null || cardRoster == null)
                return;

            int availW = this.ClientSize.Width;
            int availH = this.ClientSize.Height;
            if (availW < 240 || availH < 240)
                return;

            _isRelayouting = true;
            this.SuspendLayout();
            cardClasses.SuspendLayout();
            cardRoster.SuspendLayout();

            try
            {
                bool compact = availW < 960;
                int outerPad = compact ? 12 : 18;
                int gap = compact ? 10 : 14;
                int cardPad = compact ? 12 : 16;

                int topY = outerPad;

                // Optional Toast Banner
                if (pnlToast.Visible)
                {
                    int toastH = 38;
                    pnlToast.Bounds = new Rectangle(outerPad, topY, Math.Max(200, availW - outerPad * 2), toastH);
                    btnCloseToast.Bounds = new Rectangle(pnlToast.Width - 34, 4, 28, toastH - 8);
                    lblToastText.Bounds = new Rectangle(12, 4, Math.Max(100, pnlToast.Width - 52), toastH - 8);
                    pnlToast.Invalidate();
                    topY = pnlToast.Bottom + gap;
                }

                // Row 1: KPI Strip (hidden per request)
                for (int i = 0; i < 4; i++)
                {
                    _kpiCards[i].Visible = false;
                }

                // Row 2: 2-column split (Left Classes 34–38% / Right Roster 62–66%)
                int splitTop = topY;
                int splitH = Math.Max(300, availH - splitTop - outerPad);
                int contentW = Math.Max(400, availW - outerPad * 2 - gap);

                int leftW;
                int rightW;
                if (contentW >= 960)
                {
                    leftW = Math.Clamp((int)Math.Round(contentW * 0.36), 330, 440);
                    rightW = contentW - leftW;
                }
                else
                {
                    // Ở cửa sổ sát MinimumSize 1100x680 (~834px vùng nội dung): ưu tiên cột phải đủ rộng cho bảng điểm danh
                    leftW = Math.Clamp((int)Math.Round(contentW * 0.33), 264, 340);
                    rightW = contentW - leftW;
                    if (rightW < 530 && contentW > 790)
                    {
                        rightW = 530;
                        leftW = contentW - rightW;
                    }
                }

                cardClasses.Bounds = new Rectangle(outerPad, splitTop, leftW, splitH);
                cardRoster.Bounds = new Rectangle(outerPad + leftW + gap, splitTop, rightW, splitH);

                LayoutLeftClassesCard(cardPad);
                LayoutRightRosterCard(cardPad);
            }
            finally
            {
                cardRoster.ResumeLayout(true);
                cardClasses.ResumeLayout(true);
                this.ResumeLayout(true);
                cardClasses.Invalidate();
                cardRoster.Invalidate();
                _isRelayouting = false;
            }
        }

        private void LayoutLeftClassesCard(int cardPad)
        {
            int innerW = Math.Max(220, cardClasses.ClientSize.Width - cardPad * 2);
            int innerH = Math.Max(220, cardClasses.ClientSize.Height - cardPad * 2);

            lblClassesTitle.Bounds = new Rectangle(cardPad, cardPad, innerW, 24);

            // Search box + ClassType dropdown
            int filterY = lblClassesTitle.Bottom + 10;
            int filterH = 32;
            int cboW = innerW >= 320 ? 112 : 96;
            int searchW = Math.Max(100, innerW - cboW - 8);

            pnlSearchBox.Bounds = new Rectangle(cardPad, filterY, searchW, filterH);
            txtClassSearch.Bounds = new Rectangle(8, 7, Math.Max(60, searchW - 16), 20);
            cboClassType.Bounds = new Rectangle(pnlSearchBox.Right + 8, filterY, cboW, filterH);

            int listTop = filterY + filterH + 10;
            int listH = Math.Max(120, cardPad + innerH - listTop);
            pnlClassList.Bounds = new Rectangle(cardPad, listTop, innerW, listH);

            // Resize class cards to match list viewport width cleanly (zero horizontal scrollbar)
            ResizeClassCardItems();

            // Empty / Error overlay inside left card
            lblClassEmpty.Bounds = new Rectangle(cardPad + 8, listTop + 24, innerW - 16, 72);
            btnRetryLoad.Bounds = new Rectangle(cardPad + (innerW - 110) / 2, lblClassEmpty.Bottom + 8, 110, 32);
        }

        private void ResizeClassCardItems()
        {
            if (pnlClassList == null || pnlClassList.Controls.Count == 0)
                return;

            int totalItemH = 0;
            foreach (Control c in pnlClassList.Controls)
            {
                totalItemH += c.Height + c.Margin.Vertical;
            }

            bool needsVScroll = totalItemH > pnlClassList.ClientSize.Height;
            int reserve = needsVScroll ? SystemInformation.VerticalScrollBarWidth + 4 : 2;
            int itemW = Math.Max(180, pnlClassList.Width - reserve);

            pnlClassList.SuspendLayout();
            foreach (Control c in pnlClassList.Controls)
            {
                if (c.Width != itemW)
                {
                    c.Width = itemW;
                    c.Invalidate();
                }
            }
            pnlClassList.ResumeLayout(true);
        }

        private void LayoutRightRosterCard(int cardPad)
        {
            int innerW = Math.Max(340, cardRoster.ClientSize.Width - cardPad * 2);
            int innerH = Math.Max(260, cardRoster.ClientSize.Height - cardPad * 2);

            // 1. Class Header + Status Badge + History Dropdown (chịu DPI 125%-150%)
            const TextFormatFlags measureFlags = TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix;
            int titleH = Math.Max(26, TextRenderer.MeasureText(
                string.IsNullOrEmpty(lblSelectedClassName.Text) ? "Lớp học" : lblSelectedClassName.Text,
                lblSelectedClassName.Font, Size.Empty, measureFlags).Height + 4);
            int metaH = Math.Max(20, TextRenderer.MeasureText(
                string.IsNullOrEmpty(lblSelectedClassMeta.Text) ? "Lịch học" : lblSelectedClassMeta.Text,
                lblSelectedClassMeta.Font, Size.Empty, measureFlags).Height + 4);
            int badgeW = lblClassStatusBadge.Visible
                ? Math.Max(104, TextRenderer.MeasureText(lblClassStatusBadge.Text, lblClassStatusBadge.Font, Size.Empty, measureFlags).Width + 22)
                : 0;
            int badgeH = Math.Max(24, TextRenderer.MeasureText(
                string.IsNullOrEmpty(lblClassStatusBadge.Text) ? "Đang hoạt động" : lblClassStatusBadge.Text,
                lblClassStatusBadge.Font, Size.Empty, measureFlags).Height + 8);

            int longestHistoryW = MeasureLongestHistoryItemWidth();
            int desiredHistoryW = Math.Clamp(Math.Max(275, longestHistoryW + 40), 275, 305);
            bool stackHistory = innerW < desiredHistoryW + (badgeW > 0 ? badgeW + 10 : 0) + 190;

            if (stackHistory)
            {
                int nameW = Math.Max(120, innerW - (badgeW > 0 ? badgeW + 10 : 0));
                lblSelectedClassName.Bounds = new Rectangle(0, 0, nameW, titleH);
                if (lblClassStatusBadge.Visible)
                    lblClassStatusBadge.Bounds = new Rectangle(innerW - badgeW, 1, badgeW, badgeH);
                int metaTop = (lblClassStatusBadge.Visible
                    ? Math.Max(lblSelectedClassName.Bottom, lblClassStatusBadge.Bottom)
                    : lblSelectedClassName.Bottom) + 4;
                lblSelectedClassMeta.Bounds = new Rectangle(0, metaTop, innerW, metaH);
                int historyTop = lblSelectedClassMeta.Bottom + 6;
                cboHistory.Bounds = new Rectangle(0, historyTop, innerW, 32);
                cboHistory.DropDownWidth = Math.Max(cboHistory.Width, longestHistoryW + 32);
                pnlClassHeader.Bounds = new Rectangle(cardPad, cardPad, innerW, cboHistory.Bottom + 4);
            }
            else
            {
                int historyW = Math.Min(desiredHistoryW, Math.Max(270, innerW - (badgeW > 0 ? badgeW + 10 : 0) - 180));
                int historyX = innerW - historyW;
                cboHistory.Bounds = new Rectangle(historyX, 4, historyW, 32);
                cboHistory.DropDownWidth = Math.Max(cboHistory.Width, longestHistoryW + 32);

                int rightLimitForName;
                if (lblClassStatusBadge.Visible)
                {
                    int badgeX = historyX - 10 - badgeW;
                    lblClassStatusBadge.Bounds = new Rectangle(badgeX, 4, badgeW, badgeH);
                    rightLimitForName = badgeX - 10;
                }
                else
                {
                    rightLimitForName = historyX - 12;
                }

                int nameW = Math.Max(120, rightLimitForName);
                int metaW = Math.Max(160, historyX - 12);
                lblSelectedClassName.Bounds = new Rectangle(0, 0, nameW, titleH);
                int metaTop = (lblClassStatusBadge.Visible
                    ? Math.Max(lblSelectedClassName.Bottom, lblClassStatusBadge.Bottom)
                    : lblSelectedClassName.Bottom) + 4;
                lblSelectedClassMeta.Bounds = new Rectangle(0, metaTop, metaW, metaH);
                int headerH = Math.Max(cboHistory.Bottom + 4, lblSelectedClassMeta.Bottom + 4);
                pnlClassHeader.Bounds = new Rectangle(cardPad, cardPad, innerW, headerH);
            }

            // 2. Action Toolbar (Label + DatePicker + Today + MarkAll + Save)
            int toolbarTop = pnlClassHeader.Bottom + 8;
            int btnH = 32;
            int dateCapW = TextRenderer.MeasureText(lblDateCaption.Text, lblDateCaption.Font, Size.Empty, measureFlags).Width + 6;
            int dtpW = Math.Max(132, TextRenderer.MeasureText("28/12/2026", dtpSessionDate.Font, Size.Empty, measureFlags).Width + 42);
            int dtpH = Math.Max(26, dtpSessionDate.PreferredHeight);
            int todayW = Math.Max(92, TextRenderer.MeasureText(btnToday.Text, btnToday.Font, Size.Empty, measureFlags).Width + 24);
            int markAllW = Math.Max(130, TextRenderer.MeasureText(btnMarkAllAttended.Text, btnMarkAllAttended.Font, Size.Empty, measureFlags).Width + 24);
            int cancelW = Math.Max(88, TextRenderer.MeasureText(btnCancelAttendance.Text, btnCancelAttendance.Font, Size.Empty, measureFlags).Width + 24);
            int saveW = Math.Max(126, TextRenderer.MeasureText(btnSaveAttendance.Text, btnSaveAttendance.Font, Size.Empty, measureFlags).Width + 24);

            int leftToolbarW = dateCapW + 8 + dtpW + 8 + todayW;
            int rightToolbarW = markAllW + 8 + cancelW + 8 + saveW;
            bool stackToolbar = leftToolbarW + rightToolbarW + 12 > innerW;

            int capY = Math.Max(0, (btnH - lblDateCaption.PreferredHeight) / 2);
            lblDateCaption.Location = new Point(0, capY);
            int dtpX = Math.Max(lblDateCaption.Right, dateCapW) + 8;
            int dtpY = Math.Max(0, (btnH - dtpH) / 2);
            dtpSessionDate.Bounds = new Rectangle(dtpX, dtpY, dtpW, dtpH);
            btnToday.Bounds = new Rectangle(dtpSessionDate.Right + 8, 0, todayW, btnH);

            if (stackToolbar)
            {
                int row2Y = btnH + 8;
                btnSaveAttendance.Bounds = new Rectangle(innerW - saveW, row2Y, saveW, btnH);
                btnCancelAttendance.Bounds = new Rectangle(btnSaveAttendance.Left - 8 - cancelW, row2Y, cancelW, btnH);
                btnMarkAllAttended.Bounds = new Rectangle(btnCancelAttendance.Left - 8 - markAllW, row2Y, markAllW, btnH);

                pnlActionToolbar.Bounds = new Rectangle(cardPad, toolbarTop, innerW, row2Y + btnH);
            }
            else
            {
                btnSaveAttendance.Bounds = new Rectangle(innerW - saveW, 0, saveW, btnH);
                btnCancelAttendance.Bounds = new Rectangle(btnSaveAttendance.Left - 8 - cancelW, 0, cancelW, btnH);
                btnMarkAllAttended.Bounds = new Rectangle(btnCancelAttendance.Left - 8 - markAllW, 0, markAllW, btnH);

                pnlActionToolbar.Bounds = new Rectangle(cardPad, toolbarTop, innerW, btnH);
            }

            // 3. Optional Warning Banner
            int nextY = pnlActionToolbar.Bottom + 8;
            if (pnlWarningBanner.Visible)
            {
                Size warnSz = TextRenderer.MeasureText(
                    lblWarningText.Text,
                    lblWarningText.Font,
                    new Size(Math.Max(200, innerW - 24), int.MaxValue),
                    TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix);
                int warnH = Math.Max(32, warnSz.Height + 12);
                pnlWarningBanner.Bounds = new Rectangle(cardPad, nextY, innerW, warnH);
                lblWarningText.Bounds = new Rectangle(12, 4, Math.Max(160, innerW - 24), warnH - 8);
                pnlWarningBanner.Invalidate();
                nextY = pnlWarningBanner.Bottom + 8;
            }

            // 4. Bottom Summary Footer
            int footerH = 38;
            int footerY = cardPad + innerH - footerH;
            pnlSummaryFooter.Bounds = new Rectangle(cardPad, footerY, innerW, footerH);

            int stateW = innerW < 560 ? 124 : 165;
            lblSummaryStats.Bounds = new Rectangle(10, 4, Math.Max(160, innerW - stateW - 20), footerH - 8);
            lblSaveState.Bounds = new Rectangle(innerW - stateW - 10, 4, stateW, footerH - 8);
            pnlSummaryFooter.Invalidate();
            UpdateSummaryFooter();

            // 5. DataGridView fills middle region + responsive columns
            int gridH = Math.Max(140, footerY - 8 - nextY);
            dgvRoster.Bounds = new Rectangle(cardPad, nextY, innerW, gridH);
            lblRosterEmpty.Bounds = new Rectangle(
                cardPad + 16,
                nextY + dgvRoster.ColumnHeadersHeight + 12,
                Math.Max(160, innerW - 32),
                Math.Max(60, gridH - dgvRoster.ColumnHeadersHeight - 24));

            AdaptRosterGridColumns(innerW);
        }

        private static int MeasureRosterColumnWidth(
            string headerText,
            string sampleCellText,
            Font headerFont,
            Font cellFont,
            Padding headerPad,
            Padding cellPad,
            int minFloor)
        {
            const TextFormatFlags flags = TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix;
            int headerW = TextRenderer.MeasureText(headerText, headerFont, Size.Empty, flags).Width + headerPad.Horizontal + 20;
            int cellW = string.IsNullOrEmpty(sampleCellText)
                ? 0
                : TextRenderer.MeasureText(sampleCellText, cellFont, Size.Empty, flags).Width + cellPad.Horizontal + 20;
            return Math.Max(minFloor, Math.Max(headerW, cellW));
        }

        private void AdaptRosterGridColumns(int gridWidth)
        {
            if (dgvRoster == null || dgvRoster.Columns.Count < 6)
                return;

            Font headerFont = dgvRoster.ColumnHeadersDefaultCellStyle.Font ?? PTUITheme.FontSmallBold;
            Font cellFont = dgvRoster.DefaultCellStyle.Font ?? PTUITheme.FontSmall;
            Padding defaultHeaderPad = dgvRoster.ColumnHeadersDefaultCellStyle.Padding;

            var colStt = dgvRoster.Columns["colStt"];
            var colMember = dgvRoster.Columns["colMember"];
            var colEnroll = dgvRoster.Columns["colEnrollDate"];
            var colStatus = dgvRoster.Columns["colStatus"];
            var colQuick = dgvRoster.Columns["colQuickMark"];
            var colNote = dgvRoster.Columns["colNote"];

            Padding sttPad = colStt.DefaultCellStyle.Padding;
            Padding enrollPad = colEnroll.DefaultCellStyle.Padding;

            // Đo động chịu DPI 125%-150% + padding ô + 20px dự phòng
            int sttW = MeasureRosterColumnWidth("STT", "999", headerFont, PTUITheme.FontSmallBold, sttPad, sttPad, 58);
            int enrollW = MeasureRosterColumnWidth("Ngày ĐK", "28/12/2026", headerFont, cellFont, enrollPad, enrollPad, 120);
            int fullStatusW = MeasureRosterColumnWidth("Trạng thái", "Chưa điểm danh", headerFont, RosterBadgeFont, defaultHeaderPad, new Padding(10, 0, 10, 0), 126);
            int compactStatusW = MeasureRosterColumnWidth("Trạng thái", "Chưa chấm", headerFont, RosterBadgeFont, defaultHeaderPad, new Padding(8, 0, 8, 0), 106);

            const TextFormatFlags pillFlags = TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix;
            int pill0W = TextRenderer.MeasureText("✓ Có mặt", RosterBadgeFont, Size.Empty, pillFlags).Width + 16;
            int pill1W = TextRenderer.MeasureText("✕ Vắng", RosterBadgeFont, Size.Empty, pillFlags).Width + 16;
            int pill2W = TextRenderer.MeasureText("✎ Có phép", RosterBadgeFont, Size.Empty, pillFlags).Width + 16;
            _fullQuickPillMinWidth = pill0W + pill1W + pill2W + 24;
            int fullQuickW = Math.Max(
                MeasureRosterColumnWidth("Điểm danh nhanh", string.Empty, headerFont, RosterBadgeFont, defaultHeaderPad, Padding.Empty, 244),
                _fullQuickPillMinWidth);

            int cPill0W = TextRenderer.MeasureText("✓ Có", RosterBadgeFont, Size.Empty, pillFlags).Width + 14;
            int cPill1W = TextRenderer.MeasureText("✕ Vắng", RosterBadgeFont, Size.Empty, pillFlags).Width + 14;
            int cPill2W = TextRenderer.MeasureText("✎ Phép", RosterBadgeFont, Size.Empty, pillFlags).Width + 14;
            int compactQuickW = Math.Max(188, cPill0W + cPill1W + cPill2W + 20);

            int usableW = Math.Max(420, gridWidth - SystemInformation.VerticalScrollBarWidth - 4);
            int fixedWideTotal = sttW + enrollW + fullStatusW + fullQuickW;

            // Chỉ hiện cột Ngày ĐK khi đủ chỗ cho cả 2 cột Fill (Học viên + Ghi chú); khi hẹp Ngày ĐK tự hiển thị ở dòng phụ cột Học viên
            bool showEnrollDateCol = usableW >= fixedWideTotal + 350;
            bool compactCols = !showEnrollDateCol && usableW < (sttW + fullStatusW + fullQuickW + 270);

            int targetStatusW = compactCols ? compactStatusW : fullStatusW;
            int targetQuickW = compactCols ? compactQuickW : fullQuickW;
            int fixedUsed = sttW + (showEnrollDateCol ? enrollW : 0) + targetStatusW + targetQuickW;

            int minMember = showEnrollDateCol ? 200 : (compactCols ? 150 : 160);
            int minNote = showEnrollDateCol ? 150 : (compactCols ? 120 : 110);
            int totalMinW = fixedUsed + minMember + minNote;

            colEnroll.Visible = showEnrollDateCol;
            colStt.MinimumWidth = sttW;
            colStt.Width = sttW;
            colEnroll.MinimumWidth = enrollW;
            colEnroll.Width = enrollW;
            colStatus.MinimumWidth = targetStatusW;
            colStatus.Width = targetStatusW;
            colQuick.MinimumWidth = targetQuickW;
            colQuick.Width = targetQuickW;
            _useCompactQuickPills = colQuick.Width < _fullQuickPillMinWidth;

            colMember.FillWeight = 55;
            colNote.FillWeight = 45;
            colMember.MinimumWidth = minMember;
            colNote.MinimumWidth = minNote;

            if (usableW >= totalMinW)
            {
                // Đủ rộng (Maximize / cửa sổ rộng): 2 cột Fill giãn phủ kín 100%, không hiện cuộn ngang thừa
                colMember.AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;
                colNote.AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;
            }
            else
            {
                // Hẹp (1100x680 hoặc DPI 125%-150%): giữ đúng độ rộng tối thiểu đọc được và cho phép cuộn ngang xem trọn Ghi chú
                colMember.AutoSizeMode = DataGridViewAutoSizeColumnMode.None;
                colNote.AutoSizeMode = DataGridViewAutoSizeColumnMode.None;
                colMember.Width = minMember;
                colNote.Width = minNote;
            }
        }

        // =========================================================================
        // DATA LOADING & CLASS LIST RENDERING
        // =========================================================================
        private void LoadAssignedClasses(int? preferredClassId)
        {
            _lastErrorMessage = null;

            var res = _classService.GetAssignedClasses(_ptId, includeInactive: true);
            if (!res.Success)
            {
                _allClasses = new List<PTGroupClassSummaryDto>();
                _filteredClasses = new List<PTGroupClassSummaryDto>();
                _kpi = new PTGroupClassKpiDto();
                _lastErrorMessage = res.Message;
                InvalidateKpiCards();
                RenderClassCards();
                ClearRosterView(res.Message);
                ShowToast(res.Message, isSuccess: false, isWarning: false);
                return;
            }

            _allClasses = res.Data ?? new List<PTGroupClassSummaryDto>();
            _kpi = PTGroupClassService.CalculateKpis(_allClasses);
            InvalidateKpiCards();

            ApplyClassFiltersAndRender(preferredClassId, forceReloadRoster: true);
        }

        private void InvalidateKpiCards()
        {
            foreach (var card in _kpiCards)
            {
                card?.Invalidate();
            }
        }

        private void ApplyClassFiltersAndRender(int? preferredClassId = null, bool forceReloadRoster = false)
        {
            string kw = txtClassSearch?.Text.Trim() ?? string.Empty;
            string typeFilter = cboClassType?.SelectedItem?.ToString() ?? "Tất cả";

            IEnumerable<PTGroupClassSummaryDto> query = _allClasses;

            if (!string.Equals(typeFilter, "Tất cả", StringComparison.OrdinalIgnoreCase))
            {
                if (string.Equals(typeFilter, "Khác", StringComparison.OrdinalIgnoreCase))
                {
                    var std = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "Yoga", "Boxing", "Zumba", "Pilates" };
                    query = query.Where(c => !std.Contains(c.ClassType));
                }
                else
                {
                    query = query.Where(c => string.Equals(c.ClassType, typeFilter, StringComparison.OrdinalIgnoreCase));
                }
            }

            if (!string.IsNullOrWhiteSpace(kw))
            {
                query = query.Where(c =>
                    c.ClassName.Contains(kw, StringComparison.OrdinalIgnoreCase) ||
                    c.ClassType.Contains(kw, StringComparison.OrdinalIgnoreCase) ||
                    c.RoomName.Contains(kw, StringComparison.OrdinalIgnoreCase) ||
                    c.BranchName.Contains(kw, StringComparison.OrdinalIgnoreCase) ||
                    c.DayOfWeek.Contains(kw, StringComparison.OrdinalIgnoreCase));
            }

            _filteredClasses = query.ToList();
            lblClassesTitle.Text = $"LỚP PHỤ TRÁCH ({_filteredClasses.Count})";

            int? targetId = preferredClassId ?? _selectedClass?.ClassID;
            var nextSelection = targetId.HasValue
                ? _filteredClasses.FirstOrDefault(c => c.ClassID == targetId.Value)
                : null;
            nextSelection ??= _filteredClasses.FirstOrDefault();

            bool selectionChanged = _selectedClass?.ClassID != nextSelection?.ClassID;
            _selectedClass = nextSelection;

            RenderClassCards();

            if (_selectedClass == null)
            {
                ClearRosterView(_allClasses.Count == 0
                    ? "Bạn hiện chưa được phân công phụ trách lớp học nhóm nào."
                    : "Không tìm thấy lớp học phù hợp với từ khóa hoặc bộ môn đã chọn.");
            }
            else if (forceReloadRoster || selectionChanged || _currentRoster == null || _currentRoster.ClassInfo.ClassID != _selectedClass.ClassID)
            {
                LoadHistoryAndRoster(_selectedClass.ClassID, _selectedDate);
            }
        }

        private void RenderClassCards()
        {
            pnlClassList.SuspendLayout();
            var oldCards = pnlClassList.Controls.Cast<Control>().ToList();
            pnlClassList.Controls.Clear();
            foreach (Control old in oldCards)
            {
                old.Dispose();
            }

            if (!string.IsNullOrWhiteSpace(_lastErrorMessage))
            {
                lblClassEmpty.Text = _lastErrorMessage;
                lblClassEmpty.ForeColor = PTUITheme.Red;
                lblClassEmpty.Visible = true;
                btnRetryLoad.Visible = true;
                pnlClassList.ResumeLayout(true);
                return;
            }

            btnRetryLoad.Visible = false;

            if (_filteredClasses.Count == 0)
            {
                lblClassEmpty.Text = _allClasses.Count == 0
                    ? "Chưa có lớp học nhóm nào được phân công cho bạn."
                    : "Không có lớp nào khớp bộ lọc hiện tại.";
                lblClassEmpty.ForeColor = PTUITheme.TextDarkMuted;
                lblClassEmpty.Visible = true;
                pnlClassList.ResumeLayout(true);
                return;
            }

            lblClassEmpty.Visible = false;

            int cardW = Math.Max(180, pnlClassList.Width - 6);
            foreach (var cls in _filteredClasses)
            {
                var itemPanel = CreateClassItemCard(cls, cardW);
                pnlClassList.Controls.Add(itemPanel);
            }

            pnlClassList.ResumeLayout(true);
            ResizeClassCardItems();
        }

        private PTUITheme.DoubleBufferedPanel CreateClassItemCard(PTGroupClassSummaryDto cls, int width)
        {
            bool isHovered = false;
            var card = new PTUITheme.DoubleBufferedPanel
            {
                Width = width,
                Height = 108,
                Margin = new Padding(0, 0, 0, 8),
                BackColor = PTUITheme.CardBg,
                Cursor = Cursors.Hand,
                Tag = cls
            };

            card.MouseEnter += (s, e) => { isHovered = true; card.Invalidate(); };
            card.MouseLeave += (s, e) => { isHovered = false; card.Invalidate(); };
            card.Click += (s, e) => SelectClass(cls);

            card.Paint += (s, e) =>
            {
                Graphics g = e.Graphics;
                g.SmoothingMode = SmoothingMode.AntiAlias;

                bool isSelected = _selectedClass != null && _selectedClass.ClassID == cls.ClassID;
                Color bg = isSelected ? CardItemSelectedBg : (isHovered ? CardItemHoverBg : CardItemBg);
                Color border = isSelected ? PTUITheme.PrimaryLime : (isHovered ? Color.FromArgb(66, 78, 102) : PTUITheme.CardBorder);

                Rectangle bounds = new Rectangle(0, 0, Math.Max(1, card.Width - 1), Math.Max(1, card.Height - 1));
                PTUITheme.DrawCard(g, bounds, radius: 10, customBg: bg, customBorder: border);

                int padX = 12;
                int rightEdge = bounds.Width - padX;

                // Top-right badge: Tạm ngưng / Hôm nay / Loại lớp
                string rightBadgeText;
                Color rightBadgeBg;
                Color rightBadgeFg;

                if (!cls.Status)
                {
                    rightBadgeText = "Tạm ngưng";
                    rightBadgeBg = PTUITheme.RedDark;
                    rightBadgeFg = PTUITheme.Red;
                }
                else if (cls.IsScheduledToday)
                {
                    rightBadgeText = "Hôm nay";
                    rightBadgeBg = PTUITheme.LimeDark;
                    rightBadgeFg = PTUITheme.PrimaryLime;
                }
                else
                {
                    rightBadgeText = string.IsNullOrWhiteSpace(cls.ClassType) ? "Lớp nhóm" : cls.ClassType;
                    (rightBadgeBg, rightBadgeFg) = GetClassTypeColors(cls.ClassType);
                }

                using var badgeFont = new Font("Segoe UI", 7.5f, FontStyle.Bold);
                int badgeW = Math.Max(54, TextRenderer.MeasureText(g, rightBadgeText, badgeFont, Size.Empty, TextFormatFlags.NoPrefix).Width + 14);
                Rectangle badgeRect = new Rectangle(rightEdge - badgeW, 10, badgeW, 20);
                PTUITheme.DrawBadge(g, rightBadgeText, badgeRect, rightBadgeBg, rightBadgeFg, badgeFont, 6);

                // Line 1: Class Name
                int nameW = Math.Max(80, badgeRect.Left - padX - 8);
                Rectangle nameRect = new Rectangle(padX, 9, nameW, 22);
                TextRenderer.DrawText(g, cls.ClassName, PTUITheme.FontBold, nameRect,
                    isSelected ? PTUITheme.PrimaryLime : PTUITheme.TextWhite,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);

                // Line 2: ClassType pill (if Hôm nay took right slot) + Location
                int metaX = padX;
                if (cls.Status && cls.IsScheduledToday && !string.IsNullOrWhiteSpace(cls.ClassType))
                {
                    var (typeBg, typeFg) = GetClassTypeColors(cls.ClassType);
                    int typeW = Math.Max(42, TextRenderer.MeasureText(g, cls.ClassType, badgeFont, Size.Empty, TextFormatFlags.NoPrefix).Width + 10);
                    Rectangle typeRect = new Rectangle(padX, 34, typeW, 18);
                    PTUITheme.DrawBadge(g, cls.ClassType, typeRect, typeBg, typeFg, badgeFont, 5);
                    metaX = typeRect.Right + 6;
                }

                Rectangle locRect = new Rectangle(metaX, 33, Math.Max(60, rightEdge - metaX), 20);
                TextRenderer.DrawText(g, cls.LocationDisplay, PTUITheme.FontSmall, locRect, PTUITheme.TextMuted,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);

                // Line 3: DayOfWeek & TimeSlot
                Rectangle schRect = new Rectangle(padX, 55, Math.Max(80, rightEdge - padX), 18);
                TextRenderer.DrawText(g, cls.ScheduleDisplay, PTUITheme.FontSmallBold, schRect, PTUITheme.Cyan,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);

                // Line 4: Occupancy progress bar + text
                string capText = $"Sĩ số: {cls.CapacityDisplay}";
                if (cls.TodayMarkedCount > 0)
                    capText += $" • HN: {cls.TodayAttendedCount}";

                using var capFont = new Font("Segoe UI", 8f, FontStyle.Bold);
                int capTextW = TextRenderer.MeasureText(g, capText, capFont, Size.Empty, TextFormatFlags.NoPrefix).Width + 4;
                int maxCapTextW = Math.Min(capTextW, (rightEdge - padX) / 2 + 24);
                Rectangle capRect = new Rectangle(rightEdge - maxCapTextW, 78, maxCapTextW, 20);
                TextRenderer.DrawText(g, capText, capFont, capRect, PTUITheme.TextMuted,
                    TextFormatFlags.Right | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);

                int barW = Math.Max(40, capRect.Left - padX - 10);
                Rectangle barBg = new Rectangle(padX, 85, barW, 7);
                using (var bTrack = new SolidBrush(Color.FromArgb(34, 40, 54)))
                {
                    PTUITheme.FillRoundedRectangle(g, bTrack, barBg, 3);
                }

                int fillW = cls.MaxCapacity > 0
                    ? Math.Min(barW, (int)Math.Round(barW * Math.Min(1.0, (double)cls.EnrolledCount / cls.MaxCapacity)))
                    : 0;
                if (fillW > 0)
                {
                    Color barColor = cls.OccupancyPercent >= 90 ? PTUITheme.Red
                        : (cls.OccupancyPercent >= 70 ? Amber : PTUITheme.PrimaryLime);
                    using var bFill = new SolidBrush(barColor);
                    PTUITheme.FillRoundedRectangle(g, bFill, new Rectangle(barBg.X, barBg.Y, Math.Max(6, fillW), barBg.Height), 3);
                }
            };

            _toolTip.SetToolTip(card,
                $"{cls.ClassName}\nBộ môn: {cls.ClassType}\nLịch: {cls.ScheduleDisplay}\nĐịa điểm: {cls.LocationDisplay}\nSĩ số: {cls.CapacityDisplay}");

            return card;
        }

        private static (Color Bg, Color Fg) GetClassTypeColors(string? classType)
        {
            return (classType ?? string.Empty).Trim().ToLowerInvariant() switch
            {
                "yoga" => (PTUITheme.CyanDark, PTUITheme.Cyan),
                "boxing" => (PTUITheme.RedDark, PTUITheme.Red),
                "zumba" => (AmberDark, Amber),
                "pilates" => (PurpleDark, Purple),
                _ => (Color.FromArgb(32, 38, 52), PTUITheme.TextMuted)
            };
        }

        private void SelectClass(PTGroupClassSummaryDto cls)
        {
            if (_selectedClass != null && _selectedClass.ClassID == cls.ClassID)
                return;

            if (!ConfirmDiscardIfDirty())
                return;

            _selectedClass = cls;
            foreach (Control c in pnlClassList.Controls)
            {
                c.Invalidate();
            }

            LoadHistoryAndRoster(cls.ClassID, _selectedDate);
        }

        // =========================================================================
        // ROSTER & HISTORY LOADING
        // =========================================================================
        private void LoadHistoryAndRoster(int classId, DateTime sessionDate)
        {
            LoadSessionHistoryDropdown(classId, sessionDate);
            LoadSessionRoster(classId, sessionDate);
        }

        private int MeasureLongestHistoryItemWidth()
        {
            if (cboHistory == null || cboHistory.Items.Count == 0)
                return 230;

            const TextFormatFlags flags = TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix;
            int maxW = 220;
            foreach (object item in cboHistory.Items)
            {
                string text = item?.ToString() ?? string.Empty;
                int w = TextRenderer.MeasureText(text, cboHistory.Font, Size.Empty, flags).Width;
                if (w > maxW)
                    maxW = w;
            }
            return maxW;
        }

        private void LoadSessionHistoryDropdown(int classId, DateTime currentDate)
        {
            var histRes = _classService.GetSessionHistory(_ptId, classId, take: 20);
            _sessionHistory = histRes.Success && histRes.Data != null
                ? histRes.Data
                : new List<PTSessionHistoryDto>();

            _suppressEvents = true;
            try
            {
                cboHistory.Items.Clear();
                cboHistory.Items.Add(new HistoryComboItem
                {
                    Text = _sessionHistory.Count > 0
                        ? $"Lịch sử điểm danh ({_sessionHistory.Count} buổi)"
                        : "Chưa có buổi nào đã điểm danh",
                    SessionDate = null
                });

                int selectedIdx = 0;
                for (int i = 0; i < _sessionHistory.Count; i++)
                {
                    var h = _sessionHistory[i];
                    cboHistory.Items.Add(new HistoryComboItem
                    {
                        Text = $"{h.SessionDateDisplay} — CM: {h.AttendedCount} | V: {h.AbsentCount} | CP: {h.ExcusedCount}",
                        SessionDate = h.SessionDate.Date
                    });
                    if (h.SessionDate.Date == currentDate.Date)
                    {
                        selectedIdx = i + 1;
                    }
                }

                cboHistory.SelectedIndex = selectedIdx;
                cboHistory.DropDownWidth = Math.Max(cboHistory.Width, MeasureLongestHistoryItemWidth() + 32);
            }
            finally
            {
                _suppressEvents = false;
            }
        }

        private bool CanEditCurrentSession =>
            _currentRoster != null
            && _currentRoster.ClassInfo.Status
            && _currentRoster.Members.Count > 0
            && _currentRoster.SessionDate.Date == DateTime.Today;

        private void LoadSessionRoster(int classId, DateTime sessionDate)
        {
            var res = _classService.GetSessionRoster(_ptId, classId, sessionDate);
            if (!res.Success || res.Data == null)
            {
                ClearRosterView(res.Message);
                ShowToast(res.Message, isSuccess: false, isWarning: false);
                return;
            }

            _currentRoster = res.Data;
            _selectedDate = _currentRoster.SessionDate.Date;
            _hasUnsavedChanges = false;

            var cls = _currentRoster.ClassInfo;
            lblSelectedClassName.Text = cls.ClassName;
            lblSelectedClassMeta.Text = $"{cls.ScheduleDisplay}   •   {cls.LocationDisplay}   •   Sĩ số: {cls.CapacityDisplay}";
            _toolTip.SetToolTip(lblSelectedClassName, cls.ClassName);
            _toolTip.SetToolTip(lblSelectedClassMeta, lblSelectedClassMeta.Text);

            lblClassStatusBadge.Visible = true;
            if (cls.Status)
            {
                lblClassStatusBadge.Text = "Đang hoạt động";
                lblClassStatusBadge.BackColor = PTUITheme.GreenDark;
                lblClassStatusBadge.ForeColor = PTUITheme.Green;
            }
            else
            {
                lblClassStatusBadge.Text = "Tạm ngưng";
                lblClassStatusBadge.BackColor = PTUITheme.RedDark;
                lblClassStatusBadge.ForeColor = PTUITheme.Red;
            }

            // Warning banner logic
            if (!cls.Status)
            {
                _warningAccent = PTUITheme.Red;
                _warningBg = PTUITheme.RedDark;
                lblWarningText.Text = "Lớp học đã tạm ngưng hoạt động — Chỉ được xem danh sách, không thể lưu hoặc sửa điểm danh.";
                lblWarningText.ForeColor = Color.FromArgb(254, 205, 211);
                pnlWarningBanner.Visible = true;
            }
            else if (_selectedDate < DateTime.Today)
            {
                _warningAccent = Amber;
                _warningBg = AmberDark;
                lblWarningText.Text = $"Buổi học ngày {_selectedDate:dd/MM/yyyy} đã qua — Chỉ được xem lịch sử, không thể điểm danh hoặc chỉnh sửa ngày trong quá khứ.";
                lblWarningText.ForeColor = Color.FromArgb(254, 240, 138);
                pnlWarningBanner.Visible = true;
            }
            else if (!_currentRoster.IsScheduledOnDate && !string.IsNullOrWhiteSpace(_currentRoster.DayMismatchWarning))
            {
                _warningAccent = Amber;
                _warningBg = AmberDark;
                lblWarningText.Text = _currentRoster.DayMismatchWarning;
                lblWarningText.ForeColor = Color.FromArgb(254, 240, 138);
                pnlWarningBanner.Visible = true;
            }
            else
            {
                pnlWarningBanner.Visible = false;
            }

            bool canEdit = CanEditCurrentSession;
            btnMarkAllAttended.Enabled = canEdit;
            btnSaveAttendance.Enabled = canEdit;
            btnCancelAttendance.Enabled = canEdit;
            btnSaveAttendance.BackColor = canEdit ? PTUITheme.PrimaryLime : Color.FromArgb(52, 58, 72);
            btnSaveAttendance.ForeColor = canEdit ? Color.Black : PTUITheme.TextDarkMuted;
            btnCancelAttendance.BackColor = canEdit ? Color.FromArgb(40, 46, 62) : Color.FromArgb(30, 34, 44);
            btnCancelAttendance.ForeColor = canEdit ? PTUITheme.TextWhite : PTUITheme.TextDarkMuted;
            btnCancelAttendance.FlatAppearance.BorderColor = canEdit ? Color.FromArgb(70, 78, 100) : PTUITheme.CardBorder;
            btnMarkAllAttended.BackColor = canEdit ? PTUITheme.GreenDark : Color.FromArgb(30, 34, 44);
            btnMarkAllAttended.ForeColor = canEdit ? PTUITheme.Green : PTUITheme.TextDarkMuted;
            btnMarkAllAttended.FlatAppearance.BorderColor = canEdit ? PTUITheme.Green : PTUITheme.CardBorder;
            dgvRoster.Columns["colNote"].ReadOnly = !canEdit;

            BindRosterGrid();
            UpdateSummaryFooter();
            RelayoutResponsive();
        }

        private void ClearRosterView(string emptyMessage)
        {
            _currentRoster = null;
            _hasUnsavedChanges = false;

            lblSelectedClassName.Text = "CHƯA CHỌN LỚP HỌC";
            lblSelectedClassMeta.Text = emptyMessage;
            lblClassStatusBadge.Visible = false;
            pnlWarningBanner.Visible = false;

            btnMarkAllAttended.Enabled = false;
            btnMarkAllAttended.BackColor = Color.FromArgb(30, 34, 44);
            btnMarkAllAttended.ForeColor = PTUITheme.TextDarkMuted;
            btnMarkAllAttended.FlatAppearance.BorderColor = PTUITheme.CardBorder;
            btnSaveAttendance.Enabled = false;
            btnSaveAttendance.BackColor = Color.FromArgb(52, 58, 72);
            btnSaveAttendance.ForeColor = PTUITheme.TextDarkMuted;
            btnCancelAttendance.Enabled = false;
            btnCancelAttendance.BackColor = Color.FromArgb(30, 34, 44);
            btnCancelAttendance.ForeColor = PTUITheme.TextDarkMuted;
            btnCancelAttendance.FlatAppearance.BorderColor = PTUITheme.CardBorder;

            _sessionHistory.Clear();
            _suppressEvents = true;
            try
            {
                cboHistory.Items.Clear();
                cboHistory.Items.Add(new HistoryComboItem
                {
                    Text = "Lịch sử điểm danh (0 buổi)",
                    SessionDate = null
                });
                cboHistory.SelectedIndex = 0;
            }
            finally
            {
                _suppressEvents = false;
            }

            dgvRoster.Rows.Clear();
            lblRosterEmpty.Text = emptyMessage;
            lblRosterEmpty.Visible = true;

            lblSummaryStats.Text = "Sĩ số: 0  |  Có mặt: 0  |  Vắng: 0  |  Có phép: 0  |  Chưa chấm: 0";
            lblSaveState.Text = string.Empty;
            RelayoutResponsive();
        }

        private void BindRosterGrid()
        {
            dgvRoster.CommitEdit(DataGridViewDataErrorContexts.Commit);
            dgvRoster.EndEdit();
            dgvRoster.Rows.Clear();

            if (_currentRoster == null || _currentRoster.Members.Count == 0)
            {
                lblRosterEmpty.Text = "Lớp học này hiện chưa có học viên đăng ký.\nKhi có học viên ghi danh, danh sách điểm danh sẽ hiển thị tại đây.";
                lblRosterEmpty.Visible = true;
                return;
            }

            lblRosterEmpty.Visible = false;

            for (int i = 0; i < _currentRoster.Members.Count; i++)
            {
                var m = _currentRoster.Members[i];
                int rowIdx = dgvRoster.Rows.Add(
                    (i + 1).ToString(),
                    m.MemberName,
                    m.EnrollmentDateDisplay,
                    m.StatusLabel,
                    string.Empty,
                    m.Note);

                var row = dgvRoster.Rows[rowIdx];
                row.Tag = m;
                row.Cells["colMember"].ToolTipText = $"{m.MemberName} ({m.MemberCode})\nSĐT: {m.Phone}\nNgày ĐK: {m.EnrollmentDateDisplay}";
                row.Cells["colNote"].ToolTipText = string.IsNullOrWhiteSpace(m.Note) ? "Nhấp để nhập ghi chú (tối đa 255 ký tự)" : m.Note;
            }

            dgvRoster.ClearSelection();
        }

        private void UpdateSummaryFooter()
        {
            if (_currentRoster == null)
            {
                lblSummaryStats.Text = "Sĩ số: 0  |  Có mặt: 0  |  Vắng: 0  |  Có phép: 0  |  Chưa chấm: 0";
                lblSaveState.Text = string.Empty;
                return;
            }

            int total = _currentRoster.TotalEnrolled;
            int attended = _currentRoster.AttendedCount;
            int absent = _currentRoster.AbsentCount;
            int excused = _currentRoster.ExcusedCount;
            int unmarked = _currentRoster.UnmarkedCount;
            double rate = _currentRoster.AttendanceRatePercent;

            string fullStats =
                $"Sĩ số: {total}  |  Có mặt: {attended} ({rate:0.#}%)  |  Vắng: {absent}  |  Có phép: {excused}  |  Chưa chấm: {unmarked}";
            string compactStats =
                $"Sĩ số: {total} | Có mặt: {attended} ({rate:0.#}%) | Vắng: {absent} | Phép: {excused} | Chưa: {unmarked}";

            int statsAvailW = Math.Max(160, lblSummaryStats.Width - 4);
            int fullStatsW = TextRenderer.MeasureText(fullStats, lblSummaryStats.Font, Size.Empty, TextFormatFlags.NoPrefix).Width;
            lblSummaryStats.Text = fullStatsW <= statsAvailW ? fullStats : compactStats;
            _toolTip.SetToolTip(lblSummaryStats, fullStats);

            if (_hasUnsavedChanges)
            {
                lblSaveState.Text = "● Có thay đổi chưa lưu";
                lblSaveState.ForeColor = Amber;
            }
            else if (total == 0)
            {
                lblSaveState.Text = "Chưa có học viên";
                lblSaveState.ForeColor = PTUITheme.TextDarkMuted;
            }
            else if (unmarked == total)
            {
                lblSaveState.Text = "Chưa điểm danh buổi này";
                lblSaveState.ForeColor = PTUITheme.TextDarkMuted;
            }
            else
            {
                lblSaveState.Text = "✓ Đã lưu vào hệ thống";
                lblSaveState.ForeColor = PTUITheme.Green;
            }
        }

        // =========================================================================
        // USER INTERACTIONS
        // =========================================================================
        private void DtpSessionDate_ValueChanged(object? sender, EventArgs e)
        {
            if (_suppressEvents) return;

            DateTime chosen = dtpSessionDate.Value.Date;
            if (chosen > DateTime.Today)
            {
                DateTime fallbackDate = (_selectedDate != DateTime.Today && _hasUnsavedChanges)
                    ? _selectedDate
                    : DateTime.Today;

                _suppressEvents = true;
                try
                {
                    dtpSessionDate.Value = fallbackDate;
                }
                finally
                {
                    _suppressEvents = false;
                }

                ShowToast("Không thể điểm danh cho ngày trong tương lai.", isSuccess: false, isWarning: true);

                if (_selectedDate != fallbackDate)
                {
                    _selectedDate = fallbackDate;
                    if (_selectedClass != null)
                    {
                        LoadHistoryAndRoster(_selectedClass.ClassID, _selectedDate);
                    }
                }
                return;
            }

            if (chosen == _selectedDate) return;

            if (!ConfirmDiscardIfDirty())
            {
                _suppressEvents = true;
                try { dtpSessionDate.Value = _selectedDate; }
                finally { _suppressEvents = false; }
                return;
            }

            _selectedDate = chosen;
            if (_selectedClass != null)
            {
                LoadHistoryAndRoster(_selectedClass.ClassID, _selectedDate);
            }
        }

        private void CboHistory_SelectedIndexChanged(object? sender, EventArgs e)
        {
            if (_suppressEvents) return;
            if (cboHistory.SelectedItem is not HistoryComboItem item || !item.SessionDate.HasValue)
                return;

            DateTime target = item.SessionDate.Value.Date;
            if (target == _selectedDate) return;

            if (!ConfirmDiscardIfDirty())
            {
                SyncHistoryDropdownSelection();
                return;
            }

            _selectedDate = target;
            _suppressEvents = true;
            try
            {
                if (target <= dtpSessionDate.MaxDate && target >= dtpSessionDate.MinDate)
                    dtpSessionDate.Value = target;
            }
            finally
            {
                _suppressEvents = false;
            }

            if (_selectedClass != null)
            {
                LoadSessionRoster(_selectedClass.ClassID, _selectedDate);
            }
        }

        private void SyncHistoryDropdownSelection()
        {
            _suppressEvents = true;
            try
            {
                int found = 0;
                for (int i = 1; i < cboHistory.Items.Count; i++)
                {
                    if (cboHistory.Items[i] is HistoryComboItem hi && hi.SessionDate == _selectedDate)
                    {
                        found = i;
                        break;
                    }
                }
                cboHistory.SelectedIndex = found;
            }
            finally
            {
                _suppressEvents = false;
            }
        }

        private void BtnMarkAllAttended_Click(object? sender, EventArgs e)
        {
            if (!CanEditCurrentSession)
                return;

            dgvRoster.CommitEdit(DataGridViewDataErrorContexts.Commit);
            dgvRoster.EndEdit();

            foreach (DataGridViewRow row in dgvRoster.Rows)
            {
                if (row.Tag is PTSessionRosterItemDto m)
                {
                    m.AttendanceStatus = PTGroupClassService.StatusAttended;
                    row.Cells["colStatus"].Value = m.StatusLabel;
                }
            }

            _hasUnsavedChanges = true;
            dgvRoster.Invalidate();
            UpdateSummaryFooter();
            ShowToast("Đã đánh dấu \"Có mặt\" cho toàn bộ học viên. Nhấn \"Lưu điểm danh\" để xác nhận lưu vào CSDL.", isSuccess: true, isWarning: true);
        }

        private void BtnCancelAttendance_Click(object? sender, EventArgs e)
        {
            if (_currentRoster == null || _currentRoster.Members.Count == 0)
                return;

            foreach (var m in _currentRoster.Members)
            {
                m.AttendanceStatus = PTGroupClassService.StatusUnmarked;
            }

            _hasUnsavedChanges = true;
            dgvRoster.Invalidate();
            UpdateSummaryFooter();
            ShowToast("Đã bỏ chọn toàn bộ trạng thái điểm danh.", isSuccess: true, isWarning: false);
        }

        private void BtnSaveAttendance_Click(object? sender, EventArgs e)
        {
            if (_selectedClass == null || _currentRoster == null)
                return;

            dgvRoster.CommitEdit(DataGridViewDataErrorContexts.Commit);
            dgvRoster.EndEdit();

            if (!_currentRoster.ClassInfo.Status)
            {
                ShowToast("Lớp học đã tạm ngưng hoạt động, không thể lưu điểm danh.", isSuccess: false, isWarning: false);
                return;
            }

            if (_selectedDate > DateTime.Today)
            {
                ShowToast("Không thể điểm danh cho ngày trong tương lai.", isSuccess: false, isWarning: true);
                return;
            }

            if (_selectedDate < DateTime.Today)
            {
                ShowToast("Không thể điểm danh hoặc chỉnh sửa điểm danh cho ngày trong quá khứ.", isSuccess: false, isWarning: true);
                return;
            }

            if (_currentRoster.Members.Count == 0)
            {
                ShowToast("Lớp học hiện chưa có học viên đăng ký.", isSuccess: false, isWarning: true);
                return;
            }

            // Đồng bộ ghi chú từ grid vào DTO trước khi validate & lưu
            foreach (DataGridViewRow row in dgvRoster.Rows)
            {
                if (row.Tag is PTSessionRosterItemDto m)
                {
                    m.Note = (row.Cells["colNote"].Value?.ToString() ?? string.Empty).Trim();
                }
            }

            if (!_currentRoster.IsScheduledOnDate)
            {
                var confirm = MessageBox.Show(
                    this,
                    $"Ngày {_selectedDate:dd/MM/yyyy} không nằm trong lịch cố định ({_currentRoster.ClassInfo.DayOfWeek}).\nBạn có chắc chắn muốn lưu điểm danh buổi học bù cho ngày này không?",
                    "Xác nhận điểm danh buổi học bù",
                    MessageBoxButtons.YesNo,
                    MessageBoxIcon.Question);
                if (confirm != DialogResult.Yes)
                    return;
            }

            var payload = _currentRoster.Members
                .Select(m => new PTAttendanceSaveItemDto
                {
                    MemberID = m.MemberID,
                    AttendanceStatus = m.AttendanceStatus,
                    Note = m.Note
                })
                .ToList();

            var result = _classService.SaveSessionAttendance(_ptId, _selectedClass.ClassID, _selectedDate, payload);
            if (!result.Success)
            {
                ShowToast(result.Message, isSuccess: false, isWarning: false);
                return;
            }

            _hasUnsavedChanges = false;
            ShowToast(result.Message, isSuccess: true, isWarning: false);

            // Refresh KPI cards, left class list badges, history dropdown, and current roster
            LoadAssignedClasses(_selectedClass.ClassID);
        }

        private bool ConfirmDiscardIfDirty()
        {
            if (!_hasUnsavedChanges)
                return true;

            var ans = MessageBox.Show(
                this,
                "Bạn đang có thay đổi điểm danh chưa lưu.\nBạn có muốn bỏ qua các thay đổi chưa lưu và tiếp tục không?",
                "Chưa lưu điểm danh",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Warning);

            return ans == DialogResult.Yes;
        }

        // =========================================================================
        // DATAGRIDVIEW CUSTOM PAINTING & 1-CLICK ATTENDANCE
        // =========================================================================
        private void DgvRoster_CellPainting(object? sender, DataGridViewCellPaintingEventArgs e)
        {
            if (e.Graphics == null || e.RowIndex < 0 || e.RowIndex >= dgvRoster.Rows.Count)
                return;
            if (dgvRoster.Rows[e.RowIndex].Tag is not PTSessionRosterItemDto item)
                return;

            string colName = dgvRoster.Columns[e.ColumnIndex].Name;
            if (colName != "colMember" && colName != "colStatus" && colName != "colQuickMark")
                return;

            e.PaintBackground(e.ClipBounds, true);
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            if (colName == "colMember")
            {
                bool enrollColHidden = !dgvRoster.Columns["colEnrollDate"].Visible;
                string subLine = string.IsNullOrWhiteSpace(item.Phone)
                    ? item.MemberCode
                    : $"{item.MemberCode} • {item.Phone}";
                if (enrollColHidden)
                {
                    subLine += $" • ĐK {item.EnrollmentDate:dd/MM/yy}";
                }

                Rectangle rName = new Rectangle(e.CellBounds.X + 8, e.CellBounds.Y + 6, Math.Max(40, e.CellBounds.Width - 14), 20);
                Rectangle rSub = new Rectangle(e.CellBounds.X + 8, e.CellBounds.Y + 27, Math.Max(40, e.CellBounds.Width - 14), 18);

                TextRenderer.DrawText(g, item.MemberName, PTUITheme.FontSmallBold, rName, PTUITheme.TextWhite,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
                TextRenderer.DrawText(g, subLine, PTUITheme.FontSmall, rSub, PTUITheme.TextDarkMuted,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);

                DrawBottomRowBorder(g, e.CellBounds);
                e.Handled = true;
                return;
            }

            if (colName == "colStatus")
            {
                Color bg;
                Color fg;
                string text;

                switch (item.AttendanceStatus)
                {
                    case PTGroupClassService.StatusAttended:
                        bg = PTUITheme.GreenDark;
                        fg = PTUITheme.Green;
                        text = "✓ Có mặt";
                        break;
                    case PTGroupClassService.StatusAbsent:
                        bg = PTUITheme.RedDark;
                        fg = PTUITheme.Red;
                        text = "✕ Vắng";
                        break;
                    case PTGroupClassService.StatusExcused:
                        bg = AmberDark;
                        fg = Amber;
                        text = "✎ Có phép";
                        break;
                    default:
                        bg = Color.FromArgb(32, 37, 50);
                        fg = PTUITheme.TextDarkMuted;
                        text = e.CellBounds.Width < 118 ? "Chưa chấm" : "Chưa điểm danh";
                        break;
                }

                int bw = Math.Max(76, e.CellBounds.Width - 12);
                int bh = 24;
                Rectangle badgeRect = new Rectangle(
                    e.CellBounds.X + (e.CellBounds.Width - bw) / 2,
                    e.CellBounds.Y + (e.CellBounds.Height - bh) / 2,
                    bw, bh);

                PTUITheme.DrawBadge(g, text, badgeRect, bg, fg, RosterBadgeFont, 6);

                DrawBottomRowBorder(g, e.CellBounds);
                e.Handled = true;
                return;
            }

            if (colName == "colQuickMark")
            {
                bool canEdit = CanEditCurrentSession;
                bool compactPills = _useCompactQuickPills;
                var rects = GetQuickMarkRects(e.CellBounds, compactPills);

                DrawTogglePill(g, rects[0], compactPills ? "✓ Có" : "✓ Có mặt",
                    item.AttendanceStatus == PTGroupClassService.StatusAttended,
                    PTUITheme.Green, PTUITheme.GreenDark, canEdit);

                DrawTogglePill(g, rects[1], "✕ Vắng",
                    item.AttendanceStatus == PTGroupClassService.StatusAbsent,
                    PTUITheme.Red, PTUITheme.RedDark, canEdit);

                DrawTogglePill(g, rects[2], compactPills ? "✎ Phép" : "✎ Có phép",
                    item.AttendanceStatus == PTGroupClassService.StatusExcused,
                    Amber, AmberDark, canEdit);

                DrawBottomRowBorder(g, e.CellBounds);
                e.Handled = true;
            }
        }

        private static void DrawBottomRowBorder(Graphics g, Rectangle cellBounds)
        {
            using var p = new Pen(PTUITheme.CardBorder, 1f);
            g.DrawLine(p, cellBounds.Left, cellBounds.Bottom - 1, cellBounds.Right, cellBounds.Bottom - 1);
        }

        private static Rectangle[] GetQuickMarkRects(Rectangle cellBounds, bool compact)
        {
            int gap = 5;
            int h = 28;
            int innerW = Math.Max(164, cellBounds.Width - 12);
            int availForButtons = Math.Max(150, innerW - gap * 2);

            int w0 = compact ? (int)Math.Round(availForButtons * 0.30) : (int)Math.Round(availForButtons * 0.34);
            int w1 = compact ? (int)Math.Round(availForButtons * 0.34) : (int)Math.Round(availForButtons * 0.30);
            int w2 = availForButtons - w0 - w1;

            int totalW = w0 + w1 + w2 + gap * 2;
            int startX = cellBounds.X + Math.Max(4, (cellBounds.Width - totalW) / 2);
            int y = cellBounds.Y + (cellBounds.Height - h) / 2;

            return new[]
            {
                new Rectangle(startX, y, w0, h),
                new Rectangle(startX + w0 + gap, y, w1, h),
                new Rectangle(startX + w0 + gap + w1 + gap, y, w2, h)
            };
        }

        private static void DrawTogglePill(
            Graphics g,
            Rectangle rect,
            string text,
            bool isActive,
            Color accent,
            Color activeBg,
            bool enabled)
        {
            Color bg = !enabled
                ? Color.FromArgb(24, 27, 36)
                : (isActive ? accent : Color.FromArgb(24, 29, 40));
            Color fg = !enabled
                ? Color.FromArgb(95, 102, 118)
                : (isActive ? Color.Black : accent);
            Color border = !enabled
                ? PTUITheme.CardBorder
                : (isActive ? accent : Color.FromArgb(95, accent.R, accent.G, accent.B));

            using (var b = new SolidBrush(bg))
            {
                PTUITheme.FillRoundedRectangle(g, b, rect, 6);
            }
            using (var p = new Pen(border, 1f))
            {
                PTUITheme.DrawRoundedRectangle(g, p, rect, 6);
            }
            TextRenderer.DrawText(g, text, RosterBadgeFont, rect, fg,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);
        }

        private void DgvRoster_CellMouseMove(object? sender, DataGridViewCellMouseEventArgs e)
        {
            if (e.RowIndex >= 0
                && e.ColumnIndex == dgvRoster.Columns["colQuickMark"].Index
                && CanEditCurrentSession)
            {
                dgvRoster.Cursor = Cursors.Hand;
            }
            else
            {
                dgvRoster.Cursor = Cursors.Default;
            }
        }

        private void DgvRoster_CellMouseClick(object? sender, DataGridViewCellMouseEventArgs e)
        {
            if (e.RowIndex < 0 || e.ColumnIndex != dgvRoster.Columns["colQuickMark"].Index)
                return;
            if (!CanEditCurrentSession)
            {
                if (_currentRoster != null && _currentRoster.ClassInfo.Status && _currentRoster.SessionDate.Date < DateTime.Today)
                {
                    ShowToast("Không thể điểm danh cho ngày trong quá khứ. Nhấn \"Hôm nay\" để điểm danh buổi học hôm nay.", isSuccess: false, isWarning: true);
                }
                return;
            }
            if (dgvRoster.Rows[e.RowIndex].Tag is not PTSessionRosterItemDto item)
                return;

            Rectangle cellRect = dgvRoster.GetCellDisplayRectangle(e.ColumnIndex, e.RowIndex, false);
            bool compactPills = _useCompactQuickPills;
            var rects = GetQuickMarkRects(cellRect, compactPills);

            Point clickPt = new Point(cellRect.X + e.X, cellRect.Y + e.Y);
            string? newStatus = null;

            if (rects[0].Contains(clickPt))
                newStatus = PTGroupClassService.StatusAttended;
            else if (rects[1].Contains(clickPt))
                newStatus = PTGroupClassService.StatusAbsent;
            else if (rects[2].Contains(clickPt))
                newStatus = PTGroupClassService.StatusExcused;

            if (newStatus == null || item.AttendanceStatus == newStatus)
                return;

            item.AttendanceStatus = newStatus;
            dgvRoster.Rows[e.RowIndex].Cells["colStatus"].Value = item.StatusLabel;
            dgvRoster.InvalidateRow(e.RowIndex);

            _hasUnsavedChanges = true;
            UpdateSummaryFooter();
        }

        private void DgvRoster_CellBeginEdit(object? sender, DataGridViewCellCancelEventArgs e)
        {
            if (e.RowIndex < 0 || dgvRoster.Columns[e.ColumnIndex].Name != "colNote")
            {
                e.Cancel = true;
                return;
            }

            if (!CanEditCurrentSession)
            {
                e.Cancel = true;
            }
        }

        private void DgvRoster_EditingControlShowing(object? sender, DataGridViewEditingControlShowingEventArgs e)
        {
            if (e.Control is TextBox tb)
            {
                tb.BackColor = PTUITheme.InputBg;
                tb.ForeColor = PTUITheme.TextWhite;
                tb.BorderStyle = BorderStyle.FixedSingle;
                tb.Font = PTUITheme.FontSmall;
                tb.MaxLength = PTGroupClassService.MaxNoteLength;
            }
        }

        private void DgvRoster_CellEndEdit(object? sender, DataGridViewCellEventArgs e)
        {
            if (e.RowIndex < 0 || dgvRoster.Columns[e.ColumnIndex].Name != "colNote")
                return;
            if (dgvRoster.Rows[e.RowIndex].Tag is not PTSessionRosterItemDto item)
                return;

            string updated = (dgvRoster.Rows[e.RowIndex].Cells[e.ColumnIndex].Value?.ToString() ?? string.Empty).Trim();
            if (updated.Length > PTGroupClassService.MaxNoteLength)
                updated = updated.Substring(0, PTGroupClassService.MaxNoteLength);

            dgvRoster.Rows[e.RowIndex].Cells[e.ColumnIndex].Value = updated;
            dgvRoster.Rows[e.RowIndex].Cells[e.ColumnIndex].ToolTipText =
                string.IsNullOrWhiteSpace(updated) ? "Nhấp để nhập ghi chú (tối đa 255 ký tự)" : updated;

            if (!string.Equals(item.Note, updated, StringComparison.Ordinal))
            {
                item.Note = updated;
                _hasUnsavedChanges = true;
                UpdateSummaryFooter();
            }
        }

        // =========================================================================
        // TOAST NOTIFICATIONS
        // =========================================================================
        private void ShowToast(string message, bool isSuccess, bool isWarning)
        {
            _toastTimer.Stop();

            if (isWarning)
            {
                _toastAccent = Amber;
                _toastBg = AmberDark;
                lblToastText.ForeColor = Color.FromArgb(254, 240, 138);
            }
            else if (isSuccess)
            {
                _toastAccent = PTUITheme.Green;
                _toastBg = PTUITheme.GreenDark;
                lblToastText.ForeColor = Color.FromArgb(187, 247, 208);
            }
            else
            {
                _toastAccent = PTUITheme.Red;
                _toastBg = PTUITheme.RedDark;
                lblToastText.ForeColor = Color.FromArgb(254, 205, 211);
            }

            lblToastText.Text = message;
            _toolTip.SetToolTip(lblToastText, message);
            pnlToast.Visible = true;
            RelayoutResponsive();
            _toastTimer.Start();
        }

        private void HideToast()
        {
            if (!pnlToast.Visible) return;
            pnlToast.Visible = false;
            RelayoutResponsive();
        }
    }
}
