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
    public class ucMemberGroupClass : UserControl
    {
        private class BranchFilterItem
        {
            public string Text { get; set; } = "";
            public int? BranchID { get; set; }
            public override string ToString() => Text;
        }

        // State
        private List<GroupClassViewItem> _allClasses = new List<GroupClassViewItem>();
        private List<GroupClassViewItem> _filteredClasses = new List<GroupClassViewItem>();
        private List<ClassEnrollment> _myEnrollments = new List<ClassEnrollment>();
        private string _selectedType = "Tất cả";
        private GroupClassViewItem? _selectedClass = null;
        private int _memberBranchId = 1;

        // Top Stat Labels
        private Label lblOpenCount = null!;
        private Label lblMyCount = null!;
        private Label lblSlotsCount = null!;
        private Label lblBranchStat = null!;

        // Left: Available Classes
        private ComboBox cboBranchFilter = null!;
        private FlowLayoutPanel pnlTypeFilters = null!;
        private DataGridView dgvClasses = null!;

        // Right Top: Selected Class Detail & Register
        private Label lblDetailTitle = null!;
        private Label lblDetailBadge = null!;
        private Label lblDetailMeta = null!;
        private Label lblDetailDesc = null!;
        private TextBox txtEnrollNote = null!;
        private Button btnEnrollAction = null!;

        // Right Bottom: My Enrollments
        private DataGridView dgvMyEnrollments = null!;
        private Button btnCancelSelected = null!;

        public ucMemberGroupClass()
        {
            EnableDoubleBuffer(this);
            var curMember = MemberService.Instance.GetCurrentMember();
            _memberBranchId = curMember?.BranchID ?? 1;

            InitializeComponent();
            PopulateBranchFilter();
            LoadAllData();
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
            pnlRoot.RowStyles.Add(new RowStyle(SizeType.Absolute, (int)Math.Round(102f * scale)));
            pnlRoot.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));

            // Row 0: Stat Cards
            TableLayoutPanel pnlStats = CreateStatSummary(scale);
            pnlStats.Dock = DockStyle.Fill;
            pnlStats.Margin = new Padding(0, 0, 0, (int)(8 * scale));
            pnlRoot.Controls.Add(pnlStats, 0, 0);

            // Row 1: 2 Columns (Left 60% Class List, Right 40% Detail + My Enrollments)
            TableLayoutPanel pnlCols = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 2,
                RowCount = 1,
                Padding = new Padding(0),
                BackColor = UITheme.Background
            };
            pnlCols.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 60f));
            pnlCols.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 40f));
            pnlCols.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));

            RoundedPanel cardClasses = CreateClassListCard(scale);
            cardClasses.Dock = DockStyle.Fill;
            cardClasses.Margin = new Padding(0, 0, (int)(8 * scale), 0);

            // Right stacked panel (54% Detail & Register, 46% My Classes)
            TableLayoutPanel pnlRight = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 2,
                Margin = new Padding((int)(6 * scale), 0, 0, 0),
                BackColor = UITheme.Background
            };
            pnlRight.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            pnlRight.RowStyles.Add(new RowStyle(SizeType.Percent, 55f));
            pnlRight.RowStyles.Add(new RowStyle(SizeType.Percent, 45f));

            RoundedPanel cardDetail = CreateDetailCard(scale);
            cardDetail.Dock = DockStyle.Fill;
            cardDetail.Margin = new Padding(0, 0, 0, (int)(8 * scale));

            RoundedPanel cardMyClasses = CreateMyEnrollmentsCard(scale);
            cardMyClasses.Dock = DockStyle.Fill;
            cardMyClasses.Margin = new Padding(0);

            pnlRight.Controls.Add(cardDetail, 0, 0);
            pnlRight.Controls.Add(cardMyClasses, 0, 1);

            pnlCols.Controls.Add(cardClasses, 0, 0);
            pnlCols.Controls.Add(pnlRight, 1, 0);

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

            table.Controls.Add(CreateStatPill("LỚP ĐANG MỞ", "0 Lớp", UITheme.Primary, scale, out lblOpenCount), 0, 0);
            table.Controls.Add(CreateStatPill("LỚP ĐÃ ĐĂNG KÝ", "0 Lớp", UITheme.Success, scale, out lblMyCount), 1, 0);
            table.Controls.Add(CreateStatPill("CHỖ TRỐNG KHẢ DỤNG", "0 Chỗ", UITheme.Secondary, scale, out lblSlotsCount), 2, 0);
            table.Controls.Add(CreateStatPill("CHI NHÁNH ĐANG XEM", "Chi nhánh", UITheme.Warning, scale, out lblBranchStat), 3, 0);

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
                Font = new Font("Segoe UI", 12.5f, FontStyle.Bold),
                ForeColor = color,
                AutoSize = true,
                AutoEllipsis = true,
                MaximumSize = new Size((int)(240 * scale), (int)(28 * scale)),
                Margin = new Padding(0),
                UseMnemonic = false
            };

            flow.Controls.Add(lbl);
            flow.Controls.Add(outValLabel);
            card.Controls.Add(flow);
            return card;
        }

        private RoundedPanel CreateClassListCard(float scale)
        {
            RoundedPanel card = new RoundedPanel
            {
                CornerRadius = 12,
                BackColor = UITheme.CardBg,
                BorderColor = UITheme.Border,
                Padding = new Padding((int)(16 * scale), (int)(14 * scale), (int)(16 * scale), (int)(14 * scale))
            };

            // Top bar: Title left + Branch dropdown right
            Panel pnlTopBar = new Panel
            {
                Dock = DockStyle.Top,
                Height = (int)Math.Round(38f * scale)
            };

            Label lblTitle = new Label
            {
                Text = "DANH SÁCH LỚP TẬP NHÓM HIỆN CÓ",
                Font = UITheme.FontSection,
                ForeColor = UITheme.TextDark,
                Dock = DockStyle.Left,
                AutoSize = true,
                Padding = new Padding(0, (int)(5 * scale), 0, 0),
                UseMnemonic = false
            };

            FlowLayoutPanel pnlBranchWrap = new FlowLayoutPanel
            {
                Dock = DockStyle.Right,
                AutoSize = true,
                WrapContents = false,
                FlowDirection = FlowDirection.LeftToRight,
                BackColor = Color.Transparent
            };

            Label lblBr = new Label
            {
                Text = "Chi nhánh:",
                Font = UITheme.FontSmallBold,
                ForeColor = UITheme.TextMuted,
                AutoSize = true,
                Margin = new Padding(0, (int)(6 * scale), (int)(6 * scale), 0),
                UseMnemonic = false
            };

            cboBranchFilter = new ComboBox
            {
                DropDownStyle = ComboBoxStyle.DropDownList,
                Font = UITheme.FontSmallBold,
                Width = (int)Math.Round(185f * scale),
                Margin = new Padding(0, (int)(2 * scale), 0, 0)
            };
            cboBranchFilter.SelectedIndexChanged += (s, e) => LoadAllData();

            pnlBranchWrap.Controls.Add(lblBr);
            pnlBranchWrap.Controls.Add(cboBranchFilter);
            pnlTopBar.Controls.Add(lblTitle);
            pnlTopBar.Controls.Add(pnlBranchWrap);

            // Type Filter Pills
            pnlTypeFilters = new FlowLayoutPanel
            {
                Dock = DockStyle.Top,
                Height = (int)Math.Round(38f * scale),
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = false,
                Padding = new Padding(0, (int)(4 * scale), 0, (int)(4 * scale)),
                BackColor = Color.Transparent
            };

            string[] types = { "Tất cả", "Yoga", "Boxing", "Zumba", "Pilates" };
            foreach (var t in types)
            {
                Button btnType = new Button
                {
                    Text = t,
                    Font = UITheme.FontSmallBold,
                    Height = (int)Math.Round(28f * scale),
                    AutoSize = true,
                    Padding = new Padding((int)(10 * scale), 0, (int)(10 * scale), 0),
                    Margin = new Padding(0, 0, (int)(6 * scale), 0),
                    FlatStyle = FlatStyle.Flat,
                    Cursor = Cursors.Hand,
                    BackColor = t == _selectedType ? UITheme.Primary : Color.FromArgb(241, 245, 249),
                    ForeColor = t == _selectedType ? Color.White : UITheme.TextRegular,
                    UseMnemonic = false
                };
                btnType.FlatAppearance.BorderSize = 0;
                string capturedType = t;
                btnType.Click += (s, e) =>
                {
                    _selectedType = capturedType;
                    foreach (Control c in pnlTypeFilters.Controls)
                    {
                        if (c is Button b)
                        {
                            bool active = b.Text == _selectedType;
                            b.BackColor = active ? UITheme.Primary : Color.FromArgb(241, 245, 249);
                            b.ForeColor = active ? Color.White : UITheme.TextRegular;
                        }
                    }
                    ApplyFilterAndBindClasses();
                };
                pnlTypeFilters.Controls.Add(btnType);
            }

            // Classes DataGridView
            dgvClasses = new DataGridView { Dock = DockStyle.Fill, ReadOnly = true };
            UITheme.StyleDataGridView(dgvClasses);
            dgvClasses.RowTemplate.Height = (int)Math.Round(38f * scale);
            dgvClasses.ColumnHeadersHeight = (int)Math.Round(34f * scale);

            dgvClasses.Columns.Add(UITheme.CreateFillColumn("ClassName", "Tên lớp tập nhóm", 29f, 150));
            dgvClasses.Columns.Add(UITheme.CreateFillColumn("ClassType", "Bộ môn", 10f, 65));
            dgvClasses.Columns.Add(UITheme.CreateFillColumn("Schedule", "Lịch học", 23f, 125));
            dgvClasses.Columns.Add(UITheme.CreateFillColumn("PT", "HLV", 17f, 100));
            dgvClasses.Columns.Add(UITheme.CreateFillColumn("Capacity", "Sĩ số", 9f, 54));
            dgvClasses.Columns.Add(UITheme.CreateFillColumn("Status", "Trạng thái", 12f, 80));

            dgvClasses.CellFormatting += (s, e) =>
            {
                if (e.RowIndex < 0 || e.Value == null) return;
                string col = dgvClasses.Columns[e.ColumnIndex].Name;
                if (col == "Status")
                {
                    string val = e.Value.ToString() ?? "";
                    e.CellStyle.Font = UITheme.FontSmallBold;
                    if (val.Contains("Đã đăng ký"))
                        e.CellStyle.ForeColor = UITheme.Success;
                    else if (val.Contains("Đã đầy"))
                        e.CellStyle.ForeColor = UITheme.Danger;
                    else
                        e.CellStyle.ForeColor = UITheme.Primary;
                    e.CellStyle.SelectionForeColor = e.CellStyle.ForeColor;
                }
                else if (col == "ClassType")
                {
                    e.CellStyle.Font = UITheme.FontSmallBold;
                    e.CellStyle.ForeColor = UITheme.TextDark;
                }
            };

            dgvClasses.SelectionChanged += (s, e) =>
            {
                if (dgvClasses.SelectedRows.Count > 0)
                {
                    int idx = dgvClasses.SelectedRows[0].Index;
                    if (idx >= 0 && idx < _filteredClasses.Count)
                    {
                        UpdateSelectedClassDetail(_filteredClasses[idx]);
                    }
                }
            };

            card.Controls.Add(dgvClasses);
            card.Controls.Add(pnlTypeFilters);
            card.Controls.Add(pnlTopBar);

            return card;
        }

        private RoundedPanel CreateDetailCard(float scale)
        {
            RoundedPanel card = new RoundedPanel
            {
                CornerRadius = 12,
                BackColor = UITheme.CardBg,
                BorderColor = UITheme.Border,
                Padding = new Padding((int)(16 * scale), (int)(12 * scale), (int)(16 * scale), (int)(12 * scale))
            };

            // Header
            Panel pnlHead = new Panel { Dock = DockStyle.Top, Height = (int)Math.Round(28f * scale) };
            Label lblSection = new Label
            {
                Text = "THÔNG TIN LỚP & ĐĂNG KÝ",
                Font = UITheme.FontSection,
                ForeColor = UITheme.TextDark,
                Dock = DockStyle.Left,
                AutoSize = true,
                UseMnemonic = false
            };
            lblDetailBadge = new Label
            {
                Text = "YOGA",
                Font = UITheme.FontSmallBold,
                ForeColor = UITheme.Primary,
                BackColor = UITheme.PrimaryLight,
                Dock = DockStyle.Right,
                AutoSize = true,
                Padding = new Padding((int)(8 * scale), (int)(3 * scale), (int)(8 * scale), (int)(3 * scale)),
                TextAlign = ContentAlignment.MiddleCenter,
                UseMnemonic = false
            };
            pnlHead.Controls.Add(lblSection);
            pnlHead.Controls.Add(lblDetailBadge);

            // Body container
            Panel pnlBody = new Panel
            {
                Dock = DockStyle.Fill,
                Padding = new Padding(0, (int)(6 * scale), 0, (int)(6 * scale))
            };

            lblDetailTitle = new Label
            {
                Text = "Chọn một lớp tập nhóm bên trái",
                Font = new Font("Segoe UI", 11f, FontStyle.Bold),
                ForeColor = UITheme.Primary,
                Dock = DockStyle.Top,
                Height = (int)Math.Round(26f * scale),
                AutoEllipsis = true,
                UseMnemonic = false
            };

            lblDetailMeta = new Label
            {
                Text = "Chi nhánh: --\nPhòng: --  |  HLV: --\nLịch học: --  |  Sĩ số: --",
                Font = UITheme.FontSmall,
                ForeColor = UITheme.TextRegular,
                Dock = DockStyle.Top,
                Height = (int)Math.Round(60f * scale),
                UseMnemonic = false
            };

            lblDetailDesc = new Label
            {
                Text = "",
                Font = UITheme.FontSmall,
                ForeColor = UITheme.TextMuted,
                Dock = DockStyle.Top,
                Height = (int)Math.Round(40f * scale),
                AutoEllipsis = true,
                UseMnemonic = false
            };

            Label lblNote = new Label
            {
                Text = "Ghi chú đăng ký (tùy chọn):",
                Font = UITheme.FontSmallBold,
                ForeColor = UITheme.TextDark,
                Dock = DockStyle.Top,
                Height = (int)Math.Round(20f * scale),
                UseMnemonic = false
            };

            txtEnrollNote = new TextBox
            {
                Dock = DockStyle.Top,
                Font = UITheme.FontRegular,
                MaxLength = 255,
                PlaceholderText = "Ví dụ: Người mới bắt đầu, muốn tập trung giãn cơ..."
            };

            pnlBody.Controls.Add(txtEnrollNote);
            pnlBody.Controls.Add(lblNote);
            pnlBody.Controls.Add(lblDetailDesc);
            pnlBody.Controls.Add(lblDetailMeta);
            pnlBody.Controls.Add(lblDetailTitle);

            // Action Button (Dock Bottom)
            btnEnrollAction = new Button
            {
                Text = "ĐĂNG KÝ THAM GIA LỚP NÀY",
                Font = UITheme.FontBold,
                Dock = DockStyle.Bottom,
                Height = (int)Math.Round(38f * scale),
                BackColor = UITheme.Primary,
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Cursor = Cursors.Hand,
                UseMnemonic = false
            };
            btnEnrollAction.FlatAppearance.BorderSize = 0;
            btnEnrollAction.Click += BtnEnrollAction_Click;

            card.Controls.Add(pnlBody);
            card.Controls.Add(btnEnrollAction);
            card.Controls.Add(pnlHead);

            return card;
        }

        private RoundedPanel CreateMyEnrollmentsCard(float scale)
        {
            RoundedPanel card = new RoundedPanel
            {
                CornerRadius = 12,
                BackColor = UITheme.CardBg,
                BorderColor = UITheme.Border,
                Padding = new Padding((int)(16 * scale), (int)(12 * scale), (int)(16 * scale), (int)(12 * scale))
            };

            Panel pnlHead = new Panel
            {
                Dock = DockStyle.Top,
                Height = (int)Math.Round(32f * scale)
            };

            Label lblTitle = new Label
            {
                Text = "LỚP TẬP NHÓM CỦA TÔI",
                Font = UITheme.FontSection,
                ForeColor = UITheme.TextDark,
                Dock = DockStyle.Left,
                AutoSize = true,
                Padding = new Padding(0, (int)(3 * scale), 0, 0),
                UseMnemonic = false
            };

            btnCancelSelected = new Button
            {
                Text = "Hủy đăng ký",
                Font = UITheme.FontSmallBold,
                Dock = DockStyle.Right,
                Width = (int)Math.Round(102f * scale),
                Height = (int)Math.Round(26f * scale),
                BackColor = UITheme.DangerLight,
                ForeColor = UITheme.Danger,
                FlatStyle = FlatStyle.Flat,
                Cursor = Cursors.Hand,
                UseMnemonic = false
            };
            btnCancelSelected.FlatAppearance.BorderSize = 0;
            btnCancelSelected.Click += BtnCancelSelected_Click;

            pnlHead.Controls.Add(lblTitle);
            pnlHead.Controls.Add(btnCancelSelected);

            dgvMyEnrollments = new DataGridView { Dock = DockStyle.Fill, ReadOnly = true };
            UITheme.StyleDataGridView(dgvMyEnrollments);
            dgvMyEnrollments.RowTemplate.Height = (int)Math.Round(34f * scale);
            dgvMyEnrollments.ColumnHeadersHeight = (int)Math.Round(32f * scale);

            dgvMyEnrollments.Columns.Add(UITheme.CreateFillColumn("Class", "Tên lớp", 40f, 120));
            dgvMyEnrollments.Columns.Add(UITheme.CreateFillColumn("Date", "Ngày ĐK", 22f, 75));
            dgvMyEnrollments.Columns.Add(UITheme.CreateFillColumn("Branch", "Chi nhánh", 20f, 75));
            dgvMyEnrollments.Columns.Add(UITheme.CreateFillColumn("Status", "Trạng thái", 18f, 72));

            dgvMyEnrollments.CellFormatting += (s, e) =>
            {
                if (e.RowIndex < 0 || e.Value == null) return;
                if (dgvMyEnrollments.Columns[e.ColumnIndex].Name == "Status")
                {
                    string st = e.Value.ToString() ?? "";
                    e.CellStyle.Font = UITheme.FontSmallBold;
                    if (st == "Đã đăng ký") e.CellStyle.ForeColor = UITheme.Success;
                    else if (st == "Đã hủy") e.CellStyle.ForeColor = UITheme.Danger;
                    else e.CellStyle.ForeColor = UITheme.Warning;
                }
            };

            card.Controls.Add(dgvMyEnrollments);
            card.Controls.Add(pnlHead);

            return card;
        }

        private void PopulateBranchFilter()
        {
            cboBranchFilter.Items.Clear();
            var branches = MemberService.Instance.GetAllBranches();
            cboBranchFilter.Items.Add(new BranchFilterItem { Text = "Tất cả chi nhánh", BranchID = null });

            int defaultIdx = 0;
            for (int i = 0; i < branches.Count; i++)
            {
                var b = branches[i];
                cboBranchFilter.Items.Add(new BranchFilterItem { Text = b.BranchName, BranchID = b.BranchID });
                if (b.BranchID == _memberBranchId)
                {
                    defaultIdx = i + 1;
                }
            }

            if (cboBranchFilter.Items.Count > 0)
            {
                cboBranchFilter.SelectedIndex = defaultIdx;
            }
        }

        private void LoadAllData()
        {
            var selectedBranch = cboBranchFilter.SelectedItem as BranchFilterItem;
            int? branchId = selectedBranch?.BranchID;

            _allClasses = MemberService.Instance.GetGroupClasses(branchId);
            _myEnrollments = MemberService.Instance.GetMyClassEnrollments();

            // Update stat cards
            int openCount = _allClasses.Count;
            int myActiveCount = _myEnrollments
                .Where(e => e.AttendanceStatus != "Cancelled")
                .Select(e => e.ClassID)
                .Distinct()
                .Count();
            int totalSlotsLeft = _allClasses.Sum(c => c.SlotsLeft);

            lblOpenCount.Text = $"{openCount} Lớp";
            lblMyCount.Text = $"{myActiveCount} Lớp";
            lblSlotsCount.Text = $"{totalSlotsLeft} Chỗ";
            lblBranchStat.Text = selectedBranch?.Text ?? "Tất cả chi nhánh";

            ApplyFilterAndBindClasses();
            BindMyEnrollments();
        }

        private void ApplyFilterAndBindClasses()
        {
            int? keepClassId = _selectedClass?.ClassID;

            _filteredClasses = _selectedType == "Tất cả"
                ? _allClasses.ToList()
                : _allClasses.Where(c => string.Equals(c.ClassType, _selectedType, StringComparison.OrdinalIgnoreCase)).ToList();

            dgvClasses.Rows.Clear();
            foreach (var c in _filteredClasses)
            {
                string statusText = c.IsEnrolledByMe
                    ? "Đã đăng ký"
                    : (c.IsFull ? "Đã đầy" : "Còn chỗ");

                string compactDay = c.DayOfWeek.Replace("Thứ ", "T").Replace(" - ", ",");
                dgvClasses.Rows.Add(
                    c.ClassName,
                    c.ClassType,
                    $"{compactDay} | {c.TimeDisplay}",
                    c.PTName,
                    $"{c.EnrolledCount}/{c.MaxCapacity}",
                    statusText
                );
            }

            if (_filteredClasses.Count > 0)
            {
                int selectIdx = keepClassId.HasValue
                    ? _filteredClasses.FindIndex(c => c.ClassID == keepClassId.Value)
                    : 0;
                if (selectIdx < 0) selectIdx = 0;

                dgvClasses.ClearSelection();
                dgvClasses.Rows[selectIdx].Selected = true;
                UpdateSelectedClassDetail(_filteredClasses[selectIdx]);
            }
            else
            {
                _selectedClass = null;
                lblDetailTitle.Text = "Không có lớp tập nhóm phù hợp";
                lblDetailBadge.Text = "--";
                lblDetailMeta.Text = "Vui lòng chọn bộ môn hoặc chi nhánh khác.";
                lblDetailDesc.Text = "";
                btnEnrollAction.Enabled = false;
                btnEnrollAction.Text = "KHÔNG CÓ LỚP ĐỂ ĐĂNG KÝ";
                btnEnrollAction.BackColor = Color.FromArgb(148, 163, 184);
            }
        }

        private void UpdateSelectedClassDetail(GroupClassViewItem cls)
        {
            _selectedClass = cls;
            lblDetailTitle.Text = cls.ClassName;
            lblDetailBadge.Text = cls.ClassType.ToUpper();
            lblDetailMeta.Text =
                $"Chi nhánh: {cls.BranchName}  •  Phòng: {cls.RoomName}\n" +
                $"HLV phụ trách: {cls.PTName}\n" +
                $"Lịch tập: {cls.DayOfWeek} ({cls.TimeDisplay})  •  Sĩ số: {cls.EnrolledCount}/{cls.MaxCapacity} (còn {cls.SlotsLeft} chỗ)";
            lblDetailDesc.Text = string.IsNullOrWhiteSpace(cls.Description)
                ? "Lớp tập nhóm chuẩn quốc tế tại Titan Fitness Club."
                : cls.Description;

            if (cls.IsEnrolledByMe)
            {
                btnEnrollAction.Enabled = true;
                btnEnrollAction.Text = "HỦY ĐĂNG KÝ LỚP NÀY";
                btnEnrollAction.BackColor = UITheme.Danger;
                txtEnrollNote.Enabled = false;
            }
            else if (cls.IsFull)
            {
                btnEnrollAction.Enabled = false;
                btnEnrollAction.Text = "LỚP ĐÃ ĐỦ SĨ SỐ";
                btnEnrollAction.BackColor = Color.FromArgb(148, 163, 184);
                txtEnrollNote.Enabled = false;
            }
            else
            {
                btnEnrollAction.Enabled = true;
                btnEnrollAction.Text = "ĐĂNG KÝ THAM GIA LỚP NÀY";
                btnEnrollAction.BackColor = UITheme.Primary;
                txtEnrollNote.Enabled = true;
            }
        }

        private void BindMyEnrollments()
        {
            dgvMyEnrollments.Rows.Clear();

            if (_myEnrollments.Count == 0)
            {
                dgvMyEnrollments.Rows.Add("Chưa đăng ký lớp nào", "--", "--", "--");
                btnCancelSelected.Enabled = false;
                return;
            }

            foreach (var e in _myEnrollments)
            {
                string statusDisplay = e.AttendanceStatus switch
                {
                    "Attended" => "Đã đăng ký",
                    "Cancelled" => "Đã hủy",
                    "Absent" => "Vắng mặt",
                    _ => e.AttendanceStatus
                };

                dgvMyEnrollments.Rows.Add(
                    e.Class?.ClassName ?? $"Lớp #{e.ClassID}",
                    e.EnrollmentDate.ToString("dd/MM/yyyy"),
                    e.Class?.Branch?.BranchName ?? "--",
                    statusDisplay
                );
            }

            btnCancelSelected.Enabled = _myEnrollments.Any(e => e.AttendanceStatus != "Cancelled");
        }

        private void BtnEnrollAction_Click(object? sender, EventArgs e)
        {
            if (_selectedClass == null) return;

            if (_selectedClass.IsEnrolledByMe && _selectedClass.MyActiveEnrollmentID.HasValue)
            {
                var confirm = MessageBox.Show(
                    $"Bạn có chắc chắn muốn hủy đăng ký lớp \"{_selectedClass.ClassName}\"?",
                    "Xác nhận hủy đăng ký",
                    MessageBoxButtons.YesNo,
                    MessageBoxIcon.Question);

                if (confirm != DialogResult.Yes) return;

                if (MemberService.Instance.CancelClassEnrollment(_selectedClass.MyActiveEnrollmentID.Value, out string cancelMsg))
                {
                    MessageBox.Show(cancelMsg, "Thông báo", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    LoadAllData();
                }
                else
                {
                    MessageBox.Show(cancelMsg, "Không thể hủy", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
                return;
            }

            if (MemberService.Instance.EnrollGroupClass(_selectedClass.ClassID, txtEnrollNote.Text, out string msg))
            {
                txtEnrollNote.Clear();
                MessageBox.Show(msg, "Đăng ký thành công", MessageBoxButtons.OK, MessageBoxIcon.Information);
                LoadAllData();
            }
            else
            {
                MessageBox.Show(msg, "Thông báo", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private void BtnCancelSelected_Click(object? sender, EventArgs e)
        {
            if (_myEnrollments.Count == 0 || dgvMyEnrollments.SelectedRows.Count == 0)
            {
                MessageBox.Show("Vui lòng chọn một lớp đã đăng ký trong bảng \"Lớp tập nhóm của tôi\".", "Thông báo", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            int idx = dgvMyEnrollments.SelectedRows[0].Index;
            if (idx < 0 || idx >= _myEnrollments.Count) return;

            var target = _myEnrollments[idx];
            if (target.AttendanceStatus == "Cancelled")
            {
                MessageBox.Show("Lượt đăng ký này đã được hủy trước đó.", "Thông báo", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            var confirm = MessageBox.Show(
                $"Bạn có chắc muốn hủy đăng ký lớp \"{target.Class?.ClassName}\"?",
                "Xác nhận hủy lớp",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Question);

            if (confirm != DialogResult.Yes) return;

            if (MemberService.Instance.CancelClassEnrollment(target.EnrollmentID, out string msg))
            {
                MessageBox.Show(msg, "Thông báo", MessageBoxButtons.OK, MessageBoxIcon.Information);
                LoadAllData();
            }
            else
            {
                MessageBox.Show(msg, "Lỗi", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }
    }
}
