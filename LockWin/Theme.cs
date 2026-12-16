using System;
using System.ComponentModel;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace LockWin;

// Bộ giao diện dùng chung: màu sắc, font, nút, khung, bảng... để toàn bộ app đồng bộ.
public static class Theme
{
    // ---------- Bảng màu ----------
    public static readonly Color Background = Color.FromArgb(245, 246, 250);
    public static readonly Color Surface = Color.White;
    public static readonly Color Sidebar = Color.FromArgb(27, 24, 64);
    public static readonly Color SidebarHover = Color.FromArgb(46, 41, 96);
    public static readonly Color SidebarActive = Color.FromArgb(91, 75, 234);
    public static readonly Color SidebarText = Color.FromArgb(199, 202, 228);
    public static readonly Color SidebarMuted = Color.FromArgb(139, 143, 176);

    public static readonly Color Accent = Color.FromArgb(91, 75, 234);
    public static readonly Color AccentHover = Color.FromArgb(76, 62, 214);
    public static readonly Color AccentDark = Color.FromArgb(67, 56, 202);
    public static readonly Color AccentSoft = Color.FromArgb(238, 237, 254);
    public static readonly Color Purple = Color.FromArgb(147, 51, 234);

    public static readonly Color Danger = Color.FromArgb(220, 68, 79);
    public static readonly Color DangerHover = Color.FromArgb(196, 52, 63);
    public static readonly Color DangerSoft = Color.FromArgb(253, 235, 236);
    public static readonly Color Success = Color.FromArgb(18, 156, 116);
    public static readonly Color SuccessSoft = Color.FromArgb(230, 248, 242);
    public static readonly Color Warning = Color.FromArgb(217, 119, 6);

    public static readonly Color Text = Color.FromArgb(30, 34, 45);
    public static readonly Color Muted = Color.FromArgb(107, 114, 128);
    public static readonly Color Faint = Color.FromArgb(156, 163, 175);
    public static readonly Color Border = Color.FromArgb(229, 231, 235);
    public static readonly Color InputBorder = Color.FromArgb(209, 213, 219);
    public static readonly Color RowAlt = Color.FromArgb(250, 250, 253);
    public static readonly Color RowHover = Color.FromArgb(247, 247, 252);

    // ---------- Font ----------
    public static readonly Font FontBody = new Font("Segoe UI", 9.75f);
    public static readonly Font FontBodyBold = new Font("Segoe UI", 9.75f, FontStyle.Bold);
    public static readonly Font FontSmall = new Font("Segoe UI", 8.5f);
    public static readonly Font FontSmallBold = new Font("Segoe UI", 8.5f, FontStyle.Bold);
    public static readonly Font FontInput = new Font("Segoe UI", 10.5f);
    public static readonly Font FontH2 = new Font("Segoe UI", 11.5f, FontStyle.Bold);
    public static readonly Font FontTitle = new Font("Segoe UI", 18f, FontStyle.Bold);
    public static readonly Font FontStat = new Font("Segoe UI", 20f, FontStyle.Bold);
    public static readonly Font FontBrand = new Font("Segoe UI", 15f, FontStyle.Bold);

    public const char PasswordMask = '●';

    // ---------- Hình học ----------
    public static GraphicsPath RoundRect(Rectangle rect, int radius)
    {
        var path = new GraphicsPath();
        int max = Math.Min(rect.Width, rect.Height) / 2;
        if (radius <= 0 || max <= 0) { path.AddRectangle(rect); return path; }
        if (radius > max) radius = max;
        int d = radius * 2;
        path.AddArc(rect.X, rect.Y, d, d, 180, 90);
        path.AddArc(rect.Right - d, rect.Y, d, d, 270, 90);
        path.AddArc(rect.Right - d, rect.Bottom - d, d, d, 0, 90);
        path.AddArc(rect.X, rect.Bottom - d, d, d, 90, 90);
        path.CloseFigure();
        return path;
    }

    public static void ApplyRegion(Control c, int radius)
    {
        if (c.Width <= 0 || c.Height <= 0) return;
        using (var path = RoundRect(new Rectangle(0, 0, c.Width, c.Height), radius))
            c.Region = new Region(path);
    }

    // ---------- Form ----------
    public static void StyleForm(Form f)
    {
        f.BackColor = Background;
        f.Font = FontBody;
        f.ForeColor = Text;
        f.Icon = AppIcon.Get(32);
        f.AutoScaleMode = AutoScaleMode.Dpi;
    }

    // ---------- Nút ----------
    private static Button BaseButton(string text)
    {
        var b = new Button
        {
            Text = text,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            MinimumSize = new Size(0, 38),
            Padding = new Padding(16, 0, 16, 0),
            FlatStyle = FlatStyle.Flat,
            Cursor = Cursors.Hand,
            Font = FontBodyBold,
            UseVisualStyleBackColor = false,
            Margin = new Padding(8, 0, 0, 0)
        };
        b.FlatAppearance.BorderSize = 0;
        return b;
    }

    public static Button PrimaryButton(string text, int width = 0)
    {
        var b = BaseButton(text);
        b.BackColor = Accent;
        b.ForeColor = Color.White;
        b.FlatAppearance.MouseOverBackColor = AccentHover;
        b.FlatAppearance.MouseDownBackColor = AccentDark;
        if (width > 0) { b.AutoSize = false; b.Width = width; b.Height = 38; b.Padding = new Padding(0); }
        return b;
    }

    public static Button SecondaryButton(string text, int width = 0)
    {
        var b = BaseButton(text);
        b.BackColor = Surface;
        b.ForeColor = Text;
        b.FlatAppearance.BorderSize = 1;
        b.FlatAppearance.BorderColor = Border;
        b.FlatAppearance.MouseOverBackColor = Color.FromArgb(243, 244, 248);
        b.FlatAppearance.MouseDownBackColor = Color.FromArgb(235, 237, 243);
        if (width > 0) { b.AutoSize = false; b.Width = width; b.Height = 38; b.Padding = new Padding(0); }
        return b;
    }

    public static Button DangerOutlineButton(string text, int width = 0)
    {
        var b = BaseButton(text);
        b.BackColor = Surface;
        b.ForeColor = Danger;
        b.FlatAppearance.BorderSize = 1;
        b.FlatAppearance.BorderColor = Color.FromArgb(243, 182, 188);
        b.FlatAppearance.MouseOverBackColor = DangerSoft;
        b.FlatAppearance.MouseDownBackColor = Color.FromArgb(250, 222, 225);
        if (width > 0) { b.AutoSize = false; b.Width = width; b.Height = 38; b.Padding = new Padding(0); }
        return b;
    }

    public static Button NavButton(string text, EventHandler onClick)
    {
        var b = new Button
        {
            Text = "    " + text,
            TextAlign = ContentAlignment.MiddleLeft,
            Width = 196,
            Height = 38,
            FlatStyle = FlatStyle.Flat,
            BackColor = Sidebar,
            ForeColor = SidebarText,
            Font = FontBody,
            Cursor = Cursors.Hand,
            UseVisualStyleBackColor = false,
            Margin = new Padding(0, 0, 0, 2),
            Padding = new Padding(6, 0, 0, 0)
        };
        b.FlatAppearance.BorderSize = 0;
        b.FlatAppearance.MouseOverBackColor = SidebarHover;
        b.FlatAppearance.MouseDownBackColor = SidebarHover;
        if (onClick != null) b.Click += onClick;
        return b;
    }

    public static void SetNavActive(Button b, bool active)
    {
        b.BackColor = active ? SidebarActive : Sidebar;
        b.ForeColor = active ? Color.White : SidebarText;
        b.Font = active ? FontBodyBold : FontBody;
        b.FlatAppearance.MouseOverBackColor = active ? AccentHover : SidebarHover;
    }

    public static Button LinkButton(string text)
    {
        var b = new Button
        {
            Text = text,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            FlatStyle = FlatStyle.Flat,
            BackColor = Surface,
            ForeColor = Accent,
            Font = FontSmall,
            Cursor = Cursors.Hand,
            UseVisualStyleBackColor = false,
            Padding = new Padding(4, 0, 4, 0)
        };
        b.FlatAppearance.BorderSize = 0;
        b.FlatAppearance.MouseOverBackColor = AccentSoft;
        b.FlatAppearance.MouseDownBackColor = AccentSoft;
        return b;
    }

    // ---------- Nhãn ----------
    public static Label Label(string text, Font font, Color color, Color? back = null)
    {
        return new Label
        {
            Text = text,
            Font = font,
            ForeColor = color,
            BackColor = back ?? Color.Transparent,
            AutoSize = true
        };
    }

    // Ô nhập có viền bo góc + placeholder (tuỳ chọn).
    public static InputBox Input(bool password = false) => new InputBox(password);

    // Nhóm nhãn + ô nhập, xếp dọc.
    public static TableLayoutPanel Field(string label, Control input, Color background)
    {
        var t = new TableLayoutPanel
        {
            ColumnCount = 1,
            RowCount = 2,
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            BackColor = background,
            Margin = new Padding(0, 0, 0, 12)
        };
        t.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        t.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        t.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        var lbl = new Label
        {
            Text = label,
            Font = FontSmallBold,
            ForeColor = Muted,
            BackColor = background,
            AutoSize = true,
            Margin = new Padding(0, 0, 0, 6)
        };
        input.Dock = DockStyle.Top;
        input.Margin = new Padding(0);
        t.Controls.Add(lbl, 0, 0);
        t.Controls.Add(input, 0, 1);
        return t;
    }

    public static void SetPlaceholder(TextBox box, string text)
    {
        try
        {
            const int EM_SETCUEBANNER = 0x1501;
            if (box.IsHandleCreated) SendMessage(box.Handle, EM_SETCUEBANNER, (IntPtr)1, text);
            else box.HandleCreated += (s, e) => SendMessage(box.Handle, EM_SETCUEBANNER, (IntPtr)1, text);
        }
        catch { }
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, string lParam);
}

// Panel bo góc, có viền và vạch màu bên trái (dùng cho card).
public class RoundedPanel : Panel
{
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public int Radius { get; set; } = 14;
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public Color BorderColor { get; set; } = Theme.Border;
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public Color AccentBar { get; set; } = Color.Transparent;

    public RoundedPanel()
    {
        DoubleBuffered = true;
        ResizeRedraw = true;
        BackColor = Theme.Surface;
    }

    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);
        Theme.ApplyRegion(this, Radius);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        if (Width <= 1 || Height <= 1) return;
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        var rect = new Rectangle(0, 0, Width - 1, Height - 1);
        using (var path = Theme.RoundRect(rect, Radius))
        {
            if (AccentBar != Color.Transparent)
            {
                var old = e.Graphics.Clip;
                e.Graphics.SetClip(path);
                using (var bar = new SolidBrush(AccentBar))
                    e.Graphics.FillRectangle(bar, 0, 0, 5, Height);
                e.Graphics.Clip = old;
            }
            if (BorderColor.A > 0)
            {
                using (var pen = new Pen(BorderColor))
                    e.Graphics.DrawPath(pen, path);
            }
        }
    }
}

// Ô nhập bo góc, viền đổi màu khi focus.
public class InputBox : Panel
{
    public TextBox Box { get; }
    private bool _focused;

    public InputBox(bool password = false)
    {
        Height = 38;
        BackColor = Color.White;
        DoubleBuffered = true;
        ResizeRedraw = true;

        Box = new TextBox
        {
            BorderStyle = BorderStyle.None,
            Font = Theme.FontInput,
            BackColor = Color.White,
            ForeColor = Theme.Text,
            PasswordChar = password ? Theme.PasswordMask : '\0'
        };
        Controls.Add(Box);
        Box.GotFocus += (s, e) => { _focused = true; Invalidate(); };
        Box.LostFocus += (s, e) => { _focused = false; Invalidate(); };
    }

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public string Value
    {
        get => Box.Text;
        set => Box.Text = value ?? "";
    }

    public void Clear() => Box.Clear();

    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);
        Theme.ApplyRegion(this, 9);
        LayoutBox();
    }

    protected override void OnLayout(LayoutEventArgs e)
    {
        base.OnLayout(e);
        LayoutBox();
    }

    private void LayoutBox()
    {
        if (Box == null) return;
        int h = Box.PreferredHeight;
        Box.SetBounds(11, Math.Max(0, (Height - h) / 2), Math.Max(10, Width - 22), h);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        var rect = new Rectangle(0, 0, Width - 1, Height - 1);
        using (var path = Theme.RoundRect(rect, 9))
        using (var pen = new Pen(_focused ? Theme.Accent : Theme.InputBorder, _focused ? 1.6f : 1f))
            e.Graphics.DrawPath(pen, path);
    }
}

// Bảng danh sách hiện đại (header phẳng, hàng cao, hover, chọn màu tím).
public class ModernListView : ListView
{
    private int _hotIndex = -1;

    public ModernListView()
    {
        DoubleBuffered = true;
        OwnerDraw = true;
        View = View.Details;
        FullRowSelect = true;
        MultiSelect = false;
        HideSelection = false;
        HeaderStyle = ColumnHeaderStyle.Nonclickable;
        BorderStyle = BorderStyle.None;
        BackColor = Theme.Surface;
        ForeColor = Theme.Text;
        Font = Theme.FontBody;
        SmallImageList = new ImageList { ImageSize = new Size(1, 40) };
    }

    protected override void OnDrawColumnHeader(DrawListViewColumnHeaderEventArgs e)
    {
        using (var bg = new SolidBrush(Color.FromArgb(249, 250, 252)))
            e.Graphics.FillRectangle(bg, e.Bounds);
        using (var line = new Pen(Theme.Border))
            e.Graphics.DrawLine(line, e.Bounds.Left, e.Bounds.Bottom - 1, e.Bounds.Right, e.Bounds.Bottom - 1);
        var r = new Rectangle(e.Bounds.X + 14, e.Bounds.Y, e.Bounds.Width - 20, e.Bounds.Height);
        TextRenderer.DrawText(e.Graphics, e.Header.Text, Theme.FontSmallBold, r, Theme.Muted,
            TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
    }

    protected override void OnDrawItem(DrawListViewItemEventArgs e)
    {
        bool selected = e.Item.Selected;
        Color bgColor = selected ? Theme.AccentSoft
            : (e.ItemIndex == _hotIndex ? Theme.RowHover
            : (e.ItemIndex % 2 == 1 ? Theme.RowAlt : Theme.Surface));
        using (var bg = new SolidBrush(bgColor))
            e.Graphics.FillRectangle(bg, e.Bounds);
        using (var line = new Pen(Color.FromArgb(243, 244, 247)))
            e.Graphics.DrawLine(line, e.Bounds.Left, e.Bounds.Bottom - 1, e.Bounds.Right, e.Bounds.Bottom - 1);
        if (selected)
        {
            using (var bar = new SolidBrush(Theme.Accent))
                e.Graphics.FillRectangle(bar, e.Bounds.Left, e.Bounds.Top, 3, e.Bounds.Height);
        }
    }

    protected override void OnDrawSubItem(DrawListViewSubItemEventArgs e)
    {
        bool selected = e.Item.Selected;
        Color color = e.ColumnIndex == 0
            ? (selected ? Theme.AccentDark : Theme.Text)
            : Theme.Muted;
        Font font = e.ColumnIndex == 0 ? Theme.FontBodyBold : Theme.FontBody;
        var r = new Rectangle(e.Bounds.X + 14, e.Bounds.Y, e.Bounds.Width - 20, e.Bounds.Height);
        TextRenderer.DrawText(e.Graphics, e.SubItem.Text, font, r, color,
            TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        int idx = GetItemAt(e.X, e.Y)?.Index ?? -1;
        if (idx == _hotIndex) return;
        int old = _hotIndex;
        _hotIndex = idx;
        if (old >= 0 && old < Items.Count) Invalidate(Items[old].Bounds);
        if (idx >= 0 && idx < Items.Count) Invalidate(Items[idx].Bounds);
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);
        if (_hotIndex >= 0 && _hotIndex < Items.Count) Invalidate(Items[_hotIndex].Bounds);
        _hotIndex = -1;
    }
}

// Công tắc bật/tắt.
public class ToggleSwitch : CheckBox
{
    public ToggleSwitch()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                 ControlStyles.OptimizedDoubleBuffer | ControlStyles.SupportsTransparentBackColor, true);
        AutoSize = false;
        Size = new Size(46, 26);
        Cursor = Cursors.Hand;
        BackColor = Color.Transparent;
        Text = "";
        CheckedChanged += (s, e) => Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        var track = new Rectangle(0, 2, Width - 1, Height - 5);
        using (var path = Theme.RoundRect(track, track.Height / 2))
        using (var b = new SolidBrush(Checked ? Theme.Accent : Color.FromArgb(203, 207, 216)))
            e.Graphics.FillPath(b, path);

        int knob = track.Height - 6;
        int x = Checked ? track.Right - knob - 4 : track.X + 4;
        using (var kb = new SolidBrush(Color.White))
            e.Graphics.FillEllipse(kb, x, track.Y + 3, knob, knob);
    }
}

// Header gradient dùng chung cho các hộp thoại.
public class DialogHeader : Panel
{
    public DialogHeader(string title, string subtitle)
    {
        Dock = DockStyle.Top;
        Height = 84;
        DoubleBuffered = true;
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);

        var pic = new PictureBox
        {
            Image = AppIcon.Get(48).ToBitmap(),
            SizeMode = PictureBoxSizeMode.StretchImage,
            Size = new Size(40, 40),
            Location = new Point(20, 22),
            BackColor = Color.Transparent
        };
        var lblTitle = new Label
        {
            Text = title,
            Font = new Font("Segoe UI", 13.5f, FontStyle.Bold),
            ForeColor = Color.White,
            BackColor = Color.Transparent,
            AutoSize = true,
            Location = new Point(76, 16)
        };
        var lblSub = new Label
        {
            Text = subtitle ?? "",
            Font = new Font("Segoe UI", 9f),
            ForeColor = Color.FromArgb(226, 225, 255),
            BackColor = Color.Transparent,
            AutoSize = true,
            Location = new Point(78, 46)
        };
        Controls.Add(pic);
        Controls.Add(lblTitle);
        Controls.Add(lblSub);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        using (var b = new LinearGradientBrush(ClientRectangle, Theme.Accent, Theme.Purple, 20f))
            e.Graphics.FillRectangle(b, ClientRectangle);
        using (var glow = new SolidBrush(Color.FromArgb(26, 255, 255, 255)))
            e.Graphics.FillEllipse(glow, Width - 180, -90, 280, 220);
        using (var glow2 = new SolidBrush(Color.FromArgb(16, 255, 255, 255)))
            e.Graphics.FillEllipse(glow2, Width - 120, 20, 200, 150);
    }
}
