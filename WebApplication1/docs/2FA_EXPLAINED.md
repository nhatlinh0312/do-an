# Giải Thích Cơ Chế Xác Thực 2 Yếu Tố (2FA) - Cho Người Mới Bắt Đầu

## Câu hỏi

**2FA là gì? Tại sao cần 2FA? Cách hoạt động như thế nào?**

## Trả lời ngắn gọn

**2FA (Two-Factor Authentication)** là xác thực 2 yếu tố - thêm một lớp bảo mật thứ 2 sau mật khẩu:
1. **Yếu tố 1:** Mật khẩu (cái bạn biết)
2. **Yếu tố 2:** Mã từ app Authenticator (cái bạn có - điện thoại)

**Tại sao cần 2FA?**
- Bảo vệ tài khoản tốt hơn: Ngay cả khi ai đó biết mật khẩu, họ vẫn không thể đăng nhập (thiếu mã 2FA)
- Giống như cửa nhà có 2 khóa: Khóa 1 (mật khẩu) + Khóa 2 (mã 2FA)

---

## 📚 Khái Niệm Cơ Bản (Cho Người Mới)

### 1. 2FA là gì?

**2FA (Two-Factor Authentication)** = Xác thực 2 yếu tố

**Ví dụ thực tế:**
```
Giống như rút tiền ATM:
- Yếu tố 1: Thẻ ATM (cái bạn có)
- Yếu tố 2: Mã PIN (cái bạn biết)
→ Cần CẢ HAI mới rút được tiền

Trong website:
- Yếu tố 1: Mật khẩu (cái bạn biết)
- Yếu tố 2: Mã từ app Authenticator (cái bạn có - điện thoại)
→ Cần CẢ HAI mới đăng nhập được
```

### 2. Tại sao cần 2FA?

**Vấn đề nếu chỉ có mật khẩu:**
```
❌ Nếu ai đó biết mật khẩu của bạn:
- Họ có thể đăng nhập vào tài khoản
- Họ có thể xem thông tin, đổi mật khẩu
- Họ có thể chiếm tài khoản của bạn!

✅ Với 2FA:
- Ngay cả khi họ biết mật khẩu
- Họ vẫn cần mã 2FA từ điện thoại của bạn
- Nếu không có điện thoại → KHÔNG thể đăng nhập
- Tài khoản của bạn AN TOÀN hơn!
```

**Ví dụ thực tế:**
```
Giống như cửa nhà:
- Chỉ có 1 khóa (mật khẩu) → Dễ bị mở khóa
- Có 2 khóa (mật khẩu + 2FA) → Khó bị mở khóa hơn nhiều!
```

### 3. Mã 2FA là gì?

**Mã 2FA** là một mã số 6 chữ số:
- Thay đổi mỗi 30 giây
- Được tạo bởi app Authenticator trên điện thoại
- Chỉ có bạn mới có (vì app nằm trên điện thoại của bạn)

**Ví dụ:**
```
10:00:00 → Mã: 123456
10:00:30 → Mã: 789012 (thay đổi)
10:01:00 → Mã: 345678 (thay đổi)
```

**Tại sao thay đổi mỗi 30 giây?**
- Để bảo mật: Nếu ai đó thấy mã, mã sẽ hết hạn sau 30 giây
- Giống như mã OTP: Có hạn sử dụng ngắn

### 4. App Authenticator là gì?

**App Authenticator** là ứng dụng trên điện thoại tạo mã 2FA:
- **Google Authenticator** (phổ biến nhất)
- **Microsoft Authenticator**
- **Authy**
- Hoặc app khác hỗ trợ TOTP

**Cách hoạt động:**
1. Bạn scan QR code từ website
2. App lưu "secret key" (mã bí mật)
3. App tạo mã 6 số, thay đổi mỗi 30 giây
4. Bạn nhập mã này khi đăng nhập

---

## 🔍 Giải Thích Từng Bước Chi Tiết

### Bước 1: Bật 2FA cho tài khoản

**Ví dụ thực tế:**
Bạn muốn bảo vệ tài khoản tốt hơn, bạn quyết định bật 2FA.

**File:** `Areas/Identity/Pages/Account/Manage/TwoFactorAuthentication.cshtml.cs`

**Luồng xử lý:**

1. **User truy cập trang quản lý 2FA:**
   ```
   URL: /Identity/Account/Manage/TwoFactorAuthentication
   → Hiển thị trạng thái 2FA hiện tại
   → Nút "Bật 2FA" hoặc "Tắt 2FA"
   ```

2. **User click "Bật 2FA":**
   ```
   → Redirect đến: /Identity/Account/Manage/EnableAuthenticator
   ```

**File:** `Areas/Identity/Pages/Account/Manage/EnableAuthenticator.cshtml.cs`

```csharp
// Dòng 84-95: Khi user truy cập trang bật 2FA
public async Task<IActionResult> OnGetAsync()
{
    var user = await _userManager.GetUserAsync(User);
    
    // Tạo secret key và QR code
    await LoadSharedKeyAndQrCodeUriAsync(user);
    
    return Page(); // Hiển thị QR code cho user scan
}
```

**Giải thích chi tiết:**

1. **`LoadSharedKeyAndQrCodeUriAsync(user)` làm gì?**
   ```csharp
   // Dòng 142-156
   private async Task LoadSharedKeyAndQrCodeUriAsync(User user)
   {
       // Lấy hoặc tạo secret key
       var unformattedKey = await _userManager.GetAuthenticatorKeyAsync(user);
       if (string.IsNullOrEmpty(unformattedKey))
       {
           // Nếu chưa có → Tạo mới
           await _userManager.ResetAuthenticatorKeyAsync(user);
           unformattedKey = await _userManager.GetAuthenticatorKeyAsync(user);
       }
       
       // Format key để hiển thị (thêm khoảng trắng mỗi 4 ký tự)
       SharedKey = FormatKey(unformattedKey);
       // Ví dụ: "ABCD EFGH IJKL MNOP"
       
       // Tạo QR code URL
       var email = await _userManager.GetEmailAsync(user);
       AuthenticatorUri = GenerateQrCodeUri(email, unformattedKey);
       // URL: "otpauth://totp/Pickleball Store:user@example.com?secret=ABCDEFGHIJKLMNOP&issuer=Pickleball Store"
   }
   ```

2. **Secret Key là gì?**
   - Là một chuỗi ký tự dài, ngẫu nhiên (ví dụ: `ABCDEFGHIJKLMNOP`)
   - Được tạo bởi hệ thống, duy nhất cho mỗi user
   - Được lưu trong database (mã hóa)
   - Được chia sẻ với app Authenticator qua QR code

3. **QR Code là gì?**
   - Là hình ảnh mã vạch 2D (hình vuông có các ô đen trắng)
   - Chứa thông tin: email, secret key, tên website
   - App Authenticator scan QR code → Lấy secret key → Tạo mã 2FA

**Ví dụ QR Code URL:**
```
otpauth://totp/Pickleball Store:nguyenvana@gmail.com?secret=ABCDEFGHIJKLMNOP&issuer=Pickleball Store

Giải thích:
- otpauth://totp → Giao thức TOTP (Time-based One-Time Password)
- Pickleball Store → Tên website
- nguyenvana@gmail.com → Email của bạn
- secret=ABCDEFGHIJKLMNOP → Secret key (mã bí mật)
- issuer=Pickleball Store → Tên hiển thị trong app
```

### Bước 2: User scan QR code bằng app Authenticator

**Ví dụ thực tế:**
Bạn mở app Google Authenticator trên điện thoại, scan QR code trên màn hình.

**Quá trình:**
```
1. Bạn mở app Google Authenticator
2. Click nút "+" (Thêm tài khoản)
3. Chọn "Scan QR code"
4. Đưa camera điện thoại vào QR code trên màn hình
5. App đọc QR code → Lấy secret key
6. App lưu secret key vào điện thoại
7. App bắt đầu tạo mã 6 số, thay đổi mỗi 30 giây
```

**Sau khi scan:**
- App hiển thị: "Pickleball Store - nguyenvana@gmail.com"
- App hiển thị mã 6 số: `123456` (thay đổi mỗi 30 giây)

**Lưu ý quan trọng:**
- Secret key được lưu trong app (trên điện thoại)
- Secret key được lưu trong database (trên server)
- Cả 2 phải giống nhau → Mã 2FA mới khớp

### Bước 3: User nhập mã để xác nhận

**Ví dụ thực tế:**
Bạn thấy mã trong app: `123456`, bạn nhập vào website để xác nhận.

**File:** `Areas/Identity/Pages/Account/Manage/EnableAuthenticator.cshtml.cs`

```csharp
// Dòng 97-140: Khi user submit mã xác nhận
public async Task<IActionResult> OnPostAsync()
{
    var user = await _userManager.GetUserAsync(User);
    
    // Lấy mã từ form (loại bỏ khoảng trắng và dấu gạch ngang)
    var verificationCode = Input.Code.Replace(" ", string.Empty).Replace("-", string.Empty);
    // Ví dụ: "123 456" → "123456"
    
    // Verify mã 2FA
    var is2faTokenValid = await _userManager.VerifyTwoFactorTokenAsync(
        user, 
        _userManager.Options.Tokens.AuthenticatorTokenProvider, 
        verificationCode);
    
    if (!is2faTokenValid)
    {
        // Mã không hợp lệ
        ModelState.AddModelError("Input.Code", "Verification code is invalid.");
        return Page();
    }
    
    // Mã hợp lệ → Bật 2FA
    await _userManager.SetTwoFactorEnabledAsync(user, true);
    // TwoFactorEnabled = true trong database
    
    // Tạo backup codes (mã dự phòng)
    if (await _userManager.CountRecoveryCodesAsync(user) == 0)
    {
        var recoveryCodes = await _userManager.GenerateNewTwoFactorRecoveryCodesAsync(user, 10);
        RecoveryCodes = recoveryCodes.ToArray();
        // Hiển thị 10 mã backup cho user lưu lại
    }
    
    return RedirectToPage("./TwoFactorAuthentication");
}
```

**Giải thích chi tiết:**

1. **`VerifyTwoFactorTokenAsync(...)` làm gì?**
   ```
   Bước 1: Lấy secret key từ database (của user này)
   Bước 2: Tính toán mã 2FA hiện tại (dựa trên secret key + thời gian hiện tại)
   Bước 3: So sánh mã tính được với mã user nhập
   Bước 4: Nếu khớp → Hợp lệ
           Nếu không khớp → Không hợp lệ
   ```

2. **Tại sao mã phải khớp?**
   - Server tính mã dựa trên: secret key (trong database) + thời gian hiện tại
   - App tính mã dựa trên: secret key (trong app) + thời gian hiện tại
   - Nếu secret key giống nhau → Mã sẽ giống nhau
   - Nếu secret key khác nhau → Mã sẽ khác nhau

3. **`SetTwoFactorEnabledAsync(user, true)` làm gì?**
   - Set `TwoFactorEnabled = true` trong database
   - Từ bây giờ, mỗi lần đăng nhập sẽ yêu cầu mã 2FA

**Database trông như thế nào?**

```
TRƯỚC khi bật 2FA:
┌─────────────┬──────────────────────┬──────────────────┐
│ Id          │ Email               │ TwoFactorEnabled │
├─────────────┼──────────────────────┼──────────────────┤
│ abc-123     │ nguyenvana@gmail.com │ false            │
└─────────────┴──────────────────────┴──────────────────┘

SAU khi bật 2FA:
┌─────────────┬──────────────────────┬──────────────────┐
│ Id          │ Email               │ TwoFactorEnabled │
├─────────────┼──────────────────────┼──────────────────┤
│ abc-123     │ nguyenvana@gmail.com │ true             │ ← Đã thay đổi!
└─────────────┴──────────────────────┴──────────────────┘
```

### Bước 4: Backup Codes (Mã dự phòng)

**Backup Codes là gì?**
- Là 10 mã dự phòng, mỗi mã dùng được 1 lần
- Dùng khi mất điện thoại hoặc không có app Authenticator
- Phải lưu lại ở nơi an toàn (giấy, file, password manager)

**Ví dụ Backup Codes:**
```
1. A1B2-C3D4
2. E5F6-G7H8
3. I9J0-K1L2
4. M3N4-O5P6
5. Q7R8-S9T0
6. U1V2-W3X4
7. Y5Z6-A7B8
8. C9D0-E1F2
9. G3H4-I5J6
10. K7L8-M9N0
```

**Khi nào dùng Backup Codes?**
- Mất điện thoại
- Điện thoại hết pin
- App Authenticator bị xóa
- Không có điện thoại bên cạnh

**Lưu ý:**
- Mỗi mã chỉ dùng được 1 lần
- Sau khi dùng hết 10 mã → Phải tạo lại
- Phải lưu ở nơi an toàn (không để lộ)

---

## 🔐 Quy Trình Đăng Nhập Với 2FA

### Bước 1: User nhập email và password

**Ví dụ thực tế:**
Bạn muốn đăng nhập:
- Email: `nguyenvana@gmail.com`
- Password: `MyPassword123!`

**File:** `Areas/Identity/Pages/Account/Login.cshtml.cs`

```csharp
// Dòng 241-245: Kiểm tra password
var result = await _signInManager.PasswordSignInAsync(
    Input.Email,
    Input.Password,
    Input.RememberMe,
    lockoutOnFailure: true);

// Dòng 473-477: Nếu password đúng và user có bật 2FA
if (result.RequiresTwoFactor)
{
    await LogLoginAttemptAsync(Input.Email, true, "2FA required");
    return RedirectToPage("./LoginWith2fa", new { ReturnUrl = returnUrl, RememberMe = Input.RememberMe });
}
```

**Giải thích:**
1. User nhập email và password
2. Hệ thống kiểm tra password
3. Nếu password đúng:
   - Kiểm tra `TwoFactorEnabled`
   - Nếu `TwoFactorEnabled = true` → `result.RequiresTwoFactor = true`
   - Redirect đến trang nhập mã 2FA

**Luồng xử lý:**
```
Bước 1: User nhập email + password
        ↓
Bước 2: Hệ thống kiểm tra password
        ├─ Password sai → ❌ TỪ CHỐI
        │
        └─ Password đúng → Tiếp tục
           ↓
Bước 3: Kiểm tra TwoFactorEnabled
        ├─ TwoFactorEnabled = false → ✅ Đăng nhập thành công
        │
        └─ TwoFactorEnabled = true → Yêu cầu mã 2FA
           ↓
Bước 4: Redirect đến trang nhập mã 2FA
```

### Bước 2: User nhập mã 2FA

**Ví dụ thực tế:**
Bạn mở app Google Authenticator, thấy mã: `789012`, bạn nhập vào website.

**File:** `Areas/Identity/Pages/Account/LoginWith2fa.cshtml.cs`

```csharp
// Dòng 95-171: Xử lý khi user nhập mã 2FA
public async Task<IActionResult> OnPostAsync(bool rememberMe, string returnUrl = null)
{
    // Lấy user từ session (đã đăng nhập bước 1)
    var user = await _signInManager.GetTwoFactorAuthenticationUserAsync();
    
    // Lấy mã từ form (loại bỏ khoảng trắng)
    var authenticatorCode = Input.TwoFactorCode.Replace(" ", string.Empty).Replace("-", string.Empty);
    // Ví dụ: "789 012" → "789012"
    
    // Verify mã 2FA và đăng nhập
    var result = await _signInManager.TwoFactorAuthenticatorSignInAsync(
        authenticatorCode,
        isPersistent: false,
        rememberClient: false);
    
    if (result.Succeeded)
    {
        // Mã đúng → Đăng nhập thành công
        _logger.LogInformation("User with ID '{UserId}' logged in with 2fa.", user.Id);
        
        // Merge giỏ hàng (nếu có)
        await _cartService.MergeCartAsync(user.Id);
        
        // Regenerate session (bảo mật)
        HttpContext.Session.Clear();
        await HttpContext.Session.CommitAsync();
        
        // Redirect theo role
        var roles = await _userManager.GetRolesAsync(user);
        if (roles.Contains("Staff") || roles.Contains("Admin"))
        {
            return LocalRedirect("~/Admin/Dashboard");
        }
        else
        {
            return LocalRedirect(returnUrl);
        }
    }
    else if (result.IsLockedOut)
    {
        // Tài khoản bị khóa
        return RedirectToPage("./Lockout");
    }
    else
    {
        // Mã sai
        ModelState.AddModelError(string.Empty, "Invalid authenticator code.");
        return Page();
    }
}
```

**Giải thích chi tiết:**

1. **`GetTwoFactorAuthenticationUserAsync()` làm gì?**
   - Lấy user từ session (đã đăng nhập bước 1)
   - User được lưu tạm trong session sau khi password đúng
   - Nếu không có user trong session → Redirect về trang đăng nhập

2. **`TwoFactorAuthenticatorSignInAsync(...)` làm gì?**
   ```
   Bước 1: Lấy secret key từ database (của user này)
   Bước 2: Tính toán mã 2FA hiện tại (dựa trên secret key + thời gian)
   Bước 3: So sánh mã tính được với mã user nhập
   Bước 4: Nếu khớp → Đăng nhập thành công
           Nếu không khớp → Từ chối
   ```

3. **Tại sao mã phải khớp?**
   - Server tính mã dựa trên: secret key (trong database) + thời gian hiện tại
   - App tính mã dựa trên: secret key (trong app) + thời gian hiện tại
   - Nếu secret key giống nhau → Mã sẽ giống nhau
   - Nếu secret key khác nhau → Mã sẽ khác nhau

**Luồng xử lý:**
```
Bước 1: User nhập mã 2FA: "789012"
        ↓
Bước 2: Hệ thống verify mã
        ├─ Mã sai → ❌ TỪ CHỐI
        │  "Invalid authenticator code."
        │
        └─ Mã đúng → ✅ Đăng nhập thành công
           ↓
Bước 3: Merge giỏ hàng (nếu có)
        ↓
Bước 4: Regenerate session (bảo mật)
        ↓
Bước 5: Redirect theo role
        ├─ Admin/Staff → /Admin/Dashboard
        └─ Customer → Trang chủ
```

---

## 🔄 Cơ Chế Hoạt Động Của TOTP (Time-based One-Time Password)

### TOTP là gì?

**TOTP** = Time-based One-Time Password (Mật khẩu một lần dựa trên thời gian)

**Cách hoạt động:**
1. **Secret Key:** Mã bí mật được chia sẻ giữa server và app
2. **Timestamp:** Thời gian hiện tại (tính bằng số giây từ 1/1/1970)
3. **Thuật toán:** HMAC-SHA1 (mã hóa secret key + timestamp)
4. **Kết quả:** Mã 6 số, thay đổi mỗi 30 giây

**Ví dụ:**
```
Thời gian: 10:00:00
Timestamp: 1705296000 (số giây)
Secret Key: "ABCDEFGHIJKLMNOP"

Tính toán:
1. Kết hợp: secret key + timestamp
2. Mã hóa bằng HMAC-SHA1
3. Lấy 6 số cuối
4. Mã 2FA: 123456

30 giây sau (10:00:30):
Timestamp: 1705296030
→ Mã 2FA mới: 789012 (thay đổi)
```

### Tại sao mã thay đổi mỗi 30 giây?

**Lý do:**
1. **Bảo mật:** Nếu ai đó thấy mã, mã sẽ hết hạn sau 30 giây
2. **Đồng bộ:** Server và app đều tính mã dựa trên thời gian
3. **Tiêu chuẩn:** TOTP là tiêu chuẩn quốc tế (RFC 6238)

**Ví dụ:**
```
10:00:00 → Mã: 123456
10:00:15 → Mã: 123456 (vẫn còn hạn)
10:00:30 → Mã: 789012 (thay đổi)
10:00:45 → Mã: 789012 (vẫn còn hạn)
10:01:00 → Mã: 345678 (thay đổi)
```

### Tại sao mã phải khớp?

**Nguyên tắc:**
- Server và app đều có cùng secret key
- Server và app đều tính mã dựa trên thời gian hiện tại
- Nếu secret key giống nhau và thời gian giống nhau → Mã sẽ giống nhau

**Ví dụ:**
```
Server:
- Secret Key: "ABCDEFGHIJKLMNOP"
- Thời gian: 10:00:00
- Tính mã: 123456

App (trên điện thoại):
- Secret Key: "ABCDEFGHIJKLMNOP" (giống server)
- Thời gian: 10:00:00 (giống server)
- Tính mã: 123456 (giống server)

→ Mã khớp → Đăng nhập thành công ✅
```

**Nếu secret key khác nhau:**
```
Server:
- Secret Key: "ABCDEFGHIJKLMNOP"
- Tính mã: 123456

App:
- Secret Key: "XYZ123456789" (khác server)
- Tính mã: 789012 (khác server)

→ Mã không khớp → Đăng nhập thất bại ❌
```

---

## 📊 Sơ Đồ Luồng Hoàn Chỉnh

### Luồng bật 2FA:

```
┌─────────────────────────────────────────────────────────────┐
│ 1. User truy cập trang quản lý 2FA                          │
│    URL: /Identity/Account/Manage/TwoFactorAuthentication    │
│    → Hiển thị trạng thái 2FA                                │
└────────────────────┬────────────────────────────────────────┘
                     │
                     ▼
┌─────────────────────────────────────────────────────────────┐
│ 2. User click "Bật 2FA"                                     │
│    → Redirect đến: /Identity/Account/Manage/EnableAuthenticator │
└────────────────────┬────────────────────────────────────────┘
                     │
                     ▼
┌─────────────────────────────────────────────────────────────┐
│ 3. Hệ thống tạo secret key và QR code                       │
│    - Tạo secret key: "ABCDEFGHIJKLMNOP"                     │
│    - Tạo QR code URL                                        │
│    - Hiển thị QR code trên màn hình                         │
└────────────────────┬────────────────────────────────────────┘
                     │
                     ▼
┌─────────────────────────────────────────────────────────────┐
│ 4. User scan QR code bằng app Authenticator                 │
│    - Mở app Google Authenticator                            │
│    - Scan QR code                                           │
│    - App lưu secret key                                     │
│    - App bắt đầu tạo mã 6 số                                │
└────────────────────┬────────────────────────────────────────┘
                     │
                     ▼
┌─────────────────────────────────────────────────────────────┐
│ 5. User nhập mã từ app để xác nhận                          │
│    - Xem mã trong app: "123456"                             │
│    - Nhập mã vào website                                    │
│    - Hệ thống verify mã                                     │
└────────────────────┬────────────────────────────────────────┘
                     │
         ┌───────────┴───────────┐
         │                       │
         ▼                       ▼
┌──────────────────┐   ┌──────────────────┐
│ 6a. Mã SAI       │   │ 6b. Mã ĐÚNG     │
│                  │   │                  │
│ TwoFactorEnabled │   │ TwoFactorEnabled │
│ = false          │   │ = true           │
│                  │   │                  │
│ ❌ 2FA chưa bật  │   │ ✅ 2FA đã bật    │
│    Yêu cầu nhập  │   │    Tạo backup    │
│    lại mã        │   │    codes         │
└──────────────────┘   └──────────────────┘
```

### Luồng đăng nhập với 2FA:

```
┌─────────────────────────────────────────────────────────────┐
│ 1. User nhập email + password                                │
│    Email: nguyenvana@gmail.com                               │
│    Password: MyPassword123!                                  │
└────────────────────┬────────────────────────────────────────┘
                     │
                     ▼
┌─────────────────────────────────────────────────────────────┐
│ 2. Hệ thống kiểm tra password                                │
│    ├─ Password sai → ❌ TỪ CHỐI                              │
│    └─ Password đúng → Tiếp tục                               │
└────────────────────┬────────────────────────────────────────┘
                     │
                     ▼
┌─────────────────────────────────────────────────────────────┐
│ 3. Kiểm tra TwoFactorEnabled                                 │
│    ├─ TwoFactorEnabled = false → ✅ Đăng nhập thành công    │
│    └─ TwoFactorEnabled = true → Yêu cầu mã 2FA              │
└────────────────────┬────────────────────────────────────────┘
                     │
                     ▼
┌─────────────────────────────────────────────────────────────┐
│ 4. Redirect đến trang nhập mã 2FA                            │
│    URL: /Identity/Account/LoginWith2fa                        │
│    → Hiển thị form nhập mã 2FA                              │
└────────────────────┬────────────────────────────────────────┘
                     │
                     ▼
┌─────────────────────────────────────────────────────────────┐
│ 5. User mở app Authenticator và nhập mã                      │
│    - Mở app Google Authenticator                             │
│    - Xem mã: "789012"                                        │
│    - Nhập mã vào website                                     │
└────────────────────┬────────────────────────────────────────┘
                     │
                     ▼
┌─────────────────────────────────────────────────────────────┐
│ 6. Hệ thống verify mã 2FA                                    │
│    ├─ Mã sai → ❌ TỪ CHỐI                                   │
│    │  "Invalid authenticator code."                          │
│    │                                                          │
│    └─ Mã đúng → ✅ Đăng nhập thành công                     │
│       - Merge giỏ hàng                                       │
│       - Regenerate session                                   │
│       - Redirect theo role                                   │
└─────────────────────────────────────────────────────────────┘
```

---

## ❓ Câu Hỏi Thường Gặp (FAQ)

### Q1: Tại sao cần 2FA? Mật khẩu mạnh không đủ sao?

**A:** Mật khẩu mạnh vẫn có thể bị lộ:
- Bị lộ trong data breach (rò rỉ dữ liệu)
- Bị keylogger (phần mềm ghi lại phím gõ)
- Bị phishing (lừa đảo)
- Bị đoán (nếu dùng mật khẩu yếu)

**Với 2FA:**
- Ngay cả khi ai đó biết mật khẩu
- Họ vẫn cần mã 2FA từ điện thoại của bạn
- Nếu không có điện thoại → Không thể đăng nhập
- Tài khoản an toàn hơn nhiều!

**Ví dụ:**
```
❌ Chỉ có mật khẩu:
- Attacker biết mật khẩu → Đăng nhập được → Chiếm tài khoản

✅ Có 2FA:
- Attacker biết mật khẩu → Vẫn cần mã 2FA
- Attacker không có điện thoại → Không thể đăng nhập
- Tài khoản an toàn!
```

### Q2: Mất điện thoại thì sao?

**A:** Dùng Backup Codes:
1. Khi bật 2FA, bạn nhận được 10 mã backup
2. Lưu mã backup ở nơi an toàn (giấy, file, password manager)
3. Khi mất điện thoại, dùng mã backup để đăng nhập
4. Sau khi đăng nhập, tắt 2FA cũ và bật lại 2FA mới

**Ví dụ:**
```
1. Bạn mất điện thoại
2. Bạn lấy mã backup: "A1B2-C3D4"
3. Đăng nhập với email + password + mã backup
4. Đăng nhập thành công
5. Tắt 2FA cũ (vì secret key cũ vẫn trong điện thoại cũ)
6. Bật lại 2FA mới (scan QR code mới với điện thoại mới)
```

### Q3: Mã 2FA có thể bị hack không?

**A:** Rất khó, vì:
- Mã thay đổi mỗi 30 giây → Không thể dùng mã cũ
- Mã chỉ có trong app (trên điện thoại của bạn)
- Secret key được mã hóa trong database
- Cần cả mật khẩu + mã 2FA mới đăng nhập được

**Ví dụ:**
```
Attacker cố hack:
1. Attacker thấy mã: "123456" (lúc 10:00:00)
2. Attacker cố dùng mã lúc 10:01:00
3. Mã đã thay đổi → "789012" (khác mã cũ)
4. Attacker thất bại!

Giống như mã OTP:
- Mã OTP có hạn 2 phút
- Sau 2 phút, mã không dùng được nữa
- Mã 2FA có hạn 30 giây → An toàn hơn!
```

### Q4: Tại sao mã thay đổi mỗi 30 giây?

**A:** Để bảo mật:
- Nếu ai đó thấy mã, mã sẽ hết hạn sau 30 giây
- Không thể dùng mã cũ
- Tiêu chuẩn TOTP quy định 30 giây

**Ví dụ:**
```
10:00:00 → Mã: 123456
10:00:15 → Mã: 123456 (vẫn còn hạn, có thể dùng)
10:00:30 → Mã: 789012 (thay đổi, mã cũ không dùng được)
10:00:45 → Mã: 789012 (vẫn còn hạn, có thể dùng)
10:01:00 → Mã: 345678 (thay đổi, mã cũ không dùng được)
```

### Q5: Có thể tắt 2FA không?

**A:** Có, nhưng không nên:
1. Truy cập: `/Identity/Account/Manage/TwoFactorAuthentication`
2. Click "Tắt 2FA"
3. Xác nhận tắt 2FA

**Lưu ý:**
- Tắt 2FA → Tài khoản kém an toàn hơn
- Chỉ nên tắt khi thực sự cần thiết
- Nên bật lại càng sớm càng tốt

---

## 🎯 Tóm Tắt Cho Người Mới Bắt Đầu

### 2FA là gì?

**2FA = Xác thực 2 yếu tố:**
- Yếu tố 1: Mật khẩu (cái bạn biết)
- Yếu tố 2: Mã từ app Authenticator (cái bạn có - điện thoại)

### Tại sao cần 2FA?

**Bảo vệ tài khoản tốt hơn:**
- Ngay cả khi ai đó biết mật khẩu
- Họ vẫn cần mã 2FA từ điện thoại của bạn
- Nếu không có điện thoại → Không thể đăng nhập
- Tài khoản an toàn hơn nhiều!

### Cách hoạt động:

```
1. Bật 2FA:
   - Scan QR code bằng app Authenticator
   - Nhập mã để xác nhận
   - 2FA được bật

2. Đăng nhập với 2FA:
   - Nhập email + password
   - Nhập mã 2FA từ app
   - Đăng nhập thành công
```

### Ví dụ thực tế:

**Giống như cửa nhà có 2 khóa:**
- Khóa 1: Mật khẩu (cái bạn biết)
- Khóa 2: Mã 2FA (cái bạn có - điện thoại)
- Cần CẢ HAI mới mở được cửa

**Hoặc giống như rút tiền ATM:**
- Yếu tố 1: Thẻ ATM (cái bạn có)
- Yếu tố 2: Mã PIN (cái bạn biết)
- Cần CẢ HAI mới rút được tiền

---

## Kết luận

**2FA là gì?**
- Xác thực 2 yếu tố: Mật khẩu + Mã từ app Authenticator
- Thêm một lớp bảo mật thứ 2 sau mật khẩu

**Tại sao cần 2FA?**
- Bảo vệ tài khoản tốt hơn
- Ngay cả khi ai đó biết mật khẩu, họ vẫn không thể đăng nhập (thiếu mã 2FA)

**Cách hoạt động:**
- Bật 2FA: Scan QR code → Nhập mã xác nhận
- Đăng nhập: Nhập password → Nhập mã 2FA → Đăng nhập thành công

**Lưu ý quan trọng:**
- Mã 2FA thay đổi mỗi 30 giây
- Phải lưu backup codes ở nơi an toàn
- Không nên tắt 2FA (trừ khi thực sự cần thiết)

