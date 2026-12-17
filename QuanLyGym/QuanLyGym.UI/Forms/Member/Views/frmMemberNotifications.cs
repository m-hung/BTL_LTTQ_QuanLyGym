using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;
using QuanLyGym.BLL.Services;
using QuanLyGym.UI.Services;
using QuanLyGym.UI.Utils;

namespace QuanLyGym.UI.Forms.Member.Views
{
    /// <summary>
    /// Hộp thoại danh sách thông báo kết nối trực tiếp bảng Notifications trong CSDL.
    /// </summary>
    public class frmMemberNotifications : Form
    {
        private readonly Action? _onChanged;
        private readonly Action<string>? _onNavigate;
        private List<NotificationViewItem> _allNotifications = new List<NotificationViewItem>();
        private bool _onlyUnread = false;
        private string _selectedType = "All";

        private Label lblUnreadBadge = null!;
        private Button btnFilterAll = null!;
        private Button btnFilterUnread = null!;
        private ComboBox cboTypeFilter = null!;
        private Button btnMarkAllRead = null!;
        private Button btnDeleteRead = null!;
        private Panel pnlScrollContainer = null!;
        private FlowLayoutPanel pnlList = null!;

        public frmMemberNotifications(Action? onChanged = null, Action<string>? onNavigate = null)
        {
            _onChanged = onChanged;
            _onNavigate = onNavigate;
            InitializeForm();
            LoadNotifications();
        }

        private void InitializeForm()
        {
            this.Text = "Thông báo của bạn - Titan Fitness Club";
            this.StartPosition = FormStartPosition.CenterParent;
            this.FormBorderStyle = FormBorderStyle.FixedDialog;
            this.MaximizeBox = false;
            this.MinimizeBox = false;
            this.BackColor = UITheme.Background;
            this.Font = UITheme.FontRegular;

            float scale = Math.Max(1.0f, (float)this.DeviceDpi / 96f);
            this.ClientSize = new Size((int)Math.Round(640f * scale), (int)Math.Round(600f * scale));

            // 1. Header
            Panel pnlHeader = new Panel
            {
                Dock = DockStyle.Top,
                Height = (int)Math.Round(102f * scale),
                BackColor = Color.White,
                Padding = new Padding((int)(20 * scale), (int)(14 * scale), (int)(20 * scale), (int)(10 * scale))
            };

            Panel pnlTopRow = new Panel
            {
                Dock = DockStyle.Top,
                Height = (int)Math.Round(34f * scale)
            };

            FlowLayoutPanel pnlTitleWrap = new FlowLayoutPanel
            {
                Dock = DockStyle.Left,
                AutoSize = true,
                WrapContents = false,
                FlowDirection = FlowDirection.LeftToRight,
                BackColor = Color.Transparent
            };

            Label lblTitle = new Label
            {
                Text = "THÔNG BÁO CỦA BẠN",
                Font = new Font("Segoe UI", 12.5f, FontStyle.Bold),
                ForeColor = UITheme.TextDark,
                AutoSize = true,
                Margin = new Padding(0, (int)(2 * scale), (int)(10 * scale), 0),
                UseMnemonic = false
            };

            lblUnreadBadge = new Label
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
            pnlTitleWrap.Controls.Add(lblUnreadBadge);

            btnMarkAllRead = new Button
            {
                Text = "Đánh dấu tất cả đã đọc",
                Font = UITheme.FontSmallBold,
                Dock = DockStyle.Right,
                AutoSize = true,
                Height = (int)Math.Round(30f * scale),
                Padding = new Padding((int)(10 * scale), 0, (int)(10 * scale), 0),
                BackColor = UITheme.PrimaryLight,
                ForeColor = UITheme.Primary,
                FlatStyle = FlatStyle.Flat,
                Cursor = Cursors.Hand,
                UseMnemonic = false
            };
            btnMarkAllRead.FlatAppearance.BorderSize = 0;
            btnMarkAllRead.Click += (s, e) =>
            {
                int changed = MemberService.Instance.MarkAllNotificationsAsRead();
                if (changed > 0)
                {
                    LoadNotifications();
                    _onChanged?.Invoke();
                }
            };

            pnlTopRow.Controls.Add(pnlTitleWrap);
            pnlTopRow.Controls.Add(btnMarkAllRead);

            // Filter Bar Row
            FlowLayoutPanel pnlFilters = new FlowLayoutPanel
            {
                Dock = DockStyle.Bottom,
                Height = (int)Math.Round(36f * scale),
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = false,
                Padding = new Padding(0, (int)(6 * scale), 0, 0),
                BackColor = Color.Transparent
            };

            btnFilterAll = CreateFilterButton("Tất cả", true, scale);
            btnFilterUnread = CreateFilterButton("Chưa đọc", false, scale);

            btnFilterAll.Click += (s, e) => SetFilter(false);
            btnFilterUnread.Click += (s, e) => SetFilter(true);

            cboTypeFilter = new ComboBox
            {
                DropDownStyle = ComboBoxStyle.DropDownList,
                Font = UITheme.FontSmall,
                Width = (int)Math.Round(130f * scale),
                BackColor = Color.FromArgb(241, 245, 249),
                ForeColor = UITheme.TextDark,
                FlatStyle = FlatStyle.Flat,
                Margin = new Padding((int)(4 * scale), (int)(2 * scale), 0, 0)
            };
            cboTypeFilter.Items.AddRange(new object[]
            {
                "Tất cả loại",
                "Hệ thống",
                "Nhắc nhở",
                "Khuyến mãi",
                "Bảo trì"
            });
            cboTypeFilter.SelectedIndex = 0;
            cboTypeFilter.SelectedIndexChanged += (s, e) =>
            {
                _selectedType = cboTypeFilter.SelectedIndex switch
                {
                    1 => "System",
                    2 => "Reminder",
                    3 => "Promotion",
                    4 => "Maintenance",
                    _ => "All"
                };
                RenderNotificationCards();
            };

            Label lblHint = new Label
            {
                Text = "Bấm vào thông báo chưa đọc để đánh dấu đã xem",
                Font = UITheme.FontSmall,
                ForeColor = UITheme.TextMuted,
                AutoSize = true,
                Margin = new Padding((int)(10 * scale), (int)(6 * scale), 0, 0),
                UseMnemonic = false
            };

            pnlFilters.Controls.Add(btnFilterAll);
            pnlFilters.Controls.Add(btnFilterUnread);
            pnlFilters.Controls.Add(cboTypeFilter);
            pnlFilters.Controls.Add(lblHint);

            Panel headerBorder = new Panel
            {
                Dock = DockStyle.Bottom,
                Height = 1,
                BackColor = UITheme.Border
            };

            pnlHeader.Controls.Add(pnlFilters);
            pnlHeader.Controls.Add(pnlTopRow);
            pnlHeader.Controls.Add(headerBorder);

            // 2. Footer
            Panel pnlFooter = new Panel
            {
                Dock = DockStyle.Bottom,
                Height = (int)Math.Round(52f * scale),
                BackColor = Color.White,
                Padding = new Padding((int)(20 * scale), (int)(9 * scale), (int)(20 * scale), (int)(9 * scale))
            };

            Panel footerBorder = new Panel
            {
                Dock = DockStyle.Top,
                Height = 1,
                BackColor = UITheme.Border
            };

            Button btnClose = new Button
            {
                Text = "Đóng",
                Font = UITheme.FontBold,
                Dock = DockStyle.Right,
                Width = (int)Math.Round(96f * scale),
                BackColor = UITheme.Primary,
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Cursor = Cursors.Hand,
                DialogResult = DialogResult.OK,
                UseMnemonic = false
            };
            btnClose.FlatAppearance.BorderSize = 0;

            btnDeleteRead = new Button
            {
                Text = "Xóa đã đọc",
                Font = UITheme.FontSmallBold,
                Dock = DockStyle.Left,
                AutoSize = true,
                Padding = new Padding((int)(12 * scale), 0, (int)(12 * scale), 0),
                BackColor = Color.FromArgb(241, 245, 249),
                ForeColor = UITheme.TextRegular,
                FlatStyle = FlatStyle.Flat,
                Cursor = Cursors.Hand,
                UseMnemonic = false
            };
            btnDeleteRead.FlatAppearance.BorderSize = 0;
            btnDeleteRead.Click += (s, e) =>
            {
                int deleted = MemberService.Instance.DeleteReadNotifications();
                if (deleted > 0)
                {
                    LoadNotifications();
                    _onChanged?.Invoke();
                }
                else
                {
                    MessageBox.Show("Không có thông báo đã đọc nào để xóa.", "Thông báo",
                        MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
            };

            pnlFooter.Controls.Add(btnDeleteRead);
            pnlFooter.Controls.Add(btnClose);
            pnlFooter.Controls.Add(footerBorder);
            this.CancelButton = btnClose;

            // 3. Scrollable List Body
            pnlScrollContainer = new Panel
            {
                Dock = DockStyle.Fill,
                AutoScroll = true,
                BackColor = UITheme.Background,
                Padding = new Padding((int)(16 * scale), (int)(12 * scale), (int)(16 * scale), (int)(12 * scale))
            };

            pnlList = new FlowLayoutPanel
            {
                Dock = DockStyle.Top,
                AutoSize = true,
                FlowDirection = FlowDirection.TopDown,
                WrapContents = false,
                BackColor = Color.Transparent,
                Padding = new Padding(0)
            };

            pnlScrollContainer.Controls.Add(pnlList);

            this.Controls.Add(pnlScrollContainer);
            this.Controls.Add(pnlFooter);
            this.Controls.Add(pnlHeader);
        }

        private Button CreateFilterButton(string text, bool active, float scale)
        {
            Button btn = new Button
            {
                Text = text,
                Font = UITheme.FontSmallBold,
                AutoSize = true,
                Height = (int)Math.Round(28f * scale),
                Padding = new Padding((int)(12 * scale), 0, (int)(12 * scale), 0),
                Margin = new Padding(0, 0, (int)(6 * scale), 0),
                FlatStyle = FlatStyle.Flat,
                Cursor = Cursors.Hand,
                BackColor = active ? UITheme.Primary : Color.FromArgb(241, 245, 249),
                ForeColor = active ? Color.White : UITheme.TextRegular,
                UseMnemonic = false
            };
            btn.FlatAppearance.BorderSize = 0;
            return btn;
        }

        private void SetFilter(bool onlyUnread)
        {
            _onlyUnread = onlyUnread;
            btnFilterAll.BackColor = !onlyUnread ? UITheme.Primary : Color.FromArgb(241, 245, 249);
            btnFilterAll.ForeColor = !onlyUnread ? Color.White : UITheme.TextRegular;
            btnFilterUnread.BackColor = onlyUnread ? UITheme.Primary : Color.FromArgb(241, 245, 249);
            btnFilterUnread.ForeColor = onlyUnread ? Color.White : UITheme.TextRegular;
            RenderNotificationCards();
        }

        private void LoadNotifications()
        {
            _allNotifications = MemberService.Instance.GetMyNotifications();
            int unreadCount = _allNotifications.Count(n => !n.IsRead);

            lblUnreadBadge.Text = unreadCount > 0 ? $"{unreadCount} chưa đọc" : "Đã đọc hết";
            lblUnreadBadge.BackColor = unreadCount > 0 ? UITheme.WarningLight : UITheme.SuccessLight;
            lblUnreadBadge.ForeColor = unreadCount > 0 ? Color.FromArgb(180, 83, 9) : UITheme.Success;

            btnMarkAllRead.Enabled = unreadCount > 0;
            btnMarkAllRead.BackColor = unreadCount > 0 ? UITheme.PrimaryLight : Color.FromArgb(241, 245, 249);
            btnMarkAllRead.ForeColor = unreadCount > 0 ? UITheme.Primary : UITheme.TextMuted;

            RenderNotificationCards();
        }

        private void RenderNotificationCards()
        {
            float scale = Math.Max(1.0f, (float)this.DeviceDpi / 96f);
            IEnumerable<NotificationViewItem> query = _allNotifications;
            if (_onlyUnread)
                query = query.Where(n => !n.IsRead);
            if (_selectedType != "All")
                query = query.Where(n => string.Equals(n.NotificationType, _selectedType, StringComparison.OrdinalIgnoreCase));
            var items = query.ToList();

            pnlList.SuspendLayout();
            pnlList.Controls.Clear();

            int cardWidth = (int)Math.Round(586f * scale);

            if (items.Count == 0)
            {
                RoundedPanel emptyCard = new RoundedPanel
                {
                    Width = cardWidth,
                    Height = (int)Math.Round(120f * scale),
                    CornerRadius = 10,
                    BackColor = Color.White,
                    BorderColor = UITheme.Border
                };
                Label lblEmpty = new Label
                {
                    Text = _onlyUnread ? "Bạn không có thông báo nào chưa đọc." : "Hiện chưa có thông báo nào dành cho bạn.",
                    Font = UITheme.FontRegular,
                    ForeColor = UITheme.TextMuted,
                    Dock = DockStyle.Fill,
                    TextAlign = ContentAlignment.MiddleCenter,
                    UseMnemonic = false
                };
                emptyCard.Controls.Add(lblEmpty);
                pnlList.Controls.Add(emptyCard);
            }
            else
            {
                foreach (var noti in items)
                {
                    pnlList.Controls.Add(CreateNotificationCard(noti, cardWidth, scale));
                }
            }

            pnlList.ResumeLayout(true);
        }

        private static string? ResolveTargetTab(NotificationViewItem noti)
        {
            string title = (noti.Title ?? string.Empty).ToLowerInvariant();
            if (title.Contains("gói") || title.Contains("thẻ tập") || title.Contains("hết hạn"))
                return "Membership";
            if (title.Contains("lịch tập") || title.Contains("hẹn"))
                return "Schedule";
            if (title.Contains("lớp"))
                return "GroupClass";
            if (title.Contains("báo hỏng") || title.Contains("sự cố") || title.Contains("góp ý") || title.Contains("bảo trì"))
                return "Incident";
            return null;
        }

        private RoundedPanel CreateNotificationCard(NotificationViewItem noti, int width, float scale)
        {
            bool unread = !noti.IsRead;
            (string typeLabel, Color typeFore, Color typeBg) = GetTypeStyle(noti.NotificationType);

            // Ước lượng chiều cao nội dung để không cắt chữ
            int approxLines = Math.Max(2, (int)Math.Ceiling(noti.Content.Length / 78.0));
            int contentH = (int)Math.Round((approxLines * 19f + 8f) * scale);
            int cardHeight = (int)Math.Round(74f * scale) + contentH;

            RoundedPanel card = new RoundedPanel
            {
                Width = width,
                Height = cardHeight,
                CornerRadius = 10,
                BackColor = unread ? Color.FromArgb(245, 247, 255) : Color.White,
                BorderColor = unread ? Color.FromArgb(199, 210, 254) : UITheme.Border,
                Margin = new Padding(0, 0, 0, (int)(10 * scale)),
                Padding = new Padding((int)(14 * scale), (int)(10 * scale), (int)(14 * scale), (int)(10 * scale)),
                Cursor = unread ? Cursors.Hand : Cursors.Default
            };

            // Top meta row: Type badge + Branch + Unread dot (left), Time (right)
            Panel pnlMeta = new Panel
            {
                Dock = DockStyle.Top,
                Height = (int)Math.Round(24f * scale)
            };

            FlowLayoutPanel pnlMetaLeft = new FlowLayoutPanel
            {
                Dock = DockStyle.Left,
                AutoSize = true,
                WrapContents = false,
                FlowDirection = FlowDirection.LeftToRight,
                BackColor = Color.Transparent
            };

            if (unread)
            {
                int dotSize = (int)Math.Round(8f * scale);
                Panel dot = new Panel
                {
                    Size = new Size(dotSize, dotSize),
                    BackColor = Color.Transparent,
                    Margin = new Padding(0, (int)(6 * scale), (int)(6 * scale), 0)
                };
                dot.Paint += (s, e) =>
                {
                    e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                    using var br = new SolidBrush(UITheme.Primary);
                    e.Graphics.FillEllipse(br, 0, 0, dot.Width - 1, dot.Height - 1);
                };
                pnlMetaLeft.Controls.Add(dot);
            }

            Label lblType = new Label
            {
                Text = typeLabel,
                Font = new Font("Segoe UI", 7.8f, FontStyle.Bold),
                ForeColor = typeFore,
                BackColor = typeBg,
                AutoSize = true,
                Padding = new Padding((int)(6 * scale), (int)(2 * scale), (int)(6 * scale), (int)(2 * scale)),
                Margin = new Padding(0, (int)(1 * scale), (int)(8 * scale), 0),
                UseMnemonic = false
            };
            pnlMetaLeft.Controls.Add(lblType);

            string scopeText = noti.AccountID.HasValue
                ? "Riêng tư"
                : (!string.IsNullOrWhiteSpace(noti.BranchName) ? noti.BranchName : "Toàn hệ thống");
            Label lblScope = new Label
            {
                Text = scopeText,
                Font = UITheme.FontSmall,
                ForeColor = UITheme.TextMuted,
                AutoSize = true,
                Margin = new Padding(0, (int)(2 * scale), 0, 0),
                UseMnemonic = false
            };
            pnlMetaLeft.Controls.Add(lblScope);

            Label lblTime = new Label
            {
                Text = noti.CreatedAt.ToString("dd/MM/yyyy HH:mm"),
                Font = UITheme.FontSmall,
                ForeColor = UITheme.TextMuted,
                Dock = DockStyle.Right,
                AutoSize = true,
                Padding = new Padding(0, (int)(2 * scale), 0, 0),
                UseMnemonic = false
            };

            pnlMeta.Controls.Add(pnlMetaLeft);
            pnlMeta.Controls.Add(lblTime);

            // Title
            Label lblNotiTitle = new Label
            {
                Text = noti.Title,
                Font = unread ? UITheme.FontBold : new Font("Segoe UI", 9.5f, FontStyle.Regular),
                ForeColor = UITheme.TextDark,
                Dock = DockStyle.Top,
                Height = (int)Math.Round(24f * scale),
                AutoEllipsis = true,
                Padding = new Padding(0, (int)(3 * scale), 0, 0),
                UseMnemonic = false
            };

            // Content
            Label lblContent = new Label
            {
                Text = noti.Content,
                Font = UITheme.FontSmall,
                ForeColor = UITheme.TextRegular,
                Dock = DockStyle.Fill,
                Padding = new Padding(0, (int)(2 * scale), 0, 0),
                UseMnemonic = false
            };

            card.Controls.Add(lblContent);
            card.Controls.Add(lblNotiTitle);
            card.Controls.Add(pnlMeta);

            if (unread)
            {
                void OnReadClick(object? sender, EventArgs e)
                {
                    if (MemberService.Instance.MarkNotificationAsRead(noti.NotificationID))
                    {
                        LoadNotifications();
                        _onChanged?.Invoke();
                    }
                    string? targetTab = ResolveTargetTab(noti);
                    if (!string.IsNullOrEmpty(targetTab) && _onNavigate != null)
                    {
                        _onNavigate(targetTab);
                        this.Close();
                    }
                }
                card.Click += OnReadClick;
                lblNotiTitle.Click += OnReadClick;
                lblContent.Click += OnReadClick;
                pnlMeta.Click += OnReadClick;
            }

            return card;
        }

        private static (string Label, Color Fore, Color Bg) GetTypeStyle(string? type)
        {
            return (type ?? "System") switch
            {
                "Reminder" => ("NHẮC NHỞ", UITheme.Primary, UITheme.PrimaryLight),
                "Promotion" => ("KHUYẾN MÃI", Color.FromArgb(180, 83, 9), UITheme.WarningLight),
                "Maintenance" => ("BẢO TRÌ", UITheme.Danger, UITheme.DangerLight),
                _ => ("HỆ THỐNG", Color.FromArgb(3, 105, 161), Color.FromArgb(224, 242, 254))
            };
        }
    }
}
