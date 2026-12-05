using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;
using QuanLyGym.DAL.Entities;
using QuanLyGym.UI.Services;
using QuanLyGym.UI.Utils;

namespace QuanLyGym.UI.Forms.Member.Views
{
    public class ucMemberIncident : UserControl
    {
        private class ComboItem<T>
        {
            public string Text { get; set; } = "";
            public T Value { get; set; } = default!;
            public override string ToString() => Text;
        }

        // State
        private bool _isEquipmentMode = true;
        private string _historyFilter = "All"; // "All" | "Equipment" | "Service"
        private string? _selectedIssueTag = null;
        private int? _selectedRating = null;
        private int _memberBranchId = 1;
        private List<Incident> _allIncidents = new List<Incident>();
        private List<Incident> _filteredIncidents = new List<Incident>();

        // Top Stat Labels
        private Label lblTotalVal = null!;
        private Label lblEquipVal = null!;
        private Label lblServiceVal = null!;
        private Label lblAckVal = null!;

        // Left Form Controls
        private Button btnTabEquipment = null!;
        private Button btnTabService = null!;
        private Panel pnlEquipmentFields = null!;
        private Panel pnlServiceFields = null!;

        // Equipment Mode Controls
        private ComboBox cboEquipBranch = null!;
        private ComboBox cboEquipRoom = null!;
        private ComboBox cboEquipment = null!;
        private FlowLayoutPanel pnlIssueTags = null!;

        // Service Mode Controls
        private ComboBox cboServiceBranch = null!;
        private ComboBox cboServiceTopic = null!;
        private Button[] _starButtons = new Button[5];
        private Label lblRatingText = null!;
        private Button btnClearRating = null!;

        // Shared Form Controls
        private Label lblDescHeader = null!;
        private Label lblCharCount = null!;
        private TextBox txtDescription = null!;
        private Button btnSubmit = null!;

        // Right History Controls
        private FlowLayoutPanel pnlHistoryFilters = null!;
        private DataGridView dgvHistory = null!;
        private Label lblDetailContent = null!;
        private Label lblDetailReply = null!;

        private static readonly string[] EquipmentTags =
        {
            "Phát tiếng ồn",
            "Kẹt / Rít cơ khí",
            "Hỏng màn hình / Điện",
            "Đứt cáp / Rách đệm",
            "Lỏng ốc / Rung lắc",
            "Khác"
        };

        private static readonly string[] ServiceTopics =
        {
            "Vệ sinh & Không gian",
            "Locker & Phòng xông hơi",
            "Lễ tân & CSKH",
            "Huấn luyện viên (PT)",
            "Âm thanh / Điều hòa",
            "Góp ý khác"
        };

        public ucMemberIncident()
        {
            EnableDoubleBuffer(this);
            var member = MemberService.Instance.GetCurrentMember();
            _memberBranchId = member?.BranchID ?? 1;

            InitializeComponent();
            PopulateBranchAndEquipmentDropdowns();
            SwitchFormMode(true);
            LoadIncidentHistory();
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
            this.AutoScrollMinSize = new Size(980, 640);

            float scale = Math.Max(1.0f, (float)this.DeviceDpi / 96f);

            TableLayoutPanel pnlRoot = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 2,
                Padding = new Padding((int)(16 * scale), (int)(10 * scale), (int)(16 * scale), (int)(12 * scale)),
                BackColor = UITheme.Background
            };
            pnlRoot.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            pnlRoot.RowStyles.Add(new RowStyle(SizeType.Absolute, (int)Math.Round(100f * scale)));
            pnlRoot.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));

            // Row 0: Stat Summary
            TableLayoutPanel pnlStats = CreateStatSummary(scale);
            pnlStats.Dock = DockStyle.Fill;
            pnlStats.Margin = new Padding(0, 0, 0, (int)(8 * scale));
            pnlRoot.Controls.Add(pnlStats, 0, 0);

            // Row 1: Two Columns (Left 42% Form, Right 58% History Table)
            TableLayoutPanel pnlCols = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 2,
                RowCount = 1,
                Padding = new Padding(0),
                BackColor = UITheme.Background
            };
            pnlCols.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 42f));
            pnlCols.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 58f));
            pnlCols.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));

            RoundedPanel cardForm = CreateFormCard(scale);
            cardForm.Dock = DockStyle.Fill;
            cardForm.Margin = new Padding(0, 0, (int)(8 * scale), 0);

            RoundedPanel cardHistory = CreateHistoryCard(scale);
            cardHistory.Dock = DockStyle.Fill;
            cardHistory.Margin = new Padding((int)(6 * scale), 0, 0, 0);

            pnlCols.Controls.Add(cardForm, 0, 0);
            pnlCols.Controls.Add(cardHistory, 1, 0);

            pnlRoot.Controls.Add(pnlCols, 0, 1);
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
            for (int i = 0; i < 4; i++)
                table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25f));
            table.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));

            table.Controls.Add(CreateStatPill("TỔNG ĐÃ GỬI", "0 Phiếu", UITheme.Primary, scale, out lblTotalVal), 0, 0);
            table.Controls.Add(CreateStatPill("BÁO HỎNG THIẾT BỊ", "0 Phiếu", UITheme.Warning, scale, out lblEquipVal), 1, 0);
            table.Controls.Add(CreateStatPill("PHẢN ÁNH DỊCH VỤ", "0 Phiếu", UITheme.Secondary, scale, out lblServiceVal), 2, 0);
            table.Controls.Add(CreateStatPill("ĐÃ TIẾP NHẬN", "0 Phiếu", UITheme.Success, scale, out lblAckVal), 3, 0);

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
                Margin = new Padding(0, 0, 0, (int)(3 * scale)),
                UseMnemonic = false
            };
            outValLabel = new Label
            {
                Text = val,
                Font = new Font("Segoe UI", 13f, FontStyle.Bold),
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

        private RoundedPanel CreateFormCard(float scale)
        {
            RoundedPanel card = new RoundedPanel
            {
                CornerRadius = 12,
                BackColor = UITheme.CardBg,
                BorderColor = UITheme.Border,
                Padding = new Padding((int)(16 * scale), (int)(14 * scale), (int)(16 * scale), (int)(14 * scale))
            };

            // Title
            Label lblTitle = new Label
            {
                Text = "GỬI BÁO HỎNG & PHẢN ÁNH",
                Font = UITheme.FontSection,
                ForeColor = UITheme.TextDark,
                Dock = DockStyle.Top,
                Height = (int)Math.Round(28f * scale),
                UseMnemonic = false
            };

            // Mode Toggle Bar (2 equal buttons: Báo hỏng thiết bị | Phản ánh dịch vụ)
            TableLayoutPanel pnlToggle = new TableLayoutPanel
            {
                Dock = DockStyle.Top,
                Height = (int)Math.Round(42f * scale),
                ColumnCount = 2,
                RowCount = 1,
                Padding = new Padding(0, (int)(4 * scale), 0, (int)(6 * scale)),
                BackColor = Color.Transparent
            };
            pnlToggle.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50f));
            pnlToggle.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50f));
            pnlToggle.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));

            btnTabEquipment = new Button
            {
                Text = "Báo hỏng thiết bị",
                Font = UITheme.FontSmallBold,
                Dock = DockStyle.Fill,
                Margin = new Padding(0, 0, (int)(4 * scale), 0),
                FlatStyle = FlatStyle.Flat,
                Cursor = Cursors.Hand,
                UseMnemonic = false
            };
            btnTabEquipment.FlatAppearance.BorderSize = 0;
            btnTabEquipment.Click += (s, e) => SwitchFormMode(true);

            btnTabService = new Button
            {
                Text = "Phản ánh dịch vụ",
                Font = UITheme.FontSmallBold,
                Dock = DockStyle.Fill,
                Margin = new Padding((int)(4 * scale), 0, 0, 0),
                FlatStyle = FlatStyle.Flat,
                Cursor = Cursors.Hand,
                UseMnemonic = false
            };
            btnTabService.FlatAppearance.BorderSize = 0;
            btnTabService.Click += (s, e) => SwitchFormMode(false);

            pnlToggle.Controls.Add(btnTabEquipment, 0, 0);
            pnlToggle.Controls.Add(btnTabService, 1, 0);

            // Dynamic body panel
            Panel pnlBody = new Panel
            {
                Dock = DockStyle.Fill,
                AutoScroll = true,
                Padding = new Padding(0, (int)(4 * scale), 0, (int)(4 * scale))
            };

            // --- A. Equipment Fields ---
            pnlEquipmentFields = BuildEquipmentFieldsPanel(scale);
            pnlEquipmentFields.Dock = DockStyle.Top;

            // --- B. Service Feedback Fields ---
            pnlServiceFields = BuildServiceFieldsPanel(scale);
            pnlServiceFields.Dock = DockStyle.Top;
            pnlServiceFields.Visible = false;

            // --- C. Description + Char Counter (shared) ---
            Panel pnlDescWrap = new Panel
            {
                Dock = DockStyle.Top,
                Height = (int)Math.Round(132f * scale),
                Padding = new Padding(0, (int)(6 * scale), 0, 0)
            };

            Panel pnlDescHead = new Panel { Dock = DockStyle.Top, Height = (int)Math.Round(22f * scale) };
            lblDescHeader = new Label
            {
                Text = "Mô tả lỗi thiết bị:",
                Font = UITheme.FontSmallBold,
                ForeColor = UITheme.TextDark,
                Dock = DockStyle.Left,
                AutoSize = true,
                UseMnemonic = false
            };
            lblCharCount = new Label
            {
                Text = "0 / 500 ký tự",
                Font = UITheme.FontSmall,
                ForeColor = UITheme.TextMuted,
                Dock = DockStyle.Right,
                AutoSize = true,
                UseMnemonic = false
            };
            pnlDescHead.Controls.Add(lblDescHeader);
            pnlDescHead.Controls.Add(lblCharCount);

            txtDescription = new TextBox
            {
                Multiline = true,
                MaxLength = 500,
                ScrollBars = ScrollBars.Vertical,
                Dock = DockStyle.Fill,
                Font = UITheme.FontRegular,
                BorderStyle = BorderStyle.FixedSingle
            };
            txtDescription.TextChanged += (s, e) =>
            {
                lblCharCount.Text = $"{txtDescription.Text.Length} / 500 ký tự";
            };

            pnlDescWrap.Controls.Add(txtDescription);
            pnlDescWrap.Controls.Add(pnlDescHead);

            // Dock Top order (reverse of visual top-to-bottom)
            pnlBody.Controls.Add(pnlDescWrap);
            pnlBody.Controls.Add(pnlServiceFields);
            pnlBody.Controls.Add(pnlEquipmentFields);

            // Submit Button (Dock Bottom)
            btnSubmit = new Button
            {
                Text = "GỬI BÁO HỎNG THIẾT BỊ",
                Font = UITheme.FontBold,
                Dock = DockStyle.Bottom,
                Height = (int)Math.Round(40f * scale),
                BackColor = UITheme.Primary,
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Cursor = Cursors.Hand,
                UseMnemonic = false
            };
            btnSubmit.FlatAppearance.BorderSize = 0;
            btnSubmit.Click += BtnSubmit_Click;

            card.Controls.Add(pnlBody);
            card.Controls.Add(btnSubmit);
            card.Controls.Add(pnlToggle);
            card.Controls.Add(lblTitle);

            return card;
        }

        private Panel BuildEquipmentFieldsPanel(float scale)
        {
            Panel pnl = new Panel
            {
                Height = (int)Math.Round(218f * scale),
                BackColor = Color.Transparent
            };

            // Row 1: Branch + Room side-by-side
            TableLayoutPanel rowLoc = new TableLayoutPanel
            {
                Dock = DockStyle.Top,
                Height = (int)Math.Round(56f * scale),
                ColumnCount = 2,
                RowCount = 2,
                Padding = new Padding(0)
            };
            rowLoc.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50f));
            rowLoc.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50f));
            rowLoc.RowStyles.Add(new RowStyle(SizeType.Absolute, (int)Math.Round(20f * scale)));
            rowLoc.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));

            Label lblBr = new Label { Text = "Chi nhánh:", Font = UITheme.FontSmallBold, ForeColor = UITheme.TextDark, AutoSize = true, UseMnemonic = false };
            Label lblRm = new Label { Text = "Phòng tập:", Font = UITheme.FontSmallBold, ForeColor = UITheme.TextDark, AutoSize = true, Margin = new Padding((int)(6 * scale), 0, 0, 0), UseMnemonic = false };

            cboEquipBranch = new ComboBox
            {
                DropDownStyle = ComboBoxStyle.DropDownList,
                Dock = DockStyle.Fill,
                Font = UITheme.FontRegular,
                Margin = new Padding(0, 2, (int)(6 * scale), 0)
            };
            cboEquipBranch.SelectedIndexChanged += (s, e) => RefreshRoomDropdownForEquipment();

            cboEquipRoom = new ComboBox
            {
                DropDownStyle = ComboBoxStyle.DropDownList,
                Dock = DockStyle.Fill,
                Font = UITheme.FontRegular,
                Margin = new Padding((int)(6 * scale), 2, 0, 0)
            };
            cboEquipRoom.SelectedIndexChanged += (s, e) => RefreshEquipmentDropdown();

            rowLoc.Controls.Add(lblBr, 0, 0);
            rowLoc.Controls.Add(lblRm, 1, 0);
            rowLoc.Controls.Add(cboEquipBranch, 0, 1);
            rowLoc.Controls.Add(cboEquipRoom, 1, 1);

            // Row 2: Equipment Dropdown
            Panel pnlEqWrap = new Panel
            {
                Dock = DockStyle.Top,
                Height = (int)Math.Round(56f * scale),
                Padding = new Padding(0, (int)(4 * scale), 0, 0)
            };
            Label lblEq = new Label
            {
                Text = "Chọn thiết bị gặp sự cố:",
                Font = UITheme.FontSmallBold,
                ForeColor = UITheme.TextDark,
                Dock = DockStyle.Top,
                Height = (int)Math.Round(20f * scale),
                UseMnemonic = false
            };
            cboEquipment = new ComboBox
            {
                DropDownStyle = ComboBoxStyle.DropDownList,
                Dock = DockStyle.Top,
                Font = UITheme.FontRegular
            };
            pnlEqWrap.Controls.Add(cboEquipment);
            pnlEqWrap.Controls.Add(lblEq);

            // Row 3: Quick Issue Tags
            Panel pnlTagsWrap = new Panel
            {
                Dock = DockStyle.Top,
                Height = (int)Math.Round(102f * scale),
                Padding = new Padding(0, (int)(6 * scale), 0, 0)
            };
            Label lblTags = new Label
            {
                Text = "Tag lỗi máy (chọn nhanh):",
                Font = UITheme.FontSmallBold,
                ForeColor = UITheme.TextDark,
                Dock = DockStyle.Top,
                Height = (int)Math.Round(20f * scale),
                UseMnemonic = false
            };
            pnlIssueTags = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = true,
                Padding = new Padding(0, (int)(4 * scale), 0, 0),
                BackColor = Color.Transparent
            };

            foreach (var tag in EquipmentTags)
            {
                Button btnTag = new Button
                {
                    Text = tag,
                    Font = UITheme.FontSmallBold,
                    AutoSize = true,
                    Height = (int)Math.Round(28f * scale),
                    Padding = new Padding((int)(8 * scale), 0, (int)(8 * scale), 0),
                    Margin = new Padding(0, 0, (int)(6 * scale), (int)(6 * scale)),
                    BackColor = Color.FromArgb(241, 245, 249),
                    ForeColor = UITheme.TextRegular,
                    FlatStyle = FlatStyle.Flat,
                    Cursor = Cursors.Hand,
                    UseMnemonic = false
                };
                btnTag.FlatAppearance.BorderSize = 0;
                string capturedTag = tag;
                btnTag.Click += (s, e) => ToggleIssueTag(capturedTag);
                pnlIssueTags.Controls.Add(btnTag);
            }

            pnlTagsWrap.Controls.Add(pnlIssueTags);
            pnlTagsWrap.Controls.Add(lblTags);

            pnl.Controls.Add(pnlTagsWrap);
            pnl.Controls.Add(pnlEqWrap);
            pnl.Controls.Add(rowLoc);
            return pnl;
        }

        private Panel BuildServiceFieldsPanel(float scale)
        {
            Panel pnl = new Panel
            {
                Height = (int)Math.Round(198f * scale),
                BackColor = Color.Transparent
            };

            // Row 1: Branch
            Panel pnlBr = new Panel
            {
                Dock = DockStyle.Top,
                Height = (int)Math.Round(54f * scale)
            };
            Label lblBr = new Label
            {
                Text = "Chi nhánh phản ánh:",
                Font = UITheme.FontSmallBold,
                ForeColor = UITheme.TextDark,
                Dock = DockStyle.Top,
                Height = (int)Math.Round(20f * scale),
                UseMnemonic = false
            };
            cboServiceBranch = new ComboBox
            {
                DropDownStyle = ComboBoxStyle.DropDownList,
                Dock = DockStyle.Top,
                Font = UITheme.FontRegular
            };
            pnlBr.Controls.Add(cboServiceBranch);
            pnlBr.Controls.Add(lblBr);

            // Row 2: Service Topic
            Panel pnlTopic = new Panel
            {
                Dock = DockStyle.Top,
                Height = (int)Math.Round(58f * scale),
                Padding = new Padding(0, (int)(4 * scale), 0, 0)
            };
            Label lblTopic = new Label
            {
                Text = "Chủ đề dịch vụ:",
                Font = UITheme.FontSmallBold,
                ForeColor = UITheme.TextDark,
                Dock = DockStyle.Top,
                Height = (int)Math.Round(20f * scale),
                UseMnemonic = false
            };
            cboServiceTopic = new ComboBox
            {
                DropDownStyle = ComboBoxStyle.DropDownList,
                Dock = DockStyle.Top,
                Font = UITheme.FontRegular
            };
            foreach (var topic in ServiceTopics)
            {
                cboServiceTopic.Items.Add(topic);
            }
            cboServiceTopic.SelectedIndex = 0;

            pnlTopic.Controls.Add(cboServiceTopic);
            pnlTopic.Controls.Add(lblTopic);

            // Row 3: Optional Rating (1 - 5 stars)
            Panel pnlRating = new Panel
            {
                Dock = DockStyle.Top,
                Height = (int)Math.Round(80f * scale),
                Padding = new Padding(0, (int)(6 * scale), 0, 0)
            };
            Label lblRateHead = new Label
            {
                Text = "Đánh giá chất lượng (tùy chọn, 1–5 sao):",
                Font = UITheme.FontSmallBold,
                ForeColor = UITheme.TextDark,
                Dock = DockStyle.Top,
                Height = (int)Math.Round(20f * scale),
                UseMnemonic = false
            };

            FlowLayoutPanel pnlStars = new FlowLayoutPanel
            {
                Dock = DockStyle.Top,
                Height = (int)Math.Round(34f * scale),
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = false,
                Padding = new Padding(0, (int)(2 * scale), 0, 0),
                BackColor = Color.Transparent
            };

            int starSize = (int)Math.Round(30f * scale);
            for (int i = 0; i < 5; i++)
            {
                int starValue = i + 1;
                Button btnStar = new Button
                {
                    Text = "★",
                    Font = new Font("Segoe UI", 13f, FontStyle.Bold),
                    Size = new Size(starSize, starSize),
                    FlatStyle = FlatStyle.Flat,
                    BackColor = Color.FromArgb(248, 250, 252),
                    ForeColor = Color.FromArgb(203, 213, 225),
                    Margin = new Padding(0, 0, (int)(4 * scale), 0),
                    Cursor = Cursors.Hand,
                    UseMnemonic = false
                };
                btnStar.FlatAppearance.BorderSize = 0;
                btnStar.Click += (s, e) => SetRating(starValue);
                _starButtons[i] = btnStar;
                pnlStars.Controls.Add(btnStar);
            }

            btnClearRating = new Button
            {
                Text = "Bỏ chấm",
                Font = UITheme.FontSmall,
                AutoSize = true,
                Height = (int)Math.Round(26f * scale),
                Margin = new Padding((int)(6 * scale), (int)(2 * scale), 0, 0),
                BackColor = Color.FromArgb(241, 245, 249),
                ForeColor = UITheme.TextMuted,
                FlatStyle = FlatStyle.Flat,
                Cursor = Cursors.Hand,
                Visible = false,
                UseMnemonic = false
            };
            btnClearRating.FlatAppearance.BorderSize = 0;
            btnClearRating.Click += (s, e) => SetRating(null);
            pnlStars.Controls.Add(btnClearRating);

            lblRatingText = new Label
            {
                Text = "Chưa chọn số sao (không bắt buộc)",
                Font = UITheme.FontSmall,
                ForeColor = UITheme.TextMuted,
                Dock = DockStyle.Top,
                Height = (int)Math.Round(20f * scale),
                UseMnemonic = false
            };

            pnlRating.Controls.Add(lblRatingText);
            pnlRating.Controls.Add(pnlStars);
            pnlRating.Controls.Add(lblRateHead);

            pnl.Controls.Add(pnlRating);
            pnl.Controls.Add(pnlTopic);
            pnl.Controls.Add(pnlBr);
            return pnl;
        }

        private RoundedPanel CreateHistoryCard(float scale)
        {
            RoundedPanel card = new RoundedPanel
            {
                CornerRadius = 12,
                BackColor = UITheme.CardBg,
                BorderColor = UITheme.Border,
                Padding = new Padding((int)(16 * scale), (int)(14 * scale), (int)(16 * scale), (int)(14 * scale))
            };

            // Top bar: Title left + Category Filter Buttons right
            Panel pnlTopBar = new Panel
            {
                Dock = DockStyle.Top,
                Height = (int)Math.Round(38f * scale)
            };

            Label lblTitle = new Label
            {
                Text = "LỊCH SỬ BÁO HỎNG & PHẢN ÁNH",
                Font = UITheme.FontSection,
                ForeColor = UITheme.TextDark,
                Dock = DockStyle.Left,
                AutoSize = true,
                Padding = new Padding(0, (int)(5 * scale), 0, 0),
                UseMnemonic = false
            };

            pnlHistoryFilters = new FlowLayoutPanel
            {
                Dock = DockStyle.Right,
                AutoSize = true,
                WrapContents = false,
                FlowDirection = FlowDirection.LeftToRight,
                BackColor = Color.Transparent
            };

            var filters = new (string Key, string Label)[]
            {
                ("All", "Tất cả"),
                ("Equipment", "Thiết bị"),
                ("Service", "Dịch vụ")
            };

            foreach (var f in filters)
            {
                Button btnF = new Button
                {
                    Text = f.Label,
                    Tag = f.Key,
                    Font = UITheme.FontSmallBold,
                    AutoSize = true,
                    Height = (int)Math.Round(28f * scale),
                    Padding = new Padding((int)(10 * scale), 0, (int)(10 * scale), 0),
                    Margin = new Padding((int)(6 * scale), (int)(2 * scale), 0, 0),
                    FlatStyle = FlatStyle.Flat,
                    Cursor = Cursors.Hand,
                    BackColor = f.Key == _historyFilter ? UITheme.Primary : Color.FromArgb(241, 245, 249),
                    ForeColor = f.Key == _historyFilter ? Color.White : UITheme.TextRegular,
                    UseMnemonic = false
                };
                btnF.FlatAppearance.BorderSize = 0;
                string capturedKey = f.Key;
                btnF.Click += (s, e) =>
                {
                    _historyFilter = capturedKey;
                    foreach (Control c in pnlHistoryFilters.Controls)
                    {
                        if (c is Button b)
                        {
                            bool active = (b.Tag?.ToString() == _historyFilter);
                            b.BackColor = active ? UITheme.Primary : Color.FromArgb(241, 245, 249);
                            b.ForeColor = active ? Color.White : UITheme.TextRegular;
                        }
                    }
                    ApplyHistoryFilterAndBind();
                };
                pnlHistoryFilters.Controls.Add(btnF);
            }

            pnlTopBar.Controls.Add(lblTitle);
            pnlTopBar.Controls.Add(pnlHistoryFilters);

            // DataGridView
            dgvHistory = new DataGridView { Dock = DockStyle.Fill, ReadOnly = true };
            UITheme.StyleDataGridView(dgvHistory);
            dgvHistory.RowTemplate.Height = (int)Math.Round(36f * scale);
            dgvHistory.ColumnHeadersHeight = (int)Math.Round(34f * scale);

            dgvHistory.Columns.Add(UITheme.CreateFillColumn("Code", "Mã", 11f, 68));
            dgvHistory.Columns.Add(UITheme.CreateFillColumn("Date", "Ngày gửi", 17f, 102));
            dgvHistory.Columns.Add(UITheme.CreateFillColumn("Category", "Loại", 12f, 68));
            dgvHistory.Columns.Add(UITheme.CreateFillColumn("Target", "Đối tượng / Chủ đề", 44f, 185));
            dgvHistory.Columns.Add(UITheme.CreateFillColumn("Status", "Trạng thái", 16f, 92));

            dgvHistory.CellFormatting += (s, e) =>
            {
                if (e.RowIndex < 0 || e.Value == null) return;
                string col = dgvHistory.Columns[e.ColumnIndex].Name;
                string val = e.Value.ToString() ?? "";

                if (col == "Status")
                {
                    e.CellStyle.Font = UITheme.FontSmallBold;
                    if (val == "Đã tiếp nhận")
                        e.CellStyle.ForeColor = UITheme.Success;
                    else if (val == "Mới gửi")
                        e.CellStyle.ForeColor = UITheme.Warning;
                    e.CellStyle.SelectionForeColor = e.CellStyle.ForeColor;
                }
                else if (col == "Category")
                {
                    e.CellStyle.Font = UITheme.FontSmallBold;
                    e.CellStyle.ForeColor = val == "Thiết bị" ? UITheme.Primary : UITheme.Secondary;
                    e.CellStyle.SelectionForeColor = e.CellStyle.ForeColor;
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

            // Bottom Detail Preview Panel (shows full Description, Rating & Admin Note)
            Panel pnlDetail = new Panel
            {
                Dock = DockStyle.Bottom,
                Height = (int)Math.Round(96f * scale),
                BackColor = Color.FromArgb(248, 250, 252),
                Padding = new Padding((int)(12 * scale), (int)(8 * scale), (int)(12 * scale), (int)(8 * scale)),
                Margin = new Padding(0, (int)(8 * scale), 0, 0)
            };

            lblDetailContent = new Label
            {
                Text = "Chọn một dòng trong bảng trên để xem nội dung chi tiết và phản hồi từ Ban quản lý.",
                Font = UITheme.FontSmall,
                ForeColor = UITheme.TextDark,
                Dock = DockStyle.Top,
                Height = (int)Math.Round(42f * scale),
                AutoEllipsis = true,
                UseMnemonic = false
            };

            lblDetailReply = new Label
            {
                Text = "Phản hồi: --",
                Font = UITheme.FontSmallBold,
                ForeColor = Color.FromArgb(6, 95, 70),
                Dock = DockStyle.Bottom,
                Height = (int)Math.Round(34f * scale),
                AutoEllipsis = true,
                UseMnemonic = false
            };

            pnlDetail.Controls.Add(lblDetailContent);
            pnlDetail.Controls.Add(lblDetailReply);

            card.Controls.Add(dgvHistory);
            card.Controls.Add(pnlDetail);
            card.Controls.Add(pnlTopBar);

            return card;
        }

        private void SwitchFormMode(bool equipmentMode)
        {
            _isEquipmentMode = equipmentMode;

            pnlEquipmentFields.Visible = equipmentMode;
            pnlServiceFields.Visible = !equipmentMode;

            btnTabEquipment.BackColor = equipmentMode ? UITheme.Primary : Color.FromArgb(241, 245, 249);
            btnTabEquipment.ForeColor = equipmentMode ? Color.White : UITheme.TextRegular;

            btnTabService.BackColor = !equipmentMode ? UITheme.Primary : Color.FromArgb(241, 245, 249);
            btnTabService.ForeColor = !equipmentMode ? Color.White : UITheme.TextRegular;

            lblDescHeader.Text = equipmentMode ? "Mô tả tình trạng hỏng hóc:" : "Nội dung phản ánh / góp ý:";
            txtDescription.PlaceholderText = equipmentMode
                ? "Mô tả chi tiết vị trí lỗi, âm thanh lạ hoặc vấn đề an toàn của máy..."
                : "Chia sẻ chi tiết trải nghiệm hoặc góp ý để chi nhánh cải thiện chất lượng phục vụ...";

            btnSubmit.Text = equipmentMode ? "GỬI BÁO HỎNG THIẾT BỊ" : "GỬI PHẢN ÁNH DỊCH VỤ";
            btnSubmit.BackColor = equipmentMode ? UITheme.Primary : UITheme.Success;
        }

        private void ToggleIssueTag(string tag)
        {
            _selectedIssueTag = (_selectedIssueTag == tag) ? null : tag;

            foreach (Control c in pnlIssueTags.Controls)
            {
                if (c is Button b)
                {
                    bool active = b.Text == _selectedIssueTag;
                    b.BackColor = active ? UITheme.PrimaryLight : Color.FromArgb(241, 245, 249);
                    b.ForeColor = active ? UITheme.Primary : UITheme.TextRegular;
                }
            }
        }

        private void SetRating(int? rating)
        {
            _selectedRating = rating;
            for (int i = 0; i < 5; i++)
            {
                bool filled = rating.HasValue && (i + 1) <= rating.Value;
                _starButtons[i].ForeColor = filled ? Color.FromArgb(245, 158, 11) : Color.FromArgb(203, 213, 225);
                _starButtons[i].BackColor = filled ? Color.FromArgb(254, 249, 195) : Color.FromArgb(248, 250, 252);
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
                ? (rating.Value <= 2 ? UITheme.Danger : (rating.Value == 3 ? UITheme.Warning : UITheme.Success))
                : UITheme.TextMuted;
        }

        private void PopulateBranchAndEquipmentDropdowns()
        {
            var branches = MemberService.Instance.GetAllBranches();

            cboEquipBranch.Items.Clear();
            cboServiceBranch.Items.Clear();

            int defaultIdx = 0;
            for (int i = 0; i < branches.Count; i++)
            {
                var b = branches[i];
                cboEquipBranch.Items.Add(new ComboItem<int> { Text = b.BranchName, Value = b.BranchID });
                cboServiceBranch.Items.Add(new ComboItem<int> { Text = b.BranchName, Value = b.BranchID });
                if (b.BranchID == _memberBranchId) defaultIdx = i;
            }

            if (cboEquipBranch.Items.Count > 0)
            {
                cboEquipBranch.SelectedIndex = defaultIdx;
                cboServiceBranch.SelectedIndex = defaultIdx;
            }
        }

        private void RefreshRoomDropdownForEquipment()
        {
            var selBranch = cboEquipBranch.SelectedItem as ComboItem<int>;
            int? branchId = selBranch?.Value;

            cboEquipRoom.Items.Clear();
            cboEquipRoom.Items.Add(new ComboItem<int?> { Text = "Tất cả phòng tập", Value = null });

            var rooms = MemberService.Instance.GetRoomsByBranch(branchId);
            foreach (var r in rooms)
            {
                cboEquipRoom.Items.Add(new ComboItem<int?> { Text = r.RoomName, Value = r.RoomID });
            }
            cboEquipRoom.SelectedIndex = 0;
        }

        private void RefreshEquipmentDropdown()
        {
            var selBranch = cboEquipBranch.SelectedItem as ComboItem<int>;
            var selRoom = cboEquipRoom.SelectedItem as ComboItem<int?>;

            var equipments = MemberService.Instance.GetEquipmentsByFilter(selBranch?.Value, selRoom?.Value);
            cboEquipment.Items.Clear();

            foreach (var eq in equipments)
            {
                string code = string.IsNullOrWhiteSpace(eq.EquipmentCode) ? $"EQ-{eq.EquipmentID:D2}" : eq.EquipmentCode;
                cboEquipment.Items.Add(new ComboItem<int>
                {
                    Text = $"{eq.EquipmentName} ({code})",
                    Value = eq.EquipmentID
                });
            }

            if (cboEquipment.Items.Count > 0)
            {
                cboEquipment.SelectedIndex = 0;
            }
        }

        private void BtnSubmit_Click(object? sender, EventArgs e)
        {
            string rawDesc = txtDescription.Text.Trim();
            if (string.IsNullOrWhiteSpace(rawDesc))
            {
                MessageBox.Show("Vui lòng nhập nội dung mô tả trước khi gửi.", "Thiếu thông tin", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                txtDescription.Focus();
                return;
            }

            if (_isEquipmentMode)
            {
                var selBranch = cboEquipBranch.SelectedItem as ComboItem<int>;
                var selEq = cboEquipment.SelectedItem as ComboItem<int>;
                if (selEq == null)
                {
                    MessageBox.Show("Không có thiết bị nào được chọn.", "Thông báo", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }

                string finalDesc = !string.IsNullOrWhiteSpace(_selectedIssueTag)
                    ? $"[{_selectedIssueTag}] {rawDesc}"
                    : rawDesc;

                if (MemberService.Instance.SubmitEquipmentIncident(selBranch?.Value ?? _memberBranchId, selEq.Value, finalDesc, out string msg))
                {
                    txtDescription.Clear();
                    ToggleIssueTag(_selectedIssueTag ?? ""); // Reset tag selection
                    _selectedIssueTag = null;
                    foreach (Control c in pnlIssueTags.Controls)
                    {
                        if (c is Button b)
                        {
                            b.BackColor = Color.FromArgb(241, 245, 249);
                            b.ForeColor = UITheme.TextRegular;
                        }
                    }

                    LoadIncidentHistory();
                    MessageBox.Show(msg, "Gửi thành công", MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
                else
                {
                    MessageBox.Show(msg, "Lỗi", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            }
            else
            {
                var selBranch = cboServiceBranch.SelectedItem as ComboItem<int>;
                string topic = cboServiceTopic.SelectedItem?.ToString() ?? "Góp ý khác";

                if (MemberService.Instance.SubmitServiceFeedback(selBranch?.Value ?? _memberBranchId, topic, _selectedRating, rawDesc, out string msg))
                {
                    txtDescription.Clear();
                    SetRating(null);
                    LoadIncidentHistory();
                    MessageBox.Show(msg, "Gửi thành công", MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
                else
                {
                    MessageBox.Show(msg, "Lỗi", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            }
        }

        private void LoadIncidentHistory()
        {
            _allIncidents = MemberService.Instance.GetMyIncidents();

            // Update stat cards
            int total = _allIncidents.Count;
            int equipCount = _allIncidents.Count(i => i.Category == "Equipment");
            int serviceCount = _allIncidents.Count(i => i.Category == "Service");
            int ackCount = _allIncidents.Count(i => i.Status == "Acknowledged");

            lblTotalVal.Text = $"{total} Phiếu";
            lblEquipVal.Text = $"{equipCount} Phiếu";
            lblServiceVal.Text = $"{serviceCount} Phiếu";
            lblAckVal.Text = $"{ackCount} Phiếu";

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
                lblDetailReply.Text = "Phản hồi: --";
                return;
            }

            foreach (var item in _filteredIncidents)
            {
                bool isService = string.Equals(item.Category, "Service", StringComparison.OrdinalIgnoreCase);
                string categoryLabel = isService ? "Dịch vụ" : "Thiết bị";
                string targetLabel;

                if (isService)
                {
                    string topic = string.IsNullOrWhiteSpace(item.ServiceTopic) ? "Góp ý dịch vụ" : item.ServiceTopic;
                    string branch = item.Branch?.BranchName ?? "Chi nhánh";
                    targetLabel = $"[Dịch vụ] {topic} - {branch}";
                }
                else
                {
                    string eqName = item.Equipment?.EquipmentName ?? "Thiết bị phòng tập";
                    string eqCode = !string.IsNullOrWhiteSpace(item.Equipment?.EquipmentCode)
                        ? item.Equipment.EquipmentCode
                        : (item.EquipmentID.HasValue ? $"EQ-{item.EquipmentID.Value:D2}" : "N/A");
                    targetLabel = $"{eqName} ({eqCode})";
                }

                string statusLabel = item.Status == "Acknowledged" ? "Đã tiếp nhận" : "Mới gửi";

                dgvHistory.Rows.Add(
                    $"#INC-{item.IncidentID:D3}",
                    item.ReportDate.ToString("dd/MM/yyyy HH:mm"),
                    categoryLabel,
                    targetLabel,
                    statusLabel
                );
            }

            dgvHistory.ClearSelection();
            dgvHistory.Rows[0].Selected = true;
            ShowIncidentDetail(_filteredIncidents[0]);
        }

        private void ShowIncidentDetail(Incident item)
        {
            string ratingStr = item.Rating.HasValue ? $"  |  Đánh giá: {item.Rating.Value}/5 ★" : "";
            lblDetailContent.Text = $"Nội dung (#INC-{item.IncidentID:D3}{ratingStr}): {item.Description}";

            if (item.Status == "Acknowledged")
            {
                string reply = string.IsNullOrWhiteSpace(item.Note)
                    ? "Ban quản lý đã tiếp nhận phản ánh của bạn."
                    : item.Note;
                lblDetailReply.ForeColor = Color.FromArgb(6, 95, 70);
                lblDetailReply.Text = $"Phản hồi từ Ban quản lý (Đã tiếp nhận): {reply}";
            }
            else
            {
                lblDetailReply.ForeColor = Color.FromArgb(180, 83, 9);
                lblDetailReply.Text = "Trạng thái: Mới gửi — Đang chờ Quản lý chi nhánh xem và tiếp nhận.";
            }
        }
    }
}
