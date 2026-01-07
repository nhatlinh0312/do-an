# ⭐ Giải pháp 2FA trong cơ chế xác thực đa yếu tố (MFA) cho dự án

## 1. Tổng quan
- **Có áp dụng 2FA (MFA).** Dự án dùng **Two-Factor Authentication (2FA)** dạng **TOTP** (Time-Based One-Time Password – RFC 6238) trên nền **ASP.NET Core Identity**. Đây là lớp bảo vệ thứ hai sau mật khẩu, giúp giảm nguy cơ chiếm quyền khi mật khẩu bị lộ hoặc bị brute-force.
- 2FA TOTP là cơ chế phổ biến, được OWASP ASVS – Authentication khuyến nghị và Microsoft/Google công nhận hiệu quả trong việc bảo vệ tài khoản.

## 2. Mục tiêu của giải pháp 2FA
- Tăng cường bảo mật tài khoản, đặc biệt tài khoản **Admin/Staff**.
- Ngăn truy cập trái phép ngay cả khi mật khẩu bị lộ.
- Giảm thiểu các tấn công:
  - Phishing
  - Credential stuffing
  - Brute-force
  - Password reuse attack

## 3. Cách thức hoạt động của 2FA trong dự án
- **Chuẩn TOTP (RFC 6238)**, dùng app Authenticator Microsoft.
- **Quy trình:**
  1) **Đăng nhập bằng mật khẩu:** user nhập email/username + password (yếu tố 1: *something you know*).
  2) **Yêu cầu mã 2FA:** nếu mật khẩu hợp lệ và user đã bật 2FA → chuyển sang trang nhập mã TOTP.
  3) **Nhập mã 6 số:** user mở app Authenticator lấy OTP 6 chữ số, đổi mỗi 30 giây (yếu tố 2: *something you have*).
  4) **Xác thực mã 2FA:** server kiểm tra mã TOTP theo RFC 6238 (chấp nhận lệch thời gian nhỏ).
  5) **Cấp cookie phiên:** chỉ sau khi qua cả hai yếu tố, cookie đăng nhập mới được tạo.
  6) **Mất thiết bị:** dùng **recovery codes** một lần để đăng nhập khẩn cấp; nếu mất cả recovery codes → cần quy trình hỗ trợ reset 2FA.

## 4. Các thành phần chính của giải pháp 2FA
| Thành phần | Vai trò |
| --- | --- |
| TOTP (RFC 6238) | Sinh mã OTP 6 số mỗi 30 giây, dựa trên shared secret per-user |
| Authenticator App | Ứng dụng/thiết bị tạo OTP (Google/Microsoft/Authy…) |
| Recovery Codes | Dùng khi mất thiết bị OTP, mã một lần |
| ASP.NET Core Identity | Lưu secret 2FA, bật/tắt 2FA, quản lý xác thực TOTP |
| Cookie auth | Chỉ tạo cookie sau khi pass 2FA, bảo vệ phiên |

## 5. Ưu điểm
- Tăng bảo mật đáng kể; theo nghiên cứu Microsoft, 2FA chặn được ~99% tấn công chiếm quyền.
- Chuẩn phổ biến, miễn phí, dễ tích hợp (Identity hỗ trợ sẵn), không phụ thuộc SMS.
- Giảm tác động của việc lộ/đoán mật khẩu; kết hợp lockout + rate limiting càng khó brute-force.

## 6. Hạn chế
- Người dùng cần cài và giữ app Authenticator.
- Mất thiết bị và không có recovery codes → cần hỗ trợ reset 2FA (xác minh danh tính).
- Thêm một bước đăng nhập, có thể giảm nhẹ trải nghiệm.

## 7. Vì sao 2FA phù hợp với dự án
- Dự án có **Admin/Staff** quản lý dữ liệu quan trọng → 2FA là lớp bảo vệ cần thiết.
- ASP.NET Core Identity hỗ trợ 2FA TOTP native → triển khai nhanh, an toàn, chuẩn.
- Phù hợp yêu cầu bảo mật hiện đại và kỳ vọng người dùng/doanh nghiệp.

## 8. Kiến trúc/luồng áp dụng cụ thể trong dự án
- **Tầng Identity:** lưu secret 2FA, trạng thái bật/tắt, recovery codes; xác thực TOTP sau khi pass mật khẩu.
- **Luồng đăng nhập:** mật khẩu → (nếu bật 2FA) nhập TOTP → cấp cookie phiên.
- **Bảo vệ bổ sung:** lockout 5 lần sai/15 phút, rate limit login/OTP; email đã xác minh bắt buộc.
- **Phạm vi áp dụng:** toàn bộ người dùng; khuyến nghị/bắt buộc cho Admin/Staff.

## 9. Hướng cải tiến
- Bắt buộc 2FA cho Admin/Staff (policy cứng).
- Step-up MFA cho hành động nhạy cảm (đổi email/số điện thoại, thao tác tài chính/quan trọng).
- Remember device có kiểm soát (fingerprint cookie + IP heuristic, TTL ngắn) để giảm phiền hà.
- Thông báo khi đăng nhập từ thiết bị/IP lạ, kể cả khi 2FA thành công.
- Bổ sung kênh MFA khác: FIDO2/WebAuthn (khóa bảo mật, Windows Hello), push-based MFA.

## 10. Tham chiếu mã nguồn
- `Areas/Identity/Pages/Account/LoginWith2fa.cshtml.cs`: nhập và kiểm tra mã TOTP khi đăng nhập.
- `Areas/Identity/Pages/Account/Manage/EnableAuthenticator.cshtml.cs`: bật 2FA, sinh secret/QR, verify mã ban đầu.
- `Areas/Identity/Pages/Account/Manage/TwoFactorAuthentication.cshtml.cs`: xem trạng thái 2FA, recovery codes.
- `Program.cs`: cấu hình Identity (lockout, yêu cầu email confirm, cookie/session, token).

## Tham chiếu mã nguồn liên quan
- `Areas/Identity/Pages/Account/LoginWith2fa.cshtml.cs`: xử lý nhập mã TOTP khi đăng nhập.
- `Areas/Identity/Pages/Account/Manage/EnableAuthenticator.cshtml.cs`: bật 2FA, sinh secret/QR, xác thực mã ban đầu.
- `Areas/Identity/Pages/Account/Manage/TwoFactorAuthentication.cshtml.cs`: hiển thị trạng thái 2FA, recovery codes.
- `Program.cs`: cấu hình Identity, lockout, yêu cầu email confirm, cookie/session.

