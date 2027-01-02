using QuanLyGym.UI.Utils;
using QuanLyGym.UI.Helpers;
using QuanLyGym.BLL.Services;

namespace QuanLyGym.UI.Forms.Admin
{
    internal sealed class ucAdminQrCheckIn : UserControl
    {
        private static readonly Color Surface = Color.White;
        private static readonly Color Input = Color.FromArgb(248, 250, 252);
        private static readonly Color Border = Color.FromArgb(226, 232, 240);
        private static readonly Color TextColor = Color.FromArgb(15, 23, 42);
        private static readonly Color Muted = Color.FromArgb(100, 116, 139);
        private static readonly Color Accent = Color.FromArgb(249, 115, 22);
        private static readonly Color Success = Color.FromArgb(22, 163, 74);
        private static readonly Color Warning = Color.FromArgb(217, 119, 6);
        private static readonly Color Error = Color.FromArgb(220, 38, 38);


        private readonly QrCheckInService _service = new();
        private List<QrCheckInVisit> _visits = new();
        private readonly ComboBox _branch = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 235 };
        private readonly Button _reload = new() { Text = "Làm mới", AutoSize = true };
        private readonly Button _submit = new() { Text = "Check-in", Dock = DockStyle.Fill, Margin = new Padding(0, 0, 0, 4) };
        private bool _busy;
        private bool _loadingBranches;
        private int _historyVersion;
        private int? _historyBranchId;
        private readonly TextBox _code = new() { PlaceholderText = "Quét hoặc nhập mã trên thẻ tập", MaxLength = 80 };
        private readonly TextBox _search = new() { PlaceholderText = "Tìm tên hoặc mã thẻ…" };
        private readonly Label _result = LabelFor("Sẵn sàng tiếp nhận hội viên", UITheme.FontSubtitle);
        private readonly TableLayoutPanel _resultBanner = new() { Dock = DockStyle.Fill, BackColor = Input, Padding = new Padding(10, 9, 10, 7), Margin = new Padding(0, 0, 0, 12) };
        private readonly TableLayoutPanel _memberDetails = new() { Dock = DockStyle.Fill, Margin = Padding.Empty };
        private readonly Label _resultIcon = LabelFor("◉", UITheme.FontTitle);
        private readonly Label _resultBadge = LabelFor("Sẵn sàng", UITheme.FontSmallBold);
        private readonly Label _memberStatus = LabelFor("", UITheme.FontSmallBold);
        private readonly Label _remaining = LabelFor("", UITheme.FontBold);
        private readonly Label _initials = LabelFor("", UITheme.FontTitle);
        private readonly Label _cardCode = LabelFor("", UITheme.FontSmallBold);
        private readonly Label _memberName = LabelFor("", UITheme.FontTitle);
        private readonly Label _activity = LabelFor("", UITheme.FontSmall);
        private readonly Label _packageName = LabelFor("", UITheme.FontBold);
        private readonly Label _expiry = LabelFor("", UITheme.FontRegular);
        private readonly Label _details = LabelFor("Đưa mã QR vào khung camera hoặc nhập mã thẻ bên trái.", UITheme.FontRegular);
        private readonly Label _count = LabelFor("", UITheme.FontSmallBold);
        private readonly Label _empty = LabelFor("", UITheme.FontRegular);
        private readonly DataGridView _history = new();
        private readonly Panel _cameraHost = new() { Dock = DockStyle.Fill, BackColor = Surface, Margin = Padding.Empty };
        private QrCameraView? _camera;

        public ucAdminQrCheckIn()
        {
            BackColor = Color.FromArgb(244, 246, 250);
            ForeColor = TextColor;
            _branch.FlatStyle = FlatStyle.Flat;
            _branch.BackColor = Input;
            _branch.ForeColor = TextColor;
            _code.BackColor = Input;
            _code.ForeColor = TextColor;
            _search.BackColor = Input;
            _search.ForeColor = TextColor;
            StyleButton(_reload);
            Padding = new Padding(20, 14, 20, 18);
            AutoScroll = true;
            AutoScrollMinSize = new Size(950, 847);

            var root = new TableLayoutPanel { Dock = DockStyle.Top, Height = 812, ColumnCount = 2, RowCount = 2, Margin = Padding.Empty };
            root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 43));
            root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 57));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 94));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

            var heading = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3, Margin = Padding.Empty };
            heading.RowStyles.Add(new RowStyle(SizeType.Absolute, 33));
            heading.RowStyles.Add(new RowStyle(SizeType.Absolute, 24));
            heading.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            heading.Controls.Add(LabelFor("Check-in QR tại quầy", UITheme.FontTitle));
            var description = LabelFor("Quét thẻ hội viên và ghi nhận lượt vào phòng tập.", UITheme.FontRegular);
            description.ForeColor = Muted;
            heading.Controls.Add(description, 0, 1);
            var branchBar = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Fill, WrapContents = false };
            branchBar.Controls.Add(new Label { Text = "Chi nhánh tại quầy", ForeColor = Muted, AutoSize = true, Margin = new Padding(0, 7, 8, 0) });
            branchBar.Controls.Add(_branch);
            branchBar.Controls.Add(_reload);
            heading.Controls.Add(branchBar, 0, 2);
            _branch.SelectedIndexChanged += async (_, _) => await RefreshBranchHistoryAsync();
            _reload.Click += async (_, _) =>
            {
                if (_branch.Items.Count == 0) await LoadBranchesAsync();
                else await RefreshBranchHistoryAsync();
            };
            root.Controls.Add(heading, 0, 0);
            root.SetColumnSpan(heading, 2);

            var left = Column(new Padding(0, 0, 8, 0), 409);
            var right = Column(new Padding(8, 0, 0, 0), 440);
            root.Controls.Add(left, 0, 1);
            root.Controls.Add(right, 1, 1);
            var zoom = new Button { Text = "Phóng to camera", Dock = DockStyle.Fill, Margin = new Padding(0, 2, 0, 4) };
            StyleButton(zoom);
            left.Controls.Add(Card("Quét mã bằng camera", _cameraHost, zoom), 0, 0);
            var inputCard = Card("Nhập mã thẻ hoặc quét bằng đầu đọc USB", CreateInput());
            left.Controls.Add(inputCard, 0, 1);
            _resultBadge.TextAlign = ContentAlignment.MiddleCenter;
            _resultBadge.Margin = new Padding(3, 4, 0, 4);
            _resultBadge.BackColor = Input;
            right.Controls.Add(Card("Kết quả check-in tức thì", CreateResult(), _resultBadge, headerActionWidth: 108), 0, 0);
            _search.Anchor = AnchorStyles.Left | AnchorStyles.Right;
            _search.Margin = new Padding(8, 0, 0, 0);
            _search.Font = UITheme.FontSection;
            _search.AccessibleName = "Tìm hội viên trong lịch sử check-in";
            _search.TextChanged += (_, _) => RefreshHistory();
            var historyCard = Card("Lịch sử check-in hôm nay", CreateHistory(), _search, headerActionWidth: 250);
            right.Controls.Add(historyCard, 0, 1);

            bool expanded = false;
            zoom.Click += (_, _) =>
            {
                expanded = !expanded;
                root.SuspendLayout();
                left.SuspendLayout();
                right.SuspendLayout();
                root.ColumnStyles[0].Width = expanded ? 63 : 43;
                root.ColumnStyles[1].Width = expanded ? 37 : 57;
                left.RowStyles[0].SizeType = expanded ? SizeType.Percent : SizeType.Absolute;
                left.RowStyles[0].Height = expanded ? 100 : 409;
                left.RowStyles[1].Height = expanded ? 0 : 100;
                inputCard.Visible = !expanded;
                historyCard.Visible = !expanded;
                zoom.Text = expanded ? "Thu nhỏ camera" : "Phóng to camera";
                right.ResumeLayout();
                left.ResumeLayout();
                root.ResumeLayout();
            };
            Controls.Add(root);
            RefreshHistory();
        }

        protected override void OnLoad(EventArgs e)
        {
            base.OnLoad(e);
            if (!DesignMode && Visible)
                ActivatePage();
        }

        protected override void OnVisibleChanged(EventArgs e)
        {
            base.OnVisibleChanged(e);
            if (!Visible)
            {
                _camera?.ResetCamera();
                return;
            }
            if (!DesignMode)
                ActivatePage();
        }

        public void ActivatePage() => _ = EnsurePageInitializedAsync();

        private async Task EnsurePageInitializedAsync()
        {
            if (DesignMode || IsDisposed || Disposing) return;

            if (_camera == null)
            {
                _camera = new QrCameraView { Dock = DockStyle.Fill };
                _camera.CodeRead += async code =>
                {
                    async Task HandleAsync()
                    {
                        if (_busy || !Visible || IsDisposed) return;
                        _code.Text = code.Trim();
                        await ProcessCheckInAsync(fromCamera: true);
                    }
                    if (InvokeRequired) BeginInvoke(new Action(async () => await HandleAsync()));
                    else await HandleAsync();
                };
                _cameraHost.Controls.Add(_camera);
            }

            if (_branch.Items.Count == 0) await LoadBranchesAsync();
            else await RefreshBranchHistoryAsync();
        }

        private Control CreateInput()
        {
            var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 3, Margin = Padding.Empty };
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 112));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 26));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 38));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

            var label = LabelFor("Mã thẻ hội viên", UITheme.FontSmallBold);
            layout.Controls.Add(label, 0, 0);
            layout.SetColumnSpan(label, 2);
            _code.Dock = DockStyle.Fill;
            _code.Font = UITheme.FontSubtitle;
            _code.AccessibleName = label.Text;
            _code.Margin = new Padding(0, 3, 8, 0);
            _code.KeyDown += async (_, e) =>
            {
                if (e.KeyCode == Keys.Enter)
                {
                    e.SuppressKeyPress = true;
                    await ProcessCheckInAsync(fromCamera: false);
                }
            };
            layout.Controls.Add(_code, 0, 1);
            StyleButton(_submit, primary: true);
            _submit.Click += async (_, _) => await ProcessCheckInAsync(fromCamera: false);
            layout.Controls.Add(_submit, 1, 1);

            var hint = LabelFor("Đầu đọc USB có thể gửi mã và Enter tự động.", UITheme.FontSmall);
            hint.ForeColor = Muted;
            layout.Controls.Add(hint, 0, 2);
            layout.SetColumnSpan(hint, 2);
            return layout;
        }

        private Control CreateResult()
        {
            var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3, Margin = Padding.Empty };
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 19));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 104));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            var divider = new Panel { Dock = DockStyle.Top, Height = 1, BackColor = Border, Margin = Padding.Empty };
            layout.Controls.Add(divider, 0, 0);

            _resultBanner.ColumnCount = 2;
            _resultBanner.RowCount = 2;
            _resultBanner.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 47));
            _resultBanner.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            _resultBanner.RowStyles.Add(new RowStyle(SizeType.Absolute, 32));
            _resultBanner.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            _resultIcon.TextAlign = ContentAlignment.MiddleCenter;
            _resultBanner.Controls.Add(_resultIcon, 0, 0);
            _resultBanner.SetRowSpan(_resultIcon, 2);
            _resultBanner.Controls.Add(_result, 1, 0);
            _details.ForeColor = Muted;
            _details.TextAlign = ContentAlignment.TopLeft;
            _resultBanner.Controls.Add(_details, 1, 1);
            layout.Controls.Add(_resultBanner, 0, 1);

            _memberDetails.ColumnCount = 2;
            _memberDetails.RowCount = 1;
            _memberDetails.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 24));
            _memberDetails.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 76));
            var identity = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3, Margin = new Padding(0, 12, 10, 0) };
            identity.RowStyles.Add(new RowStyle(SizeType.Absolute, 94));
            identity.RowStyles.Add(new RowStyle(SizeType.Absolute, 27));
            identity.RowStyles.Add(new RowStyle(SizeType.Absolute, 33));
            _initials.Dock = DockStyle.None;
            _initials.Anchor = AnchorStyles.None;
            _initials.Size = new Size(80, 80);
            _initials.BackColor = Input;
            _initials.TextAlign = ContentAlignment.MiddleCenter;
            using (var circle = new System.Drawing.Drawing2D.GraphicsPath())
            {
                circle.AddEllipse(0, 0, _initials.Width, _initials.Height);
                _initials.Region = new Region(circle);
            }
            _initials.Paint += (_, e) =>
            {
                e.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                using var pen = new Pen(_initials.ForeColor, 2);
                e.Graphics.DrawEllipse(pen, 1, 1, _initials.Width - 3, _initials.Height - 3);
            };
            _memberStatus.TextAlign = ContentAlignment.MiddleCenter;
            _memberStatus.AutoEllipsis = true;
            _cardCode.TextAlign = ContentAlignment.MiddleCenter;
            _cardCode.AutoEllipsis = true;
            _cardCode.ForeColor = Accent;
            identity.Controls.Add(_initials, 0, 0);
            identity.Controls.Add(_memberStatus, 0, 1);
            identity.Controls.Add(_cardCode, 0, 2);
            _memberDetails.Controls.Add(identity, 0, 0);

            var info = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 4, Margin = new Padding(6, 12, 0, 0) };
            info.RowStyles.Add(new RowStyle(SizeType.Absolute, 44));
            info.RowStyles.Add(new RowStyle(SizeType.Absolute, 38));
            info.RowStyles.Add(new RowStyle(SizeType.Absolute, 9));
            info.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            _memberName.AutoEllipsis = true;
            _activity.ForeColor = Muted;
            _activity.AutoEllipsis = true;
            info.Controls.Add(_memberName, 0, 0);
            info.Controls.Add(_activity, 0, 1);

            var package = new TableLayoutPanel
            {
                Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 4, BackColor = Input,
                BorderStyle = BorderStyle.FixedSingle, Padding = new Padding(12, 7, 9, 6), Margin = Padding.Empty
            };
            package.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 51));
            package.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 49));
            package.RowStyles.Add(new RowStyle(SizeType.Absolute, 23));
            package.RowStyles.Add(new RowStyle(SizeType.Absolute, 31));
            package.RowStyles.Add(new RowStyle(SizeType.Absolute, 25));
            package.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            AddCaption("Gói tập", 0, 0, 2);
            _packageName.AutoEllipsis = true;
            package.Controls.Add(_packageName, 0, 1);
            package.SetColumnSpan(_packageName, 2);
            AddCaption("Thời gian còn lại", 0, 2);
            AddCaption("Hạn sử dụng", 1, 2);
            _remaining.AutoEllipsis = true;
            _expiry.AutoEllipsis = true;
            package.Controls.Add(_remaining, 0, 3);
            package.Controls.Add(_expiry, 1, 3);
            info.Controls.Add(package, 0, 3);
            _memberDetails.Controls.Add(info, 1, 0);
            layout.Controls.Add(_memberDetails, 0, 2);
            _memberDetails.Visible = false;
            return layout;

            void AddCaption(string text, int column, int row, int span = 1)
            {
                var caption = LabelFor(text, UITheme.FontSmall);
                caption.ForeColor = Muted;
                caption.AutoEllipsis = true;
                package.Controls.Add(caption, column, row);
                if (span > 1) package.SetColumnSpan(caption, span);
            }
        }



        private Control CreateHistory()
        {
            var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2, Margin = Padding.Empty };
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 28));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            _count.ForeColor = Accent;
            layout.Controls.Add(_count, 0, 0);

            var list = new Panel { Dock = DockStyle.Fill, Margin = Padding.Empty };
            _history.Dock = DockStyle.Fill;
            _history.ReadOnly = true;
            UITheme.StyleDataGridView(_history);
            _history.BackgroundColor = Surface;
            _history.GridColor = Border;
            var headers = _history.ColumnHeadersDefaultCellStyle;
            headers.BackColor = Color.FromArgb(248, 250, 252);
            headers.ForeColor = Muted;
            headers.SelectionBackColor = headers.BackColor;
            headers.SelectionForeColor = headers.ForeColor;
            var cells = _history.DefaultCellStyle;
            cells.BackColor = Surface;
            cells.ForeColor = TextColor;
            cells.SelectionBackColor = Color.FromArgb(255, 247, 237);
            cells.SelectionForeColor = TextColor;
            _history.AlternatingRowsDefaultCellStyle.BackColor = Input;
            _history.Columns.Add(UITheme.CreateFillColumn("Member", "Hội viên", 24, 70));
            _history.Columns.Add(UITheme.CreateFillColumn("Code", "Mã thẻ", 20, 72));
            _history.Columns.Add(UITheme.CreateFillColumn("Package", "Gói tập", 14, 48));
            _history.Columns.Add(UITheme.CreateFillColumn("Time", "Giờ vào", 12, 53));
            _history.Columns.Add(UITheme.CreateFillColumn("Source", "Phương thức", 19, 65));
            _history.Columns.Add(UITheme.CreateFillColumn("Status", "Trạng thái", 15, 61));
            _empty.Dock = DockStyle.None;
            _empty.BackColor = Surface;
            list.Resize += (_, _) =>
            {
                int headerHeight = _history.ColumnHeadersHeight;
                _empty.SetBounds(0, headerHeight, list.ClientSize.Width, Math.Max(0, list.ClientSize.Height - headerHeight));
            };
            _empty.TextAlign = ContentAlignment.MiddleCenter;
            _empty.ForeColor = Muted;
            list.Controls.Add(_history);
            list.Controls.Add(_empty);
            _empty.BringToFront();
            layout.Controls.Add(list, 0, 1);
            return layout;
        }

        private async Task LoadBranchesAsync()
        {
            if (_loadingBranches) return;
            _loadingBranches = true;
            try
            {
                var branches = await _service.GetBranchesAsync();
                if (IsDisposed) return;
                _branch.Items.AddRange(branches.Cast<object>().ToArray());
                if (branches.Count > 0 && _branch.SelectedIndex < 0) _branch.SelectedIndex = 0;
                if (branches.Count == 0) ShowError("Chưa có chi nhánh", "Không tìm thấy chi nhánh đang hoạt động.");
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine(ex);
                if (!IsDisposed) ShowError("Không tải được chi nhánh", "Kiểm tra kết nối SQL Server rồi bấm Làm mới.");
            }
            finally
            {
                _loadingBranches = false;
            }
        }

        private async Task RefreshBranchHistoryAsync()
        {
            if (_branch.SelectedItem is not QrCheckInBranch branch) return;
            int version = ++_historyVersion;
            if (_historyBranchId != branch.Id)
            {
                _historyBranchId = branch.Id;
                _visits = new();
                RefreshHistory();
            }
            try
            {
                var visits = await _service.GetTodayAsync(branch.Id);
                if (IsDisposed || version != _historyVersion) return;
                _visits = visits;
                RefreshHistory();
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine(ex);
                if (!IsDisposed && version == _historyVersion)
                    _empty.Text = "Không tải được lịch sử. Kiểm tra cập nhật cơ sở dữ liệu và bấm Làm mới.";
            }
        }

        private async Task ProcessCheckInAsync(bool fromCamera)
        {
            if (_busy) return;
            if (_branch.SelectedItem is not QrCheckInBranch branch)
            {
                ShowError("Chọn chi nhánh tại quầy", "Chọn chi nhánh trước khi dùng camera hoặc nhập mã thẻ.");
                return;
            }

            _busy = true;
            _branch.Enabled = false;
            _submit.Enabled = false;
            try
            {
                var result = await _service.CheckInAsync(UserSession.AccountID, branch.Id, _code.Text, fromCamera);
                if (IsDisposed) return;
                ShowResult(result);
                if (result.Visit is { } visit)
                {
                    // An in-flight refresh may have read the database before this commit.
                    ++_historyVersion;
                    _visits.Insert(0, visit);
                    RefreshHistory();
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine(ex);
                if (!IsDisposed) ShowError("Không xác nhận được lượt check-in", "Kiểm tra lịch sử trước khi thử lại. Kiểm tra kết nối và cập nhật cơ sở dữ liệu.");
            }
            finally
            {
                _busy = false;
                if (!IsDisposed)
                {
                    _branch.Enabled = true;
                    _submit.Enabled = true;
                    if (!fromCamera && Visible)
                    {
                        _code.Focus();
                        _code.SelectAll();
                    }
                }
            }
        }

        private void ShowResult(QrCheckInResult result)
        {
            var (title, color) = result.Status switch
            {
                QrCheckInStatus.Accepted => ("Check-in thành công", Success),
                QrCheckInStatus.ExpiredMembership => ("Gói tập đã hết hạn", Warning),
                QrCheckInStatus.NoMembership => ("Chưa đăng ký gói tập", Error),
                QrCheckInStatus.InvalidMembership => ("Gói tập chưa có hiệu lực", Warning),
                QrCheckInStatus.InvalidCode => ("Mã thẻ không hợp lệ", Error),
                QrCheckInStatus.InvalidAccount => ("Tài khoản không hợp lệ", Error),
                QrCheckInStatus.InvalidBranch => ("Chi nhánh không khả dụng", Error),
                QrCheckInStatus.WrongBranch => ("Gói tập không áp dụng tại chi nhánh này", Error),
                QrCheckInStatus.Duplicate => ("Hội viên vừa check-in", Warning),
                _ => ("Chưa ghi nhận được lượt vào", Error)
            };
            SetResultBanner(title, result.Detail, color);
            if (result.Member == null && result.Status != QrCheckInStatus.InvalidCode) return;

            var member = result.Member;
            _memberName.Text = member?.Name ?? "Không tìm thấy hội viên";
            var names = member?.Name.Split(' ', StringSplitOptions.RemoveEmptyEntries) ?? Array.Empty<string>();
            _initials.Text = names.Length == 0 ? "?" : string.Concat(names.TakeLast(2).Select(name => char.ToUpperInvariant(name[0])));
            _initials.ForeColor = color;
            _initials.Invalidate();
            _memberStatus.ForeColor = color;
            _memberStatus.Text = result.Status switch
            {
                QrCheckInStatus.Accepted => "CÒN HẠN",
                QrCheckInStatus.ExpiredMembership => "HẾT HẠN",
                QrCheckInStatus.NoMembership => "CHƯA CÓ GÓI",
                _ => "CHƯA XÁC NHẬN"
            };
            string code = member?.Code ?? _code.Text.Trim();
            _cardCode.Text = code.Length > 12 ? code[..7] + "…" + code[^4..] : code;
            _activity.Text = result.Visit is { } visit
                ? $"{visit.Time:dd/MM/yyyy HH:mm:ss}  ·  {visit.Method}"
                : member == null ? "Chưa ghi nhận lượt vào" : $"Chưa ghi nhận lượt vào  ·  {member.Method}";
            _packageName.Text = member?.Package ?? (member == null ? "Không có dữ liệu" : "Chưa đăng ký");
            _expiry.Text = member?.EndDate is DateTime end ? $"{end:dd/MM/yyyy}" : "—";
            _remaining.ForeColor = color;
            _remaining.Text = result.Status == QrCheckInStatus.ExpiredMembership ? "Đã hết hạn" : "—";
            if (result.Status == QrCheckInStatus.Accepted && member?.EndDate is DateTime expires && result.Visit is { } accepted)
            {
                int days = (expires.Date - accepted.Time.Date).Days;
                _remaining.Text = days == 0 ? "Hết hạn hôm nay" : $"Còn {days} ngày";
            }
            _memberDetails.Visible = true;

        }

        private void SetResultBanner(string title, string detail, Color color)
        {
            _result.Text = title;
            _result.ForeColor = color;
            _resultIcon.ForeColor = color;
            _resultIcon.Text = color == Success ? "✓" : color == Warning ? "!" : "×";
            _resultBadge.Text = color == Success ? "Hợp lệ" : color == Warning ? "Cần kiểm tra" : "Không hợp lệ";
            _resultBadge.ForeColor = color;
            _details.Text = detail;
            _resultBanner.BackColor = Color.FromArgb((Surface.R * 7 + color.R) / 8,
                (Surface.G * 7 + color.G) / 8, (Surface.B * 7 + color.B) / 8);
            _memberDetails.Visible = false;
        }



        private void ShowError(string title, string detail) => SetResultBanner(title, detail, Error);

        private void RefreshHistory()
        {
            string query = _search.Text.Trim();
            var today = _visits.Where(visit => visit.Time.Date == DateTime.Today).ToList();
            _count.Text = $"{today.Count} lượt";
            _history.Rows.Clear();
            foreach (var visit in today.Where(visit => visit.Name.Contains(query, StringComparison.CurrentCultureIgnoreCase) ||
                visit.Code.Contains(query, StringComparison.OrdinalIgnoreCase)))
            {
                _history.Rows.Add(visit.Name, visit.Code, visit.Package, visit.Time.ToString("HH:mm:ss"), visit.Method,
                    visit.Status == "Approved" ? "Hợp lệ" : "Không hợp lệ");
            }
            _empty.Text = _branch.SelectedIndex < 0 ? "Chọn chi nhánh để xem lịch sử." : today.Count == 0 ? "Chưa có lượt check-in nào hôm nay." : "Không tìm thấy lượt check-in phù hợp.";
            _empty.Visible = _history.Rows.Count == 0;
        }

        private static void StyleButton(Button button, bool primary = false)
        {
            button.FlatStyle = FlatStyle.Flat;
            button.UseVisualStyleBackColor = false;
            button.Font = UITheme.FontBold;
            button.Cursor = Cursors.Hand;
            button.BackColor = primary ? Accent : Color.White;
            button.ForeColor = primary ? Color.White : Color.FromArgb(51, 65, 85);
            button.FlatAppearance.BorderColor = primary ? Accent : Color.FromArgb(203, 213, 225);
            button.FlatAppearance.MouseOverBackColor = primary ? Color.FromArgb(234, 88, 12) : Color.FromArgb(241, 245, 249);
        }


        private static Label LabelFor(string text, Font font) => new()
        {
            Text = text, Font = font, ForeColor = TextColor, Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleLeft, UseMnemonic = false, Margin = Padding.Empty
        };

        private static TableLayoutPanel Column(Padding margin, int topHeight)
        {
            var column = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2, Margin = margin };
            column.RowStyles.Add(new RowStyle(SizeType.Absolute, topHeight));
            column.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            return column;
        }

        private static Control Card(string title, Control body, Control? headerAction = null, int headerActionWidth = 148)
        {
            var card = new RoundedPanel
            {
                Dock = DockStyle.Fill, BackColor = Surface, BorderColor = Border,
                CornerRadius = 12, Padding = new Padding(15, 10, 15, 13), Margin = new Padding(0, 0, 0, 12)
            };
            var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2 };
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 37));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            layout.Controls.Add(LabelFor(title, UITheme.FontSubtitle), 0, 0);
            if (headerAction != null)
            {
                layout.ColumnCount = 2;
                layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
                layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, headerActionWidth));
                layout.Controls.Add(headerAction, 1, 0);
            }
            body.Dock = DockStyle.Fill;
            layout.Controls.Add(body, 0, 1);
            if (headerAction != null) layout.SetColumnSpan(body, 2);
            card.Controls.Add(layout);
            return card;
        }
    }
}
