using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using QuanLyGym.BLL.Services;
using QuanLyGym.BLL.Services.PT;

namespace QuanLyGym.UI.Forms.Common
{
    /// <summary>
    /// Hộp thoại thông báo dùng chung cho PT (gộp yêu cầu đặt lịch chờ duyệt + bảng Notifications) và Admin.
    /// </summary>
    public class frmNotificationsCenter : Form
    {
        private readonly int _accountId;
        private readonly string _role;
        private readonly int? _branchId;
        private readonly int _ptId;
        private readonly Action? _onChanged;
        private readonly Action? _onOpenPendingBookings;

        private FlowLayoutPanel _pnlList = null!;
        private Label _lblUnread = null!;

        public frmNotificationsCenter(
            int accountId,
            string role,
            int? branchId = null,
            int ptId = 0,
            Action? onChanged = null,
            Action? onOpenPendingBookings = null)
        {
            _accountId = accountId;
            _role = role;
            _branchId = branchId;
            _ptId = ptId;
            _onChanged = onChanged;
            _onOpenPendingBookings = onOpenPendingBookings;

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
            ClientSize = new Size(640, 560);
            BackColor = Color.FromArgb(248, 250, 252);
            Font = new Font("Segoe UI", 9.5f);

            var pnlTop = new Panel
            {
                Dock = DockStyle.Top,
                Height = 64,
                BackColor = Color.White,
                Padding = new Padding(16, 12, 16, 12)
            };

            var lblTitle = new Label
            {
                Text = _role == "PT" ? "TRUNG TÂM THÔNG BÁO PT" : "THÔNG BÁO QUẢN TRỊ",
                Font = new Font("Segoe UI", 12f, FontStyle.Bold),
                ForeColor = Color.FromArgb(15, 23, 42),
                AutoSize = true,
                Location = new Point(16, 18)
            };

            _lblUnread = new Label
            {
                Text = "0 chưa đọc",
                Font = new Font("Segoe UI", 8.5f, FontStyle.Bold),
                ForeColor = Color.FromArgb(180, 83, 9),
                BackColor = Color.FromArgb(254, 243, 199),
                AutoSize = true,
                Padding = new Padding(8, 3, 8, 3),
                Location = new Point(250, 20)
            };

            var btnMarkAll = new Button
            {
                Text = "Đánh dấu tất cả đã đọc",
                Dock = DockStyle.Right,
                Width = 170,
                FlatStyle = FlatStyle.Flat,
                BackColor = Color.FromArgb(224, 242, 254),
                ForeColor = Color.FromArgb(3, 105, 161),
                Font = new Font("Segoe UI", 8.5f, FontStyle.Bold),
                Cursor = Cursors.Hand
            };
            btnMarkAll.FlatAppearance.BorderSize = 0;
            btnMarkAll.Click += (s, e) =>
            {
                int changed = NotificationService.Instance.MarkAllAsRead(_accountId, _role, _branchId);
                if (changed > 0)
                {
                    LoadItems();
                    _onChanged?.Invoke();
                }
            };

            pnlTop.Controls.Add(btnMarkAll);
            pnlTop.Controls.Add(_lblUnread);
            pnlTop.Controls.Add(lblTitle);

            _pnlList = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                AutoScroll = true,
                FlowDirection = FlowDirection.TopDown,
                WrapContents = false,
                Padding = new Padding(16, 12, 16, 12)
            };

            Controls.Add(_pnlList);
            Controls.Add(pnlTop);
        }

        private void LoadItems()
        {
            _pnlList.Controls.Clear();
            int cardWidth = ClientSize.Width - 52;

            // Nếu là PT: hiển thị mục Yêu cầu đặt lịch chờ duyệt ở đầu danh sách
            if (_role == "PT" && _ptId > 0)
            {
                var pending = new PTBookingApprovalService().GetPendingRequests(_ptId);
                if (pending.Count > 0)
                {
                    var card = new Panel
                    {
                        Width = cardWidth,
                        Height = 76,
                        BackColor = Color.FromArgb(254, 249, 195),
                        Margin = new Padding(0, 0, 0, 10),
                        Padding = new Padding(12),
                        Cursor = Cursors.Hand
                    };

                    var lblH = new Label
                    {
                        Text = $"📅 Có {pending.Count} yêu cầu đặt lịch tập PT đang chờ duyệt",
                        Font = new Font("Segoe UI", 10f, FontStyle.Bold),
                        ForeColor = Color.FromArgb(146, 64, 14),
                        AutoSize = true,
                        Location = new Point(12, 10)
                    };
                    var lblSub = new Label
                    {
                        Text = "Nhấn vào đây để mở danh sách duyệt lịch hẹn tập luyện.",
                        Font = new Font("Segoe UI", 9f),
                        ForeColor = Color.FromArgb(120, 53, 15),
                        AutoSize = true,
                        Location = new Point(12, 38)
                    };

                    void openPending(object? s, EventArgs e)
                    {
                        Close();
                        _onOpenPendingBookings?.Invoke();
                    }
                    card.Click += openPending;
                    lblH.Click += openPending;
                    lblSub.Click += openPending;

                    card.Controls.Add(lblH);
                    card.Controls.Add(lblSub);
                    _pnlList.Controls.Add(card);
                }
            }

            var items = NotificationService.Instance.GetNotifications(_accountId, _role, _branchId);
            int unreadCount = items.Count(i => !i.IsRead);
            _lblUnread.Text = $"{unreadCount} chưa đọc";

            if (items.Count == 0 && _pnlList.Controls.Count == 0)
            {
                _pnlList.Controls.Add(new Label
                {
                    Text = "Hiện chưa có thông báo nào.",
                    Font = new Font("Segoe UI", 10f, FontStyle.Italic),
                    ForeColor = Color.Gray,
                    AutoSize = true,
                    Margin = new Padding(8, 20, 0, 0)
                });
                return;
            }

            foreach (var item in items)
            {
                var card = new Panel
                {
                    Width = cardWidth,
                    AutoSize = true,
                    MinimumSize = new Size(cardWidth, 74),
                    BackColor = item.IsRead ? Color.White : Color.FromArgb(239, 246, 255),
                    Margin = new Padding(0, 0, 0, 8),
                    Padding = new Padding(12),
                    Cursor = Cursors.Hand
                };

                var lblT = new Label
                {
                    Text = (item.IsRead ? "" : "● ") + item.Title,
                    Font = new Font("Segoe UI", 9.5f, item.IsRead ? FontStyle.Regular : FontStyle.Bold),
                    ForeColor = Color.FromArgb(15, 23, 42),
                    MaximumSize = new Size(cardWidth - 130, 0),
                    AutoSize = true,
                    Location = new Point(12, 10)
                };

                var lblDate = new Label
                {
                    Text = item.CreatedAt.ToString("dd/MM HH:mm"),
                    Font = new Font("Segoe UI", 8f),
                    ForeColor = Color.Gray,
                    AutoSize = true,
                    Location = new Point(cardWidth - 105, 12)
                };

                var lblC = new Label
                {
                    Text = item.Content,
                    Font = new Font("Segoe UI", 9f),
                    ForeColor = Color.FromArgb(71, 85, 105),
                    MaximumSize = new Size(cardWidth - 28, 0),
                    AutoSize = true,
                    Location = new Point(12, 34)
                };

                void markRead(object? s, EventArgs e)
                {
                    if (!item.IsRead && NotificationService.Instance.MarkAsRead(item.NotificationID, _accountId, _role, _branchId))
                    {
                        LoadItems();
                        _onChanged?.Invoke();
                    }
                }

                card.Click += markRead;
                lblT.Click += markRead;
                lblC.Click += markRead;
                lblDate.Click += markRead;

                card.Controls.Add(lblT);
                card.Controls.Add(lblDate);
                card.Controls.Add(lblC);
                _pnlList.Controls.Add(card);
            }
        }
    }
}
