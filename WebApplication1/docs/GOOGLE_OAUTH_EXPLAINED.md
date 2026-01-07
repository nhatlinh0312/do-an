# Giải Thích Chức Năng Đăng Ký/Đăng Nhập Bằng Google (Google OAuth) - Cho Người Mới Bắt Đầu

## Câu hỏi

**Đăng nhập bằng Google là gì? Tại sao cần đăng nhập bằng Google? Cách hoạt động như thế nào?**

## Trả lời ngắn gọn

**Đăng nhập bằng Google (Google OAuth)** là cách đăng nhập/đăng ký không cần mật khẩu:
- User click "Đăng nhập bằng Google"
- Chuyển đến trang Google để xác thực
- Google xác nhận danh tính → Trả về thông tin user
- Hệ thống tạo/lấy user và đăng nhập

**Tại sao cần đăng nhập bằng Google?**
- Tiện lợi: Không cần nhớ mật khẩu
- An toàn: Google xác thực danh tính (email đã được xác nhận)
- Nhanh: Chỉ cần 1 click

---

## 📚 Khái Niệm Cơ Bản (Cho Người Mới)

### 1. OAuth là gì?

**OAuth (Open Authorization)** là giao thức cho phép user ủy quyền cho ứng dụng truy cập thông tin từ nhà cung cấp khác (Google, Facebook, v.v.) mà không cần chia sẻ mật khẩu.

**Ví dụ thực tế:**
```
Giống như bạn cho phép ứng dụng đọc email từ Gmail:
- Bạn không cần cho ứng dụng biết mật khẩu Gmail
- Bạn chỉ cần click "Cho phép" trên trang Google
- Google sẽ cung cấp thông tin cho ứng dụng
```

### 2. Google OAuth là gì?

**Google OAuth** là cách đăng nhập/đăng ký bằng tài khoản Google:
- User không cần tạo tài khoản mới
- User không cần nhớ mật khẩu
- Google xác thực danh tính → Hệ thống tin tưởng

**Ví dụ:**
```
User muốn đăng nhập vào website:
- Thay vì nhập email + mật khẩu
- User click "Đăng nhập bằng Google"
- Chuyển đến trang Google → Xác nhận
- Quay lại website → Đã đăng nhập thành công
```

### 3. ClientId và ClientSecret là gì?

**ClientId và ClientSecret** là thông tin xác thực ứng dụng:
- **ClientId:** ID công khai (có thể hiển thị trong code)
- **ClientSecret:** Mật khẩu bí mật (KHÔNG được tiết lộ)
- Được tạo từ Google Cloud Console

**Ví dụ:**
```
ClientId: "123456789-abc123def456.apps.googleusercontent.com"
ClientSecret: "GOCSPX-xyz789..." (bí mật)

Giống như:
- ClientId = Tên ngân hàng (công khai)
- ClientSecret = Mã PIN (bí mật)
```

### 4. Callback URL là gì?

**Callback URL** là địa chỉ Google sẽ redirect về sau khi xác thực:
- Ví dụ: `https://yoursite.com/signin-google`
- Google sẽ gửi thông tin user về địa chỉ này
- Phải đăng ký trong Google Cloud Console

**Ví dụ:**
```
Luồng:
1. User click "Đăng nhập bằng Google"
2. Chuyển đến: https://accounts.google.com/...
3. User xác nhận
4. Google redirect về: https://yoursite.com/signin-google
5. Hệ thống nhận thông tin user
```

---

## 🔍 Giải Thích Từng Bước Chi Tiết

### Bước 1: Cấu hình Google OAuth trong Program.cs

**Ví dụ thực tế:**
Cấu hình Google OAuth khi khởi động ứng dụng.

**File:** `Program.cs`

```csharp
// Dòng 97-133: Cấu hình Google Authentication
builder.Services.AddAuthentication()
    .AddGoogle(options =>
    {
        // Lấy ClientId và ClientSecret từ appsettings.json
        var googleClientId = builder.Configuration["Authentication:Google:ClientId"];
        var googleClientSecret = builder.Configuration["Authentication:Google:ClientSecret"];

        // Kiểm tra đã cấu hình chưa
        if (string.IsNullOrEmpty(googleClientId) || string.IsNullOrEmpty(googleClientSecret))
        {
            throw new InvalidOperationException(
                "Google ClientId hoặc ClientSecret chưa được cấu hình trong appsettings.json. " +
                "Vui lòng kiểm tra lại cấu hình Authentication:Google:ClientId và Authentication:Google:ClientSecret.");
        }

        // Cấu hình ClientId và ClientSecret
        options.ClientId = googleClientId;
        options.ClientSecret = googleClientSecret;
        options.CallbackPath = "/signin-google";  // URL Google sẽ redirect về
        
        // Lưu token để có thể sử dụng sau này nếu cần
        options.SaveTokens = true;
        
        // Yêu cầu các scope cần thiết để lấy thông tin user
        options.Scope.Add("https://www.googleapis.com/auth/userinfo.email");  // Lấy email
        options.Scope.Add("https://www.googleapis.com/auth/userinfo.profile"); // Lấy tên, ảnh đại diện
        
        // Xử lý lỗi khi Google authentication thất bại
        options.Events.OnRemoteFailure = context =>
        {
            var loggerFactory = context.HttpContext.RequestServices.GetRequiredService<ILoggerFactory>();
            var logger = loggerFactory.CreateLogger<Program>();
            logger.LogError("Lỗi Google Authentication: {Error}", context.Failure?.Message);
            
            context.HandleResponse();
            context.Response.Redirect("/Identity/Account/Login?error=google_auth_failed");
            return Task.CompletedTask;
        };
    });
```

**Giải thích chi tiết:**

1. **`AddGoogle(options => ...)` làm gì?**
   - Đăng ký Google OAuth với ASP.NET Core Identity
   - Cấu hình các thông tin cần thiết (ClientId, ClientSecret, CallbackPath)

2. **`ClientId` và `ClientSecret`:**
   - Lấy từ `appsettings.json`:
     ```json
     {
       "Authentication": {
         "Google": {
           "ClientId": "123456789-abc123def456.apps.googleusercontent.com",
           "ClientSecret": "GOCSPX-xyz789..."
         }
       }
     }
     ```
   - Phải đăng ký trong Google Cloud Console

3. **`CallbackPath = "/signin-google"`:**
   - URL Google sẽ redirect về sau khi xác thực
   - Phải đăng ký trong Google Cloud Console:
     - `http://localhost:5044/signin-google` (Development)
     - `https://yoursite.com/signin-google` (Production)

4. **`Scope.Add(...)`:**
   - Yêu cầu quyền truy cập thông tin user:
     - `userinfo.email` → Lấy email
     - `userinfo.profile` → Lấy tên, ảnh đại diện

5. **`OnRemoteFailure`:**
   - Xử lý lỗi khi Google authentication thất bại
   - Redirect về trang đăng nhập với thông báo lỗi

### Bước 2: User click "Đăng nhập bằng Google"

**Ví dụ thực tế:**
User truy cập trang đăng nhập và click nút "Đăng nhập bằng Google".

**File:** `Areas/Identity/Pages/Account/Login.cshtml.cs`

```csharp
// Dòng 336: Lấy danh sách external login providers (Google, Facebook, v.v.)
ExternalLogins = (await _signInManager.GetExternalAuthenticationSchemesAsync()).ToList();
```

**View:** `Login.cshtml` (hiển thị nút Google)

```razor
@if (Model.ExternalLogins?.Count > 0)
{
    <form asp-page="./ExternalLogin" asp-page-handler="Post" method="post" class="form-horizontal">
        <div>
            <p>
                @foreach (var provider in Model.ExternalLogins)
                {
                    <button type="submit" class="btn btn-primary" name="provider" value="@provider.Name" 
                            title="Đăng nhập bằng @provider.DisplayName">
                        Đăng nhập bằng @provider.DisplayName
                    </button>
                }
            </p>
        </div>
    </form>
}
```

**Giải thích:**
- `GetExternalAuthenticationSchemesAsync()` → Lấy danh sách providers (Google, Facebook, v.v.)
- Hiển thị nút "Đăng nhập bằng Google"
- User click nút → Submit form đến `ExternalLogin.cshtml.cs`

### Bước 3: Hệ thống redirect đến Google

**Ví dụ thực tế:**
User click nút → Hệ thống redirect đến trang Google để xác thực.

**File:** `Areas/Identity/Pages/Account/ExternalLogin.cshtml.cs`

```csharp
// Dòng 97-103: Xử lý khi user click "Đăng nhập bằng Google"
public IActionResult OnPost(string provider, string returnUrl = null)
{
    // Tạo URL callback (Google sẽ redirect về đây sau khi xác thực)
    var redirectUrl = Url.Page("./ExternalLogin", pageHandler: "Callback", values: new { returnUrl });
    
    // Cấu hình external authentication properties
    var properties = _signInManager.ConfigureExternalAuthenticationProperties(provider, redirectUrl);
    
    // Redirect đến Google để xác thực
    return new ChallengeResult(provider, properties);
}
```

**Giải thích chi tiết:**

1. **`redirectUrl` là gì?**
   - URL Google sẽ redirect về sau khi xác thực
   - Ví dụ: `https://yoursite.com/Identity/Account/ExternalLogin?handler=Callback&returnUrl=/`

2. **`ConfigureExternalAuthenticationProperties(...)` làm gì?**
   - Tạo properties cho external authentication:
     - Provider: "Google"
     - RedirectUrl: URL callback
     - State: Token bảo mật (chống CSRF)

3. **`ChallengeResult(provider, properties)` làm gì?**
   - Redirect user đến Google để xác thực
   - URL: `https://accounts.google.com/o/oauth2/v2/auth?...`

**Luồng:**
```
User click "Đăng nhập bằng Google"
        ↓
Hệ thống tạo redirectUrl: /Identity/Account/ExternalLogin?handler=Callback
        ↓
Hệ thống redirect đến: https://accounts.google.com/o/oauth2/v2/auth?...
        ↓
User thấy trang Google đăng nhập
```

### Bước 4: User xác thực trên Google

**Ví dụ thực tế:**
User thấy trang Google, nhập email/mật khẩu và xác nhận.

**Trang Google hiển thị:**
```
┌─────────────────────────────────────────────────────────────┐
│                    Google                                    │
│                                                             │
│  PickleBall Store muốn truy cập tài khoản Google của bạn   │
│                                                             │
│  ✅ Xem email của bạn                                       │
│  ✅ Xem thông tin cơ bản của bạn                            │
│                                                             │
│  [Cho phép]  [Hủy]                                          │
└─────────────────────────────────────────────────────────────┘
```

**User click "Cho phép":**
- Google xác thực danh tính user
- Google tạo authorization code
- Google redirect về callback URL với code

**Luồng:**
```
User nhập email/mật khẩu trên Google
        ↓
Google xác thực danh tính
        ↓
Google tạo authorization code
        ↓
Google redirect về: https://yoursite.com/signin-google?code=xyz...
```

### Bước 5: Google redirect về Callback URL

**Ví dụ thực tế:**
Google redirect về `/signin-google` với authorization code.

**File:** `Areas/Identity/Pages/Account/ExternalLogin.cshtml.cs`

```csharp
// Dòng 105-312: Xử lý callback từ Google
public async Task<IActionResult> OnGetCallbackAsync(string returnUrl = null, string remoteError = null)
{
    returnUrl = returnUrl ?? Url.Content("~/");
    
    // Kiểm tra lỗi từ Google
    if (remoteError != null)
    {
        ErrorMessage = $"Lỗi từ nhà cung cấp: {remoteError}";
        return RedirectToPage("./Login", new { ReturnUrl = returnUrl });
    }
    
    // Lấy thông tin đăng nhập từ Google
    var info = await _signInManager.GetExternalLoginInfoAsync();
    if (info == null)
    {
        ErrorMessage = "Lỗi khi tải thông tin đăng nhập từ Google.";
        return RedirectToPage("./Login", new { ReturnUrl = returnUrl });
    }
```

**Giải thích chi tiết:**

1. **`GetExternalLoginInfoAsync()` làm gì?**
   ```
   Bước 1: Lấy authorization code từ query string
           ?code=xyz...
   
   Bước 2: Đổi authorization code lấy access token
           POST https://oauth2.googleapis.com/token
           → Access Token: "ya29.abc..."
   
   Bước 3: Dùng access token lấy thông tin user
           GET https://www.googleapis.com/oauth2/v2/userinfo
           → Email: "user@gmail.com"
           → Name: "Nguyễn Văn A"
           → Picture: "https://..."
   
   Bước 4: Tạo ExternalLoginInfo với thông tin user
   ```

2. **Thông tin từ Google:**
   - `info.Principal.FindFirstValue(ClaimTypes.Email)` → Email
   - `info.Principal.FindFirstValue(ClaimTypes.Name)` → Tên
   - `info.LoginProvider` → "Google"
   - `info.ProviderKey` → Google User ID

**Database trông như thế nào?**

```
Bảng AspNetUserLogins (lưu liên kết Google account):
┌─────────────┬──────────────────┬──────────────────────┬──────────────┐
│ UserId      │ LoginProvider    │ ProviderKey          │ ProviderDisplayName│
├─────────────┼──────────────────┼──────────────────────┼──────────────┤
│ user-1      │ Google           │ 123456789           │ Google       │
└─────────────┴──────────────────┴──────────────────────┴──────────────┘
```

### Bước 6: Kiểm tra user đã có tài khoản chưa

**Ví dụ thực tế:**
Hệ thống kiểm tra user đã có tài khoản liên kết với Google chưa.

**File:** `Areas/Identity/Pages/Account/ExternalLogin.cshtml.cs`

```csharp
// Dòng 120-165: Kiểm tra user đã có tài khoản liên kết với Google
var result = await _signInManager.ExternalLoginSignInAsync(
    info.LoginProvider,  // "Google"
    info.ProviderKey,     // Google User ID
    isPersistent: false,
    bypassTwoFactor: false);  // QUAN TRỌNG: Không bypass 2FA

if (result.Succeeded)
{
    // User đã có tài khoản → Đăng nhập thành công
    _logger.LogInformation("{Name} đăng nhập bằng {LoginProvider}.", 
        info.Principal.Identity.Name, info.LoginProvider);
    
    // Cập nhật thời gian đăng nhập cuối cùng
    var email = info.Principal.FindFirstValue(ClaimTypes.Email);
    if (!string.IsNullOrEmpty(email))
    {
        var user = await _userManager.FindByEmailAsync(email);
        if (user != null)
        {
            user.LastLoginAt = DateTime.UtcNow;
            user.UpdatedAt = DateTime.UtcNow;
            await _userManager.UpdateAsync(user);
            
            // Đăng nhập lại để cập nhật claims
            await _signInManager.SignInAsync(user, isPersistent: false);
            
            // Điều hướng theo role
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
    }
    
    return LocalRedirect(returnUrl);
}
```

**Giải thích chi tiết:**

1. **`ExternalLoginSignInAsync(...)` làm gì?**
   ```
   Bước 1: Tìm user có liên kết với Google account này
           SELECT * FROM AspNetUserLogins 
           WHERE LoginProvider = 'Google' AND ProviderKey = '123456789'
           → UserId = "user-1"
   
   Bước 2: Tìm user trong bảng AspNetUsers
           SELECT * FROM AspNetUsers WHERE Id = 'user-1'
           → User: { Id: "user-1", Email: "user@gmail.com", ... }
   
   Bước 3: Kiểm tra 2FA (nếu user đã bật)
           - bypassTwoFactor: false → Nếu có 2FA, yêu cầu nhập mã
   
   Bước 4: Đăng nhập user
           - Tạo cookie đăng nhập
           - Lưu claims (email, role, v.v.)
   ```

2. **`bypassTwoFactor: false` - QUAN TRỌNG:**
   - Nếu user đã bật 2FA → BẮT BUỘC phải nhập mã 2FA
   - Bảo mật: Dù đăng nhập bằng Google hay mật khẩu, vẫn phải qua 2FA

3. **Điều hướng theo role:**
   - Admin/Staff → `/Admin/Dashboard`
   - Customer → Trang chủ hoặc returnUrl

**Nếu user chưa có tài khoản:**
- `result.Succeeded = false` → Tiếp tục bước 7 (tạo tài khoản mới hoặc liên kết)

### Bước 7: Xử lý user chưa có tài khoản

**Có 2 trường hợp:**

#### Trường hợp 1: User đã có tài khoản (email đã tồn tại) → Liên kết Google account

**Ví dụ thực tế:**
User đã đăng ký bằng email/password, giờ muốn liên kết Google account.

**File:** `Areas/Identity/Pages/Account/ExternalLogin.cshtml.cs`

```csharp
// Dòng 178-298: Kiểm tra user đã tồn tại với email này chưa
var email = info.Principal.FindFirstValue(ClaimTypes.Email);
if (!string.IsNullOrEmpty(email))
{
    // Tìm user với email này (bao gồm cả user đã bị deleted)
    var existingUser = await _context.Users
        .IgnoreQueryFilters()
        .FirstOrDefaultAsync(u => u.NormalizedEmail == email.ToUpperInvariant() || 
                                 u.NormalizedUserName == email.ToUpperInvariant());
    
    if (existingUser != null)
    {
        // Kiểm tra user có hợp lệ không
        var isAnonymized = existingUser.Email != null && existingUser.Email.Contains("@anonymized.local");
        var isDeleted = existingUser.IsDeleted;
        var isEmailNotConfirmed = !existingUser.EmailConfirmed;
        
        // Nếu user hợp lệ (đã xác nhận email, chưa bị anonymize/deleted)
        if (existingUser.EmailConfirmed && !existingUser.IsDeleted && 
            (existingUser.Email == null || !existingUser.Email.Contains("@anonymized.local")))
        {
            // Liên kết Google account với tài khoản hiện có
            var addLoginResult = await _userManager.AddLoginAsync(existingUser, info);
            if (addLoginResult.Succeeded)
            {
                // Cập nhật FullName nếu chưa có
                if (string.IsNullOrEmpty(existingUser.FullName) && !string.IsNullOrEmpty(fullNameFromGoogle))
                {
                    existingUser.FullName = fullNameFromGoogle;
                    existingUser.UpdatedAt = DateTime.UtcNow;
                    await _userManager.UpdateAsync(existingUser);
                }
                
                // Đăng nhập user
                await _signInManager.SignInAsync(existingUser, isPersistent: false);
                existingUser.LastLoginAt = DateTime.UtcNow;
                existingUser.UpdatedAt = DateTime.UtcNow;
                await _userManager.UpdateAsync(existingUser);
                
                // Merge giỏ hàng từ session vào user account
                await _cartService.MergeCartAsync(existingUser.Id);
                
                // Regenerate session để chống Session Fixation Attack
                HttpContext.Session.Clear();
                await HttpContext.Session.CommitAsync();
                
                // Điều hướng theo role
                var roles = await _userManager.GetRolesAsync(existingUser);
                if (roles.Contains("Staff") || roles.Contains("Admin"))
                {
                    return LocalRedirect("~/Admin/Dashboard");
                }
                
                return LocalRedirect(returnUrl);
            }
        }
    }
}
```

**Giải thích chi tiết:**

1. **`AddLoginAsync(existingUser, info)` làm gì?**
   ```
   Bước 1: Lưu liên kết Google account vào bảng AspNetUserLogins
           INSERT INTO AspNetUserLogins (UserId, LoginProvider, ProviderKey, ProviderDisplayName)
           VALUES ('user-1', 'Google', '123456789', 'Google')
   
   Bước 2: User bây giờ có thể đăng nhập bằng Google HOẶC email/password
   ```

2. **Merge giỏ hàng:**
   - User có thể đã thêm sản phẩm vào giỏ hàng trước khi đăng nhập
   - Merge giỏ hàng từ session vào user account
   - Đảm bảo không mất sản phẩm trong giỏ hàng

3. **Regenerate session:**
   - Chống Session Fixation Attack
   - Tạo session ID mới sau khi đăng nhập

**Database trông như thế nào?**

```
TRƯỚC khi liên kết:
Bảng AspNetUsers:
┌─────────────┬──────────────────────┐
│ Id          │ Email               │
├─────────────┼──────────────────────┤
│ user-1      │ user@gmail.com      │
└─────────────┴──────────────────────┘

Bảng AspNetUserLogins:
┌─────────────┬──────────────────┬──────────────┐
│ UserId      │ LoginProvider    │ ProviderKey  │
└─────────────┴──────────────────┴──────────────┘
(Trống)

SAU khi liên kết:
Bảng AspNetUserLogins:
┌─────────────┬──────────────────┬──────────────┐
│ UserId      │ LoginProvider    │ ProviderKey  │
├─────────────┼──────────────────┼──────────────┤
│ user-1      │ Google           │ 123456789    │
└─────────────┴──────────────────┴──────────────┘

User bây giờ có thể đăng nhập bằng:
- Email/Password: user@gmail.com + password
- Google: Click "Đăng nhập bằng Google"
```

#### Trường hợp 2: User chưa có tài khoản → Tạo tài khoản mới

**Ví dụ thực tế:**
User chưa có tài khoản, hệ thống yêu cầu xác nhận email để tạo tài khoản mới.

**File:** `Areas/Identity/Pages/Account/ExternalLogin.cshtml.cs`

```csharp
// Dòng 301-312: Nếu user chưa có tài khoản, yêu cầu tạo tài khoản mới
ReturnUrl = returnUrl;
ProviderDisplayName = info.ProviderDisplayName;  // "Google"
if (info.Principal.HasClaim(c => c.Type == ClaimTypes.Email))
{
    Input = new InputModel
    {
        Email = info.Principal.FindFirstValue(ClaimTypes.Email)  // Email từ Google
    };
}
return Page();  // Hiển thị form xác nhận email
```

**View hiển thị:**
```
┌─────────────────────────────────────────────────────────────┐
│  Xác nhận tài khoản Google                                  │
│                                                             │
│  Email: user@gmail.com (từ Google)                          │
│                                                             │
│  [Xác nhận]                                                 │
└─────────────────────────────────────────────────────────────┘
```

**User click "Xác nhận":**

**File:** `Areas/Identity/Pages/Account/ExternalLogin.cshtml.cs`

```csharp
// Dòng 315-689: Xử lý khi user xác nhận tạo tài khoản
public async Task<IActionResult> OnPostConfirmationAsync(string returnUrl = null)
{
    returnUrl = returnUrl ?? Url.Content("~/");
    
    // Lấy thông tin từ Google
    var info = await _signInManager.GetExternalLoginInfoAsync();
    if (info == null)
    {
        ErrorMessage = "Lỗi khi tải thông tin đăng nhập từ Google.";
        return RedirectToPage("./Login", new { ReturnUrl = returnUrl });
    }
    
    if (ModelState.IsValid)
    {
        // Lấy FullName từ Google
        var fullNameFromGoogle = info.Principal.FindFirstValue(ClaimTypes.Name) 
            ?? info.Principal.FindFirstValue("name") 
            ?? info.Principal.Identity?.Name 
            ?? Input.Email.Split('@')[0];
        
        // Kiểm tra email đã tồn tại chưa
        var existingUser = await _context.Users
            .IgnoreQueryFilters()
            .FirstOrDefaultAsync(u => u.NormalizedEmail == Input.Email.ToUpperInvariant() || 
                                     u.NormalizedUserName == Input.Email.ToUpperInvariant());
        
        // Nếu user chưa tồn tại → Tạo user mới
        if (existingUser == null)
        {
            var user = CreateUser();
            
            await _userStore.SetUserNameAsync(user, Input.Email, CancellationToken.None);
            await _emailStore.SetEmailAsync(user, Input.Email, CancellationToken.None);
            
            // Sử dụng FullName từ Google
            user.FullName = fullNameFromGoogle;
            user.CreatedAt = DateTime.UtcNow;
            user.LastLoginAt = DateTime.UtcNow;
            
            // Tạo user trong database
            var result = await _userManager.CreateAsync(user);
            if (result.Succeeded)
            {
                // Thêm role Customer cho user mới
                await _userManager.AddToRoleAsync(user, "Customer");
                
                // Liên kết Google account
                result = await _userManager.AddLoginAsync(user, info);
                if (result.Succeeded)
                {
                    _logger.LogInformation("User đã tạo tài khoản bằng {Name} provider.", info.LoginProvider);
                    
                    // Tự động đăng nhập sau khi đăng ký thành công
                    await _signInManager.SignInAsync(user, isPersistent: false, info.LoginProvider);
                    
                    // Merge giỏ hàng
                    await _cartService.MergeCartAsync(user.Id);
                    
                    // Regenerate session
                    HttpContext.Session.Clear();
                    await HttpContext.Session.CommitAsync();
                    
                    return LocalRedirect(returnUrl);
                }
            }
        }
    }
    
    return Page();
}
```

**Giải thích chi tiết:**

1. **Tạo user mới:**
   - Email: Từ Google
   - FullName: Từ Google (hoặc lấy từ email nếu không có)
   - EmailConfirmed: `true` (vì Google đã xác thực email)
   - Password: Không có (đăng nhập bằng Google)

2. **Liên kết Google account:**
   - `AddLoginAsync(user, info)` → Lưu liên kết vào `AspNetUserLogins`
   - User có thể đăng nhập bằng Google

3. **Tự động đăng nhập:**
   - Không cần xác thực email (Google đã xác thực)
   - Đăng nhập ngay sau khi tạo tài khoản

**Database trông như thế nào?**

```
SAU khi tạo tài khoản:
Bảng AspNetUsers:
┌─────────────┬──────────────────────┬──────────────────┬──────────────────┐
│ Id          │ Email               │ FullName         │ EmailConfirmed  │
├─────────────┼──────────────────────┼──────────────────┼──────────────────┤
│ user-2      │ user@gmail.com      │ Nguyễn Văn A     │ true             │
└─────────────┴──────────────────────┴──────────────────┴──────────────────┘

Bảng AspNetUserLogins:
┌─────────────┬──────────────────┬──────────────┐
│ UserId      │ LoginProvider    │ ProviderKey  │
├─────────────┼──────────────────┼──────────────┤
│ user-2      │ Google           │ 123456789    │
└─────────────┴──────────────────┴──────────────┘

Bảng AspNetUserRoles:
┌─────────────┬──────────┐
│ UserId      │ RoleId   │
├─────────────┼──────────┤
│ user-2      │ Customer │
└─────────────┴──────────┘
```

---

## 🔄 So Sánh: Đăng Nhập Bằng Google vs Email/Password

### Giống nhau:

| Điểm | Google OAuth | Email/Password |
|------|--------------|----------------|
| Xác thực danh tính | ✅ | ✅ |
| Tạo cookie đăng nhập | ✅ | ✅ |
| Lưu claims (email, role) | ✅ | ✅ |
| Kiểm tra 2FA | ✅ | ✅ |
| Điều hướng theo role | ✅ | ✅ |

### Khác nhau:

| Điểm | Google OAuth | Email/Password |
|------|--------------|----------------|
| **Cần mật khẩu** | ❌ (không cần) | ✅ (bắt buộc) |
| **Xác thực email** | ✅ (Google đã xác thực) | ❌ (phải xác thực) |
| **Tốc độ** | ⚡ Nhanh (1 click) | 🐌 Chậm hơn (nhập email + password) |
| **Bảo mật** | 🔒 Cao (Google xác thực) | 🔒 Trung bình (phụ thuộc mật khẩu) |
| **Quên mật khẩu** | ❌ (không cần) | ✅ (có chức năng reset) |

### Ví dụ minh họa:

**Đăng nhập bằng Email/Password:**
```
1. User nhập email: user@gmail.com
2. User nhập password: MyPassword123!
3. Hệ thống kiểm tra:
   - Email tồn tại? → ✅
   - Password đúng? → ✅
   - Email đã xác nhận? → ✅
   - Có 2FA? → Nếu có, yêu cầu nhập mã
4. Đăng nhập thành công ✅
```

**Đăng nhập bằng Google:**
```
1. User click "Đăng nhập bằng Google"
2. Chuyển đến Google → User xác nhận
3. Google redirect về với thông tin user
4. Hệ thống kiểm tra:
   - User đã có tài khoản? → ✅
   - Có 2FA? → Nếu có, yêu cầu nhập mã
5. Đăng nhập thành công ✅
```

---

## 📊 Sơ Đồ Luồng Hoàn Chỉnh

### Sơ đồ đăng nhập bằng Google (user đã có tài khoản):

```
┌─────────────────────────────────────────────────────────────┐
│ 1. User click "Đăng nhập bằng Google"                       │
│    Trang: /Identity/Account/Login                            │
└────────────────────┬────────────────────────────────────────┘
                     │
                     ▼
┌─────────────────────────────────────────────────────────────┐
│ 2. Hệ thống redirect đến Google                              │
│    URL: https://accounts.google.com/o/oauth2/v2/auth?...    │
└────────────────────┬────────────────────────────────────────┘
                     │
                     ▼
┌─────────────────────────────────────────────────────────────┐
│ 3. User xác thực trên Google                                │
│    - Nhập email/mật khẩu Google                              │
│    - Click "Cho phép"                                        │
└────────────────────┬────────────────────────────────────────┘
                     │
                     ▼
┌─────────────────────────────────────────────────────────────┐
│ 4. Google redirect về Callback URL                           │
│    URL: /signin-google?code=xyz...                           │
└────────────────────┬────────────────────────────────────────┘
                     │
                     ▼
┌─────────────────────────────────────────────────────────────┐
│ 5. Hệ thống lấy thông tin từ Google                          │
│    - Đổi code lấy access token                               │
│    - Lấy thông tin user (email, tên)                         │
└────────────────────┬────────────────────────────────────────┘
                     │
                     ▼
┌─────────────────────────────────────────────────────────────┐
│ 6. Kiểm tra user đã có tài khoản chưa                        │
│    ├─ Có → Đăng nhập thành công ✅                          │
│    └─ Chưa → Tiếp tục bước 7                                │
└────────────────────┬────────────────────────────────────────┘
                     │
                     ▼
┌─────────────────────────────────────────────────────────────┐
│ 7. Kiểm tra email đã tồn tại chưa                            │
│    ├─ Có → Liên kết Google account với tài khoản hiện có   │
│    └─ Chưa → Tạo tài khoản mới                              │
└────────────────────┬────────────────────────────────────────┘
                     │
                     ▼
┌─────────────────────────────────────────────────────────────┐
│ 8. Đăng nhập thành công                                      │
│    - Merge giỏ hàng                                          │
│    - Regenerate session                                      │
│    - Điều hướng theo role                                    │
└─────────────────────────────────────────────────────────────┘
```

---

## 🔐 Bảo Mật và Lưu Ý Quan Trọng

### 1. Không bypass 2FA khi đăng nhập bằng Google

**Tại sao?**
- Bảo mật: Dù đăng nhập bằng Google hay mật khẩu, vẫn phải qua 2FA
- Thống nhất: Admin/Staff đã bật 2FA thì luôn phải xác thực 2FA

**Code:**
```csharp
// Dòng 125: bypassTwoFactor: false
var result = await _signInManager.ExternalLoginSignInAsync(
    info.LoginProvider,
    info.ProviderKey,
    isPersistent: false,
    bypassTwoFactor: false);  // ← QUAN TRỌNG: Không bypass 2FA
```

**Ví dụ:**
```
User đã bật 2FA:
1. Đăng nhập bằng Google → ✅ Thành công
2. Hệ thống yêu cầu nhập mã 2FA → User nhập mã
3. Đăng nhập hoàn tất ✅
```

### 2. Regenerate session sau khi đăng nhập

**Tại sao?**
- Chống Session Fixation Attack
- Tạo session ID mới sau khi đăng nhập

**Code:**
```csharp
// Dòng 276-277: Regenerate session
HttpContext.Session.Clear();
await HttpContext.Session.CommitAsync();
```

**Giải thích:**
- Session Fixation Attack: Attacker lấy session ID trước khi đăng nhập, sau đó dùng session ID đó
- Regenerate session: Tạo session ID mới sau khi đăng nhập → Attacker không thể dùng session ID cũ

### 3. Merge giỏ hàng sau khi đăng nhập

**Tại sao?**
- User có thể đã thêm sản phẩm vào giỏ hàng trước khi đăng nhập
- Merge giỏ hàng từ session vào user account
- Đảm bảo không mất sản phẩm trong giỏ hàng

**Code:**
```csharp
// Dòng 267-273: Merge giỏ hàng
try
{
    await _cartService.MergeCartAsync(existingUser.Id);
    _logger.LogInformation("Cart merged successfully for user {UserId} after external login", existingUser.Id);
}
catch (Exception ex)
{
    _logger.LogError(ex, "Failed to merge cart for user {UserId} after external login", existingUser.Id);
}
```

### 4. Xử lý user chưa xác nhận email

**Tại sao?**
- User đăng ký bằng email/password nhưng chưa xác nhận email
- User muốn đăng nhập bằng Google với email đó
- Xóa user cũ để cho phép đăng ký lại bằng Google

**Code:**
```csharp
// Dòng 202-222: Xóa user chưa xác nhận email
if (isEmailNotConfirmed && !isDeleted)
{
    _logger.LogInformation(
        "Found unconfirmed user with email: {Email} during Google login. Deleting to allow re-registration.",
        email);
    
    var deleteResult = await _userManager.DeleteAsync(existingUser);
    if (deleteResult.Succeeded)
    {
        existingUser = null; // Đặt lại để tạo user mới
    }
}
```

### 5. Xử lý user đã bị anonymize/deleted

**Tại sao?**
- User đã bị xóa (soft delete) → Email bị anonymize
- User muốn đăng ký lại bằng Google với email đó
- Cập nhật email của user cũ để giải phóng email cho user mới

**Code:**
```csharp
// Dòng 224-239: Cập nhật email của user đã bị anonymize/deleted
else if (isAnonymized || isDeleted)
{
    var newAnonymizedEmail = $"deleted_{Guid.NewGuid():N}.{DateTime.UtcNow.Ticks}@anonymized.local";
    existingUser.Email = newAnonymizedEmail;
    existingUser.NormalizedEmail = newAnonymizedEmail.ToUpperInvariant();
    existingUser.UserName = newAnonymizedEmail;
    existingUser.NormalizedUserName = newAnonymizedEmail.ToUpperInvariant();
    existingUser.UpdatedAt = DateTime.UtcNow;
    
    await _context.SaveChangesAsync();
    existingUser = null; // Đặt lại để tạo user mới
}
```

---

## ❓ Câu Hỏi Thường Gặp (FAQ)

### Q1: Tại sao cần đăng nhập bằng Google?

**A:** Vì tiện lợi và an toàn:
- **Tiện lợi:** Không cần nhớ mật khẩu, chỉ cần 1 click
- **An toàn:** Google xác thực danh tính (email đã được xác nhận)
- **Nhanh:** Không cần nhập email/password

**Ví dụ:**
```
❌ Đăng nhập bằng email/password:
- User phải nhớ mật khẩu
- User có thể quên mật khẩu
- User phải reset mật khẩu

✅ Đăng nhập bằng Google:
- User chỉ cần click "Đăng nhập bằng Google"
- Không cần nhớ mật khẩu
- Google xác thực danh tính
```

### Q2: User có thể đăng nhập bằng cả Google và email/password không?

**A:** Có, nếu user đã liên kết Google account:
- User đăng ký bằng email/password → Có thể liên kết Google account
- User đăng ký bằng Google → Có thể đặt mật khẩu (nếu cần)
- User có thể đăng nhập bằng cả 2 cách

**Ví dụ:**
```
User đã liên kết Google account:
- Đăng nhập bằng email/password: user@gmail.com + password ✅
- Đăng nhập bằng Google: Click "Đăng nhập bằng Google" ✅
```

### Q3: Nếu user đã có tài khoản (email đã tồn tại) thì sao?

**A:** Hệ thống sẽ liên kết Google account với tài khoản hiện có:
- User đã đăng ký bằng email/password
- User đăng nhập bằng Google với email đó
- Hệ thống liên kết Google account → User có thể đăng nhập bằng cả 2 cách

**Ví dụ:**
```
1. User đăng ký bằng email/password: user@gmail.com + password
2. User đăng nhập bằng Google với email: user@gmail.com
3. Hệ thống liên kết Google account
4. User bây giờ có thể đăng nhập bằng:
   - Email/password: user@gmail.com + password ✅
   - Google: Click "Đăng nhập bằng Google" ✅
```

### Q4: Email từ Google có được xác nhận tự động không?

**A:** Có, vì Google đã xác thực email:
- `EmailConfirmed = true` khi tạo tài khoản bằng Google
- Không cần xác thực email thêm (Google đã xác thực)

**Ví dụ:**
```
User đăng ký bằng Google:
- Email: user@gmail.com (từ Google)
- EmailConfirmed: true ✅ (Google đã xác thực)
- User có thể đăng nhập ngay (không cần xác thực email)
```

### Q5: Nếu user đã bật 2FA thì sao?

**A:** Vẫn phải nhập mã 2FA:
- Dù đăng nhập bằng Google hay mật khẩu, vẫn phải qua 2FA
- `bypassTwoFactor: false` → Không bypass 2FA

**Ví dụ:**
```
User đã bật 2FA:
1. Đăng nhập bằng Google → ✅ Thành công
2. Hệ thống yêu cầu nhập mã 2FA → User nhập mã
3. Đăng nhập hoàn tất ✅
```

---

## 🎯 Tóm Tắt Cho Người Mới Bắt Đầu

### Đăng nhập bằng Google là gì?

**Đăng nhập bằng Google = Đăng nhập không cần mật khẩu:**
- User click "Đăng nhập bằng Google"
- Chuyển đến Google để xác thực
- Google xác nhận danh tính → Trả về thông tin user
- Hệ thống tạo/lấy user và đăng nhập

### Cách hoạt động:

```
1. User click "Đăng nhập bằng Google"
   ↓
2. Hệ thống redirect đến Google
   ↓
3. User xác thực trên Google
   ↓
4. Google redirect về với thông tin user
   ↓
5. Hệ thống kiểm tra user đã có tài khoản chưa
   ├─ Có → Đăng nhập thành công
   └─ Chưa → Tạo tài khoản mới hoặc liên kết Google account
```

### Ví dụ thực tế:

**Giống như đăng nhập bằng Facebook/Google trên các website:**
- Bạn click "Đăng nhập bằng Google"
- Chuyển đến trang Google → Xác nhận
- Quay lại website → Đã đăng nhập thành công

**Trong website:**
- User click "Đăng nhập bằng Google"
- Chuyển đến Google → Xác nhận
- Quay lại website → Đã đăng nhập thành công

---

## Kết luận

**Đăng nhập bằng Google là gì?**
- Cách đăng nhập/đăng ký không cần mật khẩu
- Google xác thực danh tính → Hệ thống tin tưởng

**Tại sao cần đăng nhập bằng Google?**
- Tiện lợi: Không cần nhớ mật khẩu, chỉ cần 1 click
- An toàn: Google xác thực danh tính (email đã được xác nhận)
- Nhanh: Không cần nhập email/password

**Cách hoạt động:**
- User click "Đăng nhập bằng Google" → Chuyển đến Google
- Google xác thực → Redirect về với thông tin user
- Hệ thống tạo/lấy user và đăng nhập

**Lưu ý quan trọng:**
- Không bypass 2FA khi đăng nhập bằng Google
- Regenerate session sau khi đăng nhập (chống Session Fixation Attack)
- Merge giỏ hàng sau khi đăng nhập
- Email từ Google được xác nhận tự động (`EmailConfirmed = true`)

