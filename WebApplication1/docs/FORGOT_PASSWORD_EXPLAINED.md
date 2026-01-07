# Giải Thích Chức Năng Quên Mật Khẩu (Forgot Password) - Cho Người Mới Bắt Đầu

## Câu hỏi

**Quên mật khẩu là gì? Tại sao cần token? Cách hoạt động như thế nào?**

## Trả lời ngắn gọn

**Quên mật khẩu** là chức năng cho phép user đặt lại mật khẩu khi quên:
- User nhập email → Hệ thống gửi email chứa link đặt lại mật khẩu
- User click link → Nhập mật khẩu mới
- Hệ thống đặt lại mật khẩu → User đăng nhập với mật khẩu mới

**Tại sao cần token?**
- Bảo mật: Chỉ user có email mới nhận được link
- Thời gian hạn: Token hết hạn sau 5 phút
- Một lần sử dụng: Token chỉ dùng được 1 lần

---

## 📚 Khái Niệm Cơ Bản (Cho Người Mới)

### 1. Quên mật khẩu là gì?

**Quên mật khẩu** là chức năng cho phép user đặt lại mật khẩu khi quên:
- User không nhớ mật khẩu cũ
- User nhập email → Hệ thống gửi link đặt lại mật khẩu
- User click link → Đặt mật khẩu mới

**Ví dụ thực tế:**
```
Giống như reset mật khẩu email:
- Bạn quên mật khẩu Gmail
- Bạn nhập email → Gmail gửi link reset
- Bạn click link → Đặt mật khẩu mới
```

### 2. Token là gì?

**Token** là chuỗi ký tự đặc biệt dùng để xác thực:
- Token được tạo ngẫu nhiên (không thể đoán được)
- Token được gửi qua email (chỉ user có email mới nhận được)
- Token có thời gian hạn (hết hạn sau 5 phút)
- Token chỉ dùng được 1 lần (sau khi dùng sẽ vô hiệu)

**Ví dụ:**
```
Token: "CfDJ8Kx9#mP2$vL8@xyz123..."
- Không thể đoán được
- Chỉ có trong email
- Hết hạn sau 5 phút
- Dùng 1 lần rồi vô hiệu
```

### 3. Tại sao cần token?

**Bảo mật:**
- Chỉ user có email mới nhận được link
- Attacker không thể đoán được token
- Token hết hạn sau 5 phút (giảm rủi ro nếu email bị lộ)
- Token chỉ dùng được 1 lần (ngăn attacker dùng lại)

**Ví dụ:**
```
❌ Không có token:
- Attacker có thể đoán link reset
- Attacker có thể reset mật khẩu của user khác

✅ Có token:
- Attacker không thể đoán được token
- Chỉ user có email mới nhận được token
- Token hết hạn sau 5 phút
- Token chỉ dùng được 1 lần
```

### 4. Rate Limiting là gì?

**Rate Limiting** là giới hạn số lần yêu cầu trong một khoảng thời gian:
- Chống brute force attack (thử nhiều email)
- Chống email enumeration (tìm email hợp lệ)
- Bảo vệ hệ thống khỏi spam

**Ví dụ:**
```
Rate limiting:
- Tối đa 3 lần yêu cầu reset password cho 1 email trong 15 phút
- Tối đa 5 lần yêu cầu reset password từ 1 IP trong 15 phút
- Nếu vượt quá → Phải đợi 15 phút
```

---

## 🔍 Giải Thích Từng Bước Chi Tiết

### Bước 1: User nhập email và yêu cầu reset password

**Ví dụ thực tế:**
User quên mật khẩu, truy cập trang "Quên mật khẩu" và nhập email.

**File:** `Areas/Identity/Pages/Account/ForgotPassword.cshtml.cs`

```csharp
// Dòng 64-69: Xử lý khi user submit form
public async Task<IActionResult> OnPostAsync()
{
    if (!ModelState.IsValid)
    {
        return Page();  // Hiển thị lại form với lỗi validation
    }
```

**Form có field:**
- `Email` - Email của user (bắt buộc, phải đúng format)

**Giải thích:**
- `ModelState.IsValid` kiểm tra email đã nhập và đúng format chưa
- Nếu không hợp lệ → Hiển thị lại form với lỗi
- Nếu hợp lệ → Tiếp tục

### Bước 2: Rate Limiting - Kiểm tra số lần yêu cầu

**Ví dụ thực tế:**
Hệ thống kiểm tra user đã yêu cầu reset password quá nhiều lần chưa.

**File:** `Areas/Identity/Pages/Account/ForgotPassword.cshtml.cs`

```csharp
// Dòng 25-28: Rate limiting constants
private const int MAX_ATTEMPTS_PER_EMAIL = 3;  // Tối đa 3 lần cho 1 email
private const int MAX_ATTEMPTS_PER_IP = 5;     // Tối đa 5 lần cho 1 IP
private const int TIME_WINDOW_MINUTES = 15;    // Trong 15 phút

// Dòng 71-102: Kiểm tra rate limiting
var clientIp = HttpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown";
var normalizedEmail = Input.Email?.Trim().ToLowerInvariant() ?? string.Empty;

// Rate limiting: Check per email
var emailCacheKey = $"forgot_password_email_{normalizedEmail}";
var emailAttempts = _cache.Get<int>(emailCacheKey);

if (emailAttempts >= MAX_ATTEMPTS_PER_EMAIL)
{
    _logger.LogWarning(
        "Password reset rate limit exceeded for email: {Email} from IP: {IP}. Attempts: {Attempts}",
        normalizedEmail, clientIp, emailAttempts);
    
    // Không tiết lộ rate limiting - hiển thị thông báo giống như email không tồn tại
    return RedirectToPage("./ForgotPasswordConfirmation");
}

// Rate limiting: Check per IP
var ipCacheKey = $"forgot_password_ip_{clientIp}";
var ipAttempts = _cache.Get<int>(ipCacheKey);

if (ipAttempts >= MAX_ATTEMPTS_PER_IP)
{
    _logger.LogWarning(
        "Password reset rate limit exceeded for IP: {IP}. Attempts: {Attempts}",
        clientIp, ipAttempts);
    
    ModelState.AddModelError(string.Empty, 
        $"Bạn đã yêu cầu quá nhiều lần. Vui lòng thử lại sau {TIME_WINDOW_MINUTES} phút.");
    return Page();
}
```

**Giải thích chi tiết:**

1. **Rate limiting per email:**
   - Tối đa 3 lần yêu cầu reset password cho 1 email trong 15 phút
   - Nếu vượt quá → Redirect đến trang xác nhận (không tiết lộ lỗi)

2. **Rate limiting per IP:**
   - Tối đa 5 lần yêu cầu reset password từ 1 IP trong 15 phút
   - Nếu vượt quá → Hiển thị thông báo lỗi

3. **Tại sao cần rate limiting?**
   - Chống brute force attack: Attacker thử nhiều email
   - Chống email enumeration: Attacker tìm email hợp lệ
   - Bảo vệ hệ thống khỏi spam

**Ví dụ:**
```
User yêu cầu reset password:
- Lần 1: user@gmail.com → ✅ Cho phép
- Lần 2: user@gmail.com → ✅ Cho phép
- Lần 3: user@gmail.com → ✅ Cho phép
- Lần 4: user@gmail.com → ❌ Từ chối (vượt quá 3 lần trong 15 phút)
```

### Bước 3: Kiểm tra user có tồn tại không

**Ví dụ thực tế:**
Hệ thống kiểm tra email có tồn tại trong database không.

**File:** `Areas/Identity/Pages/Account/ForgotPassword.cshtml.cs`

```csharp
// Dòng 109-130: Kiểm tra user có tồn tại không
var user = await _userManager.FindByEmailAsync(Input.Email);
if (user == null)
{
    // KHÔNG tiết lộ email không tồn tại (bảo mật)
    // Vẫn tăng rate limit counter để chống enumeration
    _cache.Set(emailCacheKey, emailAttempts + 1, TimeSpan.FromMinutes(TIME_WINDOW_MINUTES));
    _cache.Set(ipCacheKey, ipAttempts + 1, TimeSpan.FromMinutes(TIME_WINDOW_MINUTES));
    
    return RedirectToPage("./ForgotPasswordConfirmation");
}

// Kiểm tra email đã được xác nhận chưa (bảo mật tốt hơn)
if (!(await _userManager.IsEmailConfirmedAsync(user)))
{
    _logger.LogWarning(
        "Password reset attempted for unconfirmed email: {Email} from IP: {IP}",
        normalizedEmail, clientIp);
    _cache.Set(emailCacheKey, emailAttempts + 1, TimeSpan.FromMinutes(TIME_WINDOW_MINUTES));
    _cache.Set(ipCacheKey, ipAttempts + 1, TimeSpan.FromMinutes(TIME_WINDOW_MINUTES));
    // Không tiết lộ email chưa được xác nhận
    return RedirectToPage("./ForgotPasswordConfirmation");
}
```

**Giải thích chi tiết:**

1. **`FindByEmailAsync(Input.Email)` làm gì?**
   ```
   Bước 1: Tìm user trong database
           SELECT * FROM AspNetUsers WHERE Email = 'user@gmail.com'
   
   Bước 2: Nếu tìm thấy → Trả về user
           Nếu không tìm thấy → Trả về null
   ```

2. **Tại sao không tiết lộ email không tồn tại?**
   - Chống email enumeration attack
   - Attacker không thể biết email nào hợp lệ
   - Luôn hiển thị thông báo giống nhau (dù email có tồn tại hay không)

3. **Tại sao chỉ reset password cho email đã xác nhận?**
   - Bảo mật: Chỉ user đã xác nhận email mới có quyền reset password
   - Ngăn attacker reset password của user chưa xác nhận email

**Ví dụ:**
```
❌ Tiết lộ email không tồn tại:
- Attacker thử: "attacker@gmail.com" → "Email không tồn tại"
- Attacker thử: "user@gmail.com" → "Email đã được gửi"
- Attacker biết: "user@gmail.com" là email hợp lệ!

✅ Không tiết lộ:
- Attacker thử: "attacker@gmail.com" → "Email đã được gửi" (giả)
- Attacker thử: "user@gmail.com" → "Email đã được gửi" (thật)
- Attacker không biết email nào hợp lệ!
```

### Bước 4: Tạo password reset token

**Ví dụ thực tế:**
Hệ thống tạo token để reset password.

**File:** `Areas/Identity/Pages/Account/ForgotPassword.cshtml.cs`

```csharp
// Dòng 132-139: Tạo password reset token
var code = await _userManager.GeneratePasswordResetTokenAsync(user);
code = WebEncoders.Base64UrlEncode(Encoding.UTF8.GetBytes(code));
var callbackUrl = Url.Page(
    "/Account/ResetPassword",
    pageHandler: null,
    values: new { area = "Identity", code, email = Input.Email },
    protocol: Request.Scheme);
```

**Giải thích chi tiết:**

1. **`GeneratePasswordResetTokenAsync(user)` làm gì?**
   ```
   Bước 1: Tạo token ngẫu nhiên (không thể đoán được)
           Token: "CfDJ8Kx9#mP2$vL8@xyz123..."
   
   Bước 2: Mã hóa token với user ID và timestamp
           EncryptedToken = Encrypt(Token + UserId + Timestamp)
   
   Bước 3: Trả về token đã mã hóa
   ```

2. **`Base64UrlEncode(...)` làm gì?**
   - Mã hóa token để có thể truyền qua URL
   - Base64Url = Base64 nhưng an toàn cho URL (không có ký tự đặc biệt)

3. **`callbackUrl` là gì?**
   - URL user sẽ click để reset password
   - Ví dụ: `https://yoursite.com/Identity/Account/ResetPassword?code=xyz...&email=user@gmail.com`

**Cấu hình token expiration:**

**File:** `Program.cs`

```csharp
// Dòng 90-95: Cấu hình token expiration
builder.Services.Configure<DataProtectionTokenProviderOptions>(options =>
{
    // Token reset password hết hạn sau 5 phút (bảo mật rất cao)
    options.TokenLifespan = TimeSpan.FromMinutes(5);
});
```

**Giải thích:**
- Token hết hạn sau 5 phút
- Bảo mật: Giảm rủi ro nếu email bị lộ
- User phải click link trong vòng 5 phút

**Token trông như thế nào?**

```
Token gốc (trước khi encode):
"CfDJ8Kx9#mP2$vL8@xyz123..."

Token sau khi Base64UrlEncode:
"Q2ZEQjhLeDkjbVAyJHZMOC4uLnh5ejEyMy4uLg=="

URL hoàn chỉnh:
https://yoursite.com/Identity/Account/ResetPassword?code=Q2ZEQjhLeDkjbVAyJHZMOC4uLnh5ejEyMy4uLg==&email=user@gmail.com
```

### Bước 5: Gửi email với link reset password

**Ví dụ thực tế:**
Hệ thống gửi email chứa link reset password.

**File:** `Areas/Identity/Pages/Account/ForgotPassword.cshtml.cs`

```csharp
// Dòng 145-172: Nội dung email
var emailBody = $@"
    <div style='font-family: Arial, sans-serif; max-width: 600px; margin: 0 auto;'>
        <h2 style='color: #ce010b;'>Đặt Lại Mật Khẩu</h2>
        <p>Xin chào,</p>
        <p>Chúng tôi nhận được yêu cầu đặt lại mật khẩu cho tài khoản của bạn.</p>
        <p>Vui lòng nhấp vào liên kết bên dưới để đặt lại mật khẩu:</p>
        <p style='margin: 20px 0;'>
            <a href='{HtmlEncoder.Default.Encode(callbackUrl)}' 
               style='background-color: #ce010b; color: white; padding: 12px 24px; 
                      text-decoration: none; border-radius: 5px; display: inline-block;'>
                Đặt Lại Mật Khẩu
            </a>
        </p>
        <p>Hoặc sao chép và dán liên kết sau vào trình duyệt:</p>
        <p style='word-break: break-all; color: #666;'>{HtmlEncoder.Default.Encode(callbackUrl)}</p>
        <p><strong>Lưu ý quan trọng:</strong></p>
        <ul>
            <li>Liên kết này sẽ hết hạn sau <strong>5 phút</strong>.</li>
            <li>Liên kết chỉ có thể sử dụng <strong>một lần duy nhất</strong>.</li>
            <li>Nếu bạn không yêu cầu đặt lại mật khẩu, vui lòng bỏ qua email này.</li>
        </ul>
        <p>Nếu bạn không yêu cầu đặt lại mật khẩu, vui lòng bỏ qua email này.</p>
        <hr style='border: none; border-top: 1px solid #eee; margin: 20px 0;' />
        <p style='color: #999; font-size: 12px;'>
            Email này được gửi tự động, vui lòng không trả lời.
        </p>
    </div>";

// Dòng 174-195: Gửi email
try
{
    await _emailSender.SendEmailAsync(
        Input.Email,
        "Đặt Lại Mật Khẩu - PickleBall Store",
        emailBody);

    _logger.LogInformation(
        "Password reset email sent successfully to: {Email}",
        normalizedEmail);
}
catch (Exception ex)
{
    _logger.LogError(ex,
        "Failed to send password reset email to: {Email}",
        normalizedEmail);
    
    // Không tiết lộ lỗi gửi email - vẫn redirect đến trang xác nhận
}

// Dòng 195: Redirect đến trang xác nhận
return RedirectToPage("./ForgotPasswordConfirmation");
```

**Giải thích chi tiết:**

1. **Nội dung email:**
   - Tiêu đề: "Đặt Lại Mật Khẩu - PickleBall Store"
   - Link reset password (button và text)
   - Lưu ý: Token hết hạn sau 5 phút, chỉ dùng được 1 lần

2. **Tại sao không tiết lộ lỗi gửi email?**
   - Bảo mật: Attacker không thể biết email có tồn tại hay không
   - Luôn hiển thị thông báo giống nhau

3. **`HtmlEncoder.Default.Encode(...)` làm gì?**
   - Mã hóa HTML để chống XSS attack
   - Đảm bảo URL an toàn trong email

**Email bạn nhận được trông như thế nào?**

```
┌─────────────────────────────────────────────────────────────┐
│ Từ: PickleBall Store <noreply@pickleballstore.com>          │
│ Đến: user@gmail.com                                         │
│ Tiêu đề: Đặt Lại Mật Khẩu - PickleBall Store              │
├─────────────────────────────────────────────────────────────┤
│                                                             │
│ Đặt Lại Mật Khẩu                                            │
│                                                             │
│ Xin chào,                                                   │
│                                                             │
│ Chúng tôi nhận được yêu cầu đặt lại mật khẩu cho tài khoản │
│ của bạn.                                                    │
│                                                             │
│ Vui lòng nhấp vào liên kết bên dưới để đặt lại mật khẩu:  │
│                                                             │
│ [Đặt Lại Mật Khẩu]                                          │
│                                                             │
│ Hoặc sao chép và dán liên kết sau vào trình duyệt:         │
│ https://yoursite.com/Identity/Account/ResetPassword?       │
│ code=Q2ZEQjhLeDkjbVAyJHZMOC4uLnh5ejEyMy4uLg==&             │
│ email=user@gmail.com                                        │
│                                                             │
│ Lưu ý quan trọng:                                           │
│ • Liên kết này sẽ hết hạn sau 5 phút.                      │
│ • Liên kết chỉ có thể sử dụng một lần duy nhất.            │
│ • Nếu bạn không yêu cầu đặt lại mật khẩu, vui lòng bỏ qua │
│   email này.                                                │
│                                                             │
│ Email này được gửi tự động, vui lòng không trả lời.        │
└─────────────────────────────────────────────────────────────┘
```

### Bước 6: User click link reset password

**Ví dụ thực tế:**
User nhận email, click link reset password.

**File:** `Areas/Identity/Pages/Account/ResetPassword.cshtml.cs`

```csharp
// Dòng 96-111: Xử lý khi user truy cập link reset password
public IActionResult OnGet(string code = null, string email = null)
{
    if (code == null)
    {
        return BadRequest("A code must be supplied for password reset.");
    }
    else
    {
        Input = new InputModel
        {
            Code = Encoding.UTF8.GetString(WebEncoders.Base64UrlDecode(code)),
            Email = email  // Lấy email từ query string
        };
        return Page();  // Hiển thị form nhập mật khẩu mới
    }
}
```

**Giải thích chi tiết:**

1. **`Base64UrlDecode(code)` làm gì?**
   - Giải mã token từ Base64Url về dạng gốc
   - Token: `"Q2ZEQjhLeDkjbVAyJHZMOC4uLnh5ejEyMy4uLg=="` → `"CfDJ8Kx9#mP2$vL8@xyz123..."`

2. **Form hiển thị:**
   - Email: `user@gmail.com` (từ query string, không cho sửa)
   - Mật khẩu mới: (user nhập)
   - Xác nhận mật khẩu mới: (user nhập)

**View hiển thị:**
```
┌─────────────────────────────────────────────────────────────┐
│  Đặt Lại Mật Khẩu                                           │
│                                                             │
│  Email: user@gmail.com (không cho sửa)                      │
│                                                             │
│  Mật khẩu mới: [________________]                           │
│  Xác nhận mật khẩu mới: [________________]                  │
│                                                             │
│  [Đặt Lại Mật Khẩu]                                         │
└─────────────────────────────────────────────────────────────┘
```

### Bước 7: User nhập mật khẩu mới và submit

**Ví dụ thực tế:**
User nhập mật khẩu mới và click "Đặt Lại Mật Khẩu".

**File:** `Areas/Identity/Pages/Account/ResetPassword.cshtml.cs`

```csharp
// Dòng 113-255: Xử lý khi user submit form
public async Task<IActionResult> OnPostAsync()
{
    if (!ModelState.IsValid)
    {
        return Page();  // Hiển thị lại form với lỗi validation
    }

    // Rate limiting: Check per email
    var emailCacheKey = $"reset_password_email_{normalizedEmail}";
    var emailAttempts = _cache.Get<int>(emailCacheKey);
    
    if (emailAttempts >= MAX_ATTEMPTS_PER_EMAIL)  // Tối đa 5 lần
    {
        ModelState.AddModelError(string.Empty, 
            $"Bạn đã thử đặt lại mật khẩu quá nhiều lần. Vui lòng thử lại sau {TIME_WINDOW_MINUTES} phút.");
        return Page();
    }

    // Rate limiting: Check per IP
    var ipCacheKey = $"reset_password_ip_{clientIp}";
    var ipAttempts = _cache.Get<int>(ipCacheKey);
    
    if (ipAttempts >= MAX_ATTEMPTS_PER_IP)  // Tối đa 10 lần
    {
        ModelState.AddModelError(string.Empty, 
            $"Bạn đã thử quá nhiều lần. Vui lòng thử lại sau {TIME_WINDOW_MINUTES} phút.");
        return Page();
    }

    // Kiểm tra user có tồn tại không
    var user = await _userManager.FindByEmailAsync(Input.Email);
    if (user == null)
    {
        // Không tiết lộ email không tồn tại
        _cache.Set(emailCacheKey, emailAttempts + 1, TimeSpan.FromMinutes(TIME_WINDOW_MINUTES));
        _cache.Set(ipCacheKey, ipAttempts + 1, TimeSpan.FromMinutes(TIME_WINDOW_MINUTES));
        return RedirectToPage("./ResetPasswordConfirmation");
    }

    // Kiểm tra token đã được sử dụng chưa (đảm bảo chỉ dùng một lần)
    var tokenUsedKey = $"password_reset_token_used_{normalizedEmail}_{Input.Code}";
    if (_cache.TryGetValue(tokenUsedKey, out bool _))
    {
        _logger.LogWarning(
            "Password reset token already used for email: {Email} from IP: {IP}",
            normalizedEmail, clientIp);
        ModelState.AddModelError(string.Empty, 
            "Liên kết đặt lại mật khẩu đã được sử dụng. Vui lòng yêu cầu liên kết mới.");
        return Page();
    }
```

**Giải thích chi tiết:**

1. **Rate limiting:**
   - Tối đa 5 lần thử reset password cho 1 email trong 15 phút
   - Tối đa 10 lần thử reset password từ 1 IP trong 15 phút

2. **Kiểm tra token đã được sử dụng:**
   - Token chỉ dùng được 1 lần
   - Nếu đã dùng → Hiển thị lỗi "Liên kết đã được sử dụng"

3. **Tại sao cần kiểm tra token đã dùng?**
   - Bảo mật: Ngăn attacker dùng lại token nếu email bị lộ
   - Token chỉ hợp lệ 1 lần → Sau khi dùng sẽ vô hiệu

### Bước 8: Reset password

**Ví dụ thực tế:**
Hệ thống reset password với token và mật khẩu mới.

**File:** `Areas/Identity/Pages/Account/ResetPassword.cshtml.cs`

```csharp
// Dòng 179-240: Reset password
var result = await _userManager.ResetPasswordAsync(user, Input.Code, Input.Password);
if (result.Succeeded)
{
    // Đánh dấu token đã được sử dụng (lưu trong cache với thời gian hết hạn = token expiration)
    _cache.Set(tokenUsedKey, true, TimeSpan.FromMinutes(5));

    // Increment rate limit counters
    _cache.Set(emailCacheKey, emailAttempts + 1, TimeSpan.FromMinutes(TIME_WINDOW_MINUTES));
    _cache.Set(ipCacheKey, ipAttempts + 1, TimeSpan.FromMinutes(TIME_WINDOW_MINUTES));

    // Cập nhật thông tin user
    user.LastPasswordChangedAt = DateTime.UtcNow;
    user.MustChangePassword = false;  // Không cần đổi mật khẩu nữa
    await _userManager.UpdateAsync(user);

    _logger.LogInformation(
        "Password reset successful for email: {Email} from IP: {IP}",
        normalizedEmail, clientIp);

    // Gửi email thông báo password đã được reset thành công
    try
    {
        var emailBody = $@"
            <div style='font-family: Arial, sans-serif; max-width: 600px; margin: 0 auto;'>
                <h2 style='color: #28a745;'>Mật Khẩu Đã Được Đặt Lại Thành Công</h2>
                <p>Xin chào,</p>
                <p>Mật khẩu cho tài khoản <strong>{normalizedEmail}</strong> đã được đặt lại thành công vào lúc {DateTime.UtcNow.AddHours(7):dd/MM/yyyy HH:mm:ss} (giờ Việt Nam).</p>
                <p><strong>Nếu bạn không thực hiện thao tác này:</strong></p>
                <ul>
                    <li>Vui lòng đăng nhập ngay và đổi lại mật khẩu.</li>
                    <li>Kiểm tra bảo mật tài khoản của bạn.</li>
                    <li>Liên hệ với chúng tôi nếu bạn nghi ngờ có hoạt động đáng ngờ.</li>
                </ul>
                <p><strong>Nếu bạn đã thực hiện thao tác này:</strong></p>
                <p>Bạn có thể bỏ qua email này. Mật khẩu mới của bạn đã được kích hoạt.</p>
                <hr style='border: none; border-top: 1px solid #eee; margin: 20px 0;' />
                <p style='color: #999; font-size: 12px;'>
                    Email này được gửi tự động, vui lòng không trả lời.
                </p>
            </div>";

        var emailSender = HttpContext.RequestServices.GetRequiredService<IEmailSender>();
        await emailSender.SendEmailAsync(
            Input.Email,
            "Mật Khẩu Đã Được Đặt Lại - PickleBall Store",
            emailBody);

        _logger.LogInformation(
            "Password reset notification email sent to: {Email}",
            normalizedEmail);
    }
    catch (Exception ex)
    {
        _logger.LogError(ex,
            "Failed to send password reset notification email to: {Email}",
            normalizedEmail);
        // Không throw exception vì password đã reset thành công
    }

    // Redirect đến trang đăng nhập với email đã điền sẵn
    return RedirectToPage("./Login", new { email = Input.Email, message = "password_reset_success" });
}
```

**Giải thích chi tiết:**

1. **`ResetPasswordAsync(user, code, password)` làm gì?**
   ```
   Bước 1: Giải mã token
           DecryptedToken = Decrypt(Code)
   
   Bước 2: Kiểm tra token hợp lệ
           - Token có đúng cho user này không?
           - Token còn hạn không? (5 phút)
           - Token đã được sử dụng chưa?
   
   Bước 3: Hash mật khẩu mới
           PasswordHash = Hash(Input.Password)
   
   Bước 4: Cập nhật password trong database
           UPDATE AspNetUsers 
           SET PasswordHash = '$2a$11$xyz...'
           WHERE Id = 'user-1'
   
   Bước 5: Token sau khi dùng sẽ vô hiệu
   ```

2. **Cập nhật thông tin user:**
   - `LastPasswordChangedAt` = Thời gian đổi mật khẩu
   - `MustChangePassword = false` = Không cần đổi mật khẩu nữa

3. **Gửi email thông báo:**
   - Thông báo password đã được reset thành công
   - Cảnh báo nếu user không thực hiện thao tác này

4. **Redirect đến trang đăng nhập:**
   - Email đã điền sẵn
   - Thông báo "Mật khẩu đã được đặt lại thành công"

**Database trông như thế nào?**

```
TRƯỚC khi reset password:
Bảng AspNetUsers:
┌─────────────┬──────────────────────┬──────────────────────────────┐
│ Id          │ Email               │ PasswordHash                 │
├─────────────┼──────────────────────┼──────────────────────────────┤
│ user-1      │ user@gmail.com      │ $2a$11$old_password_hash...  │
└─────────────┴──────────────────────┴──────────────────────────────┘

SAU khi reset password:
Bảng AspNetUsers:
┌─────────────┬──────────────────────┬──────────────────────────────┐
│ Id          │ Email               │ PasswordHash                 │
├─────────────┼──────────────────────┼──────────────────────────────┤
│ user-1      │ user@gmail.com      │ $2a$11$new_password_hash...   │
└─────────────┴──────────────────────┴──────────────────────────────┘

Lưu ý: PasswordHash KHÔNG phải là mật khẩu gốc (plaintext)
       Mà là hash (không thể đảo ngược)
```

---

## 🔄 So Sánh: Quên Mật Khẩu vs Đăng Ký vs Email Confirmation

### Giống nhau:

| Điểm | Quên Mật Khẩu | Đăng Ký | Email Confirmation |
|------|---------------|---------|-------------------|
| Gửi email | ✅ | ✅ | ✅ |
| Token | ✅ | ✅ | ✅ |
| Token hết hạn | ✅ (5 phút) | ✅ (5 phút) | ✅ (5 phút) |
| Rate limiting | ✅ | ✅ | ✅ |

### Khác nhau:

| Điểm | Quên Mật Khẩu | Đăng Ký | Email Confirmation |
|------|---------------|---------|-------------------|
| **Mục đích** | Đặt lại mật khẩu | Tạo tài khoản mới | Xác nhận email |
| **User đã tồn tại?** | ✅ (phải có) | ❌ (chưa có) | ✅ (phải có) |
| **Email đã xác nhận?** | ✅ (phải xác nhận) | ❌ (chưa xác nhận) | ❌ (chưa xác nhận) |
| **Token dùng để** | Reset password | Xác nhận email | Xác nhận email |
| **Token dùng mấy lần?** | 1 lần | 1 lần | 1 lần |

### Ví dụ minh họa:

**Quên mật khẩu:**
```
1. User quên mật khẩu
2. User nhập email → Hệ thống gửi link reset password
3. User click link → Nhập mật khẩu mới
4. Hệ thống reset password → User đăng nhập với mật khẩu mới
```

**Đăng ký:**
```
1. User đăng ký → Nhập email + password
2. Hệ thống tạo user (EmailConfirmed = false)
3. Hệ thống gửi link xác nhận email
4. User click link → EmailConfirmed = true
5. User đăng nhập
```

**Email Confirmation:**
```
1. User đăng ký → EmailConfirmed = false
2. Hệ thống gửi link xác nhận email
3. User click link → EmailConfirmed = true
4. User đăng nhập
```

---

## 📊 Sơ Đồ Luồng Hoàn Chỉnh

```
┌─────────────────────────────────────────────────────────────┐
│ 1. User nhập email và yêu cầu reset password              │
│    Trang: /Identity/Account/ForgotPassword                 │
└────────────────────┬────────────────────────────────────────┘
                     │
                     ▼
┌─────────────────────────────────────────────────────────────┐
│ 2. Rate Limiting - Kiểm tra số lần yêu cầu                │
│    ├─ Per email: Tối đa 3 lần trong 15 phút                │
│    └─ Per IP: Tối đa 5 lần trong 15 phút                    │
└────────────────────┬────────────────────────────────────────┘
                     │
                     ▼
┌─────────────────────────────────────────────────────────────┐
│ 3. Kiểm tra user có tồn tại không                          │
│    ├─ Không tồn tại → Redirect đến trang xác nhận (không  │
│    │  tiết lộ lỗi)                                          │
│    └─ Tồn tại → Tiếp tục                                    │
└────────────────────┬────────────────────────────────────────┘
                     │
                     ▼
┌─────────────────────────────────────────────────────────────┐
│ 4. Kiểm tra email đã được xác nhận chưa                    │
│    ├─ Chưa xác nhận → Redirect đến trang xác nhận (không   │
│    │  tiết lộ lỗi)                                          │
│    └─ Đã xác nhận → Tiếp tục                                │
└────────────────────┬────────────────────────────────────────┘
                     │
                     ▼
┌─────────────────────────────────────────────────────────────┐
│ 5. Tạo password reset token                                 │
│    - Token ngẫu nhiên (không thể đoán được)                │
│    - Token hết hạn sau 5 phút                               │
│    - Token chỉ dùng được 1 lần                              │
└────────────────────┬────────────────────────────────────────┘
                     │
                     ▼
┌─────────────────────────────────────────────────────────────┐
│ 6. Gửi email với link reset password                        │
│    - Link: /Identity/Account/ResetPassword?code=...&email=...│
│    - Lưu ý: Token hết hạn sau 5 phút, chỉ dùng được 1 lần  │
└────────────────────┬────────────────────────────────────────┘
                     │
                     ▼
┌─────────────────────────────────────────────────────────────┐
│ 7. User click link reset password                           │
│    - Hiển thị form nhập mật khẩu mới                       │
│    - Email: user@gmail.com (không cho sửa)                 │
└────────────────────┬────────────────────────────────────────┘
                     │
                     ▼
┌─────────────────────────────────────────────────────────────┐
│ 8. User nhập mật khẩu mới và submit                        │
│    - Rate limiting: Tối đa 5 lần cho email, 10 lần cho IP  │
│    - Kiểm tra token đã được sử dụng chưa                    │
└────────────────────┬────────────────────────────────────────┘
                     │
                     ▼
┌─────────────────────────────────────────────────────────────┐
│ 9. Reset password                                           │
│    - Kiểm tra token hợp lệ (đúng user, còn hạn, chưa dùng)│
│    - Hash mật khẩu mới                                      │
│    - Cập nhật password trong database                       │
│    - Đánh dấu token đã được sử dụng                         │
└────────────────────┬────────────────────────────────────────┘
                     │
                     ▼
┌─────────────────────────────────────────────────────────────┐
│ 10. Gửi email thông báo password đã được reset             │
│     - Thông báo thành công                                  │
│     - Cảnh báo nếu user không thực hiện thao tác này       │
└────────────────────┬────────────────────────────────────────┘
                     │
                     ▼
┌─────────────────────────────────────────────────────────────┐
│ 11. Redirect đến trang đăng nhập                            │
│     - Email đã điền sẵn                                     │
│     - Thông báo "Mật khẩu đã được đặt lại thành công"      │
└─────────────────────────────────────────────────────────────┘
```

---

## 🔐 Bảo Mật và Lưu Ý Quan Trọng

### 1. Không tiết lộ email không tồn tại

**Tại sao?**
- Chống email enumeration attack
- Attacker không thể biết email nào hợp lệ
- Luôn hiển thị thông báo giống nhau

**Code:**
```csharp
// Dòng 110-118: Không tiết lộ email không tồn tại
var user = await _userManager.FindByEmailAsync(Input.Email);
if (user == null)
{
    // Vẫn tăng rate limit counter để chống enumeration
    _cache.Set(emailCacheKey, emailAttempts + 1, TimeSpan.FromMinutes(TIME_WINDOW_MINUTES));
    _cache.Set(ipCacheKey, ipAttempts + 1, TimeSpan.FromMinutes(TIME_WINDOW_MINUTES));
    
    // Redirect đến trang xác nhận (không tiết lộ lỗi)
    return RedirectToPage("./ForgotPasswordConfirmation");
}
```

**Ví dụ:**
```
❌ Tiết lộ email không tồn tại:
- Attacker thử: "attacker@gmail.com" → "Email không tồn tại"
- Attacker thử: "user@gmail.com" → "Email đã được gửi"
- Attacker biết: "user@gmail.com" là email hợp lệ!

✅ Không tiết lộ:
- Attacker thử: "attacker@gmail.com" → "Email đã được gửi" (giả)
- Attacker thử: "user@gmail.com" → "Email đã được gửi" (thật)
- Attacker không biết email nào hợp lệ!
```

### 2. Token hết hạn sau 5 phút

**Tại sao?**
- Bảo mật: Giảm rủi ro nếu email bị lộ
- User phải click link trong vòng 5 phút
- Token sau 5 phút sẽ vô hiệu

**Code:**
```csharp
// Program.cs (dòng 90-95)
builder.Services.Configure<DataProtectionTokenProviderOptions>(options =>
{
    // Token reset password hết hạn sau 5 phút (bảo mật rất cao)
    options.TokenLifespan = TimeSpan.FromMinutes(5);
});
```

**Ví dụ:**
```
1. User yêu cầu reset password → Token được tạo (10:00)
2. User nhận email → Click link (10:03) → ✅ Token còn hạn
3. User quên click → Token hết hạn (10:05) → ❌ Token vô hiệu
4. User phải yêu cầu lại
```

### 3. Token chỉ dùng được 1 lần

**Tại sao?**
- Bảo mật: Ngăn attacker dùng lại token nếu email bị lộ
- Token sau khi dùng sẽ vô hiệu
- User phải yêu cầu token mới nếu cần reset lại

**Code:**
```csharp
// Dòng 167-177: Kiểm tra token đã được sử dụng chưa
var tokenUsedKey = $"password_reset_token_used_{normalizedEmail}_{Input.Code}";
if (_cache.TryGetValue(tokenUsedKey, out bool _))
{
    _logger.LogWarning(
        "Password reset token already used for email: {Email} from IP: {IP}",
        normalizedEmail, clientIp);
    ModelState.AddModelError(string.Empty, 
        "Liên kết đặt lại mật khẩu đã được sử dụng. Vui lòng yêu cầu liên kết mới.");
    return Page();
}

// Dòng 182-183: Đánh dấu token đã được sử dụng
_cache.Set(tokenUsedKey, true, TimeSpan.FromMinutes(5));
```

**Ví dụ:**
```
1. User click link reset password → Token được dùng lần 1 → ✅ Thành công
2. User click lại link reset password → Token đã dùng → ❌ Lỗi "Liên kết đã được sử dụng"
3. User phải yêu cầu token mới
```

### 4. Rate Limiting

**Tại sao?**
- Chống brute force attack (thử nhiều email)
- Chống email enumeration (tìm email hợp lệ)
- Bảo vệ hệ thống khỏi spam

**Code:**
```csharp
// Dòng 25-28: Rate limiting constants
private const int MAX_ATTEMPTS_PER_EMAIL = 3;  // Tối đa 3 lần cho 1 email
private const int MAX_ATTEMPTS_PER_IP = 5;     // Tối đa 5 lần cho 1 IP
private const int TIME_WINDOW_MINUTES = 15;    // Trong 15 phút
```

**Ví dụ:**
```
User yêu cầu reset password:
- Lần 1: user@gmail.com → ✅ Cho phép
- Lần 2: user@gmail.com → ✅ Cho phép
- Lần 3: user@gmail.com → ✅ Cho phép
- Lần 4: user@gmail.com → ❌ Từ chối (vượt quá 3 lần trong 15 phút)
- Đợi 15 phút → Có thể yêu cầu lại
```

### 5. Chỉ reset password cho email đã xác nhận

**Tại sao?**
- Bảo mật: Chỉ user đã xác nhận email mới có quyền reset password
- Ngăn attacker reset password của user chưa xác nhận email

**Code:**
```csharp
// Dòng 120-130: Kiểm tra email đã được xác nhận chưa
if (!(await _userManager.IsEmailConfirmedAsync(user)))
{
    _logger.LogWarning(
        "Password reset attempted for unconfirmed email: {Email} from IP: {IP}",
        normalizedEmail, clientIp);
    _cache.Set(emailCacheKey, emailAttempts + 1, TimeSpan.FromMinutes(TIME_WINDOW_MINUTES));
    _cache.Set(ipCacheKey, ipAttempts + 1, TimeSpan.FromMinutes(TIME_WINDOW_MINUTES));
    // Không tiết lộ email chưa được xác nhận
    return RedirectToPage("./ForgotPasswordConfirmation");
}
```

---

## ❓ Câu Hỏi Thường Gặp (FAQ)

### Q1: Tại sao cần token để reset password?

**A:** Vì bảo mật:
- Chỉ user có email mới nhận được token
- Attacker không thể đoán được token
- Token hết hạn sau 5 phút (giảm rủi ro nếu email bị lộ)
- Token chỉ dùng được 1 lần (ngăn attacker dùng lại)

**Ví dụ:**
```
❌ Không có token:
- Attacker có thể đoán link reset password
- Attacker có thể reset mật khẩu của user khác

✅ Có token:
- Attacker không thể đoán được token
- Chỉ user có email mới nhận được token
- Token hết hạn sau 5 phút
- Token chỉ dùng được 1 lần
```

### Q2: Token hết hạn sau bao lâu?

**A:** 5 phút:
- Token được tạo khi user yêu cầu reset password
- Token hết hạn sau 5 phút
- User phải click link trong vòng 5 phút

**Ví dụ:**
```
1. User yêu cầu reset password → Token được tạo (10:00)
2. User nhận email → Click link (10:03) → ✅ Token còn hạn
3. User quên click → Token hết hạn (10:05) → ❌ Token vô hiệu
4. User phải yêu cầu lại
```

### Q3: Token có thể dùng mấy lần?

**A:** Chỉ 1 lần:
- Token sau khi dùng sẽ vô hiệu
- User phải yêu cầu token mới nếu cần reset lại

**Ví dụ:**
```
1. User click link reset password → Token được dùng lần 1 → ✅ Thành công
2. User click lại link reset password → Token đã dùng → ❌ Lỗi "Liên kết đã được sử dụng"
3. User phải yêu cầu token mới
```

### Q4: Tại sao không tiết lộ email không tồn tại?

**A:** Vì chống email enumeration attack:
- Attacker không thể biết email nào hợp lệ
- Luôn hiển thị thông báo giống nhau (dù email có tồn tại hay không)

**Ví dụ:**
```
❌ Tiết lộ email không tồn tại:
- Attacker thử: "attacker@gmail.com" → "Email không tồn tại"
- Attacker thử: "user@gmail.com" → "Email đã được gửi"
- Attacker biết: "user@gmail.com" là email hợp lệ!

✅ Không tiết lộ:
- Attacker thử: "attacker@gmail.com" → "Email đã được gửi" (giả)
- Attacker thử: "user@gmail.com" → "Email đã được gửi" (thật)
- Attacker không biết email nào hợp lệ!
```

### Q5: Nếu email chưa được xác nhận thì sao?

**A:** Không thể reset password:
- Chỉ user đã xác nhận email mới có quyền reset password
- Hệ thống không tiết lộ lỗi (bảo mật)
- User phải xác nhận email trước

**Ví dụ:**
```
User chưa xác nhận email:
1. User yêu cầu reset password → ❌ Không được phép
2. Hệ thống redirect đến trang xác nhận (không tiết lộ lỗi)
3. User phải xác nhận email trước → Sau đó mới reset password được
```

---

## 🎯 Tóm Tắt Cho Người Mới Bắt Đầu

### Quên mật khẩu là gì?

**Quên mật khẩu = Đặt lại mật khẩu khi quên:**
- User nhập email → Hệ thống gửi link reset password
- User click link → Nhập mật khẩu mới
- Hệ thống reset password → User đăng nhập với mật khẩu mới

### Cách hoạt động:

```
1. User nhập email và yêu cầu reset password
   ↓
2. Hệ thống kiểm tra rate limiting
   ↓
3. Hệ thống kiểm tra user có tồn tại và email đã xác nhận
   ↓
4. Hệ thống tạo token (hết hạn sau 5 phút, chỉ dùng 1 lần)
   ↓
5. Hệ thống gửi email với link reset password
   ↓
6. User click link → Nhập mật khẩu mới
   ↓
7. Hệ thống reset password → Gửi email thông báo
   ↓
8. User đăng nhập với mật khẩu mới
```

### Ví dụ thực tế:

**Giống như reset mật khẩu email:**
- Bạn quên mật khẩu Gmail
- Bạn nhập email → Gmail gửi link reset
- Bạn click link → Đặt mật khẩu mới
- Bạn đăng nhập với mật khẩu mới

**Trong website:**
- User quên mật khẩu
- User nhập email → Hệ thống gửi link reset
- User click link → Đặt mật khẩu mới
- User đăng nhập với mật khẩu mới

---

## Kết luận

**Quên mật khẩu là gì?**
- Chức năng cho phép user đặt lại mật khẩu khi quên
- User nhập email → Hệ thống gửi link reset password
- User click link → Đặt mật khẩu mới

**Tại sao cần token?**
- Bảo mật: Chỉ user có email mới nhận được token
- Token hết hạn sau 5 phút (giảm rủi ro nếu email bị lộ)
- Token chỉ dùng được 1 lần (ngăn attacker dùng lại)

**Cách hoạt động:**
- User nhập email → Hệ thống tạo token → Gửi email
- User click link → Nhập mật khẩu mới → Hệ thống reset password

**Lưu ý quan trọng:**
- Không tiết lộ email không tồn tại (chống email enumeration)
- Token hết hạn sau 5 phút
- Token chỉ dùng được 1 lần
- Rate limiting (chống brute force và spam)
- Chỉ reset password cho email đã xác nhận

