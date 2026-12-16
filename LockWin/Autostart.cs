using System;
using System.IO;
using System.Reflection;
using Microsoft.Win32;

namespace LockWin;

// Đăng ký Khóa Riêng khởi động cùng Windows qua HKCU\...\Run.
public static class Autostart
{
    private const string RunKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string ValueName = "KhoaRieng";

    // Lệnh chạy ở chế độ ẩn, dùng đúng exe hiện tại.
    public static string BuildCommand()
    {
        string exe = Environment.ProcessPath ?? "";
        string entry = Assembly.GetEntryAssembly()?.Location ?? "";

        bool launchedByDotnet = string.Equals(Path.GetFileName(exe), "dotnet.exe", StringComparison.OrdinalIgnoreCase);
        if (!launchedByDotnet && !string.IsNullOrEmpty(exe) && File.Exists(exe))
        {
            return Quote(exe) + " --hidden";
        }

        // Trường hợp chạy qua `dotnet` (ví dụ `dotnet run`).
        if (!string.IsNullOrEmpty(entry))
        {
            string apphost = Path.ChangeExtension(entry, ".exe");
            if (File.Exists(apphost)) return Quote(apphost) + " --hidden";
            if (!string.IsNullOrEmpty(exe) && File.Exists(exe))
                return Quote(exe) + " " + Quote(entry) + " --hidden";
        }
        return "";
    }

    private static string Quote(string value) => "\"" + value + "\"";

    public static string GetCurrent()
    {
        try
        {
            using (RegistryKey key = Registry.CurrentUser.OpenSubKey(RunKeyPath))
            {
                return key?.GetValue(ValueName) as string;
            }
        }
        catch { return null; }
    }

    public static bool IsEnabled() => !string.IsNullOrEmpty(GetCurrent());

    public static void Set()
    {
        string command = BuildCommand();
        if (string.IsNullOrEmpty(command)) return;
        try
        {
            using (RegistryKey key = Registry.CurrentUser.CreateSubKey(RunKeyPath, true))
            {
                key?.SetValue(ValueName, command, RegistryValueKind.String);
            }
        }
        catch { }
    }

    public static void Unset()
    {
        try
        {
            using (RegistryKey key = Registry.CurrentUser.OpenSubKey(RunKeyPath, true))
            {
                key?.DeleteValue(ValueName, false);
            }
        }
        catch { }
    }

    // Đảm bảo registry khớp với cài đặt (và tự sửa nếu exe bị di chuyển/đổi tên).
    public static void Sync(bool enabled)
    {
        if (!enabled)
        {
            Unset();
            return;
        }

        string command = BuildCommand();
        if (string.IsNullOrEmpty(command)) return;

        if (!string.Equals(GetCurrent(), command, StringComparison.Ordinal))
        {
            Set();
        }
    }
}
