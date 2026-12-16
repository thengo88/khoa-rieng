# Nộp Khóa Riêng lên Microsoft Store

## 0. Điều kiện
- Tài khoản Microsoft Partner Center (đã đăng nhập).
- Đã cài .NET 10 SDK.
- Đã hoàn tất hồ sơ **payout + tax** (để nhận tiền).

## 1. Build bản Store

```powershell
cd F:\Application\lock-win\CSharpStore\LockWin
dotnet build -c Release
```

## 2. Đóng gói MSIX

```powershell
cd F:\Application\lock-win\CSharpStore\packaging
dotnet restore tools.csproj        # tải makeappx/signtool
powershell -ExecutionPolicy Bypass -File .\make-assets.ps1   # tạo logo (chỉ cần lần đầu)
powershell -ExecutionPolicy Bypass -File .\build-msix.ps1 -Publisher "CN=..." -Version 1.3.0.0
```

- `-Publisher` phải **trùng đúng** giá trị Publisher trong Partner Center > App management > Product identity (ví dụ `CN=1A2B...` hoặc tên publisher của bạn). Nếu sai, Store sẽ từ chối gói.
- Gói tạo ra: `packaging\out\KhoaRieng_1.3.0.0_win-x64.msix` (self-contained, ~50 MB).
- `-Sign` chỉ dùng để cài thử trên máy (chứng chỉ tự ký). Khi nộp Store **không cần tự ký** - Microsoft sẽ ký lại.

Cài thử (tùy chọn): thêm chứng chỉ tự ký vào Trusted People rồi

```powershell
Add-AppxPackage .\packaging\out\KhoaRieng_1.3.0.0_win-x64.msix
```

Gỡ thử: `Get-AppxPackage *KhoaRieng* | Remove-AppxPackage`

## 3. Tạo app trong Partner Center

1. **Apps and games > New product > MSIX/EXE hoặc App** (chọn đúng loại đóng gói).
2. Đặt tên app (Microsoft kiểm tra trùng tên). Tên hiển thị gợi ý: `Khóa Riêng`.
3. Lấy **Product identity** (Package/Identity Name, Publisher, Publisher display name) và cập nhật vào manifest/script nếu cần.

## 4. Điền hồ sơ

| Mục | Gợi ý |
|---|---|
| Pricing | **Paid**, mua 1 lần, base 2.99 USD, VN 69.000đ, trial 7 ngày (xem `PRICING.md`) |
| Properties | Utilities > Personal security; khai báo tính năng khóa app/tệp/thư mục |
| Age rating | Trả lời bảng câu hỏi (dự kiến 3+/Everyone) |
| Store listing | Dùng `STORE_LISTING.md`, ảnh chụp màn hình, icon |
| Privacy policy | Đăng `PRIVACY.md` thành URL công khai rồi dán (ví dụ GitHub raw/Pages) |
| Support | Email/GitHub https://github.com/thengo88 |
| Payout/tax | Hoàn tất trong Account settings |

## 5. Upload và nộp

1. **Packages** > upload `KhoaRieng_1.3.0.0_win-x64.msix`.
2. Sửa lỗi nếu Partner Center báo (thường do Publisher/Version/logo).
3. **Submit for certification**.

## 6. Lưu ý riêng cho app này

- **Tự khởi động**: bản MSIX bỏ qua registry HKCU Run (đã ảo hóa). Muốn auto-start trong bản Store cần khai báo `windows.startupTask` trong manifest và gọi API StartupTask - hiện chưa bật, app vẫn chạy nền khi mở.
- **Menu chuột phải**: bản MSIX không ghi registry context menu (bị ảo hóa); muốn có trong bản Store cần shell extension riêng hoặc sparse package. Bản chạy trực tiếp vẫn có đầy đủ.
- App chạy `asInvoker`, không cần admin.
- Có cơ chế khôi phục: `KhoaRieng.exe --restore-folders` và mục trong menu khay.
