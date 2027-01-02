using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using QuanLyGym.BLL.Models;
using QuanLyGym.BLL.Services;

namespace QuanLyGym.UI.Forms.Admin
{
    public class ucAdminClassAttendance : UserControl
    {
        private static readonly Color BgColor = Color.FromArgb(244, 246, 250);
        private static readonly Color CardBg = Color.White;
        private static readonly Color ItemBg = Color.White;
        private static readonly Color BorderColor = Color.FromArgb(226, 232, 240);
        private static readonly Color TextColor = Color.FromArgb(15, 23, 42);
        private static readonly Color MutedColor = Color.FromArgb(100, 116, 139);
        private static readonly Color Blue = Color.FromArgb(37, 99, 235);
        private static readonly Color Cyan = Color.FromArgb(2, 132, 199);
        private static readonly Color Green = Color.FromArgb(22, 163, 74);
        private static readonly Color Red = Color.FromArgb(220, 38, 38);

        private Label _lblKpiTotal = null!;
        private Label _lblKpiAttended = null!;
        private Label _lblKpiWaiting = null!;
        private Label _lblKpiCancelled = null!;

        private TextBox _txtSearch = null!;
        private ComboBox _cboClass = null!;
        private ComboBox _cboStatus = null!;
        private CheckBox _chkUseDate = null!;
        private DateTimePicker _dtFilter = null!;

        private DataGridView _grid = null!;

        private List<GroupClassLookupDto> _classes = new();
        private bool _suppressFilterEvents = false;
        private int? _pendingClassFilterId;

        public event Action? OnNavigateToClasses;

        public ucAdminClassAttendance()
        {
            Name = "ucAdminClassAttendance";
            DoubleBuffered = true;
            Dock = DockStyle.Fill;
            BackColor = BgColor;

            BuildUI();
            LoadData();
        }

        public void FilterByClass(int classId)
        {
            _pendingClassFilterId = classId > 0 ? classId : null;
            LoadData();
        }

        private void BuildUI()
        {
            var pnlMain = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = BgColor,
                Padding = new Padding(18, 14, 18, 14)
            };
            Controls.Add(pnlMain);

            var pnlHeader = BuildHeaderBar();
            var sp1 = new Panel { Dock = DockStyle.Top, Height = 12, BackColor = Color.Transparent };
            var pnlKpis = BuildKpiStrip();
            var sp2 = new Panel { Dock = DockStyle.Top, Height = 12, BackColor = Color.Transparent };
            var pnlToolbar = BuildToolbar();
            var sp3 = new Panel { Dock = DockStyle.Top, Height = 12, BackColor = Color.Transparent };
            var pnlGrid = BuildGridSection();

            pnlMain.Controls.Add(pnlGrid);
            pnlMain.Controls.Add(sp3);
            pnlMain.Controls.Add(pnlToolbar);
            pnlMain.Controls.Add(sp2);
            pnlMain.Controls.Add(pnlKpis);
            pnlMain.Controls.Add(sp1);
            pnlMain.Controls.Add(pnlHeader);

            pnlHeader.SendToBack();
            sp1.SendToBack();
            pnlGrid.BringToFront();
        }

        private Panel BuildHeaderBar()
        {
            var pnl = new Panel { Dock = DockStyle.Top, Height = 58, BackColor = Color.Transparent };

            var pnlLeft = new Panel { Dock = DockStyle.Left, Width = 760, BackColor = Color.Transparent };
            var lblTitle = new Label
            {
                Text = "📋 ĐIỂM DANH THAM GIA LỚP",
                Font = new Font("Segoe UI Emoji", 13.5F, FontStyle.Bold),
                ForeColor = TextColor,
                Dock = DockStyle.Top,
                Height = 30,
                UseMnemonic = false
            };
            var lblSub = new Label
            {
                Text = "Hỗ trợ lễ tân tiếp nhận đăng ký lớp học tại quầy; quản lý danh sách học viên và điểm danh sĩ số từng buổi học.",
                Font = new Font("Segoe UI", 8.5F),
                ForeColor = MutedColor,
                Dock = DockStyle.Top,
                Height = 22,
                UseMnemonic = false
            };
            pnlLeft.Controls.Add(lblSub);
            pnlLeft.Controls.Add(lblTitle);
            pnl.Controls.Add(pnlLeft);

            var flpRight = new FlowLayoutPanel
            {
                Dock = DockStyle.Right,
                AutoSize = true,
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = false,
                BackColor = Color.Transparent,
                Padding = new Padding(0, 8, 0, 0)
            };

            var btnRegister = new Button
            {
                Text = "👤➕ Đăng Ký Học Viên Tại Quầy",
                Font = new Font("Segoe UI", 9F, FontStyle.Bold),
                ForeColor = Color.White,
                BackColor = Blue,
                FlatStyle = FlatStyle.Flat,
                Size = new Size(255, 38),
                Cursor = Cursors.Hand,
                Margin = new Padding(0, 0, 10, 0)
            };
            btnRegister.FlatAppearance.BorderSize = 0;
            btnRegister.Click += (s, e) => OpenRegisterModal();
            flpRight.Controls.Add(btnRegister);

            var btnGoClasses = new Button
            {
                Text = "📅 Xem Lịch Lớp Học",
                Font = new Font("Segoe UI", 9F, FontStyle.Bold),
                ForeColor = TextColor,
                BackColor = CardBg,
                FlatStyle = FlatStyle.Flat,
                Size = new Size(180, 38),
                Cursor = Cursors.Hand,
                Margin = new Padding(0)
            };
            btnGoClasses.FlatAppearance.BorderColor = BorderColor;
            btnGoClasses.Click += (s, e) =>
            {
                if (OnNavigateToClasses != null)
                {
                    OnNavigateToClasses.Invoke();
                }
                else
                {
                    var main = FindForm() as frmAdminMain;
                    var btn = main?.Controls.Find("btnNavGroupClass", true).FirstOrDefault() as Button;
                    btn?.PerformClick();
                }
            };
            flpRight.Controls.Add(btnGoClasses);

            pnl.Controls.Add(flpRight);
            return pnl;
        }

        private TableLayoutPanel BuildKpiStrip()
        {
            var tbl = new TableLayoutPanel
            {
                Dock = DockStyle.Top,
                Height = 84,
                RowCount = 1,
                ColumnCount = 4,
                BackColor = Color.Transparent,
                Margin = new Padding(0)
            };
            for (int i = 0; i < 4; i++)
                tbl.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25f));

            tbl.Controls.Add(CreateKpiCard("TỔNG LƯỢT ĐĂNG KÝ", "0", "👥", Blue, out _lblKpiTotal), 0, 0);
            tbl.Controls.Add(CreateKpiCard("ĐÃ CÓ MẶT (ATTENDED)", "0", "✔", Green, out _lblKpiAttended), 1, 0);
            tbl.Controls.Add(CreateKpiCard("CHỜ / VẮNG MẶT (ABSENT)", "0", "🕒", Cyan, out _lblKpiWaiting), 2, 0);
            tbl.Controls.Add(CreateKpiCard("ĐÃ HỦY (CANCELLED)", "0", "✕", Red, out _lblKpiCancelled), 3, 0);

            return tbl;
        }

        private Panel CreateKpiCard(string title, string val, string icon, Color accent, out Label outVal)
        {
            var pnl = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = CardBg,
                Margin = new Padding(4),
                Padding = new Padding(16, 12, 16, 10)
            };
            pnl.Paint += (s, e) =>
            {
                using var p = new Pen(BorderColor, 1f);
                e.Graphics.DrawRectangle(p, 0, 0, pnl.Width - 1, pnl.Height - 1);
            };

            var lblIcon = new Label
            {
                Text = icon,
                Font = new Font("Segoe UI Emoji", 13F, FontStyle.Bold),
                ForeColor = accent,
                BackColor = Color.FromArgb(30, accent.R, accent.G, accent.B),
                Dock = DockStyle.Right,
                Width = 42,
                TextAlign = ContentAlignment.MiddleCenter
            };

            var pnlLeft = new Panel { Dock = DockStyle.Fill, BackColor = Color.Transparent };
            var lblTitle = new Label
            {
                Text = title,
                Font = new Font("Segoe UI", 8F, FontStyle.Bold),
                ForeColor = MutedColor,
                Dock = DockStyle.Top,
                Height = 20
            };
            var lblVal = new Label
            {
                Text = val,
                Font = new Font("Segoe UI", 17F, FontStyle.Bold),
                ForeColor = accent,
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleLeft
            };
            outVal = lblVal;

            pnlLeft.Controls.Add(lblVal);
            pnlLeft.Controls.Add(lblTitle);
            pnl.Controls.Add(pnlLeft);
            pnl.Controls.Add(lblIcon);
            return pnl;
        }

        private Panel BuildToolbar()
        {
            var pnl = new Panel
            {
                Dock = DockStyle.Top,
                Height = 52,
                BackColor = CardBg,
                Padding = new Padding(12, 8, 12, 8)
            };
            pnl.Paint += (s, e) =>
            {
                using var p = new Pen(BorderColor, 1f);
                e.Graphics.DrawRectangle(p, 0, 0, pnl.Width - 1, pnl.Height - 1);
            };

            var flp = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = false,
                BackColor = Color.Transparent
            };

            var pnlSearch = new Panel
            {
                Width = 285,
                Height = 34,
                BackColor = ItemBg,
                Padding = new Padding(10, 7, 8, 4),
                Margin = new Padding(0, 0, 10, 0)
            };
            pnlSearch.Paint += (s, e) =>
            {
                using var p = new Pen(BorderColor, 1f);
                e.Graphics.DrawRectangle(p, 0, 0, pnlSearch.Width - 1, pnlSearch.Height - 1);
            };

            _txtSearch = new TextBox
            {
                BorderStyle = BorderStyle.None,
                BackColor = ItemBg,
                ForeColor = TextColor,
                Font = new Font("Segoe UI", 9F),
                Dock = DockStyle.Fill,
                PlaceholderText = "🔍 Tìm học viên, SĐT hoặc lớp..."
            };
            _txtSearch.TextChanged += (s, e) => { if (!_suppressFilterEvents) ApplyFilter(); };
            pnlSearch.Controls.Add(_txtSearch);
            flp.Controls.Add(pnlSearch);

            _cboClass = CreateDarkCombo(270);
            _cboClass.SelectedIndexChanged += (s, e) =>
            {
                if (_suppressFilterEvents) return;
                UpdateSummary();
                ApplyFilter();
            };
            flp.Controls.Add(_cboClass);

            _cboStatus = CreateDarkCombo(215);
            _cboStatus.Items.AddRange(new object[] { "-- Trạng thái điểm danh --", "Đã có mặt", "Chờ / Vắng", "Đã hủy" });
            _cboStatus.SelectedIndex = 0;
            _cboStatus.SelectedIndexChanged += (s, e) => { if (!_suppressFilterEvents) ApplyFilter(); };
            flp.Controls.Add(_cboStatus);

            _chkUseDate = new CheckBox
            {
                Text = "Ngày:",
                AutoSize = true,
                ForeColor = MutedColor,
                Font = new Font("Segoe UI", 8.5F),
                Margin = new Padding(0, 7, 4, 0)
            };
            _chkUseDate.CheckedChanged += (s, e) =>
            {
                _dtFilter.Enabled = _chkUseDate.Checked;
                if (!_suppressFilterEvents) ApplyFilter();
            };
            flp.Controls.Add(_chkUseDate);

            _dtFilter = new DateTimePicker
            {
                Width = 125,
                Format = DateTimePickerFormat.Custom,
                CustomFormat = "dd/MM/yyyy",
                Font = new Font("Segoe UI", 8.5F),
                Enabled = false,
                Margin = new Padding(0, 3, 10, 0)
            };
            _dtFilter.ValueChanged += (s, e) => { if (!_suppressFilterEvents && _chkUseDate.Checked) ApplyFilter(); };
            flp.Controls.Add(_dtFilter);

            var btnFilter = new Button
            {
                Text = "🔍 Lọc",
                Font = new Font("Segoe UI", 8.5F, FontStyle.Bold),
                ForeColor = Color.White,
                BackColor = Blue,
                FlatStyle = FlatStyle.Flat,
                Size = new Size(85, 34),
                Cursor = Cursors.Hand,
                Margin = new Padding(0, 0, 8, 0)
            };
            btnFilter.FlatAppearance.BorderColor = Blue;
            btnFilter.Click += (s, e) => ApplyFilter();
            flp.Controls.Add(btnFilter);

            var btnReset = new Button
            {
                Text = "🔄",
                Font = new Font("Segoe UI Emoji", 9.5F),
                ForeColor = Color.FromArgb(51, 65, 85),
                BackColor = Color.FromArgb(248, 250, 252),
                FlatStyle = FlatStyle.Flat,
                Size = new Size(38, 34),
                Cursor = Cursors.Hand,
                Margin = new Padding(0)
            };
            btnReset.FlatAppearance.BorderColor = BorderColor;
            btnReset.Click += (s, e) => ResetFilters();
            flp.Controls.Add(btnReset);

            pnl.Controls.Add(flp);
            return pnl;
        }

        private static ComboBox CreateDarkCombo(int width)
        {
            var cbo = new ComboBox
            {
                Width = width,
                Height = 34,
                BackColor = ItemBg,
                ForeColor = TextColor,
                Font = new Font("Segoe UI", 8.5F),
                DropDownStyle = ComboBoxStyle.DropDownList,
                FlatStyle = FlatStyle.Flat,
                DrawMode = DrawMode.OwnerDrawFixed,
                ItemHeight = 26,
                Margin = new Padding(0, 2, 10, 0)
            };
            cbo.DrawItem += (s, e) =>
            {
                if (e.Index < 0) return;
                bool selected = (e.State & DrawItemState.Selected) == DrawItemState.Selected;
                using var bg = new SolidBrush(selected ? Color.FromArgb(239, 246, 255) : ItemBg);
                using var fg = new SolidBrush(TextColor);
                e.Graphics.FillRectangle(bg, e.Bounds);
                string text = cbo.Items[e.Index]?.ToString() ?? "";
                var sf = new StringFormat { LineAlignment = StringAlignment.Center, Trimming = StringTrimming.EllipsisCharacter, FormatFlags = StringFormatFlags.NoWrap };
                e.Graphics.DrawString(text, cbo.Font, fg, new Rectangle(e.Bounds.X + 6, e.Bounds.Y, e.Bounds.Width - 10, e.Bounds.Height), sf);
            };
            return cbo;
        }

        private Panel BuildGridSection()
        {
            var pnl = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = CardBg,
                Padding = new Padding(1)
            };
            pnl.Paint += (s, e) =>
            {
                using var p = new Pen(BorderColor, 1f);
                e.Graphics.DrawRectangle(p, 0, 0, pnl.Width - 1, pnl.Height - 1);
            };

            _grid = new DataGridView
            {
                Dock = DockStyle.Fill,
                BackgroundColor = CardBg,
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
                RowTemplate = { Height = 76 }
            };

            _grid.ColumnHeadersDefaultCellStyle = new DataGridViewCellStyle
            {
                BackColor = Color.FromArgb(248, 250, 252),
                ForeColor = MutedColor,
                SelectionBackColor = Color.FromArgb(248, 250, 252),
                SelectionForeColor = MutedColor,
                Font = new Font("Segoe UI", 8F, FontStyle.Bold),
                Alignment = DataGridViewContentAlignment.MiddleLeft,
                Padding = new Padding(8, 0, 8, 0)
            };
            _grid.ColumnHeadersHeight = 38;
            _grid.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing;

            _grid.DefaultCellStyle = new DataGridViewCellStyle
            {
                BackColor = CardBg,
                ForeColor = TextColor,
                SelectionBackColor = Color.FromArgb(239, 246, 255),
                SelectionForeColor = TextColor,
                Font = new Font("Segoe UI", 8.5F),
                Padding = new Padding(6, 4, 6, 4)
            };

            _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "colCode", HeaderText = "MÃ ĐK", Width = 78 });
            _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "colMember", HeaderText = "HỌC VIÊN", Width = 190 });
            _grid.Columns.Add(new DataGridViewTextBoxColumn
            {
                Name = "colClass",
                HeaderText = "LỚP HỌC NHÓM",
                AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill,
                MinimumWidth = 230
            });
            _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "colPTRoom", HeaderText = "HLV / PHÒNG HỌC", Width = 235 });
            _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "colDate", HeaderText = "NGÀY ĐĂNG KÝ", Width = 180 });
            _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "colStatus", HeaderText = "TRẠNG THÁI", Width = 128 });
            _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "colAttendance", HeaderText = "ĐIỂM DANH (1-CLICK)", Width = 248 });
            _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "colActions", HeaderText = "XÓA", Width = 68 });

            _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "colDetails", HeaderText = "HỒ SƠ", Width = 88 });
            _grid.CellPainting += Grid_CellPainting;
            _grid.CellMouseClick += Grid_CellMouseClick;
            _grid.CellMouseMove += Grid_CellMouseMove;

            pnl.Controls.Add(_grid);
            return pnl;
        }

        public void LoadData()
        {
            try
            {
                GroupClassService.Instance.EnsureInitialized();
                LoadClassFilterOptions();
                UpdateSummary();
                ApplyFilter();
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Lỗi khi nạp dữ liệu điểm danh: {ex.Message}", "Lỗi", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void LoadClassFilterOptions()
        {
            _suppressFilterEvents = true;
            try
            {
                int prevClassId = _pendingClassFilterId
                    ?? (_cboClass.SelectedIndex > 0 && _cboClass.SelectedIndex - 1 < _classes.Count
                        ? _classes[_cboClass.SelectedIndex - 1].ClassID
                        : 0);
                _pendingClassFilterId = null;

                _classes = GroupClassService.Instance.GetClassLookups();
                _cboClass.Items.Clear();
                _cboClass.Items.Add("-- Tất cả lớp học nhóm --");

                int selIdx = 0;
                for (int i = 0; i < _classes.Count; i++)
                {
                    _cboClass.Items.Add(_classes[i].DisplayText);
                    if (_classes[i].ClassID == prevClassId) selIdx = i + 1;
                }
                _cboClass.SelectedIndex = selIdx;
            }
            finally
            {
                _suppressFilterEvents = false;
            }
        }

        private int? GetSelectedClassId()
        {
            if (_cboClass.SelectedIndex > 0 && _cboClass.SelectedIndex - 1 < _classes.Count)
                return _classes[_cboClass.SelectedIndex - 1].ClassID;
            return null;
        }

        private void UpdateSummary()
        {
            var sum = GroupClassService.Instance.GetAttendanceSummary(GetSelectedClassId());
            _lblKpiTotal.Text = sum.TotalEnrollments.ToString();
            _lblKpiAttended.Text = sum.AttendedCount.ToString();
            _lblKpiWaiting.Text = sum.AbsentOrWaitingCount.ToString();
            _lblKpiCancelled.Text = sum.CancelledCount.ToString();
        }

        private void ApplyFilter()
        {
            string statusFilter = _cboStatus.SelectedIndex switch
            {
                1 => "Attended",
                2 => "Absent",
                3 => "Cancelled",
                _ => "Tất cả"
            };

            var filter = new ClassAttendanceFilterDto
            {
                Keyword = _txtSearch.Text.Trim(),
                ClassID = GetSelectedClassId(),
                Status = statusFilter,
                SpecificDate = _chkUseDate.Checked ? _dtFilter.Value.Date : null
            };

            var list = GroupClassService.Instance.GetEnrollments(filter);
            _grid.Rows.Clear();
            foreach (var item in list)
            {
                int idx = _grid.Rows.Add(item.RegCode, item.MemberName, item.ClassName, item.PTName, item.EnrollmentDateDisplay, item.StatusDisplay, "", "", "");
                _grid.Rows[idx].Tag = item;
            }
        }

        private void ResetFilters()
        {
            _suppressFilterEvents = true;
            try
            {
                _txtSearch.Text = "";
                _cboClass.SelectedIndex = 0;
                _cboStatus.SelectedIndex = 0;
                _chkUseDate.Checked = false;
            }
            finally
            {
                _suppressFilterEvents = false;
            }
            UpdateSummary();
            ApplyFilter();
        }

        private void Grid_CellPainting(object? sender, DataGridViewCellPaintingEventArgs e)
        {
            if (e.Graphics == null || e.RowIndex < 0 || e.RowIndex >= _grid.Rows.Count) return;
            if (_grid.Rows[e.RowIndex].Tag is not ClassRegistrationDto item) return;

            e.PaintBackground(e.ClipBounds, true);

            if (e.ColumnIndex == _grid.Columns["colCode"].Index)
            {
                var rect = new Rectangle(e.CellBounds.X + 10, e.CellBounds.Y + 18, 48, 26);
                using (var b = new SolidBrush(Color.FromArgb(248, 250, 252))) e.Graphics.FillRectangle(b, rect);
                using (var p = new Pen(BorderColor, 1f)) e.Graphics.DrawRectangle(p, rect);
                using (var b = new SolidBrush(TextColor))
                using (var f = new Font("Segoe UI", 8.2F, FontStyle.Bold))
                {
                    var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
                    e.Graphics.DrawString(item.RegCode, f, b, rect, sf);
                }
                e.Handled = true;
                return;
            }

            if (e.ColumnIndex == _grid.Columns["colMember"].Index)
            {
                using var fName = new Font("Segoe UI", 9F, FontStyle.Bold);
                using var fPhone = new Font("Segoe UI", 8F);
                using var bName = new SolidBrush(TextColor);
                using var bPhone = new SolidBrush(MutedColor);

                e.Graphics.DrawString(item.MemberName, fName, bName, e.CellBounds.X + 8, e.CellBounds.Y + 11);
                e.Graphics.DrawString($"SĐT: {item.MemberPhone}", fPhone, bPhone, e.CellBounds.X + 8, e.CellBounds.Y + 33);
                e.Handled = true;
                return;
            }

            if (e.ColumnIndex == _grid.Columns["colClass"].Index)
            {
                var r1 = new Rectangle(e.CellBounds.X + 8, e.CellBounds.Y + 7, e.CellBounds.Width - 16, 20);
                var r2 = new Rectangle(e.CellBounds.X + 8, e.CellBounds.Y + 29, e.CellBounds.Width - 16, 18);
                var r3 = new Rectangle(e.CellBounds.X + 8, e.CellBounds.Y + 50, e.CellBounds.Width - 16, 18);

                using var fCls = new Font("Segoe UI", 8.8F, FontStyle.Bold);
                using var fSch = new Font("Segoe UI", 7.8F);
                using var bCls = new SolidBrush(Blue);
                using var bSch = new SolidBrush(MutedColor);
                using var bBranch = new SolidBrush(Cyan);
                var sf = new StringFormat { Trimming = StringTrimming.EllipsisCharacter, FormatFlags = StringFormatFlags.NoWrap };

                e.Graphics.DrawString(item.ClassName, fCls, bCls, r1, sf);
                e.Graphics.DrawString(item.ScheduleDisplay, fSch, bSch, r2, sf);
                e.Graphics.DrawString($"Chi nhánh: {item.BranchName}", fSch, bBranch, r3, sf);
                e.Handled = true;
                return;
            }

            if (e.ColumnIndex == _grid.Columns["colPTRoom"].Index)
            {
                var r1 = new Rectangle(e.CellBounds.X + 8, e.CellBounds.Y + 11, e.CellBounds.Width - 16, 20);
                var r2 = new Rectangle(e.CellBounds.X + 8, e.CellBounds.Y + 33, e.CellBounds.Width - 16, 18);

                using var fPT = new Font("Segoe UI", 8.5F, FontStyle.Bold);
                using var fRm = new Font("Segoe UI", 7.8F);
                using var bPT = new SolidBrush(TextColor);
                using var bRm = new SolidBrush(MutedColor);
                var sf = new StringFormat { Trimming = StringTrimming.EllipsisCharacter, FormatFlags = StringFormatFlags.NoWrap };

                e.Graphics.DrawString($"HLV: {item.PTName}", fPT, bPT, r1, sf);
                e.Graphics.DrawString($"Phòng: {item.RoomName}", fRm, bRm, r2, sf);
                e.Handled = true;
                return;
            }

            if (e.ColumnIndex == _grid.Columns["colDate"].Index)
            {
                var r1 = new Rectangle(e.CellBounds.X + 8, e.CellBounds.Y + 11, e.CellBounds.Width - 16, 20);
                var r2 = new Rectangle(e.CellBounds.X + 8, e.CellBounds.Y + 33, e.CellBounds.Width - 16, 18);

                using var fD = new Font("Segoe UI", 8.5F, FontStyle.Bold);
                using var fN = new Font("Segoe UI", 7.8F);
                using var bD = new SolidBrush(TextColor);
                using var bN = new SolidBrush(MutedColor);
                var sf = new StringFormat { Trimming = StringTrimming.EllipsisCharacter, FormatFlags = StringFormatFlags.NoWrap };

                e.Graphics.DrawString(item.EnrollmentDateDisplay, fD, bD, r1, sf);
                e.Graphics.DrawString($"Ghi chú: {item.Note}", fN, bN, r2, sf);
                e.Handled = true;
                return;
            }

            if (e.ColumnIndex == _grid.Columns["colStatus"].Index)
            {
                Color bg, border, fg;
                string txt;
                if (item.AttendanceStatus == "Attended")
                {
                    bg = Color.FromArgb(220, 252, 231);
                    border = Color.FromArgb(134, 239, 172);
                    fg = Color.FromArgb(21, 128, 61);
                    txt = "✓ Đã có mặt";
                }
                else if (item.AttendanceStatus == "Absent")
                {
                    bg = Color.FromArgb(239, 246, 255);
                    border = Color.FromArgb(147, 197, 253);
                    fg = Color.FromArgb(29, 78, 216);
                    txt = "• Chờ / Vắng";
                }
                else
                {
                    bg = Color.FromArgb(254, 226, 226);
                    border = Color.FromArgb(252, 165, 165);
                    fg = Color.FromArgb(185, 28, 28);
                    txt = "✕ Đã hủy";
                }

                int bw = 110;
                int bh = 26;
                var rect = new Rectangle(
                    e.CellBounds.X + (e.CellBounds.Width - bw) / 2,
                    e.CellBounds.Y + (e.CellBounds.Height - bh) / 2,
                    bw, bh);

                using (var b = new SolidBrush(bg)) e.Graphics.FillRectangle(b, rect);
                using (var p = new Pen(border, 1f)) e.Graphics.DrawRectangle(p, rect);
                using (var b = new SolidBrush(fg))
                using (var f = new Font("Segoe UI", 7.6F, FontStyle.Bold))
                {
                    var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
                    e.Graphics.DrawString(txt, f, b, rect, sf);
                }
                e.Handled = true;
                return;
            }

            if (e.ColumnIndex == _grid.Columns["colAttendance"].Index)
            {
                var rects = GetOneClickRects(e.CellBounds);
                DrawTogglePill(e.Graphics, rects[0], "✓ Có mặt", item.AttendanceStatus == "Attended", Green);
                DrawTogglePill(e.Graphics, rects[1], "• Chờ", item.AttendanceStatus == "Absent", Blue);
                DrawTogglePill(e.Graphics, rects[2], "✕ Hủy", item.AttendanceStatus == "Cancelled", Red);
                e.Handled = true;
                return;
            }

            if (e.ColumnIndex == _grid.Columns["colDetails"].Index)
            {
                var rect = GetDetailsRect(e.CellBounds);
                using (var b = new SolidBrush(Color.FromArgb(239, 246, 255))) e.Graphics.FillRectangle(b, rect);
                using (var p = new Pen(Color.FromArgb(147, 197, 253), 1f)) e.Graphics.DrawRectangle(p, rect);
                using (var f = new Font("Segoe UI", 7.8F, FontStyle.Bold))
                using (var b = new SolidBrush(Color.FromArgb(29, 78, 216)))
                {
                    var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
                    e.Graphics.DrawString("Chi tiết", f, b, rect, sf);
                }
                e.Handled = true;
                return;
            }

            if (e.ColumnIndex == _grid.Columns["colActions"].Index)
            {
                var delRect = GetDeleteRect(e.CellBounds);
                using (var b = new SolidBrush(Color.FromArgb(254, 226, 226))) e.Graphics.FillRectangle(b, delRect);
                using (var p = new Pen(Color.FromArgb(252, 165, 165), 1f)) e.Graphics.DrawRectangle(p, delRect);
                using (var f = new Font("Segoe UI", 9.5F, FontStyle.Bold))
                using (var b = new SolidBrush(Red))
                {
                    var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
                    e.Graphics.DrawString("✕", f, b, delRect, sf);
                }
                e.Handled = true;
            }
        }

        private static Rectangle[] GetOneClickRects(Rectangle cellBounds)
        {
            int w0 = 78;
            int w1 = 68;
            int w2 = 64;
            int gap = 5;
            int h = 28;
            int totalW = w0 + w1 + w2 + 2 * gap;
            int startX = cellBounds.X + Math.Max(6, (cellBounds.Width - totalW) / 2);
            int y = cellBounds.Y + (cellBounds.Height - h) / 2;

            return new[]
            {
                new Rectangle(startX, y, w0, h),
                new Rectangle(startX + w0 + gap, y, w1, h),
                new Rectangle(startX + w0 + gap + w1 + gap, y, w2, h)
            };
        }

        private static Rectangle GetDeleteRect(Rectangle cellBounds)
        {
            int size = 30;
            return new Rectangle(
                cellBounds.X + (cellBounds.Width - size) / 2,
                cellBounds.Y + (cellBounds.Height - size) / 2,
                size, size);
        }

        private static void DrawTogglePill(Graphics g, Rectangle rect, string text, bool active, Color accent)
        {
            Color bg = active ? accent : Color.FromArgb(248, 250, 252);
            Color fg = active ? Color.White : accent;
            Color border = active ? accent : Color.FromArgb(120, accent.R, accent.G, accent.B);

            using (var b = new SolidBrush(bg)) g.FillRectangle(b, rect);
            using (var p = new Pen(border, 1f)) g.DrawRectangle(p, rect);
            using (var b = new SolidBrush(fg))
            using (var f = new Font("Segoe UI", 7.8F, FontStyle.Bold))
            {
                var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
                g.DrawString(text, f, b, rect, sf);
            }
        }

        private void Grid_CellMouseMove(object? sender, DataGridViewCellMouseEventArgs e)
        {
            if (e.RowIndex >= 0 && (e.ColumnIndex == _grid.Columns["colAttendance"].Index || e.ColumnIndex == _grid.Columns["colActions"].Index || e.ColumnIndex == _grid.Columns["colDetails"].Index))
                _grid.Cursor = Cursors.Hand;
            else
                _grid.Cursor = Cursors.Default;
        }

        private void Grid_CellMouseClick(object? sender, DataGridViewCellMouseEventArgs e)
        {
            if (e.RowIndex < 0) return;
            if (_grid.Rows[e.RowIndex].Tag is not ClassRegistrationDto item) return;

            if (e.ColumnIndex == _grid.Columns["colAttendance"].Index)
            {
                var cellRect = _grid.GetCellDisplayRectangle(e.ColumnIndex, e.RowIndex, false);
                var clickPt = new Point(cellRect.X + e.X, cellRect.Y + e.Y);
                var rects = GetOneClickRects(cellRect);

                string? targetStatus = null;
                if (rects[0].Contains(clickPt)) targetStatus = "Attended";
                else if (rects[1].Contains(clickPt)) targetStatus = "Absent";
                else if (rects[2].Contains(clickPt)) targetStatus = "Cancelled";

                if (targetStatus != null && targetStatus != item.AttendanceStatus)
                {
                    var res = GroupClassService.Instance.UpdateAttendanceStatus(item.EnrollmentID, targetStatus);
                    if (res.Success)
                    {
                        item.AttendanceStatus = targetStatus;
                        UpdateSummary();
                        _grid.InvalidateRow(e.RowIndex);
                    }
                    else
                    {
                        MessageBox.Show(res.Message, "Thông báo", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    }
                }
            }
            else if (e.ColumnIndex == _grid.Columns["colDetails"].Index)
            {
                var cellRect = _grid.GetCellDisplayRectangle(e.ColumnIndex, e.RowIndex, false);
                var clickPt = new Point(cellRect.X + e.X, cellRect.Y + e.Y);
                if (GetDetailsRect(cellRect).Contains(clickPt)) ShowMemberDetails(item);
            }
            else if (e.ColumnIndex == _grid.Columns["colActions"].Index)
            {
                var cellRect = _grid.GetCellDisplayRectangle(e.ColumnIndex, e.RowIndex, false);
                var clickPt = new Point(cellRect.X + e.X, cellRect.Y + e.Y);
                if (GetDeleteRect(cellRect).Contains(clickPt))
                {
                    var confirm = MessageBox.Show(
                        $"Xóa lượt đăng ký của học viên '{item.MemberName}' khỏi lớp '{item.ClassName}'?",
                        "Xác nhận xóa",
                        MessageBoxButtons.YesNo,
                        MessageBoxIcon.Warning);

                    if (confirm == DialogResult.Yes)
                    {
                        var res = GroupClassService.Instance.DeleteEnrollment(item.EnrollmentID);
                        if (res.Success)
                        {
                            LoadData();
                        }
                        else
                        {
                            MessageBox.Show(res.Message, "Lỗi", MessageBoxButtons.OK, MessageBoxIcon.Error);
                        }
                    }
                }
            }
        }

        private static Rectangle GetDetailsRect(Rectangle cellBounds)
        {
            const int width = 68;
            const int height = 28;
            return new Rectangle(cellBounds.X + (cellBounds.Width - width) / 2,
                cellBounds.Y + (cellBounds.Height - height) / 2, width, height);
        }

        private void ShowMemberDetails(ClassRegistrationDto item)
        {
            using var dialog = new Form
            {
                Text = "Thông tin hội viên đăng ký lớp",
                FormBorderStyle = FormBorderStyle.FixedDialog,
                StartPosition = FormStartPosition.CenterParent,
                ClientSize = new Size(470, 430),
                BackColor = CardBg,
                ForeColor = TextColor,
                MinimizeBox = false,
                MaximizeBox = false,
                ShowInTaskbar = false
            };

            var title = new Label
            {
                Text = item.MemberName,
                Font = new Font("Segoe UI", 14F, FontStyle.Bold),
                ForeColor = TextColor,
                Dock = DockStyle.Top,
                Height = 48,
                Padding = new Padding(18, 12, 0, 0)
            };
            dialog.Controls.Add(title);

            var details = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 2,
                RowCount = 10,
                Padding = new Padding(18, 4, 18, 8),
                BackColor = CardBg
            };
            details.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 140));
            details.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            string birthDate = item.MemberDateOfBirth.HasValue && item.MemberDateOfBirth.Value.Year > 1900
                ? item.MemberDateOfBirth.Value.ToString("dd/MM/yyyy") : "Chưa cập nhật";
            string[][] rows =
            {
                new[] { "Mã hội viên", $"#{item.MemberID}" },
                new[] { "Số điện thoại", EmptyAsDash(item.MemberPhone) },
                new[] { "Email", EmptyAsDash(item.MemberEmail) },
                new[] { "Giới tính", EmptyAsDash(item.MemberGender) },
                new[] { "Ngày sinh", birthDate },
                new[] { "Địa chỉ", EmptyAsDash(item.MemberAddress) },
                new[] { "Chi nhánh hội viên", EmptyAsDash(item.MemberBranchName) },
                new[] { "Lớp đăng ký", $"{item.ClassName} · {item.EnrollmentDateDisplay}" },
                new[] { "Chi nhánh lớp", EmptyAsDash(item.BranchName) },
                new[] { "Phòng tập", EmptyAsDash(item.RoomName) }
            };
            for (int i = 0; i < rows.Length; i++)
            {
                details.RowStyles.Add(new RowStyle(SizeType.Percent, 10F));
                details.Controls.Add(new Label { Text = rows[i][0], ForeColor = MutedColor, Font = new Font("Segoe UI", 9F), Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft }, 0, i);
                details.Controls.Add(new Label { Text = rows[i][1], ForeColor = TextColor, Font = new Font("Segoe UI", 9F), Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft, AutoEllipsis = true }, 1, i);
            }
            dialog.Controls.Add(details);

            var close = new Button
            {
                Text = "Đóng",
                DialogResult = DialogResult.Cancel,
                BackColor = Color.FromArgb(248, 250, 252),
                ForeColor = TextColor,
                FlatStyle = FlatStyle.Flat,
                Size = new Size(88, 34),
                Anchor = AnchorStyles.Bottom | AnchorStyles.Right,
                Location = new Point(dialog.ClientSize.Width - 106, dialog.ClientSize.Height - 46)
            };
            close.FlatAppearance.BorderColor = BorderColor;
            dialog.Controls.Add(close);
            dialog.CancelButton = close;
            dialog.ShowDialog(FindForm());
        }

        private static string EmptyAsDash(string? value) => string.IsNullOrWhiteSpace(value) ? "Chưa cập nhật" : value;

        private void OpenRegisterModal()
        {
            using var frm = new frmClassRegister(GetSelectedClassId());
            if (frm.ShowDialog(FindForm()) == DialogResult.OK)
            {
                LoadData();
                MessageBox.Show("Đăng ký học viên vào lớp thành công!", "Thành công", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
        }
    }
}
