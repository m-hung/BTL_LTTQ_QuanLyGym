using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using QuanLyGym.BLL.Services;
using QuanLyGym.DAL.Entities;
using QuanLyGym.UI.Helpers;
using QuanLyGym.UI.Services;
using QuanLyGym.UI.Utils;

namespace QuanLyGym.UI.Forms.Member.Views
{
    public class ucMemberUpgradePackage : UserControl
    {
        private Action<string>? _navigateCallback;

        public ucMemberUpgradePackage(Action<string>? navigateCallback = null)
        {
            _navigateCallback = navigateCallback;
            InitializeComponent();
        }

        private void InitializeComponent()
        {
            this.SuspendLayout();
            this.AutoScaleMode = AutoScaleMode.None;
            this.BackColor = UITheme.Background;
            this.Dock = DockStyle.Fill;
            this.AutoScroll = true;
            this.AutoScrollMinSize = new Size(1000, 750);

            float scale = Math.Max(1.0f, (float)this.DeviceDpi / 96f);

            TableLayoutPanel pnlRootLayout = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 3,
                Padding = new Padding((int)(16 * scale), (int)(12 * scale), (int)(16 * scale), (int)(14 * scale)),
                BackColor = UITheme.Background
            };
            pnlRootLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            pnlRootLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, (int)(95 * scale)));  // Hàng 0: Hero Banner
            pnlRootLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, (int)(330 * scale))); // Hàng 1: Thẻ gói mua/nâng cấp
            pnlRootLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));                // Hàng 2: Bảng so sánh chi tiết
            // 1. Hero Banner
            RoundedPanel pnlHero = CreateHeroBanner(scale);
            pnlHero.Dock = DockStyle.Fill;
            pnlHero.Margin = new Padding(0, 0, 0, (int)(10 * scale));

            // 2. Thẻ gói mua/nâng cấp (truy vấn động từ CSDL qua MemberService)
            TableLayoutPanel pnlCards = CreatePackagesRow(scale);
            pnlCards.Dock = DockStyle.Fill;
            pnlCards.Margin = new Padding(0, 0, 0, (int)(10 * scale));

            // 3. Bảng so sánh quyền lợi (truy vấn động tất cả các gói từ CSDL)
            RoundedPanel pnlComparison = CreateComparisonCard(scale);
            pnlComparison.Dock = DockStyle.Fill;
            pnlComparison.Margin = new Padding(0);

            pnlRootLayout.Controls.Add(pnlHero, 0, 0);
            pnlRootLayout.Controls.Add(pnlCards, 0, 1);
            pnlRootLayout.Controls.Add(pnlComparison, 0, 2);

            this.Controls.Add(pnlRootLayout);
            this.ResumeLayout(true);
        }

        private RoundedPanel CreateHeroBanner(float scale)
        {
            bool hasCurrentMembership = MemberService.Instance.GetActiveMembership() != null;
            bool hasAvailableUpgrade = MemberService.Instance.GetMembershipPurchaseOptions().Count > 0;
            RoundedPanel banner = new RoundedPanel
            {
                CornerRadius = 14,
                BackColor = Color.FromArgb(46, 16, 101),       // Deep Purple
                GradientEndColor = Color.FromArgb(109, 40, 217), // Violet 700
                GradientAngle = 25f,
                BorderColor = Color.FromArgb(245, 158, 11),
                BorderWidth = 1,
                Padding = new Padding(0)
            };

            Panel pnlRightAction = new Panel
            {
                Dock = DockStyle.Right,
                Width = (int)(210 * scale),
                Padding = new Padding(0, (int)(24 * scale), (int)(16 * scale), (int)(24 * scale)),
                BackColor = Color.Transparent
            };

            Button btnBackToCurrent = new Button
            {
                Text = "💳 Xem gói hiện tại",
                Dock = DockStyle.Fill,
                Font = UITheme.FontBold,
                BackColor = Color.FromArgb(254, 243, 199),
                ForeColor = Color.FromArgb(180, 83, 9),
                FlatStyle = FlatStyle.Flat,
                Cursor = Cursors.Hand,
                UseMnemonic = false
            };
            btnBackToCurrent.FlatAppearance.BorderSize = 0;
            btnBackToCurrent.Click += (s, e) => _navigateCallback?.Invoke("Membership");
            pnlRightAction.Controls.Add(btnBackToCurrent);

            FlowLayoutPanel flowText = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                FlowDirection = FlowDirection.TopDown,
                WrapContents = false,
                Padding = new Padding((int)(20 * scale), (int)(12 * scale), 0, 0),
                BackColor = Color.Transparent
            };

            Label lblTitle = new Label
            {
                Text = hasCurrentMembership && !hasAvailableUpgrade
                    ? "👑 BẠN ĐANG SỬ DỤNG GÓI TẬP CAO NHẤT"
                    : hasCurrentMembership
                    ? "⚡ NÂNG CẤP GÓI TẬP CÙNG HUẤN LUYỆN VIÊN CHUYÊN NGHIỆP"
                    : "🛒 MUA GÓI TẬP MỚI CHO HỘI VIÊN",
                Font = new Font("Segoe UI", 12f, FontStyle.Bold),
                ForeColor = Color.White,
                AutoSize = true,
                Margin = new Padding(0, 0, 0, (int)(3 * scale)),
                UseMnemonic = false
            };

            Label lblDesc = new Label
            {
                Text = hasCurrentMembership && !hasAvailableUpgrade
                    ? "Gói hiện tại đang là hạng cao nhất trong hệ thống. Bạn đang được sử dụng đầy đủ quyền lợi của gói cao nhất."
                    : hasCurrentMembership
                    ? "Chọn gói có giá cao hơn gói hiện tại. Số tiền thanh toán là giá gói mới trừ giá gói hiện tại."
                    : "Chọn gói phù hợp để bắt đầu tập luyện. Sau khi xác nhận thanh toán, gói sẽ được kích hoạt tự động.",
                Font = UITheme.FontSmall,
                ForeColor = Color.FromArgb(237, 233, 254),
                AutoSize = true,
                Margin = new Padding(0, 0, 0, (int)(3 * scale)),
                UseMnemonic = false
            };

            Label lblOffer = new Label
            {
                Text = hasCurrentMembership && !hasAvailableUpgrade
                    ? "✓ Không còn gói nào cao hơn để nâng cấp"
                    : hasCurrentMembership
                    ? "💡 Thanh toán thành công sẽ kết thúc gói cũ và cập nhật ngay gói mới cho member và PT."
                    : "💡 Giao dịch chưa thành công sẽ không làm thay đổi gói hiện tại của bạn.",
                Font = new Font("Segoe UI", 8.2f, FontStyle.Bold),
                ForeColor = Color.FromArgb(253, 224, 71), // Yellow
                AutoSize = true,
                Margin = new Padding(0),
                UseMnemonic = false
            };

            flowText.Controls.Add(lblTitle);
            flowText.Controls.Add(lblDesc);
            flowText.Controls.Add(lblOffer);

            banner.Controls.Add(flowText);
            banner.Controls.Add(pnlRightAction);

            return banner;
        }

        private TableLayoutPanel CreatePackagesRow(float scale)
        {
            var options = MemberService.Instance.GetMembershipPurchaseOptions();
            int count = Math.Max(1, options.Count);

            TableLayoutPanel table = new TableLayoutPanel
            {
                ColumnCount = count,
                RowCount = 1,
                Dock = DockStyle.Fill,
                Padding = new Padding(0)
            };

            float percentPerCol = 100f / count;
            for (int i = 0; i < count; i++)
            {
                table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, percentPerCol));
            }
            table.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));

            for (int i = 0; i < options.Count; i++)
            {
                var option = options[i];
                RoundedPanel card = CreateDynamicPackageCard(option.Package, option, scale);
                table.Controls.Add(card, i, 0);
            }

            if (options.Count == 0)
            {
                table.Controls.Add(CreateNoUpgradeCard(scale), 0, 0);
            }

            return table;
        }

        private RoundedPanel CreateNoUpgradeCard(float scale)
        {
            var current = MemberService.Instance.GetActiveMembership();
            bool hasCurrent = current != null;
            var card = new RoundedPanel
            {
                CornerRadius = 14,
                BackColor = UITheme.CardBg,
                BorderColor = Color.FromArgb(196, 181, 253),
                BorderWidth = 1,
                Padding = new Padding((int)(28 * scale))
            };
            // TableLayoutPanel chỉ cấp đầy chiều rộng cho control được dock Fill.
            // Nếu bỏ qua thuộc tính này, thẻ rỗng bị co lại còn khoảng 200px.
            card.Dock = DockStyle.Fill;
            card.Margin = new Padding(0);

            var icon = new Label
            {
                Text = hasCurrent ? "👑" : "🛒",
                Font = new Font("Segoe UI Emoji", 28f),
                ForeColor = Color.FromArgb(109, 40, 217),
                AutoSize = true,
                Location = new Point((int)(28 * scale), (int)(35 * scale)),
                UseMnemonic = false
            };
            var title = new Label
            {
                Text = hasCurrent
                    ? $"Bạn đang sử dụng gói cao nhất: {current!.Package?.PackageName}"
                    : "Hiện chưa có gói tập đang mở để mua",
                Font = new Font("Segoe UI", 13f, FontStyle.Bold),
                ForeColor = UITheme.TextDark,
                AutoSize = true,
                Location = new Point((int)(92 * scale), (int)(40 * scale)),
                UseMnemonic = false
            };
            var description = new Label
            {
                Text = hasCurrent
                    ? "Hệ thống hiện chưa có gói nào có giá cao hơn gói hiện tại. Bạn vẫn có thể xem lịch sử và quyền lợi ở trang Gói tập & Thẻ VIP."
                    : "Vui lòng thử tải lại dữ liệu hoặc liên hệ quầy lễ tân để được hỗ trợ.",
                Font = UITheme.FontSmall,
                ForeColor = UITheme.TextMuted,
                AutoSize = true,
                MaximumSize = new Size((int)(700 * scale), (int)(55 * scale)),
                Location = new Point((int)(92 * scale), (int)(72 * scale)),
                UseMnemonic = false
            };
            var note = new Label
            {
                Text = hasCurrent ? "✓ Gói hiện tại vẫn đang hoạt động bình thường" : "⚠ Chưa có dữ liệu gói tập phù hợp",
                Font = UITheme.FontSmallBold,
                ForeColor = hasCurrent ? UITheme.Success : Color.FromArgb(217, 119, 6),
                AutoSize = true,
                Location = new Point((int)(92 * scale), (int)(132 * scale)),
                UseMnemonic = false
            };
            card.Controls.Add(note);
            card.Controls.Add(description);
            card.Controls.Add(title);
            card.Controls.Add(icon);
            return card;
        }

        private RoundedPanel CreateDynamicPackageCard(Package pkg, MembershipPurchaseOption option, float scale)
        {
            string lowerName = pkg.PackageName.ToLower();

            // Nhận diện kiểu dáng và màu sắc theo gói tập trong CSDL
            string badgeText;
            Color themeColor;
            Color headerBg;
            Color borderColor;
            bool isFeatured = false;

            if (lowerName.Contains("gold"))
            {
                badgeText = "PHỔ BIẾN NHẤT ⭐";
                themeColor = Color.FromArgb(217, 119, 6);        // Amber 600
                headerBg = Color.FromArgb(254, 243, 199);         // Amber 100
                borderColor = Color.FromArgb(245, 158, 11);       // Amber 500
                isFeatured = true;
            }
            else if (lowerName.Contains("diamond") || lowerName.Contains("vip"))
            {
                badgeText = "CAO CẤP NHẤT 💎";
                themeColor = Color.FromArgb(109, 40, 217);      // Violet 700
                headerBg = Color.FromArgb(245, 243, 255);        // Violet 50
                borderColor = Color.FromArgb(167, 139, 250);      // Violet 400
                isFeatured = false;
            }
            else if (lowerName.Contains("silver"))
            {
                badgeText = "TIẾT KIỆM & HIỆU QUẢ";
                themeColor = Color.FromArgb(71, 85, 105);        // Slate 600
                headerBg = Color.FromArgb(241, 245, 249);        // Slate 100
                borderColor = Color.FromArgb(203, 213, 225);      // Slate 300
                isFeatured = false;
            }
            else
            {
                badgeText = "GÓI HUẤN LUYỆN 1-1";
                themeColor = Color.FromArgb(37, 99, 235);        // Blue 600
                headerBg = Color.FromArgb(239, 246, 255);        // Blue 50
                borderColor = Color.FromArgb(191, 219, 254);      // Blue 200
                isFeatured = false;
            }

            string title = pkg.PackageName.ToUpper().StartsWith("GÓI") 
                ? pkg.PackageName.ToUpper() 
                : $"GÓI {pkg.PackageName.ToUpper()} PT";

            string subtitle = !string.IsNullOrWhiteSpace(pkg.Description) 
                ? pkg.Description 
                : "Huấn luyện chuyên sâu cùng HLV";

            string priceText = option.AmountDue == pkg.Price
                ? $"{pkg.Price:N0} đ"
                : $"{option.AmountDue:N0} đ";
            string durationInfo = $"Hạn: {pkg.Duration} ngày | {pkg.TotalPTSessions} Buổi PT 1-1";

            // Phân tích quyền lợi động từ CSDL
            List<string> perks = new List<string>();
            if (!string.IsNullOrWhiteSpace(pkg.Benefits))
            {
                var splitItems = pkg.Benefits.Split(new[] { ',', ';' }, StringSplitOptions.RemoveEmptyEntries);
                foreach (var item in splitItems)
                {
                    string clean = item.Trim();
                    if (!string.IsNullOrEmpty(clean))
                    {
                        if (!clean.StartsWith("✓") && !clean.StartsWith("-") && !clean.StartsWith("•"))
                        {
                            clean = "✓ " + clean;
                        }
                        perks.Add(clean);
                    }
                }
            }

            // Bổ sung các đặc quyền tiêu chuẩn nếu trong CSDL chưa ghi đủ
            if (!perks.Any(p => p.ToLower().Contains("tự do")))
            {
                perks.Add("✓ Luyện tập tự do toàn hệ thống Titan Fitness");
            }

            if (pkg.TotalPTSessions >= 24 && !perks.Any(p => p.ToLower().Contains("xông hơi") || p.ToLower().Contains("sauna")))
            {
                perks.Add("✓ Tủ Smart Locker riêng & Phòng xông hơi Sauna VIP");
            }
            else if (!perks.Any(p => p.ToLower().Contains("locker")))
            {
                perks.Add("✓ Miễn phí tủ đồ Smart Locker & nước uống");
            }

            RoundedPanel card = new RoundedPanel
            {
                Dock = DockStyle.Fill,
                CornerRadius = 14,
                BackColor = UITheme.CardBg,
                BorderColor = borderColor,
                BorderWidth = isFeatured ? 2 : 1,
                Margin = new Padding((int)(5 * scale)),
                Padding = new Padding((int)(12 * scale), (int)(10 * scale), (int)(12 * scale), (int)(10 * scale))
            };

            // Header Section
            int headerH = (int)Math.Round(72f * scale);
            Panel pnlHeader = new Panel
            {
                Dock = DockStyle.Top,
                Height = headerH,
                BackColor = headerBg,
                Padding = new Padding((int)(10 * scale), (int)(6 * scale), (int)(10 * scale), (int)(6 * scale))
            };

            Label lblBadge = new Label
            {
                Text = badgeText,
                Font = new Font("Segoe UI", 7.2f, FontStyle.Bold),
                ForeColor = Color.White,
                BackColor = themeColor,
                Padding = new Padding((int)(6 * scale), (int)(2 * scale), (int)(6 * scale), (int)(2 * scale)),
                AutoSize = true,
                Location = new Point((int)(10 * scale), (int)(6 * scale)),
                UseMnemonic = false
            };

            Label lblTitle = new Label
            {
                Text = title,
                Font = new Font("Segoe UI", 11.5f, FontStyle.Bold),
                ForeColor = themeColor,
                AutoSize = true,
                Location = new Point((int)(10 * scale), (int)(26 * scale)),
                UseMnemonic = false
            };

            Label lblSub = new Label
            {
                Text = subtitle.Length > 45 ? subtitle.Substring(0, 42) + "..." : subtitle,
                Font = new Font("Segoe UI", 8f),
                ForeColor = UITheme.TextMuted,
                AutoSize = true,
                Location = new Point((int)(10 * scale), (int)(48 * scale)),
                UseMnemonic = false
            };

            Label lblPrice = new Label
            {
                Text = priceText,
                Font = new Font("Segoe UI", 12.5f, FontStyle.Bold),
                ForeColor = themeColor,
                AutoSize = true,
                Location = new Point(Math.Max(120, pnlHeader.Width - (int)(130 * scale)), (int)(14 * scale)),
                UseMnemonic = false
            };

            pnlHeader.Controls.Add(lblBadge);
            pnlHeader.Controls.Add(lblTitle);
            pnlHeader.Controls.Add(lblSub);
            pnlHeader.Controls.Add(lblPrice);

            pnlHeader.Resize += (s, e) =>
            {
                lblPrice.Location = new Point(Math.Max(120, pnlHeader.Width - lblPrice.Width - (int)(10 * scale)), (int)(14 * scale));
            };

            // Duration info strip
            Label lblDuration = new Label
            {
                Text = "⏱️ " + durationInfo,
                Font = UITheme.FontSmallBold,
                ForeColor = themeColor,
                Dock = DockStyle.Top,
                Height = (int)(22 * scale),
                TextAlign = ContentAlignment.MiddleLeft,
                Padding = new Padding((int)(4 * scale), 0, 0, 0),
                UseMnemonic = false
            };

            // Action Button (kết nối trực tiếp với RequestUpgradePackage)
            Button btnAction = new Button
            {
                Text = option.IsUpgrade ? $"⚡ Nâng cấp lên {pkg.PackageName}" : $"🛒 Mua {title}",
                Font = UITheme.FontBold,
                Dock = DockStyle.Bottom,
                Height = (int)(36 * scale),
                BackColor = themeColor,
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Cursor = Cursors.Hand,
                UseMnemonic = false
            };
            btnAction.FlatAppearance.BorderSize = 0;
            btnAction.Click += (s, e) =>
            {
                var ask = MessageBox.Show(
                    $"Bạn có chắc chắn muốn {(option.IsUpgrade ? "gửi yêu cầu nâng cấp" : "mua gói mới")} {pkg.PackageName}?\n\n" +
                    $"• Giá gói: {pkg.Price:N0} đ\n" +
                    (option.IsUpgrade ? $"• Trừ giá gói hiện tại: {option.CurrentMembership!.Package!.Price:N0} đ\n• Số tiền cần thanh toán: {option.AmountDue:N0} đ\n" : $"• Số tiền cần thanh toán: {option.AmountDue:N0} đ\n") +
                    $"• Thời hạn sử dụng: {pkg.Duration} ngày\n" +
                    $"• Số buổi PT kèm 1-1: {pkg.TotalPTSessions} buổi\n\n" +
                    "Bộ phận Lễ tân và Huấn luyện viên trưởng sẽ liên hệ trực tiếp để tư vấn giáo án và kích hoạt gói cho bạn.",
                    option.IsUpgrade ? "Xác nhận nâng cấp gói tập" : "Xác nhận mua gói tập",
                    MessageBoxButtons.YesNo,
                    MessageBoxIcon.Question
                );

                if (ask == DialogResult.Yes)
                {
                    bool ok = MembershipPurchaseService.Instance.CreatePaymentSession(
                        MemberService.Instance.CurrentMemberId, pkg.PackageID, out var session, out string msg);
                    if (ok && session != null)
                    {
                        using var payment = new frmVnPayPayment(session, _ => _navigateCallback?.Invoke("Upgrade"));
                        payment.ShowDialog(this);
                    }
                    else
                    {
                        MessageBox.Show(msg, "Thông báo", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    }
                }
            };

            // Perks List
            FlowLayoutPanel flowPerks = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                FlowDirection = FlowDirection.TopDown,
                WrapContents = false,
                Padding = new Padding((int)(4 * scale), (int)(6 * scale), 0, 0),
                BackColor = Color.Transparent
            };

            foreach (var p in perks)
            {
                Label item = new Label
                {
                    Text = p,
                    Font = UITheme.FontSmall,
                    ForeColor = p.Contains("TẶNG") ? Color.FromArgb(180, 83, 9) : UITheme.TextDark,
                    AutoSize = true,
                    Margin = new Padding(0, 0, 0, (int)(4 * scale)),
                    UseMnemonic = false
                };
                if (p.Contains("TẶNG"))
                {
                    item.Font = new Font("Segoe UI", 8.2f, FontStyle.Bold);
                }
                flowPerks.Controls.Add(item);
            }

            card.Controls.Add(flowPerks);
            card.Controls.Add(btnAction);
            card.Controls.Add(lblDuration);
            card.Controls.Add(pnlHeader);

            return card;
        }

        private RoundedPanel CreateComparisonCard(float scale)
        {
            RoundedPanel card = new RoundedPanel
            {
                CornerRadius = 14,
                BackColor = UITheme.CardBg,
                BorderColor = UITheme.Border,
                Padding = new Padding((int)(16 * scale), (int)(10 * scale), (int)(16 * scale), (int)(10 * scale))
            };

            int titleH = (int)Math.Round(30f * scale);
            Label lblTitle = new Label
            {
                Text = "📊 BẢNG SO SÁNH QUYỀN LỢI CHI TIẾT GIỮA CÁC GÓI TẬP (DỮ LIỆU CSDL)",
                Font = UITheme.FontSection,
                ForeColor = UITheme.TextDark,
                Dock = DockStyle.Top,
                Height = titleH,
                UseMnemonic = false
            };

            DataGridView dgv = new DataGridView { Dock = DockStyle.Fill };
            UITheme.StyleDataGridView(dgv);
            dgv.RowTemplate.Height = (int)Math.Round(34f * scale);
            dgv.ColumnHeadersHeight = (int)Math.Round(34f * scale);

            // Lấy tất cả các gói từ CSDL
            List<Package> allPackages = MemberService.Instance.GetAllPackages();

            // Cột tiêu chí
            dgv.Columns.Add(UITheme.CreateFillColumn("Criterion", "Tiêu chí so sánh", 25f, 130));

            // Thêm cột động cho từng gói tập
            float colWeight = 75f / Math.Max(1, allPackages.Count);
            foreach (var pkg in allPackages)
            {
                string headerName;
                if (!pkg.IsPTPackage)
                {
                    headerName = $"{pkg.PackageName} (Hiện tại)";
                }
                else if (pkg.PackageName.ToLower().Contains("gold"))
                {
                    headerName = $"{pkg.PackageName} PT ⭐";
                }
                else if (pkg.PackageName.ToLower().Contains("diamond") || pkg.PackageName.ToLower().Contains("vip"))
                {
                    headerName = $"{pkg.PackageName} 💎";
                }
                else
                {
                    headerName = $"{pkg.PackageName} PT";
                }

                dgv.Columns.Add(UITheme.CreateFillColumn($"pkg_{pkg.PackageID}", headerName, colWeight, 95));
            }

            // Dòng 1: Giá niêm yết
            List<object> rowPrice = new List<object> { "Giá gói tập (CSDL)" };
            foreach (var pkg in allPackages)
            {
                rowPrice.Add($"{pkg.Price:N0} đ / {pkg.Duration} ngày");
            }
            dgv.Rows.Add(rowPrice.ToArray());

            // Dòng 2: Huấn luyện viên cá nhân (PT)
            List<object> rowPT = new List<object> { "Huấn luyện viên cá nhân (PT)" };
            foreach (var pkg in allPackages)
            {
                rowPT.Add(pkg.IsPTPackage ? $"{pkg.TotalPTSessions} buổi kèm 1-1" : "Không có (Tập tự do)");
            }
            dgv.Rows.Add(rowPT.ToArray());

            // Dòng 3: Thời hạn gói
            List<object> rowDuration = new List<object> { "Thời hạn thẻ tập" };
            foreach (var pkg in allPackages)
            {
                rowDuration.Add($"{pkg.Duration} ngày");
            }
            dgv.Rows.Add(rowDuration.ToArray());

            // Dòng 4: Giáo án luyện tập
            List<object> rowPlan = new List<object> { "Giáo án luyện tập" };
            foreach (var pkg in allPackages)
            {
                if (!pkg.IsPTPackage)
                    rowPlan.Add("Tự tìm hiểu & luyện tập");
                else if (pkg.TotalPTSessions <= 12)
                    rowPlan.Add("Giáo án chuẩn định hướng");
                else if (pkg.TotalPTSessions <= 24)
                    rowPlan.Add("Cá nhân hóa theo thể trạng");
                else
                    rowPlan.Add("Master chuyên biệt 100%");
            }
            dgv.Rows.Add(rowPlan.ToArray());

            // Dòng 5: Chế độ dinh dưỡng
            List<object> rowDiet = new List<object> { "Chế độ dinh dưỡng" };
            foreach (var pkg in allPackages)
            {
                if (!pkg.IsPTPackage)
                    rowDiet.Add("Không có");
                else if (pkg.TotalPTSessions <= 12)
                    rowDiet.Add("Tư vấn cơ bản");
                else if (pkg.TotalPTSessions <= 24)
                    rowDiet.Add("Thực đơn chi tiết hàng tuần");
                else
                    rowDiet.Add("Chuyên gia dinh dưỡng 24/7");
            }
            dgv.Rows.Add(rowDiet.ToArray());

            // Dòng 6: Tủ Smart Locker & Tiện ích
            List<object> rowLocker = new List<object> { "Tủ Smart Locker cá nhân" };
            foreach (var pkg in allPackages)
            {
                if (!pkg.IsPTPackage)
                    rowLocker.Add("Tủ dùng chung theo buổi");
                else if (pkg.TotalPTSessions <= 12)
                    rowLocker.Add("Smart Locker theo buổi");
                else if (pkg.TotalPTSessions <= 24)
                    rowLocker.Add("Smart Locker riêng & Sauna");
                else
                    rowLocker.Add("Smart Locker VIP & Sauna trọn đời");
            }
            dgv.Rows.Add(rowLocker.ToArray());

            // Dòng 7: Đo chỉ số InBody
            List<object> rowInBody = new List<object> { "Đo chỉ số InBody & vóc dáng" };
            foreach (var pkg in allPackages)
            {
                if (!pkg.IsPTPackage)
                    rowInBody.Add("1 lần / tháng");
                else if (pkg.TotalPTSessions <= 12)
                    rowInBody.Add("2 lần / tháng");
                else if (pkg.TotalPTSessions <= 24)
                    rowInBody.Add("Hàng tuần");
                else
                    rowInBody.Add("Bất kỳ lúc nào");
            }
            dgv.Rows.Add(rowInBody.ToArray());

            // Dòng 8: Cam kết kết quả thể hình
            List<object> rowCommitment = new List<object> { "Cam kết kết quả thể hình" };
            foreach (var pkg in allPackages)
            {
                if (!pkg.IsPTPackage)
                    rowCommitment.Add("Không cam kết");
                else if (pkg.TotalPTSessions <= 12)
                    rowCommitment.Add("Hỗ trợ chuẩn form");
                else if (pkg.TotalPTSessions <= 24)
                    rowCommitment.Add("Cam kết tăng cơ / giảm mỡ");
                else
                    rowCommitment.Add("Cam kết bằng văn bản");
            }
            dgv.Rows.Add(rowCommitment.ToArray());

            dgv.CellFormatting += (s, e) =>
            {
                if (e.ColumnIndex == 1 && e.Value != null)
                {
                    e.CellStyle.ForeColor = UITheme.TextMuted;
                }
                else if (e.ColumnIndex >= 2 && e.ColumnIndex < dgv.Columns.Count && e.Value != null)
                {
                    string colHeader = dgv.Columns[e.ColumnIndex].HeaderText;
                    if (colHeader.Contains("Gold"))
                    {
                        e.CellStyle.ForeColor = Color.FromArgb(217, 119, 6);
                        e.CellStyle.Font = UITheme.FontBold;
                    }
                    else if (colHeader.Contains("Diamond") || colHeader.Contains("VIP"))
                    {
                        e.CellStyle.ForeColor = Color.FromArgb(109, 40, 217);
                        e.CellStyle.Font = UITheme.FontBold;
                    }
                }
            };

            card.Controls.Add(dgv);
            card.Controls.Add(lblTitle);

            return card;
        }
    }
}
