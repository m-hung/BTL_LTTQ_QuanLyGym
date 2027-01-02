using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using QuanLyGym.BLL.Models;
using QuanLyGym.BLL.Services;

namespace QuanLyGym.UI.Forms.Admin
{
    public class ucAdminGroupClass : UserControl
    {
        private static readonly Color BgColor = Color.FromArgb(244, 246, 250);
        private static readonly Color CardBg = Color.White;
        private static readonly Color ItemBg = Color.White;
        private static readonly Color BorderColor = Color.FromArgb(226, 232, 240);
        private static readonly Color TextColor = Color.FromArgb(15, 23, 42);
        private static readonly Color MutedColor = Color.FromArgb(100, 116, 139);
        private static readonly Color Orange = Color.FromArgb(249, 115, 22);
        private static readonly Color Blue = Color.FromArgb(37, 99, 235);
        private static readonly Color Cyan = Color.FromArgb(2, 132, 199);
        private static readonly Color Green = Color.FromArgb(22, 163, 74);
        private static readonly Color Red = Color.FromArgb(220, 38, 38);
        private static readonly Color Yellow = Color.FromArgb(217, 119, 6);

        private Label _lblKpiTotal = null!;
        private Label _lblKpiOpen = null!;
        private Label _lblKpiFull = null!;
        private Label _lblKpiClosed = null!;

        private TextBox _txtSearch = null!;
        private ComboBox _cboPT = null!;
        private ComboBox _cboRoom = null!;
        private ComboBox _cboBranch = null!;
        private ComboBox _cboStatus = null!;

        private DataGridView _grid = null!;

        private List<PTLookupDto> _pts = new();
        private List<RoomLookupDto> _rooms = new();
        private bool _suppressFilterEvents = false;

        public event Action<int>? OnNavigateToAttendance;

        public ucAdminGroupClass()
        {
            Name = "ucAdminGroupClass";
            DoubleBuffered = true;
            Dock = DockStyle.Fill;
            BackColor = BgColor;

            BuildUI();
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

            var pnlLeft = new Panel { Dock = DockStyle.Left, Width = 780, BackColor = Color.Transparent };
            var lblTitle = new Label
            {
                Text = "👥 QUẢN LÝ LỚP HỌC NHÓM (GROUP CLASSES)",
                Font = new Font("Segoe UI Emoji", 13.5F, FontStyle.Bold),
                ForeColor = TextColor,
                Dock = DockStyle.Top,
                Height = 30,
                UseMnemonic = false
            };
            var lblSub = new Label
            {
                Text = "Quản lý các lớp Yoga, Zumba, HIIT, Spinning, BodyPump, phân công HLV và kiểm soát sĩ số phòng học.",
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

            var btnCreate = new Button
            {
                Text = "➕ Tạo Lớp Học Mới",
                Font = new Font("Segoe UI", 9F, FontStyle.Bold),
                ForeColor = Color.White,
                BackColor = Blue,
                FlatStyle = FlatStyle.Flat,
                Size = new Size(175, 38),
                Cursor = Cursors.Hand,
                Margin = new Padding(0, 0, 10, 0)
            };
            btnCreate.FlatAppearance.BorderSize = 0;
            btnCreate.Click += (s, e) => AddNewClass();
            flpRight.Controls.Add(btnCreate);

            var btnGoAttendance = new Button
            {
                Text = "📋 Điểm Danh Tham Gia Lớp",
                Font = new Font("Segoe UI", 9F, FontStyle.Bold),
                ForeColor = TextColor,
                BackColor = CardBg,
                FlatStyle = FlatStyle.Flat,
                Size = new Size(230, 38),
                Cursor = Cursors.Hand,
                Margin = new Padding(0)
            };
            btnGoAttendance.FlatAppearance.BorderColor = BorderColor;
            btnGoAttendance.Click += (s, e) =>
            {
                if (OnNavigateToAttendance != null)
                {
                    OnNavigateToAttendance.Invoke(0);
                }
                else
                {
                    var main = FindForm() as frmAdminMain;
                    var btn = main?.Controls.Find("btnNavClassAttendance", true).FirstOrDefault() as Button;
                    btn?.PerformClick();
                }
            };
            flpRight.Controls.Add(btnGoAttendance);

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

            tbl.Controls.Add(CreateKpiCard("TỔNG SỐ LỚP HỌC", "0", "📅", Blue, out _lblKpiTotal), 0, 0);
            tbl.Controls.Add(CreateKpiCard("ĐANG MỞ ĐĂNG KÝ", "0", "🚪", Green, out _lblKpiOpen), 1, 0);
            tbl.Controls.Add(CreateKpiCard("ĐÃ ĐẦY SĨ SỐ", "0", "👥", Yellow, out _lblKpiFull), 2, 0);
            tbl.Controls.Add(CreateKpiCard("ĐÃ ĐÓNG / TẠM NGƯNG", "0", "✔", MutedColor, out _lblKpiClosed), 3, 0);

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
                Font = new Font("Segoe UI Emoji", 13F),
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
                ForeColor = accent == MutedColor ? TextColor : accent,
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
                Width = 310,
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
                PlaceholderText = "🔍 Tìm tên lớp hoặc lịch học..."
            };
            _txtSearch.TextChanged += (s, e) => { if (!_suppressFilterEvents) ApplyFilter(); };
            pnlSearch.Controls.Add(_txtSearch);
            flp.Controls.Add(pnlSearch);

            _cboPT = CreateFilterCombo(235);
            _cboPT.SelectedIndexChanged += (s, e) => { if (!_suppressFilterEvents) ApplyFilter(); };
            flp.Controls.Add(_cboPT);

            _cboRoom = CreateFilterCombo(255);
            _cboRoom.SelectedIndexChanged += (s, e) => { if (!_suppressFilterEvents) ApplyFilter(); };
            flp.Controls.Add(_cboRoom);

            _cboBranch = CreateFilterCombo(220);
            _cboBranch.SelectedIndexChanged += (s, e) => { if (!_suppressFilterEvents) ApplyFilter(); };
            flp.Controls.Add(_cboBranch);

            _cboStatus = CreateFilterCombo(165);
            _cboStatus.Items.AddRange(new object[] { "-- Trạng thái --", "Mở ĐK", "Đã đầy", "Đã đóng" });
            _cboStatus.SelectedIndex = 0;
            _cboStatus.SelectedIndexChanged += (s, e) => { if (!_suppressFilterEvents) ApplyFilter(); };
            flp.Controls.Add(_cboStatus);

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

        private static ComboBox CreateFilterCombo(int width)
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

            _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "colImage", HeaderText = "ẢNH", Width = 78 });
            _grid.Columns.Add(new DataGridViewTextBoxColumn
            {
                Name = "colName",
                HeaderText = "TÊN LỚP HỌC",
                AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill,
                MinimumWidth = 240
            });
            _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "colPT", HeaderText = "HLV PHỤ TRÁCH", Width = 190 });
            _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "colRoom", HeaderText = "PHÒNG HỌC / STUDIO", Width = 215 });
            _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "colSchedule", HeaderText = "LỊCH HỌC (THỨ & GIỜ)", Width = 225 });
            _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "colCapacity", HeaderText = "SĨ SỐ (H.TẠI / MAX)", Width = 160 });
            _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "colStatus", HeaderText = "TRẠNG THÁI", Width = 124 });
            _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "colActions", HeaderText = "THAO TÁC", Width = 165 });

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
                LoadFilterLookups();
                UpdateSummary();
                ApplyFilter();
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Lỗi khi nạp dữ liệu lớp học nhóm: {ex.Message}", "Lỗi", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void LoadFilterLookups()
        {
            _suppressFilterEvents = true;
            try
            {
                int prevPT = _cboPT.SelectedIndex > 0 && _cboPT.SelectedIndex - 1 < _pts.Count ? _pts[_cboPT.SelectedIndex - 1].PTID : 0;
                int prevRoom = _cboRoom.SelectedIndex > 0 && _cboRoom.SelectedIndex - 1 < _rooms.Count ? _rooms[_cboRoom.SelectedIndex - 1].RoomID : 0;
                int prevBranch = _cboBranch.SelectedIndex > 0 ? _rooms.Where(r => r.BranchID.HasValue).Select(r => new { r.BranchID, r.BranchName }).Distinct().ToList().ElementAtOrDefault(_cboBranch.SelectedIndex - 1)?.BranchID ?? 0 : 0;

                _pts = GroupClassService.Instance.GetPTLookups();
                _cboPT.Items.Clear();
                _cboPT.Items.Add("-- Tất cả HLV đứng lớp --");
                int ptSel = 0;
                for (int i = 0; i < _pts.Count; i++)
                {
                    _cboPT.Items.Add(_pts[i].FullName);
                    if (_pts[i].PTID == prevPT) ptSel = i + 1;
                }
                _cboPT.SelectedIndex = ptSel;

                _rooms = GroupClassService.Instance.GetRoomLookups();
                _cboRoom.Items.Clear();
                _cboRoom.Items.Add("-- Tất cả phòng tập --");
                int rmSel = 0;
                for (int i = 0; i < _rooms.Count; i++)
                {
                    _cboRoom.Items.Add(_rooms[i].RoomName);
                    if (_rooms[i].RoomID == prevRoom) rmSel = i + 1;
                }
                _cboRoom.SelectedIndex = rmSel;

                var branches = _rooms.Where(r => r.BranchID.HasValue).GroupBy(r => r.BranchID).Select(g => g.First()).OrderBy(r => r.BranchName).ToList();
                _cboBranch.Items.Clear();
                _cboBranch.Items.Add("-- Tất cả chi nhánh --");
                int branchSel = 0;
                for (int i = 0; i < branches.Count; i++)
                {
                    _cboBranch.Items.Add(branches[i].BranchName);
                    if (branches[i].BranchID == prevBranch) branchSel = i + 1;
                }
                _cboBranch.SelectedIndex = branchSel;
            }
            finally
            {
                _suppressFilterEvents = false;
            }
        }

        private void UpdateSummary()
        {
            var sum = GroupClassService.Instance.GetClassSummary();
            _lblKpiTotal.Text = sum.TotalClasses.ToString();
            _lblKpiOpen.Text = sum.OpenClasses.ToString();
            _lblKpiFull.Text = sum.FullClasses.ToString();
            _lblKpiClosed.Text = sum.ClosedClasses.ToString();
        }

        private void ApplyFilter()
        {
            var filter = new GroupClassFilterDto
            {
                Keyword = _txtSearch.Text.Trim(),
                PTID = _cboPT.SelectedIndex > 0 && _cboPT.SelectedIndex - 1 < _pts.Count
                    ? _pts[_cboPT.SelectedIndex - 1].PTID
                    : null,
                RoomID = _cboRoom.SelectedIndex > 0 && _cboRoom.SelectedIndex - 1 < _rooms.Count
                    ? _rooms[_cboRoom.SelectedIndex - 1].RoomID
                    : null,
                BranchID = _cboBranch.SelectedIndex > 0
                    ? _rooms.Where(r => r.BranchID.HasValue).GroupBy(r => r.BranchID).Select(g => g.First()).OrderBy(r => r.BranchName).ElementAtOrDefault(_cboBranch.SelectedIndex - 1)?.BranchID
                    : null,
                Status = _cboStatus.SelectedIndex > 0 ? (_cboStatus.SelectedItem?.ToString() ?? "Tất cả") : "Tất cả"
            };

            var list = GroupClassService.Instance.GetGroupClasses(filter);
            _grid.Rows.Clear();
            foreach (var item in list)
            {
                int idx = _grid.Rows.Add("", item.ClassName, item.PTName, item.RoomName, item.ScheduleDisplay, item.CapacityDisplay, item.StatusText, "");
                _grid.Rows[idx].Tag = item;
            }
        }

        private void ResetFilters()
        {
            _suppressFilterEvents = true;
            try
            {
                _txtSearch.Text = "";
                _cboPT.SelectedIndex = 0;
                _cboRoom.SelectedIndex = 0;
                _cboBranch.SelectedIndex = 0;
                _cboStatus.SelectedIndex = 0;
            }
            finally
            {
                _suppressFilterEvents = false;
            }
            ApplyFilter();
        }

        private void Grid_CellPainting(object? sender, DataGridViewCellPaintingEventArgs e)
        {
            if (e.Graphics == null || e.RowIndex < 0 || e.RowIndex >= _grid.Rows.Count) return;
            if (_grid.Rows[e.RowIndex].Tag is not GroupClassDto item) return;

            e.PaintBackground(e.ClipBounds, true);

            if (e.ColumnIndex == _grid.Columns["colImage"].Index)
            {
                PaintClassThumbnail(e.Graphics, e.CellBounds, item.ClassType);
                e.Handled = true;
                return;
            }

            if (e.ColumnIndex == _grid.Columns["colName"].Index)
            {
                var titleRect = new Rectangle(e.CellBounds.X + 8, e.CellBounds.Y + 8, e.CellBounds.Width - 16, 20);
                var descRect = new Rectangle(e.CellBounds.X + 8, e.CellBounds.Y + 29, e.CellBounds.Width - 16, 38);

                using var fTitle = new Font("Segoe UI", 9F, FontStyle.Bold);
                using var fDesc = new Font("Segoe UI", 7.8F);
                using var bTitle = new SolidBrush(TextColor);
                using var bDesc = new SolidBrush(MutedColor);
                var sf = new StringFormat { Trimming = StringTrimming.EllipsisWord };

                e.Graphics.DrawString(item.ClassName, fTitle, bTitle, titleRect, sf);
                e.Graphics.DrawString(item.Description, fDesc, bDesc, descRect, sf);
                e.Handled = true;
                return;
            }

            if (e.ColumnIndex == _grid.Columns["colPT"].Index)
            {
                var ptRect = new Rectangle(e.CellBounds.X + 8, e.CellBounds.Y + 12, e.CellBounds.Width - 16, 20);
                var specRect = new Rectangle(e.CellBounds.X + 8, e.CellBounds.Y + 34, e.CellBounds.Width - 16, 34);

                using var fPT = new Font("Segoe UI", 9F, FontStyle.Bold);
                using var fSpec = new Font("Segoe UI", 7.8F);
                using var bPT = new SolidBrush(TextColor);
                using var bSpec = new SolidBrush(MutedColor);
                var sf = new StringFormat { Trimming = StringTrimming.EllipsisWord };

                e.Graphics.DrawString(item.PTName, fPT, bPT, ptRect, sf);
                e.Graphics.DrawString(item.PTSpecialization, fSpec, bSpec, specRect, sf);
                e.Handled = true;
                return;
            }

            if (e.ColumnIndex == _grid.Columns["colRoom"].Index)
            {
                var pillRect = new Rectangle(e.CellBounds.X + 8, e.CellBounds.Y + 14, e.CellBounds.Width - 16, 26);
                using (var bg = new SolidBrush(Color.FromArgb(239, 246, 255))) e.Graphics.FillRectangle(bg, pillRect);
                using (var pen = new Pen(Color.FromArgb(147, 197, 253), 1f)) e.Graphics.DrawRectangle(pen, pillRect);
                using (var bTxt = new SolidBrush(Color.FromArgb(29, 78, 216)))
                using (var fTxt = new Font("Segoe UI", 7.8F, FontStyle.Bold))
                {
                    var sf = new StringFormat
                    {
                        Alignment = StringAlignment.Near,
                        LineAlignment = StringAlignment.Center,
                        Trimming = StringTrimming.EllipsisCharacter,
                        FormatFlags = StringFormatFlags.NoWrap
                    };
                    var txtRect = new Rectangle(pillRect.X + 8, pillRect.Y, pillRect.Width - 16, pillRect.Height);
                    e.Graphics.DrawString(item.RoomName, fTxt, bTxt, txtRect, sf);
                }

                var branchRect = new Rectangle(e.CellBounds.X + 10, e.CellBounds.Y + 45, e.CellBounds.Width - 20, 18);
                using (var bBr = new SolidBrush(MutedColor))
                using (var fBr = new Font("Segoe UI", 7.5F))
                {
                    e.Graphics.DrawString(item.BranchName, fBr, bBr, branchRect);
                }

                e.Handled = true;
                return;
            }

            if (e.ColumnIndex == _grid.Columns["colSchedule"].Index)
            {
                var schedRect = new Rectangle(e.CellBounds.X + 8, e.CellBounds.Y + 14, e.CellBounds.Width - 16, 22);
                var typeRect = new Rectangle(e.CellBounds.X + 8, e.CellBounds.Y + 40, e.CellBounds.Width - 16, 18);

                using var fSched = new Font("Segoe UI", 8.2F, FontStyle.Bold);
                using var fType = new Font("Segoe UI", 7.8F);
                using var bSched = new SolidBrush(Cyan);
                using var bType = new SolidBrush(MutedColor);
                var sf = new StringFormat { Trimming = StringTrimming.EllipsisCharacter, FormatFlags = StringFormatFlags.NoWrap };

                e.Graphics.DrawString(item.ScheduleDisplay, fSched, bSched, schedRect, sf);
                e.Graphics.DrawString(item.ClassTypeDisplay, fType, bType, typeRect, sf);
                e.Handled = true;
                return;
            }

            if (e.ColumnIndex == _grid.Columns["colCapacity"].Index)
            {
                int x = e.CellBounds.X + 10;
                int w = e.CellBounds.Width - 20;
                int y = e.CellBounds.Y + 20;

                using (var fNum = new Font("Segoe UI", 8.5F, FontStyle.Bold))
                using (var bWhite = new SolidBrush(TextColor))
                using (var bMuted = new SolidBrush(MutedColor))
                {
                    e.Graphics.DrawString(item.CapacityDisplay, fNum, bWhite, x, y);
                    var pctStr = $"{item.PercentFull}%";
                    var sfRight = new StringFormat { Alignment = StringAlignment.Far };
                    e.Graphics.DrawString(pctStr, fNum, bMuted, new RectangleF(x, y, w, 18), sfRight);
                }

                int barY = y + 22;
                int barH = 6;
                var trackRect = new Rectangle(x, barY, w, barH);
                using (var bTrack = new SolidBrush(Color.FromArgb(226, 232, 240)))
                    e.Graphics.FillRectangle(bTrack, trackRect);

                int fillW = (int)Math.Round(w * (item.PercentFull / 100.0));
                if (fillW > 0)
                {
                    Color barColor = item.PercentFull >= 100 ? Red : (item.PercentFull >= 75 ? Orange : Green);
                    using var bFill = new SolidBrush(barColor);
                    e.Graphics.FillRectangle(bFill, new Rectangle(x, barY, Math.Min(w, fillW), barH));
                }

                e.Handled = true;
                return;
            }

            if (e.ColumnIndex == _grid.Columns["colStatus"].Index)
            {
                Color bg, border, fg;
                string st = item.StatusText;
                if (st == "Mở ĐK")
                {
                    bg = Color.FromArgb(220, 252, 231);
                    border = Color.FromArgb(134, 239, 172);
                    fg = Color.FromArgb(21, 128, 61);
                }
                else if (st == "Đã đầy")
                {
                    bg = Color.FromArgb(254, 226, 226);
                    border = Color.FromArgb(252, 165, 165);
                    fg = Color.FromArgb(185, 28, 28);
                }
                else
                {
                    bg = Color.FromArgb(241, 245, 249);
                    border = Color.FromArgb(203, 213, 225);
                    fg = Color.FromArgb(71, 85, 105);
                }

                int bw = 88;
                int bh = 26;
                var rect = new Rectangle(
                    e.CellBounds.X + (e.CellBounds.Width - bw) / 2,
                    e.CellBounds.Y + (e.CellBounds.Height - bh) / 2,
                    bw, bh);

                using (var b = new SolidBrush(bg)) e.Graphics.FillRectangle(b, rect);
                using (var p = new Pen(border, 1f)) e.Graphics.DrawRectangle(p, rect);
                using (var b = new SolidBrush(fg))
                using (var f = new Font("Segoe UI", 7.8F, FontStyle.Bold))
                {
                    var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
                    e.Graphics.DrawString(st, f, b, rect, sf);
                }

                e.Handled = true;
                return;
            }

            if (e.ColumnIndex == _grid.Columns["colActions"].Index)
            {
                var rects = GetActionButtonRects(e.CellBounds);
                DrawIconBtn(e.Graphics, rects[0], "👥", Cyan, Color.FromArgb(224, 242, 254), "Segoe UI Emoji");
                DrawIconBtn(e.Graphics, rects[1], "✎", Yellow, Color.FromArgb(254, 243, 199), "Segoe UI");
                DrawIconBtn(e.Graphics, rects[2], "⚙", MutedColor, Color.FromArgb(241, 245, 249), "Segoe UI");
                DrawIconBtn(e.Graphics, rects[3], "✕", Red, Color.FromArgb(254, 226, 226), "Segoe UI");

                e.Handled = true;
            }
        }

        private static void PaintClassThumbnail(Graphics g, Rectangle cellBounds, string classType)
        {
            string tag = (classType ?? "").ToLower();
            Color bg, accent;
            string icon;
            if (tag.Contains("pilates"))
            {
                bg = Color.FromArgb(243, 232, 255);
                accent = Color.FromArgb(124, 58, 237);
                icon = "🧘";
            }
            else if (tag.Contains("box") || tag.Contains("kick"))
            {
                bg = Color.FromArgb(254, 226, 226);
                accent = Red;
                icon = "🥊";
            }
            else if (tag.Contains("bodypump"))
            {
                bg = Color.FromArgb(255, 237, 213);
                accent = Color.FromArgb(234, 88, 12);
                icon = "🏋";
            }
            else if (tag.Contains("spin"))
            {
                bg = Color.FromArgb(224, 242, 254);
                accent = Cyan;
                icon = "🚴";
            }
            else if (tag.Contains("zumba"))
            {
                bg = Color.FromArgb(252, 231, 243);
                accent = Color.FromArgb(219, 39, 119);
                icon = "💃";
            }
            else
            {
                bg = Color.FromArgb(220, 252, 231);
                accent = Green;
                icon = "🧘";
            }

            int size = 50;
            var rect = new Rectangle(
                cellBounds.X + (cellBounds.Width - size) / 2,
                cellBounds.Y + (cellBounds.Height - size) / 2,
                size, size);

            using (var b = new SolidBrush(bg)) g.FillRectangle(b, rect);
            using (var p = new Pen(accent, 1.4f)) g.DrawRectangle(p, rect);
            using (var f = new Font("Segoe UI Emoji", 16F))
            using (var b = new SolidBrush(accent))
            {
                var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
                g.DrawString(icon, f, b, rect, sf);
            }
        }

        private static Rectangle[] GetActionButtonRects(Rectangle cellBounds)
        {
            int btnW = 32;
            int btnH = 30;
            int gap = 6;
            int totalW = 4 * btnW + 3 * gap;
            int startX = cellBounds.X + Math.Max(4, (cellBounds.Width - totalW) / 2);
            int y = cellBounds.Y + (cellBounds.Height - btnH) / 2;

            return new[]
            {
                new Rectangle(startX, y, btnW, btnH),
                new Rectangle(startX + btnW + gap, y, btnW, btnH),
                new Rectangle(startX + 2 * (btnW + gap), y, btnW, btnH),
                new Rectangle(startX + 3 * (btnW + gap), y, btnW, btnH)
            };
        }

        private static void DrawIconBtn(Graphics g, Rectangle rect, string icon, Color fg, Color bg, string fontFamily = "Segoe UI")
        {
            using (var b = new SolidBrush(bg)) g.FillRectangle(b, rect);
            using (var p = new Pen(BorderColor, 1f)) g.DrawRectangle(p, rect);
            using (var f = new Font(fontFamily, 9.5F, FontStyle.Bold))
            using (var b = new SolidBrush(fg))
            {
                var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
                g.DrawString(icon, f, b, rect, sf);
            }
        }

        private void Grid_CellMouseMove(object? sender, DataGridViewCellMouseEventArgs e)
        {
            if (e.RowIndex >= 0 && e.ColumnIndex == _grid.Columns["colActions"].Index)
                _grid.Cursor = Cursors.Hand;
            else
                _grid.Cursor = Cursors.Default;
        }

        private void Grid_CellMouseClick(object? sender, DataGridViewCellMouseEventArgs e)
        {
            if (e.RowIndex < 0 || e.ColumnIndex != _grid.Columns["colActions"].Index) return;
            if (_grid.Rows[e.RowIndex].Tag is not GroupClassDto item) return;

            var cellRect = _grid.GetCellDisplayRectangle(e.ColumnIndex, e.RowIndex, false);
            var clickPt = new Point(cellRect.X + e.X, cellRect.Y + e.Y);
            var rects = GetActionButtonRects(cellRect);

            if (rects[0].Contains(clickPt))
            {
                if (OnNavigateToAttendance != null)
                {
                    OnNavigateToAttendance.Invoke(item.ClassID);
                }
                else
                {
                    var main = FindForm() as frmAdminMain;
                    main?.OpenClassAttendance(item.ClassID);
                }
            }
            else if (rects[1].Contains(clickPt))
            {
                EditClass(item);
            }
            else if (rects[2].Contains(clickPt))
            {
                ShowStatusContextMenu(item, new Point(rects[2].Left, rects[2].Bottom));
            }
            else if (rects[3].Contains(clickPt))
            {
                DeleteClass(item);
            }
        }

        private void ShowStatusContextMenu(GroupClassDto item, Point gridPoint)
        {
            var cms = new ContextMenuStrip
            {
                BackColor = CardBg,
                ForeColor = TextColor,
                ShowImageMargin = false,
                Font = new Font("Segoe UI", 9F, FontStyle.Bold)
            };

            var miOpen = new ToolStripMenuItem("✔ Mở đăng ký (Hoạt động)") { ForeColor = Green };
            miOpen.Click += (s, e) =>
            {
                var res = GroupClassService.Instance.UpdateClassActiveStatus(item.ClassID, true);
                if (res.Success) { UpdateSummary(); ApplyFilter(); }
                else MessageBox.Show(res.Message, "Lỗi", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            };

            var miClose = new ToolStripMenuItem("⏸ Đóng đăng ký (Tạm ngưng)") { ForeColor = Red };
            miClose.Click += (s, e) =>
            {
                var res = GroupClassService.Instance.UpdateClassActiveStatus(item.ClassID, false);
                if (res.Success) { UpdateSummary(); ApplyFilter(); }
                else MessageBox.Show(res.Message, "Lỗi", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            };

            cms.Items.Add(miOpen);
            cms.Items.Add(miClose);
            cms.Show(_grid, gridPoint);
        }

        private void AddNewClass()
        {
            using var frm = new frmGroupClassEdit();
            if (frm.ShowDialog(FindForm()) == DialogResult.OK)
            {
                var res = GroupClassService.Instance.AddGroupClass(frm.ResultClass);
                if (res.Success)
                {
                    LoadData();
                    MessageBox.Show(res.Message, "Thành công", MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
                else
                {
                    MessageBox.Show(res.Message, "Lỗi", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            }
        }

        private void EditClass(GroupClassDto item)
        {
            using var frm = new frmGroupClassEdit(item);
            if (frm.ShowDialog(FindForm()) == DialogResult.OK)
            {
                var res = GroupClassService.Instance.UpdateGroupClass(frm.ResultClass);
                if (res.Success)
                {
                    LoadData();
                    MessageBox.Show(res.Message, "Thành công", MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
                else
                {
                    MessageBox.Show(res.Message, "Lỗi", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            }
        }

        private void DeleteClass(GroupClassDto item)
        {
            var confirm = MessageBox.Show(
                $"Bạn có chắc chắn muốn xóa lớp học '{item.ClassName}'?\nToàn bộ danh sách đăng ký/điểm danh của lớp này cũng sẽ bị xóa.",
                "Xác nhận xóa lớp học",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Warning);

            if (confirm == DialogResult.Yes)
            {
                var res = GroupClassService.Instance.DeleteGroupClass(item.ClassID);
                if (res.Success)
                {
                    LoadData();
                    MessageBox.Show(res.Message, "Thông báo", MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
                else
                {
                    MessageBox.Show(res.Message, "Lỗi", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            }
        }
    }
}
