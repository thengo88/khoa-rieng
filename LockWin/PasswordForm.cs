using System;
using System.Drawing;
using System.Windows.Forms;

namespace LockWin;

// Hộp thoại nhập mật khẩu (dùng cho: đăng nhập mở quản lý, mở khóa ứng dụng, đổi mật khẩu).
public class PasswordForm : Form
{
    private InputBox tbPassword;
    private Button btnOk;
    private Func<string, bool> _verify;
    private Action _onSuccess;
    private Label lblError;

    public PasswordForm(Form owner, string title, string message, Func<string, bool> verify, Action onSuccess)
    {
        _verify = verify ?? (p => false);
        _onSuccess = onSuccess ?? (() => { });

        Text = title;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        StartPosition = FormStartPosition.CenterParent;
        if (owner != null) Owner = owner;
        ClientSize = new Size(460, 340);
        Theme.StyleForm(this);
        BackColor = Theme.Surface;

        var body = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = Theme.Surface,
            Padding = new Padding(24, 18, 24, 18)
        };
        var grid = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 6,
            BackColor = Theme.Surface
        };
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        grid.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        grid.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        grid.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        grid.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        grid.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        grid.RowStyles.Add(new RowStyle(SizeType.Absolute, 44));

        var lblMessage = new Label
        {
            Text = message ?? "",
            Font = Theme.FontBody,
            ForeColor = Theme.Text,
            BackColor = Theme.Surface,
            AutoSize = true,
            MaximumSize = new Size(400, 0),
            Margin = new Padding(0)
        };

        tbPassword = Theme.Input(true);
        tbPassword.Dock = DockStyle.Top;
        tbPassword.Margin = new Padding(0, 14, 0, 0);

        lblError = new Label
        {
            Text = "",
            Font = Theme.FontSmall,
            ForeColor = Theme.Danger,
            BackColor = Theme.Surface,
            AutoSize = true,
            Margin = new Padding(0, 6, 0, 0)
        };

        var chkShow = new CheckBox
        {
            Text = "Hiện mật khẩu",
            Font = Theme.FontSmall,
            ForeColor = Theme.Muted,
            BackColor = Theme.Surface,
            AutoSize = true,
            FlatStyle = FlatStyle.Flat,
            Margin = new Padding(0, 8, 0, 0)
        };
        chkShow.CheckedChanged += (s, e) =>
            tbPassword.Box.PasswordChar = chkShow.Checked ? '\0' : Theme.PasswordMask;

        var buttons = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.RightToLeft,
            WrapContents = false,
            BackColor = Theme.Surface,
            Margin = new Padding(0)
        };
        btnOk = Theme.PrimaryButton("Xác nhận", 130);
        btnOk.Click += (s, e) => OnOk();
        var btnCancel = Theme.SecondaryButton("Hủy", 100);
        btnCancel.Margin = new Padding(8, 0, 0, 0);
        btnCancel.DialogResult = DialogResult.Cancel;
        buttons.Controls.Add(btnOk);
        buttons.Controls.Add(btnCancel);
        AcceptButton = btnOk;
        CancelButton = btnCancel;

        grid.Controls.Add(lblMessage, 0, 0);
        grid.Controls.Add(tbPassword, 0, 1);
        grid.Controls.Add(lblError, 0, 2);
        grid.Controls.Add(chkShow, 0, 3);
        grid.Controls.Add(buttons, 0, 5);
        body.Controls.Add(grid);

        Controls.Add(body);
        Controls.Add(new DialogHeader(title, "Xác thực để tiếp tục"));

        Shown += (s, e) => tbPassword.Box.Focus();
    }

    private void OnOk()
    {
        string pwd = tbPassword.Value;
        if (string.IsNullOrEmpty(pwd))
        {
            lblError.Text = "Vui lòng nhập mật khẩu.";
            tbPassword.Box.Focus();
            return;
        }
        if (_verify(pwd))
        {
            _onSuccess();
            DialogResult = DialogResult.OK;
            Close();
        }
        else
        {
            lblError.Text = "Mật khẩu không đúng. Vui lòng thử lại.";
            tbPassword.Clear();
            tbPassword.Box.Focus();
        }
    }

    public static bool Prompt(Form owner, string title, string message, Func<string, bool> verify, Action onSuccess)
    {
        var form = new PasswordForm(owner, title, message, verify, onSuccess);
        bool ok = form.ShowDialog(owner) == DialogResult.OK;
        return ok;
    }
}
