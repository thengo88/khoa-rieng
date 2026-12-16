# Kiểm tra bản quyền & pháp lý - Khóa Riêng

Cập nhật: 2026-12-16

> Đây là bản rà soát kỹ thuật phục vụ chuẩn bị phát hành, **không phải tư vấn pháp lý**. Trước khi bán hàng chính thức nên nhờ luật sư/chuyên viên thuế xem lại.

## 1. Bản quyền thành phần

| Thành phần | Nguồn | Kết luận |
|---|---|---|
| Mã nguồn C# | Viết trong dự án này | Thuộc quyền tác giả của bạn (thengo88) |
| Icon `app.ico` | Vẽ bằng code `AppIcon.cs` trong dự án | Tác phẩm gốc, không dùng ảnh bên thứ ba |
| Giao diện/Theme | Code trong dự án | Gốc |
| Font Segoe UI | Font hệ thống Windows | Chỉ tham chiếu tên, không phân phối lại font |
| .NET 10 / WinForms | Microsoft (MIT) | Chỉ dùng qua runtime, không sao chép mã nguồn |
| Thư viện NuGet runtime | Không có | Chỉ `Microsoft.Windows.SDK.BuildTools` dùng để đóng gói (không phân phối trong app) |
| Bản Python cũ ở thư mục gốc | Dự án của bạn | Chỉ dùng làm tham chiếu |

**Không phát hiện** mã GPL/LGPL/AGPL hay tài nguyên (ảnh, âm thanh, font) lấy từ dự án khác.

## 2. Tên ứng dụng - đã xử lý

- Tên **"LockWin"** đã được dùng bởi sản phẩm thương mại khác từ khoảng 2001-2002 (LockWin của Amorgos.de/PSoft, bán cho quán internet, vẫn được nhắc trên các trang phần mềm Nga).
- Tên **"KhoaWin"** cũng đã được một nhà phát triển Việt Nam dùng cho app khóa màn hình (bài trên Microsoft Q&A).
- Vì vậy bản Store này đã đổi tên thành **"Khóa Riêng"** (exe `KhoaRieng.exe`) để giảm rủi ro trùng nhãn hiệu.
- Vẫn nên kiểm tra tên trong Partner Center (Microsoft kiểm tra tên khi đặt) và tra cứu nhãn hiệu (Cục Sở hữu trí tuệ Việt Nam / WIPO / USPTO) trước khi đầu tư thương hiệu.

## 3. Dữ liệu người dùng & quyền riêng tư

- Không có telemetry, không gửi dữ liệu ra ngoài, không quảng cáo, không tài khoản.
- Mật khẩu chủ được băm PBKDF2-HMAC-SHA256 (240.000 vòng), **không lưu mật khẩu gốc**.
- Cấu hình lưu cục bộ tại `%APPDATA%\LockWin\config.json` (có thể đổi bằng `LOCKWIN_DATA_DIR`).
- Liên quan Nghị định 13/2023/NĐ-CP (Việt Nam) về bảo vệ dữ liệu cá nhân: app không thu thập/chuyển dữ liệu cá nhân ra ngoài máy người dùng; vẫn nên có privacy policy công khai (đã có `PRIVACY.md`).
- Lưu ý: mật khẩu mạnh là trách nhiệm người dùng; app có cảnh báo không thể khôi phục mật khẩu.

## 4. Hành vi hệ thống & an toàn

- App kết thúc tiến trình người dùng chọn khóa, đặt ACL NTFS cho thư mục người dùng chọn, giữ khóa tệp. Đây là chức năng chính, minh bạch trong UI.
- Đã có chặn mục nguy hiểm: ổ đĩa gốc, Windows/System32, Program Files, ProgramData, hồ sơ người dùng, AppData, thư mục dữ liệu/exe của app, tên tiến trình hệ thống.
- Đã có đường khôi phục: nhập mật khẩu trong app, menu khay "Khôi phục quyền thư mục...", hoặc `KhoaRieng.exe --restore-folders`.
- App chạy `asInvoker`, không yêu cầu quyền quản trị.
- Giới hạn: người có quyền admin máy vẫn có thể thay đổi ACL/dừng app; app không mã hóa dữ liệu.

## 5. Chính sách Microsoft Store

- Capability `runFullTrust` là hợp lệ cho ứng dụng desktop đóng gói MSIX.
- Mô tả Store phải trung thực: công cụ kiểm soát truy cập cục bộ, không phải mã hóa/antivirus.
- Không có IAP/ads hiện tại. Nếu thêm sau này phải khai báo.
- Age rating: dự kiến 3+/Everyone (không có nội dung nhạy cảm).

## 6. Thuế & thương mại (Việt Nam)

- Bán app số trên Microsoft Store: Microsoft xử lý thanh toán và có thể thu/khấu trừ thuế tùy thị trường; khoản chi trả cho nhà phát triển là thu nhập chịu thuế.
- Cá nhân/nhóm ở Việt Nam có thể có nghĩa vụ thuế TNCN/GTGT với thu nhập từ bán phần mềm số. Nên hỏi chuyên viên thuế và hoàn tất hồ sơ payout/tax trong Partner Center.
- Cần EULA (`EULA.md`) và điều khoản bảo hành/giới hạn trách nhiệm.

## 7. Việc còn lại cần con người thực hiện

- Xác nhận quyền sở hữu thương hiệu/logo (nhãn hiệu).
- Duyệt lại EULA/Privacy với luật sư nếu doanh thu đáng kể.
- Đăng ký payout/tax trong Partner Center.
- Submit app cho Microsoft duyệt (không thể tự động hóa).
