using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Windows.Forms;
using QuanLyGym.BLL.DTOs.PT;
using QuanLyGym.BLL.Services.PT;

namespace QuanLyGym.UI.Forms.PT
{
    public partial class ucTheoDoiTheChat : UserControl
    {
        private static readonly Color[] AvatarPalette =
        {
            PTUITheme.PrimaryLime,
            PTUITheme.Cyan,
            Color.FromArgb(251, 146, 60),
            Color.FromArgb(168, 85, 247),
            Color.FromArgb(56, 189, 248),
            Color.FromArgb(244, 114, 182)
        };

        private readonly PTProgressService _progressService = new PTProgressService();
        private readonly int _ptId;

        private List<PTMemberPhysicalDto> _profiles = new List<PTMemberPhysicalDto>();
        private List<PTMemberPhysicalDto> _gridProfiles = new List<PTMemberPhysicalDto>();
        private List<PTMemberPhysicalDto> _suggestionItems = new List<PTMemberPhysicalDto>();
        private PTMemberPhysicalDto? _currentProfile;
        private bool _isDetailMode = false;
        private bool _suppressSearchTextChanged = false;
        private string _liveSearchText = string.Empty;
        private PTImeCompositionWatcher? _imeWatcher;

        // Container riêng biệt cho 2 chế độ: Danh sách Excel & Chi tiết InBody
        private Panel pnlMemberListView = null!;
        private Label lblListHeader = null!;
        private DataGridView dgvMembersInBody = null!;

        private Panel pnlDetailHost = null!;
        private TableLayoutPanel tlpBottomCards = null!;

        private FlowLayoutPanel assistantBar = null!;
        private Label lblChest = null!, lblHip = null!, lblArm = null!, lblThigh = null!;
        private TextBox txtChest = null!, txtHip = null!, txtArm = null!, txtThigh = null!;

        private static Label CreateMeasureLabel(string text) => new Label
        {
            AutoSize = true,
            Font = new Font("Segoe UI", 8f, FontStyle.Bold),
            ForeColor = Color.FromArgb(196, 204, 218),
            Text = text
        };

        private static TextBox CreateMeasureTextBox() => new TextBox
        {
            BackColor = PTUITheme.InputBg,
            ForeColor = PTUITheme.TextWhite,
            BorderStyle = BorderStyle.FixedSingle,
            Font = PTUITheme.FontRegular
        };
        private Button btnBackToList = null!;
        private ListBox lstSearchSuggestions = null!;
        private readonly ToolTip _headerToolTip = new ToolTip();
        private string _lastListKeyword = string.Empty;
        private readonly HashSet<string> _selectedChartMetrics = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "Cân nặng", "Body Fat", "Khối cơ", "Ngực", "Eo", "Mông", "Tay", "Đùi"
        };
        private readonly List<(Rectangle Rect, string Label)> _chartLegendRects = new List<(Rectangle Rect, string Label)>();

        private Label lblMuscleMass = null!;
        private TextBox txtMuscleMass = null!;
        private Label lblMeasureNote = null!;
        private TextBox txtMeasureNote = null!;

        public ucTheoDoiTheChat() : this(1)
        {
        }

        public ucTheoDoiTheChat(int ptId)
        {
            _ptId = ptId > 0 ? ptId : 1;
            InitializeComponent();
            this.DoubleBuffered = true;
            this.ResizeRedraw = true;
            this.BackColor = PTUITheme.BgDark;

            txtSearchMember.PlaceholderText = "Tìm theo tên, SĐT hoặc mã HV (VD: HV001)...";

            BuildExtraControls();
            WireEvents();
            RefreshData(keepCurrentDetail: false);

            PTPortalSync.DataChanged += OnSharedDataChanged;
            this.Disposed += (s, e) =>
            {
                PTPortalSync.DataChanged -= OnSharedDataChanged;
                _imeWatcher?.ReleaseHandle();
                _headerToolTip.Dispose();
            };
        }

        private void OnSharedDataChanged()
        {
            if (IsDisposed) return;
            if (InvokeRequired)
            {
                BeginInvoke(new Action(() => RefreshData(keepCurrentDetail: _isDetailMode)));
                return;
            }
            RefreshData(keepCurrentDetail: _isDetailMode);
        }

        private void BuildExtraControls()
        {
            // 1. Nút quay lại danh sách hội viên trên thanh search
            btnBackToList = new Button
            {
                Text = "← Danh sách",
                Size = new Size(126, 34),
                Location = new Point(535, 7),
                FlatStyle = FlatStyle.Flat,
                BackColor = Color.FromArgb(24, 29, 40),
                ForeColor = PTUITheme.TextWhite,
                Font = PTUITheme.FontSmallBold,
                Cursor = Cursors.Hand,
                UseMnemonic = false,
                Visible = false
            };
            btnBackToList.FlatAppearance.BorderSize = 1;
            btnBackToList.FlatAppearance.BorderColor = Color.FromArgb(52, 62, 82);
            btnBackToList.MouseEnter += (s, e) => btnBackToList.BackColor = Color.FromArgb(34, 42, 58);
            btnBackToList.MouseLeave += (s, e) => btnBackToList.BackColor = Color.FromArgb(24, 29, 40);
            btnBackToList.Click += (s, e) => ShowMemberListView();
            pnlSearchBar.Controls.Add(btnBackToList);

            // 2. Bọc toàn bộ giao diện Chi Tiết vào pnlDetailHost (AutoScroll = true)
            //    để chuyển đổi Danh sách <-> Chi tiết sạch sẽ và KHÔNG BAO GIỜ bị mất khung cập nhật chỉ số
            pnlContent.Controls.Remove(pnlBottomRow);
            pnlContent.Controls.Remove(pnlChart);
            pnlContent.Controls.Remove(pnlMemberBanner);

            pnlDetailHost = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = PTUITheme.BgDark,
                AutoScroll = true,
                Visible = false
            };

            // Chỉ giữ khung Cập Nhật Chỉ Số (bỏ Kỷ Lục Mức Tạ Cá Nhân để chừa chỗ cho biểu đồ lớn hơn)
            pnlBottomRow.Controls.Remove(pnlMeasurementsCard);
            pnlBottomRow.Controls.Remove(pnlRecordsCard);
            pnlRecordsCard.Visible = false;

            tlpBottomCards = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 1,
                BackColor = PTUITheme.BgDark,
                Margin = new Padding(0),
                Padding = new Padding(0)
            };
            tlpBottomCards.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            tlpBottomCards.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));

            pnlMeasurementsCard.Dock = DockStyle.Fill;
            pnlMeasurementsCard.Margin = new Padding(0);
            pnlMeasurementsCard.MinimumSize = new Size(300, 266);

            tlpBottomCards.Controls.Add(pnlMeasurementsCard, 0, 0);

            pnlBottomRow.Controls.Clear();
            pnlBottomRow.Controls.Add(tlpBottomCards);
            pnlBottomRow.Dock = DockStyle.Top;
            pnlBottomRow.Height = 278;
            pnlBottomRow.MinimumSize = new Size(0, 278);
            pnlBottomRow.Padding = new Padding(0, 10, 0, 0);

            pnlMemberBanner.Dock = DockStyle.Top;
            pnlMemberBanner.Height = 64;

            pnlChart.Dock = DockStyle.Top;
            pnlChart.Height = 220;

            // Thứ tự Add cho Dock.Top trong WinForms: add từ dưới lên trên
            pnlDetailHost.Controls.Add(pnlBottomRow);
            pnlDetailHost.Controls.Add(pnlChart);
            assistantBar = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, Padding = new Padding(0, 4, 0, 4) };
            var assistantButton = new Button { Text = "AI Tóm tắt & Đề xuất", AutoSize = true, Visible = false };
            PTUITheme.StyleReviewButton(assistantButton, primary: true);
            assistantButton.Click += (_, _) =>
            {
                if (_currentProfile == null) return;
                using var assistant = new TrainerAssistantForm(_ptId, _currentProfile.MemberID);
                assistant.ShowDialog(this);
            };
            assistantBar.Controls.Add(assistantButton);
            pnlDetailHost.Controls.Add(assistantBar);
            pnlDetailHost.Controls.Add(pnlMemberBanner);

            // 3. Ô nhập Khối lượng cơ (MuscleMass) & Ghi chú trong pnlMeasurementsCard
            lblMuscleMass = new Label
            {
                AutoSize = true,
                Font = new Font("Segoe UI", 8f, FontStyle.Bold),
                ForeColor = Color.FromArgb(196, 204, 218),
                Text = "KHỐI LƯỢNG CƠ (KG)",
                UseMnemonic = false
            };
            txtMuscleMass = new TextBox
            {
                BackColor = Color.FromArgb(27, 31, 42),
                BorderStyle = BorderStyle.FixedSingle,
                Font = new Font("Segoe UI", 10f),
                ForeColor = Color.White,
                Text = ""
            };

            lblMeasureNote = new Label
            {
                AutoSize = true,
                Font = new Font("Segoe UI", 8f, FontStyle.Bold),
                ForeColor = Color.FromArgb(196, 204, 218),
                Text = "GHI CHÚ LẦN ĐO (TUỲ CHỌN)",
                UseMnemonic = false
            };
            txtMeasureNote = new TextBox
            {
                BackColor = Color.FromArgb(27, 31, 42),
                BorderStyle = BorderStyle.FixedSingle,
                Font = new Font("Segoe UI", 10f),
                ForeColor = Color.White,
                PlaceholderText = "VD: Giảm mỡ tốt, tăng cơ đều..."
            };

            pnlMeasurementsCard.Controls.Add(lblMuscleMass);
            pnlMeasurementsCard.Controls.Add(txtMuscleMass);
            pnlMeasurementsCard.Controls.Add(lblMeasureNote);
            pnlMeasurementsCard.Controls.Add(txtMeasureNote);

            lblChest = CreateMeasureLabel("NGỰC (CM)");
            txtChest = CreateMeasureTextBox();
            lblHip = CreateMeasureLabel("MÔNG (CM)");
            txtHip = CreateMeasureTextBox();
            lblArm = CreateMeasureLabel("TAY (CM)");
            txtArm = CreateMeasureTextBox();
            lblThigh = CreateMeasureLabel("ĐÙI (CM)");
            txtThigh = CreateMeasureTextBox();
            pnlMeasurementsCard.Controls.AddRange(new Control[]
            {
                lblChest, txtChest, lblHip, txtHip,
                lblArm, txtArm, lblThigh, txtThigh
            });

            // 4. Panel danh sách hội viên dạng bảng Excel (hiển thị mặc định)
            pnlMemberListView = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = PTUITheme.BgDark,
                Padding = new Padding(0, 4, 0, 0)
            };

            lblListHeader = new Label
            {
                Dock = DockStyle.Top,
                Height = 28,
                Font = PTUITheme.FontSmallBold,
                ForeColor = PTUITheme.TextMuted,
                Text = "DANH SÁCH HỘI VIÊN PHỤ TRÁCH — Bấm vào một dòng bất kỳ để xem & cập nhật chỉ số InBody",
                TextAlign = ContentAlignment.MiddleLeft,
                AutoEllipsis = true,
                UseMnemonic = false
            };

            dgvMembersInBody = new DataGridView
            {
                Dock = DockStyle.Fill,
                AllowUserToAddRows = false,
                AllowUserToDeleteRows = false,
                AllowUserToResizeRows = false,
                AllowUserToOrderColumns = false,
                AutoGenerateColumns = false,
                AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.None,
                BackgroundColor = Color.FromArgb(20, 23, 30),
                BorderStyle = BorderStyle.FixedSingle,
                CellBorderStyle = DataGridViewCellBorderStyle.Single,
                ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.Single,
                ColumnHeadersHeight = 40,
                ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing,
                EnableHeadersVisualStyles = false,
                GridColor = Color.FromArgb(38, 45, 60),
                MultiSelect = false,
                ReadOnly = true,
                RowHeadersVisible = false,
                ScrollBars = ScrollBars.Both,
                SelectionMode = DataGridViewSelectionMode.FullRowSelect,
                ShowCellToolTips = true
            };
            dgvMembersInBody.RowTemplate.Height = 42;

            dgvMembersInBody.ColumnHeadersDefaultCellStyle = new DataGridViewCellStyle
            {
                BackColor = Color.FromArgb(14, 17, 23),
                ForeColor = PTUITheme.PrimaryLime,
                Font = new Font("Segoe UI", 8.25f, FontStyle.Bold),
                Alignment = DataGridViewContentAlignment.MiddleLeft,
                Padding = new Padding(6, 0, 4, 0),
                SelectionBackColor = Color.FromArgb(14, 17, 23),
                SelectionForeColor = PTUITheme.PrimaryLime,
                WrapMode = DataGridViewTriState.False
            };

            dgvMembersInBody.DefaultCellStyle = new DataGridViewCellStyle
            {
                BackColor = Color.FromArgb(20, 23, 30),
                ForeColor = PTUITheme.TextWhite,
                Font = new Font("Segoe UI", 9.25f, FontStyle.Regular),
                SelectionBackColor = Color.FromArgb(34, 44, 24),
                SelectionForeColor = PTUITheme.PrimaryLime,
                Padding = new Padding(6, 0, 4, 0),
                WrapMode = DataGridViewTriState.False
            };

            dgvMembersInBody.ColumnHeadersHeight = Math.Max(
                40,
                TextRenderer.MeasureText("CÂN NẶNG", dgvMembersInBody.ColumnHeadersDefaultCellStyle.Font).Height + 18);

            dgvMembersInBody.AlternatingRowsDefaultCellStyle = new DataGridViewCellStyle
            {
                BackColor = Color.FromArgb(24, 28, 37),
                ForeColor = PTUITheme.TextWhite,
                SelectionBackColor = Color.FromArgb(34, 44, 24),
                SelectionForeColor = PTUITheme.PrimaryLime
            };

            SetupExcelGridColumns();

            pnlMemberListView.Controls.Add(dgvMembersInBody);
            pnlMemberListView.Controls.Add(lblListHeader);

            // Add 2 chế độ vào pnlContent (sau pnlSearchBar có Dock=Top)
            pnlContent.Controls.Add(pnlDetailHost);
            pnlContent.Controls.Add(pnlMemberListView);
            pnlMemberListView.BringToFront();

            // 5. Dropdown gợi ý tìm kiếm đặt ở cấp cao nhất của UserControl (this.Controls)
            //    để LUÔN nổi trên mọi panel/DataGridView và hiện ngay lập tức khi gõ!
            lstSearchSuggestions = new ListBox
            {
                Visible = false,
                BackColor = Color.FromArgb(22, 26, 36),
                ForeColor = PTUITheme.TextWhite,
                BorderStyle = BorderStyle.FixedSingle,
                Font = new Font("Segoe UI", 9.5f, FontStyle.Regular),
                DrawMode = DrawMode.OwnerDrawFixed,
                ItemHeight = 34,
                IntegralHeight = false,
                TabStop = false
            };
            lstSearchSuggestions.DrawItem += LstSearchSuggestions_DrawItem;
            lstSearchSuggestions.MouseDown += (s, e) =>
            {
                int idx = lstSearchSuggestions.IndexFromPoint(e.Location);
                if (idx >= 0 && idx < _suggestionItems.Count)
                {
                    lstSearchSuggestions.SelectedIndex = idx;
                    ConfirmSuggestionSelection();
                }
            };
            lstSearchSuggestions.KeyDown += (s, e) =>
            {
                if (e.KeyCode == Keys.Enter)
                {
                    e.SuppressKeyPress = true;
                    ConfirmSuggestionSelection();
                }
                else if (e.KeyCode == Keys.Escape)
                {
                    HideSuggestions();
                    txtSearchMember.Focus();
                }
            };

            this.Controls.Add(lstSearchSuggestions);
            lstSearchSuggestions.BringToFront();
        }

        private void SetupExcelGridColumns()
        {
            dgvMembersInBody.Columns.Clear();

            // Kích thước chuẩn chịu Windows DPI 125%-150% và cell padding:
            // - Khi cửa sổ hẹp (1100x680): giữ đúng độ rộng tối thiểu an toàn + cuộn ngang ScrollBars.Both.
            // - Khi cửa sổ rộng / Maximize: cộng toàn bộ phần dư vào HỌ VÀ TÊN & GÓI TẬP để phủ kín 100% bề ngang.
            dgvMembersInBody.Columns.Add(new DataGridViewTextBoxColumn
            {
                Name = "colMemberCode",
                HeaderText = "MÃ HV",
                DataPropertyName = "MemberCode",
                Width = 96,
                MinimumWidth = 92,
                SortMode = DataGridViewColumnSortMode.NotSortable
            });
            dgvMembersInBody.Columns.Add(new DataGridViewTextBoxColumn
            {
                Name = "colFullName",
                HeaderText = "HỌ VÀ TÊN",
                DataPropertyName = "FullName",
                Width = 170,
                MinimumWidth = 170,
                SortMode = DataGridViewColumnSortMode.NotSortable
            });
            dgvMembersInBody.Columns.Add(new DataGridViewTextBoxColumn
            {
                Name = "colPhone",
                HeaderText = "SĐT",
                DataPropertyName = "Phone",
                Width = 136,
                MinimumWidth = 130,
                SortMode = DataGridViewColumnSortMode.NotSortable
            });
            dgvMembersInBody.Columns.Add(new DataGridViewTextBoxColumn
            {
                Name = "colPackage",
                HeaderText = "GÓI TẬP",
                DataPropertyName = "PackageName",
                Width = 140,
                MinimumWidth = 140,
                SortMode = DataGridViewColumnSortMode.NotSortable
            });
            dgvMembersInBody.Columns.Add(new DataGridViewTextBoxColumn
            {
                Name = "colWeight",
                HeaderText = "CÂN NẶNG",
                DataPropertyName = "WeightText",
                Width = 100,
                MinimumWidth = 100,
                SortMode = DataGridViewColumnSortMode.NotSortable
            });
            dgvMembersInBody.Columns.Add(new DataGridViewTextBoxColumn
            {
                Name = "colBodyFat",
                HeaderText = "MỠ (%)",
                DataPropertyName = "BodyFatText",
                Width = 86,
                MinimumWidth = 86,
                SortMode = DataGridViewColumnSortMode.NotSortable
            });
            dgvMembersInBody.Columns.Add(new DataGridViewTextBoxColumn
            {
                Name = "colMuscle",
                HeaderText = "CƠ (kg)",
                DataPropertyName = "MuscleText",
                Width = 86,
                MinimumWidth = 86,
                SortMode = DataGridViewColumnSortMode.NotSortable
            });
            dgvMembersInBody.Columns.Add(new DataGridViewTextBoxColumn
            {
                Name = "colBmi",
                HeaderText = "BMI",
                DataPropertyName = "BmiText",
                Width = 70,
                MinimumWidth = 70,
                SortMode = DataGridViewColumnSortMode.NotSortable
            });
            dgvMembersInBody.Columns.Add(new DataGridViewTextBoxColumn
            {
                Name = "colLastDate",
                HeaderText = "NGÀY ĐO",
                DataPropertyName = "LastDateText",
                Width = 115,
                MinimumWidth = 115,
                SortMode = DataGridViewColumnSortMode.NotSortable
            });

            var btnCol = new DataGridViewButtonColumn
            {
                Name = "colDetail",
                HeaderText = "CHI TIẾT",
                Text = "Xem InBody",
                UseColumnTextForButtonValue = true,
                Width = 120,
                MinimumWidth = 120,
                Resizable = DataGridViewTriState.False,
                FlatStyle = FlatStyle.Flat,
                SortMode = DataGridViewColumnSortMode.NotSortable
            };
            btnCol.HeaderCell.Style.Alignment = DataGridViewContentAlignment.MiddleCenter;
            btnCol.DefaultCellStyle.BackColor = PTUITheme.PrimaryLime;
            btnCol.DefaultCellStyle.ForeColor = Color.Black;
            btnCol.DefaultCellStyle.SelectionBackColor = PTUITheme.LimeHover;
            btnCol.DefaultCellStyle.SelectionForeColor = Color.Black;
            btnCol.DefaultCellStyle.Font = PTUITheme.FontSmallBold;
            btnCol.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter;
            btnCol.DefaultCellStyle.Padding = new Padding(4, 5, 4, 5);
            dgvMembersInBody.Columns.Add(btnCol);

            dgvMembersInBody.Resize += (s, e) => ResizeInBodyGridColumns();
            dgvMembersInBody.CellClick += (s, e) =>
            {
                if (e.RowIndex >= 0 && e.RowIndex < _gridProfiles.Count)
                {
                    OpenMemberDetail(_gridProfiles[e.RowIndex]);
                }
            };
        }

        private static int MeasureInBodyColumnWidth(
            string headerText,
            string sampleCellText,
            Font headerFont,
            Font cellFont,
            Padding headerPad,
            Padding cellPad,
            int minFloor,
            int extraBuffer = 20)
        {
            const TextFormatFlags flags = TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix;
            int headerW = TextRenderer.MeasureText(headerText, headerFont, Size.Empty, flags).Width + headerPad.Horizontal + extraBuffer;
            int cellW = string.IsNullOrEmpty(sampleCellText)
                ? 0
                : TextRenderer.MeasureText(sampleCellText, cellFont, Size.Empty, flags).Width + cellPad.Horizontal + extraBuffer;
            return Math.Max(minFloor, Math.Max(headerW, cellW));
        }

        private void ResizeInBodyGridColumns()
        {
            if (dgvMembersInBody == null || dgvMembersInBody.Columns.Count < 10)
                return;

            Font headerFont = dgvMembersInBody.ColumnHeadersDefaultCellStyle.Font ?? PTUITheme.FontSmallBold;
            Font cellFont = dgvMembersInBody.DefaultCellStyle.Font ?? PTUITheme.FontRegular;
            Padding headerPad = dgvMembersInBody.ColumnHeadersDefaultCellStyle.Padding;
            Padding cellPad = dgvMembersInBody.DefaultCellStyle.Padding;
            Padding btnPad = dgvMembersInBody.Columns["colDetail"].DefaultCellStyle.Padding;

            int baseCode = MeasureInBodyColumnWidth("MÃ HV", "HV0004", headerFont, cellFont, headerPad, cellPad, 96);
            int baseName = MeasureInBodyColumnWidth("HỌ VÀ TÊN", "Nguyễn Văn Hoàng", headerFont, cellFont, headerPad, cellPad, 170);
            int basePhone = MeasureInBodyColumnWidth("SĐT", "09123456789", headerFont, cellFont, headerPad, cellPad, 136);
            int basePackage = MeasureInBodyColumnWidth("GÓI TẬP", "Gói VIP 12 Tháng", headerFont, cellFont, headerPad, cellPad, 140);
            int baseWeight = MeasureInBodyColumnWidth("CÂN NẶNG", "120.5 kg", headerFont, cellFont, headerPad, cellPad, 100);
            int baseFat = MeasureInBodyColumnWidth("MỠ (%)", "35.5 %", headerFont, cellFont, headerPad, cellPad, 86);
            int baseMuscle = MeasureInBodyColumnWidth("CƠ (kg)", "65.5 kg", headerFont, cellFont, headerPad, cellPad, 86);
            int baseBmi = MeasureInBodyColumnWidth("BMI", "28.5", headerFont, cellFont, headerPad, cellPad, 70);
            int baseDate = MeasureInBodyColumnWidth("NGÀY ĐO", "28/12/2026", headerFont, cellFont, headerPad, cellPad, 115);
            int fixedDetail = MeasureInBodyColumnWidth("CHI TIẾT", "Xem InBody", headerFont, PTUITheme.FontSmallBold, headerPad, btnPad, 120, extraBuffer: 26);

            int totalBase = baseCode + baseName + basePhone + basePackage + baseWeight + baseFat + baseMuscle + baseBmi + baseDate + fixedDetail;

            int totalRowsH = dgvMembersInBody.ColumnHeadersHeight + dgvMembersInBody.Rows.Count * dgvMembersInBody.RowTemplate.Height + 4;
            bool needsVScroll = totalRowsH > dgvMembersInBody.ClientSize.Height;
            int availW = dgvMembersInBody.ClientSize.Width - (needsVScroll ? SystemInformation.VerticalScrollBarWidth : 0) - 2;

            int extra = Math.Max(0, availW - totalBase);
            int extraName = (int)Math.Round(extra * 0.65);
            int extraPackage = extra - extraName;

            SetInBodyColWidth("colMemberCode", baseCode, baseCode);
            SetInBodyColWidth("colFullName", baseName + extraName, baseName);
            SetInBodyColWidth("colPhone", basePhone, basePhone);
            SetInBodyColWidth("colPackage", basePackage + extraPackage, basePackage);
            SetInBodyColWidth("colWeight", baseWeight, baseWeight);
            SetInBodyColWidth("colBodyFat", baseFat, baseFat);
            SetInBodyColWidth("colMuscle", baseMuscle, baseMuscle);
            SetInBodyColWidth("colBmi", baseBmi, baseBmi);
            SetInBodyColWidth("colLastDate", baseDate, baseDate);
            SetInBodyColWidth("colDetail", fixedDetail, fixedDetail);
        }

        private void SetInBodyColWidth(string colName, int width, int minWidth)
        {
            var col = dgvMembersInBody.Columns[colName];
            if (col == null) return;
            int safeMin = Math.Max(40, minWidth);
            int safeWidth = Math.Max(safeMin, width);
            col.MinimumWidth = safeMin;
            col.Width = safeWidth;
        }

        private void UpdateListHeaderCaption()
        {
            if (lblListHeader == null || pnlMemberListView == null) return;

            string fullText;
            string compactText;

            if (_gridProfiles.Count > 0)
            {
                fullText = $"DANH SÁCH HỘI VIÊN PHỤ TRÁCH ({_gridProfiles.Count} hội viên) — Bấm vào một dòng bất kỳ để xem & cập nhật chỉ số InBody";
                compactText = $"HỘI VIÊN PHỤ TRÁCH ({_gridProfiles.Count}) — Bấm vào dòng để xem chỉ số InBody";
            }
            else if (_profiles.Count == 0)
            {
                fullText = "Hiện chưa có hội viên nào thuộc danh sách bạn phụ trách trong cơ sở dữ liệu.";
                compactText = "Chưa có hội viên nào thuộc danh sách phụ trách.";
            }
            else
            {
                string kw = _lastListKeyword.Trim();
                fullText = $"Không tìm thấy hội viên nào khớp với \"{kw}\".";
                compactText = fullText;
            }

            int availW = Math.Max(200, pnlMemberListView.ClientSize.Width - 8);
            int fullW = TextRenderer.MeasureText(fullText, lblListHeader.Font, Size.Empty, TextFormatFlags.NoPrefix).Width;
            lblListHeader.Text = fullW <= availW ? fullText : compactText;
            _headerToolTip.SetToolTip(lblListHeader, fullText);
        }

        private void WireEvents()
        {
            // Bắt trực tiếp chuỗi đang gõ dở từ Windows Vietnamese IME (WM_IME_COMPOSITION)
            // để gợi ý & lọc bảng hiện NGAY LẬP TỨC khi gõ từng ký tự mà không phải bấm Space hay click lại!
            _imeWatcher = new PTImeCompositionWatcher(txtSearchMember, liveText =>
            {
                if (_suppressSearchTextChanged) return;
                _liveSearchText = liveText;
                ApplyLiveSearch(_liveSearchText, isFromIme: true);
            });

            txtSearchMember.TextChanged += (s, e) =>
            {
                if (_suppressSearchTextChanged) return;
                _liveSearchText = txtSearchMember.Text;
                ApplyLiveSearch(_liveSearchText, isFromIme: false);
            };
            txtSearchMember.KeyUp += (s, e) =>
            {
                if (e.KeyCode != Keys.Up && e.KeyCode != Keys.Down && e.KeyCode != Keys.Enter && e.KeyCode != Keys.Escape)
                {
                    if (!_imeWatcher.IsComposing)
                    {
                        _liveSearchText = txtSearchMember.Text;
                        UpdateSuggestionsDropdown(_liveSearchText);
                    }
                }
            };
            txtSearchMember.Enter += (s, e) =>
            {
                string current = string.IsNullOrEmpty(_liveSearchText) ? txtSearchMember.Text : _liveSearchText;
                if (!string.IsNullOrWhiteSpace(current))
                    UpdateSuggestionsDropdown(current);
            };
            txtSearchMember.MouseDown += (s, e) =>
            {
                string current = string.IsNullOrEmpty(_liveSearchText) ? txtSearchMember.Text : _liveSearchText;
                if (!string.IsNullOrWhiteSpace(current))
                    UpdateSuggestionsDropdown(current);
            };
            txtSearchMember.Leave += (s, e) =>
            {
                if (!IsDisposed)
                {
                    BeginInvoke(new Action(() =>
                    {
                        if (!IsDisposed && !lstSearchSuggestions.Focused && !txtSearchMember.Focused)
                            HideSuggestions();
                    }));
                }
            };

            pnlSearchBar.Resize += (s, e) => PositionSearchControls();
            pnlMemberListView.Resize += (s, e) =>
            {
                UpdateListHeaderCaption();
                ResizeInBodyGridColumns();
            };
            pnlContent.Resize += (s, e) =>
            {
                Padding targetPad = pnlContent.ClientSize.Width < 960
                    ? new Padding(14, 10, 14, 14)
                    : new Padding(24, 14, 24, 20);
                if (pnlContent.Padding != targetPad)
                    pnlContent.Padding = targetPad;
                AdjustDetailLayoutHeights();
                UpdateListHeaderCaption();
                ResizeInBodyGridColumns();
            };
            this.Resize += (s, e) =>
            {
                PositionSearchControls();
                AdjustDetailLayoutHeights();
                UpdateListHeaderCaption();
                ResizeInBodyGridColumns();
            };

            pnlChart.Paint += PnlChart_Paint;
            pnlChart.Resize += (s, e) => pnlChart.Invalidate();
            pnlChart.MouseClick += (s, e) =>
            {
                foreach (var item in _chartLegendRects)
                {
                    if (item.Rect.Contains(e.Location))
                    {
                        if (!_selectedChartMetrics.Remove(item.Label))
                            _selectedChartMetrics.Add(item.Label);
                        pnlChart.Invalidate();
                        return;
                    }
                }
            };
            pnlChart.MouseMove += (s, e) =>
            {
                bool over = _chartLegendRects.Any(x => x.Rect.Contains(e.Location));
                pnlChart.Cursor = over ? Cursors.Hand : Cursors.Default;
            };

            pnlRecordsCard.Paint += PnlRecordsCard_Paint;
            pnlRecordsCard.Resize += (s, e) => pnlRecordsCard.Invalidate();

            pnlMeasurementsCard.Paint += PnlMeasurementsCard_Paint;
            pnlMeasurementsCard.Resize += (s, e) =>
            {
                RelayoutMeasurementsControls();
                pnlMeasurementsCard.Invalidate();
            };

            pnlMemberBanner.Paint += PnlMemberBanner_Paint;
            pnlMemberBanner.Resize += (s, e) => pnlMemberBanner.Invalidate();

            btnSaveMeasurement.MouseEnter += (s, e) => { btnSaveMeasurement.BackColor = PTUITheme.LimeHover; btnSaveMeasurement.Invalidate(); };
            btnSaveMeasurement.MouseLeave += (s, e) => { btnSaveMeasurement.BackColor = PTUITheme.PrimaryLime; btnSaveMeasurement.Invalidate(); };
            btnSaveMeasurement.Paint += (s, pe) =>
            {
                pe.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                Rectangle br = btnSaveMeasurement.ClientRectangle;
                using (SolidBrush sb = new SolidBrush(btnSaveMeasurement.BackColor))
                {
                    PTUITheme.FillRoundedRectangle(pe.Graphics, sb, br, 8);
                }
                TextRenderer.DrawText(pe.Graphics, btnSaveMeasurement.Text, btnSaveMeasurement.Font, br, Color.Black,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
            };
        }

        private void PositionSearchControls()
        {
            if (pnlSearchBar == null || txtSearchMember == null || btnSearchMember == null) return;

            int backW = btnBackToList.Visible ? (btnBackToList.Width + 12) : 0;
            int maxW = Math.Max(200, pnlSearchBar.ClientSize.Width - btnSearchMember.Width - backW - 18);
            txtSearchMember.Width = Math.Min(440, maxW);
            btnSearchMember.Location = new Point(txtSearchMember.Right + 10, 7);

            if (btnBackToList != null)
            {
                btnBackToList.Location = new Point(pnlSearchBar.ClientSize.Width - btnBackToList.Width, 7);
            }

            PositionSuggestionsPopup();
        }

        private void PositionSuggestionsPopup()
        {
            if (lstSearchSuggestions == null || txtSearchMember == null || !txtSearchMember.IsHandleCreated) return;

            int x = pnlContent.Left + pnlSearchBar.Left + txtSearchMember.Left;
            int y = pnlContent.Top + pnlSearchBar.Top + txtSearchMember.Bottom + 2;
            lstSearchSuggestions.Location = new Point(x, y);
            lstSearchSuggestions.Width = txtSearchMember.Width;
        }

        private void AdjustDetailLayoutHeights()
        {
            if (!_isDetailMode || pnlDetailHost == null || pnlChart == null || pnlBottomRow == null) return;

            int availH = pnlDetailHost.ClientSize.Height - (assistantBar?.Height ?? 0) - pnlMemberBanner.Height;
            int chartH = Math.Clamp(availH - 274, 240, 360);

            if (pnlChart.Height != chartH)
                pnlChart.Height = chartH;

            int finalBottomH = Math.Max(274, availH - chartH);
            if (pnlBottomRow.Height != finalBottomH)
                pnlBottomRow.Height = finalBottomH;

            RelayoutMeasurementsControls();
        }

        public void RefreshData(bool keepCurrentDetail = false)
        {
            int? prevMemberId = keepCurrentDetail ? _currentProfile?.MemberID : null;
            _profiles = _progressService.GetMemberPhysicalList(_ptId);

            if (prevMemberId.HasValue)
            {
                var refreshed = _profiles.FirstOrDefault(p => p.MemberID == prevMemberId.Value);
                if (refreshed != null)
                {
                    OpenMemberDetail(refreshed);
                    return;
                }
            }

            ShowMemberListView();
        }

        private void ShowMemberListView()
        {
            _isDetailMode = false;
            _currentProfile = null;
            HideSuggestions();

            pnlDetailHost.Visible = false;
            btnBackToList.Visible = false;

            pnlMemberListView.Visible = true;
            pnlMemberListView.BringToFront();

            RenderExcelList();
            PositionSearchControls();
        }

        private void OpenMemberDetail(PTMemberPhysicalDto profile)
        {
            _isDetailMode = true;
            _currentProfile = profile;
            HideSuggestions();

            pnlMemberListView.Visible = false;
            pnlDetailHost.Visible = true;
            pnlDetailHost.BringToFront();
            btnBackToList.Visible = true;

            LoadProfileToUI(profile);
            PositionSearchControls();
            AdjustDetailLayoutHeights();
            RelayoutMeasurementsControls();
        }

        private void RenderExcelList(string? overrideKeyword = null, bool isFromIme = false)
        {
            string kw = overrideKeyword ?? txtSearchMember.Text;
            _lastListKeyword = kw;
            _gridProfiles = FilterProfiles(kw);

            UpdateListHeaderCaption();

            var rows = _gridProfiles.Select(p => new
            {
                p.MemberCode,
                p.FullName,
                Phone = string.IsNullOrWhiteSpace(p.Phone) ? "--" : p.Phone,
                p.PackageName,
                WeightText = p.HasProgress && p.CurrentWeight > 0 ? $"{p.CurrentWeight:0.0} kg" : "--",
                BodyFatText = p.HasProgress && p.BodyFat > 0 ? $"{p.BodyFat:0.0}%" : "--",
                MuscleText = p.HasProgress && p.MuscleMass > 0 ? $"{p.MuscleMass:0.0} kg" : "--",
                BmiText = p.HasProgress && p.BMI > 0 ? $"{p.BMI:0.0}" : "--",
                LastDateText = p.LastRecordedDate.HasValue ? p.LastRecordedDate.Value.ToString("dd/MM/yyyy") : "Chưa đo"
            }).ToList();

            dgvMembersInBody.DataSource = rows;
            dgvMembersInBody.ClearSelection();
            ResizeInBodyGridColumns();

            // Khi đang gõ tiếng Việt qua IME, không gọi Focus()/SelectionStart để tránh ngắt chuỗi composition
            if (!isFromIme && txtSearchMember.Focused)
            {
                // Giữ nguyên trạng thái đang nhập tự nhiên
            }
        }

        private List<PTMemberPhysicalDto> FilterProfiles(string? rawKeyword)
        {
            string raw = (rawKeyword ?? string.Empty).Trim();
            if (string.IsNullOrEmpty(raw))
                return _profiles.ToList();

            string kwLower = raw.ToLowerInvariant();
            string kwNoSign = RemoveDiacritics(kwLower);
            string kwDigits = kwLower.Replace(".", "").Replace(" ", "").Replace("-", "");

            return _profiles.Where(p =>
            {
                string nameLower = p.FullName.ToLowerInvariant();
                string nameNoSign = RemoveDiacritics(nameLower);
                string phoneClean = p.Phone.Replace(".", "").Replace(" ", "").Replace("-", "");
                string codeLower = p.MemberCode.ToLowerInvariant();

                return nameLower.Contains(kwLower) ||
                       nameNoSign.Contains(kwNoSign) ||
                       (!string.IsNullOrEmpty(kwDigits) && phoneClean.Contains(kwDigits)) ||
                       codeLower.Contains(kwLower);
            }).ToList();
        }

        private static string RemoveDiacritics(string text)
        {
            if (string.IsNullOrEmpty(text)) return string.Empty;
            string normalized = text.Normalize(NormalizationForm.FormD);
            var sb = new StringBuilder(normalized.Length);
            foreach (char c in normalized)
            {
                if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark)
                    sb.Append(c);
            }
            return sb.ToString().Normalize(NormalizationForm.FormC).Replace('đ', 'd').Replace('Đ', 'D');
        }

        private void ApplyLiveSearch(string keyword, bool isFromIme)
        {
            if (_suppressSearchTextChanged) return;

            if (!_isDetailMode)
            {
                RenderExcelList(keyword, isFromIme);
            }

            UpdateSuggestionsDropdown(keyword);
        }

        private void UpdateSuggestionsDropdown(string? overrideKeyword = null)
        {
            if (_suppressSearchTextChanged) return;

            string kw = (overrideKeyword ?? txtSearchMember.Text).Trim();
            if (string.IsNullOrEmpty(kw))
            {
                HideSuggestions();
                return;
            }

            _suggestionItems = FilterProfiles(kw).Take(6).ToList();
            if (_suggestionItems.Count == 0)
            {
                HideSuggestions();
                return;
            }

            lstSearchSuggestions.BeginUpdate();
            lstSearchSuggestions.Items.Clear();
            foreach (var item in _suggestionItems)
            {
                lstSearchSuggestions.Items.Add(item);
            }
            lstSearchSuggestions.EndUpdate();

            PositionSuggestionsPopup();
            lstSearchSuggestions.Height = Math.Min(210, _suggestionItems.Count * lstSearchSuggestions.ItemHeight + 4);
            lstSearchSuggestions.Visible = true;
            lstSearchSuggestions.BringToFront();
        }

        private void LstSearchSuggestions_DrawItem(object? sender, DrawItemEventArgs e)
        {
            if (e.Index < 0 || e.Index >= _suggestionItems.Count) return;

            var item = _suggestionItems[e.Index];
            bool selected = (e.State & DrawItemState.Selected) == DrawItemState.Selected;

            using (var bg = new SolidBrush(selected ? Color.FromArgb(36, 46, 26) : Color.FromArgb(22, 26, 36)))
            {
                e.Graphics.FillRectangle(bg, e.Bounds);
            }

            string line = $"{item.MemberCode}  •  {item.FullName}  •  {(string.IsNullOrWhiteSpace(item.Phone) ? "--" : item.Phone)}";
            Rectangle textRect = new Rectangle(e.Bounds.X + 10, e.Bounds.Y, e.Bounds.Width - 20, e.Bounds.Height);
            TextRenderer.DrawText(
                e.Graphics,
                line,
                selected ? PTUITheme.FontBold : PTUITheme.FontRegular,
                textRect,
                selected ? PTUITheme.PrimaryLime : PTUITheme.TextWhite,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
        }

        private void ConfirmSuggestionSelection()
        {
            if (lstSearchSuggestions.SelectedIndex < 0 || lstSearchSuggestions.SelectedIndex >= _suggestionItems.Count)
                return;

            var selected = _suggestionItems[lstSearchSuggestions.SelectedIndex];
            _suppressSearchTextChanged = true;
            _liveSearchText = selected.FullName;
            txtSearchMember.Text = selected.FullName;
            _suppressSearchTextChanged = false;

            OpenMemberDetail(selected);
        }

        private void HideSuggestions()
        {
            if (lstSearchSuggestions != null)
            {
                lstSearchSuggestions.Visible = false;
                lstSearchSuggestions.ClearSelected();
            }
        }

        private void LoadProfileToUI(PTMemberPhysicalDto p)
        {
            _currentProfile = p;
            txtWeight.Text = p.CurrentWeight > 0 ? p.CurrentWeight.ToString("0.0") : "";
            txtHeight.Text = p.Height > 0 ? p.Height.ToString("0") : "";
            txtBodyFat.Text = p.BodyFat > 0 ? p.BodyFat.ToString("0.0") : "";
            txtMuscleMass.Text = p.MuscleMass > 0 ? p.MuscleMass.ToString("0.0") : "";
            txtWaist.Text = p.Waist > 0 ? p.Waist.ToString("0.0") : "";
            txtChest.Text = p.Chest > 0 ? p.Chest.ToString("0.0") : "";
            txtHip.Text = p.Hip > 0 ? p.Hip.ToString("0.0") : "";
            txtArm.Text = p.Arm > 0 ? p.Arm.ToString("0.0") : "";
            txtThigh.Text = p.Thigh > 0 ? p.Thigh.ToString("0.0") : "";
            txtMeasureNote.Text = string.Empty;

            pnlMemberBanner.Invalidate();
            pnlChart.Invalidate();
            pnlMeasurementsCard.Invalidate();
            pnlRecordsCard.Invalidate();
        }

        public void SelectMemberById(int memberId)
        {
            _profiles = _progressService.GetMemberPhysicalList(_ptId);
            var found = _profiles.FirstOrDefault(p => p.MemberID == memberId);
            if (found != null)
            {
                _suppressSearchTextChanged = true;
                txtSearchMember.Text = found.FullName;
                _suppressSearchTextChanged = false;
                OpenMemberDetail(found);
            }
            else
            {
                ShowMemberListView();
            }
        }

        public void SelectMemberByName(string memberName)
        {
            _profiles = _progressService.GetMemberPhysicalList(_ptId);
            var found = _profiles.FirstOrDefault(p =>
                p.FullName.Equals(memberName, StringComparison.OrdinalIgnoreCase) ||
                memberName.Contains(p.FullName, StringComparison.OrdinalIgnoreCase) ||
                p.FullName.Contains(memberName, StringComparison.OrdinalIgnoreCase));

            if (found != null)
            {
                _suppressSearchTextChanged = true;
                txtSearchMember.Text = found.FullName;
                _suppressSearchTextChanged = false;
                OpenMemberDetail(found);
            }
            else
            {
                ShowMemberListView();
            }
        }

        private void btnSearchMember_Click(object sender, EventArgs e)
        {
            HideSuggestions();
            string keyword = (_imeWatcher?.IsComposing == true ? _liveSearchText : txtSearchMember.Text).Trim();
            if (string.IsNullOrEmpty(keyword))
            {
                ShowMemberListView();
                return;
            }

            var matches = FilterProfiles(keyword);
            if (matches.Count == 1)
            {
                OpenMemberDetail(matches[0]);
            }
            else if (matches.Count > 1)
            {
                ShowMemberListView();
            }
            else
            {
                MessageBox.Show($"Không tìm thấy hội viên nào khớp với từ khóa \"{keyword}\"!",
                    "Không Tìm Thấy", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private void txtSearchMember_KeyDown(object sender, KeyEventArgs e)
        {
            if (lstSearchSuggestions.Visible && _suggestionItems.Count > 0)
            {
                if (e.KeyCode == Keys.Down)
                {
                    e.SuppressKeyPress = true;
                    int next = Math.Min(_suggestionItems.Count - 1, lstSearchSuggestions.SelectedIndex + 1);
                    lstSearchSuggestions.SelectedIndex = next;
                    return;
                }
                if (e.KeyCode == Keys.Up)
                {
                    e.SuppressKeyPress = true;
                    int prev = Math.Max(0, lstSearchSuggestions.SelectedIndex - 1);
                    lstSearchSuggestions.SelectedIndex = prev;
                    return;
                }
                if (e.KeyCode == Keys.Escape)
                {
                    e.SuppressKeyPress = true;
                    HideSuggestions();
                    return;
                }
                if (e.KeyCode == Keys.Enter && lstSearchSuggestions.SelectedIndex >= 0)
                {
                    e.SuppressKeyPress = true;
                    ConfirmSuggestionSelection();
                    return;
                }
            }

            if (e.KeyCode == Keys.Enter)
            {
                e.SuppressKeyPress = true;
                btnSearchMember_Click(sender, EventArgs.Empty);
            }
        }

        private void RelayoutMeasurementsControls()
        {
            if (pnlMeasurementsCard == null || lblMuscleMass == null) return;

            int cardW = pnlMeasurementsCard.ClientSize.Width;
            if (cardW < 180) return;

            int pad = 18;
            int gap = 14;
            int colW = Math.Max(105, (cardW - (pad * 2) - gap) / 2);

            int col1X = pad;
            int col2X = pad + colW + gap;

            // Row 1: Cân nặng & Chiều cao
            lblWeight.Location = new Point(col1X, 46);
            txtWeight.Location = new Point(col1X, 63);
            txtWeight.Size = new Size(colW, 25);

            lblHeight.Location = new Point(col2X, 46);
            txtHeight.Location = new Point(col2X, 63);
            txtHeight.Size = new Size(colW, 25);

            // Row 2: Tỷ lệ mỡ & Khối lượng cơ
            lblBodyFat.Location = new Point(col1X, 96);
            txtBodyFat.Location = new Point(col1X, 113);
            txtBodyFat.Size = new Size(colW, 25);

            lblMuscleMass.Location = new Point(col2X, 96);
            txtMuscleMass.Location = new Point(col2X, 113);
            txtMuscleMass.Size = new Size(colW, 25);

            // Row 3: Vòng eo, Ngực, Mông, Tay, Đùi, Ghi chú (chia 4 cột vì khung chiếm 100% chiều ngang)
            int cW = Math.Max(80, (cardW - (pad * 2) - 36) / 4);
            int c1 = pad;
            int c2 = pad + cW + 12;
            int c3 = pad + (cW + 12) * 2;
            int c4 = pad + (cW + 12) * 3;

            lblWeight.Location = new Point(c1, 46); txtWeight.Location = new Point(c1, 63); txtWeight.Size = new Size(cW, 25);
            lblHeight.Location = new Point(c2, 46); txtHeight.Location = new Point(c2, 63); txtHeight.Size = new Size(cW, 25);
            lblBodyFat.Location = new Point(c3, 46); txtBodyFat.Location = new Point(c3, 63); txtBodyFat.Size = new Size(cW, 25);
            lblMuscleMass.Location = new Point(c4, 46); txtMuscleMass.Location = new Point(c4, 63); txtMuscleMass.Size = new Size(cW, 25);

            lblChest.Location = new Point(c1, 96); txtChest.Location = new Point(c1, 113); txtChest.Size = new Size(cW, 25);
            lblWaist.Location = new Point(c2, 96); txtWaist.Location = new Point(c2, 113); txtWaist.Size = new Size(cW, 25);
            lblHip.Location = new Point(c3, 96); txtHip.Location = new Point(c3, 113); txtHip.Size = new Size(cW, 25);
            lblArm.Location = new Point(c4, 96); txtArm.Location = new Point(c4, 113); txtArm.Size = new Size(cW, 25);

            lblThigh.Location = new Point(c1, 146); txtThigh.Location = new Point(c1, 163); txtThigh.Size = new Size(cW, 25);
            lblMeasureNote.Location = new Point(c2, 146); txtMeasureNote.Location = new Point(c2, 163); txtMeasureNote.Size = new Size(cardW - c2 - pad, 25);

            // Row 4: Nút Lưu
            btnSaveMeasurement.Location = new Point(pad, 204);
            btnSaveMeasurement.Size = new Size(Math.Max(150, cardW - (pad * 2)), 38);
        }

        private static Color GetAvatarColor(int colorIndex)
        {
            int idx = Math.Abs(colorIndex) % AvatarPalette.Length;
            return AvatarPalette[idx];
        }

        private void PnlMemberBanner_Paint(object? sender, PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            Rectangle r = pnlMemberBanner.ClientRectangle;
            PTUITheme.DrawCard(g, new Rectangle(r.X, r.Y, r.Width - 1, r.Height - 1), radius: 10,
                customBg: Color.FromArgb(20, 24, 32), customBorder: Color.FromArgb(35, 42, 56));

            if (_currentProfile == null) return;

            Color avColor = GetAvatarColor(_currentProfile.ColorIndex);

            Rectangle avRect = new Rectangle(14, 12, 40, 40);
            using (SolidBrush b = new SolidBrush(Color.FromArgb(32, avColor.R, avColor.G, avColor.B)))
                PTUITheme.FillRoundedRectangle(g, b, avRect, 8);
            using (Pen p = new Pen(Color.FromArgb(80, avColor.R, avColor.G, avColor.B), 1.2f))
                PTUITheme.DrawRoundedRectangle(g, p, avRect, 8);
            TextRenderer.DrawText(g, _currentProfile.Initials, PTUITheme.FontBold, avRect, avColor,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);

            int dateBadgeW = r.Width < 760 ? 175 : 210;
            int textW = Math.Max(160, r.Width - 64 - dateBadgeW - 24);

            TextRenderer.DrawText(g, "HỒ SƠ THỂ CHẤT & KẾT QUẢ ĐO INBODY", PTUITheme.FontSmallBold,
                new Rectangle(64, 12, textW, 16), PTUITheme.TextMuted,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);

            string phoneDisp = string.IsNullOrWhiteSpace(_currentProfile.Phone) ? "--" : _currentProfile.Phone;
            string titleText = $"{_currentProfile.FullName} ({_currentProfile.MemberCode})  •  Gói: {_currentProfile.PackageName}  •  SĐT: {phoneDisp}";
            TextRenderer.DrawText(g, titleText, PTUITheme.FontBold,
                new Rectangle(64, 30, textW, 24), PTUITheme.TextWhite,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);

            Rectangle dateBadge = new Rectangle(r.Width - dateBadgeW - 14, 16, dateBadgeW, 30);
            PTUITheme.DrawCard(g, dateBadge, radius: 6, customBg: Color.FromArgb(28, 34, 46), customBorder: Color.FromArgb(45, 55, 75));
            string dateText = _currentProfile.LastRecordedDate.HasValue
                ? $"Đo gần nhất: {_currentProfile.LastRecordedDate.Value:dd/MM/yyyy}"
                : "Chưa có lần đo InBody";
            TextRenderer.DrawText(g, dateText, PTUITheme.FontSmallBold,
                new Rectangle(dateBadge.X + 6, dateBadge.Y, dateBadge.Width - 12, dateBadge.Height),
                PTUITheme.PrimaryLime,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
        }

        private void PnlChart_Paint(object? sender, PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            Rectangle r = pnlChart.ClientRectangle;
            PTUITheme.DrawCard(g, new Rectangle(r.X, r.Y, r.Width - 1, r.Height - 1), radius: 12);

            if (_currentProfile == null) return;

            int legTotalW = 315;
            int titleW = Math.Max(220, r.Width - legTotalW - 36);
            TextRenderer.DrawText(g, $"BIẾN THIÊN INBODY - {_currentProfile.FullName.ToUpper()}",
                PTUITheme.FontSection, new Rectangle(18, 12, titleW, 22), PTUITheme.TextWhite,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);

            TextRenderer.DrawText(g, "Đồng bộ trực tiếp với bảng Progresses của hội viên",
                PTUITheme.FontSmall, new Rectangle(18, 34, Math.Max(220, r.Width - 36), 18), PTUITheme.TextMuted,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);

            var seriesList = new (string Label, Color Color, Func<ProgressPointDto, decimal> Selector, DashStyle Dash)[]
            {
                ("Cân nặng", PTUITheme.PrimaryLime, x => x.Weight, DashStyle.Solid),
                ("Body Fat", PTUITheme.Cyan, x => x.BodyFat, DashStyle.Dash),
                ("Khối cơ", Color.FromArgb(250, 204, 21), x => x.MuscleMass, DashStyle.Dot),
                ("Ngực", Color.FromArgb(251, 146, 60), x => x.Chest, DashStyle.Solid),
                ("Eo", Color.FromArgb(168, 85, 247), x => x.Waist, DashStyle.Dash),
                ("Mông", Color.FromArgb(244, 114, 182), x => x.Hip, DashStyle.Dot),
                ("Tay", Color.FromArgb(56, 189, 248), x => x.Arm, DashStyle.Solid),
                ("Đùi", Color.FromArgb(45, 212, 191), x => x.Thigh, DashStyle.Dash)
            };

            _chartLegendRects.Clear();
            int legX = 18;
            int legY = 52;
            foreach (var s in seriesList)
            {
                if (legX + 86 > r.Width - 16) break;
                bool isSelected = _selectedChartMetrics.Contains(s.Label);
                var legRect = new Rectangle(legX, legY, 84, 20);
                _chartLegendRects.Add((legRect, s.Label));
                string prefix = isSelected ? "●" : "○";
                Color legColor = isSelected ? s.Color : PTUITheme.TextDarkMuted;
                TextRenderer.DrawText(g, $"{prefix} {s.Label}", PTUITheme.FontSmallBold, legRect, legColor,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
                legX += 84;
            }

            var validPoints = _currentProfile.History
                .Where(h => h.Weight > 0 || h.BodyFat > 0 || h.MuscleMass > 0 || h.Chest > 0 || h.Waist > 0 || h.Hip > 0 || h.Arm > 0 || h.Thigh > 0)
                .TakeLast(8)
                .ToList();

            if (validPoints.Count == 0)
            {
                Rectangle emptyRect = new Rectangle(20, 76, r.Width - 40, r.Height - 90);
                TextRenderer.DrawText(g, "Hội viên chưa có dữ liệu đo InBody. Hãy nhập chỉ số ở khung bên dưới để bắt đầu theo dõi.",
                    PTUITheme.FontRegular, emptyRect, PTUITheme.TextMuted,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
                return;
            }

            int chartLeft = 48;
            int chartRight = r.Width - 48;
            int chartTop = 80;
            int chartBottom = r.Height - 32;
            int chartHeight = Math.Max(40, chartBottom - chartTop);
            int count = validPoints.Count;

            using (Pen gridPen = new Pen(Color.FromArgb(28, 33, 44), 1))
            {
                for (int i = 0; i < 4; i++)
                {
                    int gy = chartTop + i * (chartHeight / 3);
                    g.DrawLine(gridPen, chartLeft, gy, chartRight, gy);
                }
            }

            int sIdx = 0;
            foreach (var s in seriesList)
            {
                if (!_selectedChartMetrics.Contains(s.Label)) { sIdx++; continue; }
                double[] vals = validPoints.Select(x => (double)s.Selector(x)).ToArray();
                if (!vals.Any(v => v > 0)) { sIdx++; continue; }

                double minV = vals.Min() - 2.0, maxV = vals.Max() + 2.0, rangeV = Math.Max(1.0, maxV - minV);
                Point[] pts = new Point[count];
                for (int i = 0; i < count; i++)
                {
                    int px = count == 1
                        ? (chartLeft + chartRight) / 2
                        : chartLeft + (int)Math.Round(i * (double)(chartRight - chartLeft) / (count - 1));
                    pts[i] = new Point(px, chartBottom - (int)Math.Round(((vals[i] - minV) / rangeV) * chartHeight));
                }

                if (count >= 2)
                {
                    using (Pen p = new Pen(s.Color, sIdx == 0 ? 2.5f : 1.8f) { DashStyle = s.Dash })
                        g.DrawLines(p, pts);
                }

                for (int i = 0; i < count; i++)
                {
                    if (vals[i] <= 0) continue;
                    Point pt = pts[i];
                    using (SolidBrush b = new SolidBrush(s.Color))
                        g.FillEllipse(b, pt.X - 4, pt.Y - 4, 8, 8);
                    int yOff = (sIdx % 2 == 0) ? -18 : 6;
                    TextRenderer.DrawText(g, $"{vals[i]:0.0}", PTUITheme.FontSmall,
                        new Rectangle(pt.X - 24, pt.Y + yOff, 48, 15), s.Color,
                        TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
                }
                sIdx++;
            }

            for (int i = 0; i < count; i++)
            {
                int px = count == 1
                    ? (chartLeft + chartRight) / 2
                    : chartLeft + (int)Math.Round(i * (double)(chartRight - chartLeft) / (count - 1));
                TextRenderer.DrawText(g, validPoints[i].RecordDate.ToString("dd/MM"), PTUITheme.FontSmall,
                    new Rectangle(px - 30, chartBottom + 6, 60, 18), PTUITheme.TextMuted,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
            }
        }

        private void PnlMeasurementsCard_Paint(object? sender, PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            Rectangle r = pnlMeasurementsCard.ClientRectangle;
            PTUITheme.DrawCard(g, new Rectangle(r.X, r.Y, r.Width - 1, r.Height - 1), radius: 12);

            int badgeW = r.Width < 380 ? 132 : 160;
            TextRenderer.DrawText(g, "Cập Nhật Chỉ Số Đo Mới", PTUITheme.FontSection,
                new Rectangle(18, 14, Math.Max(140, r.Width - badgeW - 36), 22), PTUITheme.PrimaryLime,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);

            if (_currentProfile != null)
            {
                string bmiBadgeText = _currentProfile.BMI > 0
                    ? $"BMI: {_currentProfile.BMI:0.0} ({_currentProfile.BmiStatus})"
                    : "BMI: Chưa đo";
                Rectangle bmiRect = new Rectangle(r.Width - badgeW - 14, 13, badgeW, 24);
                PTUITheme.DrawBadge(g, bmiBadgeText, bmiRect, PTUITheme.LimeDark, PTUITheme.PrimaryLime, PTUITheme.FontSmallBold, 12);
            }
        }

        private void PnlRecordsCard_Paint(object? sender, PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            Rectangle r = pnlRecordsCard.ClientRectangle;
            PTUITheme.DrawCard(g, new Rectangle(r.X, r.Y, r.Width - 1, r.Height - 1), radius: 12);

            int btnW = btnUpdatePR != null ? btnUpdatePR.Width + 24 : 134;
            TextRenderer.DrawText(g, "Kỷ Lục Mức Tạ Cá Nhân (PR – 1RM)", PTUITheme.FontSection,
                new Rectangle(18, 14, Math.Max(140, r.Width - btnW - 24), 22), PTUITheme.Cyan,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);

            string bench = _currentProfile?.BenchPressPR ?? "--";
            string squat = _currentProfile?.SquatPR ?? "--";
            string deadlift = _currentProfile?.DeadliftPR ?? "--";

            DrawPRRow(g, 18, 52, r.Width - 36, "Barbell Bench Press (Ngực)", bench);
            DrawPRRow(g, 18, 100, r.Width - 36, "Barbell Back Squat (Đùi Sau)", squat);
            DrawPRRow(g, 18, 148, r.Width - 36, "Conventional Deadlift (Lưng Xô)", deadlift);

            Rectangle noteBox = new Rectangle(18, 200, r.Width - 36, 42);
            PTUITheme.DrawCard(g, noteBox, radius: 8, customBg: Color.FromArgb(18, 22, 30), customBorder: Color.FromArgb(32, 40, 56));
            string noteText = string.IsNullOrWhiteSpace(_currentProfile?.Note)
                ? "Ghi chú gần nhất: Chưa có ghi chú."
                : $"Ghi chú gần nhất: {_currentProfile!.Note}";
            TextRenderer.DrawText(g, noteText, PTUITheme.FontSmall,
                new Rectangle(noteBox.X + 10, noteBox.Y + 4, noteBox.Width - 20, noteBox.Height - 8),
                PTUITheme.TextMuted,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
        }

        private void DrawPRRow(Graphics g, int x, int y, int width, string exerciseName, string weight)
        {
            Rectangle rowRect = new Rectangle(x, y, width, 40);
            PTUITheme.DrawCard(g, rowRect, radius: 8, customBg: Color.FromArgb(19, 23, 31), customBorder: Color.FromArgb(32, 38, 50));

            Rectangle nameRect = new Rectangle(rowRect.X + 12, rowRect.Y, Math.Max(80, rowRect.Width - 110), rowRect.Height);
            TextRenderer.DrawText(g, exerciseName, PTUITheme.FontBold, nameRect, PTUITheme.TextWhite,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);

            Rectangle weightRect = new Rectangle(rowRect.Right - 96, rowRect.Y, 84, rowRect.Height);
            TextRenderer.DrawText(g, weight, PTUITheme.FontBold, weightRect, PTUITheme.PrimaryLime,
                TextFormatFlags.Right | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
        }

        private static bool TryParseDecimal(string text, out decimal value)
        {
            string normalized = (text ?? string.Empty).Trim().Replace(',', '.');
            return decimal.TryParse(normalized, NumberStyles.Any, CultureInfo.InvariantCulture, out value);
        }

        private void btnSaveMeasurement_Click(object sender, EventArgs e)
        {
            if (_currentProfile == null)
            {
                MessageBox.Show("Vui lòng chọn một hội viên trước khi lưu chỉ số!",
                    "Chưa Chọn Hội Viên", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            if (!TryParseDecimal(txtWeight.Text, out decimal w) ||
                !TryParseDecimal(txtHeight.Text, out decimal h) ||
                !TryParseDecimal(txtBodyFat.Text, out decimal f))
            {
                MessageBox.Show("Vui lòng nhập đúng định dạng số cho Cân nặng, Chiều cao và Tỷ lệ mỡ!",
                    "Dữ Liệu Không Hợp Lệ", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            decimal muscle = 0m;
            if (!string.IsNullOrWhiteSpace(txtMuscleMass.Text) && !TryParseDecimal(txtMuscleMass.Text, out muscle))
            {
                MessageBox.Show("Khối lượng cơ phải là số hợp lệ (ví dụ: 34.5)!",
                    "Dữ Liệu Không Hợp Lệ", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            decimal waist = 0m, chest = 0m, hip = 0m, arm = 0m, thigh = 0m;
            if ((!string.IsNullOrWhiteSpace(txtWaist.Text) && !TryParseDecimal(txtWaist.Text, out waist)) ||
                (!string.IsNullOrWhiteSpace(txtChest.Text) && !TryParseDecimal(txtChest.Text, out chest)) ||
                (!string.IsNullOrWhiteSpace(txtHip.Text) && !TryParseDecimal(txtHip.Text, out hip)) ||
                (!string.IsNullOrWhiteSpace(txtArm.Text) && !TryParseDecimal(txtArm.Text, out arm)) ||
                (!string.IsNullOrWhiteSpace(txtThigh.Text) && !TryParseDecimal(txtThigh.Text, out thigh)))
            {
                MessageBox.Show("Các số đo vòng (Ngực, Eo, Mông, Tay, Đùi) phải là số hợp lệ!",
                    "Dữ Liệu Không Hợp Lệ", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            var res = _progressService.SaveNewMeasurement(new SaveProgressInputDto
            {
                MemberID = _currentProfile.MemberID,
                PTID = _ptId,
                Weight = w,
                Height = h,
                BodyFat = f,
                MuscleMass = muscle,
                Chest = chest,
                Waist = waist,
                Hip = hip,
                Arm = arm,
                Thigh = thigh,
                BenchPressPR = _currentProfile.BenchPressPR,
                SquatPR = _currentProfile.SquatPR,
                DeadliftPR = _currentProfile.DeadliftPR,
                Note = txtMeasureNote.Text.Trim()
            });

            if (!res.Success)
            {
                MessageBox.Show(res.Message, "Không Thể Lưu Chỉ Số", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            if (res.Data != null)
            {
                _profiles = _progressService.GetMemberPhysicalList(_ptId);
                LoadProfileToUI(res.Data);
            }

            MessageBox.Show(
                $"Đã lưu kết quả đo InBody mới cho hội viên {_currentProfile.FullName}!\n\n" +
                $"• Cân nặng: {w:0.0} kg\n" +
                $"• Body Fat: {f:0.0}%\n" +
                $"• Khối lượng cơ: {muscle:0.0} kg\n" +
                $"• BMI: {_currentProfile.BMI:0.0} ({_currentProfile.BmiStatus})",
                "Đã Đồng Bộ Vào Database", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }

        private void btnUpdatePR_Click(object sender, EventArgs e)
        {
            if (_currentProfile == null) return;

            using var dlg = new Form
            {
                Text = $"Cập Nhật Kỷ Lục PR (1RM) - {_currentProfile.FullName}",
                Size = new Size(420, 310),
                StartPosition = FormStartPosition.CenterParent,
                FormBorderStyle = FormBorderStyle.FixedDialog,
                MaximizeBox = false,
                MinimizeBox = false,
                BackColor = Color.FromArgb(18, 21, 28),
                ForeColor = Color.White
            };

            Label MakeLabel(string text, int y) => new Label
            {
                Text = text,
                Location = new Point(22, y),
                AutoSize = true,
                Font = PTUITheme.FontSmallBold,
                ForeColor = PTUITheme.TextMuted
            };

            TextBox MakeBox(string val, int y) => new TextBox
            {
                Text = val == "--" ? "" : val,
                PlaceholderText = "VD: 80 kg",
                Location = new Point(22, y),
                Width = 358,
                Font = new Font("Segoe UI", 10f),
                BackColor = Color.FromArgb(27, 31, 42),
                ForeColor = Color.White,
                BorderStyle = BorderStyle.FixedSingle
            };

            var txtBench = MakeBox(_currentProfile.BenchPressPR, 40);
            var txtSquat = MakeBox(_currentProfile.SquatPR, 102);
            var txtDeadlift = MakeBox(_currentProfile.DeadliftPR, 164);

            var btnSavePr = new Button
            {
                Text = "Lưu Kỷ Lục PR",
                Location = new Point(22, 214),
                Size = new Size(230, 38),
                FlatStyle = FlatStyle.Flat,
                BackColor = PTUITheme.PrimaryLime,
                ForeColor = Color.Black,
                Font = PTUITheme.FontBold,
                Cursor = Cursors.Hand,
                DialogResult = DialogResult.OK
            };
            btnSavePr.FlatAppearance.BorderSize = 0;

            var btnCancel = new Button
            {
                Text = "Hủy",
                Location = new Point(264, 214),
                Size = new Size(116, 38),
                FlatStyle = FlatStyle.Flat,
                BackColor = Color.FromArgb(30, 36, 48),
                ForeColor = Color.White,
                Font = PTUITheme.FontRegular,
                Cursor = Cursors.Hand,
                DialogResult = DialogResult.Cancel
            };
            btnCancel.FlatAppearance.BorderSize = 0;

            dlg.Controls.AddRange(new Control[]
            {
                MakeLabel("BARBELL BENCH PRESS (NGỰC)", 20), txtBench,
                MakeLabel("BARBELL BACK SQUAT (ĐÙI SAU)", 82), txtSquat,
                MakeLabel("CONVENTIONAL DEADLIFT (LƯNG XÔ)", 144), txtDeadlift,
                btnSavePr, btnCancel
            });
            dlg.AcceptButton = btnSavePr;
            dlg.CancelButton = btnCancel;

            if (dlg.ShowDialog(this) != DialogResult.OK) return;

            var res = _progressService.UpdatePersonalRecords(
                _currentProfile.MemberID,
                _ptId,
                txtBench.Text,
                txtSquat.Text,
                txtDeadlift.Text);

            if (!res.Success)
            {
                MessageBox.Show(res.Message, "Lỗi Cập Nhật PR", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            if (res.Data != null)
            {
                _profiles = _progressService.GetMemberPhysicalList(_ptId);
                LoadProfileToUI(res.Data);
            }

            MessageBox.Show(res.Message, "Thành Công", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
    }
}
