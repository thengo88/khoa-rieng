using System;
using System.Drawing;
using System.Windows.Forms;

namespace LockWin;

// Hộp thoại tạo mật khẩu lần đầu (yêu cầu xác nhận).
public class FirstRunForm : Form
{
    private Config _cfg;
    private Action _onCreated;
    private InputBox tbPwd1;
    private InputBox tbPwd2;
    private Button btnOk;

    public FirstRunForm(Config cfg, Action onCreated)
    {
        _cfg = cfg;
        _onCreated = onCreated;

        Text = "Khóa Riêng - Tạo mật khẩu";
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        ClientSize = new Size(500, 500);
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
            RowCount = 7,
            BackColor = Theme.Surface
        };
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        for (int i = 0; i < 5; i++) grid.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        grid.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        grid.RowStyles.Add(new RowStyle(SizeType.Absolute, 44));

        var intro = new Label
        {
            Text = "Mật khẩu chủ dùng để mở quản lý, mở khóa và gỡ khóa ứng dụng, tệp hoặc thư mục. Hãy chọn mật khẩu dễ nhớ nhưng khó đoán.",
            Font = Theme.FontBody,
            ForeColor = Theme.Muted,
            BackColor = Theme.Surface,
            AutoSize = true,
            MaximumSize = new Size(440, 0),
            Margin = new Padding(0, 0, 0, 16)
        };

        tbPwd1 = Theme.Input(true);
        tbPwd2 = Theme.Input(true);
        var field1 = Theme.Field("MẬT KHẨU", tbPwd1, Theme.Surface);
        var field2 = Theme.Field("XÁC NHẬN MẬT KHẨU", tbPwd2, Theme.Surface);

        var chkShow = new CheckBox
        {
            Text = "Hiện mật khẩu",
            Font = Theme.FontSmall,
            ForeColor = Theme.Muted,
            BackColor = Theme.Surface,
            AutoSize = true,
            FlatStyle = FlatStyle.Flat,
            Margin = new Padding(0, 0, 0, 10)
        };
        chkShow.CheckedChanged += (s, e) =>
        {
            char c = chkShow.Checked ? '\0' : Theme.PasswordMask;
            tbPwd1.Box.PasswordChar = c;
            tbPwd2.Box.PasswordChar = c;
        };

        var note = new Label
        {
            Text = "Lưu ý: Khóa Riêng không thể khôi phục mật khẩu. Nếu quên, bạn sẽ phải xóa tệp cấu hình để đặt lại.",
            Font = Theme.FontSmall,
            ForeColor = Theme.Faint,
            BackColor = Theme.Surface,
            AutoSize = true,
            MaximumSize = new Size(440, 0),
            Margin = new Padding(0, 4, 0, 0)
        };

        var buttons = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.RightToLeft,
            WrapContents = false,
            BackColor = Theme.Surface
        };
        btnOk = Theme.PrimaryButton("Tạo mật khẩu", 170);
        btnOk.Click += (s, e) => OnCreate();
        buttons.Controls.Add(btnOk);
        AcceptButton = btnOk;

        grid.Controls.Add(intro, 0, 0);
        grid.Controls.Add(field1, 0, 1);
        grid.Controls.Add(field2, 0, 2);
        grid.Controls.Add(chkShow, 0, 3);
        grid.Controls.Add(note, 0, 4);
        grid.Controls.Add(buttons, 0, 6);
        body.Controls.Add(grid);

        Controls.Add(body);
        Controls.Add(new DialogHeader("Chào mừng đến với Khóa Riêng", "Thiết lập mật khẩu chủ để bắt đầu"));

        Shown += (s, e) => tbPwd1.Box.Focus();
    }

    private void OnCreate()
    {
        string p1 = tbPwd1.Value;
        string p2 = tbPwd2.Value;
        if (string.IsNullOrEmpty(p1)) { MessageBox.Show("Vui lòng nhập mật khẩu."); return; }
        if (p1.Length < 4) { MessageBox.Show("Mật khẩu phải có ít nhất 4 ký tự."); return; }
        if (p1 != p2) { MessageBox.Show("Hai mật khẩu không khớp."); return; }
        var rec = ConfigStore.CreatePassword(p1);
        _cfg.Password = rec;
        ConfigStore.Save(_cfg);
        if (_onCreated != null) _onCreated();
        Close();
    }
}
