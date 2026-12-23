using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Threading.Tasks;
using System.Windows.Forms;
using QuanLyGym.BLL.Services;

namespace QuanLyGym.UI.Forms.Chat
{
    /// <summary>
    /// UserControl AI Chatbot hỗ trợ tư vấn học viên, bài tập và dịch vụ Gym.
    /// Thiết kế chuẩn WinForms hiện đại, bất đồng bộ (async/await), tự động căn lề và tính kích thước bubble.
    /// </summary>
    public partial class ucChatbot : UserControl
    {
        // Vị trí trục Y để xếp các tin nhắn liên tiếp
        private int _currentContentHeight = 12;

        // Trạng thái hiệu ứng loading
        private int _dotCount = 0;

        // Service xử lý nghiệp vụ kết nối SQL Server Database & BMI
        private string _loadingText = "Đang xử lý";
        private readonly int _account = Helpers.UserSession.AccountID;
        private readonly string _role = Helpers.UserSession.Role;
        private bool SameSession => _account == Helpers.UserSession.AccountID && _role == Helpers.UserSession.Role && !Helpers.UserSession.IsLoggingOut;
        private readonly GeminiChatSession _session;
        private readonly CancellationTokenSource _lifetime = new();
        private readonly Font _textFont = new("Segoe UI", 9.75F, FontStyle.Regular);
        private readonly Font _boldFont = new("Segoe UI", 9.75F, FontStyle.Bold);
        private readonly Font _metaFont = new("Segoe UI", 8.5F, FontStyle.Regular);
        private readonly Font _senderFont = new("Segoe UI", 8.25F, FontStyle.Bold);

        /// <summary>
        /// Cho phép tầng ngoài (Form cha hoặc BLL) đăng ký hàm xử lý AI tùy biến (Gemini, OpenAI, Local LLM,...).
        /// Nếu không gán, hệ thống sẽ sử dụng bộ xử lý Gym AI kết nối Database mặc định.
        /// </summary>
        [System.ComponentModel.Browsable(false)]
        [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
        public Func<string, Task<string>>? CustomAiHandler { get; set; }

        internal void UseTrainer(int ptId) => _session.TrainerId = ptId;

        internal void UseTrainingPlan(int planId)
        {
            _session.SelectedPlanId = planId;
            AddMessage("Bạn có thể hỏi về lịch tập, chế độ dinh dưỡng hoặc bài thay thế cho giáo án đã chọn.", false);
        }
        public ucChatbot() : this(new GeminiChatSession(Helpers.UserSession.Role, Helpers.UserSession.AccountID, Services.MemberService.Instance.CurrentMemberId)) { }

        internal ucChatbot(GeminiChatSession session)
        {
            _session = session;
            InitializeComponent();
            DisplayMode();
            _session.ProgressChanged = message =>
            {
                if (IsDisposed || Disposing || !SameSession) return;
                _loadingText = message;
                lblLoading.Text = message + "…";
            };
            _session.ConfirmOnline = () => SameSession && !IsDisposed && !Disposing;
            _session.ConfirmPlanSharing = () => SameSession && !IsDisposed && !Disposing;
            Disposed += ReleaseChat;
            void ReleaseChat(object? sender, EventArgs args)
            {
                Disposed -= ReleaseChat;
                _lifetime.Cancel();
                _session.Clear();
                _session.ProgressChanged = null;
                _session.ConfirmPlanSharing = null;
                _session.ConfirmOnline = null;
                _lifetime.Dispose();
                _textFont.Dispose();
                _boldFont.Dispose();
                _metaFont.Dispose();
                _senderFont.Dispose();
            }

            // Bật DoubleBuffered cho container để cuộn mượt mà và chống giật nháy hình (flicker)
            EnableDoubleBuffering(pnlChatContainer);
        }

        private void DisplayMode(string? mode = null)
        {
            lblStatus.Visible = false;
            lblStatus.Text = string.Empty;
            lblSubtitle.Left = lblTitle.Left + 2;
        }

        private void ucChatbot_Load(object sender, EventArgs e)
        {
            lblSubtitle.Text = Helpers.UserSession.Role switch
            {
                Helpers.UserSession.ROLE_ADMIN => "Tra cứu doanh thu, thiết bị, sự cố & vận hành",
                Helpers.UserSession.ROLE_PT => "Tra cứu lịch dạy, lớp phụ trách & học viên",
                _ => "Tư vấn bài tập, dinh dưỡng & thông tin phòng tập"
            };

            DisplayMode();

            // Hiển thị tin nhắn chào mừng ban đầu từ Trợ lý AI
            DisplayInitialGreeting();

            // Focus vào ô nhập liệu để người dùng có thể gõ ngay
            txtMessageInput.Focus();
        }

        /// <summary>
        /// Lời chào mở đầu từ AI
        /// </summary>
        private void DisplayInitialGreeting()
        {
            if (Helpers.UserSession.Role == Helpers.UserSession.ROLE_MEMBER)
            {
                AddMessage("Chào bạn! 👋 Bạn muốn xem thông tin nào hôm nay?\n\n" +
                    "• Gói tập của mình đăng ký ở chi nhánh nào?\n" +
                    "• Gói của mình hết hạn ngày nào?\n" +
                    "• Mình còn bao nhiêu buổi PT?\n" +
                                        "• Tuần này mình có lịch PT khi nào?\n" +
                    "• Chi nhánh mình có lớp nào còn chỗ?\n" +
                    "• Tháng này mình đi tập mấy buổi?\n" +
                    "• So sánh các lần đo InBody gần đây", isUser: false);
                return;
            }
            string greeting = Helpers.UserSession.Role == Helpers.UserSession.ROLE_ADMIN
                ? "Trợ lý AI vận hành\n\n" +
                  "• AI Tóm tắt vận hành hôm nay\n" +
                  "• Tháng này chi nhánh nào doanh thu cao nhất?\n" +
                  "• Gói tập nào bán chạy nhất tháng này?\n" +
                  "• Có bao nhiêu hội viên sắp hết hạn gói trong 7 ngày tới?\n" +
                  "• Thiết bị nào đang hỏng hoặc sắp đến hạn bảo trì?\n" +
                  "• Hiện có bao nhiêu sự cố chưa xử lý?\n" +
                  "• Tải lịch và tỷ lệ hủy lịch của PT tháng này?\n" +
                  "• Lớp nào ít học viên nhất và khung giờ cao điểm check-in?"
                : "Trợ lý AI huấn luyện\n\n" +
                  "• Hôm nay mình dạy những ca nào?\n" +
                  "• Tuần này mình phụ trách những lớp nào?\n" +
                  "• Khung giờ trống hôm nay của mình là khi nào?\n" +
                  "• Học viên [họ tên đầy đủ] còn bao nhiêu buổi PT?";
            AddMessage(greeting, isUser: false);
        }

        #region Xử lý Gửi Tin Nhắn

        private async void btnSend_Click(object sender, EventArgs e)
        {
            await ExecuteSendMessageAsync();
        }

        private async void txtMessageInput_KeyDown(object sender, KeyEventArgs e)
        {
            // Nhấn Enter mà không giữ phím Shift: Kích hoạt gửi tin nhắn
            if (e.KeyCode == Keys.Enter && !e.Shift)
            {
                e.SuppressKeyPress = true; // Ngăn chặn phát tiếng 'beep' và không tạo dòng mới
                await ExecuteSendMessageAsync();
            }
        }

        /// <summary>
        /// Luồng xử lý gửi tin nhắn chính (Bất đồng bộ - async/await)
        /// </summary>
        internal Task AskAsync(string question)
        {
            if (!btnSend.Enabled) return Task.CompletedTask;
            txtMessageInput.Text = question;
            return ExecuteSendMessageAsync();
        }

        private async Task ExecuteSendMessageAsync()
        {
            string query = txtMessageInput.Text.Trim();

            // 1. Validate dữ liệu nhập vào: Không được rỗng hoặc chỉ toàn khoảng trắng
            if (string.IsNullOrWhiteSpace(query))
            {
                return;
            }

            // 2. Thêm tin nhắn của User vào khung chat ngay lập tức
            AddMessage(query, isUser: true);

            // 3. Xóa trắng ô TextBox nhập liệu
            txtMessageInput.Clear();

            // 4. Khóa tạm thời nút gửi và ô nhập liệu trong khi AI đang xử lý (ngăn spam)
            SetInputState(isProcessing: true);

            // 5. Bật trạng thái Loading "AI đang suy nghĩ..."
            SetLoadingState(true);

            // 6. Tự động cuộn xuống tin nhắn mới nhất
            ScrollToBottom();

            try
            {
                // 7. Gọi hàm xử lý AI bất đồng bộ (Non-blocking UI)
                string aiResponse;
                if (!SameSession)
                {
                    _session.Clear();
                    SetLoadingState(false);
                    AddMessage("Phiên đăng nhập đã thay đổi. Vui lòng mở lại cửa sổ Trợ lý AI.", isUser: false);
                    return;
                }
                if (CustomAiHandler != null)
                {
                    aiResponse = await CustomAiHandler(query);
                }
                else
                {
                    aiResponse = await _session.ReplyAsync(query, _lifetime.Token);
                }

                if (IsDisposed || Disposing) return;
                if (!SameSession)
                {
                    _session.Clear();
                    SetLoadingState(false);
                    AddMessage("Phiên đăng nhập đã thay đổi. Vui lòng mở lại cửa sổ Trợ lý AI.", isUser: false);
                    return;
                }
                if (CustomAiHandler == null) DisplayMode(_session.LastMode);
                // 8. Tắt trạng thái Loading
                SetLoadingState(false);

                // 9. Thêm tin nhắn phản hồi của AI vào khung chat
                AddMessage(aiResponse, isUser: false);
            }
            catch (Exception) when (IsDisposed || Disposing) { }
            catch (Exception)
            {
                SetLoadingState(false);
                AddMessage("Chưa xử lý được câu hỏi. Vui lòng thử lại.", isUser: false);
            }
            finally
            {
                // 10. Mở lại tương tác nhập liệu và cuộn xuống cuối
                if (!IsDisposed && !Disposing) {
                SetLoadingState(false);
                SetInputState(isProcessing: false);
                ScrollToBottom();
                txtMessageInput.Focus();
                }
            }
        }

        #endregion

        #region Hiển thị Bong bóng Chat (Message Bubble)

        /// <summary>
        /// Tạo và thêm một bong bóng tin nhắn vào khung chat
        /// </summary>
        /// <param name="message">Nội dung tin nhắn</param>
        /// <param name="isUser">True: Người dùng (Căn phải); False: AI (Căn trái)</param>
        public void AddMessage(string message, bool isUser)
        {
            pnlChatContainer.SuspendLayout();

            int containerWidth = pnlChatContainer.ClientSize.Width - 30;
            if (containerWidth < 250) containerWidth = 250;

            int maxBubbleWidth = (int)(containerWidth * 0.75); // Bong bóng chiếm tối đa 75% chiều rộng
            Font textFont = _textFont;
            Font metaFont = _metaFont;

            // Đo kích thước thực tế của đoạn text
            Size proposedSize = new Size(maxBubbleWidth - 28, int.MaxValue);
            Size textSize = TextRenderer.MeasureText(
                message, 
                textFont, 
                proposedSize, 
                TextFormatFlags.WordBreak | TextFormatFlags.TextBoxControl);

            // Đo kích thước nhãn thời gian
            string timeText = DateTime.Now.ToString("HH:mm");
            Size timeSize = TextRenderer.MeasureText(timeText, metaFont);

            // Chiều rộng bong bóng có khoảng đệm thoáng đãng
            int contentWidth = Math.Max(textSize.Width + 28, timeSize.Width + 50);
            int bubbleWidth = Math.Max(contentWidth, 130);

            // Bố cục chiều dọc rõ ràng:
            int senderTop = 8;
            int senderHeight = 18;

            int textTop = senderTop + senderHeight + 2; // 28
            int textHeight = textSize.Height + 4;

            // Thời gian đặt bên dưới hẳn phần nội dung text, lề dưới dư 8px an toàn chống mất nét
            int timeTop = textTop + textHeight + 4;
            int timeHeight = timeSize.Height + 4;

            int bubbleHeight = timeTop + timeHeight + 8;

            // 1. Khung hàng chứa tin nhắn (Row Item Panel)
            Panel pnlRow = new Panel
            {
                Width = containerWidth,
                Height = bubbleHeight,
                // WinForms positions new controls relative to the scrolled viewport.
                Location = new Point(14, _currentContentHeight + pnlChatContainer.AutoScrollPosition.Y),
                BackColor = Color.Transparent,
                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
                Tag = isUser
            };

            // 2. Khung bong bóng tin nhắn (Bubble Panel)
            Panel pnlBubble = new Panel
            {
                Width = bubbleWidth,
                Height = bubbleHeight,
                BackColor = isUser ? Color.FromArgb(37, 99, 235) : Color.White
            };

            // Tô viền nhẹ cho bong bóng AI trên nền xám
            if (!isUser)
            {
                pnlBubble.Paint += (s, pe) =>
                {
                    using Pen pen = new Pen(Color.FromArgb(226, 232, 240), 1);
                    pe.Graphics.DrawRectangle(pen, 0, 0, pnlBubble.Width - 1, pnlBubble.Height - 1);
                };
            }

            // Đặt vị trí Căn lề: User căn phải, AI căn trái
            if (isUser)
            {
                pnlBubble.Location = new Point(containerWidth - bubbleWidth, 0);
            }
            else
            {
                pnlBubble.Location = new Point(0, 0);
            }

            // 3. Nhãn người gửi (Header nhỏ)
            Label lblSender = new Label
            {
                AutoSize = false,
                Text = isUser ? "Bạn" : "🤖 Trợ lý AI",
                Font = _senderFont,
                ForeColor = isUser ? Color.FromArgb(224, 242, 254) : Color.FromArgb(30, 41, 59),
                Location = new Point(12, senderTop),
                Size = new Size(bubbleWidth - 24, senderHeight),
                UseMnemonic = false
            };

            // 4. Nội dung tin nhắn
            Label lblText = new Label
            {
                Text = message,
                Font = textFont,
                ForeColor = isUser ? Color.White : Color.FromArgb(15, 23, 42),
                Location = new Point(12, textTop),
                Size = new Size(textSize.Width + 4, textHeight),
                AutoSize = false,
                UseMnemonic = false
            };

            // 5. Thời gian gửi (Timestamp) - Định dạng rõ nét, không bị mất nét đáy hay cạnh
            Label lblTime = new Label
            {
                Text = timeText,
                Font = metaFont,
                ForeColor = isUser ? Color.FromArgb(224, 242, 254) : Color.FromArgb(100, 116, 139),
                Location = new Point(bubbleWidth - timeSize.Width - 14, timeTop),
                Size = new Size(timeSize.Width + 4, timeHeight),
                AutoSize = false,
                TextAlign = ContentAlignment.MiddleRight,
                UseMnemonic = false
            };

            pnlBubble.Controls.Add(lblSender);
            if (!isUser && System.Text.RegularExpressions.Regex.IsMatch(message, @"\*\*|(?m)^\s*(?:#{1,6}|[-*])\s"))
            {
                var rich = new RichTextBox
                {
                    BorderStyle = BorderStyle.None, ReadOnly = true, DetectUrls = false, TabStop = false,
                    BackColor = pnlBubble.BackColor, ForeColor = lblText.ForeColor, Font = textFont,
                    Location = lblText.Location, Width = bubbleWidth - 24, ScrollBars = RichTextBoxScrollBars.None
                };
                pnlBubble.Controls.Add(rich);
                int measured = textHeight;
                rich.ContentsResized += (_, e) => measured = e.NewRectangle.Height + 4;
                _ = rich.Handle;
                var lines = message.Replace("\r\n", "\n").Split('\n');
                for (int i = 0; i < lines.Length; i++)
                {
                    var line = lines[i].TrimStart();
                    bool heading = System.Text.RegularExpressions.Regex.IsMatch(line, @"^#{1,6}\s");
                    if (heading) line = line.TrimStart('#').TrimStart();
                    line = System.Text.RegularExpressions.Regex.Replace(line, @"^[-*]\s+", "• ");
                    var parts = line.Split("**");
                    for (int j = 0; j < parts.Length; j++)
                    {
                        rich.SelectionFont = heading || j % 2 == 1 ? _boldFont : textFont;
                        rich.SelectedText = parts[j];
                    }
                    if (i < lines.Length - 1) rich.SelectedText = "\n";
                }
                rich.Height = measured;
                int delta = measured - textHeight;
                lblTime.Top += delta;
                pnlBubble.Height += delta;
                pnlRow.Height = pnlBubble.Height;
                lblText.Dispose();
            }
            else pnlBubble.Controls.Add(lblText);
            pnlBubble.Controls.Add(lblTime);

            pnlRow.Controls.Add(pnlBubble);
            pnlChatContainer.Controls.Add(pnlRow);

            _currentContentHeight += pnlRow.Height + 8;

            pnlChatContainer.ResumeLayout();

            ScrollToBottom();
        }

        #endregion

        #region Trạng thái Loading & Khóa Điều Khiển

        /// <summary>
        /// Bật/tắt trạng thái hiển thị "AI đang suy nghĩ..."
        /// </summary>
        public void SetLoadingState(bool isLoading)
        {
            pnlLoadingIndicator.Visible = isLoading;

            if (isLoading)
            {
                _dotCount = 0;
                _loadingText = "Đang xử lý";
                lblLoading.Text = _loadingText + "…";
                timerLoadingDots.Start();
            }
            else
            {
                timerLoadingDots.Stop();
            }
        }

        private void timerLoadingDots_Tick(object sender, EventArgs e)
        {
            _dotCount = (_dotCount + 1) % 4;
            string dots = new string('.', _dotCount + 1);
            lblLoading.Text = _loadingText + dots;
        }

        /// <summary>
        /// Khóa/mở các ô nhập liệu khi đang thực thi
        /// </summary>
        private void SetInputState(bool isProcessing)
        {
            btnClearChat.Enabled = !isProcessing;
            btnSend.Enabled = !isProcessing;
            btnSend.BackColor = isProcessing ? Color.FromArgb(148, 163, 184) : Color.FromArgb(37, 99, 235);
            txtMessageInput.ReadOnly = isProcessing;
        }

        /// <summary>
        /// Tự động cuộn thanh cuộn xuống cuối cùng
        /// </summary>
        private void ScrollToBottom()
        {
            if (pnlChatContainer.Controls.Count > 0)
            {
                Control lastControl = pnlChatContainer.Controls[pnlChatContainer.Controls.Count - 1];
                pnlChatContainer.ScrollControlIntoView(lastControl);
            }
        }

        private void btnClearChat_Click(object sender, EventArgs e)
        {
            var confirm = MessageBox.Show(
                "Bạn có chắc chắn muốn làm mới toàn bộ cuộc trò chuyện này không?",
                "Xác nhận làm mới",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Question);

            if (confirm == DialogResult.Yes)
            {
                _session.Clear();

                DisplayMode();
                foreach (var bubble in pnlChatContainer.Controls.Cast<Control>().ToArray()) bubble.Dispose();
                _currentContentHeight = 12;
                DisplayInitialGreeting();
                txtMessageInput.Clear();
                txtMessageInput.Focus();
            }
        }

        private void pnlChatContainer_Resize(object sender, EventArgs e)
        {
            // Điều chỉnh lại độ rộng các hàng chat khi cửa sổ thay đổi kích thước
            int newWidth = pnlChatContainer.ClientSize.Width - 30;
            if (newWidth < 200) return;

            pnlChatContainer.SuspendLayout();
            foreach (Control ctrl in pnlChatContainer.Controls)
            {
                if (ctrl is Panel row)
                {
                    row.Width = newWidth;
                    if (row.Tag is true && row.Controls.Count > 0)
                    {
                        Control bubble = row.Controls[0];
                        bubble.Location = new Point(Math.Max(0, newWidth - bubble.Width), 0);
                    }
                }
            }
            pnlChatContainer.ResumeLayout();
        }

        #endregion



        #region Tiện ích bổ trợ (Double Buffering)

        private static void EnableDoubleBuffering(Control control)
        {
            var property = typeof(Control).GetProperty(
                "DoubleBuffered",
                System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            property?.SetValue(control, true, null);
        }

        #endregion
    }
}
