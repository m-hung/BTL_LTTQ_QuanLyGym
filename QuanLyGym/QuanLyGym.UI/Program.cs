using System.Drawing;
using System.Windows.Forms;
using QuanLyGym.UI.Forms.Admin;
using QuanLyGym.UI.Forms.Common;
using QuanLyGym.UI.Forms.Member;
using QuanLyGym.UI.Forms.PT;
using QuanLyGym.UI.Helpers;

namespace QuanLyGym.UI
{
    internal static class Program
    {
        [STAThread]
        static void Main(string[] args)
        {
            ApplicationConfiguration.Initialize();

            while (true)
            {
                if (!ShowLogin())
                    return;

                Form? mainForm = UserSession.Role switch
                {
                    UserSession.ROLE_ADMIN => new frmAdminMain(),
                    UserSession.ROLE_PT => new frmPTMain(),
                    UserSession.ROLE_MEMBER => new frmMemberMain(),
                    _ => null
                };

                if (mainForm == null)
                {
                    MessageBox.Show($"Vai trò \"{UserSession.Role}\" không hợp lệ.", "Lỗi",
                        MessageBoxButtons.OK, MessageBoxIcon.Error);
                    UserSession.Clear();
                    continue;
                }

                Application.Run(mainForm);

                if (!UserSession.IsLoggingOut) return;
                UserSession.Clear();
            }
        }

        private static bool ShowLogin()
        {
            string? registeredUsername = null;
            Rectangle loginBounds;

            while (true)
            {
                using (var login = new frmLogin())
                {
                    if (registeredUsername != null)
                        login.SetRegisteredUsername(registeredUsername);

                    var result = login.ShowDialog();
                    if (result != DialogResult.Retry)
                        return result == DialogResult.OK;
                    loginBounds = login.Bounds;
                }

                using var registration = new frmMemberRegistration();
                registration.PerformAutoScale();
                registration.StartPosition = FormStartPosition.Manual;
                registration.Bounds = loginBounds;
                registeredUsername = registration.ShowDialog() == DialogResult.OK
                    ? registration.RegisteredUsername
                    : null;
            }
        }
    }
}
