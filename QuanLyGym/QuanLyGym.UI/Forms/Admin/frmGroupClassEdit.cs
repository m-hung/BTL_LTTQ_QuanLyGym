using System;
using System.Collections.Generic;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using QuanLyGym.BLL.Models;
using QuanLyGym.BLL.Services;

namespace QuanLyGym.UI.Forms.Admin
{
    public class frmGroupClassEdit : Form
    {
        [DllImport("user32.dll")]
        public static extern bool ReleaseCapture();
        [DllImport("user32.dll")]
        public static extern int SendMessage(IntPtr hWnd, int Msg, int wParam, int lParam);
        private const int WM_NCLBUTTONDOWN = 0xA1;
        private const int HTCAPTION = 0x2;

        private static readonly Color BgColor = Color.FromArgb(15, 15, 17);
        private static readonly Color CardBg = Color.FromArgb(24, 24, 27);
        private static readonly Color ItemBg = Color.FromArgb(20, 20, 23);
        private static readonly Color BorderColor = Color.FromArgb(45, 45, 50);
        private static readonly Color TextColor = Color.FromArgb(244, 244, 245);
        private static readonly Color MutedColor = Color.FromArgb(161, 161, 170);
        private static readonly Color Orange = Color.FromArgb(249, 115, 22);
        private static readonly Color Blue = Color.FromArgb(59, 130, 246);

        private readonly GroupClassDto? _original;
        public GroupClassDto ResultClass { get; private set; } = new();

        private TextBox _txtName = null!;
        private ComboBox _cboType = null!;
        private TextBox _txtDesc = null!;
        private ComboBox _cboPT = null!;
        private ComboBox _cboRoom = null!;
        private ComboBox _cboDays = null!;
        private DateTimePicker _dtStartTime = null!;
        private DateTimePicker _dtEndTime = null!;
        private NumericUpDown _numMaxCap = null!;
        private ComboBox _cboStatus = null!;

        private List<PTLookupDto> _pts = new();
        private List<RoomLookupDto> _rooms = new();

        public frmGroupClassEdit(GroupClassDto? initial = null)
        {
            _original = initial;
            if (initial != null)
            {
                ResultClass = new GroupClassDto
                {
                    ClassID = initial.ClassID,
                    ClassName = initial.ClassName,
                    ClassType = initial.ClassType,
                    Description = initial.Description,
                    PTID = initial.PTID,
                    RoomID = initial.RoomID,
                    BranchID = initial.BranchID,
                    ScheduleDays = initial.ScheduleDays,
                    StartTime = initial.StartTime,
                    EndTime = initial.EndTime,
                    MaxCapacity = initial.MaxCapacity,
                    IsActive = initial.IsActive
                };
            }
            else
            {
                ResultClass = new GroupClassDto
                {
                    ClassType = "Yoga",
                    ScheduleDays = "Thứ 2 - 4 - 6",
                    StartTime = new TimeSpan(18, 0, 0),
                    EndTime = new TimeSpan(19, 15, 0),
                    MaxCapacity = 20,
                    IsActive = true
                };
            }

            BuildUI();
            PopulateData();
        }

        private void BuildUI()
        {
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.CenterParent;
            Size = new Size(680, 620);
            BackColor = BgColor;
            Padding = new Padding(2);

            var pnlContainer = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = CardBg,
                Padding = new Padding(24)
            };
            pnlContainer.Paint += (s, e) =>
            {
                using var p = new Pen(BorderColor, 1.5f);
                e.Graphics.DrawRectangle(p, 0, 0, pnlContainer.Width - 1, pnlContainer.Height - 1);
            };
            Controls.Add(pnlContainer);

            var pnlTitle = new Panel { Dock = DockStyle.Top, Height = 44, BackColor = Color.Transparent };
            pnlTitle.MouseDown += (s, e) =>
            {
                if (e.Button == MouseButtons.Left)
                {
                    ReleaseCapture();
                    SendMessage(Handle, WM_NCLBUTTONDOWN, HTCAPTION, 0);
                }
            };

            bool isEdit = _original != null && _original.ClassID > 0;
            var lblTitle = new Label
            {
                Text = isEdit ? $"✎ CHỈNH SỬA LỚP HỌC NHÓM (#{_original!.ClassID})" : "➕ TẠO LỚP HỌC NHÓM MỚI",
                Font = new Font("Segoe UI", 11F, FontStyle.Bold),
                ForeColor = Orange,
                Dock = DockStyle.Left,
                AutoSize = true,
                TextAlign = ContentAlignment.MiddleLeft
            };
            pnlTitle.Controls.Add(lblTitle);

            var btnClose = new Button
            {
                Text = "✕",
                Font = new Font("Segoe UI", 10F, FontStyle.Bold),
                ForeColor = MutedColor,
                BackColor = Color.Transparent,
                FlatStyle = FlatStyle.Flat,
                Size = new Size(32, 32),
                Dock = DockStyle.Right,
                Cursor = Cursors.Hand
            };
            btnClose.FlatAppearance.BorderSize = 0;
            btnClose.Click += (s, e) => { DialogResult = DialogResult.Cancel; Close(); };
            pnlTitle.Controls.Add(btnClose);
            pnlContainer.Controls.Add(pnlTitle);

            var pnlBody = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = Color.Transparent,
                Padding = new Padding(0, 10, 0, 0)
            };
            pnlContainer.Controls.Add(pnlBody);
            pnlBody.BringToFront();

            int y = 4;

            // Row 1: Tên lớp học & Phân loại
            AddLabel(pnlBody, "Tên lớp học nhóm (*):", 0, y);
            AddLabel(pnlBody, "Phân loại bộ môn (*):", 440, y);
            y += 22;

            _txtName = CreateTextBox(0, y, 424);
            pnlBody.Controls.Add(_txtName);

            _cboType = CreateComboBox(440, y, 188);
            _cboType.Items.AddRange(new object[] { "Yoga", "Pilates", "Boxing", "BodyPump", "Spinning", "Zumba", "HIIT" });
            _cboType.SelectedIndex = 0;
            pnlBody.Controls.Add(_cboType);
            y += 46;

            // Row 2: HLV & Phòng tập
            AddLabel(pnlBody, "Huấn luyện viên (PT) phụ trách (*):", 0, y);
            AddLabel(pnlBody, "Phòng tập / Studio (*):", 324, y);
            y += 22;

            _cboPT = CreateComboBox(0, y, 304);
            _pts = GroupClassService.Instance.GetPTLookups();
            foreach (var pt in _pts) _cboPT.Items.Add(pt.DisplayText);
            if (_cboPT.Items.Count > 0) _cboPT.SelectedIndex = 0;
            pnlBody.Controls.Add(_cboPT);

            _cboRoom = CreateComboBox(324, y, 304);
            _rooms = GroupClassService.Instance.GetRoomLookups();
            foreach (var rm in _rooms) _cboRoom.Items.Add(rm.DisplayText);
            if (_cboRoom.Items.Count > 0) _cboRoom.SelectedIndex = 0;
            pnlBody.Controls.Add(_cboRoom);
            y += 46;

            // Row 3: Lịch học (Thứ) & Trạng thái
            AddLabel(pnlBody, "Lịch học hàng tuần (Thứ) (*):", 0, y);
            AddLabel(pnlBody, "Trạng thái lớp:", 324, y);
            y += 22;

            _cboDays = new ComboBox
            {
                Location = new Point(0, y),
                Size = new Size(304, 32),
                BackColor = ItemBg,
                ForeColor = TextColor,
                Font = new Font("Segoe UI", 9.5F),
                DropDownStyle = ComboBoxStyle.DropDown,
                FlatStyle = FlatStyle.Flat
            };
            _cboDays.Items.AddRange(new object[]
            {
                "Thứ 2 - 4 - 6",
                "Thứ 3 - 5 - 7",
                "Thứ 3 - 5 - CN",
                "Thứ 7 - Chủ Nhật",
                "Hàng ngày (Thứ 2 - CN)"
            });
            _cboDays.SelectedIndex = 0;
            pnlBody.Controls.Add(_cboDays);

            _cboStatus = CreateComboBox(324, y, 304);
            _cboStatus.Items.AddRange(new object[] { "Mở ĐK (Hoạt động)", "Đã đóng (Ngưng nhận học viên)" });
            _cboStatus.SelectedIndex = 0;
            pnlBody.Controls.Add(_cboStatus);
            y += 46;

            // Row 4: Giờ bắt đầu, Giờ kết thúc, Sĩ số tối đa
            AddLabel(pnlBody, "Giờ bắt đầu:", 0, y);
            AddLabel(pnlBody, "Giờ kết thúc:", 210, y);
            AddLabel(pnlBody, "Sĩ số tối đa (người):", 420, y);
            y += 22;

            _dtStartTime = new DateTimePicker
            {
                Location = new Point(0, y),
                Size = new Size(190, 32),
                Format = DateTimePickerFormat.Custom,
                CustomFormat = "HH:mm",
                ShowUpDown = true,
                Font = new Font("Segoe UI", 9.5F)
            };
            pnlBody.Controls.Add(_dtStartTime);

            _dtEndTime = new DateTimePicker
            {
                Location = new Point(210, y),
                Size = new Size(190, 32),
                Format = DateTimePickerFormat.Custom,
                CustomFormat = "HH:mm",
                ShowUpDown = true,
                Font = new Font("Segoe UI", 9.5F)
            };
            pnlBody.Controls.Add(_dtEndTime);

            _numMaxCap = new NumericUpDown
            {
                Location = new Point(420, y),
                Size = new Size(208, 32),
                Minimum = 1,
                Maximum = 200,
                Value = 20,
                BackColor = ItemBg,
                ForeColor = TextColor,
                Font = new Font("Segoe UI", 9.5F),
                BorderStyle = BorderStyle.FixedSingle
            };
            pnlBody.Controls.Add(_numMaxCap);
            y += 48;

            // Row 5: Mô tả
            AddLabel(pnlBody, "Mô tả nội dung & mục tiêu lớp học:", 0, y);
            y += 22;

            _txtDesc = new TextBox
            {
                Location = new Point(0, y),
                Size = new Size(628, 92),
                Multiline = true,
                BackColor = ItemBg,
                ForeColor = TextColor,
                Font = new Font("Segoe UI", 9.5F),
                BorderStyle = BorderStyle.FixedSingle,
                ScrollBars = ScrollBars.Vertical
            };
            pnlBody.Controls.Add(_txtDesc);

            // Buttons Bar
            var pnlButtons = new Panel { Dock = DockStyle.Bottom, Height = 52, BackColor = Color.Transparent };
            pnlContainer.Controls.Add(pnlButtons);

            var btnCancel = new Button
            {
                Text = "Hủy bỏ",
                Font = new Font("Segoe UI", 9.5F, FontStyle.Bold),
                ForeColor = MutedColor,
                BackColor = Color.FromArgb(39, 39, 42),
                FlatStyle = FlatStyle.Flat,
                Size = new Size(115, 42),
                Location = new Point(372, 5),
                Cursor = Cursors.Hand
            };
            btnCancel.FlatAppearance.BorderSize = 0;
            btnCancel.Click += (s, e) => { DialogResult = DialogResult.Cancel; Close(); };
            pnlButtons.Controls.Add(btnCancel);

            var btnSave = new Button
            {
                Text = isEdit ? "💾 Lưu thay đổi" : "➕ Tạo lớp học",
                Font = new Font("Segoe UI", 9.5F, FontStyle.Bold),
                ForeColor = Color.White,
                BackColor = Blue,
                FlatStyle = FlatStyle.Flat,
                Size = new Size(135, 42),
                Location = new Point(495, 5),
                Cursor = Cursors.Hand
            };
            btnSave.FlatAppearance.BorderSize = 0;
            btnSave.Click += BtnSave_Click;
            pnlButtons.Controls.Add(btnSave);
        }

        private void PopulateData()
        {
            if (_original == null)
            {
                _dtStartTime.Value = DateTime.Today.AddHours(18);
                _dtEndTime.Value = DateTime.Today.AddHours(19).AddMinutes(15);
                return;
            }

            _txtName.Text = _original.ClassName;
            int tIdx = _cboType.Items.IndexOf(_original.ClassType);
            _cboType.SelectedIndex = tIdx >= 0 ? tIdx : 0;
            _txtDesc.Text = _original.Description;

            int idx = _pts.FindIndex(p => p.PTID == _original.PTID);
            if (idx >= 0) _cboPT.SelectedIndex = idx;

            int rIdx = _rooms.FindIndex(r => r.RoomID == _original.RoomID);
            if (rIdx >= 0) _cboRoom.SelectedIndex = rIdx;

            _cboDays.Text = _original.ScheduleDays;
            _dtStartTime.Value = DateTime.Today.Add(_original.StartTime);
            _dtEndTime.Value = DateTime.Today.Add(_original.EndTime);
            _numMaxCap.Value = Math.Clamp(_original.MaxCapacity, 1, 200);
            _cboStatus.SelectedIndex = _original.IsActive ? 0 : 1;
        }

        private void BtnSave_Click(object? sender, EventArgs e)
        {
            if (string.IsNullOrWhiteSpace(_txtName.Text))
            {
                MessageBox.Show("Vui lòng nhập tên lớp học.", "Thông báo", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                _txtName.Focus();
                return;
            }

            if (_cboPT.SelectedIndex < 0 || _cboPT.SelectedIndex >= _pts.Count)
            {
                MessageBox.Show("Vui lòng chọn huấn luyện viên (PT).", "Thông báo", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            if (_cboRoom.SelectedIndex < 0 || _cboRoom.SelectedIndex >= _rooms.Count)
            {
                MessageBox.Show("Vui lòng chọn phòng tập / studio.", "Thông báo", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            TimeSpan start = new TimeSpan(_dtStartTime.Value.Hour, _dtStartTime.Value.Minute, 0);
            TimeSpan end = new TimeSpan(_dtEndTime.Value.Hour, _dtEndTime.Value.Minute, 0);
            if (end <= start)
            {
                MessageBox.Show("Giờ kết thúc phải sau giờ bắt đầu.", "Thông báo", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            ResultClass.ClassName = _txtName.Text.Trim();
            ResultClass.ClassType = _cboType.SelectedItem?.ToString() ?? "Yoga";
            ResultClass.Description = _txtDesc.Text.Trim();
            ResultClass.PTID = _pts[_cboPT.SelectedIndex].PTID;

            var rm = _rooms[_cboRoom.SelectedIndex];
            ResultClass.RoomID = rm.RoomID;
            ResultClass.BranchID = rm.BranchID ?? 1;
            ResultClass.ScheduleDays = string.IsNullOrWhiteSpace(_cboDays.Text) ? "Thứ 2 - 4 - 6" : _cboDays.Text.Trim();
            ResultClass.StartTime = start;
            ResultClass.EndTime = end;
            ResultClass.MaxCapacity = (int)_numMaxCap.Value;
            ResultClass.IsActive = _cboStatus.SelectedIndex == 0;

            DialogResult = DialogResult.OK;
            Close();
        }

        private static void AddLabel(Panel parent, string text, int x, int y)
        {
            parent.Controls.Add(new Label
            {
                Text = text,
                Location = new Point(x, y),
                AutoSize = true,
                Font = new Font("Segoe UI", 9F),
                ForeColor = MutedColor
            });
        }

        private static TextBox CreateTextBox(int x, int y, int width)
        {
            return new TextBox
            {
                Location = new Point(x, y),
                Size = new Size(width, 32),
                BackColor = ItemBg,
                ForeColor = TextColor,
                Font = new Font("Segoe UI", 9.5F),
                BorderStyle = BorderStyle.FixedSingle
            };
        }

        private static ComboBox CreateComboBox(int x, int y, int width)
        {
            return new ComboBox
            {
                Location = new Point(x, y),
                Size = new Size(width, 32),
                BackColor = ItemBg,
                ForeColor = TextColor,
                Font = new Font("Segoe UI", 9.5F),
                DropDownStyle = ComboBoxStyle.DropDownList,
                FlatStyle = FlatStyle.Flat
            };
        }
    }
}
