using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using QuanLyGym.BLL.Services;
using QuanLyGym.BLL.Services.PT;
using QuanLyGym.UI.Utils;

namespace QuanLyGym.UI.Forms.Common
{
    /// <summary>
    /// Hộp thoại thông báo dùng chung cho PT (gộp yêu cầu đặt lịch chờ duyệt + bảng Notifications) và Admin.
    /// Thiết kế đồng bộ với giao diện thông báo của Member.
    /// </summary>
    public class frmNotificationsCenter : Form
    {
        private readonly int _accountId;
        private readonly string _role;
        private readonly int? _branchId;
        private readonly int _ptId;
        private readonly Action? _onChanged;
        private readonly Action? _onOpenPendingBookings;
        private readonly Func<NotificationViewItem, bool>? _onNavigate;

        private List<NotificationViewItem> _allNotifications = new();
        private bool _onlyUnread = false;
        private string _selectedType = "All";

        private Label _lblUnreadBadge = null!;
        private Button _btnFilterAll = null!;
        private Button _btnFilterUnread = null!;
        private ComboBox _cboTypeFilter = null!;
        private Button _btnMarkAllRead = null!;
        private Button _btnDeleteRead = null!;
        private Panel _pnlScrollContainer = null!;
        private FlowLayoutPanel _pnlList = null!;

        private bool IsPtDark => _role == "PT";
        private bool IsAdminDark => _role == "Admin";
        private bool IsDark => IsPtDark || IsAdminDark;

        private Color BgForm => IsPtDark ? Color.FromArgb(15, 23, 42) : (IsAdminDark ? Color.FromArgb(9, 9, 11) : UITheme.Background);
        private Color BgHeader => IsPtDark ? Color.FromArgb(24, 28, 40) : (IsAdminDark ? Color.FromArgb(24, 24, 27) : Color.White);
        private Color BgCardRead => IsPtDark ? Color.FromArgb(30, 36, 54) : (IsAdminDark ? Color.FromArgb(24, 24, 27) : Color.White);
        private Color BgCardUnread => IsPtDark ? Color.FromArgb(35, 48, 72) : (IsAdminDark ? Color.FromArgb(39, 30, 22) : Color.FromArgb(239, 246, 255));
        private Color BorderCardRead => IsPtDark ? Color.FromArgb(55, 68, 96) : (IsAdminDark ? Color.FromArgb(39, 39, 42) : UITheme.Border);
        private Color BorderCardUnread => IsPtDark ? Color.FromArgb(163, 230, 53) : (IsAdminDark ? Color.FromArgb(249, 115, 22) : Color.FromArgb(147, 197, 253));
        private Color TextMain => IsDark ? Color.White : UITheme.TextDark;
        private Color TextSub => IsPtDark ? Color.FromArgb(148, 163, 184) : (IsAdminDark ? Color.FromArgb(161, 161, 170) : UITheme.TextRegular);
        private Color AccentColor => IsPtDark ? Color.FromArgb(163, 230, 53) : (IsAdminDark ? Color.FromArgb(249, 115, 22) : UITheme.Primary);
        private Color AccentText => IsPtDark ? Color.FromArgb(15, 23, 42) : Color.White;
        private Color InactiveFilterBg => IsPtDark ? Color.FromArgb(36, 44, 62) : (IsAdminDark ? Color.FromArgb(39, 39, 42) : Color.FromArgb(241, 245, 249));

        public frmNotificationsCenter(
            int accountId,
            string role,
            int? branchId = null,
            int ptId = 0,
            Action? onChanged = null,
            Action? onOpenPendingBookings = null,
            Func<NotificationViewItem, bool>? onNavigate = null)
        {
            _accountId = accountId;
            _role = role;
            _branchId = branchId;
            _ptId = ptId;
            _onChanged = onChanged;
            _onOpenPendingBookings = onOpenPendingBookings;
            _onNavigate = onNavigate;

            InitializeUI();
            LoadItems();
        }

        private void InitializeUI()
        {
            Text = _role == "PT" ? "Thông Báo & Lịch Chờ Duyệt (PT)" : "Thông Báo Hệ Thống (Admin)";
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            BackColor = BgForm;
            Font = UITheme.FontRegular;

            float scale = Math.Max(1.0f, (float)DeviceDpi / 96f);
            ClientSize = new Size((int)Math.Round(640f * scale), (int)Math.Round(600f * scale));

            // 1. Header
            var pnlHeader = new Panel
            {
                Dock = DockStyle.Top,
                Height = (int)Math.Round(102f * scale),
                BackColor = BgHeader,
                Padding = new Padding((int)(20 * scale), (int)(14 * scale), (int)(20 * scale), (int)(10 * scale))
            };

            var pnlTopRow = new Panel
            {
                Dock = DockStyle.Top,
                Height = (int)Math.Round(34f * scale)
            };

            var pnlTitleWrap = new FlowLayoutPanel
            {
                Dock = DockStyle.Left,
                AutoSize = true,
                WrapContents = false,
                FlowDirection = FlowDirection.LeftToRight,
                BackColor = Color.Transparent
            };

            var lblTitle = new Label
            {
                Text = _role == "PT" ? "THÔNG BÁO CỦA PT" : "THÔNG BÁO QUẢN TRỊ",
                Font = new Font("Segoe UI", 12.5f, FontStyle.Bold),
                ForeColor = TextMain,
                AutoSize = true,
                Margin = new Padding(0, (int)(2 * scale), (int)(10 * scale), 0),
                UseMnemonic = false
            };

            _lblUnreadBadge = new Label
            {
                Text = "0 chưa đọc",
                Font = UITheme.FontSmallBold,
                ForeColor = Color.FromArgb(180, 83, 9),
                BackColor = UITheme.WarningLight,
                AutoSize = true,
                Padding = new Padding((int)(8 * scale), (int)(3 * scale), (int)(8 * scale), (int)(3 * scale)),
                Margin = new Padding(0, (int)(3 * scale), 0, 0),
                UseMnemonic = false
            };

            pnlTitleWrap.Controls.Add(lblTitle);
            pnlTitleWrap.Controls.Add(_lblUnreadBadge);

            _btnMarkAllRead = new Button
            {
                Text = "Đánh dấu tất cả đã đọc",
                Font = UITheme.FontSmallBold,
                Dock = DockStyle.Right,
                AutoSize = true,
                Height = (int)Math.Round(30f * scale),
                Padding = new Padding((int)(10 * scale), 0, (int)(10 * scale), 0),
                BackColor = AccentColor,
                ForeColor = AccentText,
                FlatStyle = FlatStyle.Flat,
                Cursor = Cursors.Hand,
                UseMnemonic = false
            };
            _btnMarkAllRead.FlatAppearance.BorderSize = 0;
            _btnMarkAllRead.Click += (s, e) =>
            {
                int changed = NotificationService.Instance.MarkAllAsRead(_accountId, _role, _branchId);
                if (changed > 0)
                {
                    LoadItems();
                    _onChanged?.Invoke();
                }
            };

            pnlTopRow.Controls.Add(pnlTitleWrap);
            pnlTopRow.Controls.Add(_btnMarkAllRead);

            // Filter Bar Row
            var pnlFilters = new FlowLayoutPanel
            {
                Dock = DockStyle.Bottom,
                Height = (int)Math.Round(36f * scale),
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = false,
                Padding = new Padding(0, (int)(6 * scale), 0, 0),
                BackColor = Color.Transparent
            };

            _btnFilterAll = CreateFilterButton("Tất cả", true, scale);
            _btnFilterUnread = CreateFilterButton("Chưa đọc", false, scale);

            _btnFilterAll.Click += (s, e) => SetFilter(false);
            _btnFilterUnread.Click += (s, e) => SetFilter(true);

            _cboTypeFilter = new ComboBox
            {
                DropDownStyle = ComboBoxStyle.DropDownList,
                Font = UITheme.FontSmall,
                Width = (int)Math.Round(130f * scale),
                BackColor = InactiveFilterBg,
                ForeColor = TextMain,
                FlatStyle = FlatStyle.Flat,
                Margin = new Padding((int)(4 * scale), (int)(2 * scale), 0, 0)
            };
            _cboTypeFilter.Items.AddRange(new object[]
            {
                "Tất cả loại",
                "Hệ thống",
                "Nhắc nhở",
                "Khuyến mãi",
                "Bảo trì"
            });
            _cboTypeFilter.SelectedIndex = 0;
            _cboTypeFilter.SelectedIndexChanged += (s, e) =>
            {
                _selectedType = _cboTypeFilter.SelectedIndex switch
                {
                    1 => "System",
                    2 => "Reminder",
                    3 => "Promotion",
                    4 => "Maintenance",
                    _ => "All"
                };
                RenderCards();
            };

            var lblHint = new Label
            {
                Text = "Bấm vào thông báo chưa đọc để đánh dấu đã xem",
                Font = UITheme.FontSmall,
                ForeColor = TextSub,
                AutoSize = true,
                Margin = new Padding((int)(10 * scale), (int)(6 * scale), 0, 0),
                UseMnemonic = false
            };

            pnlFilters.Controls.Add(_btnFilterAll);
            pnlFilters.Controls.Add(_btnFilterUnread);
            pnlFilters.Controls.Add(_cboTypeFilter);
            pnlFilters.Controls.Add(lblHint);

            var headerBorder = new Panel
            {
                Dock = DockStyle.Bottom,
                Height = 1,
                BackColor = BorderCardRead
            };

            pnlHeader.Controls.Add(pnlFilters);
            pnlHeader.Controls.Add(pnlTopRow);
            pnlHeader.Controls.Add(headerBorder);

            // 2. Footer
            var pnlFooter = new Panel
            {
                Dock = DockStyle.Bottom,
                Height = (int)Math.Round(52f * scale),
                BackColor = BgHeader,
                Padding = new Padding((int)(20 * scale), (int)(9 * scale), (int)(20 * scale), (int)(9 * scale))
            };

            var footerBorder = new Panel
            {
                Dock = DockStyle.Top,
                Height = 1,
                BackColor = BorderCardRead
            };

            var btnClose = new Button
            {
                Text = "Đóng",
                Font = UITheme.FontBold,
                Dock = DockStyle.Right,
                Width = (int)Math.Round(96f * scale),
                BackColor = AccentColor,
                ForeColor = AccentText,
                FlatStyle = FlatStyle.Flat,
                Cursor = Cursors.Hand,
                DialogResult = DialogResult.OK,
                UseMnemonic = false
            };
            btnClose.FlatAppearance.BorderSize = 0;

            _btnDeleteRead = new Button
            {
                Text = "Xóa đã đọc",
                Font = UITheme.FontSmallBold,
                Dock = DockStyle.Left,
                AutoSize = true,
                Padding = new Padding((int)(12 * scale), 0, (int)(12 * scale), 0),
                BackColor = InactiveFilterBg,
                ForeColor = TextSub,
                FlatStyle = FlatStyle.Flat,
                Cursor = Cursors.Hand,
                UseMnemonic = false
            };
            _btnDeleteRead.FlatAppearance.BorderSize = 0;
            _btnDeleteRead.Click += (s, e) =>
            {
                int deleted = NotificationService.Instance.DeleteReadNotifications(_accountId);
                if (deleted > 0)
                {
                    LoadItems();
                    _onChanged?.Invoke();
                }
                else
                {
                    MessageBox.Show("Không có thông báo đã đọc nào để xóa.", "Thông báo",
                        MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
            };

            pnlFooter.Controls.Add(_btnDeleteRead);
            pnlFooter.Controls.Add(btnClose);
            pnlFooter.Controls.Add(footerBorder);
            CancelButton = btnClose;

            // 3. Scrollable List Body
            _pnlScrollContainer = new Panel
            {
                Dock = DockStyle.Fill,
                AutoScroll = true,
                BackColor = BgForm,
                Padding = new Padding((int)(16 * scale), (int)(12 * scale), (int)(16 * scale), (int)(12 * scale))
            };

            _pnlList = new FlowLayoutPanel
            {
                Dock = DockStyle.Top,
                AutoSize = true,
                FlowDirection = FlowDirection.TopDown,
                WrapContents = false,
                BackColor = Color.Transparent,
                Padding = new Padding(0)
            };

            _pnlScrollContainer.Controls.Add(_pnlList);

            Controls.Add(_pnlScrollContainer);
            Controls.Add(pnlFooter);
            Controls.Add(pnlHeader);
        }

        private Button CreateFilterButton(string text, bool active, float scale)
        {
            var btn = new Button
            {
                Text = text,
                Font = UITheme.FontSmallBold,
                AutoSize = true,
                Height = (int)Math.Round(28f * scale),
                Padding = new Padding((int)(12 * scale), 0, (int)(12 * scale), 0),
                Margin = new Padding(0, 0, (int)(6 * scale), 0),
                FlatStyle = FlatStyle.Flat,
                Cursor = Cursors.Hand,
                BackColor = active ? AccentColor : InactiveFilterBg,
                ForeColor = active ? AccentText : TextSub,
                UseMnemonic = false
            };
            btn.FlatAppearance.BorderSize = 0;
            return btn;
        }

        private void SetFilter(bool onlyUnread)
        {
            _onlyUnread = onlyUnread;
            _btnFilterAll.BackColor = !onlyUnread ? AccentColor : InactiveFilterBg;
            _btnFilterAll.ForeColor = !onlyUnread ? AccentText : TextSub;
            _btnFilterUnread.BackColor = onlyUnread ? AccentColor : InactiveFilterBg;
            _btnFilterUnread.ForeColor = onlyUnread ? AccentText : TextSub;
            RenderCards();
        }

        private void LoadItems()
        {
            _allNotifications = NotificationService.Instance.GetNotifications(_accountId, _role, _branchId);
            int unreadCount = _allNotifications.Count(n => !n.IsRead);

            _lblUnreadBadge.Text = unreadCount > 0 ? $"{unreadCount} chưa đọc" : "Đã đọc hết";
            _lblUnreadBadge.BackColor = unreadCount > 0 ? UITheme.WarningLight : UITheme.SuccessLight;
            _lblUnreadBadge.ForeColor = unreadCount > 0 ? Color.FromArgb(180, 83, 9) : UITheme.Success;

            _btnMarkAllRead.Enabled = unreadCount > 0;
            _btnMarkAllRead.BackColor = unreadCount > 0 ? AccentColor : InactiveFilterBg;
            _btnMarkAllRead.ForeColor = unreadCount > 0 ? AccentText : TextSub;

            RenderCards();
        }

        private void RenderCards()
        {
            float scale = Math.Max(1.0f, (float)DeviceDpi / 96f);
            IEnumerable<NotificationViewItem> query = _allNotifications;
            if (_onlyUnread)
                query = query.Where(n => !n.IsRead);
            if (_selectedType != "All")
                query = query.Where(n => string.Equals(n.NotificationType, _selectedType, StringComparison.OrdinalIgnoreCase));
            var items = query.ToList();

            _pnlList.SuspendLayout();
            _pnlList.Controls.Clear();

            int cardWidth = ClientSize.Width - (int)Math.Round(32f * scale) - SystemInformation.VerticalScrollBarWidth - 4;

            // Nếu là PT: hiển thị mục Yêu cầu đặt lịch chờ duyệt ở đầu danh sách
            if (_role == "PT" && _ptId > 0)
            {
                var pending = new PTBookingApprovalService().GetPendingRequests(_ptId);
                if (pending.Count > 0)
                {
                    var pendingCard = new RoundedPanel
                    {
                        Width = cardWidth,
                        Height = (int)Math.Round(74f * scale),
                        CornerRadius = 10,
                        BackColor = Color.FromArgb(254, 249, 195),
                        BorderColor = Color.FromArgb(253, 224, 71),
                        Margin = new Padding(0, 0, 0, (int)(10 * scale)),
                        Cursor = Cursors.Hand
                    };

                    var lblH = new Label
                    {
                        Text = $"📅 Có {pending.Count} yêu cầu đặt lịch tập PT đang chờ duyệt",
                        Font = new Font("Segoe UI", 10f, FontStyle.Bold),
                        ForeColor = Color.FromArgb(146, 64, 14),
                        AutoSize = true,
                        Location = new Point((int)(14 * scale), (int)(12 * scale)),
                        UseMnemonic = false
                    };
                    var lblSub = new Label
                    {
                        Text = "Nhấn vào đây để mở danh sách duyệt lịch hẹn tập luyện.",
                        Font = UITheme.FontSmall,
                        ForeColor = Color.FromArgb(120, 53, 15),
                        AutoSize = true,
                        Location = new Point((int)(14 * scale), (int)(40 * scale)),
                        UseMnemonic = false
                    };

                    void openPending(object? s, EventArgs e)
                    {
                        Close();
                        _onOpenPendingBookings?.Invoke();
                    }
                    pendingCard.Click += openPending;
                    lblH.Click += openPending;
                    lblSub.Click += openPending;

                    pendingCard.Controls.Add(lblH);
                    pendingCard.Controls.Add(lblSub);
                    _pnlList.Controls.Add(pendingCard);
                }
            }

            if (items.Count == 0 && _pnlList.Controls.Count == 0)
            {
                var emptyCard = new RoundedPanel
                {
                    Width = cardWidth,
                    Height = (int)Math.Round(120f * scale),
                    CornerRadius = 10,
                    BackColor = BgCardRead,
                    BorderColor = BorderCardRead
                };
                var lblEmpty = new Label
                {
                    Text = _onlyUnread ? "Bạn đã đọc hết tất cả thông báo!" : "Hiện chưa có thông báo nào.",
                    Font = UITheme.FontRegular,
                    ForeColor = TextSub,
                    Dock = DockStyle.Fill,
                    TextAlign = ContentAlignment.MiddleCenter,
                    UseMnemonic = false
                };
                emptyCard.Controls.Add(lblEmpty);
                _pnlList.Controls.Add(emptyCard);
                _pnlList.ResumeLayout(true);
                return;
            }

            foreach (var item in items)
            {
                var card = new RoundedPanel
                {
                    Width = cardWidth,
                    AutoSize = true,
                    MinimumSize = new Size(cardWidth, (int)Math.Round(78f * scale)),
                    CornerRadius = 10,
                    BackColor = item.IsRead ? BgCardRead : BgCardUnread,
                    BorderColor = item.IsRead ? BorderCardRead : BorderCardUnread,
                    Margin = new Padding(0, 0, 0, (int)(8 * scale)),
                    Padding = new Padding((int)(14 * scale), (int)(12 * scale), (int)(14 * scale), (int)(12 * scale)),
                    Cursor = Cursors.Hand
                };

                var topRow = new Panel
                {
                    Dock = DockStyle.Top,
                    Height = (int)Math.Round(24f * scale),
                    BackColor = Color.Transparent
                };

                var lblT = new Label
                {
                    Text = (item.IsRead ? "" : "● ") + item.Title,
                    Font = new Font("Segoe UI", 9.5f, item.IsRead ? FontStyle.Regular : FontStyle.Bold),
                    ForeColor = TextMain,
                    Dock = DockStyle.Fill,
                    AutoEllipsis = true,
                    UseMnemonic = false
                };

                var lblDate = new Label
                {
                    Text = item.CreatedAt.ToString("dd/MM HH:mm"),
                    Font = UITheme.FontSmall,
                    ForeColor = TextSub,
                    Dock = DockStyle.Right,
                    AutoSize = true,
                    TextAlign = ContentAlignment.MiddleRight,
                    UseMnemonic = false
                };

                topRow.Controls.Add(lblT);
                topRow.Controls.Add(lblDate);

                var lblC = new Label
                {
                    Text = item.Content,
                    Font = UITheme.FontSmall,
                    ForeColor = TextSub,
                    Dock = DockStyle.Top,
                    MaximumSize = new Size(cardWidth - (int)(32 * scale), 0),
                    AutoSize = true,
                    Padding = new Padding(0, (int)(4 * scale), 0, 0),
                    UseMnemonic = false
                };

                void markRead(object? s, EventArgs e)
                {
                    if (!item.IsRead && NotificationService.Instance.MarkAsRead(item.NotificationID, _accountId, _role, _branchId))
                    {
                        LoadItems();
                        _onChanged?.Invoke();
                    }
                    if (_onNavigate != null && _onNavigate(item))
                    {
                        Close();
                    }
                }

                card.Click += markRead;
                topRow.Click += markRead;
                lblT.Click += markRead;
                lblC.Click += markRead;
                lblDate.Click += markRead;

                card.Controls.Add(lblC);
                card.Controls.Add(topRow);
                _pnlList.Controls.Add(card);
            }

            _pnlList.ResumeLayout(true);
        }
    }
}
