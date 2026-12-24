using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Windows.Forms;
using QuanLyGym.UI.Forms.Chat;
using QuanLyGym.UI.Forms.Member.Views;
using QuanLyGym.UI.Helpers;
using QuanLyGym.UI.Utils;

namespace QuanLyGym.UI.Forms.Member
{
    public partial class frmMemberMain : Form
    {
        private Panel pnlSidebar = null!;
        private Panel pnlMainArea = null!;
        private Panel pnlHeader = null!;
        private Panel pnlContentContainer = null!;
        private Label lblHeaderTitle = null!;
        private Label lblHeaderSubtitle = null!;
        private Label lblHeaderClock = null!;
        private Button btnBell = null!;
        private PictureBox picSidebarAvatar = null!;
        private Label lblSidebarAvatarTxt = null!;
        private System.Windows.Forms.Timer? timerHeaderClock;
        private bool _hasValidMemberProfile;

        // Navigation Buttons
        private Button btnNavDashboard = null!;
        private Button btnNavMembership = null!;
        private Button btnNavSchedule = null!;
        private Button btnNavGroupClass = null!;
        private Button btnNavCheckIn = null!;
        private Button btnNavProgress = null!;
        private Button btnNavIncident = null!;
        private Button btnNavProfile = null!;
        private List<Button> navButtons = new List<Button>();

        // Cached Views
        private readonly Dictionary<string, UserControl> viewCache = new Dictionary<string, UserControl>();
        private string currentViewKey = "";
        private frmChatbot? _chatbotForm;

        public frmMemberMain()
        {
            _hasValidMemberProfile = QuanLyGym.UI.Services.MemberService.Instance.LoadCurrentMemberByAccount(UserSession.AccountID);

            InitializeComponent();

            DisplayHelper.AutoConfigureForm(this);

            SetupModernDashboardLayout();
            NavigateTo("Dashboard");

            this.Shown += (s, e) =>
            {
                if (!_hasValidMemberProfile)
                {
                    MessageBox.Show(
                        "Tài khoản hiện tại chưa được liên kết với hồ sơ hội viên nào trong hệ thống.\nVui lòng liên hệ Quầy lễ tân hoặc Quản trị viên để được hỗ trợ.",
                        "Chưa có hồ sơ hội viên",
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Warning);
                }
            };
        }

        private void SetupModernDashboardLayout()
        {
            this.SuspendLayout();
            this.BackColor = UITheme.Background;
            this.Font = UITheme.FontRegular;

            float dpiScale = Math.Max(1.0f, (float)this.DeviceDpi / 96f);

            // 1. Sidebar (Dock Left)
            pnlSidebar = CreateSidebar(dpiScale);
            pnlSidebar.Dock = DockStyle.Left;

            // 2. Main Area (Dock Fill) bao bọc Header và Content
            pnlMainArea = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = UITheme.Background
            };

            // 2.1. Header Bar (Dock Top trong pnlMainArea)
            pnlHeader = CreateHeaderBar(dpiScale);
            pnlHeader.Dock = DockStyle.Top;

            // 2.2. Content Container (Dock Fill trong pnlMainArea)
            pnlContentContainer = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = UITheme.Background,
                AutoScroll = false
            };

            pnlMainArea.Controls.Clear();
            pnlMainArea.Controls.Add(pnlContentContainer);
            pnlMainArea.Controls.Add(pnlHeader);

            this.Controls.Clear();
            this.Controls.Add(pnlMainArea);
            this.Controls.Add(pnlSidebar);

            this.ResumeLayout(true);

            // Đồng hồ thời gian thực
            timerHeaderClock = new System.Windows.Forms.Timer { Interval = 1000 };
            timerHeaderClock.Tick += (s, e) =>
            {
                if (lblHeaderClock != null && !lblHeaderClock.IsDisposed)
                {
                    lblHeaderClock.Text = "🕒 " + DateTime.Now.ToString("HH:mm:ss  |  dd/MM/yyyy");
                }
            };
            timerHeaderClock.Start();
        }

        private Panel CreateSidebar(float dpiScale)
        {
            int sidebarWidth = Math.Max(260, (int)Math.Round(260f * dpiScale));
            Panel sidebar = new Panel
            {
                Width = sidebarWidth,
                Dock = DockStyle.Left,
                BackColor = UITheme.SidebarBg,
                Padding = new Padding((int)(12 * dpiScale), (int)(14 * dpiScale), (int)(12 * dpiScale), (int)(14 * dpiScale))
            };

            // 1. Brand Logo
            int logoHeight = (int)Math.Round(64f * dpiScale);
            Panel pnlLogo = new Panel { Dock = DockStyle.Top, Height = logoHeight };
            Label lblLogoText = new Label
            {
                Text = "⚡ TITAN GYM",
                Font = new Font("Segoe UI", 14f, FontStyle.Bold),
                ForeColor = Color.White,
                Location = new Point((int)(6 * dpiScale), (int)(6 * dpiScale)),
                AutoSize = true,
                UseMnemonic = false
            };
            Label lblSlogan = new Label
            {
                Text = "MEMBER PORTAL DASHBOARD",
                Font = new Font("Segoe UI", 7.5f, FontStyle.Bold),
                ForeColor = UITheme.Primary,
                Location = new Point((int)(8 * dpiScale), (int)(36 * dpiScale)),
                AutoSize = true,
                UseMnemonic = false
            };
            pnlLogo.Controls.Add(lblLogoText);
            pnlLogo.Controls.Add(lblSlogan);

            // 2. Member Mini Profile Card
            int profileHeight = (int)Math.Round(76f * dpiScale);
            Panel pnlProfile = new Panel
            {
                Dock = DockStyle.Top,
                Height = profileHeight,
                BackColor = Color.FromArgb(32, 38, 52),
                Padding = new Padding((int)(8 * dpiScale)),
                Margin = new Padding(0, (int)(6 * dpiScale), 0, (int)(10 * dpiScale))
            };

            int avatarSize = (int)Math.Round(42f * dpiScale);
            Panel pnlAvatar = new Panel
            {
                Size = new Size(avatarSize, avatarSize),
                BackColor = UITheme.Primary,
                Location = new Point((int)(8 * dpiScale), (int)(16 * dpiScale))
            };
            var curMember = QuanLyGym.UI.Services.MemberService.Instance.GetCurrentMember();
            string displayName = curMember?.FullName ?? (string.IsNullOrEmpty(UserSession.DisplayName) ? "Hội viên Titan" : UserSession.DisplayName);
            string firstLetter = displayName.Length > 0 ? displayName.Substring(0, 1).ToUpper() : "H";

            picSidebarAvatar = new PictureBox
            {
                Dock = DockStyle.Fill,
                SizeMode = PictureBoxSizeMode.Zoom,
                BackColor = Color.FromArgb(32, 38, 52),
                Visible = false
            };

            lblSidebarAvatarTxt = new Label
            {
                Text = firstLetter,
                Font = new Font("Segoe UI", 13f, FontStyle.Bold),
                ForeColor = Color.White,
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleCenter,
                UseMnemonic = false
            };
            pnlAvatar.Controls.Add(picSidebarAvatar);
            pnlAvatar.Controls.Add(lblSidebarAvatarTxt);
            RefreshSidebarAvatar();

            Label lblUserName = new Label
            {
                Text = displayName,
                Font = UITheme.FontBold,
                ForeColor = Color.White,
                Location = new Point(avatarSize + (int)(14 * dpiScale), (int)(14 * dpiScale)),
                AutoSize = true,
                MaximumSize = new Size(sidebarWidth - avatarSize - (int)(30 * dpiScale), (int)(24 * dpiScale)),
                AutoEllipsis = true,
                UseMnemonic = false
            };

            bool isClassic = QuanLyGym.UI.Services.MemberService.Instance.IsClassicMember();
            var activeMembership = QuanLyGym.UI.Services.MemberService.Instance.GetActiveMembership();
            string badgeText = activeMembership == null
                ? "● CHƯA CÓ GÓI"
                : isClassic
                    ? "● HỘI VIÊN CLASSIC"
                    : $"● {(activeMembership.Package?.PackageName ?? "VIP DIAMOND").ToUpper()}";
            Color badgeColor = activeMembership == null
                ? Color.FromArgb(251, 191, 36)
                : isClassic ? Color.FromArgb(56, 189, 248) : Color.FromArgb(52, 211, 153);

            Label lblBadge = new Label
            {
                Text = badgeText,
                Font = new Font("Segoe UI", 7.5f, FontStyle.Bold),
                ForeColor = badgeColor,
                Location = new Point(avatarSize + (int)(14 * dpiScale), (int)(38 * dpiScale)),
                AutoSize = true,
                UseMnemonic = false
            };

            pnlProfile.Controls.Add(pnlAvatar);
            pnlProfile.Controls.Add(lblUserName);
            pnlProfile.Controls.Add(lblBadge);

            // Divider
            Panel pnlDiv = new Panel { Dock = DockStyle.Top, Height = (int)(10 * dpiScale) };

            // 3. Navigation Buttons Menu
            Panel pnlMenu = new Panel
            {
                Dock = DockStyle.Fill,
                AutoScroll = true
            };

            btnNavDashboard = CreateNavButton("🏠  Tổng quan", "Dashboard", dpiScale);
            btnNavMembership = CreateNavButton("💳  Gói tập & Thẻ VIP", "Membership", dpiScale);
            btnNavSchedule = CreateNavButton("📅  Lịch tập PT", "Schedule", dpiScale);
            btnNavGroupClass = CreateNavButton("👥  Đăng ký lớp tập nhóm", "GroupClass", dpiScale);
            btnNavCheckIn = CreateNavButton("📋  Nhật Kí Điểm Danh", "CheckIn", dpiScale);
            btnNavProgress = CreateNavButton("📊  Chỉ số InBody", "Progress", dpiScale);
            btnNavIncident = CreateNavButton("🔧  Báo hỏng & Phản ánh", "Incident", dpiScale);
            btnNavProfile = CreateNavButton("👤  Hồ sơ cá nhân", "Profile", dpiScale);

            Button? btnNavUpgrade = null;
            if (isClassic)
            {
                btnNavUpgrade = CreateNavButton("⚡  Nâng cấp gói tập", "Upgrade", dpiScale);
                btnNavUpgrade.ForeColor = Color.FromArgb(245, 158, 11);
            }

            navButtons.Add(btnNavDashboard);
            navButtons.Add(btnNavMembership);
            if (!isClassic)
            {
                navButtons.Add(btnNavSchedule);
            }
            if (btnNavUpgrade != null)
            {
                navButtons.Add(btnNavUpgrade);
            }
            navButtons.Add(btnNavGroupClass);
            navButtons.Add(btnNavCheckIn);
            navButtons.Add(btnNavProgress);
            navButtons.Add(CreateNavButton("▤  Giáo án của tôi", "TrainingPlans", dpiScale));
            navButtons.Add(btnNavIncident);
            navButtons.Add(btnNavProfile);

            Button btnChatAI = new Button
            {
                Text = "🤖  Chat với AI",
                Dock = DockStyle.Top,
                Height = (int)Math.Round(46f * dpiScale),
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                ForeColor = Color.FromArgb(56, 189, 248),
                BackColor = Color.Transparent,
                FlatStyle = FlatStyle.Flat,
                Cursor = Cursors.Hand,
                TextAlign = ContentAlignment.MiddleLeft,
                Padding = new Padding((int)(12 * dpiScale), 0, (int)(8 * dpiScale), 0),
                Margin = new Padding(0, (int)(2 * dpiScale), 0, (int)(2 * dpiScale)),
                UseMnemonic = false
            };
            btnChatAI.FlatAppearance.BorderSize = 0;
            btnChatAI.FlatAppearance.MouseOverBackColor = UITheme.SidebarHover;
            btnChatAI.Click += (s, e) => OpenChatbotForm();

            // Dock Top xếp ngược thứ tự thêm vào, nên gắn các nút từ cuối danh sách.
            pnlMenu.Controls.Add(btnChatAI);
            for (int i = navButtons.Count - 1; i >= 0; i--)
            {
                pnlMenu.Controls.Add(navButtons[i]);
            }

            // 4. Bottom Logout Button
            int bottomHeight = (int)Math.Round(76f * dpiScale);
            Panel pnlBottom = new Panel { Dock = DockStyle.Bottom, Height = bottomHeight };
            int logoutHeight = (int)Math.Round(44f * dpiScale);
            Button btnLogoutNav = new Button
            {
                Text = "🚪  Đăng xuất tài khoản",
                Dock = DockStyle.Top,
                Height = logoutHeight,
                Font = UITheme.FontBold,
                ForeColor = Color.FromArgb(248, 113, 113),
                BackColor = Color.FromArgb(38, 28, 36),
                FlatStyle = FlatStyle.Flat,
                Cursor = Cursors.Hand,
                TextAlign = ContentAlignment.MiddleLeft,
                Padding = new Padding((int)(12 * dpiScale), 0, (int)(8 * dpiScale), 0),
                UseMnemonic = false
            };
            btnLogoutNav.FlatAppearance.BorderSize = 0;
            btnLogoutNav.Click += (s, e) =>
            {
                UserSession.Logout(this);
            };

            Label lblVer = new Label
            {
                Text = "Titan Gym Member Portal v2.6 Pro",
                Font = new Font("Segoe UI", 7.2f),
                ForeColor = Color.FromArgb(100, 116, 139),
                Dock = DockStyle.Bottom,
                Height = (int)(22 * dpiScale),
                TextAlign = ContentAlignment.MiddleCenter,
                UseMnemonic = false
            };
            pnlBottom.Controls.Add(btnLogoutNav);
            pnlBottom.Controls.Add(lblVer);

            sidebar.Controls.Add(pnlMenu);
            sidebar.Controls.Add(pnlBottom);
            sidebar.Controls.Add(pnlDiv);
            sidebar.Controls.Add(pnlProfile);
            sidebar.Controls.Add(pnlLogo);

            return sidebar;
        }

        private Button CreateNavButton(string text, string viewKey, float dpiScale)
        {
            int btnHeight = (int)Math.Round(46f * dpiScale);
            Button btn = new Button
            {
                Text = text,
                Dock = DockStyle.Top,
                Height = btnHeight,
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                ForeColor = UITheme.SidebarText,
                BackColor = Color.Transparent,
                FlatStyle = FlatStyle.Flat,
                Cursor = Cursors.Hand,
                TextAlign = ContentAlignment.MiddleLeft,
                Padding = new Padding((int)(12 * dpiScale), 0, (int)(8 * dpiScale), 0),
                Tag = viewKey,
                Margin = new Padding(0, (int)(2 * dpiScale), 0, (int)(2 * dpiScale)),
                UseMnemonic = false
            };
            btn.FlatAppearance.BorderSize = 0;
            btn.FlatAppearance.MouseOverBackColor = UITheme.SidebarHover;

            btn.Click += (s, e) => NavigateTo(viewKey);
            return btn;
        }

        private void OpenChatbotForm()
        {
            if (_chatbotForm == null || _chatbotForm.IsDisposed)
            {
                _chatbotForm = new frmChatbot();
            }

            if (_chatbotForm.WindowState == FormWindowState.Minimized)
            {
                _chatbotForm.WindowState = FormWindowState.Normal;
            }

            if (!_chatbotForm.Visible)
            {
                _chatbotForm.Show(this);
            }

            _chatbotForm.BringToFront();
            _chatbotForm.Activate();
        }

        private Panel CreateHeaderBar(float dpiScale)
        {
            int headerHeight = (int)Math.Round(72f * dpiScale);
            Panel header = new Panel
            {
                Dock = DockStyle.Top,
                Height = headerHeight,
                BackColor = Color.White,
                Padding = new Padding(0)
            };

            // Border bottom
            Panel borderBottom = new Panel
            {
                Dock = DockStyle.Bottom,
                Height = 1,
                BackColor = UITheme.Border
            };
            header.Controls.Add(borderBottom);

            // FlowLayoutPanel chứa tiêu đề
            FlowLayoutPanel pnlTitleFlow = new FlowLayoutPanel
            {
                Dock = DockStyle.Left,
                FlowDirection = FlowDirection.TopDown,
                WrapContents = false,
                AutoSize = true,
                Padding = new Padding((int)(20 * dpiScale), (int)(12 * dpiScale), 0, 0),
                BackColor = Color.Transparent
            };

            lblHeaderTitle = new Label
            {
                Text = "TỔNG QUAN HỘI VIÊN (DASHBOARD)",
                Font = new Font("Segoe UI", 12f, FontStyle.Bold),
                ForeColor = UITheme.TextDark,
                AutoSize = true,
                Margin = new Padding(0, 0, 0, (int)(3 * dpiScale)),
                UseMnemonic = false
            };
            lblHeaderSubtitle = new Label
            {
                Text = "Theo dõi gói tập, lịch tập hôm nay, điểm danh và tiến độ thể hình",
                Font = UITheme.FontSmall,
                ForeColor = UITheme.TextMuted,
                AutoSize = true,
                Margin = new Padding(0),
                UseMnemonic = false
            };
            pnlTitleFlow.Controls.Add(lblHeaderTitle);
            pnlTitleFlow.Controls.Add(lblHeaderSubtitle);
            header.Controls.Add(pnlTitleFlow);

            // FlowLayoutPanel bên phải
            FlowLayoutPanel pnlRight = new FlowLayoutPanel
            {
                Dock = DockStyle.Right,
                AutoSize = true,
                WrapContents = false,
                FlowDirection = FlowDirection.LeftToRight,
                Padding = new Padding(0, (int)(15 * dpiScale), (int)(20 * dpiScale), 0),
                BackColor = Color.Transparent
            };

            var currentMember = QuanLyGym.UI.Services.MemberService.Instance.GetCurrentMember();
            string branchName = currentMember?.Branch?.BranchName ?? "Chi nhánh Titan Gym";
            Label lblBranch = new Label
            {
                Text = $"📍 {branchName}",
                Font = UITheme.FontSmallBold,
                ForeColor = UITheme.Primary,
                BackColor = UITheme.PrimaryLight,
                Padding = new Padding((int)(8 * dpiScale), (int)(5 * dpiScale), (int)(8 * dpiScale), (int)(5 * dpiScale)),
                AutoSize = true,
                Margin = new Padding((int)(4 * dpiScale), (int)(2 * dpiScale), (int)(8 * dpiScale), (int)(2 * dpiScale)),
                UseMnemonic = false
            };

            lblHeaderClock = new Label
            {
                Text = "🕒 " + DateTime.Now.ToString("HH:mm:ss  |  dd/MM/yyyy"),
                Font = UITheme.FontSmallBold,
                ForeColor = UITheme.TextRegular,
                AutoSize = true,
                Margin = new Padding((int)(4 * dpiScale), (int)(6 * dpiScale), (int)(10 * dpiScale), (int)(2 * dpiScale)),
                UseMnemonic = false
            };

            btnBell = new Button
            {
                Text = "Thông báo (0)",
                Font = UITheme.FontSmallBold,
                BackColor = Color.FromArgb(241, 245, 249),
                ForeColor = UITheme.TextMuted,
                FlatStyle = FlatStyle.Flat,
                AutoSize = true,
                MinimumSize = new Size((int)(108 * dpiScale), (int)(32 * dpiScale)),
                Height = (int)(32 * dpiScale),
                Padding = new Padding((int)(8 * dpiScale), 0, (int)(8 * dpiScale), 0),
                Cursor = Cursors.Hand,
                Margin = new Padding((int)(3 * dpiScale), (int)(2 * dpiScale), (int)(4 * dpiScale), (int)(2 * dpiScale)),
                UseMnemonic = false
            };
            btnBell.FlatAppearance.BorderSize = 0;
            btnBell.Click += (s, e) =>
            {
                using var dlg = new frmMemberNotifications(RefreshNotificationBell, NavigateToTabFromNotification);
                dlg.ShowDialog(this);
                RefreshNotificationBell();
            };
            RefreshNotificationBell();

            var notiTimer = new System.Windows.Forms.Timer { Interval = 45000 };
            notiTimer.Tick += (s, e) => RefreshNotificationBell();
            notiTimer.Start();
            this.FormClosed += (s, e) => { notiTimer.Stop(); notiTimer.Dispose(); };

            Button btnRefresh = new Button
            {
                Text = "🔄 Làm mới",
                Font = UITheme.FontSmallBold,
                BackColor = Color.FromArgb(241, 245, 249),
                ForeColor = UITheme.TextDark,
                FlatStyle = FlatStyle.Flat,
                Size = new Size((int)(96 * dpiScale), (int)(32 * dpiScale)),
                Cursor = Cursors.Hand,
                Margin = new Padding((int)(3 * dpiScale), (int)(2 * dpiScale), (int)(3 * dpiScale), (int)(2 * dpiScale)),
                UseMnemonic = false
            };
            btnRefresh.FlatAppearance.BorderSize = 0;
            btnRefresh.Click += (s, e) =>
            {
                RefreshNotificationBell();
                RefreshSidebarAvatar();
                NavigateTo(currentViewKey, true);
                MessageBox.Show("Đã làm mới dữ liệu hệ thống thành công!", "Làm mới", MessageBoxButtons.OK, MessageBoxIcon.Information);
            };

            pnlRight.Controls.Add(lblBranch);
            pnlRight.Controls.Add(lblHeaderClock);
            pnlRight.Controls.Add(btnBell);
            pnlRight.Controls.Add(btnRefresh);

            header.Controls.Add(pnlRight);
            return header;
        }

        public void RefreshNotificationBell()
        {
            if (btnBell == null || btnBell.IsDisposed) return;
            int unread = QuanLyGym.UI.Services.MemberService.Instance.GetUnreadNotificationCount();
            if (unread > 0)
            {
                btnBell.Text = $"● Thông báo ({unread})";
                btnBell.BackColor = Color.FromArgb(254, 243, 199);
                btnBell.ForeColor = Color.FromArgb(180, 83, 9);
            }
            else
            {
                btnBell.Text = "Thông báo (0)";
                btnBell.BackColor = Color.FromArgb(241, 245, 249);
                btnBell.ForeColor = UITheme.TextMuted;
            }
        }

        public void RefreshSidebarAvatar()
        {
            if (picSidebarAvatar == null || picSidebarAvatar.IsDisposed) return;
            string? path = QuanLyGym.UI.Services.MemberService.Instance.GetCurrentAvatarPath();
            try
            {
                var oldImg = picSidebarAvatar.Image;
                if (!string.IsNullOrEmpty(path) && File.Exists(path))
                {
                    byte[] bytes = File.ReadAllBytes(path);
                    using var ms = new MemoryStream(bytes);
                    using var tmp = Image.FromStream(ms);
                    picSidebarAvatar.Image = new Bitmap(tmp);
                    picSidebarAvatar.Visible = true;
                    lblSidebarAvatarTxt.Visible = false;
                }
                else
                {
                    picSidebarAvatar.Image = null;
                    picSidebarAvatar.Visible = false;
                    lblSidebarAvatarTxt.Visible = true;
                }
                oldImg?.Dispose();
            }
            catch
            {
                picSidebarAvatar.Visible = false;
                lblSidebarAvatarTxt.Visible = true;
            }
        }

        public void NavigateTo(string viewKey, bool forceReload = false)
        {
            if (currentViewKey == viewKey && !forceReload) return;
            currentViewKey = viewKey;

            foreach (var btn in navButtons)
            {
                bool isActive = (btn.Tag?.ToString() == viewKey);
                btn.BackColor = isActive ? UITheme.SidebarActive : Color.Transparent;
                if (isActive)
                {
                    btn.ForeColor = UITheme.SidebarTextActive;
                }
                else
                {
                    btn.ForeColor = (btn.Tag?.ToString() == "Upgrade")
                        ? Color.FromArgb(245, 158, 11)
                        : UITheme.SidebarText;
                }
            }

            switch (viewKey)
            {
                case "Dashboard":
                    lblHeaderTitle.Text = "TỔNG QUAN HỘI VIÊN (DASHBOARD)";
                    lblHeaderSubtitle.Text = "Theo dõi gói tập, lịch tập hôm nay, điểm danh và tiến độ thể hình";
                    break;
                case "Membership":
                    lblHeaderTitle.Text = "GÓI TẬP & THẺ HỘI VIÊN";
                    lblHeaderSubtitle.Text = "Thông tin thẻ hội viên điện tử, thời hạn và danh sách đặc quyền gói tập";
                    break;
                case "Upgrade":
                    lblHeaderTitle.Text = "NÂNG CẤP GÓI TẬP KÈM HUẤN LUYỆN VIÊN (PT 1-1)";
                    lblHeaderSubtitle.Text = "Chuyển đổi từ gói Classic lên các gói tập có HLV cá nhân để đạt hiệu quả tối đa";
                    break;
                case "Schedule":
                    lblHeaderTitle.Text = "LỊCH TẬP & ĐẶT LỊCH HUẤN LUYỆN VIÊN (PT)";
                    lblHeaderSubtitle.Text = "Xem lịch tập trong tuần, đăng ký ca tập mới và đặt lịch hẹn 1-1 với PT";
                    break;
                case "GroupClass":
                    lblHeaderTitle.Text = "ĐĂNG KÝ LỚP TẬP NHÓM";
                    lblHeaderSubtitle.Text = "Khám phá và đăng ký tham gia các lớp Yoga, Boxing, Zumba, Pilates tại chi nhánh";
                    break;
                case "CheckIn":
                    lblHeaderTitle.Text = "NHẬT KÍ ĐIỂM DANH";
                    lblHeaderSubtitle.Text = "Theo dõi lịch sử điểm danh và trạng thái phê duyệt buổi tập theo lịch hoặc bảng Excel";
                    break;
                case "TrainingPlans":
                    lblHeaderTitle.Text = "GIÁO ÁN CỦA TÔI";
                    lblHeaderSubtitle.Text = "Xem lịch tập, dinh dưỡng và yêu cầu PT duyệt";
                    break;
                case "Progress":
                    lblHeaderTitle.Text = "THEO DÕI CHỈ SỐ INBODY & THỂ HÌNH";
                    lblHeaderSubtitle.Text = "Ghi nhận cân nặng, tỷ lệ mỡ, khối lượng cơ và so sánh tiến trình vóc dáng";
                    break;
                case "Incident":
                    lblHeaderTitle.Text = "BÁO HỎNG THIẾT BỊ & PHẢN ÁNH DỊCH VỤ";
                    lblHeaderSubtitle.Text = "Gửi thông báo sự cố máy tập hoặc đóng góp ý kiến nâng cao chất lượng dịch vụ chi nhánh";
                    break;
                case "Profile":
                    lblHeaderTitle.Text = "HỒ SƠ CÁ NHÂN & BẢO MẬT TÀI KHOẢN";
                    lblHeaderSubtitle.Text = "Cập nhật thông tin liên hệ, chi nhánh tập và thay đổi mật khẩu";
                    break;
            }

            UserControl view;
            if (forceReload && viewCache.TryGetValue(viewKey, out var oldView))
            {
                pnlContentContainer.Controls.Remove(oldView);
                oldView.Dispose();
                viewCache.Remove(viewKey);
            }

            if (!viewCache.TryGetValue(viewKey, out view!))
            {
                view = viewKey switch
                {
                    "Dashboard" => new ucMemberDashboard(key => NavigateTo(key)),
                    "Membership" => new ucMemberMembership(key => NavigateTo(key)),
                    "Upgrade" => new ucMemberUpgradePackage(key => NavigateTo(key)),
                    "Schedule" => new ucMemberSchedule(),
                    "GroupClass" => new ucMemberGroupClass(),
                    "CheckIn" => new ucMemberCheckIn(),
                    "Progress" => new ucMemberProgress(),
                    "TrainingPlans" => new QuanLyGym.UI.Forms.Chat.TrainingPlansView(false),
                    "Incident" => new ucMemberIncident(),
                    "Profile" => new ucMemberProfile(RefreshSidebarAvatar),
                    _ => new ucMemberDashboard(key => NavigateTo(key))
                };
                view.Dock = DockStyle.Fill;
                viewCache[viewKey] = view;
                pnlContentContainer.Controls.Add(view);
            }

            pnlContentContainer.SuspendLayout();
            foreach (Control c in pnlContentContainer.Controls)
            {
                c.Visible = (c == view);
            }
            view.BringToFront();
            if (view is QuanLyGym.UI.Forms.Chat.TrainingPlansView trainingPlans) trainingPlans.RefreshPlans();
            view.AutoScrollPosition = new Point(0, 0);
            pnlContentContainer.ResumeLayout(true);
            view.PerformLayout();
            view.Invalidate(true);
        }

        private void NavigateToTabFromNotification(string tabKey)
        {
            if (!string.IsNullOrWhiteSpace(tabKey))
            {
                NavigateTo(tabKey);
            }
        }
    }
}
