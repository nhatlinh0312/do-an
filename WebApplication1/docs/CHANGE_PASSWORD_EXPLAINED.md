# Giải Thích Chức Năng Đổi Mật Khẩu (Change Password) - Cho Người Mới Bắt Đầu

## Câu hỏi

**Đổi mật khẩu là gì? Tại sao cần đổi mật khẩu? Cách hoạt động như thế nào?**

## Trả lời ngắn gọn

**Đổi mật khẩu** là chức năng cho phép user thay đổi mật khẩu hiện tại:
- User nhập mật khẩu cũ → Xác thực
- User nhập mật khẩu mới → Đặt mật khẩu mới
- Hệ thống cập nhật mật khẩu → User đăng nhập với mật khẩu mới

**Có 2 trường hợp bắt buộc đổi mật khẩu:**
1. **MustChangePassword = true** → Bắt buộc đổi mật khẩu (admin tạo user mới)
2. **Mật khẩu hết hạn sau 6 tháng** → Bắt buộc đổi mật khẩu (bảo mật)

---

## 📚 Khái Niệm Cơ Bản (Cho Người Mới)

### 1. Đổi mật khẩu là gì?

**Đổi mật khẩu** là chức năng cho phép user thay đổi mật khẩu hiện tại:
- User nhập mật khẩu cũ để xác thực
- User nhập mật khẩu mới
- Hệ thống cập nhật mật khẩu trong database

**Ví dụ thực tế:**
```
Giống như đổi mã PIN thẻ ATM:
- Bạn nhập mã PIN cũ → Xác thực
- Bạn nhập mã PIN mới → Đặt mã PIN mới
- Bạn sử dụng mã PIN mới
```

### 2. Tại sao cần đổi mật khẩu?

**Bảo mật:**
- Mật khẩu có thể bị lộ (phishing, keylogger, v.v.)
- Đổi mật khẩu định kỳ → Giảm rủi ro
- Mật khẩu hết hạn sau 6 tháng → Bắt buộc đổi

**Quản lý:**
- Admin tạo user mới → Mật khẩu tạm thời
- User phải đổi mật khẩu ngay → Bảo mật tốt hơn

**Ví dụ:**
```
❌ Không đổi mật khẩu:
- Mật khẩu bị lộ → Attacker có thể đăng nhập mãi mãi
- Mật khẩu yếu → Dễ bị đoán

✅ Đổi mật khẩu định kỳ:
- Mật khẩu bị lộ → Attacker chỉ dùng được trong thời gian ngắn
- Mật khẩu mạnh → Khó bị đoán
```

### 3. MustChangePassword là gì?

**MustChangePassword** là cờ bắt buộc đổi mật khẩu:
- `MustChangePassword = true` → User phải đổi mật khẩu khi đăng nhập
- `MustChangePassword = false` → User không cần đổi mật khẩu

**Khi nào `MustChangePassword = true`?**
- Admin tạo user mới → Mật khẩu tạm thời
- User phải đổi mật khẩu ngay → Bảo mật tốt hơn

**Ví dụ:**
```
Admin tạo user mới:
- Email: user@gmail.com
- Mật khẩu tạm thời: "Kx9#mP2$vL8@" (gửi qua email)
- MustChangePassword = true ✅

User đăng nhập:
- Nhập mật khẩu tạm thời: "Kx9#mP2$vL8@"
- Hệ thống yêu cầu đổi mật khẩu ngay
- User đổi mật khẩu: "MyNewPassword123!"
- MustChangePassword = false ✅
```

### 4. Mật khẩu hết hạn sau 6 tháng

**Tại sao?**
- Bảo mật: Mật khẩu có thể bị lộ theo thời gian
- Đổi mật khẩu định kỳ → Giảm rủi ro
- Hệ thống tự động yêu cầu đổi mật khẩu sau 6 tháng

**Ví dụ:**
```
User đổi mật khẩu: 01/01/2024
- Mật khẩu hết hạn: 01/07/2024 (6 tháng sau)
- User đăng nhập sau 01/07/2024 → Hệ thống yêu cầu đổi mật khẩu
```

---

## 🔍 Giải Thích Từng Bước Chi Tiết

### Bước 1: User truy cập trang đổi mật khẩu

**Ví dụ thực tế:**
User truy cập `/Identity/Account/Manage/ChangePassword`.

**File:** `Areas/Identity/Pages/Account/Manage/ChangePassword.cshtml.cs`

```csharp
// Dòng 86-106: Xử lý khi user truy cập trang đổi mật khẩu
public async Task<IActionResult> OnGetAsync()
{
    // Lấy user hiện tại
    var user = await _userManager.GetUserAsync(User);
    if (user == null)
    {
        return NotFound($"Unable to load user with ID '{_userManager.GetUserId(User)}'.");
    }

    // Kiểm tra user đã có mật khẩu chưa
    var hasPassword = await _userManager.HasPasswordAsync(user);
    if (!hasPassword)
    {
        // User chưa có mật khẩu (đăng nhập bằng Google) → Redirect đến trang đặt mật khẩu
        return RedirectToPage("./SetPassword");
    }

    // Xử lý returnUrl nếu có
    if (!string.IsNullOrEmpty(ReturnUrl))
    {
        ReturnUrl = Uri.UnescapeDataString(ReturnUrl);
    }

    return Page();  // Hiển thị form đổi mật khẩu
}
```

**Giải thích chi tiết:**

1. **`GetUserAsync(User)` làm gì?**
   ```
   Bước 1: Lấy UserId từ claims
           UserId = User.FindFirstValue(ClaimTypes.NameIdentifier)
   
   Bước 2: Tìm user trong database
           SELECT * FROM AspNetUsers WHERE Id = 'user-1'
   
   Bước 3: Trả về user
   ```

2. **`HasPasswordAsync(user)` làm gì?**
   - Kiểm tra user đã có mật khẩu chưa
   - Nếu user đăng nhập bằng Google (không có mật khẩu) → Redirect đến trang đặt mật khẩu
   - Nếu user đã có mật khẩu → Hiển thị form đổi mật khẩu

3. **Form hiển thị:**
   - Mật khẩu hiện tại: (user nhập)
   - Mật khẩu mới: (user nhập)
   - Xác nhận mật khẩu mới: (user nhập)

**View hiển thị:**
```
┌─────────────────────────────────────────────────────────────┐
│  Đổi Mật Khẩu                                               │
│                                                             │
│  Mật khẩu hiện tại: [________________]                       │
│  Mật khẩu mới: [________________]                           │
│  Xác nhận mật khẩu mới: [________________]                  │
│                                                             │
│  [Đổi Mật Khẩu]                                             │
└─────────────────────────────────────────────────────────────┘
```

### Bước 2: User nhập mật khẩu và submit

**Ví dụ thực tế:**
User nhập mật khẩu cũ, mật khẩu mới và click "Đổi Mật Khẩu".

**File:** `Areas/Identity/Pages/Account/Manage/ChangePassword.cshtml.cs`

```csharp
// Dòng 108-146: Xử lý khi user submit form
public async Task<IActionResult> OnPostAsync()
{
    // Validate ModelState
    if (!ModelState.IsValid)
    {
        return Page();  // Hiển thị lại form với lỗi validation
    }

    // Lấy user hiện tại
    var user = await _userManager.GetUserAsync(User);
    if (user == null)
    {
        return NotFound($"Unable to load user with ID '{_userManager.GetUserId(User)}'.");
    }

    // Đổi mật khẩu
    var changePasswordResult = await _userManager.ChangePasswordAsync(
        user, 
        Input.OldPassword,  // Mật khẩu cũ
        Input.NewPassword); // Mật khẩu mới
```

**Giải thích chi tiết:**

1. **Validate ModelState:**
   - Kiểm tra các field bắt buộc (Required)
   - Kiểm tra format (Email, Password)
   - Kiểm tra Compare (ConfirmPassword phải trùng với NewPassword)

2. **`ChangePasswordAsync(user, oldPassword, newPassword)` làm gì?**
   ```
   Bước 1: Xác thực mật khẩu cũ
           - Hash mật khẩu cũ: Hash(Input.OldPassword)
           - So sánh với PasswordHash trong database
           - Nếu không khớp → Trả về lỗi "Mật khẩu cũ không đúng"
   
   Bước 2: Validate mật khẩu mới
           - Kiểm tra độ dài: >= 8 ký tự
           - Kiểm tra độ phức tạp: Chữ hoa, chữ thường, số, ký tự đặc biệt
           - Nếu không hợp lệ → Trả về lỗi
   
   Bước 3: Hash mật khẩu mới
           PasswordHash = Hash(Input.NewPassword)
           // Ví dụ: "$2a$11$xyz..."
   
   Bước 4: Cập nhật password trong database
           UPDATE AspNetUsers 
           SET PasswordHash = '$2a$11$xyz...'
           WHERE Id = 'user-1'
   
   Bước 5: Trả về kết quả
           - Succeeded = true → Thành công
           - Succeeded = false → Thất bại (có lỗi)
   ```

3. **Tại sao phải xác thực mật khẩu cũ?**
   - Bảo mật: Chỉ user biết mật khẩu mới có thể đổi
   - Ngăn attacker đổi mật khẩu nếu user đã đăng nhập

**Ví dụ:**
```
❌ Không xác thực mật khẩu cũ:
- Attacker đăng nhập được (session hijacking)
- Attacker đổi mật khẩu → User không thể đăng nhập nữa

✅ Xác thực mật khẩu cũ:
- Attacker đăng nhập được nhưng không biết mật khẩu cũ
- Attacker không thể đổi mật khẩu
```

### Bước 3: Cập nhật thông tin user sau khi đổi mật khẩu

**Ví dụ thực tế:**
Sau khi đổi mật khẩu thành công, hệ thống cập nhật thông tin user.

**File:** `Areas/Identity/Pages/Account/Manage/ChangePassword.cshtml.cs`

```csharp
// Dòng 121-146: Xử lý sau khi đổi mật khẩu thành công
if (!changePasswordResult.Succeeded)
{
    // Nếu đổi mật khẩu thất bại → Hiển thị lỗi
    foreach (var error in changePasswordResult.Errors)
    {
        ModelState.AddModelError(string.Empty, error.Description);
    }
    return Page();
}

// Cập nhật thời điểm đổi mật khẩu để reset thời hạn 6 tháng và hủy yêu cầu đổi mật khẩu bắt buộc
user.LastPasswordChangedAt = DateTime.UtcNow;
user.MustChangePassword = false;
await _userManager.UpdateAsync(user);

// Refresh sign-in để cập nhật claims
await _signInManager.RefreshSignInAsync(user);
_logger.LogInformation("User changed their password successfully.");
StatusMessage = "Mật khẩu của bạn đã được thay đổi thành công.";

// Redirect về returnUrl nếu có
if (!string.IsNullOrEmpty(ReturnUrl) && Url.IsLocalUrl(ReturnUrl))
{
    return LocalRedirect(ReturnUrl);
}

return RedirectToPage();
```

**Giải thích chi tiết:**

1. **`LastPasswordChangedAt = DateTime.UtcNow`:**
   - Lưu thời gian đổi mật khẩu
   - Dùng để tính toán mật khẩu hết hạn (6 tháng sau)

2. **`MustChangePassword = false`:**
   - Hủy yêu cầu đổi mật khẩu bắt buộc
   - User không cần đổi mật khẩu nữa

3. **`RefreshSignInAsync(user)`:**
   - Refresh cookie đăng nhập
   - Cập nhật claims (nếu có thay đổi)

4. **Database trông như thế nào?**

```
TRƯỚC khi đổi mật khẩu:
Bảng AspNetUsers:
┌─────────────┬──────────────────────┬──────────────────────────────┬──────────────────────────┬──────────────────┐
│ Id          │ Email               │ PasswordHash                 │ LastPasswordChangedAt    │ MustChangePassword│
├─────────────┼──────────────────────┼──────────────────────────────┼──────────────────────────┼──────────────────┤
│ user-1      │ user@gmail.com      │ $2a$11$old_password_hash...   │ 2024-01-01 10:00:00     │ true             │
└─────────────┴──────────────────────┴──────────────────────────────┴──────────────────────────┴──────────────────┘

SAU khi đổi mật khẩu:
Bảng AspNetUsers:
┌─────────────┬──────────────────────┬──────────────────────────────┬──────────────────────────┬──────────────────┐
│ Id          │ Email               │ PasswordHash                 │ LastPasswordChangedAt    │ MustChangePassword│
├─────────────┼──────────────────────┼──────────────────────────────┼──────────────────────────┼──────────────────┤
│ user-1      │ user@gmail.com      │ $2a$11$new_password_hash...   │ 2024-07-15 14:30:00     │ false            │
└─────────────┴──────────────────────┴──────────────────────────────┴──────────────────────────┴──────────────────┘
```

### Bước 4: Xử lý lỗi khi đổi mật khẩu thất bại

**Các lỗi có thể xảy ra:**

1. **Mật khẩu cũ không đúng:**
   ```
   Error: "Incorrect password."
   → User nhập sai mật khẩu cũ
   ```

2. **Mật khẩu mới không đủ mạnh:**
   ```
   Error: "Passwords must be at least 8 characters."
   → Mật khẩu mới < 8 ký tự
   
   Error: "Passwords must have at least one non alphanumeric character."
   → Mật khẩu mới thiếu ký tự đặc biệt
   ```

3. **Mật khẩu mới trùng với mật khẩu cũ:**
   ```
   Error: "You cannot reuse your current password."
   → Mật khẩu mới giống mật khẩu cũ
   ```

**Code:**
```csharp
// Dòng 122-129: Xử lý lỗi
if (!changePasswordResult.Succeeded)
{
    foreach (var error in changePasswordResult.Errors)
    {
        ModelState.AddModelError(string.Empty, error.Description);
    }
    return Page();  // Hiển thị lại form với lỗi
}
```

---

## 🔄 Bắt Buộc Đổi Mật Khẩu

### Trường hợp 1: MustChangePassword = true

**Ví dụ thực tế:**
Admin tạo user mới với mật khẩu tạm thời → User phải đổi mật khẩu ngay.

**File:** `Middleware/ForcePasswordChangeMiddleware.cs`

```csharp
// Dòng 23-42: Middleware bắt buộc đổi mật khẩu
public async Task InvokeAsync(HttpContext context, UserManager<User> userManager)
{
    // Chỉ kiểm tra và chặn GET request, không chặn POST request
    if (context.User.Identity?.IsAuthenticated == true 
        && RequiresAdminProtection(context.Request.Path)
        && context.Request.Method.Equals("GET", StringComparison.OrdinalIgnoreCase))
    {
        var user = await userManager.GetUserAsync(context.User);
        if (user?.MustChangePassword == true && !IsAllowedPath(context.Request.Path))
        {
            // Redirect đến trang đổi mật khẩu
            var returnUrl = Uri.EscapeDataString(context.Request.Path + context.Request.QueryString);
            var redirectUrl = $"/Identity/Account/Manage/ChangePassword?force=true&returnUrl={returnUrl}";
            context.Response.Redirect(redirectUrl);
            return;
        }
    }

    await _next(context);
}

// Dòng 44-47: Kiểm tra path có phải admin area không
private static bool RequiresAdminProtection(PathString path)
{
    return path.HasValue && path.StartsWithSegments("/admin", StringComparison.OrdinalIgnoreCase);
}

// Dòng 49-65: Kiểm tra path được phép (không bị chặn)
private static bool IsAllowedPath(PathString path)
{
    if (!path.HasValue)
    {
        return false;
    }

    foreach (var allowed in AllowedPaths)
    {
        if (path.StartsWithSegments(allowed, StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }
    }

    return false;
}
```

**Giải thích chi tiết:**

1. **`RequiresAdminProtection(path)`:**
   - Chỉ áp dụng cho admin area (`/admin/*`)
   - User truy cập `/admin/*` → Kiểm tra `MustChangePassword`

2. **`IsAllowedPath(path)`:**
   - Cho phép truy cập các path:
     - `/Identity/Account/Manage/ChangePassword` → Đổi mật khẩu
     - `/Identity/Account/Logout` → Đăng xuất

3. **Luồng:**
   ```
   User đăng nhập với MustChangePassword = true
        ↓
   User truy cập /Admin/Dashboard
        ↓
   Middleware kiểm tra: MustChangePassword = true?
        ↓
   Có → Redirect đến /Identity/Account/Manage/ChangePassword?force=true&returnUrl=/Admin/Dashboard
        ↓
   User đổi mật khẩu
        ↓
   MustChangePassword = false
        ↓
   Redirect về /Admin/Dashboard
   ```

### Trường hợp 2: Mật khẩu hết hạn sau 6 tháng

**Ví dụ thực tế:**
User đổi mật khẩu lần cuối cách đây 6 tháng → Hệ thống yêu cầu đổi mật khẩu.

**File:** `Helpers/Filters/PasswordExpirationFilter.cs`

```csharp
// Dòng 36-73: Filter kiểm tra mật khẩu hết hạn
public async Task OnAuthorizationAsync(AuthorizationFilterContext context)
{
    var userPrincipal = context.HttpContext.User;

    // Bỏ qua nếu chưa đăng nhập
    if (userPrincipal?.Identity?.IsAuthenticated != true)
    {
        return;
    }

    // Bỏ qua các path cho phép (đổi mật khẩu, đăng xuất)
    var path = context.HttpContext.Request.Path.Value ?? string.Empty;
    if (ExcludedPaths.Any(p => path.StartsWith(p, StringComparison.OrdinalIgnoreCase)))
    {
        return;
    }

    var user = await _userManager.GetUserAsync(userPrincipal);
    if (user == null)
    {
        return;
    }

    // Kiểm tra mật khẩu đã hết hạn chưa
    var lastChanged = user.LastPasswordChangedAt ?? user.CreatedAt;
    var expirationDate = lastChanged.AddMonths(_expirationMonths);  // 6 tháng

    if (DateTime.UtcNow > expirationDate)
    {
        _logger.LogWarning(
            "Mật khẩu của user {UserId} đã hết hạn (lần đổi cuối: {LastChanged}). Yêu cầu đổi mật khẩu.",
            user.Id, lastChanged);

        // Redirect đến trang đổi mật khẩu
        context.Result = new RedirectToPageResult(
            "/Account/Manage/ChangePassword",
            new { area = "Identity", expired = true });
    }
}
```

**Giải thích chi tiết:**

1. **Tính toán ngày hết hạn:**
   ```
   lastChanged = user.LastPasswordChangedAt ?? user.CreatedAt
   expirationDate = lastChanged.AddMonths(6)
   
   Ví dụ:
   - LastPasswordChangedAt: 2024-01-01
   - ExpirationDate: 2024-07-01 (6 tháng sau)
   - DateTime.UtcNow: 2024-07-15
   - DateTime.UtcNow > ExpirationDate → ✅ Mật khẩu đã hết hạn
   ```

2. **Các path được bỏ qua:**
   - `/Identity/Account/Manage/ChangePassword` → Đổi mật khẩu
   - `/Identity/Account/Logout` → Đăng xuất
   - `/Identity/Account/Login` → Đăng nhập

3. **Luồng:**
   ```
   User đăng nhập
        ↓
   Filter kiểm tra: Mật khẩu đã hết hạn chưa?
        ↓
   Có → Redirect đến /Identity/Account/Manage/ChangePassword?expired=true
        ↓
   User đổi mật khẩu
        ↓
   LastPasswordChangedAt = DateTime.UtcNow
        ↓
   Mật khẩu mới hết hạn sau 6 tháng
   ```

**Cấu hình:**
```csharp
// PasswordExpirationFilter.cs (dòng 33)
_expirationMonths = configuration.GetValue<int>("Security:PasswordExpirationMonths", 6);
// Mặc định: 6 tháng
// Có thể cấu hình trong appsettings.json
```

---

## 🔄 So Sánh: Đổi Mật Khẩu vs Reset Mật Khẩu

### Giống nhau:

| Điểm | Đổi Mật Khẩu | Reset Mật Khẩu |
|------|--------------|----------------|
| Thay đổi mật khẩu | ✅ | ✅ |
| Hash mật khẩu mới | ✅ | ✅ |
| Cập nhật PasswordHash | ✅ | ✅ |
| Cập nhật LastPasswordChangedAt | ✅ | ✅ |

### Khác nhau:

| Điểm | Đổi Mật Khẩu | Reset Mật Khẩu |
|------|--------------|----------------|
| **Cần mật khẩu cũ** | ✅ (bắt buộc) | ❌ (không cần) |
| **Cần token** | ❌ (không cần) | ✅ (bắt buộc) |
| **User đã đăng nhập** | ✅ (phải đăng nhập) | ❌ (chưa đăng nhập) |
| **Gửi email** | ❌ (không gửi) | ✅ (gửi link reset) |
| **Khi nào dùng** | User muốn đổi mật khẩu | User quên mật khẩu |

### Ví dụ minh họa:

**Đổi mật khẩu:**
```
1. User đăng nhập → Đã đăng nhập
2. User truy cập trang đổi mật khẩu
3. User nhập:
   - Mật khẩu cũ: "OldPassword123!"
   - Mật khẩu mới: "NewPassword456!"
4. Hệ thống xác thực mật khẩu cũ → ✅ Đúng
5. Hệ thống đổi mật khẩu → ✅ Thành công
```

**Reset mật khẩu:**
```
1. User quên mật khẩu → Chưa đăng nhập
2. User yêu cầu reset password → Nhập email
3. Hệ thống gửi email với link reset password
4. User click link → Nhập mật khẩu mới
5. Hệ thống reset mật khẩu → ✅ Thành công
```

---

## 📊 Sơ Đồ Luồng Hoàn Chỉnh

### Sơ đồ đổi mật khẩu thông thường:

```
┌─────────────────────────────────────────────────────────────┐
│ 1. User truy cập trang đổi mật khẩu                         │
│    URL: /Identity/Account/Manage/ChangePassword             │
│    User đã đăng nhập                                         │
└────────────────────┬────────────────────────────────────────┘
                     │
                     ▼
┌─────────────────────────────────────────────────────────────┐
│ 2. Kiểm tra user đã có mật khẩu chưa                        │
│    ├─ Chưa có (đăng nhập bằng Google) → Redirect đến        │
│    │  trang đặt mật khẩu                                    │
│    └─ Đã có → Hiển thị form đổi mật khẩu                    │
└────────────────────┬────────────────────────────────────────┘
                     │
                     ▼
┌─────────────────────────────────────────────────────────────┐
│ 3. User nhập mật khẩu và submit                             │
│    - Mật khẩu hiện tại: "OldPassword123!"                  │
│    - Mật khẩu mới: "NewPassword456!"                        │
│    - Xác nhận mật khẩu mới: "NewPassword456!"               │
└────────────────────┬────────────────────────────────────────┘
                     │
                     ▼
┌─────────────────────────────────────────────────────────────┐
│ 4. Hệ thống xác thực mật khẩu cũ                            │
│    - Hash mật khẩu cũ: Hash("OldPassword123!")              │
│    - So sánh với PasswordHash trong database                │
│    ├─ Không khớp → Hiển thị lỗi "Mật khẩu cũ không đúng"   │
│    └─ Khớp → Tiếp tục                                       │
└────────────────────┬────────────────────────────────────────┘
                     │
                     ▼
┌─────────────────────────────────────────────────────────────┐
│ 5. Hệ thống validate mật khẩu mới                           │
│    - Độ dài: >= 8 ký tự?                                    │
│    - Độ phức tạp: Chữ hoa, chữ thường, số, ký tự đặc biệt?│
│    ├─ Không hợp lệ → Hiển thị lỗi                           │
│    └─ Hợp lệ → Tiếp tục                                      │
└────────────────────┬────────────────────────────────────────┘
                     │
                     ▼
┌─────────────────────────────────────────────────────────────┐
│ 6. Hệ thống hash mật khẩu mới                               │
│    PasswordHash = Hash("NewPassword456!")                    │
│    → "$2a$11$new_password_hash..."                          │
└────────────────────┬────────────────────────────────────────┘
                     │
                     ▼
┌─────────────────────────────────────────────────────────────┐
│ 7. Hệ thống cập nhật password trong database                │
│    UPDATE AspNetUsers                                       │
│    SET PasswordHash = '$2a$11$new_password_hash...'         │
│    WHERE Id = 'user-1'                                      │
└────────────────────┬────────────────────────────────────────┘
                     │
                     ▼
┌─────────────────────────────────────────────────────────────┐
│ 8. Hệ thống cập nhật thông tin user                          │
│    - LastPasswordChangedAt = DateTime.UtcNow                 │
│    - MustChangePassword = false                             │
└────────────────────┬────────────────────────────────────────┘
                     │
                     ▼
┌─────────────────────────────────────────────────────────────┐
│ 9. Hệ thống refresh sign-in                                  │
│    - Cập nhật cookie đăng nhập                               │
│    - Cập nhật claims                                         │
└────────────────────┬────────────────────────────────────────┘
                     │
                     ▼
┌─────────────────────────────────────────────────────────────┐
│ 10. Hiển thị thông báo thành công                            │
│     "Mật khẩu của bạn đã được thay đổi thành công."         │
└─────────────────────────────────────────────────────────────┘
```

### Sơ đồ bắt buộc đổi mật khẩu (MustChangePassword = true):

```
┌─────────────────────────────────────────────────────────────┐
│ 1. User đăng nhập với MustChangePassword = true             │
│    - Admin tạo user mới với mật khẩu tạm thời                │
│    - MustChangePassword = true                               │
└────────────────────┬────────────────────────────────────────┘
                     │
                     ▼
┌─────────────────────────────────────────────────────────────┐
│ 2. User truy cập /Admin/Dashboard                           │
│    - User đã đăng nhập                                       │
│    - Path: /admin/*                                          │
└────────────────────┬────────────────────────────────────────┘
                     │
                     ▼
┌─────────────────────────────────────────────────────────────┐
│ 3. ForcePasswordChangeMiddleware kiểm tra                    │
│    - MustChangePassword = true?                              │
│    - Path có phải /admin/*?                                  │
│    ├─ Có → Redirect đến trang đổi mật khẩu                  │
│    └─ Không → Tiếp tục                                       │
└────────────────────┬────────────────────────────────────────┘
                     │
                     ▼
┌─────────────────────────────────────────────────────────────┐
│ 4. User đổi mật khẩu                                         │
│    - Nhập mật khẩu cũ: "Kx9#mP2$vL8@" (tạm thời)            │
│    - Nhập mật khẩu mới: "MyNewPassword123!"                │
└────────────────────┬────────────────────────────────────────┘
                     │
                     ▼
┌─────────────────────────────────────────────────────────────┐
│ 5. Hệ thống đổi mật khẩu thành công                          │
│    - MustChangePassword = false                              │
│    - LastPasswordChangedAt = DateTime.UtcNow                 │
└────────────────────┬────────────────────────────────────────┘
                     │
                     ▼
┌─────────────────────────────────────────────────────────────┐
│ 6. Redirect về /Admin/Dashboard                             │
│    - User có thể truy cập admin area bình thường            │
└─────────────────────────────────────────────────────────────┘
```

### Sơ đồ mật khẩu hết hạn sau 6 tháng:

```
┌─────────────────────────────────────────────────────────────┐
│ 1. User đăng nhập                                            │
│    - LastPasswordChangedAt: 2024-01-01                       │
│    - ExpirationDate: 2024-07-01 (6 tháng sau)                │
└────────────────────┬────────────────────────────────────────┘
                     │
                     ▼
┌─────────────────────────────────────────────────────────────┐
│ 2. User truy cập bất kỳ trang nào                            │
│    - Path: /Home/Index                                       │
└────────────────────┬────────────────────────────────────────┘
                     │
                     ▼
┌─────────────────────────────────────────────────────────────┐
│ 3. PasswordExpirationFilter kiểm tra                        │
│    - DateTime.UtcNow: 2024-07-15                             │
│    - DateTime.UtcNow > ExpirationDate?                       │
│    ├─ Có → Redirect đến trang đổi mật khẩu                   │
│    └─ Không → Tiếp tục                                       │
└────────────────────┬────────────────────────────────────────┘
                     │
                     ▼
┌─────────────────────────────────────────────────────────────┐
│ 4. User đổi mật khẩu                                         │
│    - Nhập mật khẩu cũ                                        │
│    - Nhập mật khẩu mới                                       │
└────────────────────┬────────────────────────────────────────┘
                     │
                     ▼
┌─────────────────────────────────────────────────────────────┐
│ 5. Hệ thống đổi mật khẩu thành công                          │
│    - LastPasswordChangedAt = 2024-07-15                      │
│    - ExpirationDate = 2025-01-15 (6 tháng sau)              │
└─────────────────────────────────────────────────────────────┘
```

---

## 🔐 Bảo Mật và Lưu Ý Quan Trọng

### 1. Phải xác thực mật khẩu cũ

**Tại sao?**
- Bảo mật: Chỉ user biết mật khẩu mới có thể đổi
- Ngăn attacker đổi mật khẩu nếu user đã đăng nhập (session hijacking)

**Code:**
```csharp
// ChangePassword.cshtml.cs (dòng 121)
var changePasswordResult = await _userManager.ChangePasswordAsync(
    user, 
    Input.OldPassword,  // ← Phải nhập mật khẩu cũ
    Input.NewPassword);
```

**Ví dụ:**
```
❌ Không xác thực mật khẩu cũ:
- Attacker đăng nhập được (session hijacking)
- Attacker đổi mật khẩu → User không thể đăng nhập nữa

✅ Xác thực mật khẩu cũ:
- Attacker đăng nhập được nhưng không biết mật khẩu cũ
- Attacker không thể đổi mật khẩu
```

### 2. Mật khẩu mới phải đủ mạnh

**Yêu cầu:**
- Độ dài: >= 8 ký tự
- Chữ hoa: Ít nhất 1 ký tự
- Chữ thường: Ít nhất 1 ký tự
- Số: Ít nhất 1 ký tự
- Ký tự đặc biệt: Ít nhất 1 ký tự

**Code:**
```csharp
// Program.cs (dòng 65-71)
options.Password.RequireDigit = true;  // Yêu cầu số
options.Password.RequiredLength = 8;   // Mật khẩu tối thiểu 8 ký tự
options.Password.RequireNonAlphanumeric = true;  // Yêu cầu ký tự đặc biệt
options.Password.RequireUppercase = true;  // Yêu cầu chữ viết hoa
options.Password.RequireLowercase = true;  // Yêu cầu chữ viết thường
```

### 3. Mật khẩu hết hạn sau 6 tháng

**Tại sao?**
- Bảo mật: Mật khẩu có thể bị lộ theo thời gian
- Đổi mật khẩu định kỳ → Giảm rủi ro

**Code:**
```csharp
// PasswordExpirationFilter.cs (dòng 60-63)
var lastChanged = user.LastPasswordChangedAt ?? user.CreatedAt;
var expirationDate = lastChanged.AddMonths(_expirationMonths);  // 6 tháng

if (DateTime.UtcNow > expirationDate)
{
    // Redirect đến trang đổi mật khẩu
}
```

### 4. MustChangePassword = true cho user mới

**Tại sao?**
- Admin tạo user mới với mật khẩu tạm thời
- Mật khẩu tạm thời được gửi qua email (có thể bị lộ)
- User phải đổi mật khẩu ngay → Bảo mật tốt hơn

**Code:**
```csharp
// UsersController.cs (dòng 332)
user.MustChangePassword = true;  // Bắt buộc đổi mật khẩu
```

### 5. Refresh sign-in sau khi đổi mật khẩu

**Tại sao?**
- Cập nhật cookie đăng nhập
- Cập nhật claims (nếu có thay đổi)
- Đảm bảo session hợp lệ

**Code:**
```csharp
// ChangePassword.cshtml.cs (dòng 136)
await _signInManager.RefreshSignInAsync(user);
```

---

## ❓ Câu Hỏi Thường Gặp (FAQ)

### Q1: Tại sao phải nhập mật khẩu cũ khi đổi mật khẩu?

**A:** Vì bảo mật:
- Chỉ user biết mật khẩu mới có thể đổi
- Ngăn attacker đổi mật khẩu nếu user đã đăng nhập (session hijacking)

**Ví dụ:**
```
❌ Không xác thực mật khẩu cũ:
- Attacker đăng nhập được (session hijacking)
- Attacker đổi mật khẩu → User không thể đăng nhập nữa

✅ Xác thực mật khẩu cũ:
- Attacker đăng nhập được nhưng không biết mật khẩu cũ
- Attacker không thể đổi mật khẩu
```

### Q2: Mật khẩu hết hạn sau bao lâu?

**A:** 6 tháng:
- Mật khẩu hết hạn sau 6 tháng kể từ lần đổi cuối
- Hệ thống tự động yêu cầu đổi mật khẩu

**Ví dụ:**
```
User đổi mật khẩu: 01/01/2024
- Mật khẩu hết hạn: 01/07/2024 (6 tháng sau)
- User đăng nhập sau 01/07/2024 → Hệ thống yêu cầu đổi mật khẩu
```

### Q3: MustChangePassword = true là gì?

**A:** Cờ bắt buộc đổi mật khẩu:
- `MustChangePassword = true` → User phải đổi mật khẩu khi đăng nhập
- `MustChangePassword = false` → User không cần đổi mật khẩu

**Khi nào `MustChangePassword = true`?**
- Admin tạo user mới → Mật khẩu tạm thời
- User phải đổi mật khẩu ngay → Bảo mật tốt hơn

**Ví dụ:**
```
Admin tạo user mới:
- Email: user@gmail.com
- Mật khẩu tạm thời: "Kx9#mP2$vL8@" (gửi qua email)
- MustChangePassword = true ✅

User đăng nhập:
- Nhập mật khẩu tạm thời: "Kx9#mP2$vL8@"
- Hệ thống yêu cầu đổi mật khẩu ngay
- User đổi mật khẩu: "MyNewPassword123!"
- MustChangePassword = false ✅
```

### Q4: Đổi mật khẩu và reset mật khẩu khác nhau như thế nào?

**A:** Khác nhau về cách thức:
- **Đổi mật khẩu:** User đã đăng nhập, nhập mật khẩu cũ, đổi mật khẩu mới
- **Reset mật khẩu:** User quên mật khẩu, yêu cầu reset, nhận email với link, đặt mật khẩu mới

**Ví dụ:**
```
Đổi mật khẩu:
1. User đăng nhập → Đã đăng nhập
2. User truy cập trang đổi mật khẩu
3. User nhập mật khẩu cũ + mật khẩu mới
4. Hệ thống đổi mật khẩu

Reset mật khẩu:
1. User quên mật khẩu → Chưa đăng nhập
2. User yêu cầu reset password → Nhập email
3. Hệ thống gửi email với link reset
4. User click link → Nhập mật khẩu mới
5. Hệ thống reset mật khẩu
```

### Q5: Nếu user đăng nhập bằng Google thì sao?

**A:** User không có mật khẩu:
- User đăng nhập bằng Google → Không có mật khẩu
- User truy cập trang đổi mật khẩu → Redirect đến trang đặt mật khẩu
- User đặt mật khẩu → Sau đó có thể đổi mật khẩu

**Code:**
```csharp
// ChangePassword.cshtml.cs (dòng 94-98)
var hasPassword = await _userManager.HasPasswordAsync(user);
if (!hasPassword)
{
    return RedirectToPage("./SetPassword");  // Redirect đến trang đặt mật khẩu
}
```

---

## 🎯 Tóm Tắt Cho Người Mới Bắt Đầu

### Đổi mật khẩu là gì?

**Đổi mật khẩu = Thay đổi mật khẩu hiện tại:**
- User nhập mật khẩu cũ để xác thực
- User nhập mật khẩu mới
- Hệ thống cập nhật mật khẩu trong database

### Có 2 trường hợp bắt buộc đổi mật khẩu:

1. **MustChangePassword = true** → Bắt buộc đổi mật khẩu (admin tạo user mới)
2. **Mật khẩu hết hạn sau 6 tháng** → Bắt buộc đổi mật khẩu (bảo mật)

### Cách hoạt động:

```
1. User truy cập trang đổi mật khẩu
   ↓
2. User nhập mật khẩu cũ + mật khẩu mới
   ↓
3. Hệ thống xác thực mật khẩu cũ
   ↓
4. Hệ thống validate mật khẩu mới
   ↓
5. Hệ thống hash mật khẩu mới
   ↓
6. Hệ thống cập nhật password trong database
   ↓
7. Hệ thống cập nhật LastPasswordChangedAt và MustChangePassword
   ↓
8. Hệ thống refresh sign-in
```

### Ví dụ thực tế:

**Giống như đổi mã PIN thẻ ATM:**
- Bạn nhập mã PIN cũ → Xác thực
- Bạn nhập mã PIN mới → Đặt mã PIN mới
- Bạn sử dụng mã PIN mới

**Trong website:**
- User nhập mật khẩu cũ → Xác thực
- User nhập mật khẩu mới → Đặt mật khẩu mới
- User sử dụng mật khẩu mới

---

## Kết luận

**Đổi mật khẩu là gì?**
- Chức năng cho phép user thay đổi mật khẩu hiện tại
- User nhập mật khẩu cũ để xác thực
- User nhập mật khẩu mới

**Tại sao cần đổi mật khẩu?**
- Bảo mật: Mật khẩu có thể bị lộ, đổi mật khẩu định kỳ giảm rủi ro
- Quản lý: Admin tạo user mới với mật khẩu tạm thời, user phải đổi ngay

**Có 2 trường hợp bắt buộc đổi mật khẩu:**
1. **MustChangePassword = true** → Bắt buộc đổi mật khẩu (admin tạo user mới)
2. **Mật khẩu hết hạn sau 6 tháng** → Bắt buộc đổi mật khẩu (bảo mật)

**Lưu ý quan trọng:**
- Phải xác thực mật khẩu cũ (bảo mật)
- Mật khẩu mới phải đủ mạnh (>= 8 ký tự, đủ loại ký tự)
- Mật khẩu hết hạn sau 6 tháng (bảo mật)
- MustChangePassword = true cho user mới (bảo mật)
- Refresh sign-in sau khi đổi mật khẩu (cập nhật session)

