using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using Microsoft.Win32;

namespace LockWin;

public static class WinProcess
{
    public class ProcInfo
    {
        public int Pid;
        public string Name;
        public string Path;
        public DateTimeOffset StartTime;
    }

    public static List<ProcInfo> GetProcesses()
    {
        var list = new List<ProcInfo>();
        Process[] all;
        try { all = Process.GetProcesses(); }
        catch { return list; }
        foreach (var p in all)
        {
            try
            {
                var info = new ProcInfo { Pid = p.Id, Name = p.ProcessName };
                try { info.Path = p.MainModule?.FileName; } catch { }
                try { info.StartTime = p.StartTime; } catch { }
                list.Add(info);
            }
            catch { }
        }
        return list;
    }

    // Chỉ lấy tiến trình có tên exe nằm trong `exeNames` (giúp guard nhẹ hơn nhiều).
    public static List<ProcInfo> GetProcessesByExNames(HashSet<string> exeNames)
    {
        var result = new List<ProcInfo>();
        if (exeNames == null || exeNames.Count == 0) return result;
        Process[] all;
        try { all = Process.GetProcesses(); }
        catch { return result; }
        foreach (var p in all)
        {
            string exeName;
            try
            {
                string procName = p.ProcessName;
                exeName = procName.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)
                    ? procName
                    : procName + ".exe";
            }
            catch { continue; }
            if (!exeNames.Contains(exeName)) continue;
            var info = new ProcInfo { Pid = p.Id, Name = exeName, Path = null, StartTime = default };
            try { info.Path = p.MainModule?.FileName; } catch { }
            try { info.StartTime = p.StartTime; } catch { }
            result.Add(info);
        }
        return result;
    }

    public static bool Terminate(int pid)
    {
        try
        {
            var p = Process.GetProcessById(pid);
            p.Kill(true);
            return true;
        }
        catch { return false; }
    }

    // Mở tệp/thư mục bằng chương trình mặc định sau khi đã mở khóa thành công.
    public static bool Launch(string path)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(path)) return false;
            bool isDir = Directory.Exists(path);
            if (!isDir && !File.Exists(path)) return false;
            var psi = new ProcessStartInfo
            {
                FileName = path,
                WorkingDirectory = isDir ? path : (Path.GetDirectoryName(path) ?? ""),
                UseShellExecute = true
            };
            Process.Start(psi);
            return true;
        }
        catch { return false; }
    }

    // Quét đường dẫn của mọi tiến trình đang chạy (dùng để chặn ứng dụng trong thư mục bị khóa).
    public static List<ProcInfo> GetExecutableProcesses()
    {
        var list = new List<ProcInfo>();
        Process[] all;
        try { all = Process.GetProcesses(); }
        catch { return list; }
        foreach (var p in all)
        {
            try
            {
                string path = p.MainModule?.FileName;
                if (string.IsNullOrEmpty(path)) continue;
                if (!path.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) continue;
                list.Add(new ProcInfo { Pid = p.Id, Name = Path.GetFileName(path), Path = path });
            }
            catch { }
            finally { p.Dispose(); }
        }
        return list;
    }

    // Mở handle thư mục không cho phép xóa/đổi tên (thiếu FILE_SHARE_DELETE).
    public static Microsoft.Win32.SafeHandles.SafeFileHandle LockDirectory(string path)
    {
        try
        {
            var handle = CreateFileW(path, GENERIC_READ,
                FILE_SHARE_READ | FILE_SHARE_WRITE, IntPtr.Zero, OPEN_EXISTING,
                FILE_FLAG_BACKUP_SEMANTICS, IntPtr.Zero);
            if (handle.IsInvalid)
            {
                handle.Dispose();
                return null;
            }
            return handle;
        }
        catch { return null; }
    }

    private const uint GENERIC_READ = 0x80000000;
    private const uint FILE_SHARE_READ = 0x00000001;
    private const uint FILE_SHARE_WRITE = 0x00000002;
    private const uint OPEN_EXISTING = 3;
    private const uint FILE_FLAG_BACKUP_SEMANTICS = 0x02000000;

    [System.Runtime.InteropServices.DllImport("kernel32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode,
        SetLastError = true)]
    private static extern Microsoft.Win32.SafeHandles.SafeFileHandle CreateFileW(
        string lpFileName, uint dwDesiredAccess, uint dwShareMode, IntPtr lpSecurityAttributes,
        uint dwCreationDisposition, uint dwFlagsAndAttributes, IntPtr hTemplateFile);

    public static List<LockedApp> RunningApps(HashSet<string> exclude)
    {
        exclude = exclude ?? new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var found = new Dictionary<string, LockedApp>(StringComparer.OrdinalIgnoreCase);
        foreach (var proc in GetProcesses())
        {
            if (string.IsNullOrEmpty(proc.Path)) continue;
            if (!proc.Path.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) continue;
            string key = ConfigStore.NormalizePath(proc.Path);
            if (exclude.Contains(key) || found.ContainsKey(key)) continue;
            string name = Path.GetFileName(proc.Path);
            if (ConfigStore.ProtectedNames.Contains(name.ToLowerInvariant())) continue;
            found[key] = new LockedApp { Path = proc.Path, Name = name };
        }
        return found.Values.OrderBy(a => a.Name, StringComparer.OrdinalIgnoreCase).ToList();
    }

    public static HashSet<string> OwnExecutablePaths()
    {
        var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        try
        {
            string exe = Process.GetCurrentProcess().MainModule?.FileName;
            if (string.IsNullOrEmpty(exe)) exe = Assembly.GetEntryAssembly()?.Location;
            if (!string.IsNullOrEmpty(exe)) set.Add(ConfigStore.NormalizePath(exe));
        }
        catch { }
        return set;
    }

    // ---------- Cài đặt registry ----------

    private static void CollectInstallLocations(RegistryKey rootKey, List<string> locs)
    {
        try
        {
            string[] names = rootKey.GetSubKeyNames();
            foreach (string name in names)
            {
                using (var sub = rootKey.OpenSubKey(name))
                {
                    if (sub == null) continue;
                    object v = null;
                    try { v = sub.GetValue("InstallLocation"); } catch { }
                    if (v is string s && !string.IsNullOrEmpty(s)) locs.Add(s);
                }
            }
        }
        catch { }
    }

    private static List<string> RegistryInstallLocations()
    {
        var locs = new List<string>();
        try
        {
            using (var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Uninstall"))
            {
                if (key != null) CollectInstallLocations(key, locs);
            }
        }
        catch { }
        try
        {
            using (var key = Registry.LocalMachine.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Uninstall"))
            {
                if (key != null) CollectInstallLocations(key, locs);
            }
        }
        catch { }
        return locs;
    }

    // ---------- Tất cả ứng dụng đã cài đặt ----------

    public static List<string> InstalledAppPaths()
    {
        var folders = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        string systemRoot = Environment.GetEnvironmentVariable("WINDIR") ?? @"C:\Windows";
        if (!string.IsNullOrEmpty(systemRoot))
        {
            folders.Add(systemRoot);
            folders.Add(Path.Combine(systemRoot, "System32"));
            folders.Add(Path.Combine(systemRoot, "SysWOW64"));
        }
        foreach (string loc in RegistryInstallLocations()) folders.Add(loc);

        var paths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var sw = Stopwatch.StartNew();
        foreach (string folder in folders)
        {
            if (sw.ElapsedMilliseconds > 5000) break;
            if (!Directory.Exists(folder)) continue;
            WalkFolder(folder, paths, ref sw);
        }
        foreach (var proc in GetProcesses())
        {
            if (!string.IsNullOrEmpty(proc.Path) && proc.Path.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
                paths.Add(proc.Path);
        }
        return paths.OrderBy(p => p, StringComparer.OrdinalIgnoreCase).ToList();
    }

    private static void WalkFolder(string folder, HashSet<string> paths, ref Stopwatch sw)
    {
        var stack = new Stack<string>();
        stack.Push(folder);
        while (stack.Count > 0)
        {
            if (sw.ElapsedMilliseconds > 5000) return;
            string dir = stack.Pop();
            string[] files;
            try { files = Directory.GetFiles(dir); }
            catch { continue; }
            foreach (string f in files)
            {
                if (f.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) paths.Add(f);
            }
            try
            {
                foreach (string d in Directory.GetDirectories(dir)) stack.Push(d);
            }
            catch { }
        }
    }
}
