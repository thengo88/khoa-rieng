using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace LockWin;

// ---------- Model dữ liệu ----------

// Loại mục được khóa: ứng dụng (.exe), tệp bất kỳ hoặc thư mục.
public static class LockKind
{
    public const string App = "app";
    public const string File = "file";
    public const string Folder = "folder";

    public static string Normalize(string kind)
    {
        string k = (kind ?? "").Trim().ToLowerInvariant();
        if (k == Folder) return Folder;
        if (k == File) return File;
        return App;
    }

    public static string Label(string kind)
    {
        string k = Normalize(kind);
        if (k == Folder) return "Thư mục";
        if (k == File) return "Tệp";
        return "Ứng dụng";
    }
}

public class LockedApp
{
    public string Path { get; set; } = "";
    public string Name { get; set; } = "";
    public string Added { get; set; } = "";
    public string Kind { get; set; } = "";
    // SDDL gốc của thư mục trước khi khóa ACL (để khôi phục khi mở khóa).
    public string AclSddl { get; set; } = "";
}

public class PasswordRecord
{
    public string Algorithm { get; set; } = "pbkdf2_sha256";
    public int Iterations { get; set; } = 240000;
    public string Salt { get; set; } = "";
    public string Hash { get; set; } = "";
}

public class Config
{
    public int Version { get; set; } = 1;
    public PasswordRecord Password { get; set; }
    public List<LockedApp> Locked { get; set; } = new List<LockedApp>();
    public bool Protection { get; set; } = true;
    public bool StartWithWindows { get; set; } = true;
    public bool RequireCodeEachUnlock { get; set; } = true;
    public bool PromptOnBlock { get; set; } = true;
    public bool AutoLockEnabled { get; set; } = true;
    // Số giây tự khóa lại thư mục sau khi mở. 0 = không tự khóa theo thời gian.
    public int FolderUnlockSeconds { get; set; } = 10;
}

// ---------- Store cấu hình ----------

public static class ConfigStore
{
    public const string ConfigFileName = "config.json";
    private static readonly JsonSerializerOptions _jsonOptions = new JsonSerializerOptions
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true,
        // Giữ tương thích với config.json của bản Python (snake_case).
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower
    };

    public static string DataDir
    {
        get
        {
            string overrideDir = Environment.GetEnvironmentVariable("LOCKWIN_DATA_DIR");
            if (!string.IsNullOrEmpty(overrideDir)) return overrideDir;
            string baseDir = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
            if (string.IsNullOrEmpty(baseDir)) baseDir = Path.Combine(Path.GetTempPath());
            return Path.Combine(baseDir, "LockWin");
        }
    }

    public static string ConfigPath => Path.Combine(DataDir, ConfigFileName);

    // Raw model để có thể merge default khi thiếu key.
    private class ConfigRaw
    {
        public int Version { get; set; } = 1;
        public PasswordRecord Password { get; set; }
        public List<LockedApp> Locked { get; set; }
        public bool? Protection { get; set; }
        public bool? StartWithWindows { get; set; }
        public bool? RequireCodeEachUnlock { get; set; }
        public bool? PromptOnBlock { get; set; }
        public bool? AutoLockEnabled { get; set; }
        public int? FolderUnlockSeconds { get; set; }
    }

    public static Config Load()
    {
        var cfg = new Config();
        try
        {
            if (!File.Exists(ConfigPath)) return cfg;
            string text = File.ReadAllText(ConfigPath);
            var raw = JsonSerializer.Deserialize<ConfigRaw>(text, _jsonOptions);
            if (raw == null) return cfg;
            cfg.Version = raw.Version > 0 ? raw.Version : 1;
            cfg.Password = raw.Password;
            cfg.Locked = raw.Locked ?? new List<LockedApp>();
            if (raw.Protection.HasValue) cfg.Protection = raw.Protection.Value;
            if (raw.StartWithWindows.HasValue) cfg.StartWithWindows = raw.StartWithWindows.Value;
            if (raw.RequireCodeEachUnlock.HasValue) cfg.RequireCodeEachUnlock = raw.RequireCodeEachUnlock.Value;
            if (raw.PromptOnBlock.HasValue) cfg.PromptOnBlock = raw.PromptOnBlock.Value;
            if (raw.AutoLockEnabled.HasValue) cfg.AutoLockEnabled = raw.AutoLockEnabled.Value;
            if (raw.FolderUnlockSeconds.HasValue && raw.FolderUnlockSeconds.Value >= 0) cfg.FolderUnlockSeconds = raw.FolderUnlockSeconds.Value;
        }
        catch
        {
            // bỏ qua file hỏng, dùng mặc định
        }
        cfg.Locked = CleanLocked(cfg.Locked);
        return cfg;
    }

    public static void Save(Config cfg)
    {
        try
        {
            Directory.CreateDirectory(DataDir);
            string tmp = Path.Combine(DataDir, "config.tmp." + Guid.NewGuid().ToString("N"));
            File.WriteAllText(tmp, JsonSerializer.Serialize(cfg, _jsonOptions));
            File.Move(tmp, ConfigPath, true);
        }
        catch (Exception)
        {
            // ghi thất bại thì bỏ qua
        }
    }

    // ---------- Path ----------

    public static string NormalizePath(string path)
    {
        if (string.IsNullOrWhiteSpace(path)) return "";
        string p = path.Trim().Trim('"');
        if (p.StartsWith("~"))
        {
            string home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            if (!string.IsNullOrEmpty(home)) p = Path.Combine(home, p.Substring(1));
        }
        try { return Path.GetFullPath(p); }
        catch { return p; }
    }

    // ---------- Mật khẩu ----------

    public const int Iterations = 240000;

    public static PasswordRecord CreatePassword(string password)
    {
        byte[] salt = new byte[16];
        RandomNumberGenerator.Fill(salt);
        byte[] hash = Rfc2898DeriveBytes.Pbkdf2(
            Encoding.UTF8.GetBytes(password), salt, Iterations, HashAlgorithmName.SHA256, 32);
        return new PasswordRecord
        {
            Algorithm = "pbkdf2_sha256",
            Iterations = Iterations,
            Salt = Convert.ToBase64String(salt),
            Hash = Convert.ToBase64String(hash)
        };
    }

    public static bool VerifyPassword(string password, PasswordRecord record)
    {
        if (record == null || string.IsNullOrEmpty(password)) return false;
        try
        {
            byte[] salt = Convert.FromBase64String(record.Salt);
            byte[] expected = Convert.FromBase64String(record.Hash);
            byte[] actual = Rfc2898DeriveBytes.Pbkdf2(
                Encoding.UTF8.GetBytes(password), salt, record.Iterations, HashAlgorithmName.SHA256, expected.Length);
            return CryptographicOperations.FixedTimeEquals(actual, expected);
        }
        catch
        {
            return false;
        }
    }

    // ---------- Tên hệ thống ----------

    public static readonly HashSet<string> ProtectedNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        "system", "system idle process", "registry", "smss.exe", "csrss.exe", "wininit.exe",
        "winlogon.exe", "services.exe", "lsass.exe", "lsaiso.exe", "svchost.exe", "explorer.exe",
        "dwm.exe", "fontdrvhost.exe", "ctfmon.exe", "sihost.exe", "taskhostw.exe", "runtimebroker.exe",
        "shellexperiencehost.exe", "startmenuexperiencehost.exe", "searchhost.exe", "searchapp.exe",
        "textinputhost.exe", "audiodg.exe", "conhost.exe", "msdtc.exe", "securityhealthservice.exe",
        "securityhealthsystray.exe", "wmiprvse.exe", "dllhost.exe", "spoolsv.exe"
    };

    public static readonly HashSet<string> CautionNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        "cmd.exe", "powershell.exe", "pwsh.exe", "regedit.exe", "taskmgr.exe", "mmc.exe",
        "control.exe", "msconfig.exe"
    };

    // ---------- Danh sách khóa ----------

    public static string KindOf(LockedApp a)
    {
        return a == null ? LockKind.App : LockKind.Normalize(a.Kind);
    }

    public static bool IsExecutable(string path)
    {
        return !string.IsNullOrEmpty(path) && path.EndsWith(".exe", StringComparison.OrdinalIgnoreCase);
    }

    // Trả về true nếu `path` nằm trong `folder` (hoặc chính là `folder`).
    public static bool IsPathInside(string folder, string path)
    {
        string f = NormalizePath(folder).TrimEnd('\\', '/');
        string p = NormalizePath(path);
        if (string.IsNullOrEmpty(f) || string.IsNullOrEmpty(p)) return false;
        if (p.Equals(f, StringComparison.OrdinalIgnoreCase)) return true;
        return p.StartsWith(f + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)
            || p.StartsWith(f + Path.AltDirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);
    }

    public static HashSet<string> LockedPathSet(Config cfg)
    {
        var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (cfg?.Locked == null) return set;
        foreach (var a in cfg.Locked)
        {
            if (string.IsNullOrEmpty(a?.Path)) continue;
            set.Add(NormalizePath(a.Path));
        }
        return set;
    }

    public static LockedApp AddLocked(Config cfg, string path, string kind = LockKind.App)
    {
        string key = NormalizePath(path);
        if (string.IsNullOrEmpty(key)) return null;
        foreach (var item in cfg.Locked)
        {
            if (NormalizePath(item.Path) == key) return null;
        }
        string full;
        try { full = Path.GetFullPath(key); }
        catch { return null; }

        string name = Path.GetFileName(full.TrimEnd('\\', '/'));
        if (string.IsNullOrEmpty(name)) name = full;

        var entry = new LockedApp
        {
            Path = full,
            Name = name,
            Added = DateTime.UtcNow.ToString("O"),
            Kind = LockKind.Normalize(kind)
        };
        cfg.Locked.Add(entry);
        return entry;
    }

    public static bool RemoveLocked(Config cfg, string path)
    {
        string key = NormalizePath(path);
        bool changed = false;
        var keep = new List<LockedApp>();
        foreach (var item in cfg.Locked)
        {
            if (NormalizePath(item.Path) == key) { changed = true; continue; }
            keep.Add(item);
        }
        if (!changed) return false;
        cfg.Locked = keep;
        return true;
    }

    public static LockedApp FindLocked(Config cfg, string path)
    {
        string key = NormalizePath(path);
        foreach (var item in cfg.Locked)
        {
            if (NormalizePath(item.Path) == key) return item;
        }
        return null;
    }

    // ---------- Dọn danh sách ----------

    private static List<LockedApp> CleanLocked(List<LockedApp> items)
    {
        var result = new List<LockedApp>();
        if (items == null) return result;
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var a in items)
        {
            if (a == null || string.IsNullOrWhiteSpace(a.Path)) continue;
            string key = NormalizePath(a.Path);
            if (!seen.Add(key)) continue;
            a.Kind = LockKind.Normalize(a.Kind);
            if (string.IsNullOrEmpty(a.Name)) a.Name = Path.GetFileName(a.Path.TrimEnd('\\', '/'));
            if (string.IsNullOrEmpty(a.Added)) a.Added = DateTime.UtcNow.ToString("O");
            if (a.AclSddl == null) a.AclSddl = "";
            result.Add(a);
        }
        return result;
    }
}
