using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;

namespace LockWin;

public class GuardEvent
{
    public string Kind; // "blocked" hoặc "relocked"
    public string Path;
    public string Name;
    public int Pid;
}

public class Guard
{
    private class AllowedState
    {
        public DateTimeOffset since;
        public DateTimeOffset lastSeen;
        public bool seen;
        public bool longGrace;
    }

    public event Action<GuardEvent> Events;

    readonly Func<Config> _getConfig;
    readonly Action<GuardEvent> _onEvent;
    readonly TimeSpan _interval;
    readonly object _lock = new object();
    readonly Dictionary<string, AllowedState> _allowed = new Dictionary<string, AllowedState>(StringComparer.OrdinalIgnoreCase);
    readonly HashSet<string> _ownPaths;
    readonly int _ownPid;
    readonly TimeSpan _relockDelay = TimeSpan.FromSeconds(3.0);
    readonly TimeSpan _launchGrace = TimeSpan.FromSeconds(25.0);
    readonly TimeSpan _folderUnlockGrace = TimeSpan.FromSeconds(10.0);
    readonly TimeSpan _blockDelay = TimeSpan.FromSeconds(1.5);
    readonly object _blockLock = new object();
    readonly Dictionary<string, DateTimeOffset> _lastBlockEmit = new Dictionary<string, DateTimeOffset>(StringComparer.OrdinalIgnoreCase);
    readonly ManualResetEventSlim _stop = new ManualResetEventSlim(false);

    // Giữ khóa độc quyền cho tệp.
    readonly Dictionary<string, FileStream> _fileLocks = new Dictionary<string, FileStream>(StringComparer.OrdinalIgnoreCase);
    readonly Dictionary<string, DateTimeOffset> _fileUnlocked = new Dictionary<string, DateTimeOffset>(StringComparer.OrdinalIgnoreCase);
    readonly TimeSpan _fileReLockDelay = TimeSpan.FromSeconds(15.0);

    // Thư mục được khóa bằng NTFS ACL.
    readonly HashSet<string> _aclLocked = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    readonly Dictionary<string, string> _aclOriginals = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
    readonly TimeSpan _folderSecurityInterval = TimeSpan.FromSeconds(2.0);
    DateTimeOffset _nextFolderSecurity = DateTimeOffset.MinValue;

    readonly TimeSpan _folderScanInterval = TimeSpan.FromMilliseconds(1500);
    DateTimeOffset _nextFolderScan = DateTimeOffset.MinValue;

    public Guard(Func<Config> getConfig, Action<GuardEvent> onEvent, TimeSpan? interval = null)
    {
        _getConfig = getConfig ?? (() => new Config());
        _onEvent = onEvent ?? (e => { });
        _interval = interval ?? TimeSpan.FromMilliseconds(350);
        _ownPid = Process.GetCurrentProcess().Id;
        _ownPaths = WinProcess.OwnExecutablePaths();
    }

    public void Start()
    {
        var t = new Thread(RunLoop) { IsBackground = true, Name = "KhoaRiengGuard" };
        t.Start();
    }

    public void Stop()
    {
        _stop.Set();
    }

    // Cho phép tạm thời (ví dụ sau khi nhập đúng mã để mở khóa ứng dụng/tệp/thư mục).
    public void Allow(string path)
    {
        string key = ConfigStore.NormalizePath(path);
        if (string.IsNullOrEmpty(key)) return;

        Config cfg = null;
        try { cfg = _getConfig(); } catch { }

        LockedApp entry = cfg != null ? ConfigStore.FindLocked(cfg, key) : null;
        if (entry == null && cfg?.Locked != null)
        {
            // Tệp .exe bị chặn vì nằm trong thư mục khóa -> cho phép cả thư mục gốc.
            foreach (var a in cfg.Locked)
            {
                if (ConfigStore.KindOf(a) != LockKind.Folder) continue;
                if (ConfigStore.IsPathInside(a.Path, key))
                {
                    key = ConfigStore.NormalizePath(a.Path);
                    entry = a;
                    break;
                }
            }
        }

        string kind = ConfigStore.KindOf(entry);
        if (kind == LockKind.File && !ConfigStore.IsExecutable(key))
        {
            // Tệp bị giữ khóa độc quyền: đánh dấu trước rồi mới nhả handle để tránh
            // luồng guard khóa lại ngay trước khi chương trình kịp mở tệp.
            lock (_lock) _fileUnlocked[key] = DateTimeOffset.UtcNow;
            ReleaseFileLock(key);
            return;
        }

        // Đánh dấu được phép trước để guard không khóa lại ACL trong lúc đang mở.
        lock (_lock)
        {
            _allowed[key] = new AllowedState
            {
                since = DateTimeOffset.UtcNow,
                lastSeen = DateTimeOffset.UtcNow,
                seen = false,
                longGrace = kind == LockKind.Folder
            };
        }

        if (kind == LockKind.Folder)
        {
            string original = entry != null && !string.IsNullOrEmpty(entry.AclSddl)
                ? entry.AclSddl
                : (_aclOriginals.TryGetValue(key, out string saved) ? saved : "");
            if (FolderSecurity.TryUnlock(key, original))
            {
                lock (_lock) _aclLocked.Remove(key);
            }
        }
    }

    public void Revoke(string path)
    {
        string key = ConfigStore.NormalizePath(path);
        Config cfg = null;
        try { cfg = _getConfig(); } catch { }
        LockedApp entry = cfg != null ? ConfigStore.FindLocked(cfg, key) : null;
        bool folder = ConfigStore.KindOf(entry) == LockKind.Folder;

        lock (_lock)
        {
            _allowed.Remove(key);
            _fileUnlocked.Remove(key);
        }
        ReleaseFileLock(key);

        if (folder || _aclLocked.Contains(key))
        {
            string original = entry != null && !string.IsNullOrEmpty(entry.AclSddl)
                ? entry.AclSddl
                : (_aclOriginals.TryGetValue(key, out string saved) ? saved : "");
            if (FolderSecurity.TryUnlock(key, original))
            {
                lock (_lock) _aclLocked.Remove(key);
            }
        }
    }

    public bool IsAllowed(string path)
    {
        string key = ConfigStore.NormalizePath(path);
        lock (_lock) return _allowed.ContainsKey(key) || _fileUnlocked.ContainsKey(key);
    }

    public HashSet<string> AllowedPaths()
    {
        lock (_lock)
        {
            var set = new HashSet<string>(_allowed.Keys, StringComparer.OrdinalIgnoreCase);
            foreach (string k in _fileUnlocked.Keys) set.Add(k);
            return set;
        }
    }

    // ---------------- Cơ chế ----------------

    void Fire(GuardEvent e)
    {
        Events?.Invoke(e);
        _onEvent(e);
    }

    void RunLoop()
    {
        while (!_stop.Wait(_interval))
        {
            try { ScanOnce(); } catch { }
        }
    }

    void ScanOnce()
    {
        Config cfg;
        try { cfg = _getConfig(); }
        catch { return; }
        if (cfg == null || !cfg.Protection)
        {
            lock (_lock) _allowed.Clear();
            ReleaseAllLocks();
            RestoreAllFolderAcls(cfg);
            return;
        }

        var appPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var folders = new List<string>();
        var folderSet = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var folderEntries = new Dictionary<string, LockedApp>(StringComparer.OrdinalIgnoreCase);
        var filePaths = new List<string>();
        string configPath = ConfigStore.NormalizePath(ConfigStore.ConfigPath);

        foreach (LockedApp entry in cfg.Locked ?? new List<LockedApp>())
        {
            if (entry == null || string.IsNullOrWhiteSpace(entry.Path)) continue;
            string key = ConfigStore.NormalizePath(entry.Path);
            if (string.IsNullOrEmpty(key)) continue;
            if (key.Equals(configPath, StringComparison.OrdinalIgnoreCase)) continue;
            if (_ownPaths.Contains(key)) continue;

            string kind = ConfigStore.KindOf(entry);
            if (kind == LockKind.Folder)
            {
                // Không tự khóa thư mục chứa LockWin, chứa config hoặc chính thư mục dữ liệu.
                if (_ownPaths.Any(p => ConfigStore.IsPathInside(key, p))) continue;
                if (ConfigStore.IsPathInside(key, configPath)) continue;
                if (ConfigStore.IsPathInside(key, ConfigStore.DataDir)) continue;
                if (ConfigStore.IsPathInside(ConfigStore.DataDir, key)) continue;
                folders.Add(key);
                folderSet.Add(key);
                folderEntries[key] = entry;
            }
            else if (kind == LockKind.File && !ConfigStore.IsExecutable(key))
            {
                filePaths.Add(key);
            }
            else
            {
                appPaths.Add(key);
            }
        }

        SyncFolderSecurity(folders, folderSet, folderEntries, cfg);

        // Tệp nằm trong thư mục đang khóa ACL thì không cần giữ khóa riêng.
        if (_aclLocked.Count > 0 && filePaths.Count > 0)
        {
            filePaths.RemoveAll(fp =>
            {
                lock (_lock)
                {
                    return _aclLocked.Any(f => ConfigStore.IsPathInside(f, fp));
                }
            });
        }

        SyncFileLocks(filePaths);

        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        DateTimeOffset now = DateTimeOffset.UtcNow;

        // ---- Chặn đúng đường dẫn .exe ----
        if (appPaths.Count > 0)
        {
            var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (string k in appPaths)
            {
                string n = Path.GetFileName(k);
                if (!string.IsNullOrEmpty(n)) names.Add(n);
            }

            foreach (var proc in WinProcess.GetProcessesByExNames(names))
            {
                if (string.IsNullOrEmpty(proc.Path)) continue;
                string key = ConfigStore.NormalizePath(proc.Path);
                if (!appPaths.Contains(key)) continue;
                seen.Add(key);

                if (proc.Pid == _ownPid || _ownPaths.Contains(key)) continue;

                lock (_lock)
                {
                    if (_allowed.TryGetValue(key, out var st))
                    {
                        st.lastSeen = now;
                        st.seen = true;
                        continue;
                    }
                }

                if (WinProcess.Terminate(proc.Pid))
                {
                    EmitBlocked(key, proc.Path, Path.GetFileName(proc.Path), proc.Pid);
                }
            }
        }

        // ---- Chặn mọi .exe nằm trong thư mục bị khóa ----
        if (folders.Count > 0 && now >= _nextFolderScan)
        {
            _nextFolderScan = now + _folderScanInterval;
            foreach (var proc in WinProcess.GetExecutableProcesses())
            {
                if (string.IsNullOrEmpty(proc.Path)) continue;
                if (proc.Pid == _ownPid) continue;
                string key = ConfigStore.NormalizePath(proc.Path);
                if (_ownPaths.Contains(key)) continue;
                string name = Path.GetFileName(key);
                if (ConfigStore.ProtectedNames.Contains(name.ToLowerInvariant())) continue;

                string root = null;
                foreach (string folder in folders)
                {
                    if (ConfigStore.IsPathInside(folder, key)) { root = folder; break; }
                }
                if (root == null) continue;
                seen.Add(root);
                seen.Add(key);

                lock (_lock)
                {
                    bool allowed = _allowed.ContainsKey(root);
                    if (_allowed.TryGetValue(key, out var exact))
                    {
                        exact.lastSeen = now;
                        exact.seen = true;
                        allowed = true;
                    }
                    if (_allowed.TryGetValue(root, out var st))
                    {
                        st.lastSeen = now;
                        st.seen = true;
                    }
                    if (allowed) continue;
                }

                if (WinProcess.Terminate(proc.Pid))
                {
                    EmitBlocked(key, proc.Path, name, proc.Pid);
                }
            }
        }

        CleanupAllowed(seen, now, cfg);
    }

    // ---------------- Khóa tệp / thư mục ----------------

    void SyncFileLocks(List<string> filePaths)
    {
        var wanted = new HashSet<string>(filePaths, StringComparer.OrdinalIgnoreCase);

        List<string> release = null;
        lock (_lock)
        {
            foreach (string key in _fileLocks.Keys)
            {
                if (!wanted.Contains(key)) (release ??= new List<string>()).Add(key);
            }
            foreach (string key in _fileUnlocked.Keys.ToList())
            {
                if (!wanted.Contains(key)) _fileUnlocked.Remove(key);
            }
        }
        if (release != null)
        {
            foreach (string key in release) ReleaseFileLock(key);
        }

        foreach (string path in wanted)
        {
            bool locked;
            bool unlocked;
            DateTimeOffset since = default;
            lock (_lock)
            {
                locked = _fileLocks.ContainsKey(path);
                unlocked = _fileUnlocked.TryGetValue(path, out since);
            }
            if (locked) continue;

            if (unlocked)
            {
                // Chừa thời gian cho chương trình vừa mở tệp kịp khởi động.
                if ((DateTimeOffset.UtcNow - since) < _fileReLockDelay) continue;
            }

            if (!TryLockFile(path)) continue;

            bool becameRelocked;
            lock (_lock)
            {
                if (_fileUnlocked.TryGetValue(path, out var s2) &&
                    (DateTimeOffset.UtcNow - s2) < _fileReLockDelay)
                {
                    // Người dùng vừa mở khóa trong lúc ta đang khóa -> nhả ra.
                    becameRelocked = false;
                }
                else
                {
                    becameRelocked = _fileUnlocked.Remove(path);
                }
            }
            if (!becameRelocked)
            {
                // Kiểm tra lại lần nữa để tránh tranh chấp với thao tác mở khóa.
                bool isUnlocked;
                lock (_lock) isUnlocked = _fileUnlocked.ContainsKey(path);
                if (isUnlocked) ReleaseFileLock(path);
                continue;
            }

            Fire(new GuardEvent { Kind = "relocked", Path = path, Name = Path.GetFileName(path) });
        }
    }

    bool TryLockFile(string path)
    {
        try
        {
            if (!File.Exists(path)) return false;
            FileStream fs;
            try
            {
                fs = new FileStream(path, FileMode.Open, FileAccess.ReadWrite,
                    FileShare.None, 4096, FileOptions.None);
            }
            catch (UnauthorizedAccessException)
            {
                try
                {
                    fs = new FileStream(path, FileMode.Open, FileAccess.Read,
                        FileShare.None, 4096, FileOptions.None);
                }
                catch { return false; }
            }
            catch (IOException) { return false; }

            lock (_lock)
            {
                if (_fileLocks.ContainsKey(path))
                {
                    try { fs.Dispose(); } catch { }
                    return true;
                }
                _fileLocks[path] = fs;
            }
            return true;
        }
        catch { return false; }
    }

    void ReleaseFileLock(string key)
    {
        FileStream fs = null;
        lock (_lock)
        {
            if (_fileLocks.TryGetValue(key, out fs)) _fileLocks.Remove(key);
        }
        try { fs?.Dispose(); } catch { }
    }

    void SyncFolderSecurity(List<string> folders, HashSet<string> folderSet,
        Dictionary<string, LockedApp> entries, Config cfg)
    {
        DateTimeOffset now = DateTimeOffset.UtcNow;
        if (now < _nextFolderSecurity) return;
        _nextFolderSecurity = now + _folderSecurityInterval;

        // Thư mục không còn trong danh sách -> khôi phục ACL.
        List<string> removed = null;
        lock (_lock)
        {
            foreach (string key in _aclLocked)
            {
                if (!folderSet.Contains(key)) (removed ??= new List<string>()).Add(key);
            }
        }
        if (removed != null)
        {
            foreach (string key in removed) RestoreFolderAcl(key);
        }

        bool saveNeeded = false;
        foreach (string folder in folders)
        {
            bool allowed;
            lock (_lock) allowed = _allowed.ContainsKey(folder);
            if (allowed) continue;

            entries.TryGetValue(folder, out LockedApp entry);
            string original = entry != null ? entry.AclSddl ?? "" : "";
            if (FolderSecurity.TryLock(folder, original, out string captured))
            {
                lock (_lock)
                {
                    _aclLocked.Add(folder);
                    if (!string.IsNullOrEmpty(original)) _aclOriginals[folder] = original;
                    else if (!string.IsNullOrEmpty(captured)) _aclOriginals[folder] = captured;
                }

                if (entry != null && string.IsNullOrEmpty(entry.AclSddl) && !string.IsNullOrEmpty(captured))
                {
                    entry.AclSddl = captured;
                    saveNeeded = true;
                }
            }
            else
            {
                lock (_lock) _aclLocked.Remove(folder);
            }
        }

        if (saveNeeded)
        {
            try { ConfigStore.Save(cfg); } catch { }
        }
    }

    bool RestoreFolderAcl(string key)
    {
        string original = _aclOriginals.TryGetValue(key, out string saved) ? saved : "";
        if (!FolderSecurity.TryUnlock(key, original)) return false;
        lock (_lock)
        {
            _aclLocked.Remove(key);
            _aclOriginals.Remove(key);
        }
        return true;
    }

    void RestoreAllFolderAcls(Config cfg)
    {
        bool changed = false;
        List<string> keys = null;
        lock (_lock) keys = _aclLocked.ToList();

        if (cfg?.Locked != null)
        {
            foreach (LockedApp entry in cfg.Locked)
            {
                if (entry == null || ConfigStore.KindOf(entry) != LockKind.Folder) continue;
                if (string.IsNullOrWhiteSpace(entry.Path)) continue;
                string key = ConfigStore.NormalizePath(entry.Path);
                if (!string.IsNullOrEmpty(entry.AclSddl))
                {
                    (keys ??= new List<string>()).Add(key);
                }
            }
        }

        if (keys == null) return;
        var unique = new HashSet<string>(keys, StringComparer.OrdinalIgnoreCase);
        foreach (string key in unique)
        {
            LockedApp entry = null;
            if (cfg?.Locked != null)
            {
                foreach (LockedApp a in cfg.Locked)
                {
                    if (a != null && ConfigStore.KindOf(a) == LockKind.Folder &&
                        string.Equals(ConfigStore.NormalizePath(a.Path), key, StringComparison.OrdinalIgnoreCase))
                    {
                        entry = a;
                        break;
                    }
                }
            }

            string original = entry != null && !string.IsNullOrEmpty(entry.AclSddl)
                ? entry.AclSddl
                : (_aclOriginals.TryGetValue(key, out string saved) ? saved : "");

            if (FolderSecurity.TryUnlock(key, original))
            {
                lock (_lock)
                {
                    _aclLocked.Remove(key);
                    _aclOriginals.Remove(key);
                }
                if (entry != null && !string.IsNullOrEmpty(entry.AclSddl))
                {
                    entry.AclSddl = "";
                    changed = true;
                }
            }
        }

        if (changed)
        {
            try { ConfigStore.Save(cfg); } catch { }
        }
    }

    void ReleaseAllLocks()
    {
        List<string> files;
        lock (_lock)
        {
            files = _fileLocks.Keys.ToList();
            _fileUnlocked.Clear();
        }
        foreach (string key in files) ReleaseFileLock(key);
    }

    // ---------------- Dọn trạng thái cho phép ----------------

    void CleanupAllowed(HashSet<string> seen, DateTimeOffset now, Config cfg)
    {
        int folderSeconds = 10;
        try { if (cfg != null && cfg.FolderUnlockSeconds >= 0) folderSeconds = cfg.FolderUnlockSeconds; } catch { }

        List<string> expired = null;
        lock (_lock)
        {
            foreach (var kv in _allowed)
            {
                if (seen.Contains(kv.Key)) continue;
                var st = kv.Value;
                bool remove = false;
                if (st.seen)
                {
                    if ((now - st.lastSeen) > _relockDelay) remove = true;
                }
                else
                {
                    if (st.longGrace)
                    {
                        // 0 = không tự khóa lại theo thời gian.
                        if (folderSeconds > 0 && (now - st.since) > TimeSpan.FromSeconds(folderSeconds))
                            remove = true;
                    }
                    else
                    {
                        if ((now - st.since) > _launchGrace) remove = true;
                    }
                }
                if (remove) { (expired ??= new List<string>()).Add(kv.Key); }
            }
            if (expired != null)
            {
                foreach (var k in expired) _allowed.Remove(k);
            }
        }
        if (expired != null)
        {
            foreach (var k in expired)
            {
                Fire(new GuardEvent { Kind = "relocked", Path = k, Name = Path.GetFileName(k) });
            }
        }
    }

    void EmitBlocked(string key, string path, string name, int pid)
    {
        DateTimeOffset now = DateTimeOffset.UtcNow;
        lock (_blockLock)
        {
            if (_lastBlockEmit.TryGetValue(key, out var last) && (now - last) < _blockDelay) return;
            _lastBlockEmit[key] = now;
        }
        Fire(new GuardEvent { Kind = "blocked", Path = path, Name = name, Pid = pid });
    }
}
