using System;
using System.Windows.Forms;

namespace LockWin;

// Giữ tham chiếu đến Guard và cửa sổ quản lý đang mở.
public class Service
{
    public Config Config;
    public Guard Guard;
    public MainForm MainFormInstance;

    public Service(Config cfg)
    {
        Config = cfg ?? ConfigStore.Load();
        // Áp dụng/khôi phục khóa ACL thư mục ngay khi khởi động.
        try
        {
            if (FolderSecurity.Prepare(Config))
                ConfigStore.Save(Config);
        }
        catch { }

        // Guard đọc cấu hình trong bộ nhớ (mọi thay đổi được lưu qua ConfigStore.Save).
        Guard = new Guard(() => Config, OnGuardEvent);
        Guard.Start();
    }

    // Chạy trên luồng nền của Guard -> chuyển sang luồng UI.
    private void OnGuardEvent(GuardEvent e)
    {
        if (e == null) return;
        Ui.Post(() => HandleEvent(e));
    }

    // Luôn chạy trên luồng UI.
    private void HandleEvent(GuardEvent e)
    {
        MainForm form = MainFormInstance;
        if (form != null && !form.IsDisposed && form.Visible)
        {
            form.HandleGuardEvent(e);
        }

        if (e.Kind == "blocked")
        {
            Config cfg = Config;
            if (cfg == null || !cfg.Protection) return;
            if (cfg.PromptOnBlock)
            {
                UnlockPrompt.Show(e.Path, e.Name, Guard, cfg);
            }
        }
    }

    public void OpenManager()
    {
        if (MainFormInstance != null && !MainFormInstance.IsDisposed)
        {
            if (!MainFormInstance.Visible) MainFormInstance.Show();
            MainFormInstance.Activate();
            return;
        }

        bool ok = PasswordForm.Prompt(null, "Mật khẩu để mở quản lý", "Nhập mật khẩu để mở quản lý:",
            pwd => ConfigStore.VerifyPassword(pwd, Config.Password),
            null);
        if (ok) ShowManager();
    }

    // Mở cửa sổ quản lý mà không hỏi mật khẩu (dùng ngay sau khi tạo mật khẩu lần đầu).
    public void ShowManager()
    {
        if (MainFormInstance != null && !MainFormInstance.IsDisposed)
        {
            if (!MainFormInstance.Visible) MainFormInstance.Show();
            MainFormInstance.Activate();
            return;
        }

        var form = new MainForm(Config, Guard);
        form.FormClosed += (s, e) =>
        {
            if (ReferenceEquals(MainFormInstance, s)) MainFormInstance = null;
        };
        MainFormInstance = form;
        form.Show();
        form.Activate();
    }

    public void OpenSettings()
    {
        var f = new SettingsForm(Config);
        f.ShowDialog();
    }

    public void ChangePassword()
    {
        bool ok = PasswordForm.Prompt(null, "Nhập mật khẩu hiện tại", "Nhập mật khẩu hiện tại để đổi mật khẩu:",
            pwd => ConfigStore.VerifyPassword(pwd, Config.Password),
            null);
        if (ok)
        {
            var d = new ChangePasswordForm(null, Config);
            d.ShowDialog();
        }
    }

    public void RestoreLockedFolders()
    {
        bool ok = PasswordForm.Prompt(null, "Khôi phục quyền thư mục", "Nhập mật khẩu để khôi phục quyền cho các thư mục đang bị khóa ACL:",
            pwd => ConfigStore.VerifyPassword(pwd, Config.Password),
            null);
        if (!ok) return;
        try
        {
            int count = FolderSecurity.UnlockAll(Config);
            ConfigStore.Save(Config);
            MessageBox.Show("Đã khôi phục quyền cho " + count + " mục thư mục trong cấu hình.", "Khóa Riêng",
                MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show("Không thể khôi phục: " + ex.Message, "Khóa Riêng",
                MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    // Được gọi từ menu chuột phải Explorer: "Mở khóa bằng Khóa Riêng..."
    public void UnlockFolderFromShell(string path)
    {
        try
        {
            string key = ConfigStore.NormalizePath(path);
            if (string.IsNullOrEmpty(key)) return;

            LockedApp entry = ConfigStore.FindLocked(Config, key);
            if (entry == null || ConfigStore.KindOf(entry) != LockKind.Folder)
            {
                // Không phải thư mục đang khóa -> mở bình thường nếu tồn tại.
                if (Directory.Exists(key)) WinProcess.Launch(key);
                else
                {
                    MessageBox.Show("Thư mục này không nằm trong danh sách khóa của Khóa Riêng:\n" + key,
                        "Khóa Riêng", MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
                return;
            }

            if (!Directory.Exists(key))
            {
                MessageBox.Show("Không tìm thấy thư mục:\n" + key,
                    "Khóa Riêng", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }

            if (Config.Password == null)
            {
                MessageBox.Show("Chưa đặt mật khẩu Khóa Riêng.", "Khóa Riêng",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            int sec = Config != null ? Config.FolderUnlockSeconds : 10;
            string relockText = sec > 0
                ? "\n\nThư mục sẽ tự khóa lại sau " + sec + " giây."
                : "\n\nThư mục sẽ không tự khóa theo thời gian (hãy khóa lại thủ công khi xong).";
            bool ok = PasswordForm.Prompt(null, "Mở khóa thư mục",
                "Nhập mật khẩu để mở thư mục:\n" + key + relockText,
                pwd => ConfigStore.VerifyPassword(pwd, Config.Password),
                null);
            if (!ok) return;

            if (Guard != null) Guard.Allow(key);
            if (!WinProcess.Launch(key))
            {
                if (Guard != null) Guard.Revoke(key);
                MessageBox.Show("Không thể mở thư mục:\n" + key,
                    "Khóa Riêng", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }
        catch { }
    }
}
