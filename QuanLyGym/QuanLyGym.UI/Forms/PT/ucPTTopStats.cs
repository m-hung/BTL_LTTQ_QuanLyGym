using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Windows.Forms;
using QuanLyGym.BLL.DTOs.PT;

namespace QuanLyGym.UI.Forms.PT
{
    public partial class ucPTTopStats : UserControl
    {
        private PTWeekTopStatsDto _stats = new PTWeekTopStatsDto
        {
            WeekMonday = GetMondayOfWeek(DateTime.Today)
        };

        public ucPTTopStats()
        {
            InitializeComponent();
            this.DoubleBuffered = true;
            this.ResizeRedraw = true;
            this.BackColor = PTUITheme.BgDark;
            this.Height = 148;
        }

        private static DateTime GetMondayOfWeek(DateTime date)
        {
            int diff = (7 + (date.DayOfWeek - DayOfWeek.Monday)) % 7;
            return date.Date.AddDays(-diff);
        }

        public void SetStats(PTWeekTopStatsDto stats)
        {
            _stats = stats ?? new PTWeekTopStatsDto { WeekMonday = GetMondayOfWeek(DateTime.Today) };
            this.Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            int totalWidth = this.ClientSize.Width;
            int pad = totalWidth < 1100 ? 14 : 20;
            int gap = totalWidth < 1100 ? 10 : 14;
            int availableWidth = totalWidth - (pad * 2) - (gap * 3);
            int cardWidth = Math.Max(100, availableWidth / 4);
            int cardHeight = 132;
            int y = 8;

            DateTime baseMonday = _stats.WeekMonday == default ? GetMondayOfWeek(DateTime.Today) : _stats.WeekMonday.Date;
            DateTime baseSunday = baseMonday.AddDays(6);
            int weekNumber = ISOWeek.GetWeekOfYear(baseMonday);
            string weekRangeText = $"Tuần {weekNumber} ({baseMonday:dd/MM} - {baseSunday:dd/MM})";

            // Card 1: Ca trực cố định (từ Staffs.WorkShift)
            DrawStatCard(g, new Rectangle(pad, y, cardWidth, cardHeight),
                title: "CA TRỰC CỐ ĐỊNH",
                mainValue: string.IsNullOrWhiteSpace(_stats.WorkShiftTitle) ? "Ca Sáng" : _stats.WorkShiftTitle,
                subUnit: "",
                subText: string.IsNullOrWhiteSpace(_stats.WorkShiftTime) ? "08:00 – 16:00" : _stats.WorkShiftTime,
                subColor: PTUITheme.PrimaryLime);

            // Card 2: Ca tập hôm nay
            int x2 = pad + cardWidth + gap;
            string card2Sub = _stats.TodayTotal == 0
                ? "Hôm nay chưa có lịch 1-1"
                : $"Đã hoàn thành {_stats.TodayCompleted} buổi";
            DrawStatCard(g, new Rectangle(x2, y, cardWidth, cardHeight),
                title: "CA TẬP HÔM NAY",
                mainValue: _stats.TodayTotal.ToString(),
                subUnit: _stats.TodayTotal > 0 ? $"({_stats.TodayCompleted} xong)" : "ca",
                subText: card2Sub,
                subColor: PTUITheme.TextMuted);

            // Card 3: Ca tập theo tuần
            int x3 = x2 + cardWidth + gap;
            DrawStatCard(g, new Rectangle(x3, y, cardWidth, cardHeight),
                title: "CA TẬP THEO TUẦN",
                mainValue: _stats.WeekSessionCount.ToString(),
                subUnit: "ca",
                subText: weekRangeText,
                subColor: PTUITheme.TextMuted);

            // Card 4: Tổng thời gian dạy trong tuần
            int x4 = x3 + cardWidth + gap;
            DrawStatCard(g, new Rectangle(x4, y, cardWidth, cardHeight),
                title: "TỔNG THỜI GIAN DẠY",
                mainValue: _stats.WeekTotalHours.ToString("0.0"),
                subUnit: "h",
                subText: "Mục tiêu: 32h / tuần",
                subColor: PTUITheme.TextMuted);
        }

        private void DrawStatCard(Graphics g, Rectangle bounds, string title, string mainValue, string subUnit, string subText, Color subColor)
        {
            PTUITheme.DrawCard(g, bounds, radius: 12);

            int innerPad = bounds.Width < 190 ? 12 : 16;
            int contentW = Math.Max(60, bounds.Width - (innerPad * 2));

            int titleY = bounds.Y + 14;
            Rectangle titleRect = new Rectangle(bounds.X + innerPad, titleY, contentW, 20);
            Font titleFont = bounds.Width < 190 ? PTUITheme.FontSmall : PTUITheme.FontSmallBold;
            TextRenderer.DrawText(g, title, titleFont, titleRect, PTUITheme.TextMuted,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);

            // Tự động co cỡ font của mainValue (+ subUnit) để hiển thị ĐẦY ĐỦ 100%, không bị cắt "..." hay cắt đuôi chữ g/y
            int valY = bounds.Y + 37;
            float[] candidateSizes = { 20f, 18f, 16f, 14f, 12.5f };
            float chosenSize = 12.5f;
            Size valSize = Size.Empty;

            int unitReserve = string.IsNullOrEmpty(subUnit)
                ? 0
                : TextRenderer.MeasureText(g, subUnit, PTUITheme.FontRegular, Size.Empty, TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix).Width + 8;

            foreach (float sz in candidateSizes)
            {
                using var probeFont = new Font("Segoe UI", sz, FontStyle.Bold);
                var measured = TextRenderer.MeasureText(g, mainValue, probeFont, Size.Empty, TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
                valSize = measured;
                if (measured.Width + unitReserve <= contentW)
                {
                    chosenSize = sz;
                    break;
                }
            }

            using Font valFont = new Font("Segoe UI", chosenSize, FontStyle.Bold);
            Rectangle valRect = new Rectangle(bounds.X + innerPad, valY, contentW, 52);
            TextRenderer.DrawText(g, mainValue, valFont, valRect, PTUITheme.TextWhite,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.NoClipping);

            if (!string.IsNullOrEmpty(subUnit))
            {
                int unitX = bounds.X + innerPad + valSize.Width + 6;
                int unitW = bounds.Right - innerPad - unitX;
                if (unitW > 16)
                {
                    using var unitFont = new Font("Segoe UI", chosenSize < 16f ? 8.5f : 9.5f, FontStyle.Regular);
                    Rectangle unitRect = new Rectangle(unitX, valY + 15, unitW, 24);
                    TextRenderer.DrawText(g, subUnit, unitFont, unitRect, PTUITheme.TextMuted,
                        TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
                }
            }

            // Dòng phụ bên dưới: co font nhẹ khi thẻ hẹp để hiện đầy đủ ngày/giờ
            int subY = bounds.Y + 98;
            using Font subFont = new Font("Segoe UI", bounds.Width < 200 ? 7.75f : 8.5f, FontStyle.Regular);
            Rectangle subRect = new Rectangle(bounds.X + innerPad, subY, contentW, 22);
            TextRenderer.DrawText(g, subText, subFont, subRect, subColor,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
        }
    }
}
