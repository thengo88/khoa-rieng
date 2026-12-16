using System;
using System.Runtime.InteropServices;

namespace LockWin;

// Nhận biết app đang chạy dạng đóng gói MSIX (Microsoft Store) hay bản chạy trực tiếp.
public static class AppEnv
{
    private const int APPMODEL_ERROR_NO_PACKAGE = 15700;

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetCurrentPackageFullName(ref int packageFullNameLength, System.Text.StringBuilder packageFullName);

    private static bool? _packaged;

    public static bool IsPackaged
    {
        get
        {
            if (_packaged.HasValue) return _packaged.Value;
            bool result = false;
            try
            {
                int length = 0;
                int rc = GetCurrentPackageFullName(ref length, null);
                result = rc != APPMODEL_ERROR_NO_PACKAGE;
            }
            catch { result = false; }
            _packaged = result;
            return result;
        }
    }
}
