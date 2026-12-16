using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace LockWin;

// Dialog thêm/khóa ứng dụng. Nếu showAll == true sẽ hiển thị "Xem tất cả ứng dụng đã cài đặt".
public class AddAppDialog : Form
{
    private InputBox tbPath;
    private InputBox tbSearch;
    private Button btnOk;
    private Button btnBrowse;
    private CheckBox chkShowAll;
    private ModernListView lvApps;
    private Label lblStatus;
    private Label lblNoResult;
    private Func<string, bool> _validate;
    private HashSet<string> _excludePaths;
    private string _result;
    private int _loadVersion;
    private List<string> _all = new List<string>();

    public AddAppDialog(Form owner, Func<string, bool> validate, HashSet<string> excludePaths, bool showAll)
    {
        _validate = validate ?? (p => true);
        _excludePaths = excludePaths ?? new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        Text = "Thêm ứng dụng";
        FormBorderStyle = FormBorderStyle.Sizable;
        StartPosition = FormStartPosition.CenterParent;
        MinimumSize = new Size(720, 520);
        ClientSize = new Size(900, 640);
        if (owner != null) Owner = owner;
        Theme.StyleForm(this);
        BackColor = Theme.Surface;

        var body = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = Theme.Surface,
            Padding = new Padding(22, 16, 22, 16)
        };
        var grid = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 5,
            BackColor = Theme.Surface
        };
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        grid.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        grid.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        grid.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        grid.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        grid.RowStyles.Add(new RowStyle(SizeType.Absolute, 48));

        // ----- Thanh tìm kiếm -----
        var toolbar = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 2,
            RowCount = 1,
            BackColor = Theme.Surface,
            Margin = new Padding(0, 0, 0, 12)
        };
        toolbar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        toolbar.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

        tbSearch = Theme.Input();
        tbSearch.Dock = DockStyle.Top;
        tbSearch.Margin = new Padding(0, 0, 14, 0);
        tbSearch.Box.TextChanged += (s, e) => ApplyFilter();
        Theme.SetPlaceholder(tbSearch.Box, "Tìm theo tên hoặc đường dẫn...");

        chkShowAll = new CheckBox
        {
            Text = "Xem tất cả ứng dụng đã cài đặt",
            Font = Theme.FontBody,
            ForeColor = Theme.Text,
            BackColor = Theme.Surface,
            AutoSize = true,
            FlatStyle = FlatStyle.Flat,
            Anchor = AnchorStyles.None,
            Margin = new Padding(0)
        };
        chkShowAll.Checked = showAll;
        chkShowAll.CheckedChanged += (s, e) => LoadApps();

        toolbar.Controls.Add(tbSearch, 0, 0);
        toolbar.Controls.Add(chkShowAll, 1, 0);

        // ----- Danh sách -----
        var listCard = new RoundedPanel
        {
            Dock = DockStyle.Fill,
            BorderColor = Theme.Border,
            Radius = 14,
            Padding = new Padding(8),
            BackColor = Theme.Surface,
            Margin = new Padding(0, 0, 0, 10)
        };

        lvApps = new ModernListView { Dock = DockStyle.Fill };
        lvApps.Columns.Add("Tên ứng dụng", 300);
        lvApps.Columns.Add("Thư mục", 500);
        lvApps.Resize += (s, e) =>
        {
            if (lvApps.Columns.Count < 2) return;
            lvApps.Columns[0].Width = 300;
            lvApps.Columns[1].Width = Math.Max(220, lvApps.ClientSize.Width - 305);
        };
        lvApps.SelectedIndexChanged += (s, e) =>
        {
            if (lvApps.SelectedItems.Count == 0) return;
            string full = lvApps.SelectedItems[0].Tag as string;
            if (!string.IsNullOrEmpty(full)) tbPath.Value = full;
        };
        lvApps.DoubleClick += (s, e) =>
        {
            if (lvApps.SelectedItems.Count > 0) OnOk();
        };

        lblNoResult = new Label
        {
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleCenter,
            Font = Theme.FontBody,
            ForeColor = Theme.Faint,
            BackColor = Theme.Surface,
            Text = "Không tìm thấy ứng dụng phù hợp.",
            Visible = false
        };
        listCard.Controls.Add(lvApps);
        listCard.Controls.Add(lblNoResult);

        // ----- Đường dẫn -----
        tbPath = Theme.Input();
        tbPath.Margin = new Padding(0, 3, 10, 3);

        btnBrowse = Theme.SecondaryButton("Duyệt...", 100);
        btnBrowse.Anchor = AnchorStyles.None;
        btnBrowse.Margin = new Padding(0);
        btnBrowse.Click += (s, e) => OnBrowse();

        var pathRow = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            Height = 44,
            ColumnCount = 3,
            RowCount = 1,
            BackColor = Theme.Surface,
            Margin = new Padding(0, 0, 0, 6)
        };
        pathRow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        pathRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        pathRow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

        var lblPath = new Label
        {
            Text = "Đường dẫn",
            Font = Theme.FontSmallBold,
            ForeColor = Theme.Muted,
            BackColor = Theme.Surface,
            AutoSize = true,
            Anchor = AnchorStyles.Left,
            Margin = new Padding(0, 0, 12, 0)
        };
        tbPath.Dock = DockStyle.Fill;
        pathRow.Controls.Add(lblPath, 0, 0);
        pathRow.Controls.Add(tbPath, 1, 0);
        pathRow.Controls.Add(btnBrowse, 2, 0);

        lblStatus = new Label
        {
            Text = "",
            Font = Theme.FontSmall,
            ForeColor = Theme.Faint,
            BackColor = Theme.Surface,
            AutoSize = true,
            Margin = new Padding(2, 2, 0, 0)
        };

        // ----- Nút -----
        var buttons = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.RightToLeft,
            WrapContents = false,
            BackColor = Theme.Surface
        };
        btnOk = Theme.PrimaryButton("Thêm khóa", 140);
        btnOk.Click += (s, e) => OnOk();
        var btnCancel = Theme.SecondaryButton("Hủy", 100);
        btnCancel.Margin = new Padding(8, 0, 0, 0);
        btnCancel.DialogResult = DialogResult.Cancel;
        buttons.Controls.Add(btnOk);
        buttons.Controls.Add(btnCancel);
        AcceptButton = btnOk;
        CancelButton = btnCancel;

        grid.Controls.Add(toolbar, 0, 0);
        grid.Controls.Add(listCard, 0, 1);
        grid.Controls.Add(pathRow, 0, 2);
        grid.Controls.Add(lblStatus, 0, 3);
        grid.Controls.Add(buttons, 0, 4);
        body.Controls.Add(grid);

        Controls.Add(body);
        Controls.Add(new DialogHeader("Thêm ứng dụng", "Chọn ứng dụng muốn khóa để bảo vệ"));

        Shown += (s, e) => LoadApps();
    }

    public string Result => _result;

    private void OnBrowse()
    {
        using (OpenFileDialog dlg = new OpenFileDialog())
        {
            dlg.Title = "Chọn tệp .exe";
            dlg.Filter = "Tệp .exe (*.exe)|*.exe|Tất cả tệp (*.*)|*.*";
            if (dlg.ShowDialog(this) == DialogResult.OK && !string.IsNullOrEmpty(dlg.FileName))
            {
                tbPath.Value = dlg.FileName;
            }
        }
    }

    private void OnOk()
    {
        string path = tbPath.Value.Trim().Trim('"');
        if (string.IsNullOrEmpty(path))
        {
            MessageBox.Show(this, "Vui lòng chọn một tệp .exe.", "Lỗi", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }
        string full;
        try { full = Path.GetFullPath(path); }
        catch { MessageBox.Show(this, "Đường dẫn không hợp lệ.", "Lỗi", MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }

        if (!File.Exists(full))
        {
            MessageBox.Show(this, "Tệp không tồn tại: " + full, "Lỗi", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }
        if (!full.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
        {
            MessageBox.Show(this, "Chỉ cho phép chọn tệp .exe.", "Lỗi", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }
        string key = ConfigStore.NormalizePath(full);
        if (_excludePaths.Contains(key) || _excludePaths.Contains(full))
        {
            MessageBox.Show(this, "Tệp này đã có trong danh sách hoặc là của Khóa Riêng.", "Lỗi",
                MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }
        string baseName = Path.GetFileName(full);
        if (ConfigStore.ProtectedNames.Contains(baseName.ToLowerInvariant()))
        {
            MessageBox.Show(this, "Không thể khóa tiến trình hệ thống: " + baseName, "Lỗi",
                MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }
        if (!_validate(full))
        {
            return;
        }
        _result = full;
        DialogResult = DialogResult.OK;
        Close();
    }

    // Tải danh sách ở luồng nền để không làm treo giao diện (quét ổ đĩa có thể mất vài giây).
    private void LoadApps()
    {
        int version = ++_loadVersion;
        bool showAll = chkShowAll.Checked;
        HashSet<string> exclude = _excludePaths;

        lvApps.Items.Clear();
        _all = new List<string>();
        lblNoResult.Visible = false;
        lblStatus.Text = "Đang tải danh sách ứng dụng...";
        btnOk.Enabled = false;
        UseWaitCursor = true;

        Task.Run(() =>
        {
            var items = new List<string>();
            try
            {
                if (showAll)
                {
                    foreach (string p in WinProcess.InstalledAppPaths())
                    {
                        if (!File.Exists(p)) continue;
                        string key = ConfigStore.NormalizePath(p);
                        if (exclude.Contains(key) || exclude.Contains(p)) continue;
                        string baseName = Path.GetFileName(p);
                        if (ConfigStore.ProtectedNames.Contains(baseName.ToLowerInvariant())) continue;
                        items.Add(p);
                    }
                }
                else
                {
                    foreach (LockedApp a in WinProcess.RunningApps(exclude))
                    {
                        items.Add(a.Path);
                    }
                }
            }
            catch { }

            items.Sort((a, b) =>
            {
                int c = string.Compare(Path.GetFileName(a), Path.GetFileName(b), StringComparison.OrdinalIgnoreCase);
                return c != 0 ? c : string.Compare(a, b, StringComparison.OrdinalIgnoreCase);
            });
            return items;
        }).ContinueWith(t =>
        {
            if (IsDisposed || !IsHandleCreated) return;
            try
            {
                BeginInvoke(new Action(() =>
                {
                    if (IsDisposed || version != _loadVersion) return;
                    UseWaitCursor = false;
                    _all = (t.Status == TaskStatus.RanToCompletion && t.Result != null)
                        ? t.Result
                        : new List<string>();
                    ApplyFilter();
                    btnOk.Enabled = true;
                }));
            }
            catch (ObjectDisposedException) { }
            catch (InvalidOperationException) { }
        });
    }

    private void ApplyFilter()
    {
        if (lvApps == null || lvApps.IsDisposed) return;

        string query = (tbSearch?.Value ?? "").Trim();
        lvApps.BeginUpdate();
        try
        {
            lvApps.Items.Clear();
            foreach (string p in _all)
            {
                if (query.Length > 0 &&
                    p.IndexOf(query, StringComparison.OrdinalIgnoreCase) < 0) continue;

                var item = new ListViewItem(Path.GetFileName(p));
                item.SubItems.Add(Path.GetDirectoryName(p) ?? "");
                item.Tag = p;
                item.ToolTipText = p;
                lvApps.Items.Add(item);
            }
        }
        finally { lvApps.EndUpdate(); }

        bool none = lvApps.Items.Count == 0;
        lblNoResult.Visible = none;
        if (none) lblNoResult.BringToFront();

        lblStatus.Text = query.Length > 0
            ? lvApps.Items.Count + " / " + _all.Count + " ứng dụng"
            : _all.Count + " ứng dụng";
    }
}
