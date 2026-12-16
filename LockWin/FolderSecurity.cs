using System;
using System.Collections.Generic;
using System.IO;
using System.Security.AccessControl;
using System.Security.Principal;

namespace LockWin;

// Khóa truy cập thư mục bằng NTFS ACL: chặn xem/mở/mở tệp bên trong cho tới khi khôi phục ACL.
// Chỉ áp dụng khi thư mục thuộc sở hữu của người dùng hiện tại (để luôn khôi phục được).
public static class FolderSecurity
{
    private static readonly FileSystemRights DenyRights = FileSystemRights.FullControl;
    private static readonly InheritanceFlags Inherit =
        InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit;

    private static SecurityIdentifier CurrentUser
    {
        get
        {
            try
            {
                using (WindowsIdentity id = WindowsIdentity.GetCurrent())
                    return id?.User;
            }
            catch { return null; }
        }
    }

    private static bool HasDenyFullControl(DirectorySecurity sec, SecurityIdentifier sid)
    {
        foreach (FileSystemAccessRule rule in sec.GetAccessRules(true, true, typeof(SecurityIdentifier)))
        {
            if (rule.AccessControlType == AccessControlType.Deny &&
                rule.IdentityReference is SecurityIdentifier rsid &&
                rsid.Equals(sid) &&
                (rule.FileSystemRights & FileSystemRights.FullControl) == FileSystemRights.FullControl)
                return true;
        }
        return false;
    }

    public static bool IsLocked(string path)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(path) || !Directory.Exists(path)) return false;
            SecurityIdentifier sid = CurrentUser;
            if (sid == null) return false;
            var sec = new DirectoryInfo(path).GetAccessControl(AccessControlSections.Access);
            return HasDenyFullControl(sec, sid);
        }
        catch { return false; }
    }

    // Khóa thư mục. `originalSddl` nên là SDDL gốc đã lưu; nếu trống sẽ tự chụp lại.
    // `capturedSddl` trả về SDDL gốc để lưu vào config.
    public static bool TryLock(string path, string originalSddl, out string capturedSddl)
    {
        capturedSddl = originalSddl ?? "";
        try
        {
            if (string.IsNullOrWhiteSpace(path) || !Directory.Exists(path)) return false;
            SecurityIdentifier sid = CurrentUser;
            if (sid == null) return false;

            var di = new DirectoryInfo(path);
            DirectorySecurity sec = di.GetAccessControl(AccessControlSections.Access | AccessControlSections.Owner);
            if (HasDenyFullControl(sec, sid)) return true;

            // Chỉ khóa thư mục do chính người dùng sở hữu: chủ sở hữu luôn giữ được
            // quyền đọc/ghi DACL để khôi phục, kể cả khi đã bị deny toàn bộ.
            SecurityIdentifier owner = sec.GetOwner(typeof(SecurityIdentifier)) as SecurityIdentifier;
            if (owner == null || !owner.Equals(sid)) return false;

            if (string.IsNullOrEmpty(capturedSddl))
                capturedSddl = sec.GetSecurityDescriptorSddlForm(AccessControlSections.Access);

            var rule = new FileSystemAccessRule(sid, DenyRights, Inherit,
                PropagationFlags.None, AccessControlType.Deny);
            sec.AddAccessRule(rule);
            di.SetAccessControl(sec);
            return true;
        }
        catch
        {
            capturedSddl = originalSddl ?? "";
            return false;
        }
    }

    // Mở khóa thư mục: khôi phục SDDL gốc, hoặc gỡ ACE deny của người dùng hiện tại.
    public static bool TryUnlock(string path, string originalSddl)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(path) || !Directory.Exists(path)) return true;
            var di = new DirectoryInfo(path);
            DirectorySecurity sec = di.GetAccessControl(AccessControlSections.Access);

            if (!string.IsNullOrEmpty(originalSddl))
            {
                sec.SetSecurityDescriptorSddlForm(originalSddl, AccessControlSections.Access);
                di.SetAccessControl(sec);
                return true;
            }

            SecurityIdentifier sid = CurrentUser;
            if (sid == null) return false;

            bool removed = false;
            var explicitRules = sec.GetAccessRules(true, false, typeof(SecurityIdentifier));
            foreach (FileSystemAccessRule rule in explicitRules)
            {
                if (rule.AccessControlType == AccessControlType.Deny &&
                    rule.IdentityReference is SecurityIdentifier rsid &&
                    rsid.Equals(sid) &&
                    (rule.FileSystemRights & FileSystemRights.FullControl) == FileSystemRights.FullControl)
                {
                    sec.RemoveAccessRuleSpecific(rule);
                    removed = true;
                }
            }
            if (removed) di.SetAccessControl(sec);
            return true;
        }
        catch { return false; }
    }

    // Chuẩn bị khi khởi động: khóa hoặc mở khóa toàn bộ thư mục theo cấu hình.
    // Trả về true nếu config đã thay đổi (cần lưu lại).
    public static bool Prepare(Config cfg)
    {
        if (cfg?.Locked == null) return false;
        bool changed = false;
        foreach (LockedApp entry in cfg.Locked)
        {
            if (entry == null || ConfigStore.KindOf(entry) != LockKind.Folder) continue;
            if (string.IsNullOrWhiteSpace(entry.Path)) continue;
            entry.AclSddl = entry.AclSddl ?? "";

            if (cfg.Protection)
            {
                if (FolderSecurity.TryLock(entry.Path, entry.AclSddl, out string captured))
                {
                    if (string.IsNullOrEmpty(entry.AclSddl) && !string.IsNullOrEmpty(captured))
                    {
                        entry.AclSddl = captured;
                        changed = true;
                    }
                }
            }
            else
            {
                if (!string.IsNullOrEmpty(entry.AclSddl))
                {
                    if (FolderSecurity.TryUnlock(entry.Path, entry.AclSddl))
                    {
                        entry.AclSddl = "";
                        changed = true;
                    }
                }
                else if (FolderSecurity.IsLocked(entry.Path) && FolderSecurity.TryUnlock(entry.Path, ""))
                {
                    // Đã mở khóa thư mục bị khóa trước đó nhưng chưa kịp lưu SDDL.
                }
            }
        }
        return changed;
    }

    // Mở khóa toàn bộ thư mục trong config (dùng cho lệnh khôi phục khẩn cấp).
    public static int UnlockAll(Config cfg)
    {
        int count = 0;
        if (cfg?.Locked == null) return 0;
        foreach (LockedApp entry in cfg.Locked)
        {
            if (entry == null || ConfigStore.KindOf(entry) != LockKind.Folder) continue;
            if (string.IsNullOrWhiteSpace(entry.Path)) continue;
            if (FolderSecurity.TryUnlock(entry.Path, entry.AclSddl)) count++;
            entry.AclSddl = "";
        }
        return count;
    }
}
