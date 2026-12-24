using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using QuanLyGym.DAL.Entities;
using QuanLyGym.UI.Services;
using QuanLyGym.UI.Utils;

namespace QuanLyGym.UI.Forms.Member.Views
{
    /// <summary>
    /// Hộp thoại hiển thị thông tin chi tiết các gói tập khác hiện có tại Titan Fitness Club.
    /// </summary>
    public class frmMemberOtherPackages : Form
    {
        private readonly int? _currentPackageId;
        private readonly string _currentPackageName;

        public frmMemberOtherPackages(int? currentPackageId, string currentPackageName)
        {
            _currentPackageId = currentPackageId;
            _currentPackageName = currentPackageName;
            InitializeForm();
        }

        private void InitializeForm()
        {
            this.Text = "Thông tin các gói tập khác - Titan Fitness Club";
            this.StartPosition = FormStartPosition.CenterParent;
            this.FormBorderStyle = FormBorderStyle.FixedDialog;
            this.MaximizeBox = false;
            this.MinimizeBox = false;
            this.BackColor = UITheme.Background;
            this.Font = UITheme.FontRegular;

            float scale = Math.Max(1.0f, (float)this.DeviceDpi / 96f);
            this.ClientSize = new Size((int)Math.Round(860f * scale), (int)Math.Round(600f * scale));

            // Header Panel
            Panel pnlHeader = new Panel
            {
                Dock = DockStyle.Top,
                Height = (int)Math.Round(74f * scale),
                BackColor = Color.White,
                Padding = new Padding((int)(20 * scale), (int)(14 * scale), (int)(20 * scale), (int)(10 * scale))
            };

            Label lblTitle = new Label
            {
                Text = "THÔNG TIN CÁC GÓI TẬP KHÁC TẠI TITAN FITNESS CLUB",
                Font = new Font("Segoe UI", 12.5f, FontStyle.Bold),
                ForeColor = UITheme.TextDark,
                Dock = DockStyle.Top,
                Height = (int)Math.Round(26f * scale),
                UseMnemonic = false
            };

            Label lblSubtitle = new Label
            {
                Text = string.IsNullOrWhiteSpace(_currentPackageName)
                    ? "Tham khảo bảng giá, thời hạn và quyền lợi các gói tập đang mở đăng ký tại hệ thống"
                    : $"Gói hiện tại của bạn: {_currentPackageName}  •  Tham khảo các gói tập khác bên dưới",
                Font = UITheme.FontSmall,
                ForeColor = UITheme.TextMuted,
                Dock = DockStyle.Top,
                Height = (int)Math.Round(22f * scale),
                AutoEllipsis = true,
                UseMnemonic = false
            };

            Panel headerBorder = new Panel
            {
                Dock = DockStyle.Bottom,
                Height = 1,
                BackColor = UITheme.Border
            };

            pnlHeader.Controls.Add(lblSubtitle);
            pnlHeader.Controls.Add(lblTitle);
            pnlHeader.Controls.Add(headerBorder);

            // Footer Panel
            Panel pnlFooter = new Panel
            {
                Dock = DockStyle.Bottom,
                Height = (int)Math.Round(56f * scale),
                BackColor = Color.White,
                Padding = new Padding((int)(20 * scale), (int)(10 * scale), (int)(20 * scale), (int)(10 * scale))
            };

            Panel footerBorder = new Panel
            {
                Dock = DockStyle.Top,
                Height = 1,
                BackColor = UITheme.Border
            };

            Label lblContactHint = new Label
            {
                Text = "Liên hệ quầy Lễ tân chi nhánh để được tư vấn chuyển đổi hoặc đăng ký gói tập phù hợp.",
                Font = UITheme.FontSmall,
                ForeColor = UITheme.TextMuted,
                Dock = DockStyle.Left,
                AutoSize = true,
                Padding = new Padding(0, (int)(9 * scale), 0, 0),
                UseMnemonic = false
            };

            Button btnClose = new Button
            {
                Text = "Đóng",
                Font = UITheme.FontBold,
                Dock = DockStyle.Right,
                Width = (int)Math.Round(104f * scale),
                BackColor = UITheme.Primary,
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Cursor = Cursors.Hand,
                DialogResult = DialogResult.OK,
                UseMnemonic = false
            };
            btnClose.FlatAppearance.BorderSize = 0;

            pnlFooter.Controls.Add(lblContactHint);
            pnlFooter.Controls.Add(btnClose);
            pnlFooter.Controls.Add(footerBorder);
            this.CancelButton = btnClose;

            // Scrollable Package Cards Body
            Panel pnlScroll = new Panel
            {
                Dock = DockStyle.Fill,
                AutoScroll = true,
                BackColor = UITheme.Background,
                Padding = new Padding((int)(18 * scale), (int)(14 * scale), (int)(18 * scale), (int)(14 * scale))
            };

            var allPackages = MemberService.Instance.GetAllPackages()
                .OrderByDescending(p => _currentPackageId.HasValue && p.PackageID == _currentPackageId.Value)
                .ToList();
            var otherPackages = allPackages;

            if (otherPackages.Count == 0)
            {
                otherPackages = allPackages;
            }

            if (otherPackages.Count == 0)
            {
                Label lblEmpty = new Label
                {
                    Text = "Hiện chưa có thông tin gói tập khác trong hệ thống.",
                    Font = UITheme.FontRegular,
                    ForeColor = UITheme.TextMuted,
                    Dock = DockStyle.Fill,
                    TextAlign = ContentAlignment.MiddleCenter,
                    UseMnemonic = false
                };
                pnlScroll.Controls.Add(lblEmpty);
            }
            else
            {
                FlowLayoutPanel pnlList = new FlowLayoutPanel
                {
                    Dock = DockStyle.Top,
                    AutoSize = true,
                    FlowDirection = FlowDirection.TopDown,
                    WrapContents = false,
                    BackColor = Color.Transparent,
                    Padding = new Padding(0)
                };

                int cardWidth = (int)Math.Round(798f * scale);
                foreach (var pkg in otherPackages)
                {
                    RoundedPanel pkgCard = CreatePackageInfoCard(pkg, cardWidth, scale);
                    pnlList.Controls.Add(pkgCard);
                }

                pnlScroll.Controls.Add(pnlList);
            }

            this.Controls.Add(pnlScroll);
            this.Controls.Add(pnlFooter);
            this.Controls.Add(pnlHeader);
        }

        private RoundedPanel CreatePackageInfoCard(Package pkg, int width, float scale)
        {
            bool isPT = pkg.IsPTPackage && pkg.TotalPTSessions > 0;
            Color accentColor = isPT ? UITheme.Primary : Color.FromArgb(14, 165, 233);
            Color badgeBg = isPT ? UITheme.PrimaryLight : Color.FromArgb(224, 242, 254);

            List<string> benefits = ParseBenefits(pkg.Benefits);
            int benefitRows = Math.Max(1, (int)Math.Ceiling(benefits.Count / 2.0));
            int cardHeight = (int)Math.Round((128f + benefitRows * 24f) * scale);

            bool isCurrent = _currentPackageId.HasValue && pkg.PackageID == _currentPackageId.Value;
            RoundedPanel card = new RoundedPanel
            {
                Width = width,
                Height = cardHeight,
                CornerRadius = 12,
                BackColor = isCurrent ? Color.FromArgb(239, 246, 255) : Color.White,
                BorderColor = isCurrent ? UITheme.Primary : UITheme.Border,
                Margin = new Padding(0, 0, 0, (int)(12 * scale)),
                Padding = new Padding((int)(18 * scale), (int)(14 * scale), (int)(18 * scale), (int)(12 * scale))
            };

            // Top row: Name + Badge (Left) & Price (Right)
            Panel pnlTop = new Panel
            {
                Dock = DockStyle.Top,
                Height = (int)Math.Round(34f * scale)
            };

            FlowLayoutPanel pnlLeftTitle = new FlowLayoutPanel
            {
                Dock = DockStyle.Left,
                AutoSize = true,
                WrapContents = false,
                FlowDirection = FlowDirection.LeftToRight,
                BackColor = Color.Transparent
            };

            Label lblName = new Label
            {
                Text = isCurrent ? $"★ {pkg.PackageName} (Đang dùng)" : pkg.PackageName,
                Font = new Font("Segoe UI", 11.5f, FontStyle.Bold),
                ForeColor = isCurrent ? UITheme.PrimaryDark : UITheme.TextDark,
                AutoSize = true,
                Margin = new Padding(0, (int)(2 * scale), (int)(10 * scale), 0),
                UseMnemonic = false
            };

            Label lblBadge = new Label
            {
                Text = isPT ? $"KÈM {pkg.TotalPTSessions} BUỔI PT 1-1" : "TẬP TỰ DO",
                Font = new Font("Segoe UI", 8f, FontStyle.Bold),
                ForeColor = accentColor,
                BackColor = badgeBg,
                AutoSize = true,
                Padding = new Padding((int)(8 * scale), (int)(3 * scale), (int)(8 * scale), (int)(3 * scale)),
                Margin = new Padding(0, (int)(3 * scale), 0, 0),
                UseMnemonic = false
            };

            pnlLeftTitle.Controls.Add(lblName);
            pnlLeftTitle.Controls.Add(lblBadge);

            Label lblPrice = new Label
            {
                Text = $"{pkg.Price:N0} VNĐ",
                Font = new Font("Segoe UI", 12.5f, FontStyle.Bold),
                ForeColor = accentColor,
                Dock = DockStyle.Right,
                AutoSize = true,
                TextAlign = ContentAlignment.MiddleRight,
                UseMnemonic = false
            };

            pnlTop.Controls.Add(pnlLeftTitle);
            pnlTop.Controls.Add(lblPrice);

            // Meta line: Duration + PT info + Description
            string ptSummary = isPT
                ? $"{pkg.TotalPTSessions} buổi kèm 1-1 với PT"
                : "Không kèm PT 1-1";
            Label lblMeta = new Label
            {
                Text = $"Thời hạn: {pkg.Duration} ngày   •   Huấn luyện viên: {ptSummary}",
                Font = UITheme.FontSmallBold,
                ForeColor = UITheme.TextRegular,
                Dock = DockStyle.Top,
                Height = (int)Math.Round(22f * scale),
                UseMnemonic = false
            };

            Label lblDesc = new Label
            {
                Text = string.IsNullOrWhiteSpace(pkg.Description)
                    ? "Gói tập tiêu chuẩn với đầy đủ trang thiết bị hiện đại tại hệ thống Titan Fitness."
                    : pkg.Description,
                Font = UITheme.FontSmall,
                ForeColor = UITheme.TextMuted,
                Dock = DockStyle.Top,
                Height = (int)Math.Round(24f * scale),
                AutoEllipsis = true,
                UseMnemonic = false
            };

            Panel divider = new Panel
            {
                Dock = DockStyle.Top,
                Height = 1,
                BackColor = UITheme.BorderLight,
                Margin = new Padding(0, (int)(4 * scale), 0, (int)(4 * scale))
            };

            // Benefits 2-column grid
            TableLayoutPanel tblBenefits = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 2,
                RowCount = benefitRows,
                Padding = new Padding(0, (int)(6 * scale), 0, 0),
                BackColor = Color.Transparent
            };
            tblBenefits.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50f));
            tblBenefits.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50f));
            for (int r = 0; r < benefitRows; r++)
                tblBenefits.RowStyles.Add(new RowStyle(SizeType.Percent, 100f / benefitRows));

            for (int i = 0; i < benefits.Count; i++)
            {
                Label lblB = new Label
                {
                    Text = "✓  " + benefits[i],
                    Font = UITheme.FontSmall,
                    ForeColor = UITheme.TextDark,
                    Dock = DockStyle.Fill,
                    TextAlign = ContentAlignment.MiddleLeft,
                    AutoEllipsis = true,
                    UseMnemonic = false
                };
                tblBenefits.Controls.Add(lblB, i % 2, i / 2);
            }

            card.Controls.Add(tblBenefits);
            card.Controls.Add(divider);
            card.Controls.Add(lblDesc);
            card.Controls.Add(lblMeta);
            card.Controls.Add(pnlTop);

            return card;
        }

        private static List<string> ParseBenefits(string? raw)
        {
            var list = new List<string>();
            if (!string.IsNullOrWhiteSpace(raw))
            {
                var parts = raw.Split(new[] { ',', ';', '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
                foreach (var p in parts)
                {
                    string clean = p.Trim().TrimStart('✓', '•', '-', '*', '★', ' ').Trim();
                    if (!string.IsNullOrEmpty(clean)) list.Add(clean);
                }
            }

            if (list.Count == 0)
            {
                list.Add("Tập luyện toàn hệ thống Titan Fitness Club");
                list.Add("Sử dụng Smart Locker & khu vực phòng tắm tiêu chuẩn");
            }
            return list;
        }
    }
}
