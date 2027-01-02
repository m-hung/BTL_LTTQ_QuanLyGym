using System.Drawing;
using System.Windows.Forms;
using QuanLyGym.BLL.Services;

namespace QuanLyGym.UI.Forms.Member.Views;

/// <summary>Thanh toán VNPay mô phỏng dành cho bản WinForms nộp bài.</summary>
public sealed class frmVnPayPayment : Form
{
    private readonly MembershipPaymentSession _session;
    private readonly Action<string> _completed;
    private bool _handled;

    public frmVnPayPayment(MembershipPaymentSession session, Action<string> completed)
    {
        _session = session;
        _completed = completed;
        Text = "Thanh toán VNPay Sandbox - Mô phỏng";
        StartPosition = FormStartPosition.CenterParent;
        Size = new Size(620, 470);
        MinimumSize = new Size(560, 420);
        BackColor = Color.FromArgb(247, 249, 252);
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;

        var root = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 6, Padding = new Padding(28), BackColor = BackColor };
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 62));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 42));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 62));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 52));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 42));

        root.Controls.Add(new Label { Text = "VNPAY SANDBOX · THANH TOÁN MÔ PHỎNG", Font = new Font("Segoe UI", 15f, FontStyle.Bold), ForeColor = Color.FromArgb(29, 78, 216), Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft, UseMnemonic = false }, 0, 0);
        root.Controls.Add(new Label { Text = "Môi trường demo nội bộ cho bài tập WinForms — không kết nối website/IPN thật.", Font = new Font("Segoe UI", 9f), ForeColor = Color.FromArgb(71, 85, 105), Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft, UseMnemonic = false }, 0, 1);

        var info = new Panel { Dock = DockStyle.Fill, BackColor = Color.White, Padding = new Padding(16) };
        info.Paint += (_, e) => e.Graphics.DrawRectangle(Pens.LightGray, 0, 0, info.Width - 1, info.Height - 1);
        info.Controls.Add(new Label { Text = $"Mã giao dịch: #{session.MembershipID:D5}\nSố tiền thanh toán: {session.Amount:N0} VNĐ", Font = new Font("Segoe UI", 10f, FontStyle.Bold), ForeColor = Color.FromArgb(15, 23, 42), Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft, UseMnemonic = false });
        root.Controls.Add(info, 0, 2);
        root.Controls.Add(new Label { Text = "Chọn “Thanh toán thành công” để mô phỏng VNPay trả mã phản hồi 00.\nSau đó hệ thống sẽ tự kích hoạt gói và ghi nhận doanh thu.", Font = new Font("Segoe UI", 9.5f), ForeColor = Color.FromArgb(71, 85, 105), Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft, UseMnemonic = false }, 0, 3);

        var actions = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.RightToLeft, WrapContents = false, Padding = new Padding(0, 8, 0, 0) };
        var success = new Button { Text = "✓  Thanh toán thành công", Size = new Size(190, 38), BackColor = Color.FromArgb(22, 163, 74), ForeColor = Color.White, FlatStyle = FlatStyle.Flat, Font = new Font("Segoe UI", 9f, FontStyle.Bold), Cursor = Cursors.Hand };
        success.FlatAppearance.BorderSize = 0;
        success.Click += (_, _) => Complete(true);
        var cancel = new Button { Text = "Hủy giao dịch", Size = new Size(120, 38), BackColor = Color.White, ForeColor = Color.FromArgb(71, 85, 105), FlatStyle = FlatStyle.Flat, Font = new Font("Segoe UI", 9f, FontStyle.Bold), Cursor = Cursors.Hand };
        cancel.FlatAppearance.BorderColor = Color.LightGray;
        cancel.Click += (_, _) => Complete(false);
        actions.Controls.Add(success);
        actions.Controls.Add(cancel);
        root.Controls.Add(actions, 0, 4);
        root.Controls.Add(new Label { Text = "Demo thanh toán cục bộ · Không phát sinh giao dịch ngân hàng thật", Font = new Font("Segoe UI", 8.5f, FontStyle.Italic), ForeColor = Color.FromArgb(100, 116, 139), Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleCenter, UseMnemonic = false }, 0, 5);

        Controls.Add(root);
        FormClosing += (_, _) => { if (!_handled) MembershipPurchaseService.Instance.CancelPaymentSession(_session.MembershipID); };
    }

    private void Complete(bool success)
    {
        _handled = true;
        if (!success)
        {
            MembershipPurchaseService.Instance.CancelPaymentSession(_session.MembershipID);
            MessageBox.Show("Giao dịch đã bị hủy. Gói tập hiện tại không thay đổi.", "Thanh toán", MessageBoxButtons.OK, MessageBoxIcon.Information);
            Close();
            return;
        }

        bool ok = MembershipPurchaseService.Instance.CompleteLocalPayment(_session.MembershipID, out var message);
        MessageBox.Show(message, ok ? "Thanh toán thành công" : "Thanh toán thất bại", MessageBoxButtons.OK, ok ? MessageBoxIcon.Information : MessageBoxIcon.Warning);
        if (ok) _completed(message);
        else MembershipPurchaseService.Instance.CancelPaymentSession(_session.MembershipID);
        Close();
    }
}
