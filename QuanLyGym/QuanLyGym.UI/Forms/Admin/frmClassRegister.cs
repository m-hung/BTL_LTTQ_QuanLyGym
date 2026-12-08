using System;
using System.Collections.Generic;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using QuanLyGym.BLL.Models;
using QuanLyGym.BLL.Services;

namespace QuanLyGym.UI.Forms.Admin
{
    public class frmClassRegister : Form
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
        private static readonly Color Blue = Color.FromArgb(59, 130, 246);
        private static readonly Color Cyan = Color.FromArgb(6, 182, 212);
        private static readonly Color Green = Color.FromArgb(34, 197, 94);
        private static readonly Color Red = Color.FromArgb(239, 68, 68);

        private readonly int? _preselectedClassId;
        public int SelectedClassID { get; private set; }
        public int SelectedMemberID { get; private set; }
        public string Note { get; private set; } = string.Empty;

        private ComboBox _cboClass = null!;
        private Label _lblClassInfo = null!;
        private TextBox _txtMemberSearch = null!;
        private ComboBox _cboMember = null!;
        private TextBox _txtNote = null!;

        private List<GroupClassLookupDto> _classes = new();
        private List<MemberLookupDto> _allMembers = new();
        private List<MemberLookupDto> _filteredMembers = new();

        public frmClassRegister(int? preselectedClassId = null)
        {
            _preselectedClassId = preselectedClassId;
            BuildUI();
            LoadLookups();
        }

        private void BuildUI()
        {
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.CenterParent;
            Size = new Size(580, 460);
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

            var lblTitle = new Label
            {
                Text = "👤➕ ĐĂNG KÝ HỌC VIÊN THAM GIA LỚP TẠI QUẦY",
                Font = new Font("Segoe UI", 10.5F, FontStyle.Bold),
                ForeColor = Blue,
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
                Padding = new Padding(0, 12, 0, 0)
            };
            pnlContainer.Controls.Add(pnlBody);
            pnlBody.BringToFront();

            int y = 4;

            AddLabel(pnlBody, "Chọn lớp học nhóm (*):", 0, y);
            y += 22;
            _cboClass = new ComboBox
            {
                Location = new Point(0, y),
                Size = new Size(528, 32),
                BackColor = ItemBg,
                ForeColor = TextColor,
                Font = new Font("Segoe UI", 9.5F),
                DropDownStyle = ComboBoxStyle.DropDownList,
                FlatStyle = FlatStyle.Flat
            };
            _cboClass.SelectedIndexChanged += (s, e) => UpdateClassInfoLabel();
            pnlBody.Controls.Add(_cboClass);
            y += 36;

            _lblClassInfo = new Label
            {
                Location = new Point(0, y),
                Size = new Size(528, 22),
                Font = new Font("Segoe UI", 8.5F, FontStyle.Bold),
                ForeColor = Cyan,
                Text = ""
            };
            pnlBody.Controls.Add(_lblClassInfo);
            y += 32;

            AddLabel(pnlBody, "Tìm nhanh học viên (tên hoặc SĐT):", 0, y);
            y += 22;
            _txtMemberSearch = new TextBox
            {
                Location = new Point(0, y),
                Size = new Size(528, 30),
                BackColor = ItemBg,
                ForeColor = TextColor,
                Font = new Font("Segoe UI", 9F),
                BorderStyle = BorderStyle.FixedSingle,
                PlaceholderText = "Gõ tên hoặc số điện thoại để lọc nhanh danh sách..."
            };
            _txtMemberSearch.TextChanged += (s, e) => FilterMembers();
            pnlBody.Controls.Add(_txtMemberSearch);
            y += 40;

            AddLabel(pnlBody, "Chọn học viên đăng ký (*):", 0, y);
            y += 22;
            _cboMember = new ComboBox
            {
                Location = new Point(0, y),
                Size = new Size(528, 32),
                BackColor = ItemBg,
                ForeColor = TextColor,
                Font = new Font("Segoe UI", 9.5F),
                DropDownStyle = ComboBoxStyle.DropDownList,
                FlatStyle = FlatStyle.Flat
            };
            pnlBody.Controls.Add(_cboMember);
            y += 46;

            AddLabel(pnlBody, "Ghi chú tiếp nhận tại quầy:", 0, y);
            y += 22;
            _txtNote = new TextBox
            {
                Location = new Point(0, y),
                Size = new Size(528, 56),
                Multiline = true,
                BackColor = ItemBg,
                ForeColor = TextColor,
                Font = new Font("Segoe UI", 9.5F),
                BorderStyle = BorderStyle.FixedSingle,
                Text = "Đã xác nhận lịch tại quầy"
            };
            pnlBody.Controls.Add(_txtNote);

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
                Location = new Point(256, 5),
                Cursor = Cursors.Hand
            };
            btnCancel.FlatAppearance.BorderSize = 0;
            btnCancel.Click += (s, e) => { DialogResult = DialogResult.Cancel; Close(); };
            pnlButtons.Controls.Add(btnCancel);

            var btnSave = new Button
            {
                Text = "✔ Xác nhận đăng ký",
                Font = new Font("Segoe UI", 9.5F, FontStyle.Bold),
                ForeColor = Color.White,
                BackColor = Blue,
                FlatStyle = FlatStyle.Flat,
                Size = new Size(150, 42),
                Location = new Point(378, 5),
                Cursor = Cursors.Hand
            };
            btnSave.FlatAppearance.BorderSize = 0;
            btnSave.Click += BtnSave_Click;
            pnlButtons.Controls.Add(btnSave);
        }

        private void LoadLookups()
        {
            _classes = GroupClassService.Instance.GetClassLookups();
            _cboClass.Items.Clear();
            int preIdx = 0;
            for (int i = 0; i < _classes.Count; i++)
            {
                _cboClass.Items.Add(_classes[i].DisplayText);
                if (_preselectedClassId.HasValue && _classes[i].ClassID == _preselectedClassId.Value)
                    preIdx = i;
            }
            if (_cboClass.Items.Count > 0)
                _cboClass.SelectedIndex = preIdx;

            _allMembers = GroupClassService.Instance.GetMemberLookups();
            FilterMembers();
        }

        private void FilterMembers()
        {
            string kw = _txtMemberSearch.Text.Trim().ToLower();
            _filteredMembers = string.IsNullOrEmpty(kw)
                ? new List<MemberLookupDto>(_allMembers)
                : _allMembers.FindAll(m => m.FullName.ToLower().Contains(kw) || m.Phone.ToLower().Contains(kw));

            _cboMember.Items.Clear();
            foreach (var m in _filteredMembers)
                _cboMember.Items.Add(m.DisplayText);
            if (_cboMember.Items.Count > 0)
                _cboMember.SelectedIndex = 0;
        }

        private void UpdateClassInfoLabel()
        {
            if (_cboClass.SelectedIndex < 0 || _cboClass.SelectedIndex >= _classes.Count)
            {
                _lblClassInfo.Text = "";
                return;
            }

            var cls = _classes[_cboClass.SelectedIndex];
            _lblClassInfo.Text = $"{cls.ScheduleDisplay}   •   {cls.RoomName}   •   Trạng thái: {cls.StatusText}";
            _lblClassInfo.ForeColor = cls.CurrentCount >= cls.MaxCapacity || !cls.IsActive ? Red : Green;
        }

        private void BtnSave_Click(object? sender, EventArgs e)
        {
            if (_cboClass.SelectedIndex < 0 || _cboClass.SelectedIndex >= _classes.Count)
            {
                MessageBox.Show("Vui lòng chọn lớp học nhóm.", "Thông báo", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            if (_cboMember.SelectedIndex < 0 || _cboMember.SelectedIndex >= _filteredMembers.Count)
            {
                MessageBox.Show("Vui lòng chọn học viên đăng ký.", "Thông báo", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            SelectedClassID = _classes[_cboClass.SelectedIndex].ClassID;
            SelectedMemberID = _filteredMembers[_cboMember.SelectedIndex].MemberID;
            Note = _txtNote.Text.Trim();

            var res = GroupClassService.Instance.RegisterMemberToClass(SelectedClassID, SelectedMemberID, Note);
            if (!res.Success)
            {
                MessageBox.Show(res.Message, "Không thể đăng ký", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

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
    }
}
