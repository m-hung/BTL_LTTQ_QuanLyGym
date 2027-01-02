using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows.Forms;
using System.Windows.Forms.DataVisualization.Charting;
using QuanLyGym.BLL.Models;
using QuanLyGym.BLL.Services;
using QuanLyGym.UI.Helpers;
using QuanLyGym.UI.Forms.Admin.Views;

namespace QuanLyGym.UI.Forms.Admin
{
    public partial class frmAdminMain : Form
    {
        private static readonly Color HeaderColor = Color.White;
        private static readonly Color CardColor = Color.White;
        private static readonly Color BorderColor = Color.FromArgb(226, 232, 240);
        private static readonly Color MutedColor = Color.FromArgb(100, 116, 139);
        private static readonly Color Orange = Color.FromArgb(249, 115, 22);
        private static readonly Color Blue = Color.FromArgb(37, 99, 235);

        private readonly Button _btnPlans = new();
        private AdminTrainingPlans? _plans;
        private readonly Button _btnNavIncident = new();
        private readonly Button _btnNavGeneralReport = new();
        private ucAdminGeneralReport? _ucGeneralReport;
        private ucAdminIncident? _ucIncident;
        private readonly Button _btnNavNotification = new();
        private ucAdminNotification? _ucNotification;
        private readonly Button _btnNavQrCheckIn = new();
        private ucAdminQrCheckIn? _ucQrCheckIn;
        private int _pendingIncidentCount;
        private int _clockPollCounter;
        private Button? _activeNav;
        private readonly Dictionary<Button, DateTime> _pageLastLoaded = new();
        private static readonly TimeSpan PageCacheTtl = TimeSpan.FromSeconds(30);
        private ToolTip? _chartToolTip;
        private string _activeToolTipText = "";

        // Custom rows and controls for Overview Dashboard
        private TableLayoutPanel _tblRow4 = null!;
        private TableLayoutPanel _tblRow5 = null!;
        private Panel _pnlCardPackage = null!;
        private Chart _chartPackageShare = null!;
        private Panel _pnlCardRecentPT = null!;
        private DataGridView _gridRecentPT = null!;
        private Panel _pnlCardRecentOrders = null!;
        private DataGridView _gridRecentOrders = null!;
        private Panel _pnlKpiEquipmentIncident = null!;
        private Label _lblKpiEquipmentIncidentValue = null!;
        private Label _lblKpiEquipmentIncidentSub = null!;

        public frmAdminMain()
        {
            InitializeComponent();
            InitializeCustomControls();
            var summaryButton = new Button
            {
                Text = "AI Tóm tắt vận hành hôm nay", Dock = DockStyle.Right, Width = 216,
                FlatStyle = FlatStyle.Flat, BackColor = Color.White, ForeColor = Color.FromArgb(234, 88, 12),
                Font = btnExportReport.Font, Cursor = Cursors.Hand
            };
            summaryButton.FlatAppearance.BorderColor = Orange;
            summaryButton.Click += async (_, _) =>
            {
                var chat = OwnedForms.OfType<QuanLyGym.UI.Forms.Chat.frmChatbot>().FirstOrDefault();
                if (chat == null)
                {
                    chat = new QuanLyGym.UI.Forms.Chat.frmChatbot();
                    chat.Show(this);
                }
                if (chat.WindowState == FormWindowState.Minimized) chat.WindowState = FormWindowState.Normal;
                chat.Activate();
                await chat.AskAsync("AI Tóm tắt vận hành hôm nay");
            };
            pnlTitleBar.Controls.Add(summaryButton);
            pnlTitleBar.Controls.SetChildIndex(summaryButton, 0);
        }

        private void frmAdminMain_Load(object sender, EventArgs e)
        {
            SetActiveNav(btnNavOverview);

            // Hiển thị tài khoản đang đăng nhập
            lblUserName.Text = UserSession.DisplayName;
            lblUserRole.Text = "Quản trị viên";

            tmrClock.Start();
            tmrClock_Tick(this, EventArgs.Empty);

            // Tạo avatar và logo tròn mềm mại
            MakeCircular(lblLogo);
            MakeCircular(lblAvatar);
            lblLogo.SizeChanged += (s, ev) => MakeCircular(lblLogo);
            lblAvatar.SizeChanged += (s, ev) => MakeCircular(lblAvatar);

            void refreshAdminBell()
            {
                try
                {
                    QuanLyGym.BLL.Services.NotificationService.Instance.EnsureAdminMaintenanceReminders();
                    _pendingIncidentCount = QuanLyGym.BLL.Services.NotificationService.Instance.GetUnreadCount(UserSession.AccountID, "Admin", null);
                    btnNotification.Invalidate();
                }
                catch { }
            }

            refreshAdminBell();

            var adminNotiTimer = new System.Windows.Forms.Timer { Interval = 45000 };
            adminNotiTimer.Tick += (s, e) => refreshAdminBell();
            adminNotiTimer.Start();
            this.FormClosed += (s, e) => { adminNotiTimer.Stop(); adminNotiTimer.Dispose(); };

            // Hiệu ứng hover cho nút Đăng xuất và Chuông thông báo
            btnLogout.MouseEnter += (s, ev) =>
            {
                btnLogout.BackColor = Color.FromArgb(241, 245, 249);
                btnLogout.FlatAppearance.BorderColor = Orange;
            };
            btnLogout.MouseLeave += (s, ev) =>
            {
                btnLogout.BackColor = Color.White;
                btnLogout.FlatAppearance.BorderColor = Color.FromArgb(203, 213, 225);
            };

            btnNotification.MouseEnter += (s, ev) =>
            {
                btnNotification.ForeColor = Color.FromArgb(15, 23, 42);
                btnNotification.BackColor = Color.FromArgb(241, 245, 249);
            };
            btnNotification.MouseLeave += (s, ev) =>
            {
                btnNotification.ForeColor = Color.FromArgb(71, 85, 105);
                btnNotification.BackColor = Color.Transparent;
            };
            btnNotification.Visible = true;
            btnNotification.Text = "";
            btnNotification.Paint += BtnNotification_Paint;
            btnNotification.Click += (s, ev) =>
            {
                using var center = new QuanLyGym.UI.Forms.Common.frmNotificationsCenter(
                    UserSession.AccountID,
                    "Admin",
                    null,
                    0,
                    RefreshNotificationBadge,
                    null,
                    item =>
                    {
                        string text = $"{item.NotificationType} {item.Title} {item.Content}".ToLowerInvariant();
                        if (text.Contains("báo hỏng") || text.Contains("phản ánh") || text.Contains("sự cố") || text.Contains("incident") || text.Contains("phản hồi") || text.Contains("báo cáo"))
                        {
                            SetActiveNav(_btnNavIncident);
                            ShowPage(_btnNavIncident);
                            return true;
                        }
                        if (text.Contains("bảo trì") || text.Contains("maintenance") || text.Contains("thiết bị"))
                        {
                            btnNavMaintenance.PerformClick();
                            string keyword = ExtractMaintenanceKeyword(item.Title, item.Content);
                            if (!string.IsNullOrWhiteSpace(keyword))
                                _ucMaintenance?.FocusByKeyword(keyword);
                            return true;
                        }
                        return false;
                    });
                center.ShowDialog(this);
                RefreshNotificationBadge();
            };

            var notiTimer = new System.Windows.Forms.Timer { Interval = 30000 };
            notiTimer.Tick += (s, ev) => RefreshNotificationBadge();
            notiTimer.Start();
            FormClosed += (s, ev) =>
            {
                notiTimer.Stop();
                notiTimer.Dispose();
            };

            // Hiệu ứng hover cho nút Xuất báo cáo
            btnExportReport.MouseEnter += (s, ev) =>
            {
                btnExportReport.BackColor = Color.FromArgb(234, 88, 12);
            };
            btnExportReport.MouseLeave += (s, ev) =>
            {
                btnExportReport.BackColor = Orange;
            };

            // Khởi tạo ToolTip tuỳ chỉnh và gắn hiệu ứng hover cho các biểu đồ
            InitChartToolTip();
            AttachChartHover(chartRevenue, pt => $"Tháng {pt.AxisLabel}\nDoanh thu: {pt.YValues[0]:N1} triệu VNĐ");
            AttachChartHover(chartBranch, pt => $"Chi nhánh {pt.AxisLabel}\nDoanh thu: {pt.YValues[0]:N1} triệu VNĐ");
            AttachChartHover(chartNewMember, pt => $"Tháng {pt.AxisLabel}\nHội viên mới: {pt.YValues[0]:N0} người", false);

            // Nạp dữ liệu thực tế từ Database
            LoadAllChartsAndData();
        }

        private void MakeCircular(Control c)
        {
            if (c.Width <= 0 || c.Height <= 0) return;
            using (var path = new System.Drawing.Drawing2D.GraphicsPath())
            {
                path.AddEllipse(0, 0, c.Width, c.Height);
                c.Region = new Region(path);
            }
        }

        private void lblAvatar_Paint(object sender, PaintEventArgs e)
        {
            e.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            using (var pen = new Pen(Orange, 1.5f))
            {
                e.Graphics.DrawEllipse(pen, 1, 1, lblAvatar.Width - 3, lblAvatar.Height - 3);
            }
        }

        private async void frmAdminMain_Shown(object sender, EventArgs e)
        {
            // Đảm bảo khi form hiển thị hoàn toàn thì nạp và render lại dữ liệu chuẩn kích thước
            LoadAllChartsAndData();
            await QrCameraView.WarmUpAsync();
        }

        public void LoadAllChartsAndData()
        {
            _pageLastLoaded[btnNavOverview] = DateTime.UtcNow;
            UpdateRevenueKpis();
            DrawRevenueChart();
            DrawPackageDistributionChart();
            LoadRecentPTSchedules();
            LoadRecentTransactions();
        }

        /// <summary>
        /// Cập nhật 4 thẻ KPI chỉ số doanh thu và quy mô từ Database.
        /// Bỏ ghi chú nhỏ ở 3 thẻ đầu, thẻ Nhân viên hiển thị số lượng PT, Thu ngân, Bảo vệ, Tạp vụ...
        /// </summary>
        private void UpdateRevenueKpis()
        {
            try
            {
                int currentYear = DateTime.Now.Year;
                var summary = RevenueService.Instance.GetRevenueSummary(currentYear);

                // 1. Thẻ Tổng doanh thu: Bỏ ghi chú nhỏ, căn giữa số liệu
                lblKpiRevenueTitle.Text = $"TỔNG DOANH THU ({currentYear})";
                if (summary.TotalRevenue >= 1_000_000_000m)
                    lblKpiRevenueValue.Text = $"{(summary.TotalRevenue / 1_000_000_000m):N2} tỷ đ";
                else if (summary.TotalRevenue >= 1_000_000m)
                    lblKpiRevenueValue.Text = $"{(summary.TotalRevenue / 1_000_000m):N1} triệu đ";
                else
                    lblKpiRevenueValue.Text = $"{summary.TotalRevenue:N0} đ";
                lblKpiRevenueSub.Visible = false;
                lblKpiRevenueValue.Location = new Point(10, 36);

                // 2. Thẻ Tổng hội viên: Bỏ ghi chú nhỏ, căn giữa số liệu
                lblKpiMemberTitle.Text = "TỔNG HỘI VIÊN";
                lblKpiMemberValue.Text = summary.TotalMembers.ToString("N0");
                lblKpiMemberSub.Visible = false;
                lblKpiMemberValue.Location = new Point(10, 36);

                // 3. Thẻ Chi nhánh: Bỏ ghi chú nhỏ, căn giữa số liệu
                lblKpiBranchTitle.Text = "CHI NHÁNH";
                lblKpiBranchValue.Text = summary.TotalBranches.ToString("N0");
                lblKpiBranchSub.Visible = false;
                lblKpiBranchValue.Location = new Point(10, 36);

                // 4. Thẻ Nhân viên: Hiển thị chi tiết số lượng thu ngân, bảo vệ, PT... từ Database
                lblKpiStaffTitle.Text = "NHÂN VIÊN";
                lblKpiStaffValue.Text = summary.TotalStaff.ToString("N0");
                lblKpiStaffSub.Visible = true;
                lblKpiStaffSub.Text = !string.IsNullOrWhiteSpace(summary.StaffRoleSummary)
                    ? summary.StaffRoleSummary
                    : "Chưa có dữ liệu";
                lblKpiStaffSub.ForeColor = Color.FromArgb(168, 85, 247);
                lblKpiStaffSub.Font = new Font("Segoe UI", 7.5F, FontStyle.Regular);
                lblKpiStaffSub.Location = new Point(12, 66);

                int newIncidentCount = IncidentService.Instance.GetNewIncidentCount();
                _lblKpiEquipmentIncidentValue.Text = newIncidentCount.ToString("N0");
                _lblKpiEquipmentIncidentSub.Text = newIncidentCount > 0
                    ? "Chờ Admin tiếp nhận / duyệt"
                    : "Đã xử lý hết";
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"[frmAdminMain.UpdateRevenueKpis] Error: {ex.Message}");
            }
        }

        private bool ShouldReloadPage(Button btn, bool created, bool loadedInConstructor = true)
        {
            var now = DateTime.UtcNow;
            if (created)
            {
                _pageLastLoaded[btn] = now;
                return !loadedInConstructor;
            }
            if (!_pageLastLoaded.TryGetValue(btn, out var last) || (now - last) >= PageCacheTtl)
            {
                _pageLastLoaded[btn] = now;
                return true;
            }
            return false;
        }

        private void ShowPage(Button btn)
        {
            SuspendLayout();
            try
            {
                // Trang Tổng quan chỉ hiện khi bấm "Tổng quan"
                pnlContent.Visible = (btn == btnNavOverview);
                if (btn == btnNavOverview && ShouldReloadPage(btnNavOverview, false))
                {
                    LoadAllChartsAndData();
                }

                // Trang Báo cáo Tổng quan
                if (btn == _btnNavGeneralReport)
                {
                    bool created = _ucGeneralReport == null;
                    if (created)
                    {
                        _ucGeneralReport = new ucAdminGeneralReport { Dock = DockStyle.Fill };
                        Controls.Add(_ucGeneralReport);
                    }
                    _ucGeneralReport!.Visible = true;
                    _ucGeneralReport.BringToFront();
                    if (ShouldReloadPage(_btnNavGeneralReport, created))
                        _ucGeneralReport.ReloadFromDatabase();
                }
                else if (_ucGeneralReport != null)
                {
                    _ucGeneralReport.Visible = false;
                }

                // Trang Chi nhánh
                if (btn == btnNavBranch)
                {
                    bool created = _ucBranch == null;
                    if (created)
                    {
                        _ucBranch = new ucAdminBranch { Dock = DockStyle.Fill };
                        Controls.Add(_ucBranch);
                        _ucBranch.BringToFront();
                    }
                    _ucBranch!.Visible = true;
                    if (ShouldReloadPage(btnNavBranch, created))
                        _ucBranch.ReloadFromDatabase();
                }
                else if (_ucBranch != null)
                {
                    _ucBranch.Visible = false;
                }

                // Trang Phòng tập & Studio
                if (btn == btnNavRoom)
                {
                    bool created = _ucRoom == null;
                    if (created)
                    {
                        _ucRoom = new ucAdminRoom { Dock = DockStyle.Fill };
                        Controls.Add(_ucRoom);
                        _ucRoom.BringToFront();
                    }
                    _ucRoom!.Visible = true;
                    if (ShouldReloadPage(btnNavRoom, created))
                        _ucRoom.LoadData();
                }
                else if (_ucRoom != null)
                {
                    _ucRoom.Visible = false;
                }

                // Trang Quản Lý Lớp Học Nhóm
                if (btn == btnNavGroupClass)
                {
                    bool created = _ucGroupClass == null;
                    if (created)
                    {
                        _ucGroupClass = new ucAdminGroupClass { Dock = DockStyle.Fill };
                        _ucGroupClass.OnNavigateToAttendance += classId => OpenClassAttendance(classId);
                        Controls.Add(_ucGroupClass);
                        _ucGroupClass.BringToFront();
                    }
                    _ucGroupClass!.Visible = true;
                    if (ShouldReloadPage(btnNavGroupClass, created))
                        _ucGroupClass.LoadData();
                }
                else if (_ucGroupClass != null)
                {
                    _ucGroupClass.Visible = false;
                }

                // Trang Điểm Danh Tham Gia Lớp
                if (btn == btnNavClassAttendance)
                {
                    bool created = _ucClassAttendance == null;
                    if (created)
                    {
                        _ucClassAttendance = new ucAdminClassAttendance { Dock = DockStyle.Fill };
                        _ucClassAttendance.OnNavigateToClasses += () =>
                        {
                            SetActiveNav(btnNavGroupClass);
                            ShowPage(btnNavGroupClass);
                        };
                        Controls.Add(_ucClassAttendance);
                        _ucClassAttendance.BringToFront();
                    }
                    _ucClassAttendance!.Visible = true;
                    if (ShouldReloadPage(btnNavClassAttendance, created))
                        _ucClassAttendance.LoadData();
                }
                else if (_ucClassAttendance != null)
                {
                    _ucClassAttendance.Visible = false;
                }

                // Trang Nhân viên
                if (btn == btnNavStaff)
                {
                    bool created = _ucStaff == null;
                    if (created)
                    {
                        _ucStaff = new ucAdminStaff { Dock = DockStyle.Fill };
                        Controls.Add(_ucStaff);
                        _ucStaff.BringToFront();
                    }
                    _ucStaff!.Visible = true;
                    if (ShouldReloadPage(btnNavStaff, created))
                        _ucStaff.ReloadFromDatabase();
                }
                else if (_ucStaff != null)
                {
                    _ucStaff.Visible = false;
                }

                // Trang Hội viên
                if (btn == btnNavMember)
                {
                    bool created = _ucMember == null;
                    if (created)
                    {
                        _ucMember = new ucAdminMember { Dock = DockStyle.Fill };
                        Controls.Add(_ucMember);
                        _ucMember.BringToFront();
                    }
                    _ucMember!.Visible = true;
                    if (ShouldReloadPage(btnNavMember, created))
                        _ucMember.ReloadFromDatabase();
                }
                else if (_ucMember != null)
                {
                    _ucMember.Visible = false;
                }

                // Trang Thiết bị
                if (btn == btnNavEquipment)
                {
                    bool created = _ucEquipment == null;
                    if (created)
                    {
                        _ucEquipment = new ucAdminEquipment { Dock = DockStyle.Fill };
                        Controls.Add(_ucEquipment);
                        _ucEquipment.BringToFront();
                    }
                    _ucEquipment!.Visible = true;
                    if (ShouldReloadPage(btnNavEquipment, created))
                        _ucEquipment.ReloadFromDatabase();
                }
                else if (_ucEquipment != null)
                {
                    _ucEquipment.Visible = false;
                }

                // Trang Lịch sử bảo trì - bảo dưỡng
                if (btn == btnNavMaintenance)
                {
                    bool created = _ucMaintenance == null;
                    if (created)
                    {
                        _ucMaintenance = new ucAdminMaintenance { Dock = DockStyle.Fill };
                        Controls.Add(_ucMaintenance);
                        _ucMaintenance.BringToFront();
                    }
                    _ucMaintenance!.Visible = true;
                    if (ShouldReloadPage(btnNavMaintenance, created))
                        _ucMaintenance.ReloadFromDatabase();
                }
                else if (_ucMaintenance != null)
                {
                    _ucMaintenance.Visible = false;
                }

                // Trang Gói tập Gym
                if (btn == btnNavPackage)
                {
                    bool created = _ucPackage == null;
                    if (created)
                    {
                        _ucPackage = new ucAdminPackage { Dock = DockStyle.Fill };
                        Controls.Add(_ucPackage);
                        _ucPackage.BringToFront();
                    }
                    _ucPackage!.Visible = true;
                    if (ShouldReloadPage(btnNavPackage, created))
                        _ucPackage.ReloadFromDatabase();
                }
                else if (_ucPackage != null)
                {
                    _ucPackage.Visible = false;
                }

                // Trang Lịch hẹn PT & Huấn luyện 1-1
                if (btn == btnNavPTSchedule)
                {
                    bool created = _ucPTSchedule == null;
                    if (created)
                    {
                        _ucPTSchedule = new ucAdminPTSchedule { Dock = DockStyle.Fill };
                        Controls.Add(_ucPTSchedule);
                        _ucPTSchedule.BringToFront();
                    }
                    _ucPTSchedule!.Visible = true;
                    if (ShouldReloadPage(btnNavPTSchedule, created))
                        _ucPTSchedule.LoadData();
                }
                else if (_ucPTSchedule != null)
                {
                    _ucPTSchedule.Visible = false;
                }

                // Trang Tài khoản
                if (btn == btnNavAccount)
                {
                    bool created = _ucAccount == null;
                    if (created)
                    {
                        _ucAccount = new ucAdminAccount { Dock = DockStyle.Fill };
                        Controls.Add(_ucAccount);
                        _ucAccount.BringToFront();
                    }
                    _ucAccount!.Visible = true;
                    if (ShouldReloadPage(btnNavAccount, created))
                        _ucAccount.ReloadFromDatabase();
                }
                else if (_ucAccount != null)
                {
                    _ucAccount.Visible = false;
                }

                if (btn == _btnPlans)
                {
                    bool created = _plans == null;
                    if (created) { _plans = new AdminTrainingPlans { Dock = DockStyle.Fill }; Controls.Add(_plans); }
                    _plans!.Visible = true;
                    _plans.BringToFront();
                    if (ShouldReloadPage(_btnPlans, created, loadedInConstructor: false))
                        _plans.Reload();
                }
                else if (_plans != null) _plans.Visible = false;

                if (btn == _btnNavIncident)
                {
                    bool created = _ucIncident == null;
                    if (created)
                    {
                        _ucIncident = new ucAdminIncident { Dock = DockStyle.Fill };
                        _ucIncident.OnIncidentsChanged += RefreshNotificationBadge;
                        Controls.Add(_ucIncident);
                        _ucIncident.BringToFront();
                    }
                    _ucIncident!.Visible = true;
                    if (ShouldReloadPage(_btnNavIncident, created))
                    {
                        _ucIncident.ReloadFromDatabase();
                        RefreshNotificationBadge();
                    }
                }
                else if (_ucIncident != null)
                {
                    _ucIncident.Visible = false;
                }

                if (btn == _btnNavNotification)
                {
                    bool created = _ucNotification == null;
                    if (created)
                    {
                        _ucNotification = new ucAdminNotification { Dock = DockStyle.Fill };
                        Controls.Add(_ucNotification);
                        _ucNotification.BringToFront();
                    }
                    _ucNotification!.Visible = true;
                    if (ShouldReloadPage(_btnNavNotification, created))
                        _ucNotification.ReloadHistory();
                }
                else if (_ucNotification != null)
                {
                    _ucNotification.Visible = false;
                }

                if (btn == _btnNavQrCheckIn)
                {
                    if (_ucQrCheckIn == null)
                    {
                        _ucQrCheckIn = new ucAdminQrCheckIn { Dock = DockStyle.Fill };
                        Controls.Add(_ucQrCheckIn);
                    }
                    _ucQrCheckIn.Visible = true;
                    _ucQrCheckIn.BringToFront();
                    _ucQrCheckIn.ActivatePage();
                }
                else if (_ucQrCheckIn != null)
                {
                    _ucQrCheckIn.Visible = false;
                }
            }
            finally
            {
                ResumeLayout(true);
            }
        }

        public void OpenIncidentPage(int? incidentId = null)
        {
            SetActiveNav(_btnNavIncident);
            ShowPage(_btnNavIncident);
            if (incidentId.HasValue && incidentId.Value > 0)
                _ucIncident?.SelectIncidentById(incidentId.Value);
            else
                _ucIncident?.FilterPendingNew();
        }

        public void RefreshNotificationBadge()
        {
            try
            {
                _pendingIncidentCount = IncidentService.Instance.GetNewIncidentCount();
                btnNotification.Invalidate();
            }
            catch
            {
                _pendingIncidentCount = 0;
            }
        }

        private static string ExtractMaintenanceKeyword(string title, string content)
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

        private void BtnNotification_Paint(object? sender, PaintEventArgs e)
        {
            e.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            int bellSize = 22;
            var bellRect = new Rectangle((btnNotification.Width - bellSize) / 2, (btnNotification.Height - bellSize) / 2, bellSize, bellSize);
            QuanLyGym.UI.Forms.PT.PTUITheme.DrawVectorBell(e.Graphics, bellRect, Color.FromArgb(71, 85, 105));

            if (_pendingIncidentCount <= 0) return;

            string badgeText = _pendingIncidentCount > 99 ? "99+" : _pendingIncidentCount.ToString();
            int diameter = badgeText.Length > 2 ? 22 : 18;
            int x = btnNotification.Width - diameter - 3;
            int y = 5;
            var rect = new Rectangle(x, y, diameter, 18);

            using var bgBrush = new SolidBrush(Color.FromArgb(239, 68, 68));
            using var borderPen = new Pen(HeaderColor, 1.5f);
            e.Graphics.FillEllipse(bgBrush, rect);
            e.Graphics.DrawEllipse(borderPen, rect);

            using var textBrush = new SolidBrush(Color.White);
            using var font = new Font("Segoe UI", 7.2F, FontStyle.Bold);
            var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
            e.Graphics.DrawString(badgeText, font, textBrush, rect, sf);
        }

        private void BtnNotification_Click(object? sender, EventArgs e)
        {
            RefreshNotificationBadge();
            var pending = IncidentService.Instance.GetPendingNewIncidents(6);

            var menu = new ContextMenuStrip
            {
                BackColor = CardColor,
                ForeColor = Color.FromArgb(15, 23, 42),
                ShowImageMargin = false,
                Font = new Font("Segoe UI", 9F),
                Renderer = new LightMenuRenderer()
            };

            if (_pendingIncidentCount == 0)
            {
                var emptyItem = new ToolStripMenuItem("✅ Không có sự cố / phản hồi mới chờ tiếp nhận")
                {
                    Enabled = false,
                    ForeColor = Color.FromArgb(22, 163, 74)
                };
                menu.Items.Add(emptyItem);
                menu.Items.Add(new ToolStripSeparator());
                var openAll = new ToolStripMenuItem("📋 Mở trang Quản lý Sự cố & Phản hồi →");
                openAll.Click += (_, _) =>
                {
                    SetActiveNav(_btnNavIncident);
                    ShowPage(_btnNavIncident);
                };
                menu.Items.Add(openAll);
            }
            else
            {
                var header = new ToolStripMenuItem($"🔔 {_pendingIncidentCount} sự cố / phản hồi mới chờ tiếp nhận")
                {
                    Enabled = false,
                    ForeColor = Color.FromArgb(234, 88, 12),
                    Font = new Font("Segoe UI", 9F, FontStyle.Bold)
                };
                menu.Items.Add(header);
                menu.Items.Add(new ToolStripSeparator());

                foreach (var inc in pending)
                {
                    string icon = inc.IsEquipment ? "🔧" : "⭐";
                    string label = $"{icon} {inc.CodeDisplay} • {inc.TargetDisplay} ({inc.ReporterUsername})";
                    if (label.Length > 68) label = label.Substring(0, 65) + "...";

                    int targetId = inc.IncidentID;
                    var item = new ToolStripMenuItem(label) { ForeColor = Color.FromArgb(15, 23, 42) };
                    item.Click += (_, _) => OpenIncidentPage(targetId);
                    menu.Items.Add(item);
                }

                menu.Items.Add(new ToolStripSeparator());
                var viewPending = new ToolStripMenuItem("📋 Xem tất cả ca Chờ tiếp nhận (New) →")
                {
                    ForeColor = Color.FromArgb(2, 132, 199),
                    Font = new Font("Segoe UI", 9F, FontStyle.Bold)
                };
                viewPending.Click += (_, _) => OpenIncidentPage(null);
                menu.Items.Add(viewPending);
            }

            menu.Show(btnNotification, new Point(-260, btnNotification.Height));
        }

        private sealed class LightMenuRenderer : ToolStripProfessionalRenderer
        {
            protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e)
            {
                using var b = new SolidBrush(CardColor);
                e.Graphics.FillRectangle(b, e.AffectedBounds);
            }

            protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e)
            {
                using var p = new Pen(BorderColor);
                e.Graphics.DrawRectangle(p, 0, 0, e.AffectedBounds.Width - 1, e.AffectedBounds.Height - 1);
            }

            protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e)
            {
                if (e.Item.Selected && e.Item.Enabled)
                {
                    using var b = new SolidBrush(Color.FromArgb(239, 246, 255));
                    e.Graphics.FillRectangle(b, new Rectangle(Point.Empty, e.Item.Size));
                }
            }

            protected override void OnRenderSeparator(ToolStripSeparatorRenderEventArgs e)
            {
                int y = e.Item.Height / 2;
                using var p = new Pen(BorderColor);
                e.Graphics.DrawLine(p, 8, y, e.Item.Width - 8, y);
            }
        }

        public void OpenClassAttendance(int classId)
        {
            SetActiveNav(btnNavClassAttendance);
            ShowPage(btnNavClassAttendance);
            _ucClassAttendance?.FilterByClass(classId);
        }

        private void tmrClock_Tick(object sender, EventArgs e)
        {
            lblDateTime.Text = DateTime.Now.ToString("dd/MM/yyyy — HH:mm");
            if (++_clockPollCounter >= 15)
            {
                _clockPollCounter = 0;
                RefreshNotificationBadge();
            }
        }

        private void btnNav_Click(object? sender, EventArgs e)
        {
            if (sender is not Button btn) return;
            SetActiveNav(btn);
            ShowPage(btn);
        }

        private void btnLogout_Click(object sender, EventArgs e)
        {
            UserSession.Logout(this);
        }

        private void InitializeCustomControls()
        {
            // Taskbar dọc cuộn tự động khi cửa sổ thu nhỏ
            flpNav.AutoScroll = true;

            // Cấu hình các nút điều hướng (Taskbar Dọc)
            ConfigureNavButton(btnNavOverview, "btnNavOverview", "▦  Tổng quan");
            ConfigureNavButton(_btnNavGeneralReport, "btnNavGeneralReport", "▤  Báo cáo doanh thu");
            _btnNavGeneralReport.Click += btnNav_Click;
            flpNav.Controls.Add(_btnNavGeneralReport);
            flpNav.Controls.SetChildIndex(_btnNavGeneralReport, 1);
            ConfigureNavButton(btnNavBranch, "btnNavBranch", "⌂  Chi nhánh");
            ConfigureNavButton(btnNavRoom, "btnNavRoom", "🏢  Phòng tập");
            ConfigureNavButton(btnNavGroupClass, "btnNavGroupClass", "👥  Lớp học nhóm");
            ConfigureNavButton(btnNavClassAttendance, "btnNavClassAttendance", "📋  Điểm danh lớp");
            btnNavClassAttendance.Visible = false;
            ConfigureNavButton(btnNavStaff, "btnNavStaff", "☺  Nhân viên");
            ConfigureNavButton(btnNavMember, "btnNavMember", "♙  Hội viên");
            ConfigureNavButton(btnNavEquipment, "btnNavEquipment", "⚙  Thiết bị");
            ConfigureNavButton(btnNavMaintenance, "btnNavMaintenance", "🔧  Bảo trì");
            ConfigureNavButton(btnNavPackage, "btnNavPackage", "📦  Gói tập");
            ConfigureNavButton(btnNavPTSchedule, "btnNavPTSchedule", "📅  Lịch hẹn PT");
            ConfigureNavButton(btnNavAccount, "btnNavAccount", "🔑  Tài khoản");

            ConfigureNavButton(_btnNavIncident, "btnNavIncident", "🚨  Sự cố & Phản hồi");
            _btnNavIncident.Click += btnNav_Click;
            flpNav.Controls.Add(_btnNavIncident);
            flpNav.Controls.SetChildIndex(_btnNavIncident, flpNav.Controls.IndexOf(btnNavMaintenance) + 1);

            ConfigureNavButton(_btnNavNotification, "btnNavNotification", "📢  Gửi thông báo");
            _btnNavNotification.Click += btnNav_Click;
            flpNav.Controls.Add(_btnNavNotification);
            flpNav.Controls.SetChildIndex(_btnNavNotification, flpNav.Controls.IndexOf(_btnNavIncident) + 1);

            ConfigureNavButton(_btnPlans, "btnTrainingPlans", "▤  Giáo án");
            _btnPlans.Click += btnNav_Click;
            flpNav.Controls.Add(_btnPlans);

            // Nút Check-in QR
            _btnNavQrCheckIn.TabIndex = btnNavAccount.TabIndex + 1;
            ConfigureNavButton(_btnNavQrCheckIn, "btnNavQrCheckIn", "▣  Check-in QR");
            _btnNavQrCheckIn.Click += btnNav_Click;
            flpNav.Controls.Add(_btnNavQrCheckIn);

            var chatButton = new Button { TabIndex = _btnNavQrCheckIn.TabIndex + 1 };
            ConfigureNavButton(chatButton, "btnChatAssistant", "✦  Trợ lý AI");
            chatButton.Click += (_, _) =>
            {
                var chat = OwnedForms.OfType<QuanLyGym.UI.Forms.Chat.frmChatbot>().FirstOrDefault();
                if (chat == null) new QuanLyGym.UI.Forms.Chat.frmChatbot().Show(this);
                else
                {
                    if (chat.WindowState == FormWindowState.Minimized) chat.WindowState = FormWindowState.Normal;
                    chat.Activate();
                }
            };
            flpNav.Controls.Add(chatButton);
            // Đường viền phân cách thanh sidebar dọc & header
            pnlHeader.Paint += (s, ev) =>
            {
                using var pen = new Pen(BorderColor, 1f);
                ev.Graphics.DrawLine(pen, 0, pnlHeader.Height - 1, pnlHeader.Width, pnlHeader.Height - 1);
            };
            flpNav.Paint += (s, ev) =>
            {
                using var pen = new Pen(BorderColor, 1f);
                ev.Graphics.DrawLine(pen, flpNav.Width - 1, 0, flpNav.Width - 1, flpNav.Height);
            };
            foreach (Control ctrl in flpNav.Controls)
            {
                if (ctrl is Button navBtn)
                {
                    navBtn.Paint += (s, ev) =>
                    {
                        if (s is Button b && b == _activeNav)
                        {
                            using var brush = new SolidBrush(Orange);
                            ev.Graphics.FillRectangle(brush, 0, 6, 3, b.Height - 12);
                        }
                    };
                }
            }

            // Nút Xuất báo cáo
            if (btnExportReport != null)
            {
                btnExportReport.Text = "📄 Xuất báo cáo";
            }

            // Cấu hình 4 thẻ chỉ số KPI
            SetupKpiPanel(pnlKpiRevenue, lblKpiRevenueTitle, lblKpiRevenueValue, lblKpiRevenueSub, "TỔNG DOANH THU", "0 đ", "", Orange);
            SetupKpiPanel(pnlKpiMember, lblKpiMemberTitle, lblKpiMemberValue, lblKpiMemberSub, "TỔNG HỘI VIÊN", "0", "", Blue);
            SetupKpiPanel(pnlKpiBranch, lblKpiBranchTitle, lblKpiBranchValue, lblKpiBranchSub, "CHI NHÁNH", "0", "", Color.FromArgb(22, 163, 74));
            SetupKpiPanel(pnlKpiStaff, lblKpiStaffTitle, lblKpiStaffValue, lblKpiStaffSub, "NHÂN VIÊN", "0", "Đang tải...", Color.FromArgb(124, 58, 237));
            _pnlKpiEquipmentIncident = CreateEquipmentIncidentKpi();
            tblKpi.Controls.Clear();
            tblKpi.ColumnStyles.Clear();
            tblKpi.ColumnCount = 5;
            for (int i = 0; i < 5; i++) tblKpi.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 20F));
            tblKpi.Controls.Add(pnlKpiRevenue, 0, 0);
            tblKpi.Controls.Add(pnlKpiMember, 1, 0);
            tblKpi.Controls.Add(pnlKpiBranch, 2, 0);
            tblKpi.Controls.Add(pnlKpiStaff, 3, 0);
            tblKpi.Controls.Add(_pnlKpiEquipmentIncident, 4, 0);

            // Cấu hình các thẻ Card biểu đồ có sẵn
            SetupCard(pnlCardRevenue, lblRevenueTitle, $"DOANH THU CÁC THÁNG ({DateTime.Now.Year})", chartRevenue);

            // =================================================================
            // KHỞI TẠO CÁC MỤC THỐNG KÊ MỚI THEO YÊU CẦU NGƯỜI DÙNG:
            // 1. TỶ TRỌNG GÓI TẬP (Doughnut Chart)
            // 2. LỊCH ĐẶT PT GẦN NHẤT (Data Grid)
            // 3. ĐƠN ĐĂNG KÝ GÓI TẬP / GIAO DỊCH GẦN NHẤT (Data Grid)
            // =================================================================

            // 1. Tỷ trọng gói tập
            _chartPackageShare = new Chart
            {
                BackColor = CardColor,
                Dock = DockStyle.Fill
            };
            _pnlCardPackage = CreateDashboardCard("TỶ TRỌNG GÓI TẬP (PHÂN BỔ HỘI VIÊN)", _chartPackageShare);

            // 2. Lịch đặt PT gần nhất
            _gridRecentPT = BuildRecentPTGrid();
            _pnlCardRecentPT = CreateDashboardCard("📅 LỊCH ĐẶT PT GẦN NHẤT", _gridRecentPT, "Xem tất cả →", (s, e) =>
            {
                SetActiveNav(btnNavPTSchedule);
                ShowPage(btnNavPTSchedule);
            });

            // 3. Đơn đăng ký gói tập / Giao dịch gần nhất
            _gridRecentOrders = BuildRecentOrdersGrid();
            _pnlCardRecentOrders = CreateDashboardCard("💳 THANH TOÁN GÓI TẬP MỚI NHẤT", _gridRecentOrders, "Chi tiết báo cáo →", (s, e) =>
            {
                SetActiveNav(btnNavMember);
                ShowPage(btnNavMember);
            });

            // Bố cục Tổng quan: KPI, doanh thu/gói tập, lịch PT và giao dịch gần nhất.
            _tblRow4 = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 2,
                RowCount = 1,
                BackColor = Color.Transparent,
                Margin = new Padding(0)
            };
            _tblRow4.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 52F));
            _tblRow4.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 48F));

            // Hàng biểu đồ chính: doanh thu theo tháng và tỷ trọng gói tập.
            tblRow2.Controls.Clear();
            tblRow2.ColumnStyles.Clear();
            tblRow2.ColumnCount = 2;
            tblRow2.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 60F));
            tblRow2.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 40F));
            tblRow2.Controls.Add(pnlCardRevenue, 0, 0);
            tblRow2.Controls.Add(_pnlCardPackage, 1, 0);

            // Hàng danh sách: lịch PT và giao dịch gói tập gần nhất.
            _tblRow4.Controls.Add(_pnlCardRecentPT, 0, 0);
            _tblRow4.Controls.Add(_pnlCardRecentOrders, 1, 0);

            // Tái cấu trúc tblMain với AutoScroll và các hàng tỷ lệ đẹp
            pnlContent.AutoScroll = true;
            pnlContent.Padding = new Padding(12, 8, 12, 16);

            tblMain.Dock = DockStyle.Top;
            tblMain.AutoSize = true;
            tblMain.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            tblMain.Controls.Clear();
            tblMain.RowStyles.Clear();
            tblMain.RowCount = 4;

            tblMain.RowStyles.Add(new RowStyle(SizeType.Absolute, 46F));  // Row 0: Title bar
            tblMain.RowStyles.Add(new RowStyle(SizeType.Absolute, 105F)); // Row 1: KPI strip
            tblMain.RowStyles.Add(new RowStyle(SizeType.Absolute, 310F)); // Row 2: Doanh thu tháng & Tỷ trọng gói tập
            tblMain.RowStyles.Add(new RowStyle(SizeType.Absolute, 300F)); // Row 3: Lịch PT & giao dịch

            tblMain.Controls.Add(pnlTitleBar, 0, 0);
            tblMain.Controls.Add(tblKpi, 0, 1);
            tblMain.Controls.Add(tblRow2, 0, 2);
            tblMain.Controls.Add(_tblRow4, 0, 3);

            pnlTitleBar.Padding = new Padding(4, 4, 8, 4);

            // Tương tác nhanh từ Dashboard sang Trang Quản lý Hội viên
            pnlKpiMember.Cursor = Cursors.Hand;
            pnlKpiMember.Click += (s, e) =>
            {
                SetActiveNav(btnNavMember);
                ShowPage(btnNavMember);
            };

            pnlCardExpiring.Cursor = Cursors.Hand;
            pnlCardExpiring.Click += (s, e) =>
            {
                SetActiveNav(btnNavMember);
                ShowPage(btnNavMember);
                _ucMember?.SetQuickFilter(2);
            };
            lvExpiring.DoubleClick += (s, e) =>
            {
                SetActiveNav(btnNavMember);
                ShowPage(btnNavMember);
                _ucMember?.SetQuickFilter(2);
            };

            pnlCardNewMember.Cursor = Cursors.Hand;
            pnlCardNewMember.Click += (s, e) =>
            {
                SetActiveNav(btnNavMember);
                ShowPage(btnNavMember);
                _ucMember?.SetQuickFilter(1);
            };
        }

        private Panel CreateEquipmentIncidentKpi()
        {
            var pnl = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = CardColor,
                Margin = new Padding(4, 5, 4, 5),
                Padding = new Padding(14, 12, 14, 10),
                Cursor = Cursors.Hand
            };
            pnl.Paint += (s, e) =>
            {
                using var pen = new Pen(Color.FromArgb(252, 165, 165));
                e.Graphics.DrawRectangle(pen, 0, 0, pnl.Width - 1, pnl.Height - 1);
            };
            var title = new Label
            {
                Text = "BÁO CÁO SỰ CỐ",
                Dock = DockStyle.Top,
                Height = 22,
                ForeColor = MutedColor,
                Font = new Font("Segoe UI", 8F, FontStyle.Bold)
            };
            _lblKpiEquipmentIncidentValue = new Label
            {
                Text = "0",
                Dock = DockStyle.Top,
                Height = 42,
                ForeColor = Color.FromArgb(220, 38, 38),
                Font = new Font("Segoe UI", 19F, FontStyle.Bold),
                TextAlign = ContentAlignment.MiddleLeft
            };
            _lblKpiEquipmentIncidentSub = new Label
            {
                Text = "Đang tải...",
                Dock = DockStyle.Fill,
                ForeColor = Color.FromArgb(185, 28, 28),
                Font = new Font("Segoe UI", 8F),
                AutoEllipsis = true
            };
            pnl.Controls.Add(_lblKpiEquipmentIncidentSub);
            pnl.Controls.Add(_lblKpiEquipmentIncidentValue);
            pnl.Controls.Add(title);
            pnl.Click += (s, e) =>
            {
                SetActiveNav(_btnNavIncident);
                ShowPage(_btnNavIncident);
            };
            return pnl;
        }

        private Panel CreateDashboardCard(string titleText, Control innerControl, string? actionText = null, EventHandler? onAction = null)
        {
            var pnl = new Panel
            {
                BackColor = CardColor,
                Dock = DockStyle.Fill,
                Margin = new Padding(5),
                Padding = new Padding(12, 8, 12, 10)
            };
            pnl.Paint += Card_Paint;

            var pnlHeader = new Panel
            {
                Dock = DockStyle.Top,
                Height = 28,
                BackColor = Color.Transparent
            };

            var lblTitle = new Label
            {
                Text = titleText,
                Dock = DockStyle.Left,
                AutoSize = true,
                Font = new Font("Segoe UI", 8.5F, FontStyle.Bold),
                ForeColor = MutedColor,
                TextAlign = ContentAlignment.MiddleLeft
            };
            pnlHeader.Controls.Add(lblTitle);

            if (!string.IsNullOrEmpty(actionText))
            {
                var lblAction = new Label
                {
                    Text = actionText,
                    Dock = DockStyle.Right,
                    AutoSize = true,
                    Font = new Font("Segoe UI", 8F, FontStyle.Bold),
                    ForeColor = Orange,
                    Cursor = Cursors.Hand,
                    TextAlign = ContentAlignment.MiddleRight
                };
                if (onAction != null) lblAction.Click += onAction;
                pnlHeader.Controls.Add(lblAction);
            }

            innerControl.Dock = DockStyle.Fill;

            pnl.Controls.Add(innerControl);
            pnl.Controls.Add(pnlHeader);
            return pnl;
        }

        private DataGridView BuildRecentPTGrid()
        {
            var grid = new DataGridView
            {
                Dock = DockStyle.Fill,
                BackgroundColor = CardColor,
                BorderStyle = BorderStyle.None,
                CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal,
                GridColor = BorderColor,
                EnableHeadersVisualStyles = false,
                AllowUserToAddRows = false,
                AllowUserToDeleteRows = false,
                AllowUserToResizeRows = false,
                ReadOnly = true,
                SelectionMode = DataGridViewSelectionMode.FullRowSelect,
                MultiSelect = false,
                RowHeadersVisible = false,
                AutoGenerateColumns = false,
                RowTemplate = { Height = 34 }
            };

            grid.ColumnHeadersDefaultCellStyle = new DataGridViewCellStyle
            {
                BackColor = Color.FromArgb(248, 250, 252),
                ForeColor = MutedColor,
                SelectionBackColor = Color.FromArgb(248, 250, 252),
                SelectionForeColor = MutedColor,
                Font = new Font("Segoe UI", 8F, FontStyle.Bold),
                Alignment = DataGridViewContentAlignment.MiddleLeft,
                Padding = new Padding(6, 0, 0, 0)
            };
            grid.ColumnHeadersHeight = 28;
            grid.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing;

            grid.DefaultCellStyle = new DataGridViewCellStyle
            {
                BackColor = CardColor,
                ForeColor = Color.FromArgb(51, 65, 85),
                Font = new Font("Segoe UI", 8.5F),
                SelectionBackColor = Color.FromArgb(239, 246, 255),
                SelectionForeColor = Color.FromArgb(15, 23, 42),
                Padding = new Padding(6, 0, 0, 0)
            };

            grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Member", HeaderText = "HỘI VIÊN", AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill });
            grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "PT", HeaderText = "HLV / PT", Width = 135 });
            grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "DateTime", HeaderText = "NGÀY & GIỜ", Width = 150 });
            grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Status", HeaderText = "TRẠNG THÁI", Width = 105 });

            grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Branch", HeaderText = "CHI NHÁNH", Width = 110 });
            return grid;
        }

        private DataGridView BuildRecentOrdersGrid()
        {
            var grid = new DataGridView
            {
                Dock = DockStyle.Fill,
                BackgroundColor = CardColor,
                BorderStyle = BorderStyle.None,
                CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal,
                GridColor = BorderColor,
                EnableHeadersVisualStyles = false,
                AllowUserToAddRows = false,
                AllowUserToDeleteRows = false,
                AllowUserToResizeRows = false,
                ReadOnly = true,
                SelectionMode = DataGridViewSelectionMode.FullRowSelect,
                MultiSelect = false,
                RowHeadersVisible = false,
                AutoGenerateColumns = false,
                RowTemplate = { Height = 32 }
            };

            grid.ColumnHeadersDefaultCellStyle = new DataGridViewCellStyle
            {
                BackColor = Color.FromArgb(248, 250, 252),
                ForeColor = MutedColor,
                SelectionBackColor = Color.FromArgb(248, 250, 252),
                SelectionForeColor = MutedColor,
                Font = new Font("Segoe UI", 8F, FontStyle.Bold),
                Alignment = DataGridViewContentAlignment.MiddleLeft,
                Padding = new Padding(8, 0, 0, 0)
            };
            grid.ColumnHeadersHeight = 28;
            grid.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing;

            grid.DefaultCellStyle = new DataGridViewCellStyle
            {
                BackColor = CardColor,
                ForeColor = Color.FromArgb(51, 65, 85),
                Font = new Font("Segoe UI", 8.5F),
                SelectionBackColor = Color.FromArgb(239, 246, 255),
                SelectionForeColor = Color.FromArgb(15, 23, 42),
                Padding = new Padding(8, 0, 0, 0)
            };

            grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Customer", HeaderText = "KHÁCH HÀNG", AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill });
            grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Branch", HeaderText = "CHI NHÁNH", Width = 105 });
            grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Package", HeaderText = "GÓI TẬP", Width = 145 });
            grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Date", HeaderText = "NGÀY MUA", Width = 112 });
            grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Amount", HeaderText = "SỐ TIỀN", Width = 115 });
            grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Status", HeaderText = "TRẠNG THÁI", Width = 95 });
            return grid;
        }

        private void SetActiveNav(Button btn)
        {
            if (btn == null) return;

            var prev = _activeNav;
            if (prev != null)
            {
                prev.BackColor = HeaderColor;
                prev.ForeColor = Color.FromArgb(71, 85, 105);
            }
            _activeNav = btn;
            _activeNav.BackColor = Color.FromArgb(255, 247, 237);
            _activeNav.ForeColor = Color.FromArgb(234, 88, 12);
            prev?.Invalidate();
            _activeNav.Invalidate();

            string title = "TỔNG QUAN HỆ THỐNG";
            if (!string.IsNullOrWhiteSpace(btn.Text))
            {
                int spaceIndex = btn.Text.IndexOf(' ');
                if (spaceIndex >= 0 && spaceIndex < btn.Text.Length - 1)
                {
                    title = btn.Text.Substring(spaceIndex).Trim().ToUpper();
                }
                else
                {
                    title = btn.Text.Trim().ToUpper();
                }
            }
            lblPageTitle.Text = title;

            if (btnExportReport != null)
            {
                // Nút xuất báo cáo chỉ hiển thị trong trang Báo cáo doanh thu (trang có nút xuất riêng).
                btnExportReport.Visible = false;
            }
        }

        private void btnExportReport_Click(object sender, EventArgs e)
        {
            try
            {
                using (SaveFileDialog sfd = new SaveFileDialog())
                {
                    sfd.Title = "Xuất báo cáo tổng quan Titan Gym từ Database";
                    sfd.Filter = "Excel có định dạng (*.xls)|*.xls|Trang web HTML (*.html)|*.html";
                    sfd.DefaultExt = "xls";
                    sfd.FileName = $"BaoCao_DoanhThu_TitanGym_{DateTime.Now:yyyyMMdd_HHmm}.xls";

                    if (sfd.ShowDialog() == DialogResult.OK)
                    {
                        int currentYear = DateTime.Now.Year;
                        string excelContent = RevenueService.Instance.GenerateRevenueOnlyExcelHtml(currentYear);
                        File.WriteAllText(sfd.FileName, excelContent, new UTF8Encoding(true));

                        DialogResult dr = MessageBox.Show(
                            $"Xuất báo cáo tổng quan thành công từ Database!\n\nĐường dẫn: {sfd.FileName}\n\nBạn có muốn mở tệp ngay bây giờ không?",
                            "Xuất báo cáo thành công",
                            MessageBoxButtons.YesNo,
                            MessageBoxIcon.Information);

                        if (dr == DialogResult.Yes)
                        {
                            Process.Start(new ProcessStartInfo
                            {
                                FileName = sfd.FileName,
                                UseShellExecute = true
                            });
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Lỗi khi xuất báo cáo: {ex.Message}", "Lỗi", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void Card_Paint(object? sender, PaintEventArgs e)
        {
            if (sender is Control c)
            {
                using Pen pen = new Pen(BorderColor);
                e.Graphics.DrawRectangle(pen, 0, 0, c.Width - 1, c.Height - 1);
            }
        }

        private ChartArea CreateArea(double max, double interval)
        {
            ChartArea area = new ChartArea("main");
            area.BackColor = Color.Transparent;

            area.AxisX.LineColor = BorderColor;
            area.AxisX.MajorGrid.Enabled = false;
            area.AxisX.MajorTickMark.Enabled = false;
            area.AxisX.LabelStyle.ForeColor = MutedColor;
            area.AxisX.LabelStyle.Font = new Font("Segoe UI", 8F);
            area.AxisX.Interval = 1;
            area.AxisX.IsMarginVisible = true;

            area.AxisY.LineColor = BorderColor;
            area.AxisY.MajorGrid.LineColor = Color.FromArgb(226, 232, 240);
            area.AxisY.MajorGrid.LineDashStyle = ChartDashStyle.Dash;
            area.AxisY.MajorTickMark.Enabled = false;
            area.AxisY.LabelStyle.ForeColor = MutedColor;
            area.AxisY.LabelStyle.Font = new Font("Segoe UI", 7.5F);
            area.AxisY.Minimum = 0;
            area.AxisY.Maximum = max;
            area.AxisY.Interval = interval;
            return area;
        }

        private void PrepareChart(Chart chart, SeriesChartType type, Color color,
                                  string[] labels, double[] values, double max, double interval)
        {
            chart.BackColor = CardColor;
            chart.ChartAreas.Clear();
            chart.Series.Clear();
            chart.Legends.Clear();

            ChartArea area = CreateArea(max, interval);
            area.CursorX.AutoScroll = false;
            chart.ChartAreas.Add(area);

            chart.Enabled = true;

            Series s = new Series("data");
            s.ChartType = type;
            s.Color = color;
            s.IsXValueIndexed = true;

            for (int i = 0; i < labels.Length; i++)
            {
                int index = s.Points.AddY(values[i]);
                s.Points[index].AxisLabel = labels[i];
            }
            chart.Series.Add(s);
        }

        /// <summary>
        /// Vẽ biểu đồ doanh thu theo tháng từ Database (bảng Memberships, cột PriceAtPurchase)
        /// </summary>
        private void DrawRevenueChart()
        {
            try
            {
                int currentYear = DateTime.Now.Year;
                var monthly = RevenueService.Instance.GetMonthlyRevenue(currentYear);

                var labels = monthly.Select(m => m.Label).ToArray();
                var values = monthly.Select(m => m.RevenueInMillions).ToArray();

                double maxVal = values.Length > 0 ? values.Max() : 0;
                double maxAxis = Math.Max(10, Math.Ceiling(maxVal * 1.25 / 10) * 10);
                double interval = Math.Max(1, Math.Round(maxAxis / 4));

                PrepareChart(chartRevenue, SeriesChartType.SplineArea, Color.FromArgb(70, Orange), labels, values, maxAxis, interval);
                if (chartRevenue.Series.Count > 0)
                {
                    chartRevenue.Series[0].BorderColor = Orange;
                    chartRevenue.Series[0].BorderWidth = 3;
                    chartRevenue.Series[0].MarkerStyle = MarkerStyle.Circle;
                    chartRevenue.Series[0].MarkerSize = 7;
                    chartRevenue.Series[0].MarkerColor = Orange;
                    chartRevenue.Series[0].MarkerBorderColor = Color.White;
                    chartRevenue.Series[0].MarkerBorderWidth = 2;
                }
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"[DrawRevenueChart] Error: {ex.Message}");
            }
        }

        /// <summary>
        /// Vẽ biểu đồ tỷ trọng gói tập (Doughnut Chart) từ Database (bảng Packages & Memberships)
        /// </summary>
        private void DrawPackageDistributionChart()
        {
            try
            {
                var list = RevenueService.Instance.GetPackageDistribution();

                _chartPackageShare.ChartAreas.Clear();
                _chartPackageShare.Series.Clear();
                _chartPackageShare.Legends.Clear();

                ChartArea area = new ChartArea("main")
                {
                    BackColor = Color.Transparent
                };
                _chartPackageShare.ChartAreas.Add(area);

                Legend legend = new Legend("main_legend")
                {
                    BackColor = Color.Transparent,
                    ForeColor = MutedColor,
                    Font = new Font("Segoe UI", 7.5F),
                    Docking = Docking.Bottom,
                    Alignment = StringAlignment.Center
                };
                _chartPackageShare.Legends.Add(legend);

                Series s = new Series("Packages")
                {
                    ChartType = SeriesChartType.Doughnut,
                    IsValueShownAsLabel = false,
                    Font = new Font("Segoe UI", 8F, FontStyle.Bold)
                };
                s["DoughnutRadius"] = "55";
                s["PieLabelStyle"] = "Disabled";

                Color[] sliceColors = {
                    Color.FromArgb(59, 130, 246),  // Xanh dương
                    Color.FromArgb(34, 197, 94),   // Xanh lá
                    Color.FromArgb(249, 115, 22),  // Cam
                    Color.FromArgb(168, 85, 247),  // Tím
                    Color.FromArgb(236, 72, 153)   // Hồng
                };

                int idx = 0;
                foreach (var item in list)
                {
                    int ptIdx = s.Points.AddY(item.MemberCount);
                    s.Points[ptIdx].Color = sliceColors[idx % sliceColors.Length];
                    s.Points[ptIdx].LegendText = $"{item.PackageName} ({item.Percentage}%)";
                    s.Points[ptIdx].ToolTip = $"{item.PackageName}\nSố lượng: {item.MemberCount} hội viên\nTỷ trọng: {item.Percentage}%";
                    idx++;
                }

                _chartPackageShare.Series.Add(s);
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"[DrawPackageDistributionChart] Error: {ex.Message}");
            }
        }

        /// <summary>
        /// Vẽ biểu đồ doanh thu theo từng chi nhánh từ Database (bảng Branches & Memberships, cột BranchID & PriceAtPurchase)
        /// </summary>
        private void DrawBranchChart()
        {
            try
            {
                var branches = RevenueService.Instance.GetRevenueByBranch();
                if (branches.Count == 0)
                {
                    PrepareChart(chartBranch, SeriesChartType.Column, Orange, new[] { "Chưa có dữ liệu" }, new double[] { 0 }, 10, 5);
                    return;
                }

                var labels = branches.Select(b => b.ShortName).ToArray();
                var values = branches.Select(b => b.RevenueInMillions).ToArray();

                double maxVal = values.Length > 0 ? values.Max() : 0;
                double maxAxis = Math.Max(10, Math.Ceiling(maxVal * 1.3 / 10) * 10);
                double interval = Math.Max(1, Math.Round(maxAxis / 4));

                PrepareChart(chartBranch, SeriesChartType.Column, Orange, labels, values, maxAxis, interval);
                if (chartBranch.Series.Count > 0)
                {
                    chartBranch.Series[0]["PointWidth"] = "0.45";
                }
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"[DrawBranchChart] Error: {ex.Message}");
            }
        }

        /// <summary>
        /// Vẽ biểu đồ hội viên mới đăng ký theo tháng từ Database
        /// </summary>
        private void DrawNewMemberChart()
        {
            try
            {
                lblNewMemberTitle.Text = "HỘI VIÊN MỚI THEO THÁNG & CHI NHÁNH";
                int currentYear = DateTime.Now.Year;
                var data = RevenueService.Instance.GetNewMembersByBranchAndMonth(currentYear);
                chartNewMember.BackColor = CardColor;
                chartNewMember.Series.Clear();
                chartNewMember.ChartAreas.Clear();
                chartNewMember.Legends.Clear();

                var area = CreateArea(Math.Max(5, Math.Ceiling((data.Count > 0 ? data.Max(x => x.Count) : 0) * 1.25 / 5) * 5), 1);
                area.AxisX.CustomLabels.Clear();
                area.AxisX.Interval = 1;
                chartNewMember.ChartAreas.Add(area);

                var legend = new Legend("branches")
                {
                    Docking = Docking.Bottom,
                    Alignment = StringAlignment.Center,
                    BackColor = Color.Transparent,
                    ForeColor = MutedColor,
                    Font = new Font("Segoe UI", 7.5F)
                };
                chartNewMember.Legends.Add(legend);
                chartNewMember.Palette = ChartColorPalette.BrightPastel;

                foreach (var branch in data.GroupBy(x => x.BranchName).OrderBy(g => g.Key))
                {
                    var series = new Series(branch.Key)
                    {
                        ChartType = SeriesChartType.Column,
                        BorderWidth = 1,
                        ChartArea = area.Name,
                        Legend = legend.Name,
                        IsXValueIndexed = true
                    };
                    for (int month = 1; month <= 12; month++)
                    {
                        int count = branch.FirstOrDefault(x => x.Month == month)?.Count ?? 0;
                        int point = series.Points.AddY(count);
                        series.Points[point].AxisLabel = $"T{month}";
                        series.Points[point].ToolTip = $"{branch.Key}\nTháng {month}: {count} hội viên mới";
                    }
                    series["PointWidth"] = "0.7";
                    chartNewMember.Series.Add(series);
                }
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"[DrawNewMemberChart] Error: {ex.Message}");
            }
        }

        /// <summary>
        /// Nạp danh sách lịch đặt tập với PT gần nhất từ Database (bảng Schedules)
        /// </summary>
        private void LoadRecentPTSchedules()
        {
            try
            {
                _gridRecentPT.Rows.Clear();
                var list = RevenueService.Instance.GetRecentPTSchedules(5);

                foreach (var item in list)
                {
                    string timeStr = $"{item.TrainingDate:dd/MM/yyyy}  {item.StartTime:hh\\:mm}-{item.EndTime:hh\\:mm}";
                    int rowIdx = _gridRecentPT.Rows.Add(item.MemberName, item.PTName, timeStr, item.StatusDisplay, item.BranchName);

                    var row = _gridRecentPT.Rows[rowIdx];
                    row.Cells["Member"].Style.Font = new Font("Segoe UI", 8.5F, FontStyle.Bold);
                    row.Cells["Member"].Style.ForeColor = Color.FromArgb(15, 23, 42);
                    row.Cells["PT"].Style.ForeColor = Color.FromArgb(234, 88, 12);

                    if (item.Status == "Scheduled" || item.StatusDisplay == "Đã duyệt")
                    {
                        row.Cells["Status"].Style.ForeColor = Color.FromArgb(22, 163, 74);
                    }
                    else if (item.Status == "Pending" || item.StatusDisplay == "Chờ duyệt")
                    {
                        row.Cells["Status"].Style.ForeColor = Color.FromArgb(234, 88, 12);
                    }
                    else
                    {
                        row.Cells["Status"].Style.ForeColor = Color.FromArgb(37, 99, 235);
                    }
                }
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"[LoadRecentPTSchedules] Error: {ex.Message}");
            }
        }

        /// <summary>
        /// Nạp danh sách đơn đăng ký gói tập / giao dịch gần nhất từ Database (bảng Memberships)
        /// </summary>
        private void LoadRecentTransactions()
        {
            try
            {
                _gridRecentOrders.Rows.Clear();
                var list = RevenueService.Instance.GetRecentTransactions(5);

                foreach (var item in list)
                {
                    int rowIdx = _gridRecentOrders.Rows.Add(
                        item.CustomerName,
                        item.BranchName,
                        item.PackageName,
                        item.PurchaseDate.ToString("dd/MM/yyyy HH:mm"),
                        $"+{item.Amount:N0} ₫",
                        item.Status
                    );

                    var row = _gridRecentOrders.Rows[rowIdx];
                    row.Cells["Customer"].Style.Font = new Font("Segoe UI", 8.5F, FontStyle.Bold);
                    row.Cells["Customer"].Style.ForeColor = Color.FromArgb(15, 23, 42);
                    row.Cells["Amount"].Style.ForeColor = Color.FromArgb(22, 163, 74);
                    row.Cells["Amount"].Style.Font = new Font("Segoe UI", 8.5F, FontStyle.Bold);

                    if (item.Status == "Hoàn thành")
                    {
                        row.Cells["Status"].Style.ForeColor = Color.FromArgb(22, 163, 74);
                    }
                    else
                    {
                        row.Cells["Status"].Style.ForeColor = Color.FromArgb(234, 88, 12);
                    }
                }
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"[LoadRecentTransactions] Error: {ex.Message}");
            }
        }

        private void InitChartToolTip()
        {
            if (_chartToolTip != null) return;

            _chartToolTip = new ToolTip
            {
                InitialDelay = 0,
                ReshowDelay = 0,
                AutoPopDelay = 10000,
                OwnerDraw = true
            };

            _chartToolTip.Popup += (s, e) =>
            {
                using (Font font = new Font("Segoe UI", 9F, FontStyle.Bold))
                {
                    Size sz = TextRenderer.MeasureText(_activeToolTipText, font);
                    e.ToolTipSize = new Size(sz.Width + 24, sz.Height + 14);
                }
            };

            _chartToolTip.Draw += (s, e) =>
            {
                e.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                using (SolidBrush bgBrush = new SolidBrush(Color.White))
                {
                    e.Graphics.FillRectangle(bgBrush, e.Bounds);
                }

                using (Pen pen = new Pen(Orange, 1.5f))
                {
                    e.Graphics.DrawRectangle(pen, 0, 0, e.Bounds.Width - 1, e.Bounds.Height - 1);
                }

                using (Font font = new Font("Segoe UI", 9F, FontStyle.Bold))
                {
                    TextRenderer.DrawText(e.Graphics, _activeToolTipText, font, new Point(12, 7), Color.FromArgb(15, 23, 42));
                }
            };
        }

        private void AttachChartHover(Chart chart, Func<DataPoint, string> formatToolTip, bool highlightPoint = true)
        {
            DataPoint? lastPoint = null;
            Color origColor = Color.Empty;
            Color origBorderColor = Color.Empty;
            int origBorderWidth = 1;
            int origMarkerSize = 6;
            Color origMarkerColor = Color.Empty;

            chart.MouseMove += (s, e) =>
            {
                HitTestResult result = chart.HitTest(e.X, e.Y);

                if ((result.ChartElementType == ChartElementType.DataPoint || result.ChartElementType == ChartElementType.DataPointLabel)
                    && result.PointIndex >= 0 && result.Series != null && result.PointIndex < result.Series.Points.Count)
                {
                    DataPoint pt = result.Series.Points[result.PointIndex];

                    if (pt != lastPoint)
                    {
                        if (highlightPoint)
                            ResetPoint(lastPoint, origColor, origBorderColor, origBorderWidth, origMarkerSize, origMarkerColor);

                        lastPoint = pt;
                        origColor = pt.Color != Color.Empty ? pt.Color : (result.Series.Color != Color.Empty ? result.Series.Color : Orange);
                        origBorderColor = pt.BorderColor;
                        origBorderWidth = pt.BorderWidth;
                        origMarkerSize = pt.MarkerSize > 0 ? pt.MarkerSize : (result.Series.MarkerSize > 0 ? result.Series.MarkerSize : 6);
                        origMarkerColor = pt.MarkerColor != Color.Empty ? pt.MarkerColor : result.Series.MarkerColor;

                        if (highlightPoint && (result.Series.ChartType == SeriesChartType.Column || result.Series.ChartType == SeriesChartType.Bar))
                        {
                            pt.Color = ControlPaint.Light(origColor, 0.35f);
                            pt.BorderColor = Color.FromArgb(15, 23, 42);
                            pt.BorderWidth = 2;
                        }
                        else if (highlightPoint)
                        {
                            pt.MarkerStyle = MarkerStyle.Circle;
                            pt.MarkerSize = origMarkerSize + 4;
                            pt.MarkerColor = Color.White;
                            pt.MarkerBorderColor = Orange;
                            pt.MarkerBorderWidth = 2;
                        }

                        chart.Cursor = Cursors.Hand;
                        _activeToolTipText = formatToolTip(pt);

                        // Đo kích thước thực tế của Tooltip để tránh đè lên con trỏ chuột
                        Size tipSize;
                        using (Font font = new Font("Segoe UI", 9F, FontStyle.Bold))
                        {
                            Size sz = TextRenderer.MeasureText(_activeToolTipText, font);
                            tipSize = new Size(sz.Width + 24, sz.Height + 14);
                        }

                        // Tính toạ độ X an toàn: nếu ở sát lề phải thì lùi sang bên trái chuột
                        int posX;
                        if (e.X + 16 + tipSize.Width <= chart.Width - 6)
                        {
                            posX = e.X + 16;
                        }
                        else
                        {
                            posX = e.X - tipSize.Width - 18;
                            if (posX < 6) posX = 6;
                        }

                        // Tính toạ độ Y an toàn
                        int posY = e.Y - tipSize.Height - 12;
                        if (posY < 6)
                        {
                            posY = e.Y + 24;
                        }

                        // Nếu X vẫn giao cắt với vị trí chuột, đảm bảo Y không đè lên chuột
                        if (posX <= e.X && e.X <= posX + tipSize.Width)
                        {
                            if (e.Y - tipSize.Height - 16 >= 6)
                                posY = e.Y - tipSize.Height - 16;
                            else
                                posY = e.Y + 24;
                        }

                        _chartToolTip?.Show(_activeToolTipText, chart, posX, posY);
                    }
                }
                else
                {
                    if (lastPoint != null)
                    {
                        if (highlightPoint)
                            ResetPoint(lastPoint, origColor, origBorderColor, origBorderWidth, origMarkerSize, origMarkerColor);
                        lastPoint = null;
                        chart.Cursor = Cursors.Default;
                        _chartToolTip?.Hide(chart);
                    }
                }
            };

            chart.MouseLeave += (s, e) =>
            {
                Point mousePos = chart.PointToClient(System.Windows.Forms.Cursor.Position);
                if (!chart.ClientRectangle.Contains(mousePos))
                {
                    if (lastPoint != null)
                    {
                        if (highlightPoint)
                            ResetPoint(lastPoint, origColor, origBorderColor, origBorderWidth, origMarkerSize, origMarkerColor);
                        lastPoint = null;
                        chart.Cursor = Cursors.Default;
                        _chartToolTip?.Hide(chart);
                    }
                }
            };
        }

        private void ResetPoint(DataPoint? pt, Color col, Color borderCol, int borderWidth, int markerSize, Color markerCol)
        {
            if (pt == null) return;
            pt.Color = col;
            pt.BorderColor = borderCol;
            pt.BorderWidth = borderWidth;
            pt.MarkerSize = markerSize;
            pt.MarkerColor = markerCol;
            pt.MarkerBorderColor = Color.Transparent;
            pt.MarkerBorderWidth = 1;
        }

        /// <summary>
        /// Nạp danh sách hội viên sắp hết hạn thẻ tập từ Database (trong vòng 30 ngày tới)
        /// </summary>
        private void LoadExpiringMemberships()
        {
            try
            {
                lvExpiring.Items.Clear();
                lvExpiring.HeaderStyle = ColumnHeaderStyle.Nonclickable;
                lvExpiring.ShowItemToolTips = true;
                lvExpiring.Columns.Clear();
                lvExpiring.Columns.Add("HỘI VIÊN", 185);
                lvExpiring.Columns.Add("CHI NHÁNH", 125);
                lvExpiring.Columns.Add("GÓI TẬP", 185);
                lvExpiring.Columns.Add("NGÀY HẾT HẠN", 110);
                lvExpiring.Columns.Add("CÒN LẠI", 85);
                var list = RevenueService.Instance.GetExpiringMemberships(15);

                if (list.Count == 0)
                {
                    ListViewItem empty = new ListViewItem("Không có hội viên sắp hết hạn (15 ngày tới)");
                    while (empty.SubItems.Count < lvExpiring.Columns.Count) empty.SubItems.Add("");
                    empty.ForeColor = MutedColor;
                    lvExpiring.Items.Add(empty);
                    return;
                }

                foreach (var item in list)
                {
                    Color remainColor;
                    if (item.DaysRemaining <= 3)
                    {
                        remainColor = Color.FromArgb(220, 38, 38); // Đỏ khẩn cấp
                    }
                    else if (item.DaysRemaining <= 7)
                    {
                        remainColor = Color.FromArgb(234, 88, 12); // Cam cảnh báo
                    }
                    else
                    {
                        remainColor = Color.FromArgb(217, 119, 6); // Vàng hổ phách dễ đọc
                    }

                    AddExpiring(item.MemberName, item.BranchName, item.PackageName, item.EndDate.ToString("dd/MM/yyyy"), $"{item.DaysRemaining} ngày", remainColor);
                }
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"[LoadExpiringMemberships] Error: {ex.Message}");
            }
        }

        private void AddExpiring(string name, string branch, string package, string endDate, string remain, Color remainColor)
        {
            ListViewItem item = new ListViewItem(name);
            item.SubItems.Add(branch);
            item.SubItems.Add(package);
            item.SubItems.Add(endDate);
            item.SubItems.Add(remain);
            item.SubItems[1].ForeColor = MutedColor;
            item.SubItems[2].ForeColor = Color.FromArgb(51, 65, 85);
            item.SubItems[3].ForeColor = MutedColor;
            item.SubItems[4].ForeColor = remainColor;
            item.UseItemStyleForSubItems = false;
            item.ToolTipText = $"{name}\nChi nhánh: {branch}\nGói tập: {package}\nNgày hết hạn: {endDate}\nCòn lại: {remain}";
            lvExpiring.Items.Add(item);
        }

        private void tblRow2_Paint(object sender, PaintEventArgs e)
        {

        }

        private ucAdminStaff? _ucStaff;
        private ucAdminBranch? _ucBranch;
        private ucAdminRoom? _ucRoom;
        private ucAdminGroupClass? _ucGroupClass;
        private ucAdminClassAttendance? _ucClassAttendance;
        private ucAdminMember? _ucMember;
        private ucAdminEquipment? _ucEquipment;
        private ucAdminMaintenance? _ucMaintenance;
        private ucAdminPackage? _ucPackage;
        private ucAdminPTSchedule? _ucPTSchedule;
        private ucAdminAccount? _ucAccount;
    }
}
