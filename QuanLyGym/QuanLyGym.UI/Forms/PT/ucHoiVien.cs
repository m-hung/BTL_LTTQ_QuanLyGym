using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Windows.Forms;
using QuanLyGym.BLL.DTOs.PT;
using QuanLyGym.BLL.Services.PT;

namespace QuanLyGym.UI.Forms.PT
{
    public partial class ucHoiVien : UserControl
    {
        private static readonly Color[] AvatarPalette =
        {
            PTUITheme.PrimaryLime,
            PTUITheme.Cyan,
            Color.FromArgb(251, 146, 60),
            Color.FromArgb(168, 85, 247),
            Color.FromArgb(56, 189, 248),
            Color.FromArgb(244, 114, 182)
        };

        private readonly PTMemberService _memberService = new PTMemberService();
        private readonly int _ptId;
        private List<PTMemberSummaryDto> _members = new List<PTMemberSummaryDto>();
        private List<PTMemberSummaryDto> _currentGridMembers = new List<PTMemberSummaryDto>();
        private List<PTMemberSummaryDto> _suggestionItems = new List<PTMemberSummaryDto>();
        private bool _isGridView = false; // false: Cards, true: DataGridView (Excel)

        private ListBox lstSearchSuggestions = null!;
        private PTImeCompositionWatcher? _imeWatcher;
        private string _liveSearchText = string.Empty;
        private bool _suppressSearchTextChanged = false;

        public event Action<string>? OnViewMemberHistoryRequested;
        public event Action<int>? OnViewMemberHistoryByIdRequested;

        public ucHoiVien() : this(1)
        {
        }

        public ucHoiVien(int ptId)
        {
            _ptId = ptId > 0 ? ptId : 1;
            InitializeComponent();
            this.DoubleBuffered = true;
            this.ResizeRedraw = true;
            this.BackColor = PTUITheme.BgDark;

            txtSearch.PlaceholderText = "Tìm theo tên, SĐT hoặc mã HV (VD: HV001)...";

            try
            {
                typeof(FlowLayoutPanel).InvokeMember("DoubleBuffered",
                    System.Reflection.BindingFlags.SetProperty | System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic,
                    null, pnlCardsContainer, new object[] { true });
            }
            catch { }

            BuildSearchSuggestionsPopup();
            SetupGridColumns();
            RefreshData();

            _imeWatcher = new PTImeCompositionWatcher(txtSearch, liveText =>
            {
                if (_suppressSearchTextChanged) return;
                _liveSearchText = liveText;
                ApplyLiveSearch(_liveSearchText);
            });

            txtSearch.TextChanged += (s, e) =>
            {
                if (_suppressSearchTextChanged) return;
                _liveSearchText = txtSearch.Text;
                ApplyLiveSearch(_liveSearchText);
            };
            txtSearch.KeyUp += (s, e) =>
            {
                if (e.KeyCode != Keys.Up && e.KeyCode != Keys.Down && e.KeyCode != Keys.Enter && e.KeyCode != Keys.Escape)
                {
                    if (_imeWatcher?.IsComposing != true)
                    {
                        _liveSearchText = txtSearch.Text;
                        UpdateSuggestionsDropdown(_liveSearchText);
                    }
                }
            };
            txtSearch.Enter += (s, e) =>
            {
                string current = string.IsNullOrEmpty(_liveSearchText) ? txtSearch.Text : _liveSearchText;
                if (!string.IsNullOrWhiteSpace(current))
                    UpdateSuggestionsDropdown(current);
            };
            txtSearch.MouseDown += (s, e) =>
            {
                string current = string.IsNullOrEmpty(_liveSearchText) ? txtSearch.Text : _liveSearchText;
                if (!string.IsNullOrWhiteSpace(current))
                    UpdateSuggestionsDropdown(current);
            };
            txtSearch.Leave += (s, e) =>
            {
                if (!IsDisposed)
                {
                    BeginInvoke(new Action(() =>
                    {
                        if (!IsDisposed && !lstSearchSuggestions.Focused && !txtSearch.Focused)
                            HideSuggestions();
                    }));
                }
            };

            PTPortalSync.DataChanged += OnSharedDataChanged;
            this.Disposed += (s, e) =>
            {
                PTPortalSync.DataChanged -= OnSharedDataChanged;
                _imeWatcher?.ReleaseHandle();
            };

            pnlCardsContainer.Resize += (s, e) =>
            {
                if (!_isGridView && pnlCardsContainer.ClientSize.Width > 0)
                {
                    RenderMemberCards();
                }
            };

            pnlFilterBar.Resize += (s, e) =>
            {
                int rightButtonsWidth = btnViewGrid.Width + btnViewCards.Width + 24;
                int maxSearchWidth = pnlFilterBar.ClientSize.Width - rightButtonsWidth - btnSearch.Width - 20;
                if (maxSearchWidth < 140) maxSearchWidth = 140;
                txtSearch.Width = Math.Min(380, maxSearchWidth);
                btnSearch.Location = new Point(txtSearch.Right + 8, btnSearch.Location.Y);
                PositionSuggestionsPopup();
            };
            this.Resize += (s, e) => PositionSuggestionsPopup();
        }

        private void BuildSearchSuggestionsPopup()
        {
            lstSearchSuggestions = new ListBox
            {
                Visible = false,
                BackColor = Color.FromArgb(22, 26, 36),
                ForeColor = PTUITheme.TextWhite,
                BorderStyle = BorderStyle.FixedSingle,
                Font = new Font("Segoe UI", 9.5f, FontStyle.Regular),
                DrawMode = DrawMode.OwnerDrawFixed,
                ItemHeight = 34,
                IntegralHeight = false,
                TabStop = false
            };
            lstSearchSuggestions.DrawItem += LstSearchSuggestions_DrawItem;
            lstSearchSuggestions.MouseDown += (s, e) =>
            {
                int idx = lstSearchSuggestions.IndexFromPoint(e.Location);
                if (idx >= 0 && idx < _suggestionItems.Count)
                {
                    lstSearchSuggestions.SelectedIndex = idx;
                    ConfirmSuggestionSelection();
                }
            };
            lstSearchSuggestions.KeyDown += (s, e) =>
            {
                if (e.KeyCode == Keys.Enter)
                {
                    e.SuppressKeyPress = true;
                    ConfirmSuggestionSelection();
                }
                else if (e.KeyCode == Keys.Escape)
                {
                    HideSuggestions();
                    txtSearch.Focus();
                }
            };

            this.Controls.Add(lstSearchSuggestions);
            lstSearchSuggestions.BringToFront();
        }

        private void PositionSuggestionsPopup()
        {
            if (lstSearchSuggestions == null || txtSearch == null || !txtSearch.IsHandleCreated) return;

            int x = pnlContent.Left + pnlFilterBar.Left + txtSearch.Left;
            int y = pnlContent.Top + pnlFilterBar.Top + txtSearch.Bottom + 2;
            lstSearchSuggestions.Location = new Point(x, y);
            lstSearchSuggestions.Width = txtSearch.Width;
        }

        private void ApplyLiveSearch(string keyword)
        {
            if (_isGridView) RenderGridView(keyword);
            else RenderMemberCards(keyword);

            UpdateSuggestionsDropdown(keyword);
        }

        private void UpdateSuggestionsDropdown(string? overrideKeyword = null)
        {
            if (_suppressSearchTextChanged) return;

            string kw = (overrideKeyword ?? txtSearch.Text).Trim();
            if (string.IsNullOrEmpty(kw))
            {
                HideSuggestions();
                return;
            }

            _suggestionItems = GetFilteredMembers(kw).Take(6).ToList();
            if (_suggestionItems.Count == 0)
            {
                HideSuggestions();
                return;
            }

            lstSearchSuggestions.BeginUpdate();
            lstSearchSuggestions.Items.Clear();
            foreach (var item in _suggestionItems)
            {
                lstSearchSuggestions.Items.Add(item);
            }
            lstSearchSuggestions.EndUpdate();

            PositionSuggestionsPopup();
            lstSearchSuggestions.Height = Math.Min(210, _suggestionItems.Count * lstSearchSuggestions.ItemHeight + 4);
            lstSearchSuggestions.Visible = true;
            lstSearchSuggestions.BringToFront();
        }

        private void LstSearchSuggestions_DrawItem(object? sender, DrawItemEventArgs e)
        {
            if (e.Index < 0 || e.Index >= _suggestionItems.Count) return;

            var item = _suggestionItems[e.Index];
            bool selected = (e.State & DrawItemState.Selected) == DrawItemState.Selected;

            using (var bg = new SolidBrush(selected ? Color.FromArgb(36, 46, 26) : Color.FromArgb(22, 26, 36)))
            {
                e.Graphics.FillRectangle(bg, e.Bounds);
            }

            string line = $"{item.MemberCode}  •  {item.FullName}  •  {(string.IsNullOrWhiteSpace(item.Phone) ? "--" : item.Phone)}";
            Rectangle textRect = new Rectangle(e.Bounds.X + 10, e.Bounds.Y, e.Bounds.Width - 20, e.Bounds.Height);
            TextRenderer.DrawText(
                e.Graphics,
                line,
                selected ? PTUITheme.FontBold : PTUITheme.FontRegular,
                textRect,
                selected ? PTUITheme.PrimaryLime : PTUITheme.TextWhite,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
        }

        private void ConfirmSuggestionSelection()
        {
            if (lstSearchSuggestions.SelectedIndex < 0 || lstSearchSuggestions.SelectedIndex >= _suggestionItems.Count)
                return;

            var selected = _suggestionItems[lstSearchSuggestions.SelectedIndex];
            _suppressSearchTextChanged = true;
            _liveSearchText = selected.FullName;
            txtSearch.Text = selected.FullName;
            _suppressSearchTextChanged = false;

            HideSuggestions();
            if (_isGridView) RenderGridView(selected.FullName);
            else RenderMemberCards(selected.FullName);
        }

        private void HideSuggestions()
        {
            if (lstSearchSuggestions != null)
            {
                lstSearchSuggestions.Visible = false;
                lstSearchSuggestions.ClearSelected();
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

        public void RefreshData()
        {
            _members = _memberService.GetMembersByPT(_ptId);
            UpdateViewMode();
        }

        private static Color GetAvatarColor(int colorIndex)
        {
            int idx = Math.Abs(colorIndex) % AvatarPalette.Length;
            return AvatarPalette[idx];
        }

        private static string RemoveDiacritics(string text)
        {
            if (string.IsNullOrEmpty(text)) return string.Empty;
            string normalized = text.Normalize(NormalizationForm.FormD);
            var sb = new StringBuilder(normalized.Length);
            foreach (char c in normalized)
            {
                if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark)
                    sb.Append(c);
            }
            return sb.ToString().Normalize(NormalizationForm.FormC).Replace('đ', 'd').Replace('Đ', 'D');
        }

        private void SetupGridColumns()
        {
            dgvMembers.Columns.Clear();
            dgvMembers.AutoGenerateColumns = false;
            dgvMembers.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
            dgvMembers.ScrollBars = ScrollBars.Vertical;

            dgvMembers.Columns.Add(new DataGridViewTextBoxColumn
            {
                HeaderText = "MÃ HV",
                DataPropertyName = "MemberCode",
                FillWeight = 8f,
                MinimumWidth = 60
            });

            dgvMembers.Columns.Add(new DataGridViewTextBoxColumn
            {
                HeaderText = "HỌ VÀ TÊN",
                DataPropertyName = "FullName",
                FillWeight = 18f,
                MinimumWidth = 125
            });

            dgvMembers.Columns.Add(new DataGridViewTextBoxColumn
            {
                HeaderText = "SĐT",
                DataPropertyName = "Phone",
                FillWeight = 12f,
                MinimumWidth = 88
            });

            dgvMembers.Columns.Add(new DataGridViewTextBoxColumn
            {
                HeaderText = "GÓI TẬP",
                DataPropertyName = "PackageName",
                FillWeight = 13f,
                MinimumWidth = 82
            });

            dgvMembers.Columns.Add(new DataGridViewTextBoxColumn
            {
                HeaderText = "ĐÃ TẬP",
                DataPropertyName = "SessionsTaughtText",
                FillWeight = 8.5f,
                MinimumWidth = 62
            });

            dgvMembers.Columns.Add(new DataGridViewTextBoxColumn
            {
                HeaderText = "CÒN LẠI",
                DataPropertyName = "RemainingSessionsText",
                FillWeight = 10f,
                MinimumWidth = 72
            });

            dgvMembers.Columns.Add(new DataGridViewTextBoxColumn
            {
                HeaderText = "GẦN NHẤT",
                DataPropertyName = "LastTrainingDateText",
                FillWeight = 10.5f,
                MinimumWidth = 78
            });

            dgvMembers.Columns.Add(new DataGridViewTextBoxColumn
            {
                HeaderText = "MỤC TIÊU",
                DataPropertyName = "Goal",
                FillWeight = 15f,
                MinimumWidth = 90
            });

            var btnCol = new DataGridViewButtonColumn
            {
                HeaderText = "THAO TÁC",
                Text = "Xem InBody",
                UseColumnTextForButtonValue = true,
                FillWeight = 11f,
                MinimumWidth = 84,
                FlatStyle = FlatStyle.Flat
            };
            btnCol.DefaultCellStyle.BackColor = PTUITheme.PrimaryLime;
            btnCol.DefaultCellStyle.ForeColor = Color.Black;
            btnCol.DefaultCellStyle.SelectionBackColor = PTUITheme.LimeHover;
            btnCol.DefaultCellStyle.SelectionForeColor = Color.Black;
            btnCol.DefaultCellStyle.Font = PTUITheme.FontSmallBold;
            dgvMembers.Columns.Add(btnCol);
            var aiCol = new DataGridViewButtonColumn
            {
                HeaderText = "TRỢ LÝ AI", Text = "Tóm tắt", UseColumnTextForButtonValue = true,
                MinimumWidth = 82, FillWeight = 10f, FlatStyle = FlatStyle.Flat
            };
            aiCol.DefaultCellStyle.BackColor = PTUITheme.InputBg;
            aiCol.DefaultCellStyle.ForeColor = PTUITheme.TextWhite;
            dgvMembers.Columns.Add(aiCol);

            dgvMembers.CellContentClick += (s, e) =>
            {
                if (e.RowIndex >= 0 && e.RowIndex < _currentGridMembers.Count && (e.ColumnIndex == btnCol.Index || e.ColumnIndex == aiCol.Index))
                {
                    var m = _currentGridMembers[e.RowIndex];
                    if (e.ColumnIndex == aiCol.Index) OpenTrainerAssistant(m.MemberID);
                    else TriggerViewMember(m);
                }
            };
        }

        private void OpenTrainerAssistant(int memberId)
        {
            using var assistant = new TrainerAssistantForm(_ptId, memberId);
            assistant.ShowDialog(this);
        }

        private void TriggerViewMember(PTMemberSummaryDto m)
        {
            if (OnViewMemberHistoryByIdRequested != null)
                OnViewMemberHistoryByIdRequested.Invoke(m.MemberID);
            else
                OnViewMemberHistoryRequested?.Invoke(m.FullName);
        }

        private List<PTMemberSummaryDto> GetFilteredMembers(string? overrideKeyword = null)
        {
            string raw = (overrideKeyword ?? (_imeWatcher?.IsComposing == true ? _liveSearchText : txtSearch.Text)).Trim();
            if (string.IsNullOrEmpty(raw))
            {
                return _members
                    .OrderByDescending(m => m.LastTrainingDate ?? DateTime.MinValue)
                    .ThenBy(m => m.FullName)
                    .ToList();
            }

            string kwLower = raw.ToLowerInvariant();
            string kwNoSign = RemoveDiacritics(kwLower);
            string kwDigits = kwLower.Replace(".", "").Replace(" ", "").Replace("-", "");

            return _members
                .Where(m =>
                    m.FullName.ToLowerInvariant().Contains(kwLower) ||
                    RemoveDiacritics(m.FullName.ToLowerInvariant()).Contains(kwNoSign) ||
                    (!string.IsNullOrEmpty(kwDigits) && m.Phone.Replace(".", "").Replace(" ", "").Replace("-", "").Contains(kwDigits)) ||
                    m.MemberCode.ToLowerInvariant().Contains(kwLower) ||
                    m.PackageName.ToLowerInvariant().Contains(kwLower))
                .OrderByDescending(m => m.LastTrainingDate ?? DateTime.MinValue)
                .ThenBy(m => m.FullName)
                .ToList();
        }

        private void UpdateViewMode()
        {
            if (_isGridView)
            {
                btnViewGrid.Font = PTUITheme.FontBold;
                btnViewGrid.ForeColor = PTUITheme.PrimaryLime;
                btnViewCards.Font = PTUITheme.FontRegular;
                btnViewCards.ForeColor = PTUITheme.TextMuted;

                pnlCardsContainer.Visible = false;
                dgvMembers.Visible = true;
                RenderGridView();
            }
            else
            {
                btnViewCards.Font = PTUITheme.FontBold;
                btnViewCards.ForeColor = PTUITheme.PrimaryLime;
                btnViewGrid.Font = PTUITheme.FontRegular;
                btnViewGrid.ForeColor = PTUITheme.TextMuted;

                dgvMembers.Visible = false;
                pnlCardsContainer.Visible = true;
                RenderMemberCards();
            }
        }

        private void RenderGridView(string? overrideKeyword = null)
        {
            _currentGridMembers = GetFilteredMembers(overrideKeyword);

            var displayList = _currentGridMembers.Select(m => new
            {
                m.MemberCode,
                m.FullName,
                m.Phone,
                m.PackageName,
                SessionsTaughtText = $"{m.SessionsTaughtByPT} buổi",
                RemainingSessionsText = m.TotalPTSessions > 0
                    ? $"{m.RemainingPTSessions}/{m.TotalPTSessions} buổi"
                    : "Không giới hạn",
                LastTrainingDateText = m.LastTrainingDate.HasValue
                    ? m.LastTrainingDate.Value.ToString("dd/MM/yyyy")
                    : "Chưa tập",
                m.Goal
            }).ToList();

            dgvMembers.DataSource = displayList;
        }

        private void RenderMemberCards(string? overrideKeyword = null)
        {
            if (pnlCardsContainer.ClientSize.Width <= 0) return;

            var filtered = GetFilteredMembers(overrideKeyword);

            int vScrollW = SystemInformation.VerticalScrollBarWidth;
            int containerW = pnlCardsContainer.ClientSize.Width;
            int safeAvailableW = containerW - (pnlCardsContainer.VerticalScroll.Visible ? 4 : (vScrollW + 6));
            if (safeAvailableW < 280) safeAvailableW = 280;

            pnlCardsContainer.SuspendLayout();

            if (filtered.Count == 0)
            {
                pnlCardsContainer.Controls.Clear();
                var emptyPanel = new Panel
                {
                    Width = Math.Max(320, safeAvailableW - 16),
                    Height = 140,
                    BackColor = PTUITheme.CardBg,
                    Margin = new Padding(8, 12, 8, 8)
                };
                emptyPanel.Paint += (s, e) =>
                {
                    e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                    Rectangle r = emptyPanel.ClientRectangle;
                    PTUITheme.DrawCard(e.Graphics, new Rectangle(r.X, r.Y, r.Width - 1, r.Height - 1), radius: 12);
                    string msg = _members.Count == 0
                        ? "Hiện chưa có hội viên nào có lịch tập với bạn trong hệ thống."
                        : $"Không tìm thấy hội viên nào khớp với \"{txtSearch.Text.Trim()}\".";
                    TextRenderer.DrawText(e.Graphics, msg, PTUITheme.FontBold, r, PTUITheme.TextMuted,
                        TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
                };
                pnlCardsContainer.Controls.Add(emptyPanel);
                pnlCardsContainer.ResumeLayout(true);
                return;
            }

            int gap = 16;
            int columns;
            if (safeAvailableW >= 1550) columns = 4;
            else if (safeAvailableW >= 1040) columns = 3;
            else if (safeAvailableW >= 660) columns = 2;
            else columns = 1;

            int cardWidth = (safeAvailableW / columns) - gap;
            if (cardWidth < 280) cardWidth = 280;

            pnlCardsContainer.Controls.Clear();
            foreach (var m in filtered)
            {
                Panel card = CreateMemberCard(m, cardWidth, gap);
                pnlCardsContainer.Controls.Add(card);
            }

            pnlCardsContainer.ResumeLayout(true);
        }

        private Panel CreateMemberCard(PTMemberSummaryDto m, int cardWidth, int gap)
        {
            Color avatarColor = GetAvatarColor(m.ColorIndex);

            var card = new PTUITheme.DoubleBufferedPanel
            {
                Tag = m,
                Width = cardWidth,
                Height = 258,
                Margin = new Padding(gap / 2, 0, gap / 2, gap),
                BackColor = PTUITheme.CardBg
            };

            bool isHovered = false;
            card.MouseEnter += (s, e) => { isHovered = true; card.Invalidate(); };
            card.MouseLeave += (s, e) => { isHovered = false; card.Invalidate(); };

            card.Paint += (s, e) =>
            {
                Graphics g = e.Graphics;
                g.SmoothingMode = SmoothingMode.AntiAlias;
                Rectangle r = card.ClientRectangle;

                Color borderColor = isHovered ? PTUITheme.PrimaryLime : PTUITheme.CardBorder;
                Color bgColor = isHovered ? Color.FromArgb(26, 30, 42) : PTUITheme.CardBg;
                PTUITheme.DrawCard(g, new Rectangle(r.X, r.Y, r.Width - 1, r.Height - 1), radius: 12, customBg: bgColor, customBorder: borderColor);

                // Avatar
                Rectangle avRect = new Rectangle(16, 16, 44, 44);
                using (SolidBrush b = new SolidBrush(Color.FromArgb(28, avatarColor.R, avatarColor.G, avatarColor.B)))
                {
                    PTUITheme.FillRoundedRectangle(g, b, avRect, 10);
                }
                using (Pen p = new Pen(Color.FromArgb(60, avatarColor.R, avatarColor.G, avatarColor.B), 1.2f))
                {
                    PTUITheme.DrawRoundedRectangle(g, p, avRect, 10);
                }
                TextRenderer.DrawText(g, m.Initials, PTUITheme.FontBold, avRect, avatarColor,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);

                // Phone badge
                int phoneW = 96;
                int phoneX = card.Width - 16 - phoneW;
                Rectangle phoneRect = new Rectangle(phoneX, 16, phoneW, 24);
                PTUITheme.DrawBadge(g, string.IsNullOrWhiteSpace(m.Phone) ? "--" : m.Phone, phoneRect,
                    Color.FromArgb(24, 28, 38), PTUITheme.TextMuted, PTUITheme.FontSmall, 6);

                // Name & Package
                int textLeft = 68;
                int textW = Math.Max(60, phoneX - textLeft - 8);
                Rectangle nameRect = new Rectangle(textLeft, 14, textW, 22);
                TextRenderer.DrawText(g, m.FullName, PTUITheme.FontBold, nameRect, PTUITheme.TextWhite,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);

                Rectangle pkgRect = new Rectangle(textLeft, 38, textW, 18);
                TextRenderer.DrawText(g, $"{m.MemberCode}  •  {m.PackageName}", PTUITheme.FontSmall, pkgRect, PTUITheme.TextMuted,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);

                // Stats Box: 3 cột (Đã tập | Còn lại | Gần nhất)
                Rectangle statsBox = new Rectangle(16, 68, card.Width - 32, 52);
                PTUITheme.DrawCard(g, statsBox, radius: 8, customBg: Color.FromArgb(20, 24, 34), customBorder: Color.FromArgb(36, 44, 60));

                int colW = statsBox.Width / 3;

                // Cột 1: Đã tập
                TextRenderer.DrawText(g, "ĐÃ TẬP", PTUITheme.FontSmall,
                    new Rectangle(statsBox.X + 8, statsBox.Y + 5, colW - 10, 17), PTUITheme.TextMuted,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
                TextRenderer.DrawText(g, $"{m.SessionsTaughtByPT} buổi", PTUITheme.FontBold,
                    new Rectangle(statsBox.X + 8, statsBox.Y + 24, colW - 10, 22), PTUITheme.PrimaryLime,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);

                // Cột 2: Còn lại
                int c2X = statsBox.X + colW;
                using (Pen pDivider = new Pen(Color.FromArgb(38, 46, 62), 1f))
                {
                    g.DrawLine(pDivider, c2X, statsBox.Y + 8, c2X, statsBox.Bottom - 8);
                    g.DrawLine(pDivider, c2X + colW, statsBox.Y + 8, c2X + colW, statsBox.Bottom - 8);
                }

                string remainText = m.TotalPTSessions > 0 ? $"{m.RemainingPTSessions}/{m.TotalPTSessions}" : "--";
                TextRenderer.DrawText(g, "GÓI CÒN", PTUITheme.FontSmall,
                    new Rectangle(c2X + 8, statsBox.Y + 5, colW - 10, 17), PTUITheme.TextMuted,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
                TextRenderer.DrawText(g, remainText, PTUITheme.FontBold,
                    new Rectangle(c2X + 8, statsBox.Y + 24, colW - 10, 22),
                    m.RemainingPTSessions > 0 ? Color.FromArgb(250, 204, 21) : PTUITheme.TextMuted,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);

                // Cột 3: Gần nhất
                int c3X = statsBox.X + colW * 2;
                string lastText = m.LastTrainingDate.HasValue ? m.LastTrainingDate.Value.ToString("dd/MM/yy") : "Chưa";
                TextRenderer.DrawText(g, "GẦN NHẤT", PTUITheme.FontSmall,
                    new Rectangle(c3X + 8, statsBox.Y + 5, statsBox.Right - c3X - 10, 17), PTUITheme.TextMuted,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
                TextRenderer.DrawText(g, lastText, PTUITheme.FontBold,
                    new Rectangle(c3X + 8, statsBox.Y + 24, statsBox.Right - c3X - 10, 22), PTUITheme.Cyan,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);

                // Goal Box
                Rectangle goalRect = new Rectangle(16, 128, card.Width - 32, 64);
                PTUITheme.DrawCard(g, goalRect, radius: 8, customBg: Color.FromArgb(18, 22, 30), customBorder: Color.FromArgb(32, 40, 56));

                Rectangle goalTextRect = new Rectangle(goalRect.X + 10, goalRect.Y + 6, goalRect.Width - 20, goalRect.Height - 12);
                using (Font fontGoal = new Font("Segoe UI", 8.5f, FontStyle.Regular))
                {
                    TextRenderer.DrawText(g, $"Mục tiêu: {m.Goal}", fontGoal, goalTextRect, Color.FromArgb(220, 226, 238),
                        TextFormatFlags.Left | TextFormatFlags.Top | TextFormatFlags.WordBreak | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
                }
            };

            Button btnView = new Button
            {
                Text = "Hồ sơ & InBody",
                Font = PTUITheme.FontSmallBold,
                ForeColor = Color.Black,
                BackColor = PTUITheme.PrimaryLime,
                FlatStyle = FlatStyle.Flat,
                Cursor = Cursors.Hand,
                UseMnemonic = false,
                Height = 38,
                Width = (card.Width - 40) / 2,
                Location = new Point(16, 204)
            };
            btnView.FlatAppearance.BorderSize = 0;
            btnView.MouseEnter += (s, e) => { btnView.BackColor = PTUITheme.LimeHover; btnView.Invalidate(); };
            btnView.MouseLeave += (s, e) => { btnView.BackColor = PTUITheme.PrimaryLime; btnView.Invalidate(); };
            btnView.Paint += (s, pe) =>
            {
                pe.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                Rectangle br = btnView.ClientRectangle;
                using (SolidBrush sb = new SolidBrush(btnView.BackColor))
                {
                    PTUITheme.FillRoundedRectangle(pe.Graphics, sb, br, 8);
                }
                TextRenderer.DrawText(pe.Graphics, btnView.Text, btnView.Font, br, Color.Black,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
            };
            btnView.Click += (s, e) => TriggerViewMember(m);

            var assistantButton = new Button
            {
                Text = "Trợ lý AI", Height = btnView.Height,
                Location = new Point(btnView.Right + 8, btnView.Top), Width = card.Width - btnView.Right - 24
            };
            PTUITheme.StyleReviewButton(assistantButton);
            assistantButton.Click += (_, _) => OpenTrainerAssistant(m.MemberID);
            card.Controls.Add(btnView);
            card.Controls.Add(assistantButton);
            return card;
        }

        private void btnSearch_Click(object sender, EventArgs e)
        {
            HideSuggestions();
            string kw = _imeWatcher?.IsComposing == true ? _liveSearchText : txtSearch.Text;
            if (_isGridView) RenderGridView(kw);
            else RenderMemberCards(kw);
        }

        private void txtSearch_KeyDown(object sender, KeyEventArgs e)
        {
            if (lstSearchSuggestions.Visible && _suggestionItems.Count > 0)
            {
                if (e.KeyCode == Keys.Down)
                {
                    e.SuppressKeyPress = true;
                    lstSearchSuggestions.SelectedIndex = Math.Min(_suggestionItems.Count - 1, lstSearchSuggestions.SelectedIndex + 1);
                    return;
                }
                if (e.KeyCode == Keys.Up)
                {
                    e.SuppressKeyPress = true;
                    lstSearchSuggestions.SelectedIndex = Math.Max(0, lstSearchSuggestions.SelectedIndex - 1);
                    return;
                }
                if (e.KeyCode == Keys.Escape)
                {
                    e.SuppressKeyPress = true;
                    HideSuggestions();
                    return;
                }
                if (e.KeyCode == Keys.Enter && lstSearchSuggestions.SelectedIndex >= 0)
                {
                    e.SuppressKeyPress = true;
                    ConfirmSuggestionSelection();
                    return;
                }
            }

            if (e.KeyCode == Keys.Enter)
            {
                e.SuppressKeyPress = true;
                btnSearch_Click(sender, EventArgs.Empty);
            }
        }

        private void btnViewCards_Click(object sender, EventArgs e)
        {
            _isGridView = false;
            UpdateViewMode();
        }

        private void btnViewGrid_Click(object sender, EventArgs e)
        {
            _isGridView = true;
            UpdateViewMode();
        }
    }
}
