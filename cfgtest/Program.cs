using System;
using System.IO;
using LockWin;

class Program
{
    static int Main()
    {
        try
        {
            var rec = ConfigStore.CreatePassword("secret123");
            bool ok1 = ConfigStore.VerifyPassword("secret123", rec);
            bool ok2 = ConfigStore.VerifyPassword("wrong", rec);
            Console.WriteLine("verify correct: " + ok1);
            Console.WriteLine("verify wrong: " + ok2);
            if (!ok1 || ok2) { Console.WriteLine("PASSWORD TEST FAILED"); return 1; }

            // Test lưu/đọc config đúng định dạng snake_case (tương thích bản Python).
            string testDir = Path.Combine(Path.GetTempPath(), "lockwin-cfgtest-" + Guid.NewGuid().ToString("N"));
            Environment.SetEnvironmentVariable("LOCKWIN_DATA_DIR", testDir);
            try
            {
                var c2 = new Config { StartWithWindows = false, PromptOnBlock = false, Protection = false };
                ConfigStore.Save(c2);
                string text = File.ReadAllText(ConfigStore.ConfigPath);
                bool snake = text.Contains("\"start_with_windows\"")
                    && text.Contains("\"prompt_on_block\"")
                    && text.Contains("\"protection\"");
                var c3 = ConfigStore.Load();
                bool reloadOk = !c3.StartWithWindows && !c3.PromptOnBlock && !c3.Protection;
                Console.WriteLine("config snake_case: " + snake);
                Console.WriteLine("config reload: " + reloadOk);
                if (!snake || !reloadOk) { Console.WriteLine("CONFIG FILE TEST FAILED"); return 1; }
            }
            finally
            {
                Environment.SetEnvironmentVariable("LOCKWIN_DATA_DIR", null);
                try { Directory.Delete(testDir, true); } catch { }
            }

            var cfg = new Config();
            var added = ConfigStore.AddLocked(cfg, @"C:\Apps\SomeApp.exe");
            Console.WriteLine("add locked: " + (added != null));
            bool dup = ConfigStore.AddLocked(cfg, @"C:\Apps\SomeApp.exe") == null;
            Console.WriteLine("duplicate rejected: " + dup);
            bool removed = ConfigStore.RemoveLocked(cfg, @"C:\Apps\SomeApp.exe");
            Console.WriteLine("remove: " + removed + ", count=" + cfg.Locked.Count);

            // Test installed app paths
            var paths = WinProcess.InstalledAppPaths();
            Console.WriteLine("installed app count: " + paths.Count);
            int existCount = 0;
            foreach (var p in paths) { if (System.IO.File.Exists(p)) existCount++; }
            Console.WriteLine("existing files: " + existCount);
            foreach (var p in paths.Take(5)) Console.WriteLine("  " + p);

            // Test running apps
            var exclude = new System.Collections.Generic.HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var running = WinProcess.RunningApps(exclude);
            Console.WriteLine("running apps count: " + running.Count);

            // Test own exe paths
            var own = WinProcess.OwnExecutablePaths();
            Console.WriteLine("own exe paths: " + own.Count);

            Console.WriteLine("CONFIG TEST OK");
            return 0;
        }
        catch (Exception ex)
        {
            Console.WriteLine("ERROR: " + ex);
            return 1;
        }
    }
}
