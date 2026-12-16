using System;
using System.Diagnostics;
using System.IO;
using Microsoft.Win32;

namespace LockWin;

public static class ShellMenu
{
    private const string KeyPath = @"Software\Classes\Directory\shell\KhoaRiengUnlock";
    private const string CommandKeyPath = @"Software\Classes\Directory\shell\KhoaRiengUnlock\command";

    public static string ExePath()
    {
        try
        {
            string exe = Process.GetCurrentProcess().MainModule?.FileName;
            if (string.IsNullOrEmpty(exe)) exe = Environment.ProcessPath;
            if (string.IsNullOrEmpty(exe)) return "";
            return Path.GetFullPath(exe);
        }
        catch { return ""; }
    }

    public static void Sync(bool enable)
    {
        try
        {
            if (!enable)
            {
                Registry.CurrentUser.DeleteSubKeyTree(@"Software\Classes\Directory\shell\KhoaRiengUnlock", false);
                return;
            }

            string exe = ExePath();
            if (string.IsNullOrEmpty(exe)) return;

            using (RegistryKey key = Registry.CurrentUser.CreateSubKey(KeyPath))
            {
                key.SetValue("", "Mở khóa bằng Khóa Riêng...");
                key.SetValue("Icon", "\"" + exe + "\",0");
            }
            using (RegistryKey cmd = Registry.CurrentUser.CreateSubKey(CommandKeyPath))
            {
                cmd.SetValue("", "\"" + exe + "\" --unlock-folder \"%1\"");
            }
        }
        catch
        {
            // Không có quyền registry thì bỏ qua.
        }
    }
}
