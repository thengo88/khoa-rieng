using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Windows.Forms;

namespace LockWin;

// Cửa sổ quản lý (mở sau khi nhập đúng mật khẩu).
public class MainForm : Form
{
    private Config _cfg;
    private Guard _guard;
    private ModernListView lvApps;
    private ListBox lbLog;
    private HashSet<string> _ownPaths;
    private List<LockedApp> _rows;

    private Label lblListTitle;
    private Label lblEmpty;
    private Label lblStatLocked;
    private Label lblStatProtect;
    private Label lblStatStartup;

    public MainForm(Config cfg, Guard guard)
    {
        _cfg = cfg;
        _guard = guard;
        _ownPaths = WinProcess.OwnExecutablePaths();

        Text = "Khóa Riêng - Trung tâm bảo vệ";
        ClientSize = new Size(1000, 700);
        MinimumSize = new Size(900, 600);
        StartPosition = FormStartPosition.CenterScreen;
        Theme.StyleForm(this);
        DoubleBuffered = true;

        BuildUi();
        RefreshRows();

        // Thu nhỏ cửa sổ -> ẩn xuống khay, app vẫn chạy nền và tiếp tục bảo vệ.
        Resize += OnResize;
    }

    private void OnResize(object sender, EventArgs e)
    {
        if (WindowState == FormWindowState.Minimized)
        {
            // Ẩn xuống khay, sau đó trả trạng thái về bình thường để lần mở sau hiện đúng.
            Hide();
            WindowState = FormWindowState.Normal;
        }
    }

    protected override void OnVisibleChanged(EventArgs e)
    {
        base.OnVisibleChanged(e);
        if (Visible && WindowState == FormWindowState.Minimized)
            WindowState = FormWindowState.Normal;
    }

    // ---------------- UI ----------------

    private void BuildUi()
    {
        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 1,
            BackColor = Theme.Background
        };
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 224));
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        root.Controls.Add(BuildSidebar(), 0, 0);
        root.Controls.Add(BuildContent(), 1, 0);
        Controls.Add(root);
    }

    private Control BuildSidebar()
    {
        var side = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 3,
            BackColor = Theme.Sidebar
        };
        side.RowStyles.Add(new RowStyle(SizeType.Absolute, 96));
        side.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        side.RowStyles.Add(new RowStyle(SizeType.Absolute, 84));

        // Thương hiệu
        var brand = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Sidebar };
        var logo = new PictureBox
        {
            Image = AppIcon.Get(48).ToBitmap(),
            SizeMode = PictureBoxSizeMode.StretchImage,
            Size = new Size(40, 40),
            Location = new Point(20, 24),
            BackColor = Theme.Sidebar
        };
        var lblName = new Label
        {
            Text = "Khóa Riêng",
            Font = Theme.FontBrand,
            ForeColor = Color.White,
            BackColor = Theme.Sidebar,
            AutoSize = true,
            Location = new Point(72, 24)
        };
        var lblTag = new Label
        {
            Text = "TRUNG TÂM BẢO VỆ",
            Font = Theme.FontSmallBold,
            ForeColor = Theme.SidebarMuted,
            BackColor = Theme.Sidebar,
            AutoSize = true,
            Location = new Point(74, 52)
        };
        brand.Controls.Add(logo);
        brand.Controls.Add(lblName);
        brand.Controls.Add(lblTag);

        // Điều hướng
        var nav = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            AutoScroll = false,
            BackColor = Theme.Sidebar,
            Padding = new Padding(8, 6, 8, 0)
        };
        var lblGroupNew = GroupLabel("KHÓA MỚI");
        Button btnAdd = Theme.NavButton("Thêm ứng dụng", (s, e) => OnAddApp());
        Button btnAll = Theme.NavButton("Tất cả ứng dụng", (s, e) => OnOpenAppList());
        Button btnLockFile = Theme.NavButton("Khóa tệp", (s, e) => OnLockFile());
        Button btnLockFolder = Theme.NavButton("Khóa thư mục", (s, e) => OnLockFolder());
        var lblGroup = GroupLabel("QUẢN LÝ");
        Button btnList = Theme.NavButton("Danh sách khóa", (s, e) => lvApps.Focus());
        Button btnSettings = Theme.NavButton("Cài đặt khóa tự động", (s, e) => OnOpenSettings());
        Button btnPwd = Theme.NavButton("Đổi mật khẩu", (s, e) => OnChangePassword());
        Theme.SetNavActive(btnList, true);
        Theme.SetNavActive(btnAdd, false);
        Theme.SetNavActive(btnAll, false);
        Theme.SetNavActive(btnLockFile, false);
        Theme.SetNavActive(btnLockFolder, false);
        Theme.SetNavActive(btnSettings, false);
        Theme.SetNavActive(btnPwd, false);

        nav.Controls.Add(lblGroupNew);
        nav.Controls.Add(btnAdd);
        nav.Controls.Add(btnAll);
        nav.Controls.Add(btnLockFile);
        nav.Controls.Add(btnLockFolder);
        nav.Controls.Add(lblGroup);
        nav.Controls.Add(btnList);
        nav.Controls.Add(btnSettings);
        nav.Controls.Add(btnPwd);

        // Trạng thái nền
        var bottom = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Sidebar };
        var divider = new Panel
        {
            Dock = DockStyle.Top,
            Height = 1,
            BackColor = Color.FromArgb(48, 44, 92)
        };
        var dot = new Panel { Size = new Size(8, 8), Location = new Point(22, 32), BackColor = Theme.Success };
        Theme.ApplyRegion(dot, 4);
        var lblRunning = new Label
        {
            Text = "Đang chạy nền",
            Font = Theme.FontSmallBold,
            ForeColor = Color.FromArgb(190, 245, 220),
            BackColor = Theme.Sidebar,
            AutoSize = true,
            Location = new Point(38, 26)
        };
        var v = Assembly.GetExecutingAssembly().GetName().Version;
        var lblVer = new Label
        {
            Text = "Phiên bản v" + v.Major + "." + v.Minor,
            Font = Theme.FontSmall,
            ForeColor = Theme.SidebarMuted,
            BackColor = Theme.Sidebar,
            AutoSize = true,
            Location = new Point(38, 47)
        };
        bottom.Controls.Add(divider);
        bottom.Controls.Add(dot);
        bottom.Controls.Add(lblRunning);
        bottom.Controls.Add(lblVer);

        side.Controls.Add(brand, 0, 0);
        side.Controls.Add(nav, 0, 1);
        side.Controls.Add(bottom, 0, 2);
        return side;
    }

    private static Label GroupLabel(string text)
    {
        return new Label
        {
            Text = text,
            Font = Theme.FontSmallBold,
            ForeColor = Theme.SidebarMuted,
            BackColor = Theme.Sidebar,
            AutoSize = false,
            Width = 196,
            Height = 24,
            TextAlign = ContentAlignment.MiddleLeft,
            Padding = new Padding(10, 0, 0, 0),
            Margin = new Padding(0, 2, 0, 2)
        };
    }

    private Control BuildContent()
    {
        var content = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = Theme.Background,
            Padding = new Padding(24, 20, 24, 20)
        };

        var grid = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 4,
            BackColor = Theme.Background,
            Margin = new Padding(0)
        };
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        grid.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        grid.RowStyles.Add(new RowStyle(SizeType.Absolute, 96));
        grid.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        grid.RowStyles.Add(new RowStyle(SizeType.Absolute, 156));
        content.Controls.Add(grid);

        // ----- Tiêu đề + nút thêm -----
        var header = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 2,
            RowCount = 1,
            BackColor = Theme.Background,
            Margin = new Padding(0, 0, 0, 16)
        };
        header.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        header.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

        var titleWrap = new Panel { Dock = DockStyle.Fill, Height = 60, BackColor = Theme.Background };
        var lblTitle = new Label
        {
            Text = "Quản lý khóa",
            Font = Theme.FontTitle,
            ForeColor = Theme.Text,
            BackColor = Theme.Background,
            AutoSize = true,
            Location = new Point(0, 0)
        };
        var lblSub = new Label
        {
            Text = "Khóa ứng dụng, tệp và thư mục trên máy tính của bạn.",
            Font = Theme.FontBody,
            ForeColor = Theme.Muted,
            BackColor = Theme.Background,
            AutoSize = true,
            Location = new Point(2, 35)
        };
        titleWrap.Controls.Add(lblTitle);
        titleWrap.Controls.Add(lblSub);

        Button btnAddTop = Theme.PrimaryButton("+  Thêm ứng dụng", 160);
        btnAddTop.Anchor = AnchorStyles.Top | AnchorStyles.Right;
        btnAddTop.Margin = new Padding(0, 8, 0, 0);
        btnAddTop.Click += (s, e) => OnAddApp();

        header.Controls.Add(titleWrap, 0, 0);
        header.Controls.Add(btnAddTop, 1, 0);

        // ----- Thẻ thống kê -----
        var stats = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 3,
            RowCount = 1,
            BackColor = Theme.Background,
            Margin = new Padding(0, 0, 0, 14)
        };
        stats.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33.34f));
        stats.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33.33f));
        stats.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33.33f));
        stats.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        var card1 = StatCard("MỤC ĐANG KHÓA", Theme.Accent, out lblStatLocked);
        var card2 = StatCard("CHẾ ĐỘ BẢO VỆ", Theme.Success, out lblStatProtect);
        var card3 = StatCard("TỰ KHỞI ĐỘNG", Theme.Warning, out lblStatStartup);
        card1.Margin = new Padding(0, 0, 14, 0);
        card2.Margin = new Padding(0, 0, 14, 0);
        card3.Margin = new Padding(0);
        stats.Controls.Add(card1, 0, 0);
        stats.Controls.Add(card2, 1, 0);
        stats.Controls.Add(card3, 2, 0);

        // ----- Card danh sách -----
        var listCard = new RoundedPanel
        {
            Dock = DockStyle.Fill,
            BorderColor = Theme.Border,
            Radius = 14,
            Padding = new Padding(14),
            Margin = new Padding(0, 0, 0, 14),
            BackColor = Theme.Surface
        };

        lvApps = new ModernListView { Dock = DockStyle.Fill, Margin = new Padding(0) };
        lvApps.Columns.Add("Tên", 230);
        lvApps.Columns.Add("Loại", 100);
        lvApps.Columns.Add("Đường dẫn", 500);
        lvApps.Resize += (s, e) =>
        {
            if (lvApps.Columns.Count < 3) return;
            lvApps.Columns[0].Width = 230;
            lvApps.Columns[1].Width = 100;
            lvApps.Columns[2].Width = Math.Max(200, lvApps.ClientSize.Width - 340);
        };
        lvApps.DoubleClick += (s, e) =>
        {
            if (lvApps.SelectedItems.Count > 0) OnUnlockSelected();
        };

        lblEmpty = new Label
        {
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleCenter,
            Font = Theme.FontH2,
            ForeColor = Theme.Faint,
            BackColor = Theme.Surface,
            Text = "Chưa có mục nào được khóa\r\n\r\nThêm ứng dụng, tệp hoặc thư mục để bắt đầu bảo vệ.",
            Visible = false
        };

        var actions = new Panel
        {
            Dock = DockStyle.Bottom,
            Height = 48,
            BackColor = Theme.Surface,
            Padding = new Padding(0, 8, 0, 0)
        };
        var hint = new Label
        {
            Text = "Mẹo: nhấp đúp một dòng để mở khóa nhanh.",
            Font = Theme.FontSmall,
            ForeColor = Theme.Faint,
            BackColor = Theme.Surface,
            AutoSize = false,
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleLeft
        };
        var actionButtons = new FlowLayoutPanel
        {
            Dock = DockStyle.Right,
            Width = 326,
            Height = 38,
            FlowDirection = FlowDirection.RightToLeft,
            WrapContents = false,
            BackColor = Theme.Surface,
            Margin = new Padding(0),
            Padding = new Padding(0)
        };
        Button btnUnlock = Theme.PrimaryButton("Mở khóa && mở", 150);
        Button btnRemove = Theme.DangerOutlineButton("Gỡ khỏi danh sách", 160);
        btnUnlock.Margin = new Padding(8, 0, 0, 0);
        btnRemove.Margin = new Padding(0);
        btnUnlock.Click += (s, e) => OnUnlockSelected();
        btnRemove.Click += (s, e) => OnRemoveSelected();
        lvApps.SelectedIndexChanged += (s, e) =>
        {
            LockedApp sel = SelectedEntry();
            btnUnlock.Text = sel == null
                ? "Mở khóa"
                : (ConfigStore.KindOf(sel) == LockKind.Folder ? "Mở thư mục" : "Mở khóa && mở");
        };
        actionButtons.Controls.Add(btnUnlock);
        actionButtons.Controls.Add(btnRemove);
        actions.Controls.Add(hint);
        actions.Controls.Add(actionButtons);

        var listHeader = new Panel { Dock = DockStyle.Top, Height = 40, BackColor = Theme.Surface };
        lblListTitle = new Label
        {
            Text = "Danh sách mục bị khóa",
            Font = Theme.FontH2,
            ForeColor = Theme.Text,
            BackColor = Theme.Surface,
            AutoSize = true,
            Location = new Point(2, 8)
        };
        listHeader.Controls.Add(lblListTitle);

        listCard.Controls.Add(lvApps);
        listCard.Controls.Add(lblEmpty);
        listCard.Controls.Add(actions);
        listCard.Controls.Add(listHeader);

        // ----- Card nhật ký -----
        var logCard = new RoundedPanel
        {
            Dock = DockStyle.Fill,
            BorderColor = Theme.Border,
            Radius = 14,
            Padding = new Padding(14, 10, 14, 12),
            Margin = new Padding(0),
            BackColor = Theme.Surface
        };
        var logHeader = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            Height = 30,
            ColumnCount = 2,
            RowCount = 1,
            BackColor = Theme.Surface
        };
        logHeader.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        logHeader.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        var lblLog = new Label
        {
            Text = "Nhật ký hoạt động",
            Font = Theme.FontBodyBold,
            ForeColor = Theme.Text,
            BackColor = Theme.Surface,
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleLeft
        };
        Button btnClearLog = Theme.LinkButton("Xóa nhật ký");
        btnClearLog.Anchor = AnchorStyles.Right;
        btnClearLog.Click += (s, e) => lbLog.Items.Clear();
        logHeader.Controls.Add(lblLog, 0, 0);
        logHeader.Controls.Add(btnClearLog, 1, 0);

        lbLog = new ListBox
        {
            Dock = DockStyle.Fill,
            BorderStyle = BorderStyle.None,
            BackColor = Theme.Surface,
            ForeColor = Theme.Muted,
            Font = Theme.FontSmall,
            IntegralHeight = false
        };
        logCard.Controls.Add(lbLog);
        logCard.Controls.Add(logHeader);

        grid.Controls.Add(header, 0, 0);
        grid.Controls.Add(stats, 0, 1);
        grid.Controls.Add(listCard, 0, 2);
        grid.Controls.Add(logCard, 0, 3);
        return content;
    }

    private RoundedPanel StatCard(string caption, Color accent, out Label value)
    {
        var card = new RoundedPanel
        {
            Dock = DockStyle.Fill,
            AccentBar = accent,
            BorderColor = Theme.Border,
            Radius = 14,
            Padding = new Padding(18, 12, 12, 10),
            BackColor = Theme.Surface
        };
        var val = new Label
        {
            Text = "0",
            Dock = DockStyle.Fill,
            Font = Theme.FontStat,
            ForeColor = Theme.Text,
            BackColor = Theme.Surface,
            TextAlign = ContentAlignment.MiddleLeft,
            AutoSize = false
        };
        var cap = new Label
        {
            Text = caption,
            Dock = DockStyle.Top,
            Height = 18,
            Font = Theme.FontSmallBold,
            ForeColor = Theme.Muted,
            BackColor = Theme.Surface,
            TextAlign = ContentAlignment.MiddleLeft,
            AutoSize = false
        };
        card.Controls.Add(val);
        card.Controls.Add(cap);
        value = val;
        return card;
    }

    // ---------------- Dữ liệu ----------------

    private void RefreshRows()
    {
        lvApps.BeginUpdate();
        try
        {
            lvApps.Items.Clear();
            _rows = _cfg.Locked ?? new List<LockedApp>();
            foreach (LockedApp a in _rows)
            {
                string path = a.Path ?? "";
                string name = string.IsNullOrEmpty(a.Name) ? Path.GetFileName(path) : a.Name;
                var item = new ListViewItem(name);
                item.SubItems.Add(LockKind.Label(ConfigStore.KindOf(a)));
                item.SubItems.Add(path);
                item.Tag = a;
                item.ToolTipText = LockKind.Label(ConfigStore.KindOf(a)) + ": " + path;
                lvApps.Items.Add(item);
            }
        }
        finally { lvApps.EndUpdate(); }

        int count = _rows.Count;
        lblListTitle.Text = count > 0
            ? "Danh sách mục bị khóa   •   " + count
            : "Danh sách mục bị khóa";

        bool empty = count == 0;
        lblEmpty.Visible = empty;
        lvApps.Visible = !empty;
        if (empty) lblEmpty.BringToFront();

        lblStatLocked.Text = count.ToString();
        lblStatProtect.Text = _cfg.Protection ? "Bật" : "Tắt";
        lblStatProtect.ForeColor = _cfg.Protection ? Theme.Success : Theme.Muted;
        lblStatStartup.Text = _cfg.StartWithWindows ? "Bật" : "Tắt";
        lblStatStartup.ForeColor = _cfg.StartWithWindows ? Theme.Success : Theme.Muted;
    }

    private LockedApp SelectedEntry()
    {
        if (lvApps.SelectedItems.Count == 0) return null;
        return lvApps.SelectedItems[0].Tag as LockedApp;
    }

    private void Log(string msg)
    {
        if (lbLog == null) return;
        lbLog.Items.Add(DateTime.Now.ToString("HH:mm:ss") + "    " + msg);
        lbLog.TopIndex = lbLog.Items.Count - 1;
    }

    // ---------------- Sự kiện từ Guard (Service gọi trên luồng UI) ----------------

    public void HandleGuardEvent(GuardEvent e)
    {
        if (e == null) return;
        if (e.Kind == "blocked")
        {
            Log("Đã chặn: " + e.Name + "  (" + e.Path + ")");
        }
        else if (e.Kind == "relocked")
        {
            Log("Đã khóa lại: " + e.Name);
        }
        RefreshRows();
    }

    // ---------------- Hành động ----------------

    private HashSet<string> ExistingExclude()
    {
        var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (LockedApp a in _cfg.Locked ?? new List<LockedApp>())
        {
            if (!string.IsNullOrEmpty(a.Path)) set.Add(ConfigStore.NormalizePath(a.Path));
        }
        foreach (string p in _ownPaths) set.Add(p);
        return set;
    }

    private Func<string, bool> ValidateNewApp
    {
        get { return path => ValidateNewPath(path, LockKind.App); }
    }

    private bool ValidateNewPath(string path, string kind)
    {
        string key = ConfigStore.NormalizePath(path);
        if (string.IsNullOrEmpty(key))
        {
            MessageBox.Show("Đường dẫn không hợp lệ.", "Không thể thêm",
                MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return false;
        }

        if (ExistingExclude().Contains(key))
        {
            MessageBox.Show("Mục này đã có trong danh sách hoặc là của Khóa Riêng.", "Không thể thêm",
                MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return false;
        }

        bool isDir = Directory.Exists(key);
        if (isDir) kind = LockKind.Folder;
        else if (ConfigStore.IsExecutable(key)) kind = LockKind.App;
        else kind = LockKind.File;

        string configPath = ConfigStore.NormalizePath(ConfigStore.ConfigPath);
        string dataDir = ConfigStore.NormalizePath(ConfigStore.DataDir);

        foreach (string own in _ownPaths)
        {
            if (key.Equals(own, StringComparison.OrdinalIgnoreCase))
            {
                MessageBox.Show("Không thể khóa chính Khóa Riêng.", "Không thể thêm",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return false;
            }
        }

        if (kind == LockKind.Folder)
        {
            if (IsCriticalFolder(key))
            {
                MessageBox.Show("Không thể khóa thư mục hệ thống quan trọng như ổ đĩa, Windows, Program Files hoặc thư mục người dùng.\n\nHãy chọn một thư mục cụ thể bên trong.",
                    "Thư mục không an toàn", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return false;
            }
            if (ConfigStore.IsPathInside(key, dataDir) || ConfigStore.IsPathInside(dataDir, key))
            {
                MessageBox.Show("Không thể khóa thư mục dữ liệu của Khóa Riêng.", "Không thể thêm",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return false;
            }
            foreach (string own in _ownPaths)
            {
                if (ConfigStore.IsPathInside(key, own))
                {
                    MessageBox.Show("Thư mục này chứa Khóa Riêng. Hãy chọn thư mục con khác.",
                        "Không thể thêm", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return false;
                }
            }
        }
        else
        {
            if (key.Equals(configPath, StringComparison.OrdinalIgnoreCase))
            {
                MessageBox.Show("Không thể khóa tệp cấu hình của Khóa Riêng.", "Không thể thêm",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return false;
            }
            string baseName = Path.GetFileName(key);
            if (kind == LockKind.File &&
                ConfigStore.ProtectedNames.Contains(baseName.ToLowerInvariant()))
            {
                MessageBox.Show("Không thể khóa tiến trình hệ thống: " + baseName, "Không thể thêm",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return false;
            }
        }

        return true;
    }

    private static bool IsCriticalFolder(string path)
    {
        string key = ConfigStore.NormalizePath(path).TrimEnd('\\', '/');
        string root = Path.GetPathRoot(path);
        if (!string.IsNullOrEmpty(root) &&
            key.Equals(root.TrimEnd('\\', '/'), StringComparison.OrdinalIgnoreCase)) return true;

        Environment.SpecialFolder[] folders =
        {
            Environment.SpecialFolder.Windows,
            Environment.SpecialFolder.System,
            Environment.SpecialFolder.ProgramFiles,
            Environment.SpecialFolder.ProgramFilesX86,
            Environment.SpecialFolder.CommonApplicationData,
            Environment.SpecialFolder.UserProfile,
            Environment.SpecialFolder.ApplicationData,
            Environment.SpecialFolder.LocalApplicationData
        };
        foreach (Environment.SpecialFolder folder in folders)
        {
            string p = Environment.GetFolderPath(folder);
            if (string.IsNullOrEmpty(p)) continue;
            if (key.Equals(ConfigStore.NormalizePath(p).TrimEnd('\\', '/'), StringComparison.OrdinalIgnoreCase))
                return true;
        }

        // Chặn cả thư mục cha của hồ sơ người dùng (thường là C:\Users).
        string profile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        if (!string.IsNullOrEmpty(profile))
        {
            string parent = Path.GetDirectoryName(profile.TrimEnd('\\', '/'));
            if (!string.IsNullOrEmpty(parent) &&
                key.Equals(ConfigStore.NormalizePath(parent).TrimEnd('\\', '/'), StringComparison.OrdinalIgnoreCase))
                return true;
        }
        return false;
    }

    private void OnAddApp()
    {
        var exclude = ExistingExclude();
        var dialog = new AddAppDialog(this, ValidateNewApp, exclude, false);
        dialog.ShowDialog(this);
        if (dialog.DialogResult == DialogResult.OK)
        {
            string path = dialog.Result;
            var added = ConfigStore.AddLocked(_cfg, path, LockKind.App);
            if (added == null) { Log("Thêm thất bại: " + path); }
            else
            {
                ConfigStore.Save(_cfg);
                Log("Đã khóa ứng dụng: " + added.Name);
            }
            RefreshRows();
        }
    }

    private void OnOpenAppList()
    {
        var exclude = ExistingExclude();
        var dialog = new AddAppDialog(this, ValidateNewApp, exclude, true);
        dialog.ShowDialog(this);
        if (dialog.DialogResult == DialogResult.OK)
        {
            string path = dialog.Result;
            var added = ConfigStore.AddLocked(_cfg, path, LockKind.App);
            if (added == null) { Log("Thêm thất bại: " + path); }
            else
            {
                ConfigStore.Save(_cfg);
                Log("Đã khóa ứng dụng: " + added.Name);
            }
            RefreshRows();
        }
    }

    private void OnLockFile()
    {
        using (var dlg = new OpenFileDialog())
        {
            dlg.Title = "Chọn tệp cần khóa";
            dlg.Filter = "Tất cả tệp (*.*)|*.*";
            dlg.CheckFileExists = true;
            if (dlg.ShowDialog(this) == DialogResult.OK)
                AddPath(dlg.FileName, LockKind.File);
        }
    }

    private void OnLockFolder()
    {
        using (var dlg = new FolderBrowserDialog())
        {
            dlg.Description = "Chọn thư mục cần khóa";
            dlg.UseDescriptionForTitle = true;
            dlg.ShowNewFolderButton = false;
            if (dlg.ShowDialog(this) == DialogResult.OK)
                AddPath(dlg.SelectedPath, LockKind.Folder);
        }
    }

    private void AddPath(string path, string kind)
    {
        string full;
        try { full = Path.GetFullPath(ConfigStore.NormalizePath(path)); }
        catch
        {
            MessageBox.Show("Đường dẫn không hợp lệ.", "Không thể thêm",
                MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        bool isDir = Directory.Exists(full);
        if (!isDir && !File.Exists(full))
        {
            MessageBox.Show("Không tìm thấy:\n" + full, "Không thể thêm",
                MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        kind = isDir ? LockKind.Folder
            : (ConfigStore.IsExecutable(full) ? LockKind.App : LockKind.File);

        if (!ValidateNewPath(full, kind)) return;

        if (kind == LockKind.Folder)
        {
            DialogResult confirm = MessageBox.Show(
                "Khóa thư mục này?\n\n" + full +
                "\n\nThư mục sẽ bị khóa hoàn toàn: không thể mở, xem nội dung, đổi tên, xóa hoặc chạy ứng dụng bên trong cho đến khi bạn nhập mật khẩu để mở khóa.",
                "Khóa thư mục", MessageBoxButtons.YesNo, MessageBoxIcon.Warning);
            if (confirm != DialogResult.Yes) return;
        }
        else if (kind == LockKind.File)
        {
            DialogResult confirm = MessageBox.Show(
                "Khóa tệp này?\n\n" + full +
                "\n\nTệp sẽ không thể mở, sửa hoặc xóa cho đến khi bạn mở khóa bằng mật khẩu.",
                "Khóa tệp", MessageBoxButtons.YesNo, MessageBoxIcon.Warning);
            if (confirm != DialogResult.Yes) return;
        }

        LockedApp added = ConfigStore.AddLocked(_cfg, full, kind);
        if (added == null)
        {
            MessageBox.Show("Mục này đã có trong danh sách.", "Không thể thêm",
                MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        // Khóa ACL thư mục ngay lập tức để không có "khe hở" trước lần quét kế tiếp.
        if (kind == LockKind.Folder && _cfg.Protection)
        {
            if (FolderSecurity.TryLock(full, "", out string captured))
                added.AclSddl = captured;
            else
            {
                _cfg.Locked.Remove(added);
                MessageBox.Show(
                    "Không thể khóa thư mục này bằng quyền Windows (ACL).\n\n" +
                    "Có thể thư mục nằm trên ổ đĩa không hỗ trợ NTFS ACL hoặc bạn không có quyền sở hữu.\n" +
                    "Hãy chọn thư mục khác trên ổ NTFS.",
                    "Không thể khóa thư mục", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
        }

        ConfigStore.Save(_cfg);
        Log("Đã khóa " + LockKind.Label(kind).ToLowerInvariant() + ": " + added.Name);
        RefreshRows();
    }

    private void OnRemoveSelected()
    {
        LockedApp item = SelectedEntry();
        if (item == null) { MessageBox.Show("Vui lòng chọn một mục."); return; }

        string path = item.Path;
        string name = item.Name;
        string kind = ConfigStore.KindOf(item);
        string question = kind == LockKind.Folder
            ? "Bỏ khóa thư mục " + name + "?\n\nThư mục sẽ mở và dùng bình thường trở lại."
            : kind == LockKind.File
                ? "Bỏ khóa tệp " + name + "?\n\nTệp sẽ mở, sửa và xóa được bình thường."
                : "Bỏ khóa cho " + name + "?\n\nỨng dụng này sẽ mở được bình thường.";

        var confirm = MessageBox.Show(question, "Gỡ khỏi danh sách khóa",
            MessageBoxButtons.YesNo, MessageBoxIcon.Question);
        if (confirm != DialogResult.Yes) return;

        if (ConfigStore.RemoveLocked(_cfg, path))
        {
            ConfigStore.Save(_cfg);
            if (_guard != null) _guard.Revoke(path);
            Log("Đã gỡ khỏi danh sách khóa: " + name);
            RefreshRows();
        }
    }

    private void OnUnlockSelected()
    {
        LockedApp item = SelectedEntry();
        if (item == null) { MessageBox.Show("Vui lòng chọn một mục."); return; }

        string path = item.Path;
        string kind = ConfigStore.KindOf(item);
        bool isFolder = kind == LockKind.Folder;
        bool isFile = kind == LockKind.File && !ConfigStore.IsExecutable(path);

        if (isFolder && !Directory.Exists(path))
        {
            MessageBox.Show("Không tìm thấy thư mục:\n" + path + "\n\nHãy gỡ mục này khỏi danh sách.",
                "Không tìm thấy thư mục", MessageBoxButtons.OK, MessageBoxIcon.Error);
            return;
        }
        if (!isFolder && !File.Exists(path))
        {
            MessageBox.Show("Không tìm thấy tệp:\n" + path + "\n\nHãy gỡ mục này khỏi danh sách.",
                "Không tìm thấy tệp", MessageBoxButtons.OK, MessageBoxIcon.Error);
            return;
        }

        if (_cfg.RequireCodeEachUnlock)
        {
            string actionText = isFolder ? "mở thư mục" : (isFile ? "mở tệp" : "mở khóa ứng dụng");
            bool ok = PasswordForm.Prompt(this, "Mật khẩu để mở khóa",
                "Nhập đúng mật khẩu để " + actionText + ":\n" + path,
                pwd => ConfigStore.VerifyPassword(pwd, _cfg.Password),
                null);
            if (!ok) return;
        }

        if (_guard != null) _guard.Allow(path);
        if (WinProcess.Launch(path))
        {
            Log((isFolder ? "Đã mở khóa thư mục: " : isFile ? "Đã mở khóa tệp: " : "Đã mở khóa và chạy: ") + item.Name);
        }
        else
        {
            if (_guard != null) _guard.Revoke(path);
            MessageBox.Show("Không thể mở:\n" + path, "Không mở được",
                MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private void OnOpenSettings()
    {
        var f = new SettingsForm(_cfg);
        f.ShowDialog(this);
        RefreshRows();
    }

    private void OnChangePassword()
    {
        bool ok = PasswordForm.Prompt(this, "Nhập mật khẩu hiện tại", "Nhập mật khẩu hiện tại để đổi mật khẩu:",
            pwd => ConfigStore.VerifyPassword(pwd, _cfg.Password),
            null);
        if (ok)
        {
            var dlg = new ChangePasswordForm(this, _cfg);
            dlg.ShowDialog(this);
        }
    }
}
