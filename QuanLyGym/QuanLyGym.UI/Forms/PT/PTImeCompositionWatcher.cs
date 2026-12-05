using System;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

namespace QuanLyGym.UI.Forms.PT
{
    /// <summary>
    /// Theo dõi thông điệp WM_IME_COMPOSITION trên TextBox để đọc chuỗi tiếng Việt đang gõ dở
    /// từ bộ gõ Windows Telex IME ngay lập tức (realtime) mà không cần bấm Space hay click lại.
    /// </summary>
    internal sealed class PTImeCompositionWatcher : NativeWindow
    {
        private const int WM_IME_COMPOSITION = 0x010F;
        private const int WM_IME_ENDCOMPOSITION = 0x010E;
        private const int GCS_COMPSTR = 0x0008;

        [DllImport("imm32.dll")]
        private static extern IntPtr ImmGetContext(IntPtr hWnd);

        [DllImport("imm32.dll")]
        private static extern bool ImmReleaseContext(IntPtr hWnd, IntPtr hIMC);

        [DllImport("imm32.dll", CharSet = CharSet.Unicode)]
        private static extern int ImmGetCompositionString(IntPtr hIMC, int dwIndex, byte[]? lpBuf, int dwBufLen);

        private readonly TextBox _textBox;
        private readonly Action<string> _onLiveTextChanged;
        public bool IsComposing { get; private set; }

        public PTImeCompositionWatcher(TextBox textBox, Action<string> onLiveTextChanged)
        {
            _textBox = textBox;
            _onLiveTextChanged = onLiveTextChanged;

            if (_textBox.IsHandleCreated)
                AssignHandle(_textBox.Handle);

            _textBox.HandleCreated += (s, e) => AssignHandle(_textBox.Handle);
            _textBox.HandleDestroyed += (s, e) => ReleaseHandle();
        }

        protected override void WndProc(ref Message m)
        {
            base.WndProc(ref m);

            if (m.Msg == WM_IME_COMPOSITION)
            {
                if ((m.LParam.ToInt64() & GCS_COMPSTR) != 0)
                {
                    string comp = ReadCompositionString();
                    IsComposing = !string.IsNullOrEmpty(comp);
                    string liveText = BuildLiveText(comp);
                    _onLiveTextChanged(liveText);
                }
            }
            else if (m.Msg == WM_IME_ENDCOMPOSITION)
            {
                IsComposing = false;
                _onLiveTextChanged(_textBox.Text);
            }
        }

        private string ReadCompositionString()
        {
            IntPtr hImc = ImmGetContext(Handle);
            if (hImc == IntPtr.Zero) return string.Empty;
            try
            {
                int byteLen = ImmGetCompositionString(hImc, GCS_COMPSTR, null, 0);
                if (byteLen <= 0) return string.Empty;

                byte[] buf = new byte[byteLen];
                ImmGetCompositionString(hImc, GCS_COMPSTR, buf, byteLen);
                return Encoding.Unicode.GetString(buf).TrimEnd('\0');
            }
            finally
            {
                ImmReleaseContext(Handle, hImc);
            }
        }

        private string BuildLiveText(string comp)
        {
            string current = _textBox.Text ?? string.Empty;
            if (string.IsNullOrEmpty(comp)) return current;

            int start = Math.Clamp(_textBox.SelectionStart, 0, current.Length);
            int selLen = Math.Clamp(_textBox.SelectionLength, 0, current.Length - start);
            return current.Substring(0, start) + comp + current.Substring(start + selLen);
        }
    }
}
