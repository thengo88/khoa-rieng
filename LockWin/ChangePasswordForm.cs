using System;
using System.Drawing;
using System.Windows.Forms;

namespace LockWin;

// Đổi mật khẩu: nhập mật khẩu cũ (đã được xác thực) rồi nhập mật khẩu mới + xác nhận.
public class ChangePasswordForm : Form
{
    private Config _cfg;
    private InputBox tbOld;
    private InputBox tbNew1;
    private InputBox tbNew2;
    private Button btnOk;

    public ChangePasswordForm(Form owner, Config cfg)
    {
        _cfg = cfg;

        Text = "Thay đổi mật khẩu";
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        StartPosition = FormStartPosition.CenterParent;
        if (owner != null) Owner = owner;
        ClientSize = new Size(500, 520);
        Theme.StyleForm(this);
        BackColor = Theme.Surface;

        var body = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = Theme.Surface,
            Padding = new Padding(26, 20, 26, 20)
        };
        var grid = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 6,
            BackColor = Theme.Surface
        };
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        for (int i = 0; i < 4; i++) grid.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        grid.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        grid.RowStyles.Add(new RowStyle(SizeType.Absolute, 44));

        tbOld = Theme.Input(true);
        tbNew1 = Theme.Input(true);
        tbNew2 = Theme.Input(true);

        var fieldOld = Theme.Field("MẬT KHẨU HIỆN TẠI", tbOld, Theme.Surface);
        var fieldNew1 = Theme.Field("MẬT KHẨU MỚI (ÍT NHẤT 4 KÝ TỰ)", tbNew1, Theme.Surface);
        var fieldNew2 = Theme.Field("XÁC NHẬN MẬT KHẨU MỚI", tbNew2, Theme.Surface);

        var chkShow = new CheckBox
        {
            Text = "Hiện mật khẩu",
            Font = Theme.FontSmall,
            ForeColor = Theme.Muted,
            BackColor = Theme.Surface,
            AutoSize = true,
            FlatStyle = FlatStyle.Flat,
            Margin = new Padding(0, 0, 0, 12)
        };
        chkShow.CheckedChanged += (s, e) =>
        {
            char c = chkShow.Checked ? '\0' : Theme.PasswordMask;
            tbOld.Box.PasswordChar = c;
            tbNew1.Box.PasswordChar = c;
            tbNew2.Box.PasswordChar = c;
        };

        var buttons = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.RightToLeft,
            WrapContents = false,
            BackColor = Theme.Surface
        };
        btnOk = Theme.PrimaryButton("Lưu mật khẩu", 150);
        btnOk.Click += (s, e) => OnOk();
        var btnCancel = Theme.SecondaryButton("Hủy", 100);
        btnCancel.Margin = new Padding(8, 0, 0, 0);
        btnCancel.DialogResult = DialogResult.Cancel;
        buttons.Controls.Add(btnOk);
        buttons.Controls.Add(btnCancel);
        AcceptButton = btnOk;
        CancelButton = btnCancel;

        grid.Controls.Add(fieldOld, 0, 0);
        grid.Controls.Add(fieldNew1, 0, 1);
        grid.Controls.Add(fieldNew2, 0, 2);
        grid.Controls.Add(chkShow, 0, 3);
        grid.Controls.Add(buttons, 0, 5);
        body.Controls.Add(grid);

        Controls.Add(body);
        Controls.Add(new DialogHeader("Thay đổi mật khẩu", "Cập nhật mật khẩu chủ của Khóa Riêng"));

        Shown += (s, e) => tbOld.Box.Focus();
    }

    private void OnOk()
    {
        string oldPwd = tbOld.Value;
        string newPwd = tbNew1.Value;
        string confirm = tbNew2.Value;
        if (string.IsNullOrEmpty(oldPwd) || string.IsNullOrEmpty(newPwd) || string.IsNullOrEmpty(confirm))
        {
            MessageBox.Show("Vui lòng nhập đầy đủ."); return;
        }
        if (!ConfigStore.VerifyPassword(oldPwd, _cfg.Password))
        {
            MessageBox.Show("Mật khẩu cũ không đúng."); return;
        }
        if (newPwd.Length < 4) { MessageBox.Show("Mật khẩu mới phải có ít nhất 4 ký tự."); return; }
        if (newPwd != confirm) { MessageBox.Show("Hai mật khẩu mới không khớp."); return; }
        _cfg.Password = ConfigStore.CreatePassword(newPwd);
        ConfigStore.Save(_cfg);
        MessageBox.Show("Đã thay đổi mật khẩu.", "Thành công", MessageBoxButtons.OK, MessageBoxIcon.Information);
        Close();
    }
}
