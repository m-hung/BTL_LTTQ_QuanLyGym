using QuanLyGym.UI.Helpers;
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Windows.Forms;
using QuanLyGym.BLL.DTOs.PT;
using QuanLyGym.BLL.Helpers;
using QuanLyGym.BLL.Services.PT;
using QuanLyGym.BLL.Services;

namespace QuanLyGym.UI.Forms.PT
{
    public partial class frmPTMain : Form
    {
        private const int TabSchedule = 0;
        private const int TabClasses = 1;
        private const int TabRequests = 2;
        private const int TabMembers = 3;
        private const int TabPhysical = 4;
        private const int TabIncident = 5;
        private const int TabProfile = 6;
        private const int TabPlanReview = 7;
        private QuanLyGym.UI.Forms.Chat.TrainingPlansView? planReview;
        private readonly Button btnMenuPlanReview = new Button();

        private static readonly Color SidebarMenuHoverBg = Color.FromArgb(26, 31, 44);      // #1A1F2C
        private static readonly Color SidebarMenuDownBg = Color.FromArgb(32, 39, 56);
        private static readonly Color SidebarMenuActiveBg = Color.FromArgb(34, 45, 22);     // #222D16
        private static readonly Color SidebarMenuActiveHoverBg = Color.FromArgb(42, 56, 28);
        private static readonly Color SidebarMenuActiveDownBg = Color.FromArgb(48, 64, 32);

        private readonly Font _sidebarMenuFont = new Font("Segoe UI", 10f, FontStyle.Regular);
        private readonly Font _sidebarMenuActiveFont = new Font("Segoe UI Semibold", 10f, FontStyle.Regular);

        private readonly PTProfileService _profileService = new PTProfileService();
        private readonly PTBookingApprovalService _bookingService = new PTBookingApprovalService();

        private ucLichTap? _viewLichTap;
        private ucLopPhuTrach? _viewLopPhuTrach;
        private ucYeuCauDatLich? _viewYeuCauDatLich;
        private ucHoiVien? _viewHoiVien;
        private ucTheoDoiTheChat? _viewTheoDoiTheChat;
        private ucBaoCaoSuCo? _viewBaoCaoSuCo;
        private ucThongTinCaNhan? _viewThongTinCaNhan;

        private int _currentTabIndex = TabSchedule;
        private int _currentPTId = 1;
        private int _pendingBookingCount = 0;
        private int _unreadGeneralNotifCount = 0;
        private readonly Button btnMenuAI = new();
        private int unreadReviewCount;
        private bool refreshingReviewCount;
        private bool openingNotifications;
        private readonly ContextMenuStrip notificationMenu = new() { Font = PTUITheme.FontRegular };
        private readonly System.Windows.Forms.Timer reviewNotificationTimer = new() { Interval = 30000 };
        private readonly CancellationTokenSource notificationLifetime = new();
        private readonly TrainingPlanService reviewNotifications;
        private PTProfileDto _currentPTProfile = new PTProfileDto();
        private Image? _sidebarAvatarImage;
        private bool _isProfileHovered;
        private readonly ToolTip _sidebarToolTip = new ToolTip();

        public frmPTMain()
        {
            InitializeComponent();
            components ??= new System.ComponentModel.Container();
            components.Add(notificationMenu);
            btnMenuAI.Text = "🤖  Trợ lý AI";
            btnMenuAI.TextAlign = ContentAlignment.MiddleLeft;
            btnMenuAI.Padding = new Padding(16, 0, 0, 0);
            btnMenuAI.FlatAppearance.BorderSize = 0;
            btnMenuAI.Cursor = Cursors.Hand;
            btnMenuAI.BackColor = Color.FromArgb(11, 13, 16);
            btnMenuAI.ForeColor = Color.FromArgb(196, 204, 218);
            btnMenuAI.Click += (_, _) =>
            {
                var chat = OwnedForms.OfType<QuanLyGym.UI.Forms.Chat.frmChatbot>().FirstOrDefault();
                if (chat == null)
                {
                    chat = new QuanLyGym.UI.Forms.Chat.frmChatbot();
                    chat.UseTrainer(_currentPTId);
                    chat.Show(this);
                }
                else
                {
                    if (chat.WindowState == FormWindowState.Minimized) chat.WindowState = FormWindowState.Normal;
                    chat.Activate();
                }
            };
            pnlMenuContainer.Controls.Add(btnMenuAI);
            btnMenuPlanReview.Text = "📝  Giáo Án Chờ Duyệt";
            btnMenuPlanReview.TextAlign = ContentAlignment.MiddleLeft;
            btnMenuPlanReview.Padding = new Padding(16, 0, 0, 0);
            btnMenuPlanReview.FlatAppearance.BorderSize = 0;
            btnMenuPlanReview.Cursor = Cursors.Hand;
            btnMenuPlanReview.Click += (_, _) => SwitchTab(TabPlanReview);
            pnlMenuContainer.Controls.Add(btnMenuPlanReview);
            this.DoubleBuffered = true;
            this.StartPosition = FormStartPosition.CenterScreen;
            this.MinimumSize = new Size(1100, 680);
            this.Size = new Size(1380, 840);
            this.BackColor = PTUITheme.BgDark;

            _currentPTId = _profileService.GetPTIdByAccountId(UserSession.AccountID);
            reviewNotifications = new TrainingPlanService(UserSession.AccountID, 0, _currentPTId);
            Activated += async (_, _) => await RefreshReviewNotificationCountAsync();
            reviewNotificationTimer.Tick += async (_, _) => await RefreshReviewNotificationCountAsync();
            reviewNotificationTimer.Start();
            RefreshSidebarState();

            var notiTimer = new System.Windows.Forms.Timer { Interval = 30000 };
            notiTimer.Tick += (s, ev) => RefreshSidebarState();
            notiTimer.Start();
            FormClosed += (s, ev) =>
            {
                notiTimer.Stop();
                notiTimer.Dispose();
            };
            SetupSidebar();
            InitViews();
            SwitchTab(TabSchedule);

            PTPortalSync.DataChanged += OnSharedDataChanged;
            this.FormClosed += (s, e) =>
            {
                PTPortalSync.DataChanged -= OnSharedDataChanged;
                reviewNotificationTimer.Dispose();
                notificationLifetime.Cancel();
                notificationLifetime.Dispose();
                _sidebarAvatarImage?.Dispose();
                _sidebarToolTip.Dispose();
                _sidebarMenuFont.Dispose();
                _sidebarMenuActiveFont.Dispose();
            };
        }

        private void OnSharedDataChanged()
        {
            if (IsDisposed) return;
            if (InvokeRequired)
            {
                BeginInvoke(new Action(RefreshSidebarState));
                return;
            }
            RefreshSidebarState();

            var notiTimer = new System.Windows.Forms.Timer { Interval = 30000 };
            notiTimer.Tick += (s, ev) => RefreshSidebarState();
            notiTimer.Start();
            FormClosed += (s, ev) =>
            {
                notiTimer.Stop();
                notiTimer.Dispose();
            };
        }

        private void RefreshSidebarState()
        {
            _pendingBookingCount = _bookingService.GetPendingCount(_currentPTId);
            _unreadGeneralNotifCount = QuanLyGym.BLL.Services.NotificationService.Instance.GetUnreadCount(UserSession.AccountID, "PT", null);
            _currentPTProfile = _profileService.GetProfile(_currentPTId);

            _sidebarAvatarImage?.Dispose();
            _sidebarAvatarImage = null;
            string? resolvedAvatar = PTProfileService.ResolveAvatarFullPath(_currentPTProfile.AvatarPath);
            if (!string.IsNullOrWhiteSpace(resolvedAvatar) && File.Exists(resolvedAvatar))
            {
                try
                {
                    byte[] bytes = File.ReadAllBytes(resolvedAvatar);
                    using var ms = new MemoryStream(bytes);
                    using var temp = Image.FromStream(ms);
                    _sidebarAvatarImage = new Bitmap(temp);
                }
                catch
                {
                    _sidebarAvatarImage = null;
                }
            }

            btnMenuRequests?.Invalidate();
            btnNotificationBell?.Invalidate();
            pnlPTProfile?.Invalidate();

            string tipName = string.IsNullOrWhiteSpace(_currentPTProfile.FullName) ? "Tuấn Minh" : _currentPTProfile.FullName;
            string tipSpec = string.IsNullOrWhiteSpace(_currentPTProfile.Specialization) ? "Sẵn Sàng Nhận Lịch" : _currentPTProfile.Specialization;
            if (pnlPTProfile != null)
            {
                _sidebarToolTip.SetToolTip(pnlPTProfile, $"{tipName}\nChuyên môn: {tipSpec}\nNhấn để mở Thông Tin Cá Nhân");
            }
        }

        private void SetupSidebar()
        {
            pnlBrand.Paint += PnlBrand_Paint;
            pnlPTProfile.Paint += PnlPTProfile_Paint;
            pnlTopHeader.Paint += PnlTopHeader_Paint;

            pnlMenuContainer.AutoScroll = false;
            pnlMenuContainer.HorizontalScroll.Maximum = 0;
            pnlMenuContainer.HorizontalScroll.Enabled = false;
            pnlMenuContainer.HorizontalScroll.Visible = false;
            pnlMenuContainer.AutoScroll = true;
            pnlMenuContainer.Resize += (s, e) => LayoutSidebarMenuButtons();

            btnMenuSchedule.Text = "📅  Lịch Làm Việc & Ca Tập";
            btnMenuClasses.Text = "👥  Lớp Phụ Trách";
            btnMenuRequests.Text = "📩  Yêu Cầu Đặt Lịch";
            btnMenuMembers.Text = "🏋️  Nhật Ký Hội Viên Đã Dạy";
            btnMenuPhysical.Text = "📊  Tra Cứu Chỉ Số InBody";
            btnMenuIncident.Text = "⚠️  Báo Hỏng & Phản Ánh";
            btnMenuProfile.Text = "👤  Thông Tin Cá Nhân";

            Button[] menuButtons = GetSidebarMenuButtons();
            foreach (var btn in menuButtons)
            {
                btn.UseCompatibleTextRendering = false;
                btn.UseMnemonic = false;
                btn.UseVisualStyleBackColor = false;
                btn.FlatStyle = FlatStyle.Flat;
                btn.Font = _sidebarMenuFont;
            }
            LayoutSidebarMenuButtons();

            // Cho phép bấm trực tiếp vào thẻ PT ở cuối sidebar để mở trang Thông Tin Cá Nhân
            pnlPTProfile.MouseEnter += (s, e) => { _isProfileHovered = true; pnlPTProfile.Invalidate(); };
            pnlPTProfile.MouseLeave += (s, e) => { _isProfileHovered = false; pnlPTProfile.Invalidate(); };
            pnlPTProfile.Click += (s, e) => SwitchTab(TabProfile);

            // Vẽ badge số lượng yêu cầu chờ duyệt trên nút menu Yêu Cầu Đặt Lịch
            btnMenuRequests.Paint += (s, pe) =>
            {
                if (_pendingBookingCount <= 0) return;

                pe.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                string badgeText = _pendingBookingCount > 99 ? "99+" : _pendingBookingCount.ToString();
                int badgeW = badgeText.Length > 2 ? 28 : 22;
                Rectangle badgeRect = new Rectangle(btnMenuRequests.Width - badgeW - 10, (btnMenuRequests.Height - 20) / 2, badgeW, 20);

                Color bgBadge = _currentTabIndex == TabRequests ? PTUITheme.PrimaryLime : Color.FromArgb(245, 158, 11);
                using var badgeFont = new Font("Segoe UI", 8f, FontStyle.Bold);
                PTUITheme.DrawBadge(pe.Graphics, badgeText, badgeRect, bgBadge, Color.Black, badgeFont, 10);
            };

            btnMenuPlanReview.Paint += (s, pe) =>
            {
                if (unreadReviewCount <= 0) return;

                pe.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                string badgeText = unreadReviewCount > 99 ? "99+" : unreadReviewCount.ToString();
                int badgeW = badgeText.Length > 2 ? 28 : 22;
                Rectangle badgeRect = new Rectangle(btnMenuPlanReview.Width - badgeW - 10, (btnMenuPlanReview.Height - 20) / 2, badgeW, 20);

                Color bgBadge = _currentTabIndex == TabPlanReview ? PTUITheme.PrimaryLime : Color.FromArgb(245, 158, 11);
                using var badgeFont = new Font("Segoe UI", 8f, FontStyle.Bold);
                PTUITheme.DrawBadge(pe.Graphics, badgeText, badgeRect, bgBadge, Color.Black, badgeFont, 10);
            };

            // Nút Chuông Thông Báo
            btnNotificationBell.MouseEnter += (s, e) => { btnNotificationBell.BackColor = Color.FromArgb(36, 44, 62); btnNotificationBell.Invalidate(); };
            btnNotificationBell.MouseLeave += (s, e) => { btnNotificationBell.BackColor = Color.FromArgb(24, 28, 40); btnNotificationBell.Invalidate(); };
            btnNotificationBell.Paint += (s, pe) =>
            {
                pe.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                pe.Graphics.PixelOffsetMode = PixelOffsetMode.HighQuality;
                Rectangle br = btnNotificationBell.ClientRectangle;

                PTUITheme.DrawCard(pe.Graphics, new Rectangle(br.X, br.Y, br.Width - 1, br.Height - 1), radius: 11,
                    customBg: btnNotificationBell.BackColor, customBorder: Color.FromArgb(55, 68, 96));

                int bellSize = 28;
                Rectangle bellRect = new Rectangle(br.X + (br.Width - bellSize) / 2 - 2, br.Y + (br.Height - bellSize) / 2 + 2, bellSize, bellSize);
                PTUITheme.DrawVectorBell(pe.Graphics, bellRect, PTUITheme.PrimaryLime);

                int totalNotifCount = _pendingBookingCount + _unreadGeneralNotifCount;
                if (totalNotifCount > 0)
                {
                    int badgeSize = 22;
                    Rectangle badgeRect = new Rectangle(br.Right - badgeSize - 3, br.Y + 3, badgeSize, badgeSize);

                    using (Pen pBorder = new Pen(btnNotificationBell.BackColor, 2.2f))
                    {
                        pe.Graphics.DrawEllipse(pBorder, badgeRect);
                    }

                    using (SolidBrush bRed = new SolidBrush(Color.FromArgb(239, 68, 68)))
                    {
                        pe.Graphics.FillEllipse(bRed, badgeRect);
                    }

                    using (Font badgeFont = new Font("Segoe UI", 9.5f, FontStyle.Bold))
                    {
                        Rectangle textRect = new Rectangle(badgeRect.X, badgeRect.Y - 1, badgeRect.Width, badgeRect.Height);
                        string badgeText = totalNotifCount > 99 ? "99+" : totalNotifCount.ToString();
                        TextRenderer.DrawText(pe.Graphics, badgeText, badgeFont, textRect, Color.White,
                            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
                    }
                }
            };
        }

        private Button[] GetSidebarMenuButtons() => new[]
        {
            btnMenuSchedule,
            btnMenuClasses,
            btnMenuRequests,
            btnMenuMembers,
            btnMenuPhysical,
            btnMenuIncident,
            btnMenuPlanReview,
            btnMenuProfile,
            btnMenuAI
        };

        private void LayoutSidebarMenuButtons()
        {
            if (pnlMenuContainer == null) return;

            var buttons = GetSidebarMenuButtons();
            const int btnHeight = 45;
            const int gap = 5;
            const int topStart = 2;
            int totalH = topStart + buttons.Length * btnHeight + (buttons.Length - 1) * gap + 6;
            bool needsVScroll = totalH > pnlMenuContainer.ClientSize.Height;
            int padX = 10;
            int btnWidth = Math.Max(160, pnlMenuContainer.ClientSize.Width - padX * 2 - (needsVScroll ? 4 : 0));

            int y = topStart + pnlMenuContainer.AutoScrollPosition.Y;
            pnlMenuContainer.SuspendLayout();
            foreach (var btn in buttons)
            {
                btn.Bounds = new Rectangle(padX, y, btnWidth, btnHeight);
                y += btnHeight + gap;
            }
            pnlMenuContainer.ResumeLayout(false);
        }

        private void InitViews()
        {
            _viewLichTap = new ucLichTap(_currentPTId) { Dock = DockStyle.Fill };
            _viewLopPhuTrach = new ucLopPhuTrach(_currentPTId) { Dock = DockStyle.Fill };
            _viewYeuCauDatLich = new ucYeuCauDatLich(_currentPTId) { Dock = DockStyle.Fill };
            _viewHoiVien = new ucHoiVien(_currentPTId) { Dock = DockStyle.Fill };
            _viewTheoDoiTheChat = new ucTheoDoiTheChat(_currentPTId) { Dock = DockStyle.Fill };
            _viewBaoCaoSuCo = new ucBaoCaoSuCo(_currentPTId) { Dock = DockStyle.Fill };
            _viewThongTinCaNhan = new ucThongTinCaNhan(_currentPTId) { Dock = DockStyle.Fill };

            _viewLichTap.OnOpenClassAttendanceRequested += () => SwitchTab(TabClasses);
            _viewYeuCauDatLich.OnViewScheduleRequested += () => SwitchTab(TabSchedule);

            _viewHoiVien.OnViewMemberHistoryByIdRequested += (memberId) =>
            {
                SwitchTab(TabPhysical);
                _viewTheoDoiTheChat?.SelectMemberById(memberId);
            };

            _viewHoiVien.OnViewMemberHistoryRequested += (memberName) =>
            {
                SwitchTab(TabPhysical);
                _viewTheoDoiTheChat?.SelectMemberByName(memberName);
            };

            _viewThongTinCaNhan.OnProfileSaved += RefreshSidebarState;

            pnlMainContainer.Controls.Add(_viewLichTap);
            pnlMainContainer.Controls.Add(_viewLopPhuTrach);
            pnlMainContainer.Controls.Add(_viewYeuCauDatLich);
            pnlMainContainer.Controls.Add(_viewHoiVien);
            pnlMainContainer.Controls.Add(_viewTheoDoiTheChat);
            pnlMainContainer.Controls.Add(_viewBaoCaoSuCo);
            pnlMainContainer.Controls.Add(_viewThongTinCaNhan);
        }

        public void SwitchTab(int tabIndex)
        {
            _currentTabIndex = tabIndex;

            planReview?.Hide();
            _viewLichTap?.Hide();
            _viewLopPhuTrach?.Hide();
            _viewYeuCauDatLich?.Hide();
            _viewHoiVien?.Hide();
            _viewTheoDoiTheChat?.Hide();
            _viewBaoCaoSuCo?.Hide();
            _viewThongTinCaNhan?.Hide();

            UpdateButtonStyles();

            switch (tabIndex)
            {
                case TabSchedule:
                    lblHeaderTitle.Text = "LỊCH LÀM VIỆC & BUỔI TẬP 1-1";
                    _viewLichTap?.RefreshData();
                    _viewLichTap?.Show();
                    _viewLichTap?.BringToFront();
                    break;
                case TabClasses:
                    lblHeaderTitle.Text = "LỚP HỌC NHÓM PHỤ TRÁCH & ĐIỂM DANH";
                    _viewLopPhuTrach?.RefreshData();
                    _viewLopPhuTrach?.Show();
                    _viewLopPhuTrach?.BringToFront();
                    break;
                case TabRequests:
                    lblHeaderTitle.Text = "YÊU CẦU ĐẶT LỊCH TỪ HỌC VIÊN";
                    _viewYeuCauDatLich?.RefreshView();
                    _viewYeuCauDatLich?.Show();
                    _viewYeuCauDatLich?.BringToFront();
                    break;
                case TabMembers:
                    lblHeaderTitle.Text = "NHẬT KÝ HỘI VIÊN ĐÃ DẠY";
                    _viewHoiVien?.RefreshData();
                    _viewHoiVien?.Show();
                    _viewHoiVien?.BringToFront();
                    break;
                case TabPhysical:
                    lblHeaderTitle.Text = "TRA CỨU CHỈ SỐ INBODY HỘI VIÊN";
                    _viewTheoDoiTheChat?.RefreshData(keepCurrentDetail: false);
                    _viewTheoDoiTheChat?.Show();
                    _viewTheoDoiTheChat?.BringToFront();
                    break;
                case TabIncident:
                    lblHeaderTitle.Text = "BÁO HỎNG THIẾT BỊ & PHẢN ÁNH DỊCH VỤ";
                    _viewBaoCaoSuCo?.RefreshData();
                    _viewBaoCaoSuCo?.Show();
                    _viewBaoCaoSuCo?.BringToFront();
                    break;
                case TabPlanReview:
                    lblHeaderTitle.Text = "GIÁO ÁN CHỜ DUYỆT";
                    if (planReview == null)
                    {
                        planReview = new QuanLyGym.UI.Forms.Chat.TrainingPlansView(true, _currentPTId) { Dock = DockStyle.Fill };
                        planReview.PlanReviewed += async () => await RefreshReviewNotificationCountAsync();
                        pnlMainContainer.Controls.Add(planReview);
                    }
                    planReview.Show();
                    planReview.BringToFront();
                    planReview.RefreshPlans();
                    break;
                case TabProfile:
                    lblHeaderTitle.Text = "THÔNG TIN CÁ NHÂN HUẤN LUYỆN VIÊN";
                    _viewThongTinCaNhan?.LoadProfileData();
                    _viewThongTinCaNhan?.Show();
                    _viewThongTinCaNhan?.BringToFront();
                    break;
            }

            pnlTopHeader.Invalidate();
            pnlPTProfile.Invalidate();
        }

        private void UpdateButtonStyles()
        {
            SetMenuButtonStyle(btnMenuSchedule, _currentTabIndex == TabSchedule);
            SetMenuButtonStyle(btnMenuClasses, _currentTabIndex == TabClasses);
            SetMenuButtonStyle(btnMenuRequests, _currentTabIndex == TabRequests);
            SetMenuButtonStyle(btnMenuMembers, _currentTabIndex == TabMembers);
            SetMenuButtonStyle(btnMenuPhysical, _currentTabIndex == TabPhysical);
            SetMenuButtonStyle(btnMenuIncident, _currentTabIndex == TabIncident);
            SetMenuButtonStyle(btnMenuPlanReview, _currentTabIndex == TabPlanReview);
            SetMenuButtonStyle(btnMenuProfile, _currentTabIndex == TabProfile);
        }

        private void SetMenuButtonStyle(Button btn, bool isActive)
        {
            btn.UseCompatibleTextRendering = false;
            btn.UseVisualStyleBackColor = false;

            if (isActive)
            {
                btn.BackColor = SidebarMenuActiveBg;
                btn.ForeColor = PTUITheme.PrimaryLime;
                btn.FlatAppearance.BorderSize = 1;
                btn.FlatAppearance.BorderColor = PTUITheme.PrimaryLime;
                btn.FlatAppearance.MouseOverBackColor = SidebarMenuActiveHoverBg;
                btn.FlatAppearance.MouseDownBackColor = SidebarMenuActiveDownBg;
                btn.Font = _sidebarMenuActiveFont;
            }
            else
            {
                btn.BackColor = PTUITheme.BgSidebar;
                btn.ForeColor = PTUITheme.TextMuted;
                btn.FlatAppearance.BorderSize = 0;
                btn.FlatAppearance.MouseOverBackColor = SidebarMenuHoverBg;
                btn.FlatAppearance.MouseDownBackColor = SidebarMenuDownBg;
                btn.Font = _sidebarMenuFont;
            }
        }

        private void PnlBrand_Paint(object? sender, PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            int h = pnlBrand.ClientSize.Height;
            int iconSize = 36;
            Rectangle iconRect = new Rectangle(18, (h - iconSize) / 2, iconSize, iconSize);
            using (SolidBrush b = new SolidBrush(PTUITheme.PrimaryLime))
            {
                PTUITheme.FillRoundedRectangle(g, b, iconRect, 8);
            }
            using var iconFont = new Font("Segoe UI", 15f, FontStyle.Bold);
            TextRenderer.DrawText(g, "T", iconFont, iconRect, Color.Black,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);

            using var titleFont = new Font("Segoe UI", 12.5f, FontStyle.Bold);
            using var subFont = new Font("Segoe UI", 8.25f, FontStyle.Bold);

            int titleH = TextRenderer.MeasureText(g, "TITAN GYM", titleFont, Size.Empty, TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix).Height;
            int subH = TextRenderer.MeasureText(g, "TRAINER SUITE", subFont, Size.Empty, TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix).Height;
            int gap = 3;
            int totalTextH = titleH + gap + subH;
            int startY = Math.Max(8, (h - totalTextH) / 2);

            int textX = iconRect.Right + 11;
            int textW = Math.Max(80, pnlBrand.ClientSize.Width - textX - 10);

            Rectangle titleRect = new Rectangle(textX, startY, textW, titleH);
            TextRenderer.DrawText(g, "TITAN GYM", titleFont, titleRect, PTUITheme.TextWhite,
                TextFormatFlags.Left | TextFormatFlags.Top | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);

            Rectangle subRect = new Rectangle(textX + 1, startY + titleH + gap, textW, subH);
            TextRenderer.DrawText(g, "TRAINER SUITE", subFont, subRect, PTUITheme.PrimaryLime,
                TextFormatFlags.Left | TextFormatFlags.Top | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
        }

        private void PnlPTProfile_Paint(object? sender, PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;

            Rectangle r = pnlPTProfile.ClientRectangle;
            bool isActiveProfile = _currentTabIndex == TabProfile;

            using (Pen topLine = new Pen(Color.FromArgb(32, 38, 50), 1f))
            {
                g.DrawLine(topLine, 14, 1, r.Width - 14, 1);
            }

            Rectangle cardRect = new Rectangle(12, 9, r.Width - 24, r.Height - 18);
            if (isActiveProfile || _isProfileHovered)
            {
                Color bg = isActiveProfile ? Color.FromArgb(26, 33, 24) : Color.FromArgb(24, 28, 38);
                Color border = isActiveProfile ? PTUITheme.PrimaryLime : Color.FromArgb(52, 62, 82);
                PTUITheme.DrawCard(g, cardRect, radius: 8, customBg: bg, customBorder: border);
            }

            int avSize = 38;
            Rectangle avRect = new Rectangle(cardRect.X + 8, cardRect.Y + (cardRect.Height - avSize) / 2, avSize, avSize);

            if (_sidebarAvatarImage != null)
            {
                using GraphicsPath clip = PTUITheme.CreateRoundedPath(avRect, 8);
                g.SetClip(clip);
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.DrawImage(_sidebarAvatarImage, avRect);
                g.ResetClip();

                using Pen pAv = new Pen(isActiveProfile ? PTUITheme.PrimaryLime : Color.FromArgb(58, 68, 88), 1f);
                PTUITheme.DrawRoundedRectangle(g, pAv, avRect, 8);
            }
            else
            {
                using (SolidBrush b = new SolidBrush(Color.FromArgb(26, 31, 42)))
                {
                    PTUITheme.FillRoundedRectangle(g, b, avRect, 8);
                }
                using (Pen pAv = new Pen(isActiveProfile ? PTUITheme.PrimaryLime : Color.FromArgb(52, 62, 80), 1f))
                {
                    PTUITheme.DrawRoundedRectangle(g, pAv, avRect, 8);
                }
                TextRenderer.DrawText(g, PTDisplayHelper.Initials(_currentPTProfile.FullName), PTUITheme.FontBold, avRect, PTUITheme.PrimaryLime,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
            }

            // Chấm trạng thái online ở góc dưới phải avatar (không chiếm chiều ngang dòng text)
            Rectangle dotRect = new Rectangle(avRect.Right - 9, avRect.Bottom - 9, 9, 9);
            using (SolidBrush bRing = new SolidBrush(PTUITheme.BgSidebar))
                g.FillEllipse(bRing, dotRect.X - 2, dotRect.Y - 2, dotRect.Width + 4, dotRect.Height + 4);
            using (SolidBrush bGreen = new SolidBrush(PTUITheme.Green))
                g.FillEllipse(bGreen, dotRect);

            int textLeft = avRect.Right + 11;
            int textWidth = Math.Max(60, cardRect.Right - textLeft - 8);

            string displayName = string.IsNullOrWhiteSpace(_currentPTProfile.FullName) ? "Tuấn Minh" : _currentPTProfile.FullName;
            string specText = string.IsNullOrWhiteSpace(_currentPTProfile.Specialization)
                ? "Sẵn Sàng Nhận Lịch"
                : _currentPTProfile.Specialization;

            using var specFont = new Font("Segoe UI", 8.25f, FontStyle.Regular);
            int nameH = TextRenderer.MeasureText(g, displayName, PTUITheme.FontBold, Size.Empty, TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix).Height;
            int specH = TextRenderer.MeasureText(g, specText, specFont, Size.Empty, TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix).Height;
            int textGap = 3;
            int textStartY = cardRect.Y + Math.Max(4, (cardRect.Height - (nameH + textGap + specH)) / 2);

            Rectangle nameRect = new Rectangle(textLeft, textStartY, textWidth, nameH + 2);
            TextRenderer.DrawText(g, displayName, PTUITheme.FontBold, nameRect, PTUITheme.TextWhite,
                TextFormatFlags.Left | TextFormatFlags.Top | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);

            Rectangle statusRect = new Rectangle(textLeft, textStartY + nameH + textGap, textWidth, specH + 2);
            TextRenderer.DrawText(g, specText, specFont, statusRect, PTUITheme.TextMuted,
                TextFormatFlags.Left | TextFormatFlags.Top | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
        }

        private void PnlTopHeader_Paint(object? sender, PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            using (Pen borderPen = new Pen(Color.FromArgb(28, 33, 44), 1))
            {
                g.DrawLine(borderPen, 0, pnlTopHeader.Height - 1, pnlTopHeader.Width, pnlTopHeader.Height - 1);
            }
        }

        private void btnMenuSchedule_Click(object sender, EventArgs e)
        {
            SwitchTab(TabSchedule);
        }

        private void btnMenuClasses_Click(object sender, EventArgs e)
        {
            SwitchTab(TabClasses);
        }

        private void btnMenuRequests_Click(object sender, EventArgs e)
        {
            SwitchTab(TabRequests);
        }

        private void btnMenuMembers_Click(object sender, EventArgs e)
        {
            SwitchTab(TabMembers);
        }

        private void btnMenuPhysical_Click(object sender, EventArgs e)
        {
            SwitchTab(TabPhysical);
        }

        private void btnMenuIncident_Click(object sender, EventArgs e)
        {
            SwitchTab(TabIncident);
        }

        private void btnMenuProfile_Click(object sender, EventArgs e)
        {
            SwitchTab(TabProfile);
        }

        private async Task RefreshReviewNotificationCountAsync()
        {
            if (refreshingReviewCount || IsDisposed || Disposing) return;
            refreshingReviewCount = true;
            var token = notificationLifetime.Token;
            try
            {
                unreadReviewCount = await reviewNotifications.CountUnreadReviewNotificationsAsync(token);
                if (!token.IsCancellationRequested) btnNotificationBell.Invalidate();
            }
            catch (OperationCanceledException) when (token.IsCancellationRequested) { }
            catch (Microsoft.Data.SqlClient.SqlException ex)
            {
                System.Diagnostics.Debug.WriteLine(ex.Message);
            }
            finally { refreshingReviewCount = false; }
        }

        private void btnNotificationBell_Click(object sender, EventArgs e)
        {
            if (IsDisposed || Disposing) return;
            OpenNotificationsCenter();
        }

        private void OpenNotificationsCenter()
        {
            QuanLyGym.BLL.Services.NotificationService.Instance.EnsurePTDailyReminders(_currentPTId, UserSession.AccountID, null);
            using (var center = new QuanLyGym.UI.Forms.Common.frmNotificationsCenter(
                UserSession.AccountID,
                "PT",
                null,
                _currentPTId,
                RefreshSidebarState,
                () =>
                {
                    using var modal = new frmXacNhanLichModal(_currentPTId);
                    modal.OnBookingsChanged += RefreshSidebarState;
                    modal.ShowDialog(this);
                    RefreshSidebarState();

            var notiTimer = new System.Windows.Forms.Timer { Interval = 30000 };
            notiTimer.Tick += (s, ev) => RefreshSidebarState();
            notiTimer.Start();
            FormClosed += (s, ev) =>
            {
                notiTimer.Stop();
                notiTimer.Dispose();
            };
                },
                NavigateFromNotification))
            {
                center.ShowDialog(this);
                RefreshSidebarState();

            var notiTimer = new System.Windows.Forms.Timer { Interval = 30000 };
            notiTimer.Tick += (s, ev) => RefreshSidebarState();
            notiTimer.Start();
            FormClosed += (s, ev) =>
            {
                notiTimer.Stop();
                notiTimer.Dispose();
            };
            }
        }

        private static string ExtractKeyword(string title, string content)
        {
            string source = string.IsNullOrWhiteSpace(content) ? title : content;
            int colonIdx = source.IndexOf(':');
            if (colonIdx >= 0 && colonIdx + 1 < source.Length)
            {
                string afterColon = source[(colonIdx + 1)..].Trim();
                int endIdx = afterColon.IndexOfAny(new[] { '.', ',', '(', '-', '\n', '\r' });
                return (endIdx > 0 ? afterColon[..endIdx] : afterColon).Trim();
            }
            return string.Empty;
        }

        private bool NavigateFromNotification(QuanLyGym.BLL.Services.NotificationViewItem item)
        {
            string text = $"{item.NotificationType} {item.Title} {item.Content}".ToLowerInvariant();
            if (text.Contains("giáo án") || text.Contains("plan"))
            {
                SwitchTab(TabPlanReview);
                string keyword = ExtractKeyword(item.Title, item.Content);
                if (!string.IsNullOrWhiteSpace(keyword))
                    planReview?.FocusByKeyword(keyword);
                return true;
            }
            if (text.Contains("đặt lịch") || text.Contains("booking") || text.Contains("lịch hẹn"))
            {
                SwitchTab(TabRequests);
                return true;
            }
            if (text.Contains("lớp") || text.Contains("class"))
            {
                SwitchTab(TabClasses);
                return true;
            }
            if (text.Contains("sự cố") || text.Contains("incident"))
            {
                SwitchTab(TabIncident);
                return true;
            }
            if (text.Contains("lịch dạy") || text.Contains("schedule"))
            {
                SwitchTab(TabSchedule);
                return true;
            }
            return false;
        }

        private async Task OpenReviewNotificationAsync(int? notificationId)
        {
            var token = notificationLifetime.Token;
            if (notificationId.HasValue)
            {
                QuanLyGym.BLL.Services.NotificationService.Instance.MarkAsRead(notificationId.Value, UserSession.AccountID, "PT", null);
            }
            else
            {
                QuanLyGym.BLL.Services.NotificationService.Instance.MarkAllAsRead(UserSession.AccountID, "PT", null);
            }

            await RefreshReviewNotificationCountAsync();
            if (!token.IsCancellationRequested && !IsDisposed && !Disposing)
            {
                SwitchTab(TabPlanReview);
                RefreshSidebarState();

            var notiTimer = new System.Windows.Forms.Timer { Interval = 30000 };
            notiTimer.Tick += (s, ev) => RefreshSidebarState();
            notiTimer.Start();
            FormClosed += (s, ev) =>
            {
                notiTimer.Stop();
                notiTimer.Dispose();
            };
            }
        }

        private void OpenBookingRequests()
        {
            using var modal = new frmXacNhanLichModal(_currentPTId);
            modal.OnBookingsChanged += RefreshSidebarState;
            modal.ShowDialog(this);
            RefreshSidebarState();

            var notiTimer = new System.Windows.Forms.Timer { Interval = 30000 };
            notiTimer.Tick += (s, ev) => RefreshSidebarState();
            notiTimer.Start();
            FormClosed += (s, ev) =>
            {
                notiTimer.Stop();
                notiTimer.Dispose();
            };
        }

        private void frmPTMain_Load(object? sender, EventArgs e)
        {
            QuanLyGym.BLL.Services.NotificationService.Instance.EnsurePTDailyReminders(_currentPTId, UserSession.AccountID, null);
            var ptNotiTimer = new System.Windows.Forms.Timer { Interval = 45000 };
            ptNotiTimer.Tick += (s, ev) => RefreshSidebarState();
            ptNotiTimer.Start();
            this.FormClosed += (s, ev) => { ptNotiTimer.Stop(); ptNotiTimer.Dispose(); };
        }

        private void btnDangXuat_Click(object? sender, EventArgs e)
        {
            UserSession.Logout(this);
        }
    }
}
