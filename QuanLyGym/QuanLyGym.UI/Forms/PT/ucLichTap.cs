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

        public event Action? OnOpenClassAttendanceRequested;

        private bool IsSelectedGroupClass()
        {
            return _selectedSession != null &&
                (string.Equals(_selectedSession.StatusBadge, "LỚP HỌC", StringComparison.OrdinalIgnoreCase) ||
                 string.Equals(_selectedSession.TrainingType, "Lớp học nhóm", StringComparison.OrdinalIgnoreCase));
        }

        private bool _isDayView = false;
        private int _currentWeekOffset = 0; // 0 = Tuần hiện tại thực tế (DateTime.Today)

        private readonly Dictionary<Rectangle, Session1On1> _weekSessionRects = new Dictionary<Rectangle, Session1On1>();
        private readonly Dictionary<Rectangle, Session1On1?> _daySessionRects = new Dictionary<Rectangle, Session1On1?>();
        private readonly ToolTip _toolTip = new ToolTip();

        private Panel _pnlScheduleScrollHost = null!;
        private Panel _pnlRightScrollBody = null!;
        private PTUITheme.DoubleBufferedPanel _pnlRightInfoCanvas = null!;
        private PTUITheme.DoubleBufferedPanel _pnlRightActionsFooter = null!;
        private bool _isRightRelayouting;
        private Form? _hookedParentForm;
        private FormWindowState _lastParentWindowState = FormWindowState.Normal;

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
            this.Disposed += (s, e) =>
            {
                PTPortalSync.DataChanged -= OnSharedDataChanged;
                DetachParentFormEvents();
                _toolTip.Dispose();
            };

            pnlContent.Resize += (s, e) => UpdateResponsiveLayout();
            this.SizeChanged += (s, e) => UpdateResponsiveLayout();
            this.ParentChanged += (s, e) => HookParentFormEvents();
            this.VisibleChanged += (s, e) =>
            {
                if (Visible && !IsDisposed && IsHandleCreated)
                {
                    HookParentFormEvents();
                    BeginInvoke(new Action(UpdateResponsiveLayout));
                }
            };
            this.Load += (s, e) =>
            {
                HookParentFormEvents();
                UpdateResponsiveLayout();
                if (IsHandleCreated) BeginInvoke(new Action(UpdateResponsiveLayout));
            };
        }

        private void HookParentFormEvents()
        {
            Form? parentForm = this.FindForm();
            if (parentForm == _hookedParentForm) return;
            DetachParentFormEvents();
            _hookedParentForm = parentForm;
            if (_hookedParentForm != null)
            {
                _lastParentWindowState = _hookedParentForm.WindowState;
                _hookedParentForm.SizeChanged += ParentForm_SizeChanged;
            }
        }

        private void DetachParentFormEvents()
        {
            if (_hookedParentForm != null)
            {
                _hookedParentForm.SizeChanged -= ParentForm_SizeChanged;
                _hookedParentForm = null;
            }
        }

        private void ParentForm_SizeChanged(object? sender, EventArgs e)
        {
            if (_hookedParentForm == null || IsDisposed) return;
            if (_hookedParentForm.WindowState != _lastParentWindowState)
            {
                _lastParentWindowState = _hookedParentForm.WindowState;
                if (_hookedParentForm.WindowState != FormWindowState.Minimized && IsHandleCreated)
                {
                    BeginInvoke(new Action(UpdateResponsiveLayout));
                }
            }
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
            UpdateDateRangeLayout();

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

            var groupClassService = new PTGroupClassService();
            var classRes = groupClassService.GetAssignedClasses(_ptId);
            if (classRes.Success && classRes.Data != null)
            {
                foreach (var cls in classRes.Data.Where(c => c.Status))
                {
                    for (int d = 0; d < 7; d++)
                    {
                        DateTime dayDate = monday.AddDays(d).Date;
                        if (!PTGroupClassService.IsScheduledOnDate(cls.DayOfWeek, dayDate)) continue;

                        _currentWeekSessions.Add(new Session1On1
                        {
                            ScheduleID = -cls.ClassID,
                            MemberID = 0,
                            TrainingDate = dayDate,
                            DayIndex = GetDayIndex(dayDate),
                            SlotIndex = MapStartTimeToSlotIndex(cls.StartTime),
                            MemberInitials = "LỚP",
                            MemberName = cls.ClassName,
                            MemberCode = $"{cls.EnrolledCount}/{cls.MaxCapacity} HV",
                            ProgressText = cls.BranchName ?? "",
                            StartTime = cls.StartTime,
                            EndTime = cls.EndTime,
                            DayName = dayDate.DayOfWeek == DayOfWeek.Sunday ? "Chủ nhật" : $"Thứ {(int)dayDate.DayOfWeek + 1}",
                            Location = string.IsNullOrWhiteSpace(cls.RoomName) ? "Phòng tập" : cls.RoomName,
                            TrainingType = "Lớp học nhóm",
                            Note = string.IsNullOrWhiteSpace(cls.ClassType) ? "Lớp nhóm" : cls.ClassType,
                            Exercises = new[]
                            {
                                $"• Lớp nhóm: {cls.ClassName}",
                                $"• Sĩ số: {cls.EnrolledCount}/{cls.MaxCapacity} học viên",
                                $"• Phòng: {(string.IsNullOrWhiteSpace(cls.RoomName) ? "Phòng tập" : cls.RoomName)}"
                            },
                            IsToday = dayDate == DateTime.Today,
                            IsUrgent = false,
                            IsCompleted = false,
                            IsPending = false,
                            StatusBadge = "LỚP HỌC"
                        });
                    }
                }
            }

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
            UpdateDateRangeLayout();
            UpdateScheduleGridSize();
            pnlScheduleGrid.Invalidate();
            _pnlRightInfoCanvas?.Invalidate();
            pnlRightDetails.Invalidate();
        }

        private void UpdateResponsiveLayout()
        {
            int totalW = pnlContent.ClientSize.Width;
            if (totalW <= 0) return;

            bool compact = totalW < 960;
            Padding targetPad = compact ? new Padding(14, 0, 14, 12) : new Padding(24, 0, 24, 18);
            if (pnlContent.Padding != targetPad)
            {
                pnlContent.Padding = targetPad;
            }

            int rightW = totalW >= 1260 ? 375 : (totalW >= 980 ? 338 : 302);
            if (pnlRightContainer.Width != rightW)
            {
                pnlRightContainer.Width = rightW;
            }

            Padding rightPad = compact ? new Padding(10, 0, 0, 0) : new Padding(16, 0, 0, 0);
            if (pnlRightContainer.Padding != rightPad)
            {
                pnlRightContainer.Padding = rightPad;
            }

            UpdateDateRangeLayout();
            UpdateScheduleGridSize();
            RelayoutRightDetailsControls();
        }

        private void UpdateDateRangeLayout()
        {
            if (pnlCalendarHeader == null || lblWeekRange == null) return;
            int headerW = pnlCalendarHeader.ClientSize.Width;
            if (headerW <= 0) return;

            int viewBtnW = headerW < 520 ? 82 : 90;
            btnDayView.Size = new Size(viewBtnW, 32);
            btnWeekView.Size = new Size(viewBtnW, 32);

            btnDayView.Location = new Point(headerW - btnDayView.Width, 8);
            btnWeekView.Location = new Point(btnDayView.Left - btnWeekView.Width - 6, 8);

            btnPrevWeek.Location = new Point(0, 8);
            btnPrevWeek.Size = new Size(32, 32);
            btnNextWeek.Size = new Size(32, 32);

            DateTime monday = GetCurrentWeekMonday();
            DateTime sunday = monday.AddDays(6);
            int weekNumber = ISOWeek.GetWeekOfYear(monday);

            string fullText = $"{monday:dd/MM/yyyy} – {sunday:dd/MM/yyyy} (Tuần {weekNumber})";
            string mediumText = $"{monday:dd/MM} – {sunday:dd/MM} (T{weekNumber})";
            string compactText = $"{monday:dd/MM} – {sunday:dd/MM}";

            // Đo chiều rộng thực tế theo padding chuẩn của Label (không dùng NoPadding gây đo thiếu khi font Bold/DPI cao)
            int MeasureLabelWidth(string txt) =>
                TextRenderer.MeasureText(txt, lblWeekRange.Font).Width + 12;

            int maxLabelWidth = Math.Max(120, btnWeekView.Left - btnPrevWeek.Right - btnNextWeek.Width - 28);
            int measuredFull = MeasureLabelWidth(fullText);

            lblWeekRange.MaximumSize = Size.Empty;
            lblWeekRange.AutoSize = false;
            lblWeekRange.TextAlign = ContentAlignment.MiddleLeft;

            if (measuredFull <= maxLabelWidth)
            {
                // Đủ rộng: hiển thị trọn vẹn chuỗi đầy đủ, tuyệt đối không cắt dấu "..."
                lblWeekRange.AutoEllipsis = false;
                lblWeekRange.Text = fullText;
                lblWeekRange.Bounds = new Rectangle(btnPrevWeek.Right + 8, 8, measuredFull, 32);
                btnNextWeek.Location = new Point(lblWeekRange.Right + 8, 8);
            }
            else
            {
                int measuredMed = MeasureLabelWidth(mediumText);
                string chosen = measuredMed <= maxLabelWidth ? mediumText : compactText;
                int chosenW = Math.Min(MeasureLabelWidth(chosen), maxLabelWidth);

                lblWeekRange.AutoEllipsis = true;
                lblWeekRange.Text = chosen;
                lblWeekRange.Bounds = new Rectangle(btnPrevWeek.Right + 8, 8, chosenW, 32);
                btnNextWeek.Location = new Point(lblWeekRange.Right + 8, 8);
            }

            _toolTip.SetToolTip(lblWeekRange, fullText);
        }

        private void SetupCalendarHeader()
        {
            btnWeekView.Click += (s, e) => SwitchCalendarView(false);
            btnDayView.Click += (s, e) => SwitchCalendarView(true);
            btnPrevWeek.Click += (s, e) => NavigateWeek(-1);
            btnNextWeek.Click += (s, e) => NavigateWeek(1);
            pnlCalendarHeader.Resize += (s, e) => UpdateDateRangeLayout();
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

            UpdateDateRangeLayout();
            UpdateScheduleGridSize();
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

            // Bọc pnlScheduleGrid trong host cuộn dọc để ở cửa sổ nhỏ/DPI cao không bao giờ cắt mất hàng Buổi tối
            _pnlScheduleScrollHost = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = PTUITheme.BgDark,
                AutoScroll = false
            };
            _pnlScheduleScrollHost.HorizontalScroll.Maximum = 0;
            _pnlScheduleScrollHost.HorizontalScroll.Enabled = false;
            _pnlScheduleScrollHost.HorizontalScroll.Visible = false;
            _pnlScheduleScrollHost.AutoScroll = true;

            pnlLeftCalendar.Controls.Remove(pnlScheduleGrid);
            pnlScheduleGrid.Dock = DockStyle.None;
            pnlScheduleGrid.Location = new Point(0, 0);
            _pnlScheduleScrollHost.Controls.Add(pnlScheduleGrid);
            pnlLeftCalendar.Controls.Add(_pnlScheduleScrollHost);
            _pnlScheduleScrollHost.BringToFront();

            _pnlScheduleScrollHost.Resize += (s, e) => UpdateScheduleGridSize();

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

        private void UpdateScheduleGridSize()
        {
            if (_pnlScheduleScrollHost == null || pnlScheduleGrid == null) return;
            int vw = _pnlScheduleScrollHost.ClientSize.Width;
            int vh = _pnlScheduleScrollHost.ClientSize.Height;
            if (vw <= 0 || vh <= 0) return;

            int minGridH;
            if (_isDayView)
            {
                DateTime monday = GetCurrentWeekMonday();
                DateTime targetDay = _selectedSession != null
                    ? _selectedSession.TrainingDate.Date
                    : (_currentWeekOffset == 0 ? DateTime.Today : monday);
                int dayCount = _currentWeekSessions.Count(s => s.TrainingDate.Date == targetDay.Date);
                minGridH = Math.Max(280, 76 + Math.Max(1, dayCount) * 84 + 20);
            }
            else
            {
                // Header (14 + 36) + 4 khung giờ (tối thiểu 70px/hàng) + lề đáy (14) = 344px
                minGridH = 14 + 36 + 4 * 70 + 14;
            }

            bool needsVScroll = minGridH > vh;
            int targetW = Math.Max(320, needsVScroll ? vw - SystemInformation.VerticalScrollBarWidth - 2 : vw);
            int targetH = Math.Max(vh, minGridH);

            if (pnlScheduleGrid.Width != targetW || pnlScheduleGrid.Height != targetH)
            {
                pnlScheduleGrid.Size = new Size(targetW, targetH);
            }
            pnlScheduleGrid.Invalidate();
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
                _pnlRightInfoCanvas?.Invalidate();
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
            int timeColWidth = rect.Width < 680 ? 90 : 98;
            int tableLeft = 10;
            int availableDayWidth = Math.Max(280, rect.Width - timeColWidth - tableLeft * 2);
            int dayColWidth = Math.Max(42, availableDayWidth / (colCount - 1));

            int headerY = 12;
            int headerHeight = 36;
            int tableRight = tableLeft + timeColWidth + (colCount - 1) * dayColWidth;

            string[] timeSlots = { "Sáng sớm\n(< 09:00)", "Buổi sáng\n(09:00-13:00)", "Buổi chiều\n(13:00-16:30)", "Buổi tối\n(≥ 16:30)" };
            int startRowY = headerY + headerHeight;
            int rowHeight = Math.Max(66, (rect.Height - 14 - startRowY) / timeSlots.Length);
            int tableBottom = startRowY + timeSlots.Length * rowHeight;

            Rectangle headerBg = new Rectangle(tableLeft, headerY, tableRight - tableLeft, headerHeight);
            using (SolidBrush bHdr = new SolidBrush(Color.FromArgb(20, 24, 33)))
            {
                PTUITheme.FillRoundedRectangle(g, bHdr, headerBg, 6);
            }

            using Font compactHeaderBold = new Font("Segoe UI", 7.25f, FontStyle.Bold);
            using Font compactHeaderReg = new Font("Segoe UI", 7.25f, FontStyle.Regular);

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
                        w < 68 ? compactHeaderBold : PTUITheme.FontSmallBold, 6);
                }
                else
                {
                    Font hFont = (w < 68) ? compactHeaderReg : PTUITheme.FontSmall;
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

            using Font slotFont = new Font("Segoe UI", timeColWidth < 94 ? 7.5f : 8.15f, FontStyle.Regular);

            for (int r = 0; r < timeSlots.Length; r++)
            {
                int rowY = startRowY + r * rowHeight;

                using (Pen borderPen = new Pen(Color.FromArgb(32, 37, 50), 1))
                {
                    g.DrawLine(borderPen, tableLeft, rowY, tableRight, rowY);
                }

                Rectangle timeCell = new Rectangle(tableLeft + 4, rowY, timeColWidth - 6, rowHeight);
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
            DateTime targetDay = _currentWeekOffset == 0 ? DateTime.Today : monday;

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

            int cardH = 74;
            for (int i = 0; i < daySessions.Count; i++)
            {
                var session = daySessions[i];
                int curY = startY + i * (cardH + 10);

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

            using Font compactNameFont = new Font("Segoe UI", 7.25f, FontStyle.Bold);
            using Font compactTimeFont = new Font("Segoe UI", 6.75f, FontStyle.Regular);
            Font nameFont = rect.Width < 78 ? compactNameFont : PTUITheme.FontSmallBold;
            Font timeFont = rect.Width < 78 ? compactTimeFont : PTUITheme.FontSmall;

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

            // Tách Card chi tiết bên phải thành 2 vùng:
            // 1. _pnlRightScrollBody (tự cuộn dọc ở giữa, chứa thông tin buổi tập + danh sách các ca)
            // 2. _pnlRightActionsFooter (neo cố định ở đáy, đảm bảo các nút hành động KHÔNG BAO GIỜ bị cắt)
            _pnlRightScrollBody = new Panel
            {
                BackColor = PTUITheme.CardBg,
                AutoScroll = false
            };
            _pnlRightScrollBody.HorizontalScroll.Maximum = 0;
            _pnlRightScrollBody.HorizontalScroll.Enabled = false;
            _pnlRightScrollBody.HorizontalScroll.Visible = false;
            _pnlRightScrollBody.AutoScroll = true;

            _pnlRightInfoCanvas = new PTUITheme.DoubleBufferedPanel
            {
                BackColor = PTUITheme.CardBg,
                Location = new Point(0, 0),
                Size = new Size(300, 268)
            };
            _pnlRightInfoCanvas.Paint += PnlRightInfoCanvas_Paint;

            _pnlRightActionsFooter = new PTUITheme.DoubleBufferedPanel
            {
                BackColor = PTUITheme.CardBg
            };
            _pnlRightActionsFooter.Paint += (s, e) =>
            {
                using var sep = new Pen(PTUITheme.CardBorder, 1f);
                e.Graphics.DrawLine(sep, 12, 0, Math.Max(12, _pnlRightActionsFooter.Width - 12), 0);
            };

            // Di chuyển các control vào đúng vùng của chúng
            pnlRightDetails.Controls.Remove(btnCheckIn);
            pnlRightDetails.Controls.Remove(btnEditSchedule);
            pnlRightDetails.Controls.Remove(btnCancelSchedule);
            pnlRightDetails.Controls.Remove(lblTodaySessionsHeader);
            pnlRightDetails.Controls.Remove(pnlTodaySessionButtons);

            _pnlRightActionsFooter.Controls.Add(btnCheckIn);
            _pnlRightActionsFooter.Controls.Add(btnEditSchedule);
            _pnlRightActionsFooter.Controls.Add(btnCancelSchedule);

            lblTodaySessionsHeader.BackColor = PTUITheme.CardBg;
            lblTodaySessionsHeader.AutoSize = false;
            lblTodaySessionsHeader.AutoEllipsis = true;

            pnlTodaySessionButtons.FlowDirection = FlowDirection.TopDown;
            pnlTodaySessionButtons.WrapContents = false;
            pnlTodaySessionButtons.AutoScroll = false;
            pnlTodaySessionButtons.BackColor = PTUITheme.CardBg;
            pnlTodaySessionButtons.Padding = new Padding(0);
            pnlTodaySessionButtons.Margin = new Padding(0);

            _pnlRightScrollBody.Controls.Add(_pnlRightInfoCanvas);
            _pnlRightScrollBody.Controls.Add(lblTodaySessionsHeader);
            _pnlRightScrollBody.Controls.Add(pnlTodaySessionButtons);

            pnlRightDetails.Controls.Add(_pnlRightScrollBody);
            pnlRightDetails.Controls.Add(_pnlRightActionsFooter);
        }

        private void ResizeSessionListButtons()
        {
            if (pnlTodaySessionButtons == null) return;
            int itemW = Math.Max(150, pnlTodaySessionButtons.Width);
            int totalH = 0;
            foreach (Control c in pnlTodaySessionButtons.Controls)
            {
                if (c.Width != itemW)
                {
                    c.Width = itemW;
                    c.Invalidate();
                }
                totalH += c.Height + c.Margin.Vertical;
            }
            pnlTodaySessionButtons.Height = Math.Max(10, totalH + 4);
        }

        private void RelayoutRightDetailsControls()
        {
            if (_isRightRelayouting || _pnlRightScrollBody == null || _pnlRightActionsFooter == null)
                return;

            int w = pnlRightDetails.ClientSize.Width;
            int h = pnlRightDetails.ClientSize.Height;
            if (w <= 40 || h <= 60) return;

            _isRightRelayouting = true;
            pnlRightDetails.SuspendLayout();
            _pnlRightScrollBody.SuspendLayout();

            try
            {
                bool hasSession = _selectedSession != null;
                bool isGroupClass = IsSelectedGroupClass();
                int borderInset = 4;
                int footerH = hasSession ? (isGroupClass ? 50 : 86) : 0;

                _pnlRightActionsFooter.Visible = hasSession;
                if (hasSession)
                {
                    _pnlRightActionsFooter.Bounds = new Rectangle(
                        borderInset,
                        Math.Max(borderInset, h - borderInset - footerH),
                        Math.Max(120, w - borderInset * 2),
                        footerH);

                    int fPad = 10;
                    int fInnerW = Math.Max(140, _pnlRightActionsFooter.Width - fPad * 2);
                    btnCheckIn.Bounds = new Rectangle(fPad, 8, fInnerW, 34);

                    int subW = (fInnerW - 8) / 2;
                    btnEditSchedule.Bounds = new Rectangle(fPad, 48, subW, 32);
                    btnCancelSchedule.Bounds = new Rectangle(fPad + subW + 8, 48, fInnerW - subW - 8, 32);
                }

                int bodyH = Math.Max(80, h - borderInset * 2 - footerH - (hasSession ? 4 : 0));
                _pnlRightScrollBody.Bounds = new Rectangle(
                    borderInset,
                    borderInset,
                    Math.Max(120, w - borderInset * 2),
                    bodyH);

                // Pass 1: đo tổng chiều cao nội dung để biết có cần thanh cuộn dọc không
                int canvasH = hasSession ? 276 : 164;
                int listCount = pnlTodaySessionButtons.Controls.Count;
                int listTotalH = listCount > 0 ? listCount * 56 + 4 : 0;
                int totalContentH = canvasH + 6 + 20 + 6 + listTotalH + 8;

                bool needsVScroll = totalContentH > bodyH;
                int scrollInnerW = Math.Max(160, _pnlRightScrollBody.Width - (needsVScroll ? SystemInformation.VerticalScrollBarWidth + 4 : 2));
                int pad = 10;
                int contentW = Math.Max(140, scrollInnerW - pad * 2);
                int scrollY = _pnlRightScrollBody.AutoScrollPosition.Y;

                _pnlRightInfoCanvas.Bounds = new Rectangle(0, scrollY, scrollInnerW, canvasH);
                _pnlRightInfoCanvas.Invalidate();

                lblTodaySessionsHeader.Bounds = new Rectangle(pad, scrollY + canvasH + 4, contentW, 20);
                pnlTodaySessionButtons.Location = new Point(pad, scrollY + canvasH + 28);
                pnlTodaySessionButtons.Width = contentW;
                ResizeSessionListButtons();
            }
            finally
            {
                _pnlRightScrollBody.ResumeLayout(true);
                pnlRightDetails.ResumeLayout(true);
                _pnlRightActionsFooter.Invalidate();
                _isRightRelayouting = false;
            }
        }

        private void UpdateTodaySessionsButtons()
        {
            pnlTodaySessionButtons.SuspendLayout();
            var oldCards = pnlTodaySessionButtons.Controls.Cast<Control>().ToList();
            pnlTodaySessionButtons.Controls.Clear();
            foreach (Control old in oldCards)
            {
                old.Dispose();
            }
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
            bool isGroupClass = IsSelectedGroupClass();
            btnCheckIn.Visible = hasSession;
            btnEditSchedule.Visible = hasSession && !isGroupClass;
            btnCancelSchedule.Visible = hasSession && !isGroupClass;

            if (_selectedSession != null)
            {
                if (isGroupClass)
                {
                    btnCheckIn.Text = "Mở Danh Sách Điểm Danh";
                    btnCheckIn.BackColor = PTUITheme.PrimaryLime;
                    btnCheckIn.ForeColor = Color.Black;
                    btnCheckIn.Enabled = true;
                }
                else if (_selectedSession.IsCompleted)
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
                btnEditSchedule.Enabled = !isGroupClass && !_selectedSession.IsCompleted;
            }

            int itemH = 50;
            int cardW = Math.Max(150, pnlTodaySessionButtons.Width);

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
                    _pnlRightInfoCanvas?.Invalidate();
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
            RelayoutRightDetailsControls();
        }

        private void PnlRightDetails_Paint(object? sender, PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Rectangle rect = pnlRightDetails.ClientRectangle;
            PTUITheme.DrawCard(g, new Rectangle(rect.X, rect.Y, rect.Width - 1, rect.Height - 1), radius: 12);
        }

        private void PnlRightInfoCanvas_Paint(object? sender, PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            Rectangle rect = _pnlRightInfoCanvas.ClientRectangle;
            int pad = 10;
            int innerW = Math.Max(140, rect.Width - pad * 2);

            int weekNumber = ISOWeek.GetWeekOfYear(GetCurrentWeekMonday());
            string titleBadgeText = _currentWeekOffset == 0 ? "BUỔI HUẤN LUYỆN 1-1" : $"LỊCH TUẦN {weekNumber}";

            using Font titleBadgeFont = new Font("Segoe UI", 8f, FontStyle.Bold);
            Size titleTextSize = TextRenderer.MeasureText(g, titleBadgeText, titleBadgeFont, Size.Empty, TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
            Rectangle pillRect = new Rectangle(pad, 8, Math.Min(innerW, titleTextSize.Width + 14), 24);
            PTUITheme.DrawBadge(g, titleBadgeText, pillRect, PTUITheme.PrimaryLime, Color.Black, titleBadgeFont, 6);

            if (_selectedSession == null)
            {
                Rectangle emptyRect = new Rectangle(pad, 52, innerW, 96);
                TextRenderer.DrawText(g, "Tuần này hiện chưa có ca huấn luyện 1-1 nào.\nBấm '<' hoặc '>' để xem các tuần khác.",
                    PTUITheme.FontRegular, emptyRect, PTUITheme.TextMuted,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
                return;
            }

            string noteText = _selectedSession.IsCompleted ? "Đã hoàn thành" : (_selectedSession.IsPending ? "Đang chờ duyệt" : "Đang lên lịch");
            using Font noteFont = new Font("Segoe UI", 7.75f, FontStyle.Regular);
            int noteX = pillRect.Right + 8;
            if (rect.Width - noteX - pad > 46)
            {
                Rectangle noteRect = new Rectangle(noteX, 8, rect.Width - noteX - pad, 24);
                TextRenderer.DrawText(g, noteText, noteFont, noteRect, PTUITheme.PrimaryLime,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
            }

            // Member Info Card (cao 66px): dòng 1 tên hội viên chiếm trọn chiều ngang, dòng 2 tiến độ + badge trạng thái
            Rectangle memCardRect = new Rectangle(pad, 40, innerW, 66);
            PTUITheme.DrawCard(g, memCardRect, radius: 10, customBg: Color.FromArgb(28, 32, 44), customBorder: Color.FromArgb(42, 48, 64));

            Rectangle avatarRect = new Rectangle(memCardRect.X + 10, memCardRect.Y + 14, 38, 38);
            using (SolidBrush b = new SolidBrush(PTUITheme.PrimaryLime))
                PTUITheme.FillRoundedRectangle(g, b, avatarRect, 8);
            TextRenderer.DrawText(g, _selectedSession.MemberInitials, PTUITheme.FontBold, avatarRect, Color.Black,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);

            int textX = avatarRect.Right + 10;
            int fullTextW = Math.Max(80, memCardRect.Right - textX - 10);

            // Dòng 1: Tên hội viên đầy đủ — KHÔNG bị badge HOÀN THÀNH tranh chiều rộng
            TextRenderer.DrawText(g, _selectedSession.MemberName, PTUITheme.FontBold,
                new Rectangle(textX, memCardRect.Y + 8, fullTextW, 22), PTUITheme.TextWhite,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);

            // Dòng 2: Badge trạng thái bên phải + tiến độ bên trái
            using Font badgeFont = new Font("Segoe UI", 7.25f, FontStyle.Bold);
            Size badgeTextSize = TextRenderer.MeasureText(g, _selectedSession.StatusBadge, badgeFont, Size.Empty, TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
            int badgeW = Math.Min(fullTextW, Math.Max(66, badgeTextSize.Width + 12));
            Rectangle badgeRect = new Rectangle(memCardRect.Right - badgeW - 8, memCardRect.Y + 35, badgeW, 22);

            Color badgeBg = _selectedSession.IsPending ? Color.FromArgb(52, 38, 18) : (_selectedSession.IsCompleted ? Color.FromArgb(32, 42, 30) : Color.FromArgb(32, 38, 50));
            Color badgeFg = _selectedSession.IsPending ? Color.FromArgb(250, 204, 21) : (_selectedSession.IsCompleted ? PTUITheme.PrimaryLime : PTUITheme.Cyan);
            PTUITheme.DrawBadge(g, _selectedSession.StatusBadge, badgeRect, badgeBg, badgeFg, badgeFont, 5);

            int progressW = Math.Max(40, badgeRect.Left - textX - 6);
            TextRenderer.DrawText(g, _selectedSession.ProgressText, PTUITheme.FontSmall,
                new Rectangle(textX, memCardRect.Y + 36, progressW, 20), PTUITheme.PrimaryLime,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);

            // Section: THỜI GIAN & ĐỊA ĐIỂM
            int yLocation = 114;
            TextRenderer.DrawText(g, "THỜI GIAN & ĐỊA ĐIỂM", PTUITheme.FontSmallBold,
                new Rectangle(pad, yLocation, innerW, 16), PTUITheme.TextMuted,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);

            string timeTag = _selectedSession.IsToday
                ? $"{_selectedSession.TimeText} ({_selectedSession.DayName} - Hôm nay)"
                : $"{_selectedSession.TimeText} ({_selectedSession.DayName}, {_selectedSession.TrainingDate:dd/MM/yyyy})";

            TextRenderer.DrawText(g, timeTag, PTUITheme.FontSmallBold,
                new Rectangle(pad, yLocation + 18, innerW, 20), PTUITheme.TextWhite,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);

            TextRenderer.DrawText(g, _selectedSession.Location, PTUITheme.FontSmall,
                new Rectangle(pad, yLocation + 38, innerW, 18), PTUITheme.Cyan,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);

            // Section: NỘI DUNG & GHI CHÚ BUỔI TẬP
            int yLesson = 176;
            TextRenderer.DrawText(g, "NỘI DUNG & GHI CHÚ BUỔI TẬP", PTUITheme.FontSmallBold,
                new Rectangle(pad, yLesson, innerW, 16), PTUITheme.TextMuted,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);

            Rectangle lessonCard = new Rectangle(pad, yLesson + 18, innerW, 78);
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
            if (IsSelectedGroupClass())
            {
                OnOpenClassAttendanceRequested?.Invoke();
                return;
            }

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
