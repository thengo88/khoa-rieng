# Chính sách quyền riêng tư - Khóa Riêng

Cập nhật: 2026-12-16

Khóa Riêng là ứng dụng Windows giúp người dùng khóa ứng dụng, tệp và thư mục bằng mật khẩu trên máy của chính họ.

## Dữ liệu Khóa Riêng xử lý
- **Mật khẩu chủ**: được băm bằng PBKDF2-HMAC-SHA256 và lưu cục bộ trong tệp cấu hình. Khóa Riêng **không lưu mật khẩu gốc**.
- **Danh sách mục đã khóa**: đường dẫn tệp/thư mục/ứng dụng do người dùng chọn.
- **Cài đặt ứng dụng**: các tùy chọn như tự khởi động, hỏi mật khẩu, thời gian tự khóa lại thư mục.
- **Nhật ký trong giao diện**: chỉ hiển thị trong phiên chạy hiện tại, không được gửi đi.

## Lưu trữ
- Dữ liệu được lưu cục bộ tại `%APPDATA%\LockWin\config.json` (hoặc thư mục được chỉ định bởi `LOCKWIN_DATA_DIR`). Bản cài từ Microsoft Store có thể được Windows tách riêng theo gói.
- Khóa Riêng **không gửi dữ liệu cá nhân lên máy chủ**.
- Khóa Riêng **không bán hoặc chia sẻ dữ liệu người dùng**.
- Không có quảng cáo, không telemetry, không tài khoản.

## Quyền và hành vi hệ thống
Khóa Riêng có thể:
- Đọc/ghi tệp cấu hình cục bộ.
- Đặt/khôi phục ACL NTFS để khóa hoặc mở khóa thư mục do người dùng chọn.
- Giữ khóa tệp để ngăn mở/sửa khi người dùng chọn khóa tệp.
- Theo dõi và kết thúc tiến trình ứng dụng bị khóa (theo đường dẫn do người dùng chọn).
- Đăng ký mục tự khởi động cùng Windows (nếu người dùng bật, ở bản chạy trực tiếp).
- Đăng ký menu chuột phải "Mở khóa bằng Khóa Riêng..." cho thư mục (bản chạy trực tiếp).

## Khôi phục
Người dùng có thể gỡ khóa bằng mật khẩu trong ứng dụng. Nếu cần khẩn cấp, có thể chạy:

```bat
KhoaRieng.exe --restore-folders
```

Lệnh này khôi phục ACL cho các thư mục đã khóa theo cấu hình cục bộ.

## Trẻ em
Ứng dụng không thu thập dữ liệu nên không thu thập dữ liệu của trẻ em.

## Thay đổi chính sách
Chính sách có thể được cập nhật cùng phiên bản ứng dụng tại https://github.com/thengo88.

## Liên hệ
- GitHub: https://github.com/thengo88
