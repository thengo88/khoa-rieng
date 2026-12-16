using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

namespace LockWin;

// Hộp thoại mật khẩu (topmost, tự đóng sau 60 giây) khi chặn ứng dụng do người dùng mở từ bên ngoài.
public static class UnlockPrompt
{
    private static UnlockPromptForm _form;
    private static readonly Dictionary<string, DateTimeOffset> _shown =
        new Dictionary<string, DateTimeOffset>(StringComparer.OrdinalIgnoreCase);

    // Chỉ hiện prompt một lần cho mỗi tệp trong khoảng thời gian này.
    private const double CooldownSeconds = 15.0;

    public static void Show(string path, string name, Guard guard, Config config)
    {
        string key = ConfigStore.NormalizePath(path);
        DateTimeOffset now = DateTimeOffset.UtcNow;
        lock (_shown)
        {
            if (_shown.TryGetValue(key, out var last) && (now - last).TotalSeconds < CooldownSeconds) return;
            _shown[key] = now;
        }

        if (_form == null || _form.IsDisposed)
        {
            var form = new UnlockPromptForm();
            form.FormClosed += (s, e) =>
            {
                if (ReferenceEquals(_form, s)) _form = null;
            };
            _form = form;
        }

        _form.Set(path, name, guard, config);
        if (!_form.Visible)
        {
            _form.TopMost = true;
            _form.StartPosition = FormStartPosition.CenterScreen;
            _form.Show();
        }
        _form.Activate();
        _form.BringToFront();
    }
}

public class UnlockPromptForm : Form
{
    private string _path = "";
    private string _name = "";
    private Guard _guard;
    private Config _config;
    private Label lblName;
    private Label lblError;
    private Label lblCountdown;
    private InputBox tbPath;
    private InputBox tbPassword;
    private Button btnOk;
    private System.Windows.Forms.Timer _timer;
    private int _remaining = 60;

    public UnlockPromptForm()
    {
        Text = "Mở khóa ứng dụng";
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        ClientSize = new Size(560, 370);
        ShowInTaskbar = true;
        Theme.StyleForm(this);
        BackColor = Theme.Surface;

        var body = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = Theme.Surface,
            Padding = new Padding(26, 18, 26, 16)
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

        lblName = new Label
        {
            Text = "Ứng dụng đang bị khóa",
            Font = new Font("Segoe UI", 11f, FontStyle.Bold),
            ForeColor = Theme.Text,
            BackColor = Theme.Surface,
            AutoSize = true,
            MaximumSize = new Size(500, 0),
            Margin = new Padding(0)
        };

        tbPath = Theme.Input();
        tbPath.Dock = DockStyle.Top;
        tbPath.Margin = new Padding(0, 6, 0, 0);
        tbPath.Box.ReadOnly = true;
        tbPath.Box.TabStop = false;
        var readonlyBack = Color.FromArgb(248, 250, 252);
        tbPath.Box.BackColor = readonlyBack;
        tbPath.BackColor = readonlyBack;
        tbPath.Box.ForeColor = Theme.Muted;

        tbPassword = Theme.Input(true);
        tbPassword.Dock = DockStyle.Top;
        tbPassword.Margin = new Padding(0, 14, 0, 0);
        tbPassword.Box.KeyDown += (s, e) =>
        {
            if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; OnOk(); }
        };

        lblError = new Label
        {
            Text = "",
            Font = Theme.FontSmall,
            ForeColor = Theme.Danger,
            BackColor = Theme.Surface,
            AutoSize = true,
            Margin = new Padding(0, 6, 0, 0)
        };

        lblCountdown = new Label
        {
            Text = "Tự đóng sau 60 giây",
            Font = Theme.FontSmall,
            ForeColor = Theme.Faint,
            BackColor = Theme.Surface,
            AutoSize = false,
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleLeft
        };

        var footer = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Surface };
        var buttons = new FlowLayoutPanel
        {
            Dock = DockStyle.Right,
            Width = 286,
            Height = 38,
            FlowDirection = FlowDirection.RightToLeft,
            WrapContents = false,
            BackColor = Theme.Surface,
            Margin = new Padding(0),
            Padding = new Padding(0)
        };
        btnOk = Theme.PrimaryButton("Mở khóa && chạy", 170);
        btnOk.Click += (s, e) => OnOk();
        var btnClose = Theme.SecondaryButton("Đóng", 100);
        btnClose.Margin = new Padding(8, 0, 0, 0);
        btnClose.Click += (s, e) => Close();
        buttons.Controls.Add(btnOk);
        buttons.Controls.Add(btnClose);
        footer.Controls.Add(lblCountdown);
        footer.Controls.Add(buttons);
        AcceptButton = btnOk;

        grid.Controls.Add(lblName, 0, 0);
        grid.Controls.Add(tbPath, 0, 1);
        grid.Controls.Add(tbPassword, 0, 2);
        grid.Controls.Add(lblError, 0, 3);
        grid.Controls.Add(footer, 0, 5);
        body.Controls.Add(grid);

        Controls.Add(body);
        Controls.Add(new DialogHeader("Ứng dụng bị khóa", "Nhập mật khẩu chủ để mở khóa và chạy ứng dụng"));

        _timer = new System.Windows.Forms.Timer { Interval = 1000 };
        _timer.Tick += (s, e) =>
        {
            _remaining--;
            if (_remaining <= 0)
            {
                _timer.Stop();
                Close();
                return;
            }
            lblCountdown.Text = "Tự đóng sau " + _remaining + " giây";
        };
        FormClosed += (s, e) => { _timer.Stop(); _timer.Dispose(); };
    }

    public void Set(string path, string name, Guard guard, Config config)
    {
        _path = path ?? "";
        _name = name ?? Path.GetFileName(_path);
        _guard = guard;
        _config = config;

        lblName.Text = "Ứng dụng: " + _name;
        tbPath.Value = _path;
        tbPassword.Clear();
        lblError.Text = "";
        _remaining = 60;
        lblCountdown.Text = "Tự đóng sau 60 giây";
        _timer.Stop();
        _timer.Start();
        if (Visible) tbPassword.Box.Focus();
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

        if (_config?.Password == null || !ConfigStore.VerifyPassword(pwd, _config.Password))
        {
            lblError.Text = "Mật khẩu không đúng. Vui lòng thử lại.";
            tbPassword.Clear();
            tbPassword.Box.Focus();
            return;
        }

        _timer.Stop();
        lblError.Text = "";

        if (string.IsNullOrEmpty(_path) || !File.Exists(_path))
        {
            MessageBox.Show(this, "Không tìm thấy tệp:\n" + _path,
                "Không tìm thấy", MessageBoxButtons.OK, MessageBoxIcon.Error);
            Close();
            return;
        }

        // Cho phép tạm thời rồi chạy lại ứng dụng (trước đó guard đã kết thúc tiến trình bị chặn).
        if (_guard != null) _guard.Allow(_path);
        if (!WinProcess.Launch(_path))
        {
            if (_guard != null) _guard.Revoke(_path);
            MessageBox.Show(this, "Không thể chạy:\n" + _path,
                "Không mở được ứng dụng", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        Close();
    }
}
