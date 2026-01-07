# Đánh giá Logic Cảnh Báo Bảo Mật

## Tổng quan

Tính năng: Gửi email cảnh báo khi phát hiện có người đang cố xâm nhập tài khoản sau khi đã bị khóa.

## Luồng xử lý hiện tại

### Kịch bản 1: User đăng nhập sai 5 lần → Bị khóa → Sau đó cố đăng nhập sai thêm

```
10:00 - Lần 1: Sai password
       → LogLoginAttempt("Sai tài khoản hoặc mật khẩu")
       → CheckAndSendSecurityAlertAsync() được gọi
       → hasBeenLockedOut = false → return (chưa gửi email)
       → failedCount = 1

10:01 - Lần 2: Sai password
       → LogLoginAttempt("Sai tài khoản hoặc mật khẩu")
       → CheckAndSendSecurityAlertAsync() được gọi
       → hasBeenLockedOut = false → return
       → failedCount = 2

10:02 - Lần 3: Sai password
       → failedCount = 3

10:03 - Lần 4: Sai password
       → failedCount = 4

10:04 - Lần 5: Sai password
       → failedCount = 5

10:05 - Lần 6: Bị khóa (IsLockedOut = true)
       → LogLoginAttempt("Account locked out")
       → KHÔNG gọi CheckAndSendSecurityAlertAsync()
       → Redirect đến Lockout page
       → failedCount = 6 (bao gồm cả "Account locked out")

10:20 - Lần 7: Sau khi hết khóa, cố đăng nhập sai
       → LogLoginAttempt("Sai tài khoản hoặc mật khẩu")
       → CheckAndSendSecurityAlertAsync() được gọi
       → hasBeenLockedOut = true (có lần "Account locked out" trong 24h)
       → failedCount = 7 (bao gồm cả "Account locked out")
       → failedCount >= 6 → GỬI EMAIL CẢNH BÁO ✅
```

### Kết quả: ✅ Logic đúng

- Email được gửi ở lần 7 (sau khi đã bị khóa và vẫn cố đăng nhập sai)
- Đúng với yêu cầu: "sau khi bị khóa tạm thời lần đầu tiên mà vẫn tiếp tục sai mk một lần nữa"

## Phân tích chi tiết

### 1. Điều kiện gửi email

```csharp
// Điều kiện 1: User đã từng bị khóa trong 24h
var hasBeenLockedOut = await _context.LoginAttempts
    .AnyAsync(a => a.UserId == user.Id 
                && !a.IsSuccessful 
                && a.FailureReason == "Account locked out"
                && a.AttemptAt >= since24h);

// Điều kiện 2: Tổng số lần fail >= 6
var failedCount = await _context.LoginAttempts
    .CountAsync(a => a.UserId == user.Id 
                  && !a.IsSuccessful 
                  && a.AttemptAt >= since24h);

// Điều kiện 3: Chưa gửi email trong 24h
var hasRecentAlert = await _context.LoginAttempts
    .AnyAsync(a => a.UserId == user.Id 
                && !a.IsSuccessful 
                && a.FailureReason != null
                && a.FailureReason.Contains("Security alert sent")
                && a.AttemptAt >= last24h);
```

**Đánh giá:**
- ✅ Điều kiện 1: Đúng - chỉ gửi khi đã từng bị khóa
- ✅ Điều kiện 2: Đúng - >= 6 lần (sau khi bị khóa 1 lần)
- ✅ Điều kiện 3: Đúng - tránh spam email

### 2. Vấn đề tiềm ẩn: Đếm cả "Account locked out"

**Vấn đề:**
- Khi đếm `failedCount`, nó đếm cả lần "Account locked out" nữa
- Ví dụ: 5 lần sai + 1 lần bị khóa = 6 lần
- Nhưng lần bị khóa không phải là "cố đăng nhập sai", mà là hệ thống tự động khóa

**Giải pháp hiện tại:**
- Logic vẫn đúng vì:
  - Lần 6 (bị khóa) → KHÔNG gọi `CheckAndSendSecurityAlertAsync()`
  - Lần 7 (sau khi hết khóa, cố đăng nhập sai) → Gọi `CheckAndSendSecurityAlertAsync()` → failedCount = 7 → Gửi email

**Kết luận:** ✅ Logic hiện tại đúng, không cần sửa

### 3. Edge cases

#### Case 1: User bị khóa nhiều lần trong 24h

```
10:00 - Lần 1-5: Sai password → Bị khóa lần 1
10:20 - Lần 6: Sau khi hết khóa, cố đăng nhập sai → Gửi email ✅
10:21 - Lần 7-11: Sai password → Bị khóa lần 2
10:40 - Lần 12: Sau khi hết khóa, cố đăng nhập sai
       → hasBeenLockedOut = true (có lần bị khóa trong 24h)
       → failedCount = 12
       → hasRecentAlert = true (đã gửi email trong 24h)
       → KHÔNG gửi email lại (tránh spam) ✅
```

**Kết quả:** ✅ Logic đúng - chỉ gửi 1 lần trong 24h

#### Case 2: User bị khóa > 24h trước

```
Hôm qua 10:00 - Lần 1-5: Sai password → Bị khóa
Hôm nay 10:00 - Lần 6: Cố đăng nhập sai
              → hasBeenLockedOut = false (lần bị khóa > 24h)
              → return (không gửi email) ✅
```

**Kết quả:** ✅ Logic đúng - chỉ gửi khi bị khóa trong 24h

#### Case 3: User đăng nhập thành công sau khi bị khóa

```
10:00 - Lần 1-5: Sai password → Bị khóa
10:20 - Lần 6: Đăng nhập thành công
       → LogLoginAttempt(isSuccessful = true)
       → KHÔNG gọi CheckAndSendSecurityAlertAsync()
       → failedCount vẫn = 5 (không đếm lần thành công)
```

**Kết quả:** ✅ Logic đúng - không gửi email khi đăng nhập thành công

## Kết luận

### ✅ Logic hiện tại: **ĐÚNG và HỢP LÝ**

1. **Đúng yêu cầu:** Gửi email sau khi bị khóa lần đầu và vẫn cố đăng nhập sai
2. **Tránh spam:** Chỉ gửi 1 lần trong 24h
3. **Hiệu quả:** Query tối ưu với AsNoTracking
4. **An toàn:** Try-catch để không chặn luồng đăng nhập

### Không cần sửa gì

Logic hiện tại đã đúng và đáp ứng đầy đủ yêu cầu.

