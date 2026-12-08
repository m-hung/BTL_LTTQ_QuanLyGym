using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;
using QuanLyGym.BLL.DTOs.PT;
using QuanLyGym.BLL.Services.PT;

namespace QuanLyGym.UI.Forms.PT
{
    public partial class ucLichTap : UserControl
    {
        public class Session1On1
        {
            public int ScheduleID { get; set; }
            public int MemberID { get; set; }
            public DateTime TrainingDate { get; set; }
            public int DayIndex { get; set; } // 1: Thứ 2 .. 7: Chủ Nhật
            public int SlotIndex { get; set; } // 0: 07:00, 1: 09:00, 2: 14:00, 3: 17:00
            public string MemberInitials { get; set; } = "";
            public string MemberName { get; set; } = "";
            public string MemberCode { get; set; } = "";
            public string ProgressText { get; set; } = "";
            public TimeSpan StartTime { get; set; }
            public TimeSpan EndTime { get; set; }
            public string TimeText => $"{StartTime:hh\\:mm} – {EndTime:hh\\:mm}";
            public string DayName { get; set; } = "";
            public string Location { get; set; } = "";
            public string TrainingType { get; set; } = "";
            public string Note { get; set; } = "";
            public string[] Exercises { get; set; } = Array.Empty<string>();
            public bool IsToday { get; set; }
            public bool IsUrgent { get; set; }
            public bool IsCompleted { get; set; }
            public bool IsPending { get; set; }
            public string StatusBadge { get; set; } = "ĐÃ ĐẶT";
        }

        private readonly PTScheduleService _scheduleService = new PTScheduleService();
        private readonly int _ptId;

        private List<Session1On1> _currentWeekSessions = new List<Session1On1>();
        private PTWeekTopStatsDto _currentTopStats = new PTWeekTopStatsDto();
        private Session1On1? _selectedSession;
        private Session1On1? _hoveredSession;

        private bool _isDayView = false;
        private int _currentWeekOffset = 0; // 0 = Tuần hiện tại thực tế (DateTime.Today)

        private readonly Dictionary<Rectangle, Session1On1> _weekSessionRects = new Dictionary<Rectangle, Session1On1>();
        private readonly Dictionary<Rectangle, Session1On1?> _daySessionRects = new Dictionary<Rectangle, Session1On1?>();

        public ucLichTap() : this(1)
        {
        }

        public ucLichTap(int ptId)
        {
            _ptId = ptId > 0 ? ptId : 1;
            InitializeComponent();
            this.DoubleBuffered = true;
            this.ResizeRedraw = true;
            this.BackColor = PTUITheme.BgDark;

            SetupCalendarHeader();
            SetupScheduleGrid();
            SetupRightPanel();
            RefreshData();

            PTPortalSync.DataChanged += OnSharedDataChanged;
            this.Disposed += (s, e) => PTPortalSync.DataChanged -= OnSharedDataChanged;

            pnlContent.Resize += (s, e) => UpdateResponsiveLayout();
            this.Load += (s, e) => UpdateResponsiveLayout();
        }

        private void OnSharedDataChanged()
        {
            if (IsDisposed) return;
            if (InvokeRequired)
            {
                BeginInvoke(new Action(RefreshData));
                return;
            }
            RefreshData();
        }

        private static DateTime GetMondayOfWeek(DateTime date)
        {
            int diff = (7 + (date.DayOfWeek - DayOfWeek.Monday)) % 7;
            return date.Date.AddDays(-diff);
        }

        private DateTime GetCurrentWeekMonday()
        {
            return GetMondayOfWeek(DateTime.Today).AddDays(_currentWeekOffset * 7);
        }

        private static int GetDayIndex(DateTime date)
        {
            return date.DayOfWeek == DayOfWeek.Sunday ? 7 : (int)date.DayOfWeek;
        }

        private static string GetVietnameseDayName(DateTime date)
        {
            return date.DayOfWeek switch
            {
                DayOfWeek.Monday => "Thứ 2",
                DayOfWeek.Tuesday => "Thứ 3",
                DayOfWeek.Wednesday => "Thứ 4",
                DayOfWeek.Thursday => "Thứ 5",
                DayOfWeek.Friday => "Thứ 6",
                DayOfWeek.Saturday => "Thứ 7",
                _ => "Chủ Nhật"
            };
        }

        private static int MapStartTimeToSlotIndex(TimeSpan startTime)
        {
            if (startTime < new TimeSpan(9, 0, 0)) return 0;   // Sáng sớm (07:00 – 08:59)
            if (startTime < new TimeSpan(13, 0, 0)) return 1;  // Sáng muộn (09:00 – 12:59)
            if (startTime < new TimeSpan(16, 30, 0)) return 2; // Chiều (13:00 – 16:29)
            return 3;                                          // Tối (16:30 trở đi)
        }

        public void RefreshData()
        {
            int? prevSelectedId = _selectedSession?.ScheduleID;

            DateTime monday = GetCurrentWeekMonday();
            LayoutCalendarHeaderControls();

            // Tải KPI thực tế từ DB
            _currentTopStats = _scheduleService.GetTopStats(_ptId, monday);
            topStats?.SetStats(_currentTopStats);

            // Tải danh sách lịch trong tuần từ DB
            var dtos = _scheduleService.GetWeekSchedules(_ptId, monday);
            DateTime now = DateTime.Now;

            _currentWeekSessions = dtos.Select(d =>
            {
                DateTime sStart = d.TrainingDate.Date + d.StartTime;
                DateTime sEnd = d.TrainingDate.Date + d.EndTime;
                bool isToday = d.TrainingDate.Date == DateTime.Today;

                string badge;
                bool isUrgent = false;
                if (d.IsCompleted)
                {
                    badge = "HOÀN THÀNH";
                }
                else if (d.IsPending)
                {
                    badge = "CHỜ DUYỆT";
                    isUrgent = true;
                }
                else if (now >= sStart && now <= sEnd)
                {
                    badge = "ĐANG TẬP";
                    isUrgent = true;
                }
                else if (isToday && sStart > now && (sStart - now).TotalMinutes <= 90)
                {
                    badge = "SẮP TỚI GIỜ";
                    isUrgent = true;
                }
                else if (isToday)
                {
                    badge = "HÔM NAY";
                }
                else if (sEnd < now)
                {
                    badge = "CHƯA ĐIỂM DANH";
                }
                else
                {
                    badge = "ĐÃ DUYỆT";
                }

                var exLines = new List<string> { $"• Nội dung: {d.TrainingType}" };
                if (!string.IsNullOrWhiteSpace(d.Note))
                {
                    exLines.Add($"• Ghi chú: {d.Note}");
                }
                else
                {
                    exLines.Add("• Ghi chú: Chưa có ghi chú thêm cho buổi tập này.");
                }
                if (!string.IsNullOrWhiteSpace(d.Phone))
                {
                    exLines.Add($"• Liên hệ HV: {d.Phone}");
                }

                return new Session1On1
                {
                    ScheduleID = d.ScheduleID,
                    MemberID = d.MemberID,
                    TrainingDate = d.TrainingDate.Date,
                    DayIndex = GetDayIndex(d.TrainingDate),
                    SlotIndex = MapStartTimeToSlotIndex(d.StartTime),
                    MemberInitials = d.MemberInitials,
                    MemberName = d.MemberName,
                    MemberCode = d.MemberCode,
                    ProgressText = d.ProgressText,
                    StartTime = d.StartTime,
                    EndTime = d.EndTime,
                    DayName = GetVietnameseDayName(d.TrainingDate),
                    Location = d.RoomName,
                    TrainingType = d.TrainingType,
                    Note = d.Note,
                    Exercises = exLines.ToArray(),
                    IsToday = isToday,
                    IsUrgent = isUrgent,
                    IsCompleted = d.IsCompleted,
                    IsPending = d.IsPending,
                    StatusBadge = badge
                };
            }).ToList();

            // Giữ lại buổi tập đang chọn nếu vẫn nằm trong tuần, nếu không chọn buổi phù hợp nhất
            _selectedSession = prevSelectedId.HasValue
                ? _currentWeekSessions.FirstOrDefault(s => s.ScheduleID == prevSelectedId.Value)
                : null;

            if (_selectedSession == null)
            {
                _selectedSession = _currentWeekSessions.FirstOrDefault(s => s.IsToday && !s.IsCompleted)
                    ?? _currentWeekSessions.FirstOrDefault(s => s.IsToday)
                    ?? _currentWeekSessions.FirstOrDefault(s => !s.IsCompleted)
                    ?? _currentWeekSessions.FirstOrDefault();
            }

            UpdateTodaySessionsButtons();
            pnlScheduleGrid.Invalidate();
            pnlRightDetails.Invalidate();
        }

        private void UpdateResponsiveLayout()
        {
            int totalW = pnlContent.ClientSize.Width;
            if (totalW <= 0) return;

            int rightW = totalW >= 1280 ? 375 : (totalW >= 1020 ? 345 : 310);
            if (pnlRightContainer.Width != rightW)
            {
                pnlRightContainer.Width = rightW;
            }
            LayoutCalendarHeaderControls();
        }

        private void LayoutCalendarHeaderControls()
        {
            if (pnlCalendarHeader == null || lblWeekRange == null) return;
            int headerW = pnlCalendarHeader.ClientSize.Width;
            if (headerW <= 0) return;

            btnDayView.Location = new Point(headerW - btnDayView.Width, 8);
            btnWeekView.Location = new Point(btnDayView.Left - btnWeekView.Width - 6, 8);

            DateTime monday = GetCurrentWeekMonday();
            DateTime sunday = monday.AddDays(6);
            int weekNumber = ISOWeek.GetWeekOfYear(monday);

            string fullText = $"{monday:dd/MM/yyyy} – {sunday:dd/MM/yyyy} (Tuần {weekNumber})";
            string compactText = $"{monday:dd/MM} – {sunday:dd/MM/yy} (T{weekNumber})";

            int maxLabelSpace = btnWeekView.Left - btnPrevWeek.Right - btnNextWeek.Width - 28;
            lblWeekRange.Text = maxLabelSpace < 235 ? compactText : fullText;
            lblWeekRange.Location = new Point(btnPrevWeek.Right + 10, 14);
            btnNextWeek.Location = new Point(Math.Min(lblWeekRange.Right + 10, btnWeekView.Left - btnNextWeek.Width - 10), 8);
        }

        private void SetupCalendarHeader()
        {
            btnWeekView.Click += (s, e) => SwitchCalendarView(false);
            btnDayView.Click += (s, e) => SwitchCalendarView(true);
            btnPrevWeek.Click += (s, e) => NavigateWeek(-1);
            btnNextWeek.Click += (s, e) => NavigateWeek(1);
            pnlCalendarHeader.Resize += (s, e) => LayoutCalendarHeaderControls();
        }

        private void SwitchCalendarView(bool isDayView)
        {
            _isDayView = isDayView;

            if (!_isDayView)
            {
                btnWeekView.BackColor = Color.FromArgb(34, 45, 22);
                btnWeekView.ForeColor = PTUITheme.PrimaryLime;
                btnWeekView.Font = PTUITheme.FontBold;
                btnWeekView.FlatAppearance.BorderColor = PTUITheme.PrimaryLime;

                btnDayView.BackColor = Color.FromArgb(22, 25, 34);
                btnDayView.ForeColor = PTUITheme.TextMuted;
                btnDayView.Font = PTUITheme.FontRegular;
                btnDayView.FlatAppearance.BorderColor = Color.FromArgb(45, 50, 65);
            }
            else
            {
                btnDayView.BackColor = Color.FromArgb(34, 45, 22);
                btnDayView.ForeColor = PTUITheme.PrimaryLime;
                btnDayView.Font = PTUITheme.FontBold;
                btnDayView.FlatAppearance.BorderColor = PTUITheme.PrimaryLime;

                btnWeekView.BackColor = Color.FromArgb(22, 25, 34);
                btnWeekView.ForeColor = PTUITheme.TextMuted;
                btnWeekView.Font = PTUITheme.FontRegular;
                btnWeekView.FlatAppearance.BorderColor = Color.FromArgb(45, 50, 65);
            }

            pnlScheduleGrid.Invalidate();
        }

        private void NavigateWeek(int direction)
        {
            _currentWeekOffset += direction;
            _selectedSession = null;
            RefreshData();
        }

        private void SetupScheduleGrid()
        {
            try
            {
                typeof(Control).InvokeMember("DoubleBuffered",
                    System.Reflection.BindingFlags.SetProperty | System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic,
                    null, pnlScheduleGrid, new object[] { true });

                typeof(Control).InvokeMember("DoubleBuffered",
                    System.Reflection.BindingFlags.SetProperty | System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic,
                    null, pnlRightDetails, new object[] { true });
            }
            catch { }

            pnlScheduleGrid.Paint += PnlScheduleGrid_Paint;
            pnlScheduleGrid.Resize += (s, e) => pnlScheduleGrid.Invalidate();
            pnlScheduleGrid.MouseMove += PnlScheduleGrid_MouseMove;
            pnlScheduleGrid.MouseLeave += (s, e) =>
            {
                if (_hoveredSession != null)
                {
                    _hoveredSession = null;
                    pnlScheduleGrid.Invalidate();
                }
            };
            pnlScheduleGrid.MouseClick += PnlScheduleGrid_MouseClick;
        }

        private void PnlScheduleGrid_MouseMove(object? sender, MouseEventArgs e)
        {
            Session1On1? hovered = null;

            if (!_isDayView)
            {
                foreach (var kvp in _weekSessionRects)
                {
                    if (kvp.Key.Contains(e.Location))
                    {
                        hovered = kvp.Value;
                        break;
                    }
                }
            }
            else
            {
                foreach (var kvp in _daySessionRects)
                {
                    if (kvp.Key.Contains(e.Location) && kvp.Value != null)
                    {
                        hovered = kvp.Value;
                        break;
                    }
                }
            }

            if (hovered != _hoveredSession)
            {
                _hoveredSession = hovered;
                pnlScheduleGrid.Cursor = hovered != null ? Cursors.Hand : Cursors.Default;
                pnlScheduleGrid.Invalidate();
            }
        }

        private void PnlScheduleGrid_MouseClick(object? sender, MouseEventArgs e)
        {
            Session1On1? clickedSession = null;

            if (!_isDayView)
            {
                foreach (var kvp in _weekSessionRects)
                {
                    if (kvp.Key.Contains(e.Location))
                    {
                        clickedSession = kvp.Value;
                        break;
                    }
                }
            }
            else
            {
                foreach (var kvp in _daySessionRects)
                {
                    if (kvp.Key.Contains(e.Location) && kvp.Value != null)
                    {
                        clickedSession = kvp.Value;
                        break;
                    }
                }
            }

            if (clickedSession != null)
            {
                _selectedSession = clickedSession;
                pnlScheduleGrid.Invalidate();
                pnlRightDetails.Invalidate();
                UpdateTodaySessionsButtons();
            }
        }

        private void PnlScheduleGrid_Paint(object? sender, PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            Rectangle rect = pnlScheduleGrid.ClientRectangle;
            PTUITheme.DrawCard(g, new Rectangle(rect.X, rect.Y, rect.Width - 1, rect.Height - 1), radius: 12);

            if (_isDayView) PaintDayView(g, rect);
            else PaintWeekView(g, rect);
        }

        private void PaintWeekView(Graphics g, Rectangle rect)
        {
            _weekSessionRects.Clear();

            DateTime monday = GetCurrentWeekMonday();
            string[] headers = new string[8]; // Khung Giờ + Thứ 2..CN
            headers[0] = rect.Width < 680 ? "Giờ" : "Khung Giờ";
            for (int d = 0; d < 7; d++)
            {
                DateTime dayDate = monday.AddDays(d);
                string shortDay = d == 6 ? "CN" : $"T{d + 2}";
                string fullDay = d == 6 ? "CN" : $"Thứ {d + 2}";
                headers[d + 1] = rect.Width < 720
                    ? $"{shortDay} ({dayDate.Day:D2})"
                    : $"{fullDay} ({dayDate.Day:D2})";
            }

            int colCount = headers.Length;
            int timeColWidth = rect.Width < 680 ? 78 : 96;
            int availableDayWidth = rect.Width - timeColWidth - 28;
            int dayColWidth = Math.Max(46, availableDayWidth / (colCount - 1));

            int headerY = 14;
            int headerHeight = 36;
            int tableLeft = 14;
            int tableRight = tableLeft + timeColWidth + (colCount - 1) * dayColWidth;
            int tableBottom = rect.Height - 16;

            Rectangle headerBg = new Rectangle(tableLeft, headerY, tableRight - tableLeft, headerHeight);
            using (SolidBrush bHdr = new SolidBrush(Color.FromArgb(20, 24, 33)))
            {
                PTUITheme.FillRoundedRectangle(g, bHdr, headerBg, 6);
            }

            for (int i = 0; i < colCount; i++)
            {
                int colX = (i == 0) ? tableLeft : tableLeft + timeColWidth + (i - 1) * dayColWidth;
                int w = (i == 0) ? timeColWidth : dayColWidth;
                Rectangle headerCell = new Rectangle(colX, headerY, w, headerHeight);

                bool isTodayCol = i > 0 && monday.AddDays(i - 1).Date == DateTime.Today;
                if (isTodayCol)
                {
                    Rectangle todayBadge = new Rectangle(colX + 2, headerY + 4, w - 4, headerHeight - 8);
                    PTUITheme.DrawBadge(g, headers[i], todayBadge, PTUITheme.LimeDark, PTUITheme.PrimaryLime,
                        w < 68 ? new Font("Segoe UI", 7.25f, FontStyle.Bold) : PTUITheme.FontSmallBold, 6);
                }
                else
                {
                    Font hFont = (w < 68) ? new Font("Segoe UI", 7.25f, FontStyle.Regular) : PTUITheme.FontSmall;
                    TextRenderer.DrawText(g, headers[i], (i == 0) ? PTUITheme.FontSmallBold : hFont, headerCell,
                        (i == 0) ? PTUITheme.TextWhite : PTUITheme.TextMuted,
                        TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
                }

                if (i > 0)
                {
                    using (Pen pDiv = new Pen(Color.FromArgb(32, 37, 50), 1))
                    {
                        g.DrawLine(pDiv, colX, headerY, colX, tableBottom);
                    }
                }
            }

            string[] timeSlots = { "Sáng sớm\n(< 09:00)", "Buổi sáng\n(09:00–13:00)", "Buổi chiều\n(13:00–16:30)", "Buổi tối\n(≥ 16:30)" };
            int startRowY = headerY + headerHeight;
            int rowHeight = Math.Max(56, (tableBottom - startRowY) / timeSlots.Length);

            for (int r = 0; r < timeSlots.Length; r++)
            {
                int rowY = startRowY + r * rowHeight;

                using (Pen borderPen = new Pen(Color.FromArgb(32, 37, 50), 1))
                {
                    g.DrawLine(borderPen, tableLeft, rowY, tableRight, rowY);
                }

                Rectangle timeCell = new Rectangle(tableLeft + 4, rowY, timeColWidth - 8, rowHeight);
                Font slotFont = timeColWidth < 90 ? new Font("Segoe UI", 7.25f, FontStyle.Regular) : PTUITheme.FontSmall;
                TextRenderer.DrawText(g, timeSlots[r], slotFont, timeCell, PTUITheme.TextMuted,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);

                // Nhóm theo từng ô (DayIndex, SlotIndex) để không bị vẽ chồng nếu có 2 ca cùng khung
                var cellGroups = _currentWeekSessions
                    .Where(s => s.SlotIndex == r)
                    .GroupBy(s => s.DayIndex);

                foreach (var grp in cellGroups)
                {
                    var items = grp.OrderBy(s => s.StartTime).ToList();
                    Rectangle fullCell = GetCellRect(grp.Key, rowY, tableLeft, timeColWidth, dayColWidth, rowHeight);

                    int subH = (fullCell.Height - (items.Count - 1) * 3) / items.Count;
                    for (int k = 0; k < items.Count; k++)
                    {
                        var session = items[k];
                        Rectangle subRect = new Rectangle(fullCell.X, fullCell.Y + k * (subH + 3), fullCell.Width, subH);
                        _weekSessionRects[subRect] = session;

                        DrawScheduleCard(g, subRect, session, _selectedSession == session, _hoveredSession == session);
                    }
                }
            }

            using (Pen borderPen = new Pen(Color.FromArgb(32, 37, 50), 1))
            {
                g.DrawLine(borderPen, tableLeft, tableBottom, tableRight, tableBottom);
            }
        }

        private void PaintDayView(Graphics g, Rectangle rect)
        {
            _daySessionRects.Clear();

            int pad = 20;
            DateTime monday = GetCurrentWeekMonday();
            DateTime targetDay = _selectedSession != null
                ? _selectedSession.TrainingDate.Date
                : (_currentWeekOffset == 0 ? DateTime.Today : monday);

            string dayDesc = targetDay.Date == DateTime.Today
                ? " (HÔM NAY)"
                : $" (TUẦN {ISOWeek.GetWeekOfYear(monday)})";

            Rectangle dayHeaderRect = new Rectangle(pad, 16, rect.Width - (pad * 2), 48);
            PTUITheme.DrawCard(g, dayHeaderRect, radius: 8, customBg: Color.FromArgb(22, 26, 38), customBorder: Color.FromArgb(42, 52, 74));

            TextRenderer.DrawText(g, $"LỊCH HUẤN LUYỆN NGÀY: {GetVietnameseDayName(targetDay).ToUpper()}, {targetDay:dd/MM/yyyy}{dayDesc}",
                PTUITheme.FontBold,
                new Rectangle(dayHeaderRect.X + 16, dayHeaderRect.Y + 6, dayHeaderRect.Width - 32, 20),
                PTUITheme.PrimaryLime,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);

            TextRenderer.DrawText(g, $"Ca trực: {_currentTopStats.WorkShiftTitle} ({_currentTopStats.WorkShiftTime}). Bấm vào ca tập để xem chi tiết bên phải.",
                PTUITheme.FontSmall,
                new Rectangle(dayHeaderRect.X + 16, dayHeaderRect.Y + 26, dayHeaderRect.Width - 32, 18),
                PTUITheme.TextMuted,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);

            var daySessions = _currentWeekSessions
                .Where(s => s.TrainingDate.Date == targetDay.Date)
                .OrderBy(s => s.StartTime)
                .ToList();

            int startY = 76;
            if (daySessions.Count == 0)
            {
                Rectangle emptyRect = new Rectangle(pad, startY, rect.Width - (pad * 2), 110);
                PTUITheme.DrawCard(g, emptyRect, radius: 10, customBg: Color.FromArgb(18, 20, 28), customBorder: Color.FromArgb(35, 42, 56));
                TextRenderer.DrawText(g, "Không có ca huấn luyện 1-1 nào trong ngày này. Bạn đang rảnh và sẵn sàng nhận lịch mới.",
                    PTUITheme.FontRegular, emptyRect, PTUITheme.TextMuted,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
                return;
            }

            int cardH = Math.Min(82, Math.Max(66, (rect.Height - startY - 20 - (daySessions.Count - 1) * 10) / daySessions.Count));
            for (int i = 0; i < daySessions.Count; i++)
            {
                var session = daySessions[i];
                int curY = startY + i * (cardH + 10);
                if (curY + cardH > rect.Height - 10) break;

                Rectangle cardRect = new Rectangle(pad, curY, rect.Width - (pad * 2), cardH);
                _daySessionRects[cardRect] = session;

                bool isSelected = _selectedSession == session;
                bool isHovered = _hoveredSession == session;

                Color cardBg = isSelected ? Color.FromArgb(36, 46, 24) : (isHovered ? Color.FromArgb(28, 36, 48) : Color.FromArgb(22, 26, 36));
                Color cardBorder = isSelected ? PTUITheme.PrimaryLime : (isHovered ? Color.FromArgb(140, 180, 50) : Color.FromArgb(45, 55, 75));
                PTUITheme.DrawCard(g, cardRect, radius: 10, customBg: cardBg, customBorder: cardBorder);

                Rectangle timeBadge = new Rectangle(cardRect.X + 14, cardRect.Y + (cardRect.Height - 28) / 2, 108, 28);
                PTUITheme.DrawBadge(g, session.TimeText, timeBadge, Color.FromArgb(32, 40, 56), PTUITheme.PrimaryLime, PTUITheme.FontSmallBold, 6);

                Rectangle avRect = new Rectangle(timeBadge.Right + 14, cardRect.Y + (cardRect.Height - 36) / 2, 36, 36);
                using (SolidBrush bAv = new SolidBrush(PTUITheme.PrimaryLime))
                    g.FillEllipse(bAv, avRect);
                TextRenderer.DrawText(g, session.MemberInitials, PTUITheme.FontBold, avRect, Color.Black,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);

                int textLeft = avRect.Right + 12;
                int textW = Math.Max(100, cardRect.Right - 140 - textLeft);
                TextRenderer.DrawText(g, $"{session.MemberName} ({session.MemberCode})  •  {session.TrainingType}",
                    PTUITheme.FontBold, new Rectangle(textLeft, cardRect.Y + 12, textW, 22), PTUITheme.TextWhite,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);

                TextRenderer.DrawText(g, $"{session.Location}  •  {session.ProgressText}",
                    PTUITheme.FontSmall, new Rectangle(textLeft, cardRect.Y + 34, textW, 20), PTUITheme.TextMuted,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);

                Rectangle stRect = new Rectangle(cardRect.Right - 130, cardRect.Y + (cardRect.Height - 26) / 2, 116, 26);
                Color stBg = session.IsPending ? Color.FromArgb(52, 38, 18) : (session.IsUrgent ? PTUITheme.LimeDark : Color.FromArgb(32, 40, 56));
                Color stFg = session.IsPending ? Color.FromArgb(250, 204, 21) : (session.IsCompleted ? PTUITheme.PrimaryLime : PTUITheme.Cyan);
                PTUITheme.DrawBadge(g, session.StatusBadge, stRect, stBg, stFg, PTUITheme.FontSmallBold, 6);
            }
        }

        private Rectangle GetCellRect(int dayIndex, int rowY, int tableLeft, int timeColWidth, int dayColWidth, int rowHeight)
        {
            int x = tableLeft + timeColWidth + (dayIndex - 1) * dayColWidth + 3;
            int w = dayColWidth - 6;
            int y = rowY + 4;
            int h = rowHeight - 8;
            return new Rectangle(x, y, w, h);
        }

        private void DrawScheduleCard(Graphics g, Rectangle rect, Session1On1 session, bool isSelected, bool isHovered)
        {
            Color bg;
            Color border;
            Color fg;

            if (session.IsPending)
            {
                bg = isSelected ? Color.FromArgb(58, 46, 20) : Color.FromArgb(38, 32, 20);
                border = isSelected ? Color.FromArgb(250, 204, 21) : Color.FromArgb(145, 110, 35);
                fg = Color.FromArgb(250, 204, 21);
            }
            else if (session.IsCompleted)
            {
                bg = isSelected ? Color.FromArgb(38, 52, 32) : Color.FromArgb(24, 30, 26);
                border = isSelected ? PTUITheme.PrimaryLime : Color.FromArgb(54, 72, 54);
                fg = Color.FromArgb(165, 220, 120);
            }
            else
            {
                bg = isSelected ? Color.FromArgb(45, 60, 26) : (isHovered ? Color.FromArgb(35, 45, 30) : Color.FromArgb(26, 33, 25));
                border = isSelected ? PTUITheme.PrimaryLime : (isHovered ? Color.FromArgb(160, 210, 40) : Color.FromArgb(60, 80, 36));
                fg = PTUITheme.PrimaryLime;
            }

            using (SolidBrush b = new SolidBrush(bg))
                PTUITheme.FillRoundedRectangle(g, b, rect, 6);
            using (Pen p = new Pen(border, isSelected ? 2f : 1f))
                PTUITheme.DrawRoundedRectangle(g, p, rect, 6);

            Font nameFont = rect.Width < 78 ? new Font("Segoe UI", 7.25f, FontStyle.Bold) : PTUITheme.FontSmallBold;
            Font timeFont = rect.Width < 78 ? new Font("Segoe UI", 6.75f, FontStyle.Regular) : PTUITheme.FontSmall;

            Rectangle topText = new Rectangle(rect.X + 2, rect.Y + 3, rect.Width - 4, Math.Max(14, rect.Height / 2));
            TextRenderer.DrawText(g, session.MemberName, nameFont, topText, fg,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);

            if (rect.Height >= 34)
            {
                string displayTime = rect.Width < 80 ? session.TimeText.Replace(" – ", "-") : session.TimeText;
                Rectangle btmText = new Rectangle(rect.X + 2, rect.Y + rect.Height / 2, rect.Width - 4, rect.Height / 2 - 2);
                TextRenderer.DrawText(g, displayTime, timeFont, btmText, isSelected ? Color.White : PTUITheme.TextMuted,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.Top | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
            }
        }

        private void SetupRightPanel()
        {
            pnlRightDetails.Paint += PnlRightDetails_Paint;
            pnlRightDetails.Resize += (s, e) =>
            {
                RelayoutRightDetailsControls();
                pnlRightDetails.Invalidate();
            };

            pnlTodaySessionButtons.FlowDirection = FlowDirection.TopDown;
            pnlTodaySessionButtons.WrapContents = false;
            pnlTodaySessionButtons.AutoScroll = true;
            pnlTodaySessionButtons.BackColor = Color.FromArgb(20, 23, 30);
            pnlTodaySessionButtons.Resize += (s, e) => ResizeSessionListButtons();
        }

        private void ResizeSessionListButtons()
        {
            if (pnlTodaySessionButtons == null) return;
            int totalItemsH = 0;
            foreach (Control c in pnlTodaySessionButtons.Controls)
                totalItemsH += c.Height + c.Margin.Vertical;

            bool needsVScroll = totalItemsH > pnlTodaySessionButtons.ClientSize.Height;
            int itemW = Math.Max(140, pnlTodaySessionButtons.ClientSize.Width - (needsVScroll ? 4 : 2));
            foreach (Control c in pnlTodaySessionButtons.Controls)
            {
                if (c.Width != itemW)
                    c.Width = itemW;
            }
        }

        private void RelayoutRightDetailsControls()
        {
            int w = pnlRightDetails.ClientSize.Width;
            int h = pnlRightDetails.ClientSize.Height;
            int pad = 14;
            int innerW = Math.Max(180, w - (pad * 2));

            // Co gọn phần trên để danh sách ca tập phía dưới luôn có nhiều không gian hiển thị ở mọi kích thước cửa sổ
            btnCheckIn.Location = new Point(pad, 278);
            btnCheckIn.Size = new Size(innerW, 36);

            int subBtnW = (innerW - 8) / 2;
            btnEditSchedule.Location = new Point(pad, 320);
            btnEditSchedule.Size = new Size(subBtnW, 34);

            btnCancelSchedule.Location = new Point(pad + subBtnW + 8, 320);
            btnCancelSchedule.Size = new Size(innerW - subBtnW - 8, 34);

            lblTodaySessionsHeader.Location = new Point(pad, 364);
            lblTodaySessionsHeader.Size = new Size(innerW, 18);
            lblTodaySessionsHeader.AutoEllipsis = true;

            int listTop = 386;
            pnlTodaySessionButtons.Location = new Point(pad, listTop);
            pnlTodaySessionButtons.Size = new Size(innerW, Math.Max(60, h - listTop - 12));
            ResizeSessionListButtons();
        }

        private void UpdateTodaySessionsButtons()
        {
            pnlTodaySessionButtons.Controls.Clear();
            pnlTodaySessionButtons.SuspendLayout();
            pnlTodaySessionButtons.HorizontalScroll.Enabled = false;
            pnlTodaySessionButtons.HorizontalScroll.Visible = false;

            DateTime monday = GetCurrentWeekMonday();
            int weekNumber = ISOWeek.GetWeekOfYear(monday);

            List<Session1On1> displayList;
            if (_currentWeekOffset == 0)
            {
                var todayOnly = _currentWeekSessions.Where(s => s.IsToday).OrderBy(s => s.StartTime).ToList();
                if (todayOnly.Count > 0)
                {
                    lblTodaySessionsHeader.Text = $"CÁC BUỔI TẬP HÔM NAY ({todayOnly.Count} CA):";
                    displayList = todayOnly;
                }
                else
                {
                    lblTodaySessionsHeader.Text = $"CÁC BUỔI TẬP TUẦN {weekNumber} ({_currentWeekSessions.Count} CA):";
                    displayList = _currentWeekSessions.OrderBy(s => s.TrainingDate).ThenBy(s => s.StartTime).ToList();
                }
            }
            else
            {
                lblTodaySessionsHeader.Text = $"CÁC BUỔI TẬP TUẦN {weekNumber} ({_currentWeekSessions.Count} CA):";
                displayList = _currentWeekSessions.OrderBy(s => s.TrainingDate).ThenBy(s => s.StartTime).ToList();
            }

            bool hasSession = _selectedSession != null;
            btnCheckIn.Visible = hasSession;
            btnEditSchedule.Visible = hasSession;
            btnCancelSchedule.Visible = hasSession;

            if (_selectedSession != null)
            {
                if (_selectedSession.IsCompleted)
                {
                    btnCheckIn.Text = "Đã Hoàn Thành Buổi Tập";
                    btnCheckIn.BackColor = Color.FromArgb(28, 38, 26);
                    btnCheckIn.ForeColor = PTUITheme.PrimaryLime;
                    btnCheckIn.Enabled = false;
                    btnCancelSchedule.Enabled = false;
                }
                else
                {
                    btnCheckIn.Text = "Điểm Danh Hoàn Thành Buổi";
                    btnCheckIn.BackColor = PTUITheme.PrimaryLime;
                    btnCheckIn.ForeColor = Color.Black;
                    btnCheckIn.Enabled = true;
                    btnCancelSchedule.Enabled = true;
                }
                btnEditSchedule.Enabled = !_selectedSession.IsCompleted;
            }

            int itemH = 50;
            int totalH = displayList.Count * (itemH + 6);
            bool willScroll = totalH > pnlTodaySessionButtons.ClientSize.Height;
            int cardW = Math.Max(160, pnlTodaySessionButtons.ClientSize.Width - (willScroll ? SystemInformation.VerticalScrollBarWidth + 4 : 2));

            foreach (var s in displayList)
            {
                bool isSelected = _selectedSession == s;
                string tag = s.IsCompleted ? "Đã xong" : (s.IsPending ? "Chờ duyệt" : s.DayName);
                var captured = s;

                var itemCard = new PTUITheme.DoubleBufferedPanel
                {
                    Width = cardW,
                    Height = itemH,
                    Margin = new Padding(0, 0, 0, 6),
                    BackColor = isSelected ? Color.FromArgb(34, 44, 24) : Color.FromArgb(24, 28, 38),
                    Cursor = Cursors.Hand
                };

                bool isHovered = false;
                itemCard.MouseEnter += (s2, e2) => { isHovered = true; itemCard.Invalidate(); };
                itemCard.MouseLeave += (s2, e2) => { isHovered = false; itemCard.Invalidate(); };
                itemCard.Click += (s2, e2) =>
                {
                    _selectedSession = captured;
                    UpdateTodaySessionsButtons();
                    pnlRightDetails.Invalidate();
                    pnlScheduleGrid.Invalidate();
                };

                itemCard.Paint += (s2, pe) =>
                {
                    Graphics g = pe.Graphics;
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    Rectangle r = itemCard.ClientRectangle;

                    Color bg = isSelected
                        ? Color.FromArgb(34, 45, 24)
                        : (isHovered ? Color.FromArgb(30, 36, 48) : Color.FromArgb(24, 28, 38));
                    Color border = isSelected
                        ? PTUITheme.PrimaryLime
                        : (isHovered ? Color.FromArgb(72, 86, 112) : Color.FromArgb(40, 48, 64));

                    PTUITheme.DrawCard(g, new Rectangle(0, 0, r.Width - 1, r.Height - 1), radius: 7, customBg: bg, customBorder: border);

                    // Badge ngày / trạng thái góc phải dòng 1
                    using var tagFont = new Font("Segoe UI", 7.5f, FontStyle.Bold);
                    Size tagSz = TextRenderer.MeasureText(g, tag, tagFont, Size.Empty, TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
                    int tagW = Math.Max(54, tagSz.Width + 12);
                    Rectangle tagRect = new Rectangle(r.Width - tagW - 8, 6, tagW, 19);

                    Color tagBg = captured.IsPending
                        ? Color.FromArgb(56, 42, 18)
                        : (captured.IsCompleted ? Color.FromArgb(28, 42, 28) : Color.FromArgb(32, 40, 56));
                    Color tagFg = captured.IsPending
                        ? Color.FromArgb(250, 204, 21)
                        : (captured.IsCompleted ? PTUITheme.PrimaryLime : PTUITheme.Cyan);
                    PTUITheme.DrawBadge(g, tag, tagRect, tagBg, tagFg, tagFont, 5);

                    // Dòng 1: Tên hội viên đầy đủ (không bị ghép chung với giờ nên KHÔNG BAO GIỜ bị cắt cụt)
                    Rectangle nameRect = new Rectangle(10, 5, Math.Max(80, tagRect.Left - 16), 20);
                    TextRenderer.DrawText(g, captured.MemberName, PTUITheme.FontSmallBold, nameRect,
                        isSelected ? PTUITheme.PrimaryLime : PTUITheme.TextWhite,
                        TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);

                    // Dòng 2: Khung giờ & loại buổi tập
                    Rectangle subRect = new Rectangle(10, 26, r.Width - 20, 18);
                    string subInfo = $"{captured.TimeText}  •  {captured.TrainingType}";
                    TextRenderer.DrawText(g, subInfo, PTUITheme.FontSmall, subRect, PTUITheme.TextMuted,
                        TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
                };

                pnlTodaySessionButtons.Controls.Add(itemCard);
            }

            pnlTodaySessionButtons.ResumeLayout(true);
            ResizeSessionListButtons();
        }

        private void PnlRightDetails_Paint(object? sender, PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            Rectangle rect = pnlRightDetails.ClientRectangle;
            PTUITheme.DrawCard(g, new Rectangle(rect.X, rect.Y, rect.Width - 1, rect.Height - 1), radius: 12);

            int pad = 14;
            int weekNumber = ISOWeek.GetWeekOfYear(GetCurrentWeekMonday());
            string titleBadgeText = _currentWeekOffset == 0 ? "BUỔI HUẤN LUYỆN 1-1" : $"LỊCH TUẦN {weekNumber}";

            using Font titleBadgeFont = new Font("Segoe UI", 8f, FontStyle.Bold);
            Size titleTextSize = TextRenderer.MeasureText(g, titleBadgeText, titleBadgeFont, Size.Empty, TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
            Rectangle pillRect = new Rectangle(pad, 12, titleTextSize.Width + 14, 24);
            PTUITheme.DrawBadge(g, titleBadgeText, pillRect, PTUITheme.PrimaryLime, Color.Black, titleBadgeFont, 6);

            if (_selectedSession == null)
            {
                Rectangle emptyRect = new Rectangle(pad, 70, rect.Width - pad * 2, 160);
                TextRenderer.DrawText(g, "Tuần này hiện chưa có ca huấn luyện 1-1 nào.\nBấm '<' hoặc '>' để xem các tuần khác.",
                    PTUITheme.FontRegular, emptyRect, PTUITheme.TextMuted,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
                return;
            }

            string noteText = _selectedSession.IsCompleted ? "Đã hoàn thành" : (_selectedSession.IsPending ? "Đang chờ duyệt" : "Đang lên lịch");
            using Font noteFont = new Font("Segoe UI", 7.75f, FontStyle.Regular);
            Rectangle noteRect = new Rectangle(pillRect.Right + 8, 12, rect.Width - pillRect.Right - pad - 8, 24);
            TextRenderer.DrawText(g, noteText, noteFont, noteRect, PTUITheme.PrimaryLime,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);

            // Member Info Card (gọn 58px)
            Rectangle memCardRect = new Rectangle(pad, 44, rect.Width - (pad * 2), 58);
            PTUITheme.DrawCard(g, memCardRect, radius: 10, customBg: Color.FromArgb(28, 32, 44), customBorder: Color.FromArgb(42, 48, 64));

            Rectangle avatarRect = new Rectangle(memCardRect.X + 10, memCardRect.Y + 10, 38, 38);
            using (SolidBrush b = new SolidBrush(PTUITheme.PrimaryLime))
                PTUITheme.FillRoundedRectangle(g, b, avatarRect, 8);
            TextRenderer.DrawText(g, _selectedSession.MemberInitials, PTUITheme.FontBold, avatarRect, Color.Black,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);

            using Font badgeFont = new Font("Segoe UI", 7.25f, FontStyle.Bold);
            Size badgeTextSize = TextRenderer.MeasureText(g, _selectedSession.StatusBadge, badgeFont, Size.Empty, TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
            int badgeW = Math.Max(68, badgeTextSize.Width + 12);
            Rectangle badgeRect = new Rectangle(memCardRect.Right - badgeW - 8, memCardRect.Y + 16, badgeW, 24);

            Color badgeBg = _selectedSession.IsPending ? Color.FromArgb(52, 38, 18) : (_selectedSession.IsCompleted ? Color.FromArgb(32, 42, 30) : Color.FromArgb(32, 38, 50));
            Color badgeFg = _selectedSession.IsPending ? Color.FromArgb(250, 204, 21) : (_selectedSession.IsCompleted ? PTUITheme.PrimaryLime : PTUITheme.Cyan);
            PTUITheme.DrawBadge(g, _selectedSession.StatusBadge, badgeRect, badgeBg, badgeFg, badgeFont, 6);

            int nameX = avatarRect.Right + 10;
            int nameWidth = Math.Max(60, badgeRect.Left - nameX - 6);
            TextRenderer.DrawText(g, _selectedSession.MemberName, PTUITheme.FontBold,
                new Rectangle(nameX, memCardRect.Y + 8, nameWidth, 20), PTUITheme.TextWhite,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);

            TextRenderer.DrawText(g, _selectedSession.ProgressText, PTUITheme.FontSmall,
                new Rectangle(nameX, memCardRect.Y + 29, nameWidth, 18), PTUITheme.PrimaryLime,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);

            // Section: THỜI GIAN & ĐỊA ĐIỂM
            int yLocation = 110;
            TextRenderer.DrawText(g, "THỜI GIAN & ĐỊA ĐIỂM", PTUITheme.FontSmallBold,
                new Rectangle(pad, yLocation, rect.Width - (pad * 2), 16), PTUITheme.TextMuted,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);

            string timeTag = _selectedSession.IsToday
                ? $"{_selectedSession.TimeText} ({_selectedSession.DayName} - Hôm nay)"
                : $"{_selectedSession.TimeText} ({_selectedSession.DayName}, {_selectedSession.TrainingDate:dd/MM/yyyy})";

            TextRenderer.DrawText(g, timeTag, PTUITheme.FontSmallBold,
                new Rectangle(pad, yLocation + 18, rect.Width - (pad * 2), 20), PTUITheme.TextWhite,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);

            TextRenderer.DrawText(g, _selectedSession.Location, PTUITheme.FontSmall,
                new Rectangle(pad, yLocation + 38, rect.Width - (pad * 2), 18), PTUITheme.Cyan,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);

            // Section: NỘI DUNG & GHI CHÚ BUỔI TẬP
            int yLesson = 172;
            TextRenderer.DrawText(g, "NỘI DUNG & GHI CHÚ BUỔI TẬP", PTUITheme.FontSmallBold,
                new Rectangle(pad, yLesson, rect.Width - (pad * 2), 16), PTUITheme.TextMuted,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);

            Rectangle lessonCard = new Rectangle(pad, yLesson + 20, rect.Width - (pad * 2), 78);
            PTUITheme.DrawCard(g, lessonCard, radius: 8, customBg: Color.FromArgb(17, 20, 27), customBorder: Color.FromArgb(34, 38, 50));

            int lineY = lessonCard.Y + 6;
            foreach (var ex in _selectedSession.Exercises)
            {
                if (lineY + 20 > lessonCard.Bottom - 2) break;
                Rectangle exRect = new Rectangle(lessonCard.X + 10, lineY, lessonCard.Width - 20, 21);
                TextRenderer.DrawText(g, ex, PTUITheme.FontSmall, exRect, PTUITheme.TextWhite,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
                lineY += 22;
            }
        }

        private void btnCheckIn_Click(object sender, EventArgs e)
        {
            if (_selectedSession == null) return;

            var confirm = MessageBox.Show(
                $"Xác nhận điểm danh hoàn thành buổi tập với hội viên {_selectedSession.MemberName}?\n" +
                $"Khung giờ: {_selectedSession.TimeText} ({_selectedSession.TrainingDate:dd/MM/yyyy})\n\n" +
                $"Hệ thống sẽ cập nhật trạng thái Hoàn thành và trừ 1 buổi vào gói tập của hội viên.",
                "Xác Nhận Hoàn Thành Buổi Tập",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Question);

            if (confirm != DialogResult.Yes) return;

            var res = _scheduleService.CompleteSession(_selectedSession.ScheduleID, _ptId);
            if (!res.Success)
            {
                MessageBox.Show(res.Message, "Không Thể Điểm Danh", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            RefreshData();
            MessageBox.Show(res.Message, "Hoàn Thành Buổi Tập", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }

        private static (Panel Container, TextBox HourBox, TextBox MinuteBox) CreateTimeInputBox(TimeSpan initialTime, Point location, int width)
        {
            var container = new Panel
            {
                Location = location,
                Size = new Size(width, 32),
                BackColor = Color.FromArgb(27, 31, 42)
            };

            bool isFocused = false;
            container.Paint += (s, e) =>
            {
                Color borderColor = isFocused ? PTUITheme.PrimaryLime : Color.FromArgb(62, 70, 92);
                using var pen = new Pen(borderColor, 1f);
                e.Graphics.DrawRectangle(pen, 0, 0, container.Width - 1, container.Height - 1);
            };

            int colonW = 18;
            int boxW = (width - colonW - 12) / 2;

            var txtHour = new TextBox
            {
                Location = new Point(6, 5),
                Width = boxW,
                BorderStyle = BorderStyle.None,
                BackColor = Color.FromArgb(27, 31, 42),
                ForeColor = Color.White,
                Font = new Font("Segoe UI", 11f, FontStyle.Bold),
                TextAlign = HorizontalAlignment.Center,
                MaxLength = 2,
                Text = initialTime.Hours.ToString("00")
            };

            var lblColon = new Label
            {
                Location = new Point(6 + boxW, 2),
                Size = new Size(colonW, 26),
                Text = ":",
                ForeColor = PTUITheme.PrimaryLime,
                BackColor = Color.Transparent,
                Font = new Font("Segoe UI", 12f, FontStyle.Bold),
                TextAlign = ContentAlignment.MiddleCenter
            };

            var txtMinute = new TextBox
            {
                Location = new Point(6 + boxW + colonW, 5),
                Width = boxW,
                BorderStyle = BorderStyle.None,
                BackColor = Color.FromArgb(27, 31, 42),
                ForeColor = Color.White,
                Font = new Font("Segoe UI", 11f, FontStyle.Bold),
                TextAlign = HorizontalAlignment.Center,
                MaxLength = 2,
                Text = initialTime.Minutes.ToString("00")
            };

            void AttachNumericBehavior(TextBox box, TextBox? nextBox, TextBox? prevBox, int maxVal)
            {
                box.KeyPress += (s, e) =>
                {
                    if (!char.IsControl(e.KeyChar) && !char.IsDigit(e.KeyChar))
                    {
                        e.Handled = true;
                    }
                };

                box.KeyUp += (s, e) =>
                {
                    if (nextBox != null && char.IsDigit((char)e.KeyValue) && box.Text.Length == 2 && box.SelectionStart == 2)
                    {
                        nextBox.Focus();
                        nextBox.SelectAll();
                    }
                    else if (prevBox != null && e.KeyCode == Keys.Back && box.Text.Length == 0)
                    {
                        prevBox.Focus();
                        prevBox.SelectionStart = prevBox.Text.Length;
                    }
                };

                box.Enter += (s, e) =>
                {
                    isFocused = true;
                    container.Invalidate();
                    box.BeginInvoke(new Action(box.SelectAll));
                };

                box.Leave += (s, e) =>
                {
                    isFocused = txtHour.Focused || txtMinute.Focused;
                    container.Invalidate();
                    if (int.TryParse(box.Text, out int v))
                    {
                        v = Math.Clamp(v, 0, maxVal);
                        box.Text = v.ToString("00");
                    }
                };
            }

            AttachNumericBehavior(txtHour, txtMinute, null, 23);
            AttachNumericBehavior(txtMinute, null, txtHour, 59);

            container.Click += (s, e) => txtHour.Focus();
            lblColon.Click += (s, e) => txtMinute.Focus();

            container.Controls.Add(txtHour);
            container.Controls.Add(lblColon);
            container.Controls.Add(txtMinute);

            return (container, txtHour, txtMinute);
        }

        private static bool TryReadTimeBoxes(TextBox txtHour, TextBox txtMinute, out TimeSpan result)
        {
            result = default;
            if (!int.TryParse(txtHour.Text.Trim(), out int h) || !int.TryParse(txtMinute.Text.Trim(), out int m))
                return false;
            if (h < 0 || h > 23 || m < 0 || m > 59)
                return false;

            result = new TimeSpan(h, m, 0);
            return true;
        }

        private void btnEditSchedule_Click(object sender, EventArgs e)
        {
            if (_selectedSession == null) return;

            using var dlg = new Form
            {
                Text = $"Sửa Lịch Buổi Tập - {_selectedSession.MemberName}",
                Size = new Size(450, 412),
                StartPosition = FormStartPosition.CenterParent,
                FormBorderStyle = FormBorderStyle.FixedDialog,
                MaximizeBox = false,
                MinimizeBox = false,
                BackColor = Color.FromArgb(18, 21, 28),
                ForeColor = Color.White
            };

            Label MakeLbl(string text, int x, int y) => new Label
            {
                Text = text,
                Location = new Point(x, y),
                AutoSize = true,
                Font = PTUITheme.FontSmallBold,
                ForeColor = PTUITheme.TextMuted
            };

            var dtpDate = new DateTimePicker
            {
                Location = new Point(20, 38),
                Width = 392,
                Format = DateTimePickerFormat.Custom,
                CustomFormat = "dd/MM/yyyy",
                Font = new Font("Segoe UI", 10f),
                Value = _selectedSession.TrainingDate >= new DateTime(2000, 1, 1) ? _selectedSession.TrainingDate : DateTime.Today
            };

            var startInput = CreateTimeInputBox(_selectedSession.StartTime, new Point(20, 96), 186);
            var endInput = CreateTimeInputBox(_selectedSession.EndTime, new Point(226, 96), 186);

            var lblTimeHint = new Label
            {
                Text = "Nhập trực tiếp Giờ (00–23) và Phút (00–59), dấu : được giữ cố định.",
                Location = new Point(20, 134),
                Size = new Size(392, 22),
                Font = new Font("Segoe UI", 8.25f, FontStyle.Italic),
                ForeColor = PTUITheme.TextMuted
            };

            var txtType = new TextBox
            {
                Location = new Point(20, 180),
                Width = 392,
                Font = new Font("Segoe UI", 9.5f),
                BackColor = Color.FromArgb(27, 31, 42),
                ForeColor = Color.White,
                BorderStyle = BorderStyle.FixedSingle,
                Text = _selectedSession.TrainingType
            };

            var txtNote = new TextBox
            {
                Location = new Point(20, 238),
                Width = 392,
                Height = 62,
                Multiline = true,
                Font = new Font("Segoe UI", 9.5f),
                BackColor = Color.FromArgb(27, 31, 42),
                ForeColor = Color.White,
                BorderStyle = BorderStyle.FixedSingle,
                Text = _selectedSession.Note
            };

            TimeSpan parsedStart = _selectedSession.StartTime;
            TimeSpan parsedEnd = _selectedSession.EndTime;

            var btnSave = new Button
            {
                Text = "Lưu Thay Đổi",
                Location = new Point(20, 316),
                Size = new Size(254, 38),
                FlatStyle = FlatStyle.Flat,
                BackColor = PTUITheme.PrimaryLime,
                ForeColor = Color.Black,
                Font = PTUITheme.FontBold,
                Cursor = Cursors.Hand
            };
            btnSave.FlatAppearance.BorderSize = 0;
            btnSave.Click += (s, ev) =>
            {
                if (!TryReadTimeBoxes(startInput.HourBox, startInput.MinuteBox, out parsedStart))
                {
                    MessageBox.Show(dlg, "Giờ bắt đầu không hợp lệ! Giờ từ 00–23 và phút từ 00–59.",
                        "Giờ Không Hợp Lệ", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    startInput.HourBox.Focus();
                    return;
                }
                if (!TryReadTimeBoxes(endInput.HourBox, endInput.MinuteBox, out parsedEnd))
                {
                    MessageBox.Show(dlg, "Giờ kết thúc không hợp lệ! Giờ từ 00–23 và phút từ 00–59.",
                        "Giờ Không Hợp Lệ", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    endInput.HourBox.Focus();
                    return;
                }
                if (parsedEnd <= parsedStart)
                {
                    MessageBox.Show(dlg, "Giờ kết thúc phải sau giờ bắt đầu!",
                        "Giờ Không Hợp Lệ", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    endInput.HourBox.Focus();
                    return;
                }

                dlg.DialogResult = DialogResult.OK;
                dlg.Close();
            };

            var btnCancel = new Button
            {
                Text = "Hủy",
                Location = new Point(286, 316),
                Size = new Size(126, 38),
                FlatStyle = FlatStyle.Flat,
                BackColor = Color.FromArgb(30, 36, 48),
                ForeColor = Color.White,
                Font = PTUITheme.FontRegular,
                Cursor = Cursors.Hand,
                DialogResult = DialogResult.Cancel
            };
            btnCancel.FlatAppearance.BorderSize = 0;

            dlg.Controls.AddRange(new Control[]
            {
                MakeLbl("NGÀY TẬP", 20, 18), dtpDate,
                MakeLbl("GIỜ BẮT ĐẦU (HH:mm)", 20, 76), startInput.Container,
                MakeLbl("GIỜ KẾT THÚC (HH:mm)", 226, 76), endInput.Container,
                lblTimeHint,
                MakeLbl("NỘI DUNG BUỔI TẬP", 20, 160), txtType,
                MakeLbl("GHI CHÚ", 20, 218), txtNote,
                btnSave, btnCancel
            });
            dlg.AcceptButton = btnSave;
            dlg.CancelButton = btnCancel;

            if (dlg.ShowDialog(this) != DialogResult.OK) return;

            var res = _scheduleService.UpdateSession(
                _selectedSession.ScheduleID,
                _ptId,
                dtpDate.Value.Date,
                parsedStart,
                parsedEnd,
                txtType.Text,
                txtNote.Text);

            if (!res.Success)
            {
                MessageBox.Show(res.Message, "Không Thể Sửa Lịch", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            RefreshData();
            MessageBox.Show(res.Message, "Đã Cập Nhật Lịch", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }

        private void btnCancelSchedule_Click(object sender, EventArgs e)
        {
            if (_selectedSession == null) return;

            var dr = MessageBox.Show(
                $"Bạn có chắc chắn muốn hủy ca hẹn với [{_selectedSession.MemberName}] vào {_selectedSession.DayName} ({_selectedSession.TrainingDate:dd/MM/yyyy}, {_selectedSession.TimeText}) không?",
                "Xác Nhận Hủy Ca", MessageBoxButtons.YesNo, MessageBoxIcon.Warning);

            if (dr != DialogResult.Yes) return;

            var res = _scheduleService.CancelSession(_selectedSession.ScheduleID, _ptId, "HLV hủy ca hẹn trên lịch dạy.");
            if (!res.Success)
            {
                MessageBox.Show(res.Message, "Không Thể Hủy Ca", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            _selectedSession = null;
            RefreshData();
            MessageBox.Show(res.Message, "Đã Hủy Ca Hẹn", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
    }
}
