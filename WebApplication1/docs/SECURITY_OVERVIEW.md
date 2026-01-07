# Tổng quan giải pháp bảo mật (viết chi tiết)

## Giải pháp chính (phổ biến, được công nhận rộng rãi)
- **Nền tảng cốt lõi:** ASP.NET Core Identity (giải pháp xác thực/ủy quyền mặc định của Microsoft, được dùng rất rộng rãi trong hệ sinh thái .NET).
- **Chuẩn/best practice tham chiếu:** OWASP ASVS, OWASP Cheat Sheets (Authentication, Session Management, Password Storage, Rate Limiting).
- **Các lớp bảo vệ bổ sung đã áp dụng:**
  - Xác minh email + token một lần, TTL 5 phút.
  - 2FA (TOTP) + recovery codes.
  - Khóa tài khoản sau 5 lần sai/15 phút, cảnh báo email nếu tiếp tục đoán sau khi bị khóa.
  - Rate limiting (auth 5 req/phút/IP; chung 50 req/phút/IP).
  - Cookie/Session an toàn: HttpOnly, Secure (prod), SameSite=Lax, sliding 30 phút.
  - Buộc đổi mật khẩu và hết hạn mật khẩu (6 tháng) cho vai trò nhạy cảm.

## Kiến trúc bảo mật (theo lớp)
- **Biên (Edge):** `RateLimitMiddleware` chặn lạm dụng, trả 429 sớm.
- **Xác thực & phiên:** ASP.NET Core Identity (cookie auth) với mật khẩu mạnh, lockout, 2FA, email confirm, token 5 phút.
- **Bộ lọc/middleware tăng cường:**
  - `ForcePasswordChangeMiddleware` (buộc đổi mật khẩu khi `MustChangePassword=true` trong khu vực Admin).
  - `PasswordExpirationFilter` (mật khẩu hết hạn sau N tháng, mặc định 6).
  - `AdminAuthorizationAttribute` + `[Authorize(Roles=...)]` (RBAC).
- **Ứng dụng:** Controllers/Pages thực thi luồng login/2FA/reset/lockout/cảnh báo; gửi mail cảnh báo khi có hành vi bất thường.

## Luồng hoạt động chính (tóm tắt theo bước)
### 1) Đăng nhập thường
1. Request qua rate limit (IP).
2. Kiểm tra lockout (`AccessFailedCount`, `LockoutEnd`), bắt buộc email đã xác minh.
3. Nếu bật 2FA → chuyển sang bước 2FA.
4. Thành công: reset fail count, cấp cookie (sliding 30 phút).
5. Thất bại: tăng fail count; 5 lần sai → khóa 15 phút; nếu tiếp tục sai sau khi đã khóa → gửi email cảnh báo kèm IP, thời gian.

### 2) Đăng nhập 2FA (TOTP)
1. Sau khi qua mật khẩu, yêu cầu mã TOTP (RFC 6238).
2. Verify mã, cấp cookie; có recovery codes khi mất thiết bị.

### 3) Reset mật khẩu / Confirm email
1. Gửi email chứa link + token DPAPI, TTL 5 phút, một lần dùng.
2. Không tiết lộ sự tồn tại email (trả về trang xác nhận chung).

### 4) Rate limiting
1. Auth endpoints (login/register/forgot): 5 req/phút/IP.
2. Toàn cục: 50 req/phút/IP.
3. Vi phạm: HTTP 429 + Retry-After + thông báo HTML/JSON.

### 5) Buộc đổi / hết hạn mật khẩu
1. `MustChangePassword=true` (tài khoản admin tạo hoặc sau reset) → middleware chặn vào `/admin`, bắt buộc đổi.
2. `PasswordExpirationFilter`: mật khẩu quá 6 tháng → redirect đổi mật khẩu.

### 6) Phiên và cookie
1. Cookie auth: `HttpOnly`, `SameSite=Lax`, `Secure=Always` (prod), hết hạn 30 phút, sliding.
2. Session: timeout 30 phút, `HttpOnly`, `Secure=Always` (prod).

## Công nghệ / tiêu chuẩn / thuật toán
- **ASP.NET Core Identity**: quản lý user, vai trò, lưu mật khẩu bằng PBKDF2 (mặc định của Microsoft).
- **Token bảo mật**: DataProtectionTokenProvider (DPAPI) TTL 5 phút cho reset/confirm.
- **2FA TOTP**: mã thời gian RFC 6238, recovery codes.
- **Rate limiting**: middleware tùy chỉnh + `IDistributedCache` (Redis/memory), đếm theo IP theo cửa sổ thời gian (bucket).
- **Cookie/Session**: `HttpOnly`, `Secure` (prod), `SameSite=Lax`, sliding expiration.
- **Lockout**: `AccessFailedCount`, `LockoutEnd` (5 sai → khóa 15 phút).
- **Cảnh báo & logging**: log cảnh báo, gửi email khi cố đăng nhập sau khi đã bị khóa.

## Quy trình khi có vi phạm / bất thường
- **Vượt rate limit:** trả 429, Retry-After, log warning, dừng sớm.
- **Đoán mật khẩu nhiều lần:** 5 sai → khóa 15 phút; tiếp tục sai sau khóa → gửi email cảnh báo (kèm IP, thời gian).
- **Mật khẩu hết hạn / phải đổi:** redirect bắt buộc sang trang đổi; chặn truy cập khu vực quản trị khi chưa đổi.
- **Token hết hạn / sai:** từ chối reset/confirm, yêu cầu gửi lại.
- **Không đủ vai trò:** AccessDenied hoặc 403/JSON cho AJAX.

## Chính sách (timeout, threshold, TTL)
| Chính sách | Giá trị | Nơi cấu hình |
| --- | --- | --- |
| Độ mạnh mật khẩu | ≥8 ký tự, số, hoa, thường, ký tự đặc biệt | `Program.cs` |
| Lockout | 5 lần sai → khóa 15 phút | `Program.cs` |
| Token reset/confirm | Hết hạn sau 5 phút | `Program.cs` (`DataProtectionTokenProviderOptions`) |
| Cookie auth | 30 phút, sliding; HttpOnly; SameSite=Lax; Secure=Always (prod) | `Program.cs` |
| Session | Idle timeout 30 phút; HttpOnly; Secure=Always (prod) | `Program.cs` |
| Rate limit auth | 5 req/phút/IP (login/register/forgot) | `RateLimitMiddleware` + options |
| Rate limit chung | 50 req/phút/IP | `RateLimitMiddleware` + options |
| Password expiration | Mặc định 6 tháng | `PasswordExpirationFilter` (config `Security:PasswordExpirationMonths`) |
| Buộc đổi mật khẩu | `MustChangePassword=true` (tài khoản admin tạo, sau reset) | Middleware + business logic |

## Tham chiếu mã nguồn
- `Program.cs`: cấu hình Identity, token TTL, cookie, session, rate limit, Google OAuth.
|- `Middleware/RateLimitMiddleware.cs`: rate limit theo IP, HTML/JSON 429, auth endpoints thắt chặt.
- `Middleware/ForcePasswordChangeMiddleware.cs`: chặn vào `/admin` nếu `MustChangePassword=true`.
- `Helpers/Filters/PasswordExpirationFilter.cs`: kiểm tra hết hạn mật khẩu, redirect đổi mật khẩu.
- `Areas/Identity/...`: login, 2FA, reset, confirm email, lockout + cảnh báo bảo mật.

## Kết luận (ngắn gọn)
- Giải pháp sử dụng **ASP.NET Core Identity** + các lớp phòng thủ phổ biến (rate limit, lockout, 2FA, token ngắn hạn, cookie/session an toàn, buộc đổi và hết hạn mật khẩu, cảnh báo bất thường).
- Đây là tổ hợp best-practice đã được cộng đồng .NET và OWASP công nhận rộng rãi cho ứng dụng web sản xuất.

