using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;
using QuanLyGym.BLL.Services;

namespace QuanLyGym.UI.Forms.Admin.Views
{
    public class ucAdminNotification : UserControl
    {
        private readonly Color _bgDark = Color.FromArgb(244, 246, 250);    // Light canvas
        private readonly Color _cardDark = Color.White;                      // White card
        private readonly Color _inputDark = Color.White;                     // White input
        private readonly Color _headerDark = Color.FromArgb(248, 250, 252);  // Slate 50
        private readonly Color _borderDark = Color.FromArgb(226, 232, 240);  // Slate 200
        private readonly Color _inputBorder = Color.FromArgb(203, 213, 225); // Slate 300
        private readonly Color _orange = Color.FromArgb(249, 115, 22);       // Orange 500
        private readonly Color _danger = Color.FromArgb(220, 38, 38);        // Red 600
        private readonly Color _textMain = Color.FromArgb(15, 23, 42);       // Slate 900
        private readonly Color _textLabel = Color.FromArgb(51, 65, 85);      // Slate 700
        private readonly Color _textSub = Color.FromArgb(100, 116, 139);     // Slate 500

        private TextBox _txtTitle = null!;
        private TextBox _txtContent = null!;
        private Label _lblCharCount = null!;
        private ComboBox _cboType = null!;
        private ComboBox _cboTargetRole = null!;
        private ComboBox _cboBranch = null!;
        private ComboBox _cboAccount = null!;
        private Button _btnSend = null!;
        private Button _btnReset = null!;
        private TextBox _txtSearch = null!;
        private ComboBox _cboFilterType = null!;
        private ComboBox _cboFilterRole = null!;
        private Button _btnDelete = null!;
        private DataGridView _dgvHistory = null!;
        private System.Collections.Generic.List<NotificationViewItem> _recentItems = new();
        private const string AccountPlaceholder = "Không chọn (Nhập mã HV: HV00001...)";

        private sealed class ComboItem
        {
            public int? Value { get; set; }
            public string Text { get; set; } = string.Empty;
            public override string ToString() => Text;
        }

        private sealed class StringComboItem
        {
            public string Value { get; set; } = string.Empty;
            public string Text { get; set; } = string.Empty;
            public override string ToString() => Text;
        }

        public ucAdminNotification()
        {
            InitializeUI();
            LoadLookupData();
            ReloadHistory();
        }

        private void InitializeUI()
        {
            BackColor = _bgDark;
            Padding = new Padding(24, 20, 24, 20);
            Font = new Font("Segoe UI", 9.5f);

            var lblHeader = new Label
            {
                Text = "GỬI THÔNG BÁO HỆ THỐNG",
                Font = new Font("Segoe UI", 16f, FontStyle.Bold),
                ForeColor = _textMain,
                Dock = DockStyle.Top,
                Height = 42
            };

            // 1. Card soạn & gửi thông báo
            var pnlCompose = new Panel
            {
                Dock = DockStyle.Top,
                Height = 310,
                BackColor = _cardDark,
                Padding = new Padding(20, 18, 20, 16)
            };
            pnlCompose.Paint += (s, e) =>
            {
                using var pen = new Pen(_borderDark, 1);
                e.Graphics.DrawRectangle(pen, 0, 0, pnlCompose.Width - 1, pnlCompose.Height - 1);
            };

            var tbl = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 4,
                RowCount = 5,
                BackColor = Color.Transparent
            };
            tbl.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 130));
            tbl.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
            tbl.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 150));
            tbl.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));

            tbl.RowStyles.Add(new RowStyle(SizeType.Absolute, 40));
            tbl.RowStyles.Add(new RowStyle(SizeType.Absolute, 40));
            tbl.RowStyles.Add(new RowStyle(SizeType.Absolute, 40));
            tbl.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            tbl.RowStyles.Add(new RowStyle(SizeType.Absolute, 46));

            // Row 0: Tiêu đề
            tbl.Controls.Add(MakeRequiredLabel("Tiêu đề", true), 0, 0);
            _txtTitle = new TextBox
            {
                Dock = DockStyle.Fill,
                MaxLength = 150,
                BackColor = _inputDark,
                ForeColor = _textMain,
                BorderStyle = BorderStyle.FixedSingle,
                Font = new Font("Segoe UI", 10f),
                Margin = new Padding(0, 5, 0, 5)
            };
            tbl.Controls.Add(_txtTitle, 1, 0);
            tbl.SetColumnSpan(_txtTitle, 3);

            // Row 1: Loại thông báo + Đối tượng nhận
            tbl.Controls.Add(MakeLabel("Loại thông báo:"), 0, 1);
            _cboType = MakeComboBox();
            _cboType.Items.AddRange(new object[]
            {
                new StringComboItem { Value = "System", Text = "System (Hệ thống)" },
                new StringComboItem { Value = "Promotion", Text = "Promotion (Khuyến mãi)" },
                new StringComboItem { Value = "Reminder", Text = "Reminder (Nhắc nhở)" },
                new StringComboItem { Value = "Maintenance", Text = "Maintenance (Bảo trì)" }
            });
            _cboType.SelectedIndex = 0;
            tbl.Controls.Add(_cboType, 1, 1);

            tbl.Controls.Add(MakeLabel("Đối tượng nhận:"), 2, 1);
            _cboTargetRole = MakeComboBox();
            _cboTargetRole.Items.AddRange(new object[]
            {
                new StringComboItem { Value = "All", Text = "All (Tất cả)" },
                new StringComboItem { Value = "Member", Text = "Member (Hội viên)" },
                new StringComboItem { Value = "PT", Text = "PT (Huấn luyện viên)" },
                new StringComboItem { Value = "Admin", Text = "Admin (Quản trị viên)" }
            });
            _cboTargetRole.SelectedIndex = 0;
            tbl.Controls.Add(_cboTargetRole, 3, 1);

            // Row 2: Chi nhánh + Cá nhân
            tbl.Controls.Add(MakeLabel("Chi nhánh:"), 0, 2);
            _cboBranch = MakeComboBox();
            tbl.Controls.Add(_cboBranch, 1, 2);

            tbl.Controls.Add(MakeLabel("Gửi cá nhân (Mã HV):"), 2, 2);
            _cboAccount = new ComboBox
            {
                Dock = DockStyle.Fill,
                DropDownStyle = ComboBoxStyle.DropDown,
                AutoCompleteMode = AutoCompleteMode.SuggestAppend,
                AutoCompleteSource = AutoCompleteSource.ListItems,
                BackColor = _inputDark,
                ForeColor = _textMain,
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 10f),
                Margin = new Padding(0, 6, 14, 6)
            };
            _cboAccount.SelectedIndexChanged += (s, e) => UpdateTargetControlsState();
            _cboAccount.TextChanged += (s, e) => UpdateTargetControlsState();
            tbl.Controls.Add(_cboAccount, 3, 2);

            // Row 3: Nội dung
            tbl.Controls.Add(MakeRequiredLabel("Nội dung", true), 0, 3);
            _txtContent = new TextBox
            {
                Dock = DockStyle.Fill,
                Multiline = true,
                MaxLength = 500,
                ScrollBars = ScrollBars.Vertical,
                BackColor = _inputDark,
                ForeColor = _textMain,
                BorderStyle = BorderStyle.FixedSingle,
                Font = new Font("Segoe UI", 10f),
                Margin = new Padding(0, 5, 0, 4)
            };
            _txtContent.TextChanged += (s, e) =>
            {
                int len = _txtContent.Text.Length;
                _lblCharCount.Text = $"{len}/500 ký tự";
                _lblCharCount.ForeColor = len >= 475 ? _danger : (len >= 400 ? _orange : _textSub);
            };
            tbl.Controls.Add(_txtContent, 1, 3);
            tbl.SetColumnSpan(_txtContent, 3);

            // Row 4: Bộ đếm + Nút Làm mới & Gửi thông báo
            _lblCharCount = new Label
            {
                Text = "0/500 ký tự",
                ForeColor = _textSub,
                Font = new Font("Segoe UI", 8.5f),
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.TopLeft,
                Padding = new Padding(0, 4, 0, 0)
            };
            tbl.Controls.Add(_lblCharCount, 1, 4);

            var pnlActions = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                FlowDirection = FlowDirection.RightToLeft,
                WrapContents = false,
                BackColor = Color.Transparent,
                Padding = new Padding(0, 4, 0, 0)
            };

            _btnSend = new Button
            {
                Text = "Gửi thông báo",
                BackColor = _orange,
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                Size = new Size(145, 36),
                Cursor = Cursors.Hand,
                Margin = new Padding(8, 0, 0, 0)
            };
            _btnSend.FlatAppearance.BorderSize = 0;
            ApplyRoundedRegion(_btnSend, 6);
            _btnSend.Click += BtnSend_Click;

            _btnReset = new Button
            {
                Text = "Làm mới",
                BackColor = _headerDark,
                ForeColor = _textLabel,
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 9.5f, FontStyle.Regular),
                Size = new Size(105, 36),
                Cursor = Cursors.Hand,
                Margin = new Padding(0)
            };
            _btnReset.FlatAppearance.BorderColor = _inputBorder;
            _btnReset.FlatAppearance.BorderSize = 1;
            ApplyRoundedRegion(_btnReset, 6);
            _btnReset.Click += (s, e) => ResetForm();

            pnlActions.Controls.Add(_btnSend);
            pnlActions.Controls.Add(_btnReset);
            tbl.Controls.Add(pnlActions, 2, 4);
            tbl.SetColumnSpan(pnlActions, 2);

            pnlCompose.Controls.Add(tbl);

            // 2. Tiêu đề & Bảng lịch sử thông báo đã gửi
            var pnlHistoryWrap = new Panel
            {
                Dock = DockStyle.Fill,
                Padding = new Padding(0, 16, 0, 0),
                BackColor = Color.Transparent
            };

            var pnlHistoryHeader = new Panel
            {
                Dock = DockStyle.Top,
                Height = 36,
                BackColor = Color.Transparent
            };

            var lblHistory = new Label
            {
                Text = "LỊCH SỬ THÔNG BÁO ĐÃ GỬI GẦN ĐÂY",
                Font = new Font("Segoe UI", 11f, FontStyle.Bold),
                ForeColor = _textMain,
                Dock = DockStyle.Left,
                AutoSize = true,
                TextAlign = ContentAlignment.MiddleLeft,
                Padding = new Padding(0, 6, 0, 0)
            };

            var pnlFilter = new FlowLayoutPanel
            {
                Dock = DockStyle.Right,
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = false,
                AutoSize = true,
                BackColor = Color.Transparent,
                Padding = new Padding(0, 2, 0, 0)
            };

            _txtSearch = new TextBox
            {
                Width = 170,
                BackColor = _inputDark,
                ForeColor = _textMain,
                BorderStyle = BorderStyle.FixedSingle,
                Font = new Font("Segoe UI", 9f),
                PlaceholderText = "Tìm tiêu đề, nội dung...",
                Margin = new Padding(0, 2, 8, 0)
            };
            _txtSearch.TextChanged += (s, e) => ReloadHistory();

            _cboFilterType = MakeComboBox();
            _cboFilterType.Dock = DockStyle.None;
            _cboFilterType.Width = 125;
            _cboFilterType.Margin = new Padding(0, 1, 8, 0);
            _cboFilterType.Items.AddRange(new object[]
            {
                new StringComboItem { Value = "All", Text = "Tất cả loại" },
                new StringComboItem { Value = "System", Text = "System" },
                new StringComboItem { Value = "Promotion", Text = "Promotion" },
                new StringComboItem { Value = "Reminder", Text = "Reminder" },
                new StringComboItem { Value = "Maintenance", Text = "Maintenance" }
            });
            _cboFilterType.SelectedIndex = 0;
            _cboFilterType.SelectedIndexChanged += (s, e) => ReloadHistory();

            _cboFilterRole = MakeComboBox();
            _cboFilterRole.Dock = DockStyle.None;
            _cboFilterRole.Width = 130;
            _cboFilterRole.Margin = new Padding(0, 1, 8, 0);
            _cboFilterRole.Items.AddRange(new object[]
            {
                new StringComboItem { Value = "AllFilter", Text = "Mọi đối tượng" },
                new StringComboItem { Value = "All", Text = "All" },
                new StringComboItem { Value = "Member", Text = "Member" },
                new StringComboItem { Value = "PT", Text = "PT" },
                new StringComboItem { Value = "Admin", Text = "Admin" },
                new StringComboItem { Value = "Personal", Text = "Cá nhân" }
            });
            _cboFilterRole.SelectedIndex = 0;
            _cboFilterRole.SelectedIndexChanged += (s, e) => ReloadHistory();

            _btnDelete = new Button
            {
                Text = "Xóa đã chọn",
                BackColor = _danger,
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 8.5f, FontStyle.Bold),
                Size = new Size(96, 28),
                Cursor = Cursors.Hand,
                Margin = new Padding(0, 1, 0, 0)
            };
            _btnDelete.FlatAppearance.BorderSize = 0;
            ApplyRoundedRegion(_btnDelete, 5);
            _btnDelete.Click += BtnDelete_Click;

            pnlFilter.Controls.Add(_txtSearch);
            pnlFilter.Controls.Add(_cboFilterType);
            pnlFilter.Controls.Add(_cboFilterRole);
            pnlFilter.Controls.Add(_btnDelete);

            pnlHistoryHeader.Controls.Add(pnlFilter);
            pnlHistoryHeader.Controls.Add(lblHistory);

            var pnlGridContainer = new Panel
            {
                Dock = DockStyle.Fill,
                Padding = new Padding(0, 8, 0, 0),
                BackColor = Color.Transparent
            };

            _dgvHistory = new DataGridView
            {
                Dock = DockStyle.Fill,
                BackgroundColor = _cardDark,
                BorderStyle = BorderStyle.None,
                CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal,
                GridColor = _borderDark,
                EnableHeadersVisualStyles = false,
                ReadOnly = true,
                AllowUserToAddRows = false,
                AllowUserToDeleteRows = false,
                AllowUserToResizeRows = false,
                RowHeadersVisible = false,
                SelectionMode = DataGridViewSelectionMode.FullRowSelect,
                MultiSelect = false,
                AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
                Cursor = Cursors.Hand,
                RowTemplate = { Height = 44 }
            };
            _dgvHistory.ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.None;
            _dgvHistory.ColumnHeadersDefaultCellStyle.BackColor = _headerDark;
            _dgvHistory.ColumnHeadersDefaultCellStyle.ForeColor = _textMain;
            _dgvHistory.ColumnHeadersDefaultCellStyle.Font = new Font("Segoe UI", 9.5f, FontStyle.Bold);
            _dgvHistory.ColumnHeadersDefaultCellStyle.SelectionBackColor = _headerDark;
            _dgvHistory.ColumnHeadersDefaultCellStyle.Padding = new Padding(12, 0, 12, 0);
            _dgvHistory.ColumnHeadersHeight = 44;
            _dgvHistory.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing;

            _dgvHistory.DefaultCellStyle.BackColor = _cardDark;
            _dgvHistory.DefaultCellStyle.ForeColor = _textLabel;
            _dgvHistory.DefaultCellStyle.SelectionBackColor = Color.FromArgb(239, 246, 255);
            _dgvHistory.DefaultCellStyle.SelectionForeColor = Color.FromArgb(15, 23, 42);
            _dgvHistory.DefaultCellStyle.Padding = new Padding(12, 6, 12, 6);
            _dgvHistory.CellClick += DgvHistory_CellClick;

            pnlGridContainer.Controls.Add(_dgvHistory);
            pnlHistoryWrap.Controls.Add(pnlGridContainer);
            pnlHistoryWrap.Controls.Add(pnlHistoryHeader);

            Controls.Add(pnlHistoryWrap);
            Controls.Add(pnlCompose);
            Controls.Add(lblHeader);
        }

        private Label MakeLabel(string text)
        {
            return new Label
            {
                Text = text,
                ForeColor = _textLabel,
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleLeft
            };
        }

        private Control MakeRequiredLabel(string text, bool alignTop = false)
        {
            var pnl = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = false,
                BackColor = Color.Transparent,
                Padding = new Padding(0, alignTop ? 8 : 8, 0, 0),
                Margin = new Padding(0)
            };
            var lblText = new Label
            {
                Text = text,
                ForeColor = _textLabel,
                AutoSize = true,
                Margin = new Padding(0)
            };
            var lblStar = new Label
            {
                Text = "(*):",
                ForeColor = _orange,
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                AutoSize = true,
                Margin = new Padding(3, 0, 0, 0)
            };
            pnl.Controls.Add(lblText);
            pnl.Controls.Add(lblStar);
            return pnl;
        }

        private ComboBox MakeComboBox()
        {
            var cbo = new ComboBox
            {
                Dock = DockStyle.Fill,
                DropDownStyle = ComboBoxStyle.DropDownList,
                DrawMode = DrawMode.OwnerDrawFixed,
                ItemHeight = 26,
                BackColor = _inputDark,
                ForeColor = _textMain,
                FlatStyle = FlatStyle.Flat,
                Margin = new Padding(0, 5, 14, 5)
            };
            cbo.DrawItem += (s, e) =>
            {
                if (e.Index < 0) return;
                bool selected = cbo.Enabled && (e.State & DrawItemState.Selected) == DrawItemState.Selected;
                Color bg = !cbo.Enabled
                    ? Color.FromArgb(241, 245, 249)
                    : (selected ? _orange : _inputDark);
                Color fg = !cbo.Enabled
                    ? Color.FromArgb(148, 163, 184)
                    : (selected ? Color.White : _textMain);
                using var bgBrush = new SolidBrush(bg);
                e.Graphics.FillRectangle(bgBrush, e.Bounds);

                string itemText = cbo.Items[e.Index]?.ToString() ?? string.Empty;
                TextRenderer.DrawText(
                    e.Graphics,
                    itemText,
                    cbo.Font,
                    new Rectangle(e.Bounds.X + 6, e.Bounds.Y, e.Bounds.Width - 10, e.Bounds.Height),
                    fg,
                    TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis);
            };
            return cbo;
        }

        private static void ApplyRoundedRegion(Control ctrl, int radius)
        {
            using var path = new GraphicsPath();
            int d = radius * 2;
            path.AddArc(0, 0, d, d, 180, 90);
            path.AddArc(ctrl.Width - d, 0, d, d, 270, 90);
            path.AddArc(ctrl.Width - d, ctrl.Height - d, d, d, 0, 90);
            path.AddArc(0, ctrl.Height - d, d, d, 90, 90);
            path.CloseFigure();
            ctrl.Region = new Region(path);
        }

        private void UpdateTargetControlsState()
        {
            if (_cboAccount == null || _cboTargetRole == null || _cboBranch == null) return;
            int? selectedId = (_cboAccount.SelectedItem as ComboItem)?.Value;
            string typed = _cboAccount.Text?.Trim() ?? string.Empty;
            bool hasPersonalTarget = selectedId.HasValue ||
                (!string.IsNullOrEmpty(typed) && !typed.Equals(AccountPlaceholder, StringComparison.OrdinalIgnoreCase));

            _cboTargetRole.Enabled = !hasPersonalTarget;
            _cboBranch.Enabled = !hasPersonalTarget;
            Color stateBg = hasPersonalTarget ? Color.FromArgb(241, 245, 249) : _inputDark;
            _cboTargetRole.BackColor = stateBg;
            _cboBranch.BackColor = stateBg;
            _cboTargetRole.Invalidate();
            _cboBranch.Invalidate();
        }

        private void ResetForm()
        {
            _txtTitle.Clear();
            _txtContent.Clear();
            if (_cboType.Items.Count > 0) _cboType.SelectedIndex = 0;
            if (_cboTargetRole.Items.Count > 0) _cboTargetRole.SelectedIndex = 0;
            if (_cboBranch.Items.Count > 0) _cboBranch.SelectedIndex = 0;
            if (_cboAccount.Items.Count > 0) _cboAccount.SelectedIndex = 0;
            UpdateTargetControlsState();
            _txtTitle.Focus();
        }

        private void LoadLookupData()
        {
            _cboBranch.Items.Clear();
            _cboBranch.Items.Add(new ComboItem { Value = null, Text = "Tất cả chi nhánh" });
            foreach (var b in NotificationService.Instance.GetBranchesForLookup())
            {
                _cboBranch.Items.Add(new ComboItem { Value = b.BranchID, Text = b.BranchName });
            }
            _cboBranch.SelectedIndex = 0;

            _cboAccount.Items.Clear();
            _cboAccount.Items.Add(new ComboItem { Value = null, Text = AccountPlaceholder });
            var autoComplete = new AutoCompleteStringCollection();
            foreach (var a in NotificationService.Instance.GetAccountsForLookup())
            {
                _cboAccount.Items.Add(new ComboItem { Value = a.AccountID, Text = a.DisplayText });
                autoComplete.Add(a.DisplayText);
            }
            _cboAccount.AutoCompleteCustomSource = autoComplete;
            _cboAccount.AutoCompleteSource = AutoCompleteSource.CustomSource;
            _cboAccount.AutoCompleteMode = AutoCompleteMode.SuggestAppend;
            _cboAccount.SelectedIndex = 0;
            UpdateTargetControlsState();
        }

        private void BtnSend_Click(object? sender, EventArgs e)
        {
            string title = _txtTitle.Text.Trim();
            string content = _txtContent.Text.Trim();

            if (string.IsNullOrEmpty(title) || string.IsNullOrEmpty(content))
            {
                MessageBox.Show("Vui lòng nhập đầy đủ Tiêu đề và Nội dung thông báo.", "Thiếu thông tin",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            string type = (_cboType.SelectedItem as StringComboItem)?.Value ?? "System";
            string targetRole = (_cboTargetRole.SelectedItem as StringComboItem)?.Value ?? "All";
            int? branchId = (_cboBranch.SelectedItem as ComboItem)?.Value;
            int? accountId = (_cboAccount.SelectedItem as ComboItem)?.Value;

            string typedAccount = _cboAccount.Text?.Trim() ?? string.Empty;
            if (!accountId.HasValue &&
                !string.IsNullOrWhiteSpace(typedAccount) &&
                !typedAccount.Equals(AccountPlaceholder, StringComparison.OrdinalIgnoreCase))
            {
                var matched = _cboAccount.Items.OfType<ComboItem>()
                    .FirstOrDefault(x => x.Value.HasValue &&
                        (x.Text.Equals(typedAccount, StringComparison.OrdinalIgnoreCase) ||
                         x.Text.StartsWith(typedAccount, StringComparison.OrdinalIgnoreCase)));
                if (matched == null)
                {
                    MessageBox.Show(
                        $"Không tìm thấy tài khoản/mã hội viên khớp với \"{typedAccount}\".\nVui lòng chọn từ danh sách hoặc để mặc định nếu muốn gửi theo nhóm.",
                        "Không tìm thấy người nhận",
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Warning);
                    _cboAccount.Focus();
                    return;
                }
                accountId = matched.Value;
            }

            if (!accountId.HasValue)
            {
                string branchText = (_cboBranch.SelectedItem as ComboItem)?.Text ?? "Tất cả chi nhánh";
                string roleText = (_cboTargetRole.SelectedItem as StringComboItem)?.Text ?? targetRole;
                var confirm = MessageBox.Show(
                    $"Bạn sắp gửi thông báo hàng loạt đến:\n- Đối tượng: {roleText}\n- Chi nhánh: {branchText}\n\nBạn có chắc chắn muốn gửi?",
                    "Xác nhận gửi thông báo",
                    MessageBoxButtons.YesNo,
                    MessageBoxIcon.Question);
                if (confirm != DialogResult.Yes) return;
            }

            _btnSend.Enabled = false;
            try
            {
                bool ok = NotificationService.Instance.CreateNotification(
                    accountId,
                    title,
                    content,
                    type,
                    targetRole,
                    branchId,
                    out string errorMessage);

                if (ok)
                {
                    MessageBox.Show("Gửi thông báo thành công!", "Thành công",
                        MessageBoxButtons.OK, MessageBoxIcon.Information);
                    ResetForm();
                    ReloadHistory();
                }
                else
                {
                    string msg = string.IsNullOrWhiteSpace(errorMessage)
                        ? "Gửi thông báo thất bại. Vui lòng thử lại."
                        : $"Gửi thông báo thất bại: {errorMessage}";
                    MessageBox.Show(msg, "Lỗi", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            }
            finally
            {
                _btnSend.Enabled = true;
            }
        }

        private void BtnDelete_Click(object? sender, EventArgs e)
        {
            if (_dgvHistory.CurrentRow == null || _dgvHistory.CurrentRow.Index < 0 || _dgvHistory.CurrentRow.Index >= _recentItems.Count)
            {
                MessageBox.Show("Vui lòng chọn một thông báo trong bảng lịch sử để xóa.", "Chưa chọn thông báo",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            var item = _recentItems[_dgvHistory.CurrentRow.Index];
            var confirm = MessageBox.Show(
                $"Bạn có chắc chắn muốn xóa thông báo \"{item.Title}\"?\nHành động này sẽ gỡ thông báo khỏi cả người nhận.",
                "Xác nhận xóa",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Warning);

            if (confirm != DialogResult.Yes) return;

            if (NotificationService.Instance.DeleteNotification(item.NotificationID, out string errorMessage))
            {
                ReloadHistory();
            }
            else
            {
                MessageBox.Show($"Xóa thông báo thất bại: {errorMessage}", "Lỗi",
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        public void ReloadHistory()
        {
            string? typeFilter = (_cboFilterType?.SelectedItem as StringComboItem)?.Value;
            string? roleFilter = (_cboFilterRole?.SelectedItem as StringComboItem)?.Value;
            string? keyword = _txtSearch?.Text;

            _recentItems = NotificationService.Instance.GetRecentNotifications(100, typeFilter, roleFilter, keyword);
            var items = _recentItems
                .Select(n => new
                {
                    Title = n.Title,
                    NotificationType = n.NotificationType,
                    Recipient = string.IsNullOrWhiteSpace(n.RecipientDisplay) ? n.TargetRole : n.RecipientDisplay,
                    BranchName = n.BranchName ?? "Tất cả chi nhánh",
                    CreatedAt = n.CreatedAt.ToString("dd/MM/yyyy HH:mm")
                })
                .ToList();

            _dgvHistory.DataSource = items;

            if (_dgvHistory.Columns["Title"] != null)
            {
                _dgvHistory.Columns["Title"]!.HeaderText = "Tiêu đề";
                _dgvHistory.Columns["Title"]!.AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;
            }
            if (_dgvHistory.Columns["NotificationType"] != null)
            {
                _dgvHistory.Columns["NotificationType"]!.HeaderText = "Loại";
                _dgvHistory.Columns["NotificationType"]!.AutoSizeMode = DataGridViewAutoSizeColumnMode.None;
                _dgvHistory.Columns["NotificationType"]!.Width = 110;
                _dgvHistory.Columns["NotificationType"]!.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter;
                _dgvHistory.Columns["NotificationType"]!.HeaderCell.Style.Alignment = DataGridViewContentAlignment.MiddleCenter;
            }
            if (_dgvHistory.Columns["Recipient"] != null)
            {
                _dgvHistory.Columns["Recipient"]!.HeaderText = "Đối tượng / Người nhận";
                _dgvHistory.Columns["Recipient"]!.AutoSizeMode = DataGridViewAutoSizeColumnMode.None;
                _dgvHistory.Columns["Recipient"]!.Width = 185;
            }
            if (_dgvHistory.Columns["BranchName"] != null)
            {
                _dgvHistory.Columns["BranchName"]!.HeaderText = "Chi nhánh";
                _dgvHistory.Columns["BranchName"]!.AutoSizeMode = DataGridViewAutoSizeColumnMode.None;
                _dgvHistory.Columns["BranchName"]!.Width = 155;
            }
            if (_dgvHistory.Columns["CreatedAt"] != null)
            {
                _dgvHistory.Columns["CreatedAt"]!.HeaderText = "Ngày tạo";
                _dgvHistory.Columns["CreatedAt"]!.AutoSizeMode = DataGridViewAutoSizeColumnMode.None;
                _dgvHistory.Columns["CreatedAt"]!.Width = 140;
                _dgvHistory.Columns["CreatedAt"]!.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter;
                _dgvHistory.Columns["CreatedAt"]!.HeaderCell.Style.Alignment = DataGridViewContentAlignment.MiddleCenter;
            }
        }

        private void DgvHistory_CellClick(object? sender, DataGridViewCellEventArgs e)
        {
            if (e.RowIndex < 0 || e.RowIndex >= _recentItems.Count) return;
            var item = _recentItems[e.RowIndex];

            using var dlg = new Form
            {
                Text = "Chi tiết thông báo",
                StartPosition = FormStartPosition.CenterParent,
                FormBorderStyle = FormBorderStyle.FixedDialog,
                MaximizeBox = false,
                MinimizeBox = false,
                BackColor = _bgDark,
                ForeColor = _textMain,
                Font = new Font("Segoe UI", 9.5f),
                ClientSize = new Size(520, 360)
            };

            var pnl = new Panel { Dock = DockStyle.Fill, Padding = new Padding(20), BackColor = _cardDark };
            var lblTitle = new Label
            {
                Text = item.Title,
                Font = new Font("Segoe UI", 12.5f, FontStyle.Bold),
                ForeColor = _textMain,
                Dock = DockStyle.Top,
                AutoSize = true,
                MaximumSize = new Size(475, 0)
            };
            string recipientText = string.IsNullOrWhiteSpace(item.RecipientDisplay) ? item.TargetRole : item.RecipientDisplay;
            var lblMeta = new Label
            {
                Text = $"Loại: {item.NotificationType}  •  Đối tượng: {recipientText}  •  Chi nhánh: {item.BranchName ?? "Tất cả"}\nNgày gửi: {item.CreatedAt:dd/MM/yyyy HH:mm}",
                Font = new Font("Segoe UI", 8.5f),
                ForeColor = _textSub,
                Dock = DockStyle.Top,
                Height = 42,
                Padding = new Padding(0, 6, 0, 6)
            };
            var txtBody = new TextBox
            {
                Text = item.Content,
                Multiline = true,
                ReadOnly = true,
                ScrollBars = ScrollBars.Vertical,
                Dock = DockStyle.Fill,
                BackColor = _inputDark,
                ForeColor = _textLabel,
                BorderStyle = BorderStyle.FixedSingle,
                Font = new Font("Segoe UI", 10f)
            };
            var btnClose = new Button
            {
                Text = "Đóng",
                Dock = DockStyle.Bottom,
                Height = 36,
                BackColor = _orange,
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                DialogResult = DialogResult.OK,
                Cursor = Cursors.Hand
            };
            btnClose.FlatAppearance.BorderSize = 0;

            pnl.Controls.Add(txtBody);
            pnl.Controls.Add(lblMeta);
            pnl.Controls.Add(lblTitle);
            dlg.Controls.Add(pnl);
            dlg.Controls.Add(btnClose);
            dlg.CancelButton = btnClose;
            dlg.ShowDialog(this);
        }
    }
}
