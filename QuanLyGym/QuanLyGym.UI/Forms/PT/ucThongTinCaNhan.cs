using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using QuanLyGym.BLL.DTOs.PT;
using QuanLyGym.BLL.Helpers;
using QuanLyGym.BLL.Services.PT;
using QuanLyGym.UI.Helpers;

namespace QuanLyGym.UI.Forms.PT
{
    public partial class ucThongTinCaNhan : UserControl
    {
        private const int AvatarDisplaySize = 160;
        private static readonly Color ReadOnlyFill = Color.FromArgb(18, 22, 30);
        private static readonly Color ReadOnlyText = Color.FromArgb(148, 158, 178);
        private static readonly Color DividerColor = Color.FromArgb(34, 40, 54);

        private readonly PTProfileService _profileService = new PTProfileService();
        private readonly int _ptId;
        private PTProfileDto _savedProfile = new PTProfileDto();
        private string? _pendingAvatarPath;
        private Image? _sourceAvatarImage;
        private Bitmap? _cachedAvatarBitmap;

        private bool _isLoadingData;
        private bool _isRelayouting;
        private bool _relayoutDeferredQueued;
        private bool _relayoutDeferredForce;
        private int _lastLayoutWidth = -1;
        private int _lastLayoutHeight = -1;
        private int _lastLayoutStateKey = -1;
        private Form? _hookedParentForm;
        private FormWindowState _lastParentWindowState = FormWindowState.Normal;

        // Cached fonts (disposed cleanly on control Dispose, zero per-frame font allocation)
        private readonly Font _fontPreviewName = new Font("Segoe UI", 14.5f, FontStyle.Bold);
        private readonly Font _fontStatVal = new Font("Segoe UI", 15f, FontStyle.Bold);
        private readonly Font _fontStatLbl = new Font("Segoe UI", 7.25f, FontStyle.Bold);
        private readonly Font _fontError = new Font("Segoe UI", 8f, FontStyle.Regular);
        private readonly Font _fontBadge = new Font("Segoe UI", 7.25f, FontStyle.Regular);

        // Flat container inside pnlScrollHost (no nested pnlFormColumn / pnlActionsBar / FlowLayoutPanel)
        private SmoothScrollPanel pnlMainWrapper = null!;

        // Toast banner (text drawn directly on card -> only 1 child button HWND)
        private CachedCardPanel pnlToast = null!;
        private Button btnCloseToast = null!;
        private string _toastMessage = string.Empty;
        private bool _toastIsSuccess = true;

        // Left / Top Preview Card (all text & stats painted directly on card -> only 5 child HWNDs)
        private CachedCardPanel pnlPreviewCard = null!;
        private PictureBox picAvatar = null!;
        private Button btnCamera = null!;
        private Button btnChoosePhoto = null!;
        private Button btnUndoPhoto = null!;
        private Button btnDeletePhoto = null!;
        private string _previewNameText = "HỌ VÀ TÊN";
        private string _previewSpecText = "Chuyên môn huấn luyện";
        private string _avatarNoteText = "JPG, PNG hoặc WEBP, tối đa 5 MB. Ảnh rõ mặt nhìn đẹp nhất.";
        private Color _avatarNoteColor = PTUITheme.TextMuted;
        private Rectangle _rectStatsBox;
        private Rectangle _rectPreviewHint;
        private Rectangle _rectPreviewName;
        private Rectangle _rectPreviewSpec;
        private Rectangle _rectAvatarNote;

        // Contact Card (captions, hint & errors painted directly on card -> only 5 input HWNDs)
        private CachedCardPanel pnlContactCard = null!;
        private TextBox txtFullName = null!;
        private TextBox txtPhone = null!;
        private ComboBox cboGender = null!;
        private DateTimePicker dtpDateOfBirth = null!;
        private TextBox txtEmail = null!;
        private string _errFullName = string.Empty;
        private string _errPhone = string.Empty;
        private string _errDob = string.Empty;
        private int _contactHalfW = 320;
        private int _contactRightColX = 358;
        private int _contactInnerW = 660;

        // Coach Card (captions, bio count & errors painted directly on card -> only 4 input HWNDs)
        private CachedCardPanel pnlCoachCard = null!;
        private TextBox txtSpecialization = null!;
        private NumericUpDown numExperience = null!;
        private TextBox txtBranch = null!;
        private TextBox txtBio = null!;
        private string _errSpec = string.Empty;
        private string _errExp = string.Empty;
        private string _errBio = string.Empty;
        private string _bioCountText = "0/1000 ký tự. Mô tả kinh nghiệm và chứng chỉ giúp học viên tin tưởng hơn.";
        private int _coachExpX = 358;
        private int _coachBranchX = 510;
        private int _coachSpecW = 320;
        private int _coachExpW = 140;
        private int _coachInnerW = 660;

        // Profile action buttons placed directly on pnlMainWrapper
        private Button btnSave = null!;
        private Button btnReset = null!;

        // Security Card (captions, badges, 4 rounded input frames, strength bar & errors painted directly on card -> only 8 child HWNDs)
        private CachedCardPanel pnlSecurityCard = null!;
        private TextBox txtUsername = null!;
        private TextBox txtCurrentPass = null!;
        private TextBox txtNewPass = null!;
        private TextBox txtConfirmPass = null!;
        private EyeToggleControl eyeCurrentPass = null!;
        private EyeToggleControl eyeNewPass = null!;
        private EyeToggleControl eyeConfirmPass = null!;
        private Button btnChangePassword = null!;

        private Rectangle _rectUsernameBox;
        private Rectangle _rectCurrentPassBox;
        private Rectangle _rectNewPassBox;
        private Rectangle _rectConfirmPassBox;
        private Rectangle _rectStrengthTrack;
        private Rectangle _rectSecurityHint;
        private int _secHalfW = 320;
        private int _secRightHalfW = 320;
        private int _secRightColX = 358;

        private bool _focusCurrentPass;
        private bool _focusNewPass;
        private bool _focusConfirmPass;
        private string _errCurrentPass = string.Empty;
        private string _errNewPass = string.Empty;
        private string _errConfirmPass = string.Empty;
        private float _passwordStrengthRatio = 0f;
        private Color _passwordStrengthColor = PTUITheme.Red;
        private string _passwordStrengthText = "Độ mạnh: Chưa nhập";
        private Color _passwordStrengthTextColor = PTUITheme.TextMuted;

        public event Action? OnProfileSaved;

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.Style |= 0x02000000; // WS_CLIPCHILDREN (không bật WS_EX_COMPOSITED để giữ mượt ScrollWindowEx)
                return cp;
            }
        }

        public ucThongTinCaNhan() : this(1)
        {
        }

        public ucThongTinCaNhan(int ptId)
        {
            _ptId = ptId > 0 ? ptId : 1;
            InitializeComponent();
            this.AutoScaleMode = AutoScaleMode.None;
            this.Dock = DockStyle.Fill;
            this.DoubleBuffered = true;
            this.ResizeRedraw = false;
            this.BackColor = PTUITheme.BgDark;

            pnlScrollHost.Dock = DockStyle.Fill;
            pnlScrollHost.ConfigureSmoothVerticalScroll();
            BuildUI();
            LoadProfileData();

            PTPortalSync.DataChanged += OnSharedDataChanged;
            this.Disposed += (s, e) =>
            {
                PTPortalSync.DataChanged -= OnSharedDataChanged;
                DetachParentFormEvents();
                DisposeAvatarImages();
                _fontPreviewName.Dispose();
                _fontStatVal.Dispose();
                _fontStatLbl.Dispose();
                _fontError.Dispose();
                _fontBadge.Dispose();
            };

            this.Load += (s, e) =>
            {
                HookParentFormEvents();
                RelayoutResponsive(force: true);
                ScheduleDeferredRelayout();
            };
            this.ParentChanged += (s, e) => HookParentFormEvents();
            this.SizeChanged += (s, e) => RelayoutResponsive();
            this.VisibleChanged += (s, e) =>
            {
                if (Visible && !IsDisposed)
                {
                    HookParentFormEvents();
                    ScheduleDeferredRelayout();
                }
            };
            pnlScrollHost.SizeChanged += (s, e) => RelayoutResponsive();
        }

        private void HookParentFormEvents()
        {
            Form? parentForm = this.FindForm();
            if (parentForm == _hookedParentForm) return;

            DetachParentFormEvents();
            _hookedParentForm = parentForm;
            if (_hookedParentForm != null)
            {
                _lastParentWindowState = _hookedParentForm.WindowState;
                _hookedParentForm.SizeChanged += ParentForm_SizeChanged;
                _hookedParentForm.ResizeEnd += ParentForm_ResizeEnd;
            }
        }

        private void DetachParentFormEvents()
        {
            if (_hookedParentForm != null)
            {
                _hookedParentForm.SizeChanged -= ParentForm_SizeChanged;
                _hookedParentForm.ResizeEnd -= ParentForm_ResizeEnd;
                _hookedParentForm = null;
            }
        }

        private void ParentForm_SizeChanged(object? sender, EventArgs e)
        {
            if (_hookedParentForm == null || IsDisposed) return;

            if (_hookedParentForm.WindowState != _lastParentWindowState)
            {
                _lastParentWindowState = _hookedParentForm.WindowState;
                if (_hookedParentForm.WindowState != FormWindowState.Minimized)
                {
                    ScheduleDeferredRelayout(force: true);
                }
            }
        }

        private void ParentForm_ResizeEnd(object? sender, EventArgs e)
        {
            if (!IsDisposed && Visible)
            {
                ScheduleDeferredRelayout(force: false);
            }
        }

        private void ScheduleDeferredRelayout(bool force = false)
        {
            if (IsDisposed || !IsHandleCreated) return;
            if (force) _relayoutDeferredForce = true;
            if (_relayoutDeferredQueued) return;
            _relayoutDeferredQueued = true;
            BeginInvoke(new Action(() =>
            {
                bool runForce = _relayoutDeferredForce;
                _relayoutDeferredQueued = false;
                _relayoutDeferredForce = false;
                if (!IsDisposed && Visible)
                {
                    RelayoutResponsive(runForce);
                }
            }));
        }

        private void DisposeAvatarImages()
        {
            if (picAvatar != null)
            {
                picAvatar.Image = null;
            }
            _cachedAvatarBitmap?.Dispose();
            _cachedAvatarBitmap = null;
            _sourceAvatarImage?.Dispose();
            _sourceAvatarImage = null;
        }

        private void OnSharedDataChanged()
        {
            if (IsDisposed) return;
            if (InvokeRequired)
            {
                BeginInvoke(new Action(RefreshStatsOnly));
                return;
            }
            RefreshStatsOnly();
        }

        private void RefreshStatsOnly()
        {
            var latest = _profileService.GetProfile(_savedProfile.PTID > 0 ? _savedProfile.PTID : _ptId);
            _savedProfile.MemberCount = latest.MemberCount;
            _savedProfile.CompletedSessions = latest.CompletedSessions;
            _savedProfile.UpcomingSessions = latest.UpcomingSessions;
            pnlPreviewCard?.Invalidate(_rectStatsBox);
        }

        // =========================================================================
        // UI CONSTRUCTION (FLAT HWND TREE)
        // =========================================================================
        private void BuildUI()
        {
            pnlMainWrapper = new SmoothScrollPanel
            {
                Dock = DockStyle.None,
                Anchor = AnchorStyles.Top | AnchorStyles.Left,
                Location = Point.Empty,
                Width = 1060,
                Height = 1100,
                BackColor = PTUITheme.BgDark
            };

            BuildToastBanner();
            BuildLeftPreviewCard();
            BuildContactCard();
            BuildCoachCard();
            BuildProfileActionButtons();
            BuildSecurityCard();

            pnlMainWrapper.Controls.AddRange(new Control[]
            {
                pnlToast,
                pnlPreviewCard,
                pnlContactCard,
                pnlCoachCard,
                btnSave,
                btnReset,
                pnlSecurityCard
            });

            pnlScrollHost.Controls.Add(pnlMainWrapper);
        }

        private void BuildToastBanner()
        {
            pnlToast = new CachedCardPanel(radius: 8)
            {
                Location = new Point(0, 0),
                Size = new Size(1060, 44),
                BackColor = PTUITheme.BgDark,
                CardFillColor = Color.FromArgb(22, 36, 20),
                CardBorderColor = Color.FromArgb(80, 204, 255, 0),
                Visible = false
            };

            pnlToast.Paint += (s, e) =>
            {
                Rectangle r = pnlToast.ClientRectangle;
                Color accent = _toastIsSuccess ? PTUITheme.PrimaryLime : PTUITheme.Red;
                Color textCol = _toastIsSuccess ? PTUITheme.PrimaryLime : Color.FromArgb(255, 179, 179);

                using (var bAccent = new SolidBrush(accent))
                {
                    e.Graphics.FillRectangle(bAccent, 0, 4, 4, Math.Max(1, r.Height - 8));
                }

                Rectangle textRect = new Rectangle(16, 4, Math.Max(80, btnCloseToast.Left - 24), r.Height - 8);
                TextRenderer.DrawText(e.Graphics, _toastMessage, PTUITheme.FontRegular, textRect, textCol,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
            };

            btnCloseToast = new Button
            {
                Text = "✕",
                FlatStyle = FlatStyle.Flat,
                ForeColor = PTUITheme.TextMuted,
                BackColor = Color.FromArgb(22, 36, 20),
                Font = PTUITheme.FontSmallBold,
                Size = new Size(30, 30),
                Location = new Point(1022, 7),
                Cursor = Cursors.Hand,
                UseMnemonic = false
            };
            btnCloseToast.FlatAppearance.BorderSize = 0;
            btnCloseToast.Click += (s, e) => HideToast();

            pnlToast.Controls.Add(btnCloseToast);
        }

        private void BuildLeftPreviewCard()
        {
            pnlPreviewCard = new CachedCardPanel(radius: 12)
            {
                Location = new Point(0, 0),
                Size = new Size(336, 468),
                BackColor = PTUITheme.BgDark
            };
            pnlPreviewCard.Paint += PnlPreviewCard_Paint;

            picAvatar = new PictureBox
            {
                Location = new Point(88, 20),
                Size = new Size(AvatarDisplaySize, AvatarDisplaySize),
                SizeMode = PictureBoxSizeMode.Normal,
                BackColor = PTUITheme.CardBg,
                BorderStyle = BorderStyle.None,
                Cursor = Cursors.Hand
            };
            picAvatar.Click += (s, e) => ChooseNewAvatar();

            btnCamera = new Button
            {
                Text = "",
                Size = new Size(38, 38),
                Location = new Point(picAvatar.Right - 36, picAvatar.Bottom - 36),
                BackColor = PTUITheme.CardBg,
                ForeColor = Color.Black,
                FlatStyle = FlatStyle.Flat,
                Cursor = Cursors.Hand,
                UseMnemonic = false
            };
            btnCamera.FlatAppearance.BorderSize = 0;
            btnCamera.FlatAppearance.MouseOverBackColor = PTUITheme.CardBg;
            btnCamera.FlatAppearance.MouseDownBackColor = PTUITheme.CardBg;
            bool cameraHovered = false;
            btnCamera.Paint += (s, e) =>
            {
                Graphics g = e.Graphics;
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.Clear(PTUITheme.CardBg);

                Rectangle circleRect = new Rectangle(2, 2, btnCamera.Width - 5, btnCamera.Height - 5);
                using (var b = new SolidBrush(cameraHovered ? PTUITheme.LimeHover : PTUITheme.PrimaryLime))
                {
                    g.FillEllipse(b, circleRect);
                }
                using (var ringPen = new Pen(PTUITheme.CardBg, 2f))
                {
                    g.DrawEllipse(ringPen, circleRect);
                }

                int cx = btnCamera.Width / 2;
                int cy = btnCamera.Height / 2;
                using var p = new Pen(Color.Black, 1.7f);
                g.DrawRoundedRectangle(p, new Rectangle(cx - 8, cy - 4, 16, 11), 2);
                g.DrawEllipse(p, cx - 3, cy - 1, 6, 6);
                g.DrawLine(p, cx - 3, cy - 4, cx - 2, cy - 7);
                g.DrawLine(p, cx - 2, cy - 7, cx + 2, cy - 7);
                g.DrawLine(p, cx + 2, cy - 7, cx + 3, cy - 4);
            };
            btnCamera.MouseEnter += (s, e) => { cameraHovered = true; btnCamera.Invalidate(); };
            btnCamera.MouseLeave += (s, e) => { cameraHovered = false; btnCamera.Invalidate(); };
            btnCamera.Click += (s, e) => ChooseNewAvatar();

            btnChoosePhoto = CreateStyledButton("Chọn ảnh mới", false, 118, 36);
            btnChoosePhoto.Click += (s, e) => ChooseNewAvatar();

            btnUndoPhoto = CreateStyledButton("Huỷ ảnh chọn", false, 114, 36);
            btnUndoPhoto.Visible = false;
            btnUndoPhoto.Click += (s, e) => UndoSelectedAvatar();

            btnDeletePhoto = CreateDangerButton("Xoá ảnh", 86, 36);
            btnDeletePhoto.Visible = false;
            btnDeletePhoto.Click += (s, e) => DeleteSavedAvatar();

            pnlPreviewCard.Controls.AddRange(new Control[]
            {
                picAvatar,
                btnCamera,
                btnChoosePhoto,
                btnUndoPhoto,
                btnDeletePhoto
            });
            btnCamera.BringToFront();
        }

        private void PnlPreviewCard_Paint(object? sender, PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            Rectangle clip = e.ClipRectangle;

            if (clip.IntersectsWith(new Rectangle(0, 0, 38, 38)))
            {
                using var pLime = new Pen(PTUITheme.PrimaryLime, 2.5f);
                g.DrawLine(pLime, 1, 12, 1, 1);
                g.DrawLine(pLime, 1, 1, 34, 1);
                g.DrawLine(pLime, 1, 1, 1, 34);
            }

            if (clip.IntersectsWith(_rectPreviewHint))
            {
                TextRenderer.DrawText(g, "Học viên thấy bạn như thế này", PTUITheme.FontSmall, _rectPreviewHint, PTUITheme.TextMuted,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
            }

            if (clip.IntersectsWith(_rectPreviewName))
            {
                TextRenderer.DrawText(g, _previewNameText, _fontPreviewName, _rectPreviewName, PTUITheme.TextWhite,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
            }

            if (clip.IntersectsWith(_rectPreviewSpec))
            {
                TextRenderer.DrawText(g, _previewSpecText, PTUITheme.FontBold, _rectPreviewSpec, PTUITheme.PrimaryLime,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
            }

            if (clip.IntersectsWith(_rectStatsBox) && _rectStatsBox.Width > 30)
            {
                string staffCode = $"PT-{_ptId}";
                string branchName = string.IsNullOrWhiteSpace(_savedProfile.BranchName) ? "Chưa cập nhật" : _savedProfile.BranchName;

                int rowH = Math.Max(22, _rectStatsBox.Height / 2);
                Rectangle row1 = new Rectangle(_rectStatsBox.X, _rectStatsBox.Y + 4, _rectStatsBox.Width, rowH);
                Rectangle row2 = new Rectangle(_rectStatsBox.X, _rectStatsBox.Y + 4 + rowH, _rectStatsBox.Width, rowH);

                TextRenderer.DrawText(g, $"Mã PT: {staffCode}", PTUITheme.FontBold, row1, PTUITheme.PrimaryLime,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
                TextRenderer.DrawText(g, $"Chi nhánh làm việc: {branchName}", PTUITheme.FontRegular, row2, PTUITheme.TextWhite,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
            }

            if (clip.IntersectsWith(_rectAvatarNote))
            {
                TextRenderer.DrawText(g, _avatarNoteText, PTUITheme.FontSmall, _rectAvatarNote, _avatarNoteColor,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.Top | TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix);
            }
        }

        private void DrawMiniStat(Graphics g, Rectangle bounds, string label, string value, Color valueColor)
        {
            Rectangle valRect = new Rectangle(bounds.X, bounds.Y + 8, bounds.Width, 30);
            Rectangle lblRect = new Rectangle(bounds.X, bounds.Y + 40, bounds.Width, 18);

            TextRenderer.DrawText(g, value, _fontStatVal, valRect, valueColor,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
            TextRenderer.DrawText(g, label, _fontStatLbl, lblRect, PTUITheme.TextMuted,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
        }

        private void BuildContactCard()
        {
            pnlContactCard = new CachedCardPanel(radius: 12)
            {
                Location = new Point(360, 0),
                Size = new Size(700, 290),
                BackColor = PTUITheme.BgDark
            };
            pnlContactCard.Paint += PnlContactCard_Paint;

            txtFullName = CreateDarkTextBox(20, 74, 320, 100);
            txtFullName.TextChanged += (s, e) =>
            {
                if (_isLoadingData) return;
                string val = txtFullName.Text.Trim();
                _previewNameText = string.IsNullOrWhiteSpace(val) ? "HỌ VÀ TÊN" : val.ToUpperInvariant();
                _errFullName = string.Empty;
                pnlPreviewCard.Invalidate(_rectPreviewName);
                pnlContactCard.Invalidate(new Rectangle(20, 106, _contactHalfW, 20));
                if (_sourceAvatarImage == null) RebuildCachedAvatarBitmap();
            };

            txtPhone = CreateDarkTextBox(360, 74, 320, 15);
            txtPhone.PlaceholderText = "0988123456";
            txtPhone.TextChanged += (s, e) =>
            {
                if (_isLoadingData || string.IsNullOrEmpty(_errPhone)) return;
                _errPhone = string.Empty;
                pnlContactCard.Invalidate(new Rectangle(_contactRightColX, 106, _contactInnerW - _contactHalfW, 20));
            };

            cboGender = new ComboBox
            {
                Location = new Point(20, 154),
                Width = 320,
                Height = 32
            };
            cboGender.Items.AddRange(new object[] { "Nam", "Nữ", "Khác" });
            PTUITheme.StyleDarkComboBox(cboGender);

            dtpDateOfBirth = new DateTimePicker
            {
                Location = new Point(360, 156),
                Width = 320,
                Format = DateTimePickerFormat.Custom,
                CustomFormat = "dd/MM/yyyy",
                Font = PTUITheme.FontRegular,
                CalendarForeColor = Color.White,
                CalendarMonthBackground = PTUITheme.CardBg
            };
            dtpDateOfBirth.ValueChanged += (s, e) =>
            {
                if (_isLoadingData || string.IsNullOrEmpty(_errDob)) return;
                _errDob = string.Empty;
                pnlContactCard.Invalidate(new Rectangle(_contactRightColX, 186, _contactInnerW - _contactHalfW, 20));
            };

            txtEmail = CreateDarkTextBox(20, 230, 660, 100);
            txtEmail.ReadOnly = true;
            txtEmail.BackColor = ReadOnlyFill;
            txtEmail.ForeColor = PTUITheme.TextMuted;
            txtEmail.TabStop = false;

            pnlContactCard.Controls.AddRange(new Control[]
            {
                txtFullName,
                txtPhone,
                cboGender,
                dtpDateOfBirth,
                txtEmail
            });
        }

        private void PnlContactCard_Paint(object? sender, PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            Rectangle clip = e.ClipRectangle;
            int w = pnlContactCard.ClientSize.Width;
            int rightW = Math.Max(80, _contactInnerW - _contactHalfW - 18);

            DrawSectionHeader(g, clip, w, "THÔNG TIN LIÊN HỆ");

            DrawFieldCaption(g, clip, "Họ và tên *", 20, 52, _contactHalfW);
            DrawFieldCaption(g, clip, "Số điện thoại", _contactRightColX, 52, rightW);
            DrawFieldError(g, clip, _errFullName, 20, 108, _contactHalfW);
            DrawFieldError(g, clip, _errPhone, _contactRightColX, 108, rightW);

            DrawFieldCaption(g, clip, "Giới tính", 20, 132, _contactHalfW);
            DrawFieldCaption(g, clip, "Ngày sinh", _contactRightColX, 132, rightW);
            DrawFieldError(g, clip, _errDob, _contactRightColX, 188, rightW);

            DrawFieldCaption(g, clip, "Email đăng nhập  [CỐ ĐỊNH]", 20, 208, _contactInnerW);
            Rectangle hintRect = new Rectangle(20, 264, _contactInnerW, 18);
            if (clip.IntersectsWith(hintRect))
            {
                TextRenderer.DrawText(g,
                    "Email dùng để đăng nhập và nhận thông báo hệ thống. Liên hệ Admin nếu cần thay đổi.",
                    PTUITheme.FontSmall, hintRect, PTUITheme.TextDarkMuted,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
            }
        }

        private void BuildCoachCard()
        {
            pnlCoachCard = new CachedCardPanel(radius: 12)
            {
                Location = new Point(360, 306),
                Size = new Size(700, 304),
                BackColor = PTUITheme.BgDark
            };
            pnlCoachCard.Paint += PnlCoachCard_Paint;

            txtSpecialization = CreateDarkTextBox(20, 74, 320, 200);
            txtSpecialization.PlaceholderText = "Ví dụ: Tăng cơ, giảm mỡ, HIIT";
            txtSpecialization.TextChanged += (s, e) =>
            {
                if (_isLoadingData) return;
                string val = txtSpecialization.Text.Trim();
                _previewSpecText = string.IsNullOrWhiteSpace(val) ? "Chuyên môn huấn luyện" : val;
                _errSpec = string.Empty;
                pnlPreviewCard.Invalidate(_rectPreviewSpec);
                pnlCoachCard.Invalidate(new Rectangle(20, 106, _coachSpecW, 20));
            };

            numExperience = new NumericUpDown
            {
                Location = new Point(360, 75),
                Width = 140,
                Minimum = 0,
                Maximum = 50,
                Font = PTUITheme.FontRegular,
                BackColor = PTUITheme.InputBg,
                ForeColor = PTUITheme.TextWhite,
                BorderStyle = BorderStyle.FixedSingle
            };
            numExperience.ValueChanged += (s, e) =>
            {
                if (_isLoadingData || string.IsNullOrEmpty(_errExp)) return;
                _errExp = string.Empty;
                pnlCoachCard.Invalidate(new Rectangle(_coachExpX, 106, _coachExpW, 20));
            };

            txtBranch = CreateDarkTextBox(516, 74, 164, 100);
            txtBranch.ReadOnly = true;
            txtBranch.BackColor = ReadOnlyFill;
            txtBranch.ForeColor = PTUITheme.TextMuted;
            txtBranch.TabStop = false;

            txtBio = new TextBox
            {
                Location = new Point(20, 152),
                Width = 660,
                Height = 104,
                Multiline = true,
                ScrollBars = ScrollBars.Vertical,
                MaxLength = 1000,
                Font = PTUITheme.FontRegular,
                BackColor = PTUITheme.InputBg,
                ForeColor = PTUITheme.TextWhite,
                BorderStyle = BorderStyle.FixedSingle,
                PlaceholderText = "Kinh nghiệm, chứng chỉ, phong cách huấn luyện (ví dụ: 5 năm kinh nghiệm, chứng chỉ NASM-CPT...)"
            };
            txtBio.TextChanged += (s, e) =>
            {
                _bioCountText = $"{txtBio.Text.Length}/1000 ký tự. Mô tả kinh nghiệm và chứng chỉ giúp học viên tin tưởng hơn.";
                if (!_isLoadingData) _errBio = string.Empty;
                pnlCoachCard.Invalidate(new Rectangle(20, 260, _coachInnerW, 40));
            };

            pnlCoachCard.Controls.AddRange(new Control[]
            {
                txtSpecialization,
                numExperience,
                txtBranch,
                txtBio
            });
        }

        private void PnlCoachCard_Paint(object? sender, PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            Rectangle clip = e.ClipRectangle;
            int w = pnlCoachCard.ClientSize.Width;

            DrawSectionHeader(g, clip, w, "HỒ SƠ HUẤN LUYỆN VIÊN");

            DrawFieldCaption(g, clip, "Chuyên môn *", 20, 52, _coachSpecW);
            DrawFieldCaption(g, clip, "Số năm kinh nghiệm", _coachExpX, 52, _coachExpW);
            DrawFieldCaption(g, clip, "Cơ sở công tác", _coachBranchX, 52, Math.Max(80, w - 20 - _coachBranchX));
            DrawFieldError(g, clip, _errSpec, 20, 108, _coachSpecW);
            DrawFieldError(g, clip, _errExp, _coachExpX, 108, _coachExpW);

            DrawFieldCaption(g, clip, "Giới thiệu bản thân", 20, 130, _coachInnerW);

            Rectangle bioCountRect = new Rectangle(20, 262, _coachInnerW, 18);
            if (clip.IntersectsWith(bioCountRect))
            {
                TextRenderer.DrawText(g, _bioCountText, PTUITheme.FontSmall, bioCountRect, PTUITheme.TextMuted,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
            }

            DrawFieldError(g, clip, _errBio, 20, 280, _coachInnerW);
        }

        private void BuildProfileActionButtons()
        {
            btnSave = CreateStyledButton("Lưu thay đổi", true, 150, 40);
            btnSave.Click += BtnSave_Click;

            btnReset = CreateStyledButton("Hủy bỏ", false, 110, 40);
            btnReset.Click += (s, e) =>
            {
                LoadProfileData();
                ShowToast("Đã hủy bỏ các thay đổi chưa lưu.", true);
            };

            txtFullName.TextChanged += (s, e) => UpdateSaveButtonState();
            txtPhone.TextChanged += (s, e) => UpdateSaveButtonState();
            cboGender.SelectedIndexChanged += (s, e) => UpdateSaveButtonState();
            dtpDateOfBirth.ValueChanged += (s, e) => UpdateSaveButtonState();
            txtEmail.TextChanged += (s, e) => UpdateSaveButtonState();
            txtSpecialization.TextChanged += (s, e) => UpdateSaveButtonState();
            numExperience.ValueChanged += (s, e) => UpdateSaveButtonState();
            txtBio.TextChanged += (s, e) => UpdateSaveButtonState();
        }

        private void UpdateSaveButtonState()
        {
            if (_isLoadingData || btnSave == null || _savedProfile == null) return;

            bool hasChanges =
                !string.Equals(txtFullName.Text.Trim(), (_savedProfile.FullName ?? string.Empty).Trim(), StringComparison.Ordinal) ||
                !string.Equals(txtPhone.Text.Trim(), (_savedProfile.Phone ?? string.Empty).Trim(), StringComparison.Ordinal) ||
                !string.Equals(cboGender.SelectedItem?.ToString() ?? string.Empty, (_savedProfile.Gender ?? string.Empty).Trim(), StringComparison.Ordinal) ||
                dtpDateOfBirth.Value.Date != _savedProfile.DateOfBirth.Date ||
                !string.Equals(txtEmail.Text.Trim(), (_savedProfile.Email ?? string.Empty).Trim(), StringComparison.Ordinal) ||
                !string.Equals(txtSpecialization.Text.Trim(), (_savedProfile.Specialization ?? string.Empty).Trim(), StringComparison.Ordinal) ||
                (int)numExperience.Value != Math.Clamp(_savedProfile.Experience, 0, 50) ||
                !string.Equals(txtBio.Text.Trim(), (_savedProfile.Bio ?? string.Empty).Trim(), StringComparison.Ordinal) ||
                !string.IsNullOrWhiteSpace(_pendingAvatarPath);

            btnSave.Enabled = hasChanges;
            if (hasChanges)
            {
                btnSave.BackColor = PTUITheme.PrimaryLime;
                btnSave.ForeColor = Color.Black;
            }
            else
            {
                btnSave.BackColor = Color.FromArgb(35, 39, 52);
                btnSave.ForeColor = PTUITheme.TextMuted;
            }
        }

        private void BuildSecurityCard()
        {
            pnlSecurityCard = new CachedCardPanel(radius: 12)
            {
                Location = new Point(360, 688),
                Size = new Size(700, 346),
                BackColor = PTUITheme.BgDark
            };
            pnlSecurityCard.Paint += PnlSecurityCard_Paint;
            pnlSecurityCard.MouseDown += PnlSecurityCard_MouseDown;

            txtUsername = CreateBorderlessInput(isPassword: false, isReadOnly: true);
            txtUsername.MaxLength = 50;

            txtCurrentPass = CreateBorderlessInput(isPassword: true, isReadOnly: false, placeholder: "Nhập mật khẩu hiện tại...");
            txtCurrentPass.GotFocus += (s, e) => { _focusCurrentPass = true; pnlSecurityCard.Invalidate(_rectCurrentPassBox); };
            txtCurrentPass.LostFocus += (s, e) => { _focusCurrentPass = false; pnlSecurityCard.Invalidate(_rectCurrentPassBox); };
            txtCurrentPass.TextChanged += (s, e) =>
            {
                if (_isLoadingData || string.IsNullOrEmpty(_errCurrentPass)) return;
                _errCurrentPass = string.Empty;
                pnlSecurityCard.Invalidate(new Rectangle(_secRightColX, 80, _secRightHalfW, 66));
            };

            eyeCurrentPass = CreateEyeToggleFor(txtCurrentPass);

            txtNewPass = CreateBorderlessInput(isPassword: true, isReadOnly: false, placeholder: "Tối thiểu 6 ký tự...");
            txtNewPass.GotFocus += (s, e) => { _focusNewPass = true; pnlSecurityCard.Invalidate(_rectNewPassBox); };
            txtNewPass.LostFocus += (s, e) => { _focusNewPass = false; pnlSecurityCard.Invalidate(_rectNewPassBox); };
            txtNewPass.TextChanged += (s, e) =>
            {
                if (_isLoadingData) return;
                _errNewPass = string.Empty;
                UpdatePasswordStrengthIndicator();
            };

            eyeNewPass = CreateEyeToggleFor(txtNewPass);

            txtConfirmPass = CreateBorderlessInput(isPassword: true, isReadOnly: false, placeholder: "Nhập lại mật khẩu mới...");
            txtConfirmPass.GotFocus += (s, e) => { _focusConfirmPass = true; pnlSecurityCard.Invalidate(_rectConfirmPassBox); };
            txtConfirmPass.LostFocus += (s, e) => { _focusConfirmPass = false; pnlSecurityCard.Invalidate(_rectConfirmPassBox); };
            txtConfirmPass.TextChanged += (s, e) =>
            {
                if (_isLoadingData || string.IsNullOrEmpty(_errConfirmPass)) return;
                _errConfirmPass = string.Empty;
                pnlSecurityCard.Invalidate(new Rectangle(_secRightColX, 174, _secRightHalfW, 70));
            };

            eyeConfirmPass = CreateEyeToggleFor(txtConfirmPass);

            btnChangePassword = CreateAccentOutlineButton("Cập nhật mật khẩu", 188, 40);
            btnChangePassword.Location = new Point(20, 286);
            btnChangePassword.Click += BtnChangePassword_Click;

            pnlSecurityCard.Controls.AddRange(new Control[]
            {
                txtUsername,
                txtCurrentPass, eyeCurrentPass,
                txtNewPass, eyeNewPass,
                txtConfirmPass, eyeConfirmPass,
                btnChangePassword
            });
        }

        private static TextBox CreateBorderlessInput(bool isPassword, bool isReadOnly, string placeholder = "")
        {
            return new TextBox
            {
                BorderStyle = BorderStyle.None,
                Font = PTUITheme.FontRegular,
                MaxLength = 100,
                ReadOnly = isReadOnly,
                TabStop = !isReadOnly,
                BackColor = isReadOnly ? ReadOnlyFill : PTUITheme.InputBg,
                ForeColor = isReadOnly ? ReadOnlyText : PTUITheme.TextWhite,
                UseSystemPasswordChar = isPassword,
                PlaceholderText = placeholder
            };
        }

        private static EyeToggleControl CreateEyeToggleFor(TextBox target)
        {
            var eye = new EyeToggleControl(PTUITheme.InputBg) { Size = new Size(30, 30) };
            eye.Click += (s, e) =>
            {
                target.UseSystemPasswordChar = !target.UseSystemPasswordChar;
                eye.IsRevealed = !target.UseSystemPasswordChar;
                target.Focus();
                target.SelectionStart = target.TextLength;
            };
            return eye;
        }

        private void PnlSecurityCard_MouseDown(object? sender, MouseEventArgs e)
        {
            if (_rectCurrentPassBox.Contains(e.Location)) txtCurrentPass.Focus();
            else if (_rectNewPassBox.Contains(e.Location)) txtNewPass.Focus();
            else if (_rectConfirmPassBox.Contains(e.Location)) txtConfirmPass.Focus();
        }

        private void PnlSecurityCard_Paint(object? sender, PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            Rectangle clip = e.ClipRectangle;
            int w = pnlSecurityCard.ClientSize.Width;

            DrawSectionHeader(g, clip, w, "BẢO MẬT & ĐỔI MẬT KHẨU");

            // Row 1 Left: Tên đăng nhập + badge "Cố định"
            Rectangle lblUserRect = new Rectangle(20, 56, _secHalfW, 20);
            if (clip.IntersectsWith(lblUserRect))
            {
                const string userCaption = "Tên đăng nhập";
                int capW = TextRenderer.MeasureText(g, userCaption, PTUITheme.FontSmallBold, Size.Empty, TextFormatFlags.NoPrefix).Width;
                TextRenderer.DrawText(g, userCaption, PTUITheme.FontSmallBold, new Rectangle(20, 56, capW, 20), PTUITheme.TextMuted,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);

                Rectangle badgeRect = new Rectangle(20 + capW + 8, 57, 54, 18);
                PTUITheme.DrawCard(g, badgeRect, radius: 9, Color.FromArgb(26, 31, 44), Color.FromArgb(44, 52, 70));
                TextRenderer.DrawText(g, "Cố định", _fontBadge, badgeRect, Color.FromArgb(136, 148, 170),
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
            }

            // Row 1 Right: Mật khẩu hiện tại *
            DrawRequiredCaption(g, clip, "Mật khẩu hiện tại", _secRightColX, 56, _secRightHalfW);

            // Row 2 Left & Right captions
            DrawRequiredCaption(g, clip, "Mật khẩu mới", 20, 150, _secHalfW);
            DrawRequiredCaption(g, clip, "Xác nhận mật khẩu mới", _secRightColX, 150, _secRightHalfW);

            // Draw 4 rounded input frames directly on card (replaces 4 SecurityInputBox HWNDs)
            DrawSecurityInputFrame(g, clip, _rectUsernameBox, ReadOnlyFill, isReadOnly: true, isFocused: false, hasError: false);
            DrawSecurityInputFrame(g, clip, _rectCurrentPassBox, PTUITheme.InputBg, isReadOnly: false, isFocused: _focusCurrentPass, hasError: !string.IsNullOrEmpty(_errCurrentPass));
            DrawSecurityInputFrame(g, clip, _rectNewPassBox, PTUITheme.InputBg, isReadOnly: false, isFocused: _focusNewPass, hasError: !string.IsNullOrEmpty(_errNewPass));
            DrawSecurityInputFrame(g, clip, _rectConfirmPassBox, PTUITheme.InputBg, isReadOnly: false, isFocused: _focusConfirmPass, hasError: !string.IsNullOrEmpty(_errConfirmPass));

            // Password strength track (5px pill) + label
            if (clip.IntersectsWith(_rectStrengthTrack) && _rectStrengthTrack.Width > 4)
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                var trackRect = new RectangleF(_rectStrengthTrack.X, _rectStrengthTrack.Y, _rectStrengthTrack.Width, _rectStrengthTrack.Height);
                using (var trackPath = CreatePillPath(trackRect))
                using (var trackBrush = new SolidBrush(DividerColor))
                {
                    g.FillPath(trackBrush, trackPath);
                }

                if (_passwordStrengthRatio > 0f)
                {
                    float fillW = Math.Max(_rectStrengthTrack.Height, _rectStrengthTrack.Width * Math.Clamp(_passwordStrengthRatio, 0f, 1f));
                    var fillRect = new RectangleF(_rectStrengthTrack.X, _rectStrengthTrack.Y, Math.Min(_rectStrengthTrack.Width, fillW), _rectStrengthTrack.Height);
                    using var fillPath = CreatePillPath(fillRect);
                    using var fillBrush = new SolidBrush(_passwordStrengthColor);
                    g.FillPath(fillBrush, fillPath);
                }
            }

            Rectangle strengthLblRect = new Rectangle(20, 231, _secHalfW, 20);
            if (clip.IntersectsWith(strengthLblRect))
            {
                TextRenderer.DrawText(g, _passwordStrengthText, _fontError, strengthLblRect, _passwordStrengthTextColor,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
            }

            // Inline error messages
            DrawFieldError(g, clip, _errCurrentPass, _secRightColX, 124, _secRightHalfW);
            DrawFieldError(g, clip, _errNewPass, 20, 254, _secHalfW);
            DrawFieldError(g, clip, _errConfirmPass, _secRightColX, 220, _secRightHalfW);

            // Hint beside button
            if (_rectSecurityHint.Width >= 120 && clip.IntersectsWith(_rectSecurityHint))
            {
                TextRenderer.DrawText(g, "Tối thiểu 6 ký tự. Nên kết hợp chữ hoa, số và ký tự đặc biệt.",
                    PTUITheme.FontSmall, _rectSecurityHint, PTUITheme.TextDarkMuted,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
            }
        }

        private static void DrawSecurityInputFrame(Graphics g, Rectangle clip, Rectangle box, Color fillColor, bool isReadOnly, bool isFocused, bool hasError)
        {
            if (box.Width <= 4 || box.Height <= 4 || !clip.IntersectsWith(box)) return;

            g.SmoothingMode = SmoothingMode.AntiAlias;
            Rectangle rect = new Rectangle(box.X, box.Y, box.Width - 1, box.Height - 1);
            using (var bgBrush = new SolidBrush(fillColor))
            {
                PTUITheme.FillRoundedRectangle(g, bgBrush, rect, 8);
            }

            Color borderColor = isReadOnly
                ? Color.FromArgb(30, 35, 48)
                : (hasError ? PTUITheme.Red : (isFocused ? PTUITheme.PrimaryLime : PTUITheme.CardBorder));
            float borderW = (!isReadOnly && (hasError || isFocused)) ? 1.25f : 1f;

            using var borderPen = new Pen(borderColor, borderW);
            PTUITheme.DrawRoundedRectangle(g, borderPen, rect, 8);
        }

        private static void DrawSectionHeader(Graphics g, Rectangle clip, int cardWidth, string title)
        {
            Rectangle headerRegion = new Rectangle(20, 12, Math.Max(1, cardWidth - 40), 34);
            if (!clip.IntersectsWith(headerRegion)) return;

            TextRenderer.DrawText(g, title, PTUITheme.FontSection, new Rectangle(20, 14, Math.Max(1, cardWidth - 40), 26),
                PTUITheme.PrimaryLime, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);

            using var linePen = new Pen(DividerColor, 1f);
            g.DrawLine(linePen, 20, 44, cardWidth - 20, 44);
        }

        private static void DrawFieldCaption(Graphics g, Rectangle clip, string text, int x, int y, int width)
        {
            Rectangle r = new Rectangle(x, y, Math.Max(40, width), 18);
            if (!clip.IntersectsWith(r)) return;
            TextRenderer.DrawText(g, text, PTUITheme.FontSmallBold, r, PTUITheme.TextMuted,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
        }

        private static void DrawRequiredCaption(Graphics g, Rectangle clip, string text, int x, int y, int width)
        {
            Rectangle r = new Rectangle(x, y, Math.Max(40, width), 20);
            if (!clip.IntersectsWith(r)) return;

            int textW = TextRenderer.MeasureText(g, text, PTUITheme.FontSmallBold, Size.Empty, TextFormatFlags.NoPrefix).Width;
            TextRenderer.DrawText(g, text, PTUITheme.FontSmallBold, new Rectangle(x, y, Math.Min(width, textW), 20), PTUITheme.TextMuted,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);

            if (textW + 10 <= width)
            {
                TextRenderer.DrawText(g, "*", PTUITheme.FontSmallBold, new Rectangle(x + textW + 2, y, 14, 20), PTUITheme.Red,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
            }
        }

        private void DrawFieldError(Graphics g, Rectangle clip, string error, int x, int y, int width)
        {
            if (string.IsNullOrEmpty(error)) return;
            Rectangle r = new Rectangle(x, y, Math.Max(40, width), 18);
            if (!clip.IntersectsWith(r)) return;
            TextRenderer.DrawText(g, error, _fontError, r, PTUITheme.Red,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
        }

        private static GraphicsPath CreatePillPath(RectangleF rect)
        {
            var path = new GraphicsPath();
            float d = Math.Min(rect.Height, rect.Width);
            if (d <= 0.5f)
            {
                path.AddRectangle(rect);
                return path;
            }
            path.AddArc(rect.X, rect.Y, d, d, 90, 180);
            path.AddArc(rect.Right - d, rect.Y, d, d, 270, 180);
            path.CloseFigure();
            return path;
        }

        // =========================================================================
        // RESPONSIVE LAYOUT (CẬP NHẬT CẢ WIDTH, HEIGHT VÀ TRẠNG THÁI HIỂN THỊ)
        // =========================================================================
        private void RelayoutResponsive(bool force = false)
        {
            if (_isRelayouting || IsDisposed || pnlScrollHost == null || pnlMainWrapper == null)
                return;

            int hostW = pnlScrollHost.ClientSize.Width;
            int hostH = pnlScrollHost.ClientSize.Height;
            if (hostW < 240 || hostH < 120)
                return;

            int stateKey = (btnUndoPhoto.Visible ? 1 : 0)
                | (btnDeletePhoto.Visible ? 2 : 0)
                | (pnlToast.Visible ? 4 : 0);

            if (!force && hostW == _lastLayoutWidth && hostH == _lastLayoutHeight && stateKey == _lastLayoutStateKey)
                return;

            _lastLayoutWidth = hostW;
            _lastLayoutHeight = hostH;
            _lastLayoutStateKey = stateKey;
            _isRelayouting = true;

            int savedScrollY = -pnlScrollHost.AutoScrollPosition.Y;
            int totalContentHeight = 0;

            this.SuspendLayout();
            pnlScrollHost.SuspendLayout();
            pnlMainWrapper.SuspendLayout();
            pnlPreviewCard.SuspendLayout();
            pnlContactCard.SuspendLayout();
            pnlCoachCard.SuspendLayout();
            pnlSecurityCard.SuspendLayout();

            try
            {
                // 1. Reset scroll về gốc 0 trước khi tính tọa độ để không cộng dồn độ lệch cuộn cũ
                pnlScrollHost.AutoScrollPosition = Point.Empty;
                pnlScrollHost.AutoScrollMinSize = Size.Empty;
                pnlScrollHost.HorizontalScroll.Maximum = 0;
                pnlScrollHost.HorizontalScroll.Enabled = false;
                pnlScrollHost.HorizontalScroll.Visible = false;

                // 2. Tính bề rộng khả dụng theo pnlScrollHost.Width trừ sẵn thanh cuộn dọc (ổn định khi scrollbar bật/tắt)
                bool compact = hostW < 960;
                int padLeft = compact ? 16 : 24;
                int padRight = compact ? 16 : 24;
                int padTop = compact ? 14 : 18;
                int padBottom = 32;

                int usableHostW = Math.Max(360, pnlScrollHost.Width - SystemInformation.VerticalScrollBarWidth);
                int availableWidth = Math.Max(360, usableHostW - padLeft - padRight);

                // 3. Panel bọc phẳng: Dock.None + Anchor Top|Left + Location = Point.Empty
                pnlMainWrapper.Dock = DockStyle.None;
                pnlMainWrapper.Anchor = AnchorStyles.Top | AnchorStyles.Left;
                pnlMainWrapper.Location = Point.Empty;

                pnlToast.Location = new Point(padLeft, padTop);
                pnlToast.Width = availableWidth;
                btnCloseToast.Location = new Point(Math.Max(40, availableWidth - 38), 7);

                int topOffset = pnlToast.Visible ? (pnlToast.Bottom + 12) : padTop;
                int rightBottom;

                if (availableWidth >= 860)
                {
                    int leftW = Math.Clamp((int)Math.Round(availableWidth * 0.31), 300, 344);
                    int gap = 20;
                    int rightX = padLeft + leftW + gap;
                    int rightW = Math.Max(460, availableWidth - leftW - gap);

                    pnlPreviewCard.Location = new Point(padLeft, topOffset);
                    pnlPreviewCard.Width = leftW;
                    LayoutPreviewCardContent(leftW, isSingleColumn: false);

                    rightBottom = LayoutRightCardsFlat(rightX, topOffset, rightW);
                }
                else
                {
                    pnlPreviewCard.Location = new Point(padLeft, topOffset);
                    pnlPreviewCard.Width = availableWidth;
                    LayoutPreviewCardContent(availableWidth, isSingleColumn: true);

                    rightBottom = LayoutRightCardsFlat(padLeft, pnlPreviewCard.Bottom + 16, availableWidth);
                }

                // 4. Tính tổng chiều cao thực tế gồm đủ 100% card Avatar, Liên hệ, Hồ sơ, nút Lưu/Hoàn tác, card Đổi mật khẩu + padding đáy
                int contentBottom = Math.Max(pnlPreviewCard.Bottom, Math.Max(rightBottom, pnlSecurityCard.Bottom));
                totalContentHeight = contentBottom + padBottom;

                pnlMainWrapper.Size = new Size(padLeft + availableWidth, totalContentHeight);
                pnlScrollHost.AutoScrollMinSize = new Size(0, totalContentHeight);
                pnlScrollHost.HorizontalScroll.Maximum = 0;
                pnlScrollHost.HorizontalScroll.Enabled = false;
                pnlScrollHost.HorizontalScroll.Visible = false;
            }
            finally
            {
                pnlSecurityCard.ResumeLayout(true);
                pnlCoachCard.ResumeLayout(true);
                pnlContactCard.ResumeLayout(true);
                pnlPreviewCard.ResumeLayout(true);
                pnlMainWrapper.ResumeLayout(true);
                pnlScrollHost.ResumeLayout(true);
                this.ResumeLayout(true);

                // 5. Flush DisplayRectangle & thanh cuộn trước khi khôi phục vị trí cuộn an toàn
                pnlScrollHost.PerformLayout();
                int scrollContentH = Math.Max(pnlScrollHost.DisplayRectangle.Height, totalContentHeight);
                int maxScrollY = Math.Max(0, scrollContentH - pnlScrollHost.ClientSize.Height);
                int targetScrollY = Math.Clamp(savedScrollY, 0, maxScrollY);
                if (targetScrollY > 0)
                {
                    pnlScrollHost.AutoScrollPosition = new Point(0, targetScrollY);
                }

                pnlPreviewCard.Invalidate();
                pnlContactCard.Invalidate();
                pnlCoachCard.Invalidate();
                pnlSecurityCard.Invalidate();
                if (pnlToast.Visible) pnlToast.Invalidate();

                _lastLayoutWidth = pnlScrollHost.ClientSize.Width;
                _lastLayoutHeight = pnlScrollHost.ClientSize.Height;
                _isRelayouting = false;
            }
        }

        private void LayoutPreviewCardContent(int cardW, bool isSingleColumn)
        {
            int contentW = Math.Min(isSingleColumn ? 360 : 312, Math.Max(240, cardW - 32));
            int leftX = Math.Max(16, (cardW - contentW) / 2);

            int avatarX = Math.Max(16, (cardW - AvatarDisplaySize) / 2);
            picAvatar.Bounds = new Rectangle(avatarX, 20, AvatarDisplaySize, AvatarDisplaySize);
            btnCamera.Location = new Point(picAvatar.Right - 36, picAvatar.Bottom - 36);

            int y = picAvatar.Bottom + 12;
            _rectPreviewHint = new Rectangle(leftX, y, contentW, 18);
            y += 22;
            _rectPreviewName = new Rectangle(leftX, y, contentW, 32);
            y += 34;
            _rectPreviewSpec = new Rectangle(leftX, y, contentW, 22);
            y += 30;

            _rectStatsBox = new Rectangle(leftX, y, contentW, 68);
            y += 80;

            var visibleButtons = new List<Button> { btnChoosePhoto };
            if (btnUndoPhoto.Visible) visibleButtons.Add(btnUndoPhoto);
            if (btnDeletePhoto.Visible) visibleButtons.Add(btnDeletePhoto);

            int btnGap = 8;
            int totalBtnW = 0;
            for (int i = 0; i < visibleButtons.Count; i++)
                totalBtnW += visibleButtons[i].Width + (i > 0 ? btnGap : 0);

            if (totalBtnW <= contentW)
            {
                int bx = leftX + (contentW - totalBtnW) / 2;
                foreach (var btn in visibleButtons)
                {
                    btn.Location = new Point(bx, y);
                    bx += btn.Width + btnGap;
                }
                y += 42;
            }
            else
            {
                int rowX = leftX;
                int rowY = y;
                foreach (var btn in visibleButtons)
                {
                    if (rowX > leftX && rowX + btn.Width > leftX + contentW)
                    {
                        rowX = leftX;
                        rowY += btn.Height + 6;
                    }
                    btn.Location = new Point(rowX, rowY);
                    rowX += btn.Width + btnGap;
                }
                y = rowY + 42;
            }

            _rectAvatarNote = new Rectangle(leftX, y + 4, contentW, 38);
            pnlPreviewCard.Height = _rectAvatarNote.Bottom + 16;
        }

        private int LayoutRightCardsFlat(int x, int startY, int rightW)
        {
            int innerW = Math.Max(300, rightW - 40);
            int colGap = 18;
            int halfW = (innerW - colGap) / 2;
            int rightHalfW = innerW - halfW - colGap;
            int rightColX = 20 + halfW + colGap;

            // Card 1: Thông tin liên hệ
            pnlContactCard.Bounds = new Rectangle(x, startY, rightW, 290);
            _contactHalfW = halfW;
            _contactRightColX = rightColX;
            _contactInnerW = innerW;

            txtFullName.Bounds = new Rectangle(20, 74, halfW, 30);
            txtPhone.Bounds = new Rectangle(rightColX, 74, rightHalfW, 30);
            cboGender.Bounds = new Rectangle(20, 154, halfW, 32);
            dtpDateOfBirth.Bounds = new Rectangle(rightColX, 156, rightHalfW, 30);
            txtEmail.Bounds = new Rectangle(20, 230, innerW, 30);

            // Card 2: Hồ sơ huấn luyện viên
            int coachY = pnlContactCard.Bottom + 16;
            pnlCoachCard.Bounds = new Rectangle(x, coachY, rightW, 304);

            // Đảm bảo nhãn "Số năm kinh nghiệm" luôn hiển thị trọn chữ ở cả cửa sổ nhỏ và DPI cao
            const TextFormatFlags captionFlags = TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix;
            int minExpCaptionW = TextRenderer.MeasureText("Số năm kinh nghiệm", PTUITheme.FontSmallBold, Size.Empty, captionFlags).Width + 12;
            int coachGap1 = 14;
            int coachGap2 = 12;
            int expW = Math.Clamp((int)Math.Round(innerW * 0.28), minExpCaptionW, Math.Max(minExpCaptionW, 175));
            int remainForSpecAndBranch = Math.Max(220, innerW - expW - coachGap1 - coachGap2);
            int specW = Math.Max(140, (int)Math.Round(remainForSpecAndBranch * 0.55));
            int branchW = Math.Max(80, innerW - specW - expW - coachGap1 - coachGap2);
            int expX = 20 + specW + coachGap1;
            int branchX = expX + expW + coachGap2;

            _coachSpecW = specW;
            _coachExpW = expW;
            _coachExpX = expX;
            _coachBranchX = branchX;
            _coachInnerW = innerW;

            txtSpecialization.Bounds = new Rectangle(20, 74, specW, 30);
            numExperience.Bounds = new Rectangle(expX, 75, expW, 30);
            txtBranch.Bounds = new Rectangle(branchX, 74, branchW, 30);
            txtBio.Bounds = new Rectangle(20, 152, innerW, 104);

            // Nút Lưu thay đổi / Hoàn tác đặt phẳng trực tiếp trên pnlMainWrapper
            int actionsY = pnlCoachCard.Bottom + 14;
            btnSave.Location = new Point(x, actionsY);
            btnReset.Location = new Point(x + btnSave.Width + 12, actionsY);

            // Card 3: Bảo mật & Đổi mật khẩu
            int secY = actionsY + btnSave.Height + 18;
            pnlSecurityCard.Bounds = new Rectangle(x, secY, rightW, 346);
            _secHalfW = halfW;
            _secRightHalfW = rightHalfW;
            _secRightColX = rightColX;

            _rectUsernameBox = new Rectangle(20, 80, halfW, 40);
            _rectCurrentPassBox = new Rectangle(rightColX, 80, rightHalfW, 40);
            _rectNewPassBox = new Rectangle(20, 174, halfW, 40);
            _rectConfirmPassBox = new Rectangle(rightColX, 174, rightHalfW, 40);
            _rectStrengthTrack = new Rectangle(20, 222, halfW, 5);

            PositionBorderlessInput(txtUsername, null, _rectUsernameBox);
            PositionBorderlessInput(txtCurrentPass, eyeCurrentPass, _rectCurrentPassBox);
            PositionBorderlessInput(txtNewPass, eyeNewPass, _rectNewPassBox);
            PositionBorderlessInput(txtConfirmPass, eyeConfirmPass, _rectConfirmPassBox);

            btnChangePassword.Location = new Point(20, 286);
            int hintW = innerW - (btnChangePassword.Width + 16);
            _rectSecurityHint = new Rectangle(btnChangePassword.Right + 14, btnChangePassword.Top + 10, Math.Max(0, hintW), 22);

            return pnlSecurityCard.Bottom;
        }

        private static void PositionBorderlessInput(TextBox txt, EyeToggleControl? eye, Rectangle frame)
        {
            const int padLeft = 12;
            int padRight = eye != null ? 40 : 12;
            int txtH = txt.PreferredHeight;
            int txtY = frame.Y + Math.Max(4, (frame.Height - txtH) / 2);

            txt.Bounds = new Rectangle(frame.X + padLeft, txtY, Math.Max(40, frame.Width - padLeft - padRight), txtH);

            if (eye != null)
            {
                eye.Location = new Point(frame.Right - 34, frame.Y + (frame.Height - eye.Height) / 2);
            }
        }

        // =========================================================================
        // DATA & BUSINESS LOGIC (GIỮ NGUYÊN 100% BLL/DAL)
        // =========================================================================
        public void LoadProfileData()
        {
            _isLoadingData = true;
            ClearAllErrors();

            _savedProfile = _profileService.GetProfile(_ptId);
            _pendingAvatarPath = null;

            txtFullName.Text = _savedProfile.FullName;
            txtPhone.Text = _savedProfile.Phone;
            cboGender.SelectedItem = cboGender.Items.Contains(_savedProfile.Gender) ? _savedProfile.Gender : "Nam";
            dtpDateOfBirth.Value = _savedProfile.DateOfBirth >= dtpDateOfBirth.MinDate
                ? _savedProfile.DateOfBirth
                : new DateTime(1995, 5, 20);
            txtEmail.Text = _savedProfile.Email;
            txtUsername.Text = !string.IsNullOrWhiteSpace(_savedProfile.Username)
                ? _savedProfile.Username
                : UserSession.Username;
            ResetPasswordInputs();

            txtSpecialization.Text = _savedProfile.Specialization;
            numExperience.Value = Math.Clamp(_savedProfile.Experience, 0, 50);
            txtBranch.Text = _savedProfile.BranchName;
            txtBio.Text = _savedProfile.Bio;
            _bioCountText = $"{txtBio.Text.Length}/1000 ký tự. Mô tả kinh nghiệm và chứng chỉ giúp học viên tin tưởng hơn.";

            _previewNameText = string.IsNullOrWhiteSpace(_savedProfile.FullName)
                ? "HỌ VÀ TÊN"
                : _savedProfile.FullName.ToUpperInvariant();
            _previewSpecText = string.IsNullOrWhiteSpace(_savedProfile.Specialization)
                ? "Chuyên môn huấn luyện"
                : _savedProfile.Specialization;

            LoadPreviewImage(_savedProfile.AvatarPath);
            UpdateAvatarActionButtons();
            _avatarNoteText = "JPG, PNG hoặc WEBP, tối đa 5 MB. Ảnh rõ mặt nhìn đẹp nhất.";
            _isLoadingData = false;
            UpdateSaveButtonState();
            _avatarNoteColor = PTUITheme.TextMuted;

            pnlPreviewCard.Invalidate();
            pnlCoachCard.Invalidate();

            _isLoadingData = false;
            ScheduleDeferredRelayout(force: false);
        }

        private void ChooseNewAvatar()
        {
            using OpenFileDialog dlg = new OpenFileDialog
            {
                Title = "Chọn ảnh đại diện PT",
                Filter = "Ảnh hỗ trợ (*.jpg;*.jpeg;*.png;*.webp)|*.jpg;*.jpeg;*.png;*.webp"
            };

            if (dlg.ShowDialog() != DialogResult.OK) return;

            var check = _profileService.ValidateAvatarFile(dlg.FileName);
            if (!check.Success)
            {
                _avatarNoteText = check.Message;
                _avatarNoteColor = PTUITheme.Red;
                pnlPreviewCard.Invalidate(_rectAvatarNote);
                return;
            }

            _pendingAvatarPath = dlg.FileName;
            LoadPreviewImage(_pendingAvatarPath);
            UpdateAvatarActionButtons();

            _avatarNoteText = "Ảnh mới sẽ được lưu khi bạn bấm \"Lưu thay đổi\".";
            _avatarNoteColor = PTUITheme.PrimaryLime;
            pnlPreviewCard.Invalidate(_rectAvatarNote);
        }

        private void UndoSelectedAvatar()
        {
            _pendingAvatarPath = null;
            LoadPreviewImage(_savedProfile.AvatarPath);
            UpdateAvatarActionButtons();

            _avatarNoteText = "JPG, PNG hoặc WEBP, tối đa 5 MB. Ảnh rõ mặt nhìn đẹp nhất.";
            _avatarNoteColor = PTUITheme.TextMuted;
            pnlPreviewCard.Invalidate(_rectAvatarNote);
        }

        private void DeleteSavedAvatar()
        {
            var confirm = MessageBox.Show(
                "Xoá ảnh đại diện hiện tại? Hồ sơ sẽ hiển thị chữ viết tắt tên của bạn.",
                "Xác Nhận Xoá Ảnh",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Question);

            if (confirm != DialogResult.Yes) return;

            var res = _profileService.DeleteAvatar(_savedProfile.PTID > 0 ? _savedProfile.PTID : _ptId);
            if (!res.Success || res.Data == null)
            {
                ShowToast($"Không thể xoá ảnh đại diện: {res.Message}", false);
                return;
            }

            _savedProfile = res.Data;
            _pendingAvatarPath = null;
            LoadPreviewImage(null);
            UpdateAvatarActionButtons();
            ShowToast(res.Message, true);
            OnProfileSaved?.Invoke();
        }

        private void BtnSave_Click(object? sender, EventArgs e)
        {
            ClearAllErrors();

            var dto = new PTProfileDto
            {
                PTID = _savedProfile.PTID > 0 ? _savedProfile.PTID : _ptId,
                AccountID = _savedProfile.AccountID,
                FullName = txtFullName.Text,
                Email = _savedProfile.Email,
                Phone = txtPhone.Text,
                Gender = cboGender.SelectedItem?.ToString() ?? "Nam",
                DateOfBirth = dtpDateOfBirth.Value,
                Specialization = txtSpecialization.Text,
                Experience = (int)numExperience.Value,
                Bio = txtBio.Text,
                BranchName = _savedProfile.BranchName
            };

            var res = _profileService.UpdateProfile(dto, _pendingAvatarPath, removeAvatar: false);
            if (!res.Success)
            {
                ApplyFieldErrors(res.FieldErrors);
                ShowToast($"Không thể lưu hồ sơ: {res.Message}", false);
                return;
            }

            if (res.Data != null)
            {
                _savedProfile = res.Data;
                _pendingAvatarPath = null;
                LoadPreviewImage(_savedProfile.AvatarPath);
                UpdateAvatarActionButtons();
            }

            _avatarNoteText = "JPG, PNG hoặc WEBP, tối đa 5 MB. Ảnh rõ mặt nhìn đẹp nhất.";
            _avatarNoteColor = PTUITheme.TextMuted;
            pnlPreviewCard.Invalidate();

            ShowToast(res.Message, true);
            OnProfileSaved?.Invoke();
        }

        private void BtnChangePassword_Click(object? sender, EventArgs e)
        {
            ClearPasswordErrors();

            int accountId = _savedProfile.AccountID > 0 ? _savedProfile.AccountID : UserSession.AccountID;
            var res = _profileService.ChangePassword(
                accountId,
                txtCurrentPass.Text,
                txtNewPass.Text,
                txtConfirmPass.Text);

            if (!res.Success)
            {
                if (res.FieldErrors.TryGetValue("CurrentPassword", out var errCur))
                    _errCurrentPass = errCur;
                if (res.FieldErrors.TryGetValue("NewPassword", out var errNew))
                    _errNewPass = errNew;
                if (res.FieldErrors.TryGetValue("ConfirmPassword", out var errConf))
                    _errConfirmPass = errConf;

                pnlSecurityCard.Invalidate();

                if (res.FieldErrors.ContainsKey("CurrentPassword")) txtCurrentPass.Focus();
                else if (res.FieldErrors.ContainsKey("NewPassword")) txtNewPass.Focus();
                else if (res.FieldErrors.ContainsKey("ConfirmPassword")) txtConfirmPass.Focus();

                ShowToast($"Không thể đổi mật khẩu: {res.Message}", false);
                return;
            }

            ResetPasswordInputs();
            ShowToast(res.Message, true);
        }

        private void ResetPasswordInputs()
        {
            if (txtCurrentPass == null) return;
            txtCurrentPass.Clear();
            txtNewPass.Clear();
            txtConfirmPass.Clear();

            txtCurrentPass.UseSystemPasswordChar = true;
            txtNewPass.UseSystemPasswordChar = true;
            txtConfirmPass.UseSystemPasswordChar = true;
            eyeCurrentPass.IsRevealed = false;
            eyeNewPass.IsRevealed = false;
            eyeConfirmPass.IsRevealed = false;

            ClearPasswordErrors();
            UpdatePasswordStrengthIndicator();
        }

        private void ClearPasswordErrors()
        {
            _errCurrentPass = string.Empty;
            _errNewPass = string.Empty;
            _errConfirmPass = string.Empty;
            pnlSecurityCard?.Invalidate();
        }

        private void UpdatePasswordStrengthIndicator()
        {
            string pass = txtNewPass?.Text ?? string.Empty;

            if (string.IsNullOrEmpty(pass))
            {
                _passwordStrengthRatio = 0f;
                _passwordStrengthColor = PTUITheme.Red;
                _passwordStrengthText = "Độ mạnh: Chưa nhập";
                _passwordStrengthTextColor = PTUITheme.TextMuted;
            }
            else
            {
                int score = 0;
                if (pass.Length >= 6) score++;
                if (pass.Length >= 8) score++;
                if (Regex.IsMatch(pass, @"[A-Z]")) score++;
                if (Regex.IsMatch(pass, @"[0-9]")) score++;
                if (Regex.IsMatch(pass, @"[^a-zA-Z0-9]")) score++;

                if (score <= 2)
                {
                    _passwordStrengthRatio = 0.33f;
                    _passwordStrengthColor = PTUITheme.Red;
                    _passwordStrengthText = "Độ mạnh: Yếu";
                    _passwordStrengthTextColor = PTUITheme.Red;
                }
                else if (score <= 4)
                {
                    _passwordStrengthRatio = 0.66f;
                    _passwordStrengthColor = Color.FromArgb(245, 158, 11);
                    _passwordStrengthText = "Độ mạnh: Trung bình";
                    _passwordStrengthTextColor = Color.FromArgb(245, 158, 11);
                }
                else
                {
                    _passwordStrengthRatio = 1f;
                    _passwordStrengthColor = PTUITheme.Green;
                    _passwordStrengthText = "Độ mạnh: Rất mạnh";
                    _passwordStrengthTextColor = PTUITheme.Green;
                }
            }

            pnlSecurityCard?.Invalidate(new Rectangle(20, 174, _secHalfW, 102));
        }

        private void UpdateAvatarActionButtons()
        {
            bool hasPending = !string.IsNullOrWhiteSpace(_pendingAvatarPath);
            string? resolvedSaved = PTProfileService.ResolveAvatarFullPath(_savedProfile.AvatarPath);
            bool hasSavedAvatar = !string.IsNullOrWhiteSpace(resolvedSaved) && File.Exists(resolvedSaved);

            btnUndoPhoto.Visible = hasPending;
            btnDeletePhoto.Visible = !hasPending && hasSavedAvatar;
            UpdateSaveButtonState();
            if (!_isLoadingData && IsHandleCreated)
            {
                RelayoutResponsive(force: false);
            }
        }

        private void LoadPreviewImage(string? path)
        {
            DisposeAvatarImages();

            string? resolvedPath = PTProfileService.ResolveAvatarFullPath(path);
            if (!string.IsNullOrWhiteSpace(resolvedPath) && File.Exists(resolvedPath))
            {
                try
                {
                    byte[] bytes = File.ReadAllBytes(resolvedPath);
                    using var ms = new MemoryStream(bytes);
                    using var temp = Image.FromStream(ms);
                    _sourceAvatarImage = new Bitmap(temp);
                }
                catch
                {
                    _sourceAvatarImage = null;
                }
            }

            RebuildCachedAvatarBitmap();
        }

        /// <summary>
        /// Tạo sẵn 1 Bitmap tròn duy nhất đúng kích thước hiển thị (160x160) và gán thẳng vào picAvatar.Image.
        /// Không dùng SetClip(GraphicsPath) hay resize ảnh gốc trong sự kiện Paint khi cuộn.
        /// </summary>
        private void RebuildCachedAvatarBitmap()
        {
            if (picAvatar == null) return;

            var oldCached = _cachedAvatarBitmap;
            picAvatar.Image = null;
            _cachedAvatarBitmap = null;
            oldCached?.Dispose();

            int size = AvatarDisplaySize;
            var bmp = new Bitmap(size, size, PixelFormat.Format32bppPArgb);

            try
            {
                using (Graphics g = Graphics.FromImage(bmp))
                {
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                    g.Clear(PTUITheme.CardBg);

                    Rectangle circleRect = new Rectangle(2, 2, size - 5, size - 5);

                    if (_sourceAvatarImage != null)
                    {
                        int srcSize = Math.Min(_sourceAvatarImage.Width, _sourceAvatarImage.Height);
                        int srcX = (_sourceAvatarImage.Width - srcSize) / 2;
                        int srcY = (_sourceAvatarImage.Height - srcSize) / 2;
                        Rectangle srcRect = new Rectangle(srcX, srcY, srcSize, srcSize);

                        using (GraphicsPath circlePath = new GraphicsPath())
                        {
                            circlePath.AddEllipse(circleRect);
                            g.SetClip(circlePath);
                            g.DrawImage(_sourceAvatarImage, circleRect, srcRect, GraphicsUnit.Pixel);
                            g.ResetClip();
                        }
                    }
                    else
                    {
                        using (SolidBrush bgCircle = new SolidBrush(Color.FromArgb(24, 29, 40)))
                        {
                            g.FillEllipse(bgCircle, circleRect);
                        }

                        string initials = PTDisplayHelper.Initials(txtFullName?.Text ?? _savedProfile.FullName);
                        using var iniFont = new Font("Segoe UI", 42f, FontStyle.Bold);
                        TextRenderer.DrawText(g, initials, iniFont, circleRect, PTUITheme.PrimaryLime,
                            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
                    }

                    bool isPending = !string.IsNullOrWhiteSpace(_pendingAvatarPath);
                    Color borderCol = isPending ? PTUITheme.PrimaryLime : PTUITheme.CardBorder;
                    using var borderPen = new Pen(borderCol, isPending ? 2.5f : 1.5f);
                    g.DrawEllipse(borderPen, circleRect);
                }

                _cachedAvatarBitmap = bmp;
                picAvatar.Image = _cachedAvatarBitmap;
            }
            catch
            {
                bmp.Dispose();
                _cachedAvatarBitmap = null;
                picAvatar.Image = null;
            }
        }

        private void ApplyFieldErrors(Dictionary<string, string> errors)
        {
            if (errors.TryGetValue("FullName", out var errName)) _errFullName = errName;
            if (errors.TryGetValue("Phone", out var errPhone)) _errPhone = errPhone;
            if (errors.TryGetValue("DateOfBirth", out var errDob)) _errDob = errDob;
            if (errors.TryGetValue("Specialization", out var errSpec)) _errSpec = errSpec;
            if (errors.TryGetValue("Experience", out var errExp)) _errExp = errExp;
            if (errors.TryGetValue("Bio", out var errBio)) _errBio = errBio;
            if (errors.TryGetValue("Avatar", out var errAv))
            {
                _avatarNoteText = errAv;
                _avatarNoteColor = PTUITheme.Red;
                pnlPreviewCard.Invalidate(_rectAvatarNote);
            }

            pnlContactCard.Invalidate();
            pnlCoachCard.Invalidate();
        }

        private void ClearAllErrors()
        {
            _errFullName = string.Empty;
            _errPhone = string.Empty;
            _errDob = string.Empty;
            _errSpec = string.Empty;
            _errExp = string.Empty;
            _errBio = string.Empty;
            pnlContactCard?.Invalidate();
            pnlCoachCard?.Invalidate();
        }

        private void ShowToast(string message, bool isSuccess)
        {
            _toastIsSuccess = isSuccess;
            _toastMessage = message;
            Color toastBg = isSuccess ? Color.FromArgb(22, 36, 20) : Color.FromArgb(42, 20, 26);
            Color toastBorder = isSuccess ? Color.FromArgb(80, 204, 255, 0) : Color.FromArgb(140, 244, 63, 94);
            pnlToast.CardFillColor = toastBg;
            pnlToast.CardBorderColor = toastBorder;
            btnCloseToast.BackColor = toastBg;
            pnlToast.Visible = true;
            pnlToast.Invalidate();
            RelayoutResponsive(force: false);
            pnlScrollHost.AutoScrollPosition = Point.Empty;
        }

        private void HideToast()
        {
            pnlToast.Visible = false;
            RelayoutResponsive(force: false);
        }

        // =========================================================================
        // LIGHTWEIGHT CONTROL FACTORIES
        // =========================================================================
        private static TextBox CreateDarkTextBox(int x, int y, int width, int maxLength)
        {
            return new TextBox
            {
                Location = new Point(x, y),
                Width = width,
                Height = 30,
                MaxLength = maxLength,
                Font = PTUITheme.FontRegular,
                BackColor = PTUITheme.InputBg,
                ForeColor = PTUITheme.TextWhite,
                BorderStyle = BorderStyle.FixedSingle
            };
        }

        private static Button CreateStyledButton(string text, bool isPrimary, int width, int height)
        {
            var btn = new Button
            {
                Text = text,
                Size = new Size(width, height),
                FlatStyle = FlatStyle.Flat,
                Font = PTUITheme.FontSmallBold,
                Cursor = Cursors.Hand,
                UseMnemonic = false,
                BackColor = isPrimary ? PTUITheme.PrimaryLime : Color.FromArgb(26, 31, 44),
                ForeColor = isPrimary ? Color.Black : PTUITheme.TextWhite
            };
            btn.FlatAppearance.BorderSize = isPrimary ? 0 : 1;
            btn.FlatAppearance.BorderColor = Color.FromArgb(52, 62, 82);
            btn.MouseEnter += (s, e) => btn.BackColor = isPrimary ? PTUITheme.LimeHover : Color.FromArgb(36, 44, 62);
            btn.MouseLeave += (s, e) => btn.BackColor = isPrimary ? PTUITheme.PrimaryLime : Color.FromArgb(26, 31, 44);
            return btn;
        }

        private static Button CreateAccentOutlineButton(string text, int width, int height)
        {
            var btn = new Button
            {
                Text = text,
                Size = new Size(width, height),
                FlatStyle = FlatStyle.Flat,
                Font = PTUITheme.FontSmallBold,
                Cursor = Cursors.Hand,
                UseMnemonic = false,
                BackColor = PTUITheme.LimeDark,
                ForeColor = PTUITheme.PrimaryLime
            };
            btn.FlatAppearance.BorderSize = 1;
            btn.FlatAppearance.BorderColor = PTUITheme.PrimaryLime;
            btn.MouseEnter += (s, e) => { btn.BackColor = PTUITheme.PrimaryLime; btn.ForeColor = Color.Black; };
            btn.MouseLeave += (s, e) => { btn.BackColor = PTUITheme.LimeDark; btn.ForeColor = PTUITheme.PrimaryLime; };
            return btn;
        }

        private static Button CreateDangerButton(string text, int width, int height)
        {
            var btn = new Button
            {
                Text = text,
                Size = new Size(width, height),
                FlatStyle = FlatStyle.Flat,
                Font = PTUITheme.FontSmallBold,
                Cursor = Cursors.Hand,
                UseMnemonic = false,
                BackColor = Color.FromArgb(36, 20, 26),
                ForeColor = PTUITheme.Red
            };
            btn.FlatAppearance.BorderSize = 1;
            btn.FlatAppearance.BorderColor = PTUITheme.Red;
            btn.MouseEnter += (s, e) => { btn.BackColor = PTUITheme.Red; btn.ForeColor = Color.White; };
            btn.MouseLeave += (s, e) => { btn.BackColor = Color.FromArgb(36, 20, 26); btn.ForeColor = PTUITheme.Red; };
            return btn;
        }

        private sealed class EyeToggleControl : Control
        {
            private readonly Color _bgColor;
            private bool _isHovered;
            private bool _isRevealed;

            public bool IsRevealed
            {
                get => _isRevealed;
                set
                {
                    if (_isRevealed == value) return;
                    _isRevealed = value;
                    Invalidate();
                }
            }

            public EyeToggleControl(Color bgColor)
            {
                _bgColor = bgColor;
                SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer, true);
                SetStyle(ControlStyles.Selectable, false);
                BackColor = bgColor;
                Cursor = Cursors.Hand;
                TabStop = false;

                MouseEnter += (s, e) => { _isHovered = true; Invalidate(); };
                MouseLeave += (s, e) => { _isHovered = false; Invalidate(); };
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                Graphics g = e.Graphics;
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                g.Clear(_bgColor);

                Color strokeColor = _isHovered
                    ? (_isRevealed ? PTUITheme.PrimaryLime : PTUITheme.TextWhite)
                    : (_isRevealed ? PTUITheme.PrimaryLime : Color.FromArgb(148, 160, 182));

                float cx = Width / 2f;
                float cy = Height / 2f;

                using var pen = new Pen(strokeColor, 1.5f)
                {
                    StartCap = LineCap.Round,
                    EndCap = LineCap.Round,
                    LineJoin = LineJoin.Round
                };

                using (var eyePath = new GraphicsPath())
                {
                    eyePath.AddBezier(
                        new PointF(cx - 8f, cy),
                        new PointF(cx - 4f, cy - 6.2f),
                        new PointF(cx + 4f, cy - 6.2f),
                        new PointF(cx + 8f, cy));
                    eyePath.AddBezier(
                        new PointF(cx + 8f, cy),
                        new PointF(cx + 4f, cy + 6.2f),
                        new PointF(cx - 4f, cy + 6.2f),
                        new PointF(cx - 8f, cy));
                    g.DrawPath(pen, eyePath);
                }

                g.DrawEllipse(pen, cx - 2.6f, cy - 2.6f, 5.2f, 5.2f);

                if (_isRevealed)
                {
                    using var maskPen = new Pen(_bgColor, 3.2f)
                    {
                        StartCap = LineCap.Round,
                        EndCap = LineCap.Round
                    };
                    g.DrawLine(maskPen, cx - 6.8f, cy - 6.2f, cx + 6.8f, cy + 6.2f);
                    g.DrawLine(pen, cx - 6.8f, cy - 6.2f, cx + 6.8f, cy + 6.2f);
                }
            }
        }
    }

    /// <summary>
    /// Panel cuộn mượt giữ nguyên cơ chế ScrollWindowEx gốc của Windows:
    /// bật WS_CLIPCHILDREN + DoubleBuffered, KHÔNG dùng WS_EX_COMPOSITED và KHÔNG ép WM_SETREDRAW/Refresh khi cuộn.
    /// </summary>
    internal class SmoothScrollPanel : Panel
    {
        private const int WS_CLIPCHILDREN = 0x02000000;

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.Style |= WS_CLIPCHILDREN;
                return cp;
            }
        }

        public SmoothScrollPanel()
        {
            DoubleBuffered = true;
            SetStyle(
                ControlStyles.OptimizedDoubleBuffer
                | ControlStyles.AllPaintingInWmPaint,
                true);
            UpdateStyles();
        }

        public void ConfigureSmoothVerticalScroll()
        {
            AutoScroll = false;
            HorizontalScroll.Maximum = 0;
            HorizontalScroll.Enabled = false;
            HorizontalScroll.Visible = false;
            VerticalScroll.SmallChange = 54;
            AutoScroll = true;
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            if (AutoScroll && VerticalScroll.Visible)
            {
                const int step = 54; // ~48-60px mượt tự nhiên qua ScrollWindowEx gốc
                int deltaPx = (int)Math.Round((e.Delta / (double)SystemInformation.MouseWheelScrollDelta) * step);
                if (deltaPx == 0 && e.Delta != 0)
                    deltaPx = Math.Sign(e.Delta) * 24;

                int currentY = -AutoScrollPosition.Y;
                int contentH = Math.Max(DisplayRectangle.Height, AutoScrollMinSize.Height);
                int maxY = Math.Max(0, contentH - ClientSize.Height);
                int nextY = Math.Clamp(currentY - deltaPx, 0, maxY);

                if (nextY != currentY)
                {
                    AutoScrollPosition = new Point(0, nextY);
                }

                if (e is HandledMouseEventArgs hme)
                {
                    hme.Handled = true;
                }
                return;
            }

            base.OnMouseWheel(e);
        }
    }

    /// <summary>
    /// Panel Card bo góc cache sẵn GraphicsPath theo ClientSize (chỉ tạo lại trong OnSizeChanged),
    /// không cấp phát GraphicsPath mới trong OnPaint khi cuộn.
    /// </summary>
    internal sealed class CachedCardPanel : SmoothScrollPanel
    {
        private readonly int _radius;
        private GraphicsPath? _cachedPath;
        private Size _cachedSize = Size.Empty;

        public Color CardFillColor { get; set; } = PTUITheme.CardBg;
        public Color CardBorderColor { get; set; } = PTUITheme.CardBorder;

        public CachedCardPanel(int radius = 12)
        {
            _radius = radius;
        }

        protected override void OnSizeChanged(EventArgs e)
        {
            base.OnSizeChanged(e);
            RebuildCachedPath();
        }

        private void RebuildCachedPath()
        {
            Size sz = ClientSize;
            if (sz == _cachedSize && _cachedPath != null) return;

            _cachedPath?.Dispose();
            _cachedPath = null;
            _cachedSize = sz;

            if (sz.Width > 2 && sz.Height > 2)
            {
                _cachedPath = PTUITheme.CreateRoundedPath(new Rectangle(0, 0, sz.Width - 1, sz.Height - 1), _radius);
            }
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            using var outerBrush = new SolidBrush(BackColor);
            e.Graphics.FillRectangle(outerBrush, e.ClipRectangle);

            if (_cachedPath == null || _cachedSize != ClientSize)
                RebuildCachedPath();

            if (_cachedPath != null)
            {
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                using (var fillBrush = new SolidBrush(CardFillColor))
                {
                    e.Graphics.FillPath(fillBrush, _cachedPath);
                }
                using (var borderPen = new Pen(CardBorderColor, 1f))
                {
                    e.Graphics.DrawPath(borderPen, _cachedPath);
                }
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _cachedPath?.Dispose();
                _cachedPath = null;
            }
            base.Dispose(disposing);
        }
    }

    internal static class GraphicsExt
    {
        public static void DrawRoundedRectangle(this Graphics g, Pen pen, Rectangle rect, int radius)
        {
            PTUITheme.DrawRoundedRectangle(g, pen, rect, radius);
        }
    }
}
