using System;
using System.Windows.Forms;

namespace LockWin;

// Chuyển công việc từ luồng nền (Guard) sang luồng giao diện.
// Tạo cửa sổ/form trên luồng nền mà không có vòng lặp thông điệp sẽ làm cửa sổ đó "treo".
public static class Ui
{
    private static Control _anchor;

    // Phải gọi trên luồng UI (trước Application.Run).
    public static void Init(Control anchor)
    {
        _anchor = anchor;
    }

    public static void Post(Action action)
    {
        if (action == null) return;
        Control anchor = _anchor;
        if (anchor != null)
        {
            try
            {
                if (anchor.IsHandleCreated && !anchor.IsDisposed)
                {
                    anchor.BeginInvoke(action);
                    return;
                }
            }
            catch (ObjectDisposedException) { }
            catch (InvalidOperationException) { }
        }
        // Không có luồng UI (ví dụ khi chạy test) thì chạy trực tiếp.
        action();
    }
}
