using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;
using QuanLyGym.BLL.DTOs.PT;
using QuanLyGym.BLL.Services.PT;
using QuanLyGym.UI.Helpers;

namespace QuanLyGym.UI.Forms.PT
{
    public partial class ucBaoCaoSuCo : UserControl
    {
        private static readonly Color Amber = Color.FromArgb(245, 158, 11);
        private static readonly Color AmberDark = Color.FromArgb(48, 37, 16);
        private static readonly Color GridBg = Color.FromArgb(20, 24, 33);
        private static readonly Color GridAltBg = Color.FromArgb(24, 29, 40);
        private static readonly Color GridHeaderBg = Color.FromArgb(28, 34, 46);
        private static readonly Color GridSelectBg = Color.FromArgb(35, 43, 58);
        private static readonly Color DetailPanelBg = Color.FromArgb(18, 22, 30);

        private sealed class ComboItem<T>
        {
            public string Text { get; set; } = string.Empty;
            public T Value { get; set; } = default!;
            public override string ToString() => Text;
        }

        private readonly PTIncidentService _incidentService = new PTIncidentService();
        private readonly ToolTip _detailToolTip = new ToolTip();
        private readonly int _ptId;

        // State
        private int _accountId;
        private int _ptBranchId = 1;
        private bool _isEquipmentMode = true;
        private string _historyFilter = "All"; // "All" | "Equipment" | "Service"
        private string? _selectedIssueTag = null;
        private int? _selectedRating = null;
        private bool _suppressDropdownEvents = false;
        private bool _isRelayouting = false;
        private List<PTIncidentItemDto> _allIncidents = new List<PTIncidentItemDto>();
        private List<PTIncidentItemDto> _filteredIncidents = new List<PTIncidentItemDto>();

        // Root Cards
        private Panel cardForm = null!;
        private Panel cardHistory = null!;

        // Left Card Controls
        private Label lblFormTitle = null!;
        private Button btnTabEquipment = null!;
        private Button btnTabService = null!;
        private Panel pnlFormScroll = null!;
        private Panel pnlEquipmentFields = null!;
        private Panel pnlServiceFields = null!;
        private Panel pnlDescWrap = null!;

        // Equipment Mode Controls
        private Label lblEquipBranch = null!;
        private Label lblEquipRoom = null!;
        private ComboBox cboEquipBranch = null!;
        private ComboBox cboEquipRoom = null!;
        private Label lblEquipment = null!;
        private ComboBox cboEquipment = null!;
        private Label lblIssueTags = null!;
        private Panel pnlIssueTags = null!;
        private readonly List<Button> _issueTagButtons = new List<Button>();
        private Form? _hostForm;
        private FormWindowState _lastHostWindowState = FormWindowState.Normal;
        private bool _deferredRelayoutQueued;

        // Service Mode Controls
        private Label lblServiceBranch = null!;
        private ComboBox cboServiceBranch = null!;
        private Label lblServiceTopic = null!;
        private ComboBox cboServiceTopic = null!;
        private Label lblRateHead = null!;
        private FlowLayoutPanel pnlStars = null!;
        private readonly StarRatingButton[] _starButtons = new StarRatingButton[5];
        private Label lblRatingText = null!;
        private Button btnClearRating = null!;

        // Shared Form Controls
        private Label lblDescHeader = null!;
        private Label lblCharCount = null!;
        private TextBox txtDescription = null!;
        private Button btnSubmit = null!;

        // Right History Controls
        private Label lblHistoryTitle = null!;
        private FlowLayoutPanel pnlHistoryFilters = null!;
        private DataGridView dgvHistory = null!;
        private Panel pnlDetail = null!;
        private Panel pnlDetailScroll = null!;
        private Label lblDetailContent = null!;
        private Label lblDetailReply = null!;

        public ucBaoCaoSuCo() : this(1)
        {
        }

        public ucBaoCaoSuCo(int ptId)
        {
            _ptId = ptId > 0 ? ptId : 1;

            InitializeComponent();
            EnableDoubleBuffer(this);
            this.DoubleBuffered = true;
            this.ResizeRedraw = true;
            this.BackColor = PTUITheme.BgDark;
            this.Dock = DockStyle.Fill;

            BuildLayout();
            ResolvePTContext();
            PopulateBranchAndEquipmentDropdowns(preserveSelection: false);
            SwitchFormMode(true);
            LoadIncidentHistory();

            this.Load += (s, e) =>
            {
                AttachHostFormEvents();
                RelayoutResponsive();
                QueueDeferredRelayout();
            };
            this.ParentChanged += (s, e) => AttachHostFormEvents();
            this.VisibleChanged += (s, e) =>
            {
                if (this.Visible)
                {
                    RelayoutResponsive();
                    QueueDeferredRelayout();
                }
            };
            this.SizeChanged += (s, e) =>
            {
                RelayoutResponsive();
                QueueDeferredRelayout();
            };

            PTPortalSync.DataChanged += OnSharedDataChanged;
            this.Disposed += (s, e) =>
            {
                DetachHostFormEvents();
                PTPortalSync.DataChanged -= OnSharedDataChanged;
                _detailToolTip.Dispose();
            };
        }

        private void AttachHostFormEvents()
        {
            Form? host = this.FindForm();
            if (ReferenceEquals(host, _hostForm))
                return;

            DetachHostFormEvents();
            _hostForm = host;
            if (_hostForm != null)
            {
                _lastHostWindowState = _hostForm.WindowState;
                _hostForm.SizeChanged += HostForm_SizeChanged;
            }
        }

        private void DetachHostFormEvents()
        {
            if (_hostForm != null)
            {
                _hostForm.SizeChanged -= HostForm_SizeChanged;
                _hostForm = null;
            }
        }

        private void HostForm_SizeChanged(object? sender, EventArgs e)
        {
            if (_hostForm == null || IsDisposed)
                return;

            if (_hostForm.WindowState != _lastHostWindowState)
            {
                _lastHostWindowState = _hostForm.WindowState;
                QueueDeferredRelayout();
            }
        }

        private void QueueDeferredRelayout()
        {
            if (_deferredRelayoutQueued || IsDisposed || !IsHandleCreated)
                return;

            _deferredRelayoutQueued = true;
            BeginInvoke(new Action(() =>
            {
                _deferredRelayoutQueued = false;
                if (!IsDisposed)
                {
                    RelayoutResponsive();
                }
            }));
        }

        public void RefreshData()
        {
            ResolvePTContext();
            bool hasBranches = cboEquipBranch.Items.Count > 0;
            PopulateBranchAndEquipmentDropdowns(preserveSelection: hasBranches);
            LoadIncidentHistory();
            RelayoutResponsive();
        }

        private void OnSharedDataChanged()
        {
            if (IsDisposed) return;
            if (InvokeRequired)
            {
                BeginInvoke(new Action(LoadIncidentHistory));
                return;
            }
            LoadIncidentHistory();
        }

        private void ResolvePTContext()
        {
            var ctx = _incidentService.GetPTAccountAndBranch(_ptId, UserSession.AccountID);
            _accountId = ctx.AccountID;
            _ptBranchId = ctx.BranchID > 0 ? ctx.BranchID : 1;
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

        private static void StyleIncidentComboBox(ComboBox cbo)
        {
            cbo.FlatStyle = FlatStyle.Flat;
            cbo.DropDownStyle = ComboBoxStyle.DropDownList;
            cbo.DrawMode = DrawMode.OwnerDrawFixed;
            cbo.BackColor = Color.FromArgb(20, 24, 33);
            cbo.ForeColor = Color.White;
            cbo.Font = PTUITheme.FontRegular;
            cbo.ItemHeight = 30;

            cbo.DrawItem += (s, e) =>
            {
                if (e.Index < 0) return;
                Graphics g = e.Graphics;
                bool isDisabled = !cbo.Enabled;
                bool isSelected = !isDisabled && (e.State & DrawItemState.Selected) == DrawItemState.Selected;
                Color bg = isSelected ? Color.FromArgb(36, 44, 60) : Color.FromArgb(20, 24, 33);
                Color fg = isDisabled ? PTUITheme.TextDarkMuted : (isSelected ? PTUITheme.PrimaryLime : Color.White);

                using (SolidBrush b = new SolidBrush(bg))
                {
                    g.FillRectangle(b, e.Bounds);
                }

                string text = cbo.Items[e.Index]?.ToString() ?? string.Empty;
                int rightReserve = (e.State & DrawItemState.ComboBoxEdit) == DrawItemState.ComboBoxEdit ? 28 : 12;
                Rectangle textRect = new Rectangle(
                    e.Bounds.X + 10,
                    e.Bounds.Y,
                    Math.Max(20, e.Bounds.Width - 10 - rightReserve),
                    e.Bounds.Height);
                TextRenderer.DrawText(
                    g,
                    text,
                    PTUITheme.FontRegular,
                    textRect,
                    fg,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
            };
        }

        private void BuildLayout()
        {
            this.SuspendLayout();
            this.AutoScaleMode = AutoScaleMode.None;
            this.AutoScroll = false;

            cardForm = CreateFormCard();
            cardHistory = CreateHistoryCard();

            this.Controls.Add(cardForm);
            this.Controls.Add(cardHistory);

            this.ResumeLayout(false);
            RelayoutResponsive();
        }

        private static Panel CreateDarkCard()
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

        private Panel CreateFormCard()
        {
            Panel card = CreateDarkCard();

            lblFormTitle = new Label
            {
                Text = "GỬI BÁO HỎNG & PHẢN ÁNH",
                Font = PTUITheme.FontSection,
                ForeColor = PTUITheme.TextWhite,
                BackColor = PTUITheme.CardBg,
                AutoSize = false,
                TextAlign = ContentAlignment.MiddleLeft,
                UseMnemonic = false
            };

            btnTabEquipment = new Button
            {
                Text = "Báo hỏng thiết bị",
                Font = PTUITheme.FontSmallBold,
                FlatStyle = FlatStyle.Flat,
                Cursor = Cursors.Hand,
                UseMnemonic = false,
                UseCompatibleTextRendering = false
            };
            btnTabEquipment.Click += (s, e) => SwitchFormMode(true);

            btnTabService = new Button
            {
                Text = "Phản ánh dịch vụ",
                Font = PTUITheme.FontSmallBold,
                FlatStyle = FlatStyle.Flat,
                Cursor = Cursors.Hand,
                UseMnemonic = false,
                UseCompatibleTextRendering = false
            };
            btnTabService.Click += (s, e) => SwitchFormMode(false);

            pnlFormScroll = new Panel
            {
                AutoScroll = true,
                BackColor = PTUITheme.CardBg
            };
            EnableDoubleBuffer(pnlFormScroll);

            // A. Equipment Mode Fields
            pnlEquipmentFields = BuildEquipmentFieldsPanel();

            // B. Service Mode Fields
            pnlServiceFields = BuildServiceFieldsPanel();
            pnlServiceFields.Visible = false;

            // C. Shared Description + Char Counter
            pnlDescWrap = new Panel
            {
                BackColor = PTUITheme.CardBg
            };

            lblDescHeader = new Label
            {
                Text = "Mô tả tình trạng hỏng hóc:",
                Font = PTUITheme.FontSmallBold,
                ForeColor = PTUITheme.TextMuted,
                BackColor = PTUITheme.CardBg,
                AutoSize = true,
                UseMnemonic = false
            };

            lblCharCount = new Label
            {
                Text = "0 / 500 ký tự",
                Font = PTUITheme.FontSmall,
                ForeColor = PTUITheme.TextDarkMuted,
                BackColor = PTUITheme.CardBg,
                AutoSize = true,
                UseMnemonic = false
            };

            txtDescription = new TextBox
            {
                Multiline = true,
                MaxLength = PTIncidentService.MaxDescriptionLength,
                ScrollBars = ScrollBars.Vertical,
                Font = PTUITheme.FontRegular,
                BackColor = PTUITheme.InputBg,
                ForeColor = PTUITheme.TextWhite,
                BorderStyle = BorderStyle.FixedSingle
            };
            txtDescription.TextChanged += (s, e) =>
            {
                UpdateCharCounter();
                PositionDescHeader();
            };

            pnlDescWrap.Controls.Add(lblDescHeader);
            pnlDescWrap.Controls.Add(lblCharCount);
            pnlDescWrap.Controls.Add(txtDescription);

            pnlFormScroll.Controls.Add(pnlEquipmentFields);
            pnlFormScroll.Controls.Add(pnlServiceFields);
            pnlFormScroll.Controls.Add(pnlDescWrap);

            // Fixed Bottom Submit Button
            btnSubmit = new Button
            {
                Text = "GỬI BÁO HỎNG THIẾT BỊ",
                Font = PTUITheme.FontBold,
                BackColor = PTUITheme.PrimaryLime,
                ForeColor = Color.Black,
                FlatStyle = FlatStyle.Flat,
                Cursor = Cursors.Hand,
                UseMnemonic = false,
                UseCompatibleTextRendering = false
            };
            btnSubmit.FlatAppearance.BorderSize = 0;
            btnSubmit.Click += BtnSubmit_Click;

            card.Controls.Add(lblFormTitle);
            card.Controls.Add(btnTabEquipment);
            card.Controls.Add(btnTabService);
            card.Controls.Add(pnlFormScroll);
            card.Controls.Add(btnSubmit);

            return card;
        }

        private Panel BuildEquipmentFieldsPanel()
        {
            var pnl = new Panel
            {
                BackColor = PTUITheme.CardBg
            };

            lblEquipBranch = new Label
            {
                Text = "Chi nhánh:",
                Font = PTUITheme.FontSmallBold,
                ForeColor = PTUITheme.TextMuted,
                BackColor = PTUITheme.CardBg,
                AutoSize = false,
                TextAlign = ContentAlignment.BottomLeft,
                UseMnemonic = false
            };

            lblEquipRoom = new Label
            {
                Text = "Phòng tập:",
                Font = PTUITheme.FontSmallBold,
                ForeColor = PTUITheme.TextMuted,
                BackColor = PTUITheme.CardBg,
                AutoSize = false,
                TextAlign = ContentAlignment.BottomLeft,
                UseMnemonic = false
            };

            cboEquipBranch = new ComboBox();
            StyleIncidentComboBox(cboEquipBranch);
            cboEquipBranch.SelectedIndexChanged += (s, e) =>
            {
                if (!_suppressDropdownEvents)
                    RefreshRoomDropdownForEquipment(preserveSelection: false);
            };

            cboEquipRoom = new ComboBox();
            StyleIncidentComboBox(cboEquipRoom);
            cboEquipRoom.SelectedIndexChanged += (s, e) =>
            {
                if (!_suppressDropdownEvents)
                    RefreshEquipmentDropdown(preserveSelection: false);
            };

            lblEquipment = new Label
            {
                Text = "Chọn thiết bị gặp sự cố:",
                Font = PTUITheme.FontSmallBold,
                ForeColor = PTUITheme.TextMuted,
                BackColor = PTUITheme.CardBg,
                AutoSize = false,
                TextAlign = ContentAlignment.BottomLeft,
                UseMnemonic = false
            };

            cboEquipment = new ComboBox();
            StyleIncidentComboBox(cboEquipment);

            lblIssueTags = new Label
            {
                Text = "Tag lỗi máy (chọn nhanh):",
                Font = PTUITheme.FontSmallBold,
                ForeColor = PTUITheme.TextMuted,
                BackColor = PTUITheme.CardBg,
                AutoSize = false,
                TextAlign = ContentAlignment.BottomLeft,
                UseMnemonic = false
            };

            pnlIssueTags = new Panel
            {
                AutoSize = false,
                Padding = Padding.Empty,
                Margin = Padding.Empty,
                BackColor = PTUITheme.CardBg
            };
            EnableDoubleBuffer(pnlIssueTags);

            _issueTagButtons.Clear();
            foreach (var tag in PTIncidentService.EquipmentTags)
            {
                var btnTag = new Button
                {
                    Text = tag,
                    Font = PTUITheme.FontSmallBold,
                    AutoSize = false,
                    Padding = Padding.Empty,
                    Margin = Padding.Empty,
                    AutoEllipsis = false,
                    FlatStyle = FlatStyle.Flat,
                    Cursor = Cursors.Hand,
                    UseMnemonic = false,
                    UseCompatibleTextRendering = false
                };
                StyleIssueTagButton(btnTag, isActive: false);
                string capturedTag = tag;
                btnTag.Click += (s, e) => ToggleIssueTag(capturedTag);
                _issueTagButtons.Add(btnTag);
                pnlIssueTags.Controls.Add(btnTag);
            }

            pnl.Controls.Add(lblEquipBranch);
            pnl.Controls.Add(lblEquipRoom);
            pnl.Controls.Add(cboEquipBranch);
            pnl.Controls.Add(cboEquipRoom);
            pnl.Controls.Add(lblEquipment);
            pnl.Controls.Add(cboEquipment);
            pnl.Controls.Add(lblIssueTags);
            pnl.Controls.Add(pnlIssueTags);

            return pnl;
        }

        private Panel BuildServiceFieldsPanel()
        {
            var pnl = new Panel
            {
                BackColor = PTUITheme.CardBg
            };

            lblServiceBranch = new Label
            {
                Text = "Chi nhánh phản ánh:",
                Font = PTUITheme.FontSmallBold,
                ForeColor = PTUITheme.TextMuted,
                BackColor = PTUITheme.CardBg,
                AutoSize = false,
                TextAlign = ContentAlignment.BottomLeft,
                UseMnemonic = false
            };

            cboServiceBranch = new ComboBox();
            StyleIncidentComboBox(cboServiceBranch);

            lblServiceTopic = new Label
            {
                Text = "Chủ đề dịch vụ:",
                Font = PTUITheme.FontSmallBold,
                ForeColor = PTUITheme.TextMuted,
                BackColor = PTUITheme.CardBg,
                AutoSize = false,
                TextAlign = ContentAlignment.BottomLeft,
                UseMnemonic = false
            };

            cboServiceTopic = new ComboBox();
            StyleIncidentComboBox(cboServiceTopic);
            foreach (var topic in PTIncidentService.ServiceTopics)
            {
                cboServiceTopic.Items.Add(topic);
            }
            if (cboServiceTopic.Items.Count > 0)
                cboServiceTopic.SelectedIndex = 0;

            lblRateHead = new Label
            {
                Text = "Đánh giá chất lượng (tùy chọn, 1–5 sao):",
                Font = PTUITheme.FontSmallBold,
                ForeColor = PTUITheme.TextMuted,
                BackColor = PTUITheme.CardBg,
                AutoSize = false,
                TextAlign = ContentAlignment.BottomLeft,
                UseMnemonic = false
            };

            pnlStars = new FlowLayoutPanel
            {
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = true,
                AutoSize = false,
                Padding = new Padding(0),
                Margin = new Padding(0),
                BackColor = PTUITheme.CardBg
            };

            for (int i = 0; i < 5; i++)
            {
                int starValue = i + 1;
                var btnStar = new StarRatingButton
                {
                    Text = string.Empty,
                    Size = new Size(34, 34),
                    Margin = new Padding(0, 0, 6, 4),
                    Cursor = Cursors.Hand
                };
                btnStar.Click += (s, e) => SetRating(starValue);
                _starButtons[i] = btnStar;
                pnlStars.Controls.Add(btnStar);
            }

            btnClearRating = new Button
            {
                Text = "Bỏ chấm",
                Font = PTUITheme.FontSmallBold,
                AutoSize = false,
                Size = new Size(76, 32),
                Margin = new Padding(4, 1, 0, 4),
                BackColor = PTUITheme.InputBg,
                ForeColor = PTUITheme.TextMuted,
                FlatStyle = FlatStyle.Flat,
                Cursor = Cursors.Hand,
                Visible = false,
                UseMnemonic = false,
                UseCompatibleTextRendering = false
            };
            btnClearRating.FlatAppearance.BorderSize = 1;
            btnClearRating.FlatAppearance.BorderColor = PTUITheme.CardBorder;
            btnClearRating.Click += (s, e) => SetRating(null);
            pnlStars.Controls.Add(btnClearRating);

            lblRatingText = new Label
            {
                Text = "Chưa chọn số sao (không bắt buộc)",
                Font = PTUITheme.FontSmall,
                ForeColor = PTUITheme.TextDarkMuted,
                BackColor = PTUITheme.CardBg,
                AutoSize = false,
                UseMnemonic = false
            };

            pnl.Controls.Add(lblServiceBranch);
            pnl.Controls.Add(cboServiceBranch);
            pnl.Controls.Add(lblServiceTopic);
            pnl.Controls.Add(cboServiceTopic);
            pnl.Controls.Add(lblRateHead);
            pnl.Controls.Add(pnlStars);
            pnl.Controls.Add(lblRatingText);

            return pnl;
        }

        private Panel CreateHistoryCard()
        {
            Panel card = CreateDarkCard();

            lblHistoryTitle = new Label
            {
                Text = "LỊCH SỬ BÁO HỎNG & PHẢN ÁNH",
                Font = PTUITheme.FontSection,
                ForeColor = PTUITheme.TextWhite,
                BackColor = PTUITheme.CardBg,
                AutoSize = false,
                TextAlign = ContentAlignment.MiddleLeft,
                UseMnemonic = false
            };

            pnlHistoryFilters = new FlowLayoutPanel
            {
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = false,
                AutoSize = false,
                Padding = new Padding(0),
                Margin = new Padding(0),
                BackColor = PTUITheme.CardBg
            };

            var filters = new (string Key, string Label)[]
            {
                ("All", "Tất cả"),
                (PTIncidentService.CategoryEquipment, "Thiết bị"),
                (PTIncidentService.CategoryService, "Dịch vụ")
            };

            foreach (var f in filters)
            {
                var btnF = new Button
                {
                    Text = f.Label,
                    Tag = f.Key,
                    Font = PTUITheme.FontSmallBold,
                    AutoSize = false,
                    Margin = new Padding(0, 0, 6, 0),
                    FlatStyle = FlatStyle.Flat,
                    Cursor = Cursors.Hand,
                    UseMnemonic = false,
                    UseCompatibleTextRendering = false
                };
                Size sz = TextRenderer.MeasureText(f.Label, btnF.Font, Size.Empty, TextFormatFlags.NoPrefix);
                btnF.Size = new Size(Math.Max(66, sz.Width + 22), 28);
                StyleFilterButton(btnF, f.Key == _historyFilter);
                string capturedKey = f.Key;
                btnF.Click += (s, e) =>
                {
                    _historyFilter = capturedKey;
                    foreach (Control c in pnlHistoryFilters.Controls)
                    {
                        if (c is Button b)
                        {
                            StyleFilterButton(b, b.Tag?.ToString() == _historyFilter);
                        }
                    }
                    ApplyHistoryFilterAndBind();
                };
                pnlHistoryFilters.Controls.Add(btnF);
            }

            // Dark DataGridView (ScrollBars.Both: không hiện cuộn ngang khi đủ rộng, bật cuộn ngang nếu cửa sổ hẹp hơn tổng sàn cột)
            dgvHistory = new DataGridView
            {
                ReadOnly = true,
                AllowUserToAddRows = false,
                AllowUserToDeleteRows = false,
                AllowUserToResizeRows = false,
                AllowUserToOrderColumns = false,
                MultiSelect = false,
                RowHeadersVisible = false,
                SelectionMode = DataGridViewSelectionMode.FullRowSelect,
                AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
                ScrollBars = ScrollBars.Both,
                ShowCellToolTips = true,
                BorderStyle = BorderStyle.None,
                CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal,
                ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.None,
                EnableHeadersVisualStyles = false,
                BackgroundColor = GridBg,
                GridColor = PTUITheme.CardBorder,
                ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing,
                ColumnHeadersHeight = Math.Max(38, TextRenderer.MeasureText("Trạng thái", PTUITheme.FontSmallBold).Height + 18)
            };
            EnableDoubleBuffer(dgvHistory);
            dgvHistory.RowTemplate.Height = 38;

            dgvHistory.ColumnHeadersDefaultCellStyle = new DataGridViewCellStyle
            {
                Alignment = DataGridViewContentAlignment.MiddleLeft,
                BackColor = GridHeaderBg,
                ForeColor = PTUITheme.PrimaryLime,
                SelectionBackColor = GridHeaderBg,
                SelectionForeColor = PTUITheme.PrimaryLime,
                Font = PTUITheme.FontSmallBold,
                Padding = new Padding(8, 0, 4, 0),
                WrapMode = DataGridViewTriState.False
            };

            dgvHistory.DefaultCellStyle = new DataGridViewCellStyle
            {
                Alignment = DataGridViewContentAlignment.MiddleLeft,
                BackColor = GridBg,
                ForeColor = PTUITheme.TextWhite,
                SelectionBackColor = GridSelectBg,
                SelectionForeColor = PTUITheme.TextWhite,
                Font = PTUITheme.FontSmall,
                Padding = new Padding(8, 0, 4, 0),
                WrapMode = DataGridViewTriState.False
            };

            dgvHistory.AlternatingRowsDefaultCellStyle = new DataGridViewCellStyle
            {
                BackColor = GridAltBg,
                ForeColor = PTUITheme.TextWhite,
                SelectionBackColor = GridSelectBg,
                SelectionForeColor = PTUITheme.TextWhite
            };

            // Fixed columns (chịu DPI 125%-150%) + Fill for Target
            dgvHistory.Columns.Add(CreateFixedColumn("Code", "Mã", 94));
            dgvHistory.Columns.Add(CreateFixedColumn("Date", "Ngày gửi", 142));
            dgvHistory.Columns.Add(CreateFixedColumn("Category", "Loại", 84));
            dgvHistory.Columns.Add(CreateFillColumn("Target", "Đối tượng / Chủ đề", 150));
            dgvHistory.Columns.Add(CreateFixedColumn("Status", "Trạng thái", 138));

            dgvHistory.CellFormatting += (s, e) =>
            {
                if (e.RowIndex < 0 || e.Value == null) return;
                string col = dgvHistory.Columns[e.ColumnIndex].Name;
                string val = e.Value.ToString() ?? string.Empty;

                if (col == "Status")
                {
                    e.CellStyle!.Font = PTUITheme.FontSmallBold;
                    if (val == "Đã tiếp nhận")
                        e.CellStyle.ForeColor = PTUITheme.Green;
                    else if (val == "Mới gửi")
                        e.CellStyle.ForeColor = Amber;
                    else
                        e.CellStyle.ForeColor = PTUITheme.TextDarkMuted;
                    e.CellStyle.SelectionForeColor = e.CellStyle.ForeColor;
                }
                else if (col == "Category")
                {
                    e.CellStyle!.Font = PTUITheme.FontSmallBold;
                    if (val == "Thiết bị")
                        e.CellStyle.ForeColor = PTUITheme.PrimaryLime;
                    else if (val == "Dịch vụ")
                        e.CellStyle.ForeColor = PTUITheme.Cyan;
                    else
                        e.CellStyle.ForeColor = PTUITheme.TextDarkMuted;
                    e.CellStyle.SelectionForeColor = e.CellStyle.ForeColor;
                }
                else if (col == "Code")
                {
                    e.CellStyle!.Font = PTUITheme.FontSmallBold;
                    e.CellStyle.ForeColor = PTUITheme.TextMuted;
                    e.CellStyle.SelectionForeColor = PTUITheme.TextWhite;
                }
            };

            dgvHistory.SelectionChanged += (s, e) =>
            {
                if (dgvHistory.SelectedRows.Count > 0)
                {
                    int idx = dgvHistory.SelectedRows[0].Index;
                    if (idx >= 0 && idx < _filteredIncidents.Count)
                    {
                        ShowIncidentDetail(_filteredIncidents[idx]);
                    }
                }
            };

            // Bottom Detail Preview Panel (~105px fixed, AutoScroll for long replies)
            pnlDetail = new PTUITheme.DoubleBufferedPanel
            {
                BackColor = DetailPanelBg,
                Padding = new Padding(1)
            };
            pnlDetail.Paint += (s, e) =>
            {
                using var pen = new Pen(PTUITheme.CardBorder, 1f);
                e.Graphics.DrawRectangle(pen, 0, 0, Math.Max(1, pnlDetail.Width - 1), Math.Max(1, pnlDetail.Height - 1));
            };

            pnlDetailScroll = new Panel
            {
                Dock = DockStyle.Fill,
                AutoScroll = true,
                BackColor = DetailPanelBg
            };
            EnableDoubleBuffer(pnlDetailScroll);

            lblDetailContent = new Label
            {
                Text = "Chọn một dòng trong bảng trên để xem nội dung chi tiết và phản hồi từ Ban quản lý.",
                Font = PTUITheme.FontSmall,
                ForeColor = PTUITheme.TextWhite,
                BackColor = DetailPanelBg,
                AutoSize = false,
                UseMnemonic = false
            };

            lblDetailReply = new Label
            {
                Text = "Phản hồi: --",
                Font = PTUITheme.FontSmallBold,
                ForeColor = PTUITheme.Green,
                BackColor = DetailPanelBg,
                AutoSize = false,
                UseMnemonic = false
            };

            pnlDetailScroll.Controls.Add(lblDetailContent);
            pnlDetailScroll.Controls.Add(lblDetailReply);
            pnlDetail.Controls.Add(pnlDetailScroll);

            card.Controls.Add(lblHistoryTitle);
            card.Controls.Add(pnlHistoryFilters);
            card.Controls.Add(dgvHistory);
            card.Controls.Add(pnlDetail);

            return card;
        }

        private void RelayoutResponsive()
        {
            if (_isRelayouting || IsDisposed || cardForm == null || cardHistory == null)
                return;

            int availW = this.ClientSize.Width;
            int availH = this.ClientSize.Height;
            if (availW < 200 || availH < 200)
                return;

            _isRelayouting = true;
            this.SuspendLayout();
            cardForm.SuspendLayout();
            cardHistory.SuspendLayout();
            pnlFormScroll.SuspendLayout();

            try
            {
                bool compact = availW < 960;
                int outerPad = compact ? 12 : 20;
                int colGap = compact ? 12 : 16;
                int cardPad = compact ? 12 : 16;

                int contentW = Math.Max(400, availW - outerPad * 2 - colGap);
                int cardH = Math.Max(420, availH - outerPad * 2);

                int leftW;
                int rightW;
                if (contentW >= 850)
                {
                    leftW = (int)Math.Round(contentW * 0.42);
                    rightW = contentW - leftW;
                    if (leftW < 390)
                    {
                        leftW = 390;
                        rightW = contentW - leftW;
                    }
                    if (rightW < 460)
                    {
                        rightW = 460;
                        leftW = Math.Max(390, contentW - rightW);
                    }
                }
                else
                {
                    // Ở cửa sổ sát MinimumSize 1100x680 (~834px vùng nội dung): ưu tiên card phải đủ chỗ 4 cột cố định + cột Fill
                    rightW = Math.Min(460, Math.Max(420, (int)Math.Round(contentW * 0.58)));
                    leftW = Math.Max(320, contentW - rightW);
                    rightW = Math.Max(420, contentW - leftW);
                }

                cardForm.Bounds = new Rectangle(outerPad, outerPad, leftW, cardH);
                cardHistory.Bounds = new Rectangle(outerPad + leftW + colGap, outerPad, rightW, cardH);

                LayoutLeftFormCard(cardPad);
                LayoutRightHistoryCard(cardPad);
            }
            finally
            {
                pnlFormScroll.ResumeLayout(true);
                cardHistory.ResumeLayout(true);
                cardForm.ResumeLayout(true);
                this.ResumeLayout(true);
                cardForm.Invalidate();
                cardHistory.Invalidate();
                _isRelayouting = false;
            }
        }

        private void LayoutLeftFormCard(int cardPad)
        {
            int innerW = Math.Max(260, cardForm.ClientSize.Width - cardPad * 2);
            int innerH = Math.Max(300, cardForm.ClientSize.Height - cardPad * 2);

            // Title
            lblFormTitle.Bounds = new Rectangle(cardPad, cardPad, innerW, 26);

            // 2-mode toggle buttons
            int toggleY = lblFormTitle.Bottom + 10;
            int toggleH = 36;
            int toggleGap = 8;
            int halfToggleW = (innerW - toggleGap) / 2;
            btnTabEquipment.Bounds = new Rectangle(cardPad, toggleY, halfToggleW, toggleH);
            btnTabService.Bounds = new Rectangle(cardPad + halfToggleW + toggleGap, toggleY, innerW - halfToggleW - toggleGap, toggleH);

            // Submit button fixed at bottom of card
            int submitH = 42;
            int submitY = cardPad + innerH - submitH;
            btnSubmit.Bounds = new Rectangle(cardPad, submitY, innerW, submitH);

            // Scrollable form body in the middle
            int scrollTop = toggleY + toggleH + 10;
            int scrollH = Math.Max(140, submitY - 10 - scrollTop);
            int savedScrollY = -pnlFormScroll.AutoScrollPosition.Y;

            pnlFormScroll.AutoScrollPosition = Point.Empty;
            pnlFormScroll.AutoScrollMinSize = Size.Empty;
            pnlFormScroll.HorizontalScroll.Maximum = 0;
            pnlFormScroll.HorizontalScroll.Enabled = false;
            pnlFormScroll.HorizontalScroll.Visible = false;
            pnlFormScroll.Bounds = new Rectangle(cardPad, scrollTop, innerW, scrollH);

            // Pass 1: assume no vertical scrollbar
            int bodyW = Math.Max(220, innerW - 2);
            int totalBodyH = LayoutFormScrollContent(bodyW, scrollH);

            // Pass 2: if vertical scrollbar is required, reserve its width so no horizontal scrollbar appears
            if (totalBodyH > scrollH)
            {
                int adjustedBodyW = Math.Max(220, innerW - SystemInformation.VerticalScrollBarWidth - 6);
                if (adjustedBodyW != bodyW)
                {
                    totalBodyH = LayoutFormScrollContent(adjustedBodyW, scrollH);
                }
            }

            pnlFormScroll.AutoScrollMinSize = new Size(0, totalBodyH);
            int maxScrollY = Math.Max(0, totalBodyH - scrollH);
            pnlFormScroll.AutoScrollPosition = new Point(0, Math.Clamp(savedScrollY, 0, maxScrollY));
        }

        private void LayoutTagButtons(int availableWidth)
        {
            if (pnlIssueTags == null || _issueTagButtons.Count == 0)
                return;

            const TextFormatFlags flags = TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix;
            int maxW = Math.Max(140, availableWidth);
            int gapX = 8;
            int gapY = 8;
            int btnHeight = Math.Max(30, TextRenderer.MeasureText("Khác", PTUITheme.FontSmallBold, Size.Empty, flags).Height + 12);

            int curX = 0;
            int curY = 0;

            foreach (var btn in _issueTagButtons)
            {
                int measuredW = TextRenderer.MeasureText(btn.Text, btn.Font, Size.Empty, flags).Width + 24;
                int btnW = Math.Min(maxW, Math.Max(68, measuredW));

                if (curX > 0 && curX + btnW > maxW)
                {
                    curX = 0;
                    curY += btnHeight + gapY;
                }

                btn.Bounds = new Rectangle(curX, curY, btnW, btnHeight);
                curX += btnW + gapX;
            }

            pnlIssueTags.Size = new Size(maxW, curY + btnHeight);
        }

        private int LayoutFormScrollContent(int bodyW, int scrollViewportH)
        {
            int descTopY;

            if (_isEquipmentMode)
            {
                pnlEquipmentFields.Visible = true;
                pnlServiceFields.Visible = false;

                int halfGap = 10;
                int halfW = (bodyW - halfGap) / 2;
                int rightHalfW = bodyW - halfW - halfGap;

                // Row 1: Branch & Room side-by-side
                lblEquipBranch.Bounds = new Rectangle(0, 0, halfW, 20);
                lblEquipRoom.Bounds = new Rectangle(halfW + halfGap, 0, rightHalfW, 20);
                cboEquipBranch.Bounds = new Rectangle(0, 22, halfW, 34);
                cboEquipRoom.Bounds = new Rectangle(halfW + halfGap, 22, rightHalfW, 34);

                // Row 2: Equipment
                int eqLabelY = cboEquipBranch.Bottom + 10;
                lblEquipment.Bounds = new Rectangle(0, eqLabelY, bodyW, 20);
                cboEquipment.Bounds = new Rectangle(0, lblEquipment.Bottom + 4, bodyW, 34);

                // Row 3: Quick Issue Tags (manual wrapped coordinates — zero clipping on Maximize <-> Restore)
                int tagsLabelY = cboEquipment.Bottom + 12;
                lblIssueTags.Bounds = new Rectangle(0, tagsLabelY, bodyW, 20);

                int tagsTopY = lblIssueTags.Bottom + 6;
                pnlIssueTags.Location = new Point(0, tagsTopY);
                LayoutTagButtons(bodyW);

                pnlEquipmentFields.Bounds = new Rectangle(0, 0, bodyW, pnlIssueTags.Bottom);
                descTopY = pnlEquipmentFields.Bottom + 12;
            }
            else
            {
                pnlEquipmentFields.Visible = false;
                pnlServiceFields.Visible = true;

                // Row 1: Service Branch
                lblServiceBranch.Bounds = new Rectangle(0, 0, bodyW, 20);
                cboServiceBranch.Bounds = new Rectangle(0, 22, bodyW, 34);

                // Row 2: Service Topic
                int topicLabelY = cboServiceBranch.Bottom + 10;
                lblServiceTopic.Bounds = new Rectangle(0, topicLabelY, bodyW, 20);
                cboServiceTopic.Bounds = new Rectangle(0, lblServiceTopic.Bottom + 4, bodyW, 34);

                // Row 3: 5 Stars + Clear Rating + Wrapping Rating Description
                int rateLabelY = cboServiceTopic.Bottom + 12;
                lblRateHead.Bounds = new Rectangle(0, rateLabelY, bodyW, 20);

                int starsTopY = lblRateHead.Bottom + 6;
                int starsH = CalculateFlowWrapHeight(pnlStars, bodyW);
                pnlStars.Bounds = new Rectangle(0, starsTopY, bodyW, starsH);
                pnlStars.PerformLayout();

                int actualStarsBottom = 0;
                foreach (Control c in pnlStars.Controls)
                {
                    if (c.Visible)
                        actualStarsBottom = Math.Max(actualStarsBottom, c.Bottom + c.Margin.Bottom);
                }
                if (actualStarsBottom > pnlStars.Height)
                {
                    pnlStars.Height = actualStarsBottom + 2;
                }

                int ratingTextTopY = pnlStars.Bottom + 4;
                Size ratingTextSize = TextRenderer.MeasureText(
                    lblRatingText.Text,
                    lblRatingText.Font,
                    new Size(Math.Max(100, bodyW), int.MaxValue),
                    TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix);
                int ratingTextH = Math.Max(20, ratingTextSize.Height + 4);
                lblRatingText.Bounds = new Rectangle(0, ratingTextTopY, bodyW, ratingTextH);

                pnlServiceFields.Bounds = new Rectangle(0, 0, bodyW, lblRatingText.Bottom + 4);
                descTopY = pnlServiceFields.Bottom + 8;
            }

            // Shared Description section stretches to fill remaining height (min 84px)
            int headerH = 22;
            int remainingH = scrollViewportH - descTopY - 4;
            int textBoxH = Math.Max(84, remainingH - headerH - 4);

            pnlDescWrap.Bounds = new Rectangle(0, descTopY, bodyW, headerH + 4 + textBoxH);
            PositionDescHeader();
            txtDescription.Bounds = new Rectangle(0, headerH + 4, bodyW, textBoxH);

            return pnlDescWrap.Bottom + 4;
        }

        private void PositionDescHeader()
        {
            if (pnlDescWrap == null || lblDescHeader == null || lblCharCount == null)
                return;

            int bodyW = pnlDescWrap.Width;
            lblDescHeader.Location = new Point(0, 2);
            Size charSz = lblCharCount.PreferredSize;
            lblCharCount.Location = new Point(Math.Max(lblDescHeader.Right + 6, bodyW - charSz.Width), 2);
        }

        private static int CalculateFlowWrapHeight(FlowLayoutPanel panel, int availableWidth)
        {
            int x = 0;
            int y = 0;
            int rowHeight = 0;
            int maxW = Math.Max(120, availableWidth);

            foreach (Control c in panel.Controls)
            {
                if (!c.Visible) continue;
                int itemW = c.Width + c.Margin.Horizontal;
                int itemH = c.Height + c.Margin.Vertical;

                if (x > 0 && x + itemW > maxW)
                {
                    x = 0;
                    y += rowHeight;
                    rowHeight = 0;
                }

                x += itemW;
                if (itemH > rowHeight)
                    rowHeight = itemH;
            }

            return Math.Max(32, y + rowHeight + 2);
        }

        private void LayoutRightHistoryCard(int cardPad)
        {
            int innerW = Math.Max(340, cardHistory.ClientSize.Width - cardPad * 2);
            int innerH = Math.Max(300, cardHistory.ClientSize.Height - cardPad * 2);

            int filtersW = 0;
            foreach (Control c in pnlHistoryFilters.Controls)
            {
                filtersW += c.Width + c.Margin.Horizontal;
            }
            int titlePrefW = TextRenderer.MeasureText(lblHistoryTitle.Text, lblHistoryTitle.Font, Size.Empty, TextFormatFlags.NoPrefix).Width + 4;

            bool stackHeader = cardHistory.Width < 560 || (titlePrefW + 16 + filtersW > innerW);
            int gridTop;

            if (stackHeader)
            {
                lblHistoryTitle.Bounds = new Rectangle(cardPad, cardPad, innerW, 26);
                pnlHistoryFilters.Bounds = new Rectangle(cardPad, lblHistoryTitle.Bottom + 8, innerW, 30);
                gridTop = pnlHistoryFilters.Bottom + 10;
            }
            else
            {
                lblHistoryTitle.Bounds = new Rectangle(cardPad, cardPad, Math.Max(120, innerW - filtersW - 12), 30);
                pnlHistoryFilters.Bounds = new Rectangle(cardPad + innerW - filtersW, cardPad + 1, filtersW, 30);
                gridTop = cardPad + 32 + 10;
            }

            // Fixed bottom detail panel (~105px, AutoScroll)
            int detailH = 105;
            int detailY = cardPad + innerH - detailH;
            pnlDetail.Bounds = new Rectangle(cardPad, detailY, innerW, detailH);

            // DataGridView fills middle region + DPI-aware safe column widths
            int gridH = Math.Max(140, detailY - 10 - gridTop);
            dgvHistory.Bounds = new Rectangle(cardPad, gridTop, innerW, gridH);
            AdaptHistoryGridColumns();

            LayoutDetailLabels();
        }

        private static int MeasureHistoryColumnWidth(
            string headerText,
            string sampleCellText,
            Font headerFont,
            Font cellFont,
            Padding headerPad,
            Padding cellPad,
            int minFloor)
        {
            const TextFormatFlags flags = TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix;
            int headerW = TextRenderer.MeasureText(headerText, headerFont, Size.Empty, flags).Width + headerPad.Horizontal + 18;
            int cellW = TextRenderer.MeasureText(sampleCellText, cellFont, Size.Empty, flags).Width + cellPad.Horizontal + 18;
            return Math.Max(minFloor, Math.Max(headerW, cellW));
        }

        private void AdaptHistoryGridColumns()
        {
            if (dgvHistory == null || dgvHistory.Columns.Count < 5)
                return;

            Font headerFont = dgvHistory.ColumnHeadersDefaultCellStyle.Font ?? PTUITheme.FontSmallBold;
            Font cellFont = dgvHistory.DefaultCellStyle.Font ?? PTUITheme.FontSmall;
            Padding headerPad = dgvHistory.ColumnHeadersDefaultCellStyle.Padding;
            Padding cellPad = dgvHistory.DefaultCellStyle.Padding;

            int codeW = MeasureHistoryColumnWidth("Mã", "#INC-999", headerFont, cellFont, headerPad, cellPad, 94);
            int dateW = MeasureHistoryColumnWidth("Ngày gửi", "28/12/26 23:59", headerFont, cellFont, headerPad, cellPad, 142);
            int catW = MeasureHistoryColumnWidth("Loại", "Thiết bị", headerFont, cellFont, headerPad, cellPad, 84);
            int statusW = MeasureHistoryColumnWidth("Trạng thái", "Đã tiếp nhận", headerFont, PTUITheme.FontSmallBold, headerPad, cellPad, 138);

            SetHistoryFixedColWidth("Code", codeW);
            SetHistoryFixedColWidth("Date", dateW);
            SetHistoryFixedColWidth("Category", catW);
            SetHistoryFixedColWidth("Status", statusW);

            var colTarget = dgvHistory.Columns["Target"];
            if (colTarget != null)
            {
                colTarget.AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;
                colTarget.MinimumWidth = 150;
            }
        }

        private void SetHistoryFixedColWidth(string colName, int width)
        {
            var col = dgvHistory.Columns[colName];
            if (col == null) return;
            col.SortMode = DataGridViewColumnSortMode.NotSortable;
            col.AutoSizeMode = DataGridViewAutoSizeColumnMode.None;
            col.MinimumWidth = width;
            col.Width = width;
        }

        private void LayoutDetailLabels()
        {
            if (pnlDetailScroll == null || lblDetailContent == null || lblDetailReply == null)
                return;

            int padX = 12;
            int padY = 8;
            int viewportW = Math.Max(200, pnlDetailScroll.ClientSize.Width);
            int textW = Math.Max(160, viewportW - padX * 2);

            Size contentSz = TextRenderer.MeasureText(
                lblDetailContent.Text,
                lblDetailContent.Font,
                new Size(textW, int.MaxValue),
                TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix);
            int contentH = Math.Max(20, contentSz.Height + 2);

            Size replySz = TextRenderer.MeasureText(
                lblDetailReply.Text,
                lblDetailReply.Font,
                new Size(textW, int.MaxValue),
                TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix);
            int replyH = Math.Max(20, replySz.Height + 2);

            int totalNeededH = padY + contentH + 6 + replyH + padY;
            if (totalNeededH > pnlDetailScroll.ClientSize.Height)
            {
                int scrollTextW = Math.Max(160, pnlDetail.ClientSize.Width - 2 - SystemInformation.VerticalScrollBarWidth - padX * 2 - 4);
                if (scrollTextW < textW)
                {
                    textW = scrollTextW;
                    contentH = Math.Max(20, TextRenderer.MeasureText(lblDetailContent.Text, lblDetailContent.Font, new Size(textW, int.MaxValue), TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix).Height + 2);
                    replyH = Math.Max(20, TextRenderer.MeasureText(lblDetailReply.Text, lblDetailReply.Font, new Size(textW, int.MaxValue), TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix).Height + 2);
                }
            }

            lblDetailContent.Bounds = new Rectangle(padX, padY, textW, contentH);
            lblDetailReply.Bounds = new Rectangle(padX, lblDetailContent.Bottom + 6, textW, replyH);
        }

        private static DataGridViewTextBoxColumn CreateFixedColumn(string name, string headerText, int width)
        {
            return new DataGridViewTextBoxColumn
            {
                Name = name,
                HeaderText = headerText,
                AutoSizeMode = DataGridViewAutoSizeColumnMode.None,
                Width = width,
                MinimumWidth = width,
                Resizable = DataGridViewTriState.False,
                SortMode = DataGridViewColumnSortMode.NotSortable
            };
        }

        private static DataGridViewTextBoxColumn CreateFillColumn(string name, string headerText, int minWidth)
        {
            return new DataGridViewTextBoxColumn
            {
                Name = name,
                HeaderText = headerText,
                AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill,
                MinimumWidth = minWidth,
                SortMode = DataGridViewColumnSortMode.NotSortable
            };
        }

        private static void StyleModeTabButton(Button btn, bool isActive)
        {
            if (isActive)
            {
                btn.BackColor = PTUITheme.LimeDark;
                btn.ForeColor = PTUITheme.PrimaryLime;
                btn.FlatAppearance.BorderSize = 1;
                btn.FlatAppearance.BorderColor = PTUITheme.PrimaryLime;
            }
            else
            {
                btn.BackColor = PTUITheme.InputBg;
                btn.ForeColor = PTUITheme.TextMuted;
                btn.FlatAppearance.BorderSize = 1;
                btn.FlatAppearance.BorderColor = PTUITheme.InputBorder;
            }
        }

        private static void StyleIssueTagButton(Button btn, bool isActive)
        {
            if (isActive)
            {
                btn.BackColor = PTUITheme.LimeDark;
                btn.ForeColor = PTUITheme.PrimaryLime;
                btn.FlatAppearance.BorderSize = 1;
                btn.FlatAppearance.BorderColor = PTUITheme.PrimaryLime;
            }
            else
            {
                btn.BackColor = PTUITheme.InputBg;
                btn.ForeColor = PTUITheme.TextMuted;
                btn.FlatAppearance.BorderSize = 1;
                btn.FlatAppearance.BorderColor = PTUITheme.CardBorder;
            }
        }

        private static void StyleFilterButton(Button btn, bool isActive)
        {
            if (isActive)
            {
                btn.BackColor = PTUITheme.PrimaryLime;
                btn.ForeColor = Color.Black;
                btn.FlatAppearance.BorderSize = 0;
            }
            else
            {
                btn.BackColor = PTUITheme.InputBg;
                btn.ForeColor = PTUITheme.TextMuted;
                btn.FlatAppearance.BorderSize = 1;
                btn.FlatAppearance.BorderColor = PTUITheme.CardBorder;
            }
        }

        private void SwitchFormMode(bool equipmentMode)
        {
            _isEquipmentMode = equipmentMode;

            pnlEquipmentFields.Visible = equipmentMode;
            pnlServiceFields.Visible = !equipmentMode;

            StyleModeTabButton(btnTabEquipment, equipmentMode);
            StyleModeTabButton(btnTabService, !equipmentMode);

            lblDescHeader.Text = equipmentMode ? "Mô tả tình trạng hỏng hóc:" : "Nội dung phản ánh / góp ý:";
            txtDescription.PlaceholderText = equipmentMode
                ? "Mô tả chi tiết vị trí lỗi, âm thanh lạ hoặc vấn đề an toàn của máy..."
                : "Chia sẻ chi tiết trải nghiệm hoặc góp ý để chi nhánh cải thiện chất lượng phục vụ...";

            btnSubmit.Text = equipmentMode ? "GỬI BÁO HỎNG THIẾT BỊ" : "GỬI PHẢN ÁNH DỊCH VỤ";
            btnSubmit.BackColor = equipmentMode ? PTUITheme.PrimaryLime : PTUITheme.Green;
            btnSubmit.ForeColor = Color.Black;

            UpdateCharCounter();
            RelayoutResponsive();
        }

        private void ToggleIssueTag(string tag)
        {
            _selectedIssueTag = (_selectedIssueTag == tag) ? null : tag;
            RefreshIssueTagButtons();
            UpdateCharCounter();
            PositionDescHeader();
        }

        private void ClearIssueTagSelection()
        {
            _selectedIssueTag = null;
            RefreshIssueTagButtons();
            UpdateCharCounter();
            PositionDescHeader();
        }

        private void RefreshIssueTagButtons()
        {
            foreach (Control c in pnlIssueTags.Controls)
            {
                if (c is Button b)
                {
                    StyleIssueTagButton(b, b.Text == _selectedIssueTag);
                }
            }
        }

        private void UpdateCharCounter()
        {
            int descLen = txtDescription?.Text.Length ?? 0;
            int prefixLen = _isEquipmentMode ? PTIncidentService.GetIssueTagPrefixLength(_selectedIssueTag) : 0;
            int totalLen = descLen + prefixLen;

            lblCharCount.Text = $"{totalLen} / {PTIncidentService.MaxDescriptionLength} ký tự";

            if (totalLen > PTIncidentService.MaxDescriptionLength)
                lblCharCount.ForeColor = PTUITheme.Red;
            else if (totalLen >= 450)
                lblCharCount.ForeColor = Amber;
            else
                lblCharCount.ForeColor = PTUITheme.TextDarkMuted;
        }

        private void SetRating(int? rating)
        {
            _selectedRating = rating;
            for (int i = 0; i < 5; i++)
            {
                _starButtons[i].IsFilled = rating.HasValue && (i + 1) <= rating.Value;
            }

            btnClearRating.Visible = rating.HasValue;
            lblRatingText.Text = rating switch
            {
                1 => "1/5 sao — Rất không hài lòng (Cần xử lý gấp)",
                2 => "2/5 sao — Không hài lòng",
                3 => "3/5 sao — Bình thường / Cần cải thiện",
                4 => "4/5 sao — Hài lòng",
                5 => "5/5 sao — Rất hài lòng",
                _ => "Chưa chọn số sao (không bắt buộc)"
            };
            lblRatingText.ForeColor = rating.HasValue
                ? (rating.Value <= 2 ? PTUITheme.Red : (rating.Value == 3 ? Amber : PTUITheme.Green))
                : PTUITheme.TextDarkMuted;

            RelayoutResponsive();
        }

        private void PopulateBranchAndEquipmentDropdowns(bool preserveSelection)
        {
            int? prevEquipBranchId = preserveSelection ? (cboEquipBranch.SelectedItem as ComboItem<int>)?.Value : null;
            int? prevServiceBranchId = preserveSelection ? (cboServiceBranch.SelectedItem as ComboItem<int>)?.Value : null;

            var branches = _incidentService.GetBranches();

            _suppressDropdownEvents = true;
            try
            {
                cboEquipBranch.Items.Clear();
                cboServiceBranch.Items.Clear();

                int equipTargetId = prevEquipBranchId ?? _ptBranchId;
                int serviceTargetId = prevServiceBranchId ?? _ptBranchId;
                int equipIdx = 0;
                int serviceIdx = 0;

                for (int i = 0; i < branches.Count; i++)
                {
                    var b = branches[i];
                    cboEquipBranch.Items.Add(new ComboItem<int> { Text = b.BranchName, Value = b.BranchID });
                    cboServiceBranch.Items.Add(new ComboItem<int> { Text = b.BranchName, Value = b.BranchID });

                    if (b.BranchID == equipTargetId) equipIdx = i;
                    if (b.BranchID == serviceTargetId) serviceIdx = i;
                }

                if (cboEquipBranch.Items.Count > 0)
                {
                    cboEquipBranch.SelectedIndex = equipIdx;
                    cboServiceBranch.SelectedIndex = serviceIdx;
                }
            }
            finally
            {
                _suppressDropdownEvents = false;
            }

            RefreshRoomDropdownForEquipment(preserveSelection);
        }

        private void RefreshRoomDropdownForEquipment(bool preserveSelection)
        {
            int? prevRoomId = preserveSelection ? (cboEquipRoom.SelectedItem as ComboItem<int?>)?.Value : null;
            var selBranch = cboEquipBranch.SelectedItem as ComboItem<int>;
            int? branchId = selBranch?.Value;

            _suppressDropdownEvents = true;
            try
            {
                cboEquipRoom.Items.Clear();
                cboEquipRoom.Items.Add(new ComboItem<int?> { Text = "Tất cả phòng tập", Value = null });

                int selectedIdx = 0;
                var rooms = _incidentService.GetRoomsByBranch(branchId);
                for (int i = 0; i < rooms.Count; i++)
                {
                    var r = rooms[i];
                    cboEquipRoom.Items.Add(new ComboItem<int?> { Text = r.RoomName, Value = r.RoomID });
                    if (prevRoomId.HasValue && r.RoomID == prevRoomId.Value)
                        selectedIdx = i + 1;
                }

                cboEquipRoom.SelectedIndex = selectedIdx;
            }
            finally
            {
                _suppressDropdownEvents = false;
            }

            RefreshEquipmentDropdown(preserveSelection);
        }

        private void RefreshEquipmentDropdown(bool preserveSelection)
        {
            int? prevEquipId = preserveSelection ? (cboEquipment.SelectedItem as ComboItem<int>)?.Value : null;
            var selBranch = cboEquipBranch.SelectedItem as ComboItem<int>;
            var selRoom = cboEquipRoom.SelectedItem as ComboItem<int?>;

            var equipments = _incidentService.GetEquipments(selBranch?.Value, selRoom?.Value);
            cboEquipment.Items.Clear();

            if (equipments.Count == 0)
            {
                cboEquipment.Items.Add("— Phòng chưa có thiết bị —");
                cboEquipment.SelectedIndex = 0;
                cboEquipment.Enabled = false;
                return;
            }

            cboEquipment.Enabled = true;

            int selectedIdx = 0;
            for (int i = 0; i < equipments.Count; i++)
            {
                var eq = equipments[i];
                cboEquipment.Items.Add(new ComboItem<int>
                {
                    Text = eq.DisplayName,
                    Value = eq.EquipmentID
                });
                if (prevEquipId.HasValue && eq.EquipmentID == prevEquipId.Value)
                    selectedIdx = i;
            }

            cboEquipment.SelectedIndex = selectedIdx;
        }

        private void BtnSubmit_Click(object? sender, EventArgs e)
        {
            string rawDesc = txtDescription.Text.Trim();
            if (string.IsNullOrWhiteSpace(rawDesc))
            {
                MessageBox.Show(this, "Vui lòng nhập nội dung mô tả trước khi gửi.", "Thiếu thông tin", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                txtDescription.Focus();
                return;
            }

            if (_isEquipmentMode)
            {
                var selBranch = cboEquipBranch.SelectedItem as ComboItem<int>;
                var selEq = cboEquipment.SelectedItem as ComboItem<int>;
                if (selEq == null)
                {
                    MessageBox.Show(this, "Không có thiết bị nào được chọn.", "Thông báo", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }

                string finalDesc = PTIncidentService.BuildEquipmentDescription(_selectedIssueTag, rawDesc);
                if (finalDesc.Length > PTIncidentService.MaxDescriptionLength)
                {
                    MessageBox.Show(
                        this,
                        $"Nội dung mô tả (bao gồm tag lỗi) đang dài {finalDesc.Length}/{PTIncidentService.MaxDescriptionLength} ký tự.\nVui lòng rút gọn tối đa {PTIncidentService.MaxDescriptionLength} ký tự trước khi gửi.",
                        "Vượt giới hạn ký tự",
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Warning);
                    txtDescription.Focus();
                    return;
                }

                var result = _incidentService.SubmitEquipmentIncident(
                    _accountId,
                    selBranch?.Value ?? _ptBranchId,
                    selEq.Value,
                    _selectedIssueTag,
                    rawDesc);

                if (result.Success)
                {
                    txtDescription.Clear();
                    ClearIssueTagSelection();
                    LoadIncidentHistory();
                    MessageBox.Show(this, result.Message, "Gửi thành công", MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
                else
                {
                    MessageBox.Show(this, result.Message, "Không thể gửi", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            }
            else
            {
                var selBranch = cboServiceBranch.SelectedItem as ComboItem<int>;
                string topic = cboServiceTopic.SelectedItem?.ToString() ?? "Góp ý khác";

                if (rawDesc.Length > PTIncidentService.MaxDescriptionLength)
                {
                    MessageBox.Show(
                        this,
                        $"Nội dung phản ánh đang dài {rawDesc.Length}/{PTIncidentService.MaxDescriptionLength} ký tự.\nVui lòng rút gọn tối đa {PTIncidentService.MaxDescriptionLength} ký tự trước khi gửi.",
                        "Vượt giới hạn ký tự",
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Warning);
                    txtDescription.Focus();
                    return;
                }

                var result = _incidentService.SubmitServiceFeedback(
                    _accountId,
                    selBranch?.Value ?? _ptBranchId,
                    topic,
                    _selectedRating,
                    rawDesc);

                if (result.Success)
                {
                    txtDescription.Clear();
                    SetRating(null);
                    UpdateCharCounter();
                    LoadIncidentHistory();
                    MessageBox.Show(this, result.Message, "Gửi thành công", MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
                else
                {
                    MessageBox.Show(this, result.Message, "Không thể gửi", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            }
        }

        private void LoadIncidentHistory()
        {
            _allIncidents = _incidentService.GetMyIncidents(_accountId, "All");
            ApplyHistoryFilterAndBind();
        }

        private void ApplyHistoryFilterAndBind()
        {
            _filteredIncidents = _historyFilter == "All"
                ? _allIncidents.ToList()
                : _allIncidents.Where(i => string.Equals(i.Category, _historyFilter, StringComparison.OrdinalIgnoreCase)).ToList();

            dgvHistory.Rows.Clear();

            if (_filteredIncidents.Count == 0)
            {
                dgvHistory.Rows.Add("#--", "--", "--", "Chưa có phiếu báo hỏng hoặc phản ánh nào", "--");
                lblDetailContent.Text = "Chưa có dữ liệu phản ánh để hiển thị chi tiết.";
                lblDetailReply.ForeColor = PTUITheme.TextDarkMuted;
                lblDetailReply.Text = "Phản hồi: --";
                _detailToolTip.SetToolTip(lblDetailContent, string.Empty);
                _detailToolTip.SetToolTip(lblDetailReply, string.Empty);
                LayoutDetailLabels();
                return;
            }

            foreach (var item in _filteredIncidents)
            {
                int rowIdx = dgvHistory.Rows.Add(
                    item.IncidentCode,
                    item.ReportDate.ToString("dd/MM/yy HH:mm"),
                    item.CategoryLabel,
                    item.TargetLabel,
                    item.StatusLabel);

                var row = dgvHistory.Rows[rowIdx];
                row.Cells["Date"].ToolTipText = item.ReportDate.ToString("dd/MM/yyyy HH:mm");
                row.Cells["Target"].ToolTipText = item.TargetLabel;
            }

            dgvHistory.ClearSelection();
            dgvHistory.Rows[0].Selected = true;
            ShowIncidentDetail(_filteredIncidents[0]);
        }

        private void ShowIncidentDetail(PTIncidentItemDto item)
        {
            string ratingStr = item.Rating.HasValue ? $"  |  Đánh giá: {item.Rating.Value}/5 ★" : string.Empty;
            string contentText = $"Nội dung ({item.IncidentCode}{ratingStr}): {item.Description}";
            lblDetailContent.Text = contentText;
            _detailToolTip.SetToolTip(lblDetailContent, contentText);

            string replyText;
            if (item.IsAcknowledged)
            {
                string reply = string.IsNullOrWhiteSpace(item.Note)
                    ? "Ban quản lý đã tiếp nhận phản ánh của bạn."
                    : item.Note;
                lblDetailReply.ForeColor = PTUITheme.Green;
                replyText = $"Phản hồi từ Ban quản lý (Đã tiếp nhận): {reply}";
            }
            else
            {
                lblDetailReply.ForeColor = Amber;
                replyText = "Trạng thái: Mới gửi — Đang chờ Quản lý chi nhánh xem và tiếp nhận.";
            }

            lblDetailReply.Text = replyText;
            _detailToolTip.SetToolTip(lblDetailReply, replyText);
            LayoutDetailLabels();
        }

        /// <summary>
        /// Nút đánh giá sao tự vẽ hình học 10 đỉnh bằng GDI+ (không dùng ký tự text "★")
        /// để căn giữa quang học chính xác và không hiện viền focus nét đứt.
        /// </summary>
        private sealed class StarRatingButton : Control
        {
            private bool _isFilled;
            private bool _isHovered;

            public bool IsFilled
            {
                get => _isFilled;
                set
                {
                    if (_isFilled == value) return;
                    _isFilled = value;
                    Invalidate();
                }
            }

            public StarRatingButton()
            {
                DoubleBuffered = true;
                SetStyle(
                    ControlStyles.AllPaintingInWmPaint
                    | ControlStyles.UserPaint
                    | ControlStyles.OptimizedDoubleBuffer
                    | ControlStyles.ResizeRedraw,
                    true);
                SetStyle(ControlStyles.Selectable, false);
                TabStop = false;
                BackColor = PTUITheme.CardBg;
                Text = string.Empty;

                MouseEnter += (s, e) => { _isHovered = true; Invalidate(); };
                MouseLeave += (s, e) => { _isHovered = false; Invalidate(); };
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                Graphics g = e.Graphics;
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                g.Clear(PTUITheme.CardBg);

                int w = ClientSize.Width;
                int h = ClientSize.Height;
                if (w <= 4 || h <= 4) return;

                Color boxBg = _isFilled
                    ? AmberDark
                    : (_isHovered ? Color.FromArgb(34, 40, 54) : PTUITheme.InputBg);
                Color boxBorder = _isFilled
                    ? Amber
                    : (_isHovered ? Color.FromArgb(148, 160, 182) : PTUITheme.CardBorder);

                Rectangle boxRect = new Rectangle(1, 1, w - 3, h - 3);
                using (var bgBrush = new SolidBrush(boxBg))
                {
                    PTUITheme.FillRoundedRectangle(g, bgBrush, boxRect, 6);
                }
                using (var borderPen = new Pen(boxBorder, 1f))
                {
                    PTUITheme.DrawRoundedRectangle(g, borderPen, boxRect, 6);
                }

                // Tính 10 đỉnh ngôi sao 5 cánh với căn giữa quang học theo bounding box thực tế
                float outerR = Math.Min(w, h) * 0.30f;
                float innerR = outerR * 0.42f;
                const double startAngle = -Math.PI / 2.0;
                const double stepAngle = Math.PI / 5.0;

                float minY = float.MaxValue;
                float maxY = float.MinValue;
                var rawX = new float[10];
                var rawY = new float[10];

                for (int i = 0; i < 10; i++)
                {
                    double angle = startAngle + i * stepAngle;
                    float radius = (i % 2 == 0) ? outerR : innerR;
                    rawX[i] = (float)(Math.Cos(angle) * radius);
                    rawY[i] = (float)(Math.Sin(angle) * radius);
                    if (rawY[i] < minY) minY = rawY[i];
                    if (rawY[i] > maxY) maxY = rawY[i];
                }

                float cx = w / 2f;
                float cy = (h / 2f) - ((minY + maxY) / 2f);

                var starPoints = new PointF[10];
                for (int i = 0; i < 10; i++)
                {
                    starPoints[i] = new PointF(cx + rawX[i], cy + rawY[i]);
                }

                if (_isFilled)
                {
                    using var fillBrush = new SolidBrush(Amber);
                    using var strokePen = new Pen(Amber, 1.1f) { LineJoin = LineJoin.Round };
                    g.FillPolygon(fillBrush, starPoints);
                    g.DrawPolygon(strokePen, starPoints);
                }
                else
                {
                    Color strokeCol = _isHovered ? Color.FromArgb(245, 200, 90) : PTUITheme.TextDarkMuted;
                    using var strokePen = new Pen(strokeCol, 1.35f) { LineJoin = LineJoin.Round };
                    g.DrawPolygon(strokePen, starPoints);
                }
            }
        }
    }
}
