using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

namespace LockWin;

// Nạp icon của app từ tài nguyên nhúng (app.ico), có phương án dự phòng.
public static class AppIcon
{
    private const string ResourceName = "LockWin.app.ico";
    private static readonly List<Stream> Streams = new List<Stream>();
    private static Icon _app;
    private static Icon _tray;

    public static Icon App => _app ?? (_app = Load(32));
    public static Icon Tray => _tray ?? (_tray = Load(16));

    public static Icon Get(int size)
    {
        if (size <= 20) return Tray;
        if (size <= 32) return App;
        return Load(size);
    }

    private static Icon Load(int size)
    {
        try
        {
            var asm = typeof(AppIcon).Assembly;
            var stream = asm.GetManifestResourceStream(ResourceName);
            if (stream != null)
            {
                lock (Streams) Streams.Add(stream);
                return new Icon(stream, size, size);
            }
        }
        catch { }

        try
        {
            string exe = Environment.ProcessPath;
            if (!string.IsNullOrEmpty(exe) && File.Exists(exe))
            {
                var icon = Icon.ExtractAssociatedIcon(exe);
                if (icon != null) return new Icon(icon, size, size);
            }
        }
        catch { }

        try { return new Icon(SystemIcons.Shield, size, size); }
        catch { return SystemIcons.Shield; }
    }
}
