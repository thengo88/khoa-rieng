# Khóa Riêng (C# / .NET 10 WinForms)

Ứng dụng Windows giúp khóa **ứng dụng, tệp và thư mục** bằng mật khẩu. Đây là bản cập nhật chuẩn bị phát hành trên Microsoft Store.

> Tên cũ "LockWin" đã đổi thành **Khóa Riêng** để tránh trùng tên với sản phẩm khác. Xem `LEGAL_AUDIT.md`.

## Tính năng

- Khóa **ứng dụng `.exe`**, **tệp** và **thư mục**:
  - Ứng dụng: tiến trình có đường dẫn khớp sẽ bị chặn/kết thúc khi chạy.
  - Thư mục: khóa bằng ACL NTFS (Deny FullControl). Khi đang khóa, thư mục **không thể mở/xem nội dung**, không đổi tên/xóa, tệp và ứng dụng bên trong không mở/chạy được. Muốn xem phải mở khóa bằng mật khẩu.
  - Tệp: giữ khóa độc quyền, không mở/sửa/đổi tên/xóa được cho đến khi mở khóa.
- Nhập đúng mật khẩu chủ để mở khóa và mở.
- Giao diện WinForms hiện đại: sidebar, thẻ thống kê, bảng danh sách, nhật ký.
- Thu nhỏ cửa sổ (`—`) xuống khay hệ thống, vẫn bảo vệ.
- Mật khẩu băm PBKDF2-HMAC-SHA256 (240.000 vòng, salt 16 byte).
- Chạy nền thực sự; nhấp đúp icon khay để mở quản lý.
- Tự khởi động cùng Windows (bản chạy trực tiếp, registry `Run` + `--hidden`).
- Chặn ứng dụng bị khóa khi mở từ ngoài: hộp thoại mật khẩu (topmost, tự đóng sau 60 giây).
- Quản lý: thêm ứng dụng, danh sách ứng dụng đã cài, khóa tệp, khóa thư mục, mở khóa & mở, gỡ khỏi danh sách, cài đặt, đổi mật khẩu.
- Bảng quản lý: **Tên / Loại / Đường dẫn**.
- Chuột phải thư mục đã khóa trong Explorer: **Mở khóa bằng Khóa Riêng...** (bản chạy trực tiếp) → nhập mật khẩu → mở.
- Tùy chọn **thời gian tự khóa lại thư mục** (giây; `0` = không tự khóa theo thời gian).
- Khôi phục khẩn cấp: `KhoaRieng.exe --restore-folders` hoặc mục trong menu khay.

## Cấu hình

- Tệp cấu hình: `%APPDATA%\LockWin\config.json` (override bằng `LOCKWIN_DATA_DIR`).
- Mỗi mục trong `locked` có `path`, `name`, `added`, `kind` (`app` / `file` / `folder`). Với thư mục, có thêm `acl_sddl` (SDDL gốc để khôi phục quyền khi mở khóa). Config cũ không có `kind` được hiểu là `app`.
- Mặc định: bảo vệ = true, yêu cầu mã mỗi lần mở khóa = true, hỏi mã khi chặn = true, tự động khởi động = true, tự khóa thư mục sau 10 giây.

## Build & chạy

Yêu cầu .NET 10 SDK và Windows (WinForms).

```bat
cd CSharpStore\LockWin
dotnet build -c Release
```

Chạy:

```bat
bin\Release\net10.0-windows\KhoaRieng.exe
```

Tùy chọn CLI:

```bat
KhoaRieng.exe --hidden
KhoaRieng.exe --unlock-folder "C:\DuongDan\ThuMuc"
KhoaRieng.exe --restore-folders
KhoaRieng.exe --version
KhoaRieng.exe --help
```

## Đóng gói MSIX

```powershell
cd CSharpStore\packaging
dotnet restore tools.csproj
powershell -ExecutionPolicy Bypass -File .\make-assets.ps1
powershell -ExecutionPolicy Bypass -File .\build-msix.ps1 -Publisher "CN=..." -Version 1.3.0.0
```

Chi tiết nộp Store: `STORE_SUBMISSION.md`. Định giá: `PRICING.md`.

## Cấu trúc

- `Config.cs` – model cấu hình, PBKDF2, normalize path, danh sách khóa, protected names.
- `WinProcess.cs` – enumerate/kết thúc tiến trình, running apps, installed apps, đường dẫn exe của app.
- `Guard.cs` – luồng guard: chặn `.exe`, khóa tệp, khóa/mở ACL thư mục, allow tạm thời, relock.
- `FolderSecurity.cs` – áp dụng/khôi phục ACL NTFS.
- `AppEnv.cs` – nhận biết bản đóng gói MSIX.
- `ShellMenu.cs` – menu chuột phải Explorer (bản chạy trực tiếp).
- `Autostart.cs` – đồng bộ registry `Run`.
- `Theme.cs` – theme giao diện.
- `AppIcon.cs` + `app.ico` – icon.
- `Program.cs`, `Service.cs` – entry, mutex, tray, mở quản lý.
- Form: `MainForm`, `PasswordForm`, `FirstRunForm`, `ChangePasswordForm`, `AddAppDialog`, `UnlockPromptForm`, `SettingsForm`.

## Giấy phép

Xem `LICENSE.txt`. Không có thành phần bên thứ ba ngoài .NET/Windows.
