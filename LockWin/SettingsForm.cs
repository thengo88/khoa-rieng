using System;
using System.Drawing;
using System.Windows.Forms;

namespace LockWin;

// Cài đặt: tự động khởi động, bảo vệ, hỏi mã khi chặn ứng dụng.
public class SettingsForm : Form
{
    private Config _cfg;
    private ToggleSwitch chkAutoStart;
    private ToggleSwitch chkProtection;
    private ToggleSwitch chkPromptOnBlock;
    private ToggleSwitch chkRequireCode;
    private NumericUpDown numFolderSeconds;

    public SettingsForm(Config cfg)
    {
        _cfg = cfg;

        Text = "Cài đặt";
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        StartPosition = FormStartPosition.CenterParent;
        ClientSize = new Size(620, 600);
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
            RowCount = 8,
            BackColor = Theme.Surface
        };
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        for (int i = 0; i < 6; i++) grid.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        grid.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        grid.RowStyles.Add(new RowStyle(SizeType.Absolute, 44));

        chkAutoStart = new ToggleSwitch { Checked = _cfg.StartWithWindows };
        chkProtection = new ToggleSwitch { Checked = _cfg.Protection };
        chkPromptOnBlock = new ToggleSwitch { Checked = _cfg.PromptOnBlock };
        chkRequireCode = new ToggleSwitch { Checked = _cfg.RequireCodeEachUnlock };

        var row1 = SettingRow("Tự động khởi động cùng Windows",
            AppEnv.IsPackaged
                ? "Bản Microsoft Store dùng cơ chế khởi động của gói MSIX (cài đặt này có hiệu lực ở bản chạy trực tiếp)."
                : "Khởi động Khóa Riêng cùng Windows và chạy ẩn trong khay hệ thống.", chkAutoStart);
        var row2 = SettingRow("Bảo vệ máy tính",
            "Tự động chặn ứng dụng, khóa tệp và thư mục nằm trong danh sách khóa.", chkProtection);
        var row3 = SettingRow("Hỏi mật khẩu khi chặn",
            "Hiện hộp thoại mở khóa khi phát hiện ứng dụng bị khóa đang chạy.", chkPromptOnBlock);
        var row4 = SettingRow("Yêu cầu mật khẩu khi mở khóa",
            "Xác thực mật khẩu khi bấm “Mở khóa & mở”.", chkRequireCode);

        numFolderSeconds = new NumericUpDown
        {
            Minimum = 0,
            Maximum = 86400,
            Value = Math.Max(0, Math.Min(86400, _cfg.FolderUnlockSeconds)),
            Width = 90,
            Font = Theme.FontBody,
            BackColor = Color.White,
            ForeColor = Theme.Text
        };
        var row5 = NumberRow("Tự khóa lại thư mục sau (giây)",
            "Sau khi mở thư mục bằng mật khẩu, tự khóa lại sau số giây này. Đặt 0 để không tự khóa theo thời gian.",
            numFolderSeconds);

        var note = new Label
        {
            Text = "Cài đặt sẽ được áp dụng ngay sau khi bấm “Lưu cài đặt”.",
            Font = Theme.FontSmall,
            ForeColor = Theme.Faint,
            BackColor = Theme.Surface,
            AutoSize = true,
            Margin = new Padding(2, 2, 0, 0)
        };

        var buttons = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.RightToLeft,
            WrapContents = false,
            BackColor = Theme.Surface
        };
        Button btnOk = Theme.PrimaryButton("Lưu cài đặt", 150);
        btnOk.Click += (s, e) => OnOk();
        Button btnCancel = Theme.SecondaryButton("Hủy", 100);
        btnCancel.Margin = new Padding(8, 0, 0, 0);
        btnCancel.DialogResult = DialogResult.Cancel;
        buttons.Controls.Add(btnOk);
        buttons.Controls.Add(btnCancel);
        AcceptButton = btnOk;
        CancelButton = btnCancel;

        grid.Controls.Add(row1, 0, 0);
        grid.Controls.Add(row2, 0, 1);
        grid.Controls.Add(row3, 0, 2);
        grid.Controls.Add(row4, 0, 3);
        grid.Controls.Add(row5, 0, 4);
        grid.Controls.Add(note, 0, 5);
        grid.Controls.Add(buttons, 0, 7);
        body.Controls.Add(grid);

        Controls.Add(body);
        Controls.Add(new DialogHeader("Cài đặt", "Tùy chỉnh cách Khóa Riêng bảo vệ máy tính của bạn"));
    }

    private RoundedPanel SettingRow(string title, string desc, ToggleSwitch toggle)
    {
        var row = new RoundedPanel
        {
            Dock = DockStyle.Fill,
            Height = 66,
            Radius = 12,
            BorderColor = Theme.Border,
            BackColor = Theme.Surface,
            Margin = new Padding(0, 0, 0, 8)
        };

        var lblTitle = new Label
        {
            Text = title,
            Font = Theme.FontBodyBold,
            ForeColor = Theme.Text,
            BackColor = Theme.Surface,
            AutoSize = true,
            Location = new Point(18, 11)
        };
        var lblDesc = new Label
        {
            Text = desc,
            Font = Theme.FontSmall,
            ForeColor = Theme.Muted,
            BackColor = Theme.Surface,
            AutoSize = true,
            Location = new Point(18, 34)
        };

        toggle.Anchor = AnchorStyles.Top | AnchorStyles.Right;
        toggle.Location = new Point(Math.Max(0, row.Width - 18 - toggle.Width), 20);
        row.Resize += (s, e) =>
            toggle.Location = new Point(Math.Max(0, row.Width - 18 - toggle.Width), 20);

        row.Controls.Add(lblTitle);
        row.Controls.Add(lblDesc);
        row.Controls.Add(toggle);

        EventHandler toggleIt = (s, e) => toggle.Checked = !toggle.Checked;
        row.Click += toggleIt;
        lblTitle.Click += toggleIt;
        lblDesc.Click += toggleIt;

        return row;
    }

    private RoundedPanel NumberRow(string title, string desc, NumericUpDown input)
    {
        var row = new RoundedPanel
        {
            Dock = DockStyle.Fill,
            Height = 76,
            Radius = 12,
            BorderColor = Theme.Border,
            BackColor = Theme.Surface,
            Margin = new Padding(0, 0, 0, 8)
        };

        var lblTitle = new Label
        {
            Text = title,
            Font = Theme.FontBodyBold,
            ForeColor = Theme.Text,
            BackColor = Theme.Surface,
            AutoSize = true,
            Location = new Point(18, 11)
        };
        var lblDesc = new Label
        {
            Text = desc,
            Font = Theme.FontSmall,
            ForeColor = Theme.Muted,
            BackColor = Theme.Surface,
            AutoSize = true,
            MaximumSize = new Size(430, 0),
            Location = new Point(18, 34)
        };

        input.Anchor = AnchorStyles.Top | AnchorStyles.Right;
        input.Location = new Point(Math.Max(0, row.Width - 18 - input.Width), 24);
        row.Resize += (s, e) =>
            input.Location = new Point(Math.Max(0, row.Width - 18 - input.Width), 24);

        row.Controls.Add(lblTitle);
        row.Controls.Add(lblDesc);
        row.Controls.Add(input);
        return row;
    }

    private void OnOk()
    {
        _cfg.StartWithWindows = chkAutoStart.Checked;
        _cfg.Protection = chkProtection.Checked;
        _cfg.PromptOnBlock = chkPromptOnBlock.Checked;
        _cfg.RequireCodeEachUnlock = chkRequireCode.Checked;
        _cfg.FolderUnlockSeconds = (int)numFolderSeconds.Value;
        ConfigStore.Save(_cfg);
        if (!AppEnv.IsPackaged) Autostart.Sync(_cfg.StartWithWindows);
        Close();
    }
}
