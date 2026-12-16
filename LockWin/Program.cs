using System;
using System.Diagnostics;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

namespace LockWin;

static class Program
{
    const string MutexName = "KhoaRieng";
    const string ShowEventName = "KhoaRieng.Show";
    const string UnlockEventName = "KhoaRieng.Unlock";
    const string PendingUnlockFile = "pending_unlock.txt";

    [DllImport("user32.dll")]
    private static extern bool SetProcessDPIAware();

    [STAThread]
    static void Main(string[] args)
    {
        try { SetProcessDPIAware(); } catch { }
        Application.SetCompatibleTextRenderingDefault(true);

        if (args.Length > 0 && (args[0] == "--version" || args[0] == "-v"))
        {
            AssemblyName an = Assembly.GetEntryAssembly().GetName();
            Console.WriteLine("Khóa Riêng " + an.Version);
            return;
        }

        if (args.Length > 0 && (args[0] == "--help" || args[0] == "-h" || args[0] == "/?"))
        {
            Console.WriteLine("Khóa Riêng - khóa ứng dụng, tệp và thư mục bằng mật khẩu");
            Console.WriteLine();
            Console.WriteLine("Tùy chọn:");
            Console.WriteLine("  --hidden                 Chạy nền vào khay hệ thống");
            Console.WriteLine("  --unlock-folder <path>   Mở khóa nhanh một thư mục (cần mật khẩu)");
            Console.WriteLine("  --restore-folders        Khôi phục quyền ACL cho các thư mục đã khóa (khẩn cấp)");
            Console.WriteLine("  --version                Hiển thị phiên bản");
            return;
        }

        if (args.Length > 0 && string.Equals(args[0], "--restore-folders", StringComparison.OrdinalIgnoreCase))
        {
            var cfg = ConfigStore.Load();
            int count = FolderSecurity.UnlockAll(cfg);
            ConfigStore.Save(cfg);
            Console.WriteLine("Đã khôi phục quyền cho " + count + " thư mục.");
            return;
        }

        bool hidden = args.Contains("--hidden");
        string unlockFolder = GetArgValue(args, "--unlock-folder");

        // Sự kiện dùng để lần chạy thứ hai yêu cầu cửa sổ đang chạy nền hiện lên.
        using (var showEvent = new EventWaitHandle(false, EventResetMode.AutoReset, ShowEventName))
        using (var unlockEvent = new EventWaitHandle(false, EventResetMode.AutoReset, UnlockEventName))
        {
            bool createdNew;
            using (var mutex = new Mutex(true, MutexName, out createdNew))
            {
                if (!createdNew)
                {
                    // Khóa Riêng đã chạy nền: gửi yêu cầu phù hợp.
                    if (!string.IsNullOrEmpty(unlockFolder))
                    {
                        try
                        {
                            Directory.CreateDirectory(ConfigStore.DataDir);
                            File.WriteAllText(Path.Combine(ConfigStore.DataDir, PendingUnlockFile), unlockFolder);
                            unlockEvent.Set();
                        }
                        catch { }
                    }
                    else if (!hidden)
                    {
                        try { showEvent.Set(); } catch { }
                    }
                    return;
                }

                var config = ConfigStore.Load();
                bool firstRun = config.Password == null;
                if (firstRun)
                {
                    var f = new FirstRunForm(config, null);
                    Application.Run(f);
                    config = ConfigStore.Load();
                }

                StartServices(config, hidden, firstRun, showEvent, unlockEvent, unlockFolder);
            }
        }
    }

    static string GetArgValue(string[] args, string name)
    {
        if (args == null) return "";
        for (int i = 0; i < args.Length; i++)
        {
            if (string.Equals(args[i], name, StringComparison.OrdinalIgnoreCase))
            {
                if (i + 1 < args.Length) return args[i + 1] ?? "";
                return "";
            }
            if (args[i].StartsWith(name + "=", StringComparison.OrdinalIgnoreCase))
                return args[i].Substring(name.Length + 1);
        }
        return "";
    }

    static void StartServices(Config config, bool hidden, bool firstRun, EventWaitHandle showEvent, EventWaitHandle unlockEvent, string initialUnlockFolder)
    {
        // Bản đóng gói MSIX (Microsoft Store): registry HKCU bị ảo hóa nên không tự
        // ghi autostart/context menu; dùng cơ chế của gói (manifest) thay thế.
        if (!AppEnv.IsPackaged)
        {
            // Đồng bộ mục "khởi động cùng Windows" theo cài đặt hiện tại.
            Autostart.Sync(config.StartWithWindows);
            // Đăng ký menu chuột phải cho thư mục (mở khóa nhanh).
            ShellMenu.Sync(true);
        }

        // Control ẩn trên luồng UI để chuyển công việc từ luồng nền sang UI.
        var uiAnchor = new Control();
        uiAnchor.CreateControl();
        if (!uiAnchor.IsHandleCreated) { var _ = uiAnchor.Handle; }
        Ui.Init(uiAnchor);

        var service = new Service(config);

        // Lắng nghe yêu cầu "hiện cửa sổ" từ lần chạy thứ hai (nhấp đúp exe).
        var showThread = new Thread(() =>
        {
            try
            {
                while (true)
                {
                    if (!showEvent.WaitOne()) break;
                    Ui.Post(() => service.OpenManager());
                }
            }
            catch { }
        })
        { IsBackground = true, Name = "KhoaRiengShow" };
        showThread.Start();

        // Lắng nghe yêu cầu mở khóa thư mục từ menu chuột phải.
        var unlockThread = new Thread(() =>
        {
            try
            {
                while (true)
                {
                    if (!unlockEvent.WaitOne()) break;
                    string path = ReadPendingUnlock();
                    if (!string.IsNullOrEmpty(path))
                        Ui.Post(() => service.UnlockFolderFromShell(path));
                }
            }
            catch { }
        })
        { IsBackground = true, Name = "KhoaRiengUnlock" };
        unlockThread.Start();

        var tray = new NotifyIcon();
        var menu = new ContextMenuStrip();
        var miOpen = new ToolStripMenuItem("Mở quản lý");
        miOpen.Click += (s, e) => service.OpenManager();
        var miSettings = new ToolStripMenuItem("Cài đặt khóa tự động");
        miSettings.Click += (s, e) => service.OpenSettings();
        var miPwd = new ToolStripMenuItem("Thay đổi mật khẩu");
        miPwd.Click += (s, e) => service.ChangePassword();
        var miQuit = new ToolStripMenuItem("Thoát");
        miQuit.Click += (s, e) =>
        {
            tray.Visible = false;
            Application.Exit();
        };
        var miRestore = new ToolStripMenuItem("Khôi phục quyền thư mục...");
        miRestore.Click += (s, e) => service.RestoreLockedFolders();
        menu.Items.AddRange(new ToolStripItem[] { miOpen, miSettings, miPwd, new ToolStripSeparator(), miRestore, miQuit });

        tray.Icon = AppIcon.Tray;
        tray.Text = "Khóa Riêng - đang chạy nền";
        tray.ContextMenuStrip = menu;
        tray.DoubleClick += (s, e) => service.OpenManager();
        tray.Visible = true;

        if (hidden)
        {
            try
            {
                tray.ShowBalloonTip(4000, "Khóa Riêng",
                    "Khóa Riêng đang chạy nền và bảo vệ ứng dụng, tệp, thư mục của bạn.", ToolTipIcon.Info);
            }
            catch { }
        }

        // Khi người dùng chủ động mở app (không phải tự khởi động) thì hiện cửa sổ quản lý.
        // Nếu vừa tạo mật khẩu lần đầu thì mở luôn, không hỏi lại mật khẩu.
        if (!hidden)
        {
            var openTimer = new System.Windows.Forms.Timer { Interval = 150 };
            openTimer.Tick += (s, e) =>
            {
                openTimer.Stop();
                openTimer.Dispose();
                if (!string.IsNullOrEmpty(initialUnlockFolder))
                {
                    service.UnlockFolderFromShell(initialUnlockFolder);
                }
                else if (firstRun) service.ShowManager();
                else service.OpenManager();
            };
            openTimer.Start();
        }
        else if (!string.IsNullOrEmpty(initialUnlockFolder))
        {
            var openTimer = new System.Windows.Forms.Timer { Interval = 150 };
            openTimer.Tick += (s, e) =>
            {
                openTimer.Stop();
                openTimer.Dispose();
                service.UnlockFolderFromShell(initialUnlockFolder);
            };
            openTimer.Start();
        }

        Application.Run();
    }

    static string ReadPendingUnlock()
    {
        try
        {
            string p = Path.Combine(ConfigStore.DataDir, PendingUnlockFile);
            if (!File.Exists(p)) return "";
            string value = File.ReadAllText(p).Trim();
            try { File.Delete(p); } catch { }
            return value;
        }
        catch { return ""; }
    }
}
