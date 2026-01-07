## 5. Quản lý người dùng & bảo mật tổng thể

### Mục tiêu tài liệu

Tài liệu này dành cho **developer mới tham gia dự án** hoặc **người cần hiểu sâu về business logic** của module quản lý người dùng và bảo mật. Sau khi đọc, bạn sẽ hiểu rõ:

1. **Quản lý người dùng:** Admin quản lý tài khoản (Customer/Admin/Staff) như thế nào
2. **ASP.NET Core Identity:** Cấu hình đăng ký, đăng nhập, reset password, xác thực email
3. **Bảo mật nâng cao:** 2FA, logging, security headers, rate limiting, CSRF protection
4. **Code cụ thể:** File nào, hàm nào xử lý từng chức năng bảo mật

### Cấu trúc tài liệu

- **5.1 - Quản lý người dùng trong Admin:** CRUD user, lock/unlock, soft delete
- **5.2 - ASP.NET Core Identity:** Đăng ký, đăng nhập, reset password, xác thực email
- **5.3 - Bảo mật nâng cao:** 2FA, LoginAttempt logging
- **5.4 - Security Headers & Middleware:** HTTPS, HSTS, rate limiting, exception handling
- **5.5 - CSRF & Input Validation:** Bảo vệ chống tấn công, validate input
- **5.6 - Session & Cookie Security:** Cấu hình cookie, session bảo mật
- **5.7 - Troubleshooting & Best Practices:** Các lỗi thường gặp và cách xử lý

### Khái niệm cơ bản cần biết

**1. ASP.NET Core Identity:**
- Framework quản lý authentication và authorization
- Cung cấp: User, Role, Password hashing, Email confirmation, 2FA
- Database: Bảng `AspNetUsers`, `AspNetRoles`, `AspNetUserRoles`, v.v.

**2. UserManager & RoleManager:**
- `UserManager<User>` - Quản lý user (tạo, xóa, đổi password, gán role)
- `RoleManager<IdentityRole>` - Quản lý role (tạo, xóa role)

**3. Lockout:**
- Khóa tài khoản khi đăng nhập sai nhiều lần
- `LockoutEnd` - Thời điểm hết hạn khóa
- `AccessFailedCount` - Số lần đăng nhập sai

**4. Soft Delete:**
- Không xóa vĩnh viễn, chỉ đánh dấu `IsDeleted = true`
- Giữ lịch sử đơn hàng, audit trail

**5. Defense in Depth:**
- Nhiều lớp bảo vệ: Identity + 2FA + Rate Limiting + CSRF + Security Headers
- Nếu một lớp bị phá → các lớp khác vẫn bảo vệ

> **Gợi ý:** Khi đọc tài liệu, nên mở song song các file controller (`Areas/Admin/Controllers/UsersController.cs`), view (`Areas/Admin/Views/Users/*.cshtml`), và service/helper liên quan để dễ hình dung và theo dõi code thực tế.

---

### 5.1. Quản lý người dùng trong Admin (`Areas/Admin/Controllers/UsersController.cs`)

#### 5.1.0. Tổng quan

**Controller:** `Areas/Admin/Controllers/UsersController.cs`

**Authorization:** 
- `[Authorize(Roles = "Admin")]` - Chỉ Admin mới quản lý user
- Staff không có quyền quản lý user (chỉ Admin)

**Dependencies (được inject qua constructor):**
- `ApplicationDbContext _context` - Truy cập database (join với bảng `AspNetRoles`, `AspNetUserRoles`, `LoginAttempts`, `UserTwoFactor`)
- `UserManager<User> _userManager` - Quản lý user (tạo, xóa, đổi password, gán role, lockout)
- `IEmailService _emailService` - Gửi email thông báo/mật khẩu tạm
- `ILogger<UsersController> _logger` - Ghi log thao tác admin
- `PasswordGenerator` - Tạo mật khẩu ngẫu nhiên mạnh khi admin tạo user

**Các action chính:**
- `Index()` - Danh sách khách hàng (Customer), kèm trạng thái 2FA và số lần login fail 24h gần nhất.
- `Administrators()` - Danh sách Admin/Staff, kèm trạng thái 2FA và số lần login fail 24h gần nhất.
- `Create()` - Tạo user mới (POST trả về JSON cho AJAX form).
- `Edit()` - Sửa thông tin cơ bản (email, họ tên, phone) và ghi log thay đổi.
- `ToggleLockout()` - Khóa/mở khóa tài khoản (POST JSON, có CSRF, cấm admin tự khóa mình).
- `DeleteConfirmed()` - Xóa user (soft delete + lockout dài hạn, POST JSON, cấm admin tự xóa mình).

#### 5.1.1. Danh sách khách hàng (`Index`)

**Action:** `Task<IActionResult> Index(string? search, int page = 1)`

**URL:** `/admin/users` hoặc `/admin/users?search=john&page=2`

**Mục đích:** Hiển thị danh sách tất cả user có role `Customer`

**Luồng xử lý:**

**Bước 1: Lấy role Customer**

```csharp
var customerRole = await _roleManager.FindByNameAsync("Customer");
if (customerRole == null)
{
    return NotFound("Role Customer không tồn tại");
}
```

**Bước 2: Query users có role Customer**

```csharp
// Lấy danh sách UserId có role Customer
var customerUserIds = await _context.UserRoles
    .Where(ur => ur.RoleId == customerRole.Id)
    .Select(ur => ur.UserId)
    .ToListAsync();

// Query users
var query = _context.Users
    .Where(u => customerUserIds.Contains(u.Id) && !u.IsDeleted);
```

**Bước 3: Áp dụng search (nếu có)**

```csharp
if (!string.IsNullOrEmpty(search))
{
    var searchTerm = search.Trim();
    query = query.Where(u => 
        u.Email.Contains(searchTerm) ||
        u.FullName.Contains(searchTerm) ||
        u.PhoneNumber.Contains(searchTerm));
}
```

**Bước 4: Pagination**

```csharp
const int pageSize = 20;
var totalUsers = await query.CountAsync();
var totalPages = (int)Math.Ceiling(totalUsers / (double)pageSize);

var users = await query
    .OrderByDescending(u => u.CreatedAt)
    .Skip((page - 1) * pageSize)
    .Take(pageSize)
    .ToListAsync();
```

**Bước 5: Map Entity → ViewModel và trả về View**

```csharp
var viewModel = new UserListViewModel
{
    Users = users.Select(u => new UserViewModel
    {
        Id = u.Id,
        Email = u.Email,
        FullName = u.FullName,
        PhoneNumber = u.PhoneNumber,
        IsBlocked = u.LockoutEnd.HasValue && u.LockoutEnd > DateTimeOffset.Now,
        CreatedAt = u.CreatedAt,
        LastLoginAt = u.LastLoginAt
    }).ToList(),
    CurrentPage = page,
    TotalPages = totalPages,
    Search = search
};

return View(viewModel);
```

#### 5.1.2. Danh sách Admin/Staff (`Administrators`)

**Action:** `Task<IActionResult> Administrators()`

**Mục đích:** Hiển thị danh sách user có role `Admin` hoặc `Staff`

**Luồng xử lý:**

```csharp
var adminRole = await _roleManager.FindByNameAsync("Admin");
var staffRole = await _roleManager.FindByNameAsync("Staff");

var adminUserIds = await _context.UserRoles
    .Where(ur => ur.RoleId == adminRole.Id || ur.RoleId == staffRole.Id)
    .Select(ur => ur.UserId)
    .ToListAsync();

var administrators = await _context.Users
    .Where(u => adminUserIds.Contains(u.Id) && !u.IsDeleted)
    .OrderByDescending(u => u.CreatedAt)
    .ToListAsync();

// Map và trả về view
```

#### 5.1.3. Tạo user mới (`Create`) - Chi tiết từng bước

**Action GET:** `IActionResult Create()` - Hiển thị form trống  
**Action POST:** `Task<IActionResult> Create(UserCreateViewModel model)` - Xử lý submit

**URL:**
- GET: `/admin/users/create`
- POST: `/admin/users/create`

##### Luồng xử lý POST chi tiết

**Bước 1: Admin điền form và submit**

Form có các field:
- `FullName` - Họ tên đầy đủ
- `Email` - Email (dùng làm username)
- `PhoneNumber` - Số điện thoại
- `Role` - Role (Admin, Staff, Customer)
- `IsBlocked` - Checkbox khóa tài khoản ngay

**Bước 2: Validate ModelState**

```csharp
if (!ModelState.IsValid)
{
    // Reload view với lỗi validation
    return View(model);
}
```

**Bước 3: Validate input bằng InputValidationHelper**

```csharp
// Validate tên
var (isValidName, nameError) = InputValidationHelper.ValidateName(model.FullName);
if (!isValidName)
{
    ModelState.AddModelError(nameof(model.FullName), nameError);
    return View(model);
}

// Validate email
var (isValidEmail, emailError) = InputValidationHelper.ValidateEmail(model.Email);
if (!isValidEmail)
{
    ModelState.AddModelError(nameof(model.Email), emailError);
    return View(model);
}

// Validate số điện thoại
var (isValidPhone, phoneError) = InputValidationHelper.ValidateVietnamesePhoneNumber(model.PhoneNumber);
if (!isValidPhone)
{
    ModelState.AddModelError(nameof(model.PhoneNumber), phoneError);
    return View(model);
}
```

**Bước 4: Kiểm tra email đã tồn tại chưa**

```csharp
var existingUser = await _userManager.FindByEmailAsync(model.Email);
if (existingUser != null)
{
    ModelState.AddModelError(nameof(model.Email), "Email này đã được sử dụng");
    return View(model);
}
```

**Bước 5: Tạo user entity**

```csharp
var user = new User
{
    UserName = model.Email,  // Username = Email
    Email = model.Email,
    FullName = model.FullName,
    PhoneNumber = model.PhoneNumber,
    EmailConfirmed = true,  // Admin tạo → không cần xác thực email
    CreatedAt = DateTime.Now,
    IsDeleted = false
};

// Tạo user (chưa có password)
var result = await _userManager.CreateAsync(user);
if (!result.Succeeded)
{
    // Xử lý lỗi từ Identity
    foreach (var error in result.Errors)
    {
        ModelState.AddModelError("", error.Description);
    }
    return View(model);
}
```

**Giải thích `CreateAsync()`:**
- Tạo user trong database (bảng `AspNetUsers`)
- Hash password nếu có (nhưng chưa set password ở đây)
- Validate theo Identity options (email unique, v.v.)

**Bước 6: Tạo mật khẩu ngẫu nhiên**

```csharp
var temporaryPassword = PasswordGenerator.GenerateStrongPassword(12);
```

**Giải thích `GenerateStrongPassword()`:**
- Tạo mật khẩu 12 ký tự ngẫu nhiên
- Bao gồm: chữ hoa, chữ thường, số, ký tự đặc biệt
- Ví dụ: `Kx9#mP2$vL8@`

**Code mẫu PasswordGenerator:**

```csharp
public static string GenerateStrongPassword(int length = 12)
{
    const string uppercase = "ABCDEFGHIJKLMNOPQRSTUVWXYZ";
    const string lowercase = "abcdefghijklmnopqrstuvwxyz";
    const string digits = "0123456789";
    const string special = "!@#$%^&*()_+-=[]{}|;:,.<>?";
    const string allChars = uppercase + lowercase + digits + special;
    
    var random = new Random();
    var password = new StringBuilder();
    
    // Đảm bảo có ít nhất 1 ký tự mỗi loại
    password.Append(uppercase[random.Next(uppercase.Length)]);
    password.Append(lowercase[random.Next(lowercase.Length)]);
    password.Append(digits[random.Next(digits.Length)]);
    password.Append(special[random.Next(special.Length)]);
    
    // Thêm các ký tự ngẫu nhiên còn lại
    for (int i = password.Length; i < length; i++)
    {
        password.Append(allChars[random.Next(allChars.Length)]);
    }
    
    // Xáo trộn để không dự đoán được vị trí
    return new string(password.ToString().OrderBy(x => random.Next()).ToArray());
}
```

**Bước 7: Set password cho user**

```csharp
var passwordResult = await _userManager.AddPasswordAsync(user, temporaryPassword);
if (!passwordResult.Succeeded)
{
    // Xóa user nếu set password fail
    await _userManager.DeleteAsync(user);
    foreach (var error in passwordResult.Errors)
    {
        ModelState.AddModelError("", error.Description);
    }
    return View(model);
}
```

**Giải thích `AddPasswordAsync()`:**
- Hash password bằng thuật toán (mặc định: PBKDF2)
- Lưu hash vào database (không lưu plaintext)
- Validate password theo policy (độ dài, độ phức tạp)

**Bước 8: Gán role**

```csharp
var roleResult = await _userManager.AddToRoleAsync(user, model.Role);
if (!roleResult.Succeeded)
{
    // Xử lý lỗi
    foreach (var error in roleResult.Errors)
    {
        ModelState.AddModelError("", error.Description);
    }
    return View(model);
}
```

**Giải thích `AddToRoleAsync()`:**
- Thêm record vào bảng `AspNetUserRoles`
- User có thể có nhiều role (nếu cần)

**Bước 9: Khóa tài khoản (nếu IsBlocked = true)**

```csharp
if (model.IsBlocked)
{
    await _userManager.SetLockoutEndDateAsync(user, new DateTimeOffset(new DateTime(2099, 12, 31)));
    await _userManager.SetAccessFailedCountAsync(user, 5);
}
```

**Bước 10: Gửi email thông báo**

```csharp
try
{
    await _emailService.SendTemporaryPasswordEmailAsync(
        user.Email,
        user.FullName,
        temporaryPassword
    );
}
catch (Exception ex)
{
    // Log lỗi nhưng không fail việc tạo user
    _logger.LogError(ex, "Không thể gửi email cho user {UserId}", user.Id);
}
```

**Nội dung email mẫu:**

```
Chào {FullName},

Tài khoản của bạn đã được tạo trên PickleBallStore.

Thông tin đăng nhập:
- Email: {Email}
- Mật khẩu tạm: {TemporaryPassword}

Vui lòng đăng nhập và đổi mật khẩu ngay để bảo mật tài khoản.

Link đăng nhập: https://pickleballstore.com/Identity/Account/Login
```

**Lưu ý bảo mật:**
- Mật khẩu chỉ gửi qua email, không log plaintext
- User được yêu cầu đổi mật khẩu ngay sau khi đăng nhập

**Bước 11: Log và redirect**

```csharp
_logger.LogInformation(
    "Admin {AdminId} đã tạo user mới: {Email}, Role: {Role}",
    User.GetUserId(),
    user.Email,
    model.Role
);

TempData["Success"] = $"Đã tạo tài khoản {user.Email} thành công. Mật khẩu tạm đã được gửi qua email.";
return RedirectToAction("Index");
```

#### 5.1.4. Khóa/Mở khóa tài khoản (`ToggleLockout`)

**Action:** `Task<IActionResult> ToggleLockout(string id, bool isLocked)`

**URL:** POST `/admin/users/togglelockout?id={userId}&isLocked=true`

**Mục đích:** Khóa hoặc mở khóa tài khoản user

##### Luồng xử lý chi tiết

**Bước 1: Load user**

```csharp
var user = await _userManager.FindByIdAsync(id);
if (user == null)
{
    return Json(new { success = false, message = "User không tồn tại" });
}
```

**Bước 2: Kiểm tra không cho phép tự khóa chính mình**

```csharp
var currentUserId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
if (user.Id == currentUserId)
{
    return Json(new { 
        success = false, 
        message = "Bạn không thể khóa chính mình" 
    });
}
```

**Bước 3: Khóa hoặc mở khóa**

**Nếu khóa (`isLocked = true`):**

```csharp
if (isLocked)
{
    // Khóa tài khoản lâu dài (đến năm 2099)
    await _userManager.SetLockoutEndDateAsync(
        user, 
        new DateTimeOffset(new DateTime(2099, 12, 31))
    );
    
    // Set AccessFailedCount = 5 để đảm bảo bị khóa
    await _userManager.SetAccessFailedCountAsync(user, 5);
    
    _logger.LogInformation(
        "Admin {AdminId} đã khóa tài khoản {UserId} ({Email})",
        currentUserId,
        user.Id,
        user.Email
    );
}
```

**Nếu mở khóa (`isLocked = false`):**

```csharp
else
{
    // Mở khóa: set LockoutEnd về quá khứ
    await _userManager.SetLockoutEndDateAsync(
        user, 
        new DateTimeOffset(new DateTime(2000, 1, 1))
    );
    
    // Reset AccessFailedCount
    await _userManager.SetAccessFailedCountAsync(user, 0);
    
    // Reset lockout (nếu có)
    await _userManager.ResetAccessFailedCountAsync(user);
    
    _logger.LogInformation(
        "Admin {AdminId} đã mở khóa tài khoản {UserId} ({Email})",
        currentUserId,
        user.Id,
        user.Email
    );
}
```

**Bước 4: Trả về kết quả**

```csharp
return Json(new { 
    success = true, 
    message = isLocked ? "Đã khóa tài khoản" : "Đã mở khóa tài khoản",
    isLocked = isLocked
});
```

**Giải thích Lockout:**
- `LockoutEnd` - Thời điểm hết hạn khóa
- Nếu `LockoutEnd > DateTimeOffset.Now` → tài khoản bị khóa
- `AccessFailedCount` - Số lần đăng nhập sai (khi đạt ngưỡng → tự động khóa)

#### 5.1.5. Xóa user (`DeleteConfirmed`) - Soft Delete

**Action:** `Task<IActionResult> DeleteConfirmed(string id)`

**URL:** POST `/admin/users/delete/{id}`

**Mục đích:** Xóa user (soft delete) - không xóa vĩnh viễn

##### Luồng xử lý chi tiết

**Bước 1: Load user**

```csharp
var user = await _userManager.FindByIdAsync(id);
if (user == null)
{
    return Json(new { success = false, message = "User không tồn tại" });
}
```

**Bước 2: Kiểm tra không cho phép tự xóa chính mình**

```csharp
var currentUserId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
if (user.Id == currentUserId)
{
    return Json(new { 
        success = false, 
        message = "Bạn không thể xóa chính mình" 
    });
}
```

**Bước 3: Kiểm tra user có đơn hàng không (tùy chọn)**

```csharp
var hasOrders = await _context.Orders
    .AnyAsync(o => o.UserId == user.Id && !o.IsDeleted);

if (hasOrders)
{
    // Có thể cảnh báo nhưng vẫn cho phép xóa (soft delete)
    // Hoặc không cho xóa nếu muốn giữ nguyên dữ liệu
}
```

**Bước 4: Soft delete**

```csharp
// Đánh dấu xóa
user.IsDeleted = true;
user.UpdatedAt = DateTime.Now;

// Khóa tài khoản vĩnh viễn (để đảm bảo không thể đăng nhập)
await _userManager.SetLockoutEndDateAsync(
    user, 
    new DateTimeOffset(new DateTime(2099, 12, 31))
);
await _userManager.SetAccessFailedCountAsync(user, 5);

// Lưu thay đổi
await _userManager.UpdateAsync(user);
```

**Bước 5: Log và trả về kết quả**

```csharp
_logger.LogInformation(
    "Admin {AdminId} đã xóa (soft delete) user {UserId} ({Email})",
    currentUserId,
    user.Id,
    user.Email
);

return Json(new { 
    success = true, 
    message = "Đã xóa tài khoản thành công" 
});
```

**Tại sao soft delete?**

1. **Giữ lịch sử đơn hàng:**
   - Foreign Key `Orders.UserId` → nếu hard delete → vi phạm constraint
   - Đơn hàng cũ vẫn cần biết user đã mua

2. **Audit trail:**
   - Biết ai đã tạo đơn, coupon đã dùng bởi user nào
   - Phục vụ giải quyết tranh chấp

3. **Khôi phục:**
   - Nếu xóa nhầm → có thể khôi phục:
     - Set `IsDeleted = false`
     - Set `LockoutEnd` về quá khứ
     - Reset `AccessFailedCount = 0`

**Lưu ý:** User đã xóa không thể đăng nhập (vì `IsDeleted = true` và bị lockout)

### 5.2. ASP.NET Core Identity (Customer-facing)

#### 5.2.0. Tổng quan

**Identity là gì?**
- Framework quản lý authentication và authorization của ASP.NET Core
- Cung cấp: User management, Password hashing, Email confirmation, 2FA, Role management
- Database: Tự động tạo các bảng `AspNetUsers`, `AspNetRoles`, `AspNetUserRoles`, v.v.

**Razor Pages của Identity:**
- `/Identity/Account/Login` - Đăng nhập
- `/Identity/Account/Register` - Đăng ký
- `/Identity/Account/ForgotPassword` - Quên mật khẩu
- `/Identity/Account/ResetPassword` - Reset mật khẩu
- `/Identity/Account/Manage` - Quản lý tài khoản

#### 5.2.1. Cấu hình Identity trong Program.cs

**Đăng ký Identity (trích từ `Program.cs` hiện tại):**

```csharp
builder.Services.AddIdentity<User, IdentityRole>(options =>
{
    // Password policy
    options.Password.RequireDigit = true;
    options.Password.RequiredLength = 8;
    options.Password.RequireNonAlphanumeric = true;
    options.Password.RequireUppercase = true;
    options.Password.RequireLowercase = true;
    options.Password.RequiredUniqueChars = 1;

    // Lockout options
    options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
    options.Lockout.MaxFailedAccessAttempts = 5;
    options.Lockout.AllowedForNewUsers = true;
    
    // User options
    options.User.RequireUniqueEmail = true;
    
    // Sign-in options
    options.SignIn.RequireConfirmedEmail = true;
    options.SignIn.RequireConfirmedAccount = true;

    // Role claim type
    options.ClaimsIdentity.RoleClaimType = "role";
})
.AddEntityFrameworkStores<ApplicationDbContext>()
.AddDefaultTokenProviders()
.AddDefaultUI();
```

**Giải thích các option (bản hiện tại):**

- **Password policy:** vẫn yêu cầu mật khẩu mạnh (>= 8 ký tự, có số, chữ hoa, chữ thường, ký tự đặc biệt).
- **Lockout:** sau 5 lần đăng nhập sai, tài khoản bị khóa 15 phút (`DefaultLockoutTimeSpan = 15`).
- **RequireConfirmedEmail/Account:** bắt buộc user xác thực email/tài khoản trước khi đăng nhập.
- **RoleClaimType `"role"`:** đồng bộ với front-end/authorization filter dùng claim `"role"` để check quyền.

#### 5.2.2. Đăng ký (Register)

**Luồng xử lý:**

**Bước 1: User điền form đăng ký**

Form có:
- `Email` - Email (dùng làm username)
- `Password` - Mật khẩu
- `ConfirmPassword` - Xác nhận mật khẩu
- `FullName` - Họ tên (nếu có custom field)

**Bước 2: Identity validate và tạo user**

```csharp
// Trong Identity Razor Page (tự động)
var user = new User 
{ 
    UserName = Input.Email, 
    Email = Input.Email,
    FullName = Input.FullName  // Custom field
};

var result = await _userManager.CreateAsync(user, Input.Password);
```

**Bước 3: Gửi email xác thực**

```csharp
if (result.Succeeded)
{
    // Tạo token xác thực email
    var token = await _userManager.GenerateEmailConfirmationTokenAsync(user);
    
    // Tạo URL xác thực
    var callbackUrl = Url.Page(
        "/Account/ConfirmEmail",
        pageHandler: null,
        values: new { area = "Identity", userId = user.Id, code = token },
        protocol: Request.Scheme);
    
    // Gửi email
    await _emailService.SendEmailConfirmationAsync(user.Email, callbackUrl);
    
    // Redirect đến trang thông báo "Kiểm tra email"
    return RedirectToPage("RegisterConfirmation", new { email = Input.Email });
}
```

**Bước 4: User click link trong email**

- Link dạng: `https://pickleballstore.com/Identity/Account/ConfirmEmail?userId=xxx&code=yyy`
- Identity verify token và confirm email

**Bước 5: User có thể đăng nhập**

- Sau khi confirm email, `EmailConfirmed = true`
- User có thể đăng nhập bình thường

#### 5.2.3. Đăng nhập (Login)

**Luồng xử lý:**

**Bước 1: User nhập email và password**

**Bước 2: Identity validate**

```csharp
// Trong Identity Razor Page
var result = await _signInManager.PasswordSignInAsync(
    Input.Email, 
    Input.Password, 
    Input.RememberMe,  // Remember me checkbox
    lockoutOnFailure: true  // Khóa tài khoản nếu đăng nhập sai nhiều lần
);
```

**Bước 3: Kiểm tra kết quả**

```csharp
if (result.Succeeded)
{
    // Đăng nhập thành công
    // Ghi log đăng nhập
    await LogLoginAttemptAsync(user.Id, user.UserName, true, null);
    
    // Cập nhật LastLoginAt
    user.LastLoginAt = DateTime.Now;
    await _userManager.UpdateAsync(user);
    
    // Merge cart (nếu có)
    await _cartService.MergeCartAsync(user.Id);
    
    return LocalRedirect(returnUrl ?? "/");
}
else if (result.RequiresTwoFactor)
{
    // Yêu cầu 2FA
    return RedirectToPage("./LoginWith2fa", new { ReturnUrl = returnUrl, RememberMe = Input.RememberMe });
}
else if (result.IsLockedOut)
{
    // Tài khoản bị khóa
    return RedirectToPage("./Lockout");
}
else
{
    // Đăng nhập thất bại
    await LogLoginAttemptAsync(null, Input.Email, false, "Sai mật khẩu");
    ModelState.AddModelError(string.Empty, "Email hoặc mật khẩu không đúng");
    return Page();
}
```

#### 5.2.4. Quên mật khẩu (Forgot Password)

**Luồng xử lý:**

**Bước 1: User nhập email**

**Bước 2: Tạo token reset password**

```csharp
var user = await _userManager.FindByEmailAsync(Input.Email);
if (user == null || !(await _userManager.IsEmailConfirmedAsync(user)))
{
    // Không hiển thị lỗi cụ thể (bảo mật)
    return RedirectToPage("./ForgotPasswordConfirmation");
}

// Tạo token reset password
var code = await _userManager.GeneratePasswordResetTokenAsync(user);

// Tạo URL reset
var callbackUrl = Url.Page(
    "/Account/ResetPassword",
    pageHandler: null,
    values: new { code },
    protocol: Request.Scheme);

// Gửi email
await _emailService.SendPasswordResetEmailAsync(user.Email, callbackUrl);
```

**Bước 3: User click link trong email**

- Link dạng: `https://pickleballstore.com/Identity/Account/ResetPassword?code=xxx`
- Token có hạn sử dụng (mặc định: 1 ngày)

**Bước 4: User nhập mật khẩu mới**

```csharp
var user = await _userManager.FindByEmailAsync(Input.Email);
if (user == null)
{
    return RedirectToPage("./ResetPasswordConfirmation");
}

// Reset password với token
var result = await _userManager.ResetPasswordAsync(user, Input.Code, Input.Password);
if (result.Succeeded)
{
    return RedirectToPage("./ResetPasswordConfirmation");
}
```

**Lưu ý:** Token chỉ dùng được 1 lần, sau khi reset sẽ hết hạn

#### 5.2.5. Cấu hình Cookie & Session

**Cấu hình Application Cookie (Authentication Cookie):**

```csharp
services.ConfigureApplicationCookie(options =>
{
    options.Cookie.HttpOnly = true;
    options.ExpireTimeSpan = TimeSpan.FromMinutes(30);
    options.LoginPath = "/Identity/Account/Login";
    options.LogoutPath = "/Identity/Account/Logout";
    options.AccessDeniedPath = "/Identity/Account/AccessDenied";
    options.SlidingExpiration = true;

    // Development: cho phép HTTP, Production: bắt buộc HTTPS
    options.Cookie.SecurePolicy = builder.Environment.IsDevelopment()
        ? CookieSecurePolicy.SameAsRequest
        : CookieSecurePolicy.Always;

    // SameSite=Lax để tương thích Google OAuth (redirect cross-site vẫn gửi được cookie)
    options.Cookie.SameSite = SameSiteMode.Lax;
});
```

**Giải thích các option:**

- **HttpOnly = true:**
  - JavaScript không thể đọc cookie (`document.cookie` sẽ không thấy)
  - Bảo vệ chống XSS attack (script không thể đánh cắp cookie)

- **SecurePolicy.Always:**
  - Cookie chỉ được gửi qua HTTPS
  - Trong development (HTTP) → dùng `SameAsRequest`

- **SameSite.Strict:**
  - Cookie không được gửi trong cross-site request
  - Bảo vệ chống CSRF attack

- **SlidingExpiration = true:**
  - Mỗi lần user có activity → reset thời gian hết hạn
  - Ví dụ: User đăng nhập lúc 10:00, hết hạn 10:30. Nếu user có activity lúc 10:15 → hết hạn mới là 10:45

**Cấu hình Session:**

```csharp
services.AddSession(options =>
{
    // Cookie name
    options.Cookie.Name = "PickleBallStore.Session";
    
    // HttpOnly
    options.Cookie.HttpOnly = true;
    
    // Secure
    options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
    
    // SameSite
    options.Cookie.SameSite = SameSiteMode.Strict;
    
    // Thời gian idle (không hoạt động)
    options.IdleTimeout = TimeSpan.FromMinutes(30);
    
    // IOTimeout: Thời gian chờ khi load/save session
    options.IOTimeout = TimeSpan.FromSeconds(2);
});
```

**Session được dùng cho:**
- Giỏ hàng của khách vãng lai (SessionId)
- Mã giảm giá đã áp dụng (AppliedCouponCode)
- Danh sách cart items đã chọn (SelectedCartItemIds)

**Lưu ý:** Session data được lưu trên server (memory hoặc distributed cache), cookie chỉ chứa SessionId

#### 5.2.2. Password reset & email template

- Khi admin tạo user hoặc user reset password, email được gửi qua `IEmailService`.
- Template email (HTML) thường nằm ở `Services/EmailService` hoặc `Views/Shared/Emails`.
- Nhấn mạnh: mật khẩu tạm chỉ gửi qua email, không log plaintext.

---

### 5.3. Bảo mật nâng cao

#### 5.3.1. Two-Factor Authentication (2FA)

**Mục đích:** Thêm lớp bảo mật thứ 2 (sau password) để bảo vệ tài khoản

**Entity `UserTwoFactor`:**

```csharp
public class UserTwoFactor
{
    public int Id { get; set; }
    public string UserId { get; set; }  // FK đến User (one-to-one)
    public string SecretKey { get; set; }  // Secret key cho TOTP
    public string Method { get; set; }  // "TOTP" hoặc "Email"
    public bool IsEnabled { get; set; }
    public string BackupCodes { get; set; }  // JSON array backup codes
    public DateTime CreatedAt { get; set; }
}
```

**Quy trình bật 2FA:**

**Bước 1: User truy cập trang quản lý 2FA**

- URL: `/Identity/Account/Manage/TwoFactorAuthentication`
- User click "Bật 2FA"

**Bước 2: Tạo secret key và QR code**

```csharp
// Tạo secret key (32 ký tự base32)
var secretKey = GenerateSecretKey();

// Tạo QR code URL
var qrCodeUrl = $"otpauth://totp/PickleBallStore:{user.Email}?secret={secretKey}&issuer=PickleBallStore";

// Lưu secret key (chưa enable)
var twoFactor = new UserTwoFactor
{
    UserId = user.Id,
    SecretKey = secretKey,
    Method = "TOTP",
    IsEnabled = false,
    CreatedAt = DateTime.Now
};
_context.UserTwoFactors.Add(twoFactor);
await _context.SaveChangesAsync();
```

**Bước 3: User scan QR code bằng app (Google Authenticator, Microsoft Authenticator)**

- App tạo mã 6 số, thay đổi mỗi 30 giây

**Bước 4: User nhập mã để xác nhận**

```csharp
// Verify mã từ app
var isValid = VerifyTotpCode(secretKey, inputCode);

if (isValid)
{
    // Enable 2FA
    twoFactor.IsEnabled = true;
    
    // Tạo backup codes (10 codes, mỗi code dùng 1 lần)
    var backupCodes = GenerateBackupCodes(10);
    twoFactor.BackupCodes = JsonSerializer.Serialize(backupCodes);
    
    await _context.SaveChangesAsync();
    
    // Lưu vào Identity
    await _userManager.SetTwoFactorEnabledAsync(user, true);
}
```

**Bước 5: Khi đăng nhập, yêu cầu mã 2FA**

```csharp
// Sau khi verify password thành công
if (await _userManager.GetTwoFactorEnabledAsync(user))
{
    // Redirect đến trang nhập mã 2FA
    return RedirectToPage("./LoginWith2fa", new { ReturnUrl = returnUrl });
}

// User nhập mã từ app
var isValid = VerifyTotpCode(userTwoFactor.SecretKey, inputCode);
if (isValid)
{
    // Đăng nhập thành công
}
```

**Backup Codes:**
- 10 mã dự phòng, mỗi mã dùng 1 lần
- Dùng khi mất điện thoại hoặc không có app
- Sau khi dùng hết → phải tạo lại

#### 5.3.2. Theo dõi đăng nhập (`LoginAttempt`)

**Mục đích:** Ghi log mọi lần đăng nhập (thành công/thất bại) để phát hiện tấn công

**Entity `LoginAttempt`:**

```csharp
public class LoginAttempt
{
    public int Id { get; set; }
    public string? UserId { get; set; }  // Null nếu đăng nhập thất bại
    public string Username { get; set; }  // Email hoặc username
    public string? IpAddress { get; set; }
    public string? UserAgent { get; set; }
    public bool IsSuccessful { get; set; }
    public string? FailureReason { get; set; }  // "Sai mật khẩu", "Email chưa xác thực", v.v.
    public DateTime AttemptAt { get; set; }
}
```

**Khi nào ghi log?**

**Trong Identity Login Page:**

```csharp
// Sau khi đăng nhập (thành công hoặc thất bại)
await LogLoginAttemptAsync(
    userId: result.Succeeded ? user.Id : null,
    username: Input.Email,
    isSuccessful: result.Succeeded,
    failureReason: result.Succeeded ? null : "Sai mật khẩu",
    ipAddress: HttpContext.Connection.RemoteIpAddress?.ToString(),
    userAgent: Request.Headers["User-Agent"].ToString()
);
```

**Method `LogLoginAttemptAsync`:**

```csharp
private async Task LogLoginAttemptAsync(
    string? userId, 
    string username, 
    bool isSuccessful, 
    string? failureReason,
    string? ipAddress,
    string? userAgent)
{
    var loginAttempt = new LoginAttempt
    {
        UserId = userId,
        Username = username,
        IpAddress = ipAddress,
        UserAgent = userAgent,
        IsSuccessful = isSuccessful,
        FailureReason = failureReason,
        AttemptAt = DateTime.Now
    };
    
    _context.LoginAttempts.Add(loginAttempt);
    await _context.SaveChangesAsync();
}
```

**Mục đích sử dụng:**

1. **Phát hiện brute-force attack:**
   - Nhiều lần đăng nhập sai từ cùng 1 IP
   - Có thể tự động khóa IP hoặc gửi cảnh báo

2. **Audit trail:**
   - Biết ai đăng nhập, khi nào, từ đâu
   - Phục vụ điều tra sự cố bảo mật

3. **Phân tích:**
   - Dashboard hiển thị số lần đăng nhập thành công/thất bại
   - Phát hiện pattern bất thường

**Ví dụ query phát hiện brute-force:**

```sql
-- Tìm IP có nhiều lần đăng nhập sai trong 10 phút
SELECT IpAddress, COUNT(*) as FailedAttempts
FROM LoginAttempts
WHERE IsSuccessful = 0
  AND AttemptAt >= DATEADD(MINUTE, -10, GETDATE())
GROUP BY IpAddress
HAVING COUNT(*) >= 5
ORDER BY FailedAttempts DESC;
```

### 5.4. Security Headers & Middleware

#### 5.4.1. Security Headers

**Mục đích:** Thêm các HTTP header bảo mật vào mọi response

**Cấu hình trong `Program.cs`:**

```csharp
app.Use(async (context, next) =>
{
    // X-Content-Type-Options: Ngăn MIME type sniffing
    context.Response.Headers.Add("X-Content-Type-Options", "nosniff");
    
    // X-Frame-Options: Ngăn clickjacking
    context.Response.Headers.Add("X-Frame-Options", "DENY");
    
    // X-XSS-Protection: Bật XSS filter (browser cũ)
    context.Response.Headers.Add("X-XSS-Protection", "1; mode=block");
    
    // Referrer-Policy: Kiểm soát referrer header
    context.Response.Headers.Add("Referrer-Policy", "strict-origin-when-cross-origin");
    
    // Content-Security-Policy: Kiểm soát resource được load (nếu cần)
    // context.Response.Headers.Add("Content-Security-Policy", "default-src 'self'");
    
    await next();
});
```

**Giải thích từng header:**

- **X-Content-Type-Options: nosniff**
  - Ngăn browser đoán MIME type
  - Ví dụ: File `.txt` nhưng browser đoán là `.html` → có thể execute script
  - Với header này → browser chỉ dùng Content-Type từ server

- **X-Frame-Options: DENY**
  - Ngăn trang web được embed trong iframe của site khác
  - Bảo vệ chống clickjacking attack
  - Ví dụ: Attacker tạo trang giả, embed trang thật trong iframe → user click nhầm

- **X-XSS-Protection: 1; mode=block**
  - Bật XSS filter của browser (IE/Edge cũ)
  - Browser tự động block script độc hại

- **Referrer-Policy: strict-origin-when-cross-origin**
  - Kiểm soát referrer header khi redirect
  - Không gửi full URL khi cross-origin, chỉ gửi origin

#### 5.4.2. HTTPS & HSTS

**HTTPS Redirection:**

```csharp
app.UseHttpsRedirection();
```

**Mục đích:** Tự động redirect HTTP → HTTPS

**HSTS (HTTP Strict Transport Security):**

```csharp
if (app.Environment.IsProduction())
{
    app.UseHsts();  // Chỉ dùng trong production
}
```

**Giải thích HSTS:**
- Browser nhớ rằng site này chỉ dùng HTTPS
- Lần sau truy cập → tự động dùng HTTPS, không qua HTTP
- Header: `Strict-Transport-Security: max-age=31536000; includeSubDomains`

**Lưu ý:** HSTS chỉ nên bật sau khi đã test kỹ HTTPS, vì browser sẽ cache và không cho phép HTTP nữa

#### 5.4.3. Rate Limiting

**Mục đích:** Giới hạn số lượng request để chống brute-force, DDoS

**Middleware `RateLimitingMiddleware`:**

```csharp
public class RateLimitingMiddleware
{
    private readonly RequestDelegate _next;
    private readonly IMemoryCache _cache;
    private readonly ILogger<RateLimitingMiddleware> _logger;
    
    // Dictionary lưu số lượng request theo key (IP + Endpoint)
    private static readonly ConcurrentDictionary<string, RateLimitInfo> _rateLimitStore = new();
    
    public async Task InvokeAsync(HttpContext context)
    {
        var ipAddress = context.Connection.RemoteIpAddress?.ToString();
        var endpoint = context.Request.Path.Value;
        var key = $"{ipAddress}:{endpoint}";
        
        // Lấy hoặc tạo rate limit info
        var rateLimitInfo = _rateLimitStore.GetOrAdd(key, _ => new RateLimitInfo
        {
            RequestCount = 0,
            ResetTime = DateTime.Now.AddMinutes(1)
        });
        
        // Kiểm tra đã hết hạn chưa
        if (DateTime.Now > rateLimitInfo.ResetTime)
        {
            rateLimitInfo.RequestCount = 0;
            rateLimitInfo.ResetTime = DateTime.Now.AddMinutes(1);
        }
        
        // Tăng số lượng request
        rateLimitInfo.RequestCount++;
        
        // Kiểm tra limit
        int limit = endpoint.Contains("/login") || endpoint.Contains("/register") 
            ? 5   // 5 request/phút cho login/register
            : 50; // 50 request/phút cho các endpoint khác
        
        if (rateLimitInfo.RequestCount > limit)
        {
            _logger.LogWarning(
                "Rate limit exceeded: IP {IpAddress}, Endpoint {Endpoint}, Count {Count}",
                ipAddress, endpoint, rateLimitInfo.RequestCount
            );
            
            context.Response.StatusCode = 429; // Too Many Requests
            context.Response.ContentType = "application/json";
            await context.Response.WriteAsync(JsonSerializer.Serialize(new
            {
                error = "Quá nhiều request. Vui lòng thử lại sau."
            }));
            return;
        }
        
        await _next(context);
    }
}

public class RateLimitInfo
{
    public int RequestCount { get; set; }
    public DateTime ResetTime { get; set; }
}
```

**Đăng ký middleware:**

```csharp
app.UseMiddleware<RateLimitingMiddleware>();
```

**Lưu ý:** Có thể dùng distributed cache (Redis) nếu có nhiều server

#### 5.4.4. Global Exception Handler

**Mục đích:** Bắt mọi exception chưa xử lý, log và trả về trang lỗi thân thiện

**Middleware `GlobalExceptionHandlerMiddleware`:**

```csharp
public class GlobalExceptionHandlerMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<GlobalExceptionHandlerMiddleware> _logger;
    private readonly IWebHostEnvironment _env;
    
    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await _next(context);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, 
                "Unhandled exception: {Message}, Path: {Path}", 
                ex.Message, 
                context.Request.Path
            );
            
            context.Response.StatusCode = 500;
            context.Response.ContentType = "text/html";
            
            if (_env.IsDevelopment())
            {
                // Development: Hiển thị stack trace
                await context.Response.WriteAsync($"<h1>Error</h1><pre>{ex}</pre>");
            }
            else
            {
                // Production: Trang lỗi thân thiện, không lộ thông tin
                await context.Response.WriteAsync(
                    "<h1>Đã xảy ra lỗi</h1><p>Vui lòng thử lại sau.</p>"
                );
            }
        }
    }
}
```

**Đăng ký middleware:**

```csharp
// Đặt ở đầu pipeline (để bắt mọi exception)
app.UseMiddleware<GlobalExceptionHandlerMiddleware>();
```

### 5.5. CSRF & Input Validation

#### 5.5.1. CSRF Protection

**CSRF là gì?**
- Cross-Site Request Forgery - Tấn công giả mạo request từ site khác
- Ví dụ: User đăng nhập vào site A, mở tab site B (malicious) → site B gửi request đến site A với cookie của user

**Cấu hình CSRF Protection:**

```csharp
// Trong Program.cs
services.AddAntiforgery(options =>
{
    options.HeaderName = "X-CSRF-TOKEN";  // Header name cho AJAX
    options.Cookie.Name = "XSRF-TOKEN";   // Cookie name
    options.Cookie.HttpOnly = false;       // Cho phép JavaScript đọc (để gửi trong header)
    options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
});

// Tự động validate cho mọi POST request
services.AddControllersWithViews(options =>
{
    options.Filters.Add(new AutoValidateAntiforgeryTokenAttribute());
});
```

**Cách hoạt động:**

1. **Server tạo token:**
   - Khi render form → tự động thêm hidden input `__RequestVerificationToken`
   - Token cũng được lưu trong cookie `XSRF-TOKEN`

2. **Client gửi token:**
   - Form POST: Token trong hidden input
   - AJAX POST: Token trong header `X-CSRF-TOKEN`

3. **Server validate:**
   - So sánh token từ request với token trong cookie
   - Nếu không khớp → 400 Bad Request

**Sử dụng trong Form:**

```html
<form method="post">
    @Html.AntiForgeryToken()  <!-- Tạo hidden input -->
    <!-- Form fields -->
</form>
```

**Sử dụng trong AJAX:**

```javascript
// Lấy token từ cookie
function getCookie(name) {
    var value = "; " + document.cookie;
    var parts = value.split("; " + name + "=");
    if (parts.length == 2) return parts.pop().split(";").shift();
}

// Gửi AJAX với token
$.ajax({
    url: '/customer/cartitems/addtocart',
    type: 'POST',
    headers: {
        'X-CSRF-TOKEN': getCookie('XSRF-TOKEN')  // Gửi token trong header
    },
    data: { productId: 1, quantity: 1 }
});
```

**Nếu thiếu token:**
- Server trả về 400 Bad Request
- Message: "The required antiforgery cookie \"XSRF-TOKEN\" is not present."

#### 5.5.2. Input Validation Helper

**Mục đích:** Validate và sanitize input từ user để chống XSS, SQL injection

**Method `ValidateEmail`:**

```csharp
public static (bool isValid, string? errorMessage) ValidateEmail(string? email)
{
    if (string.IsNullOrWhiteSpace(email))
    {
        return (false, "Email không được để trống");
    }
    
    // Regex pattern cho email
    var emailRegex = new Regex(@"^[^@\s]+@[^@\s]+\.[^@\s]+$", RegexOptions.Compiled);
    
    if (!emailRegex.IsMatch(email))
    {
        return (false, "Email không hợp lệ");
    }
    
    // Kiểm tra không chứa script
    if (email.Contains("<script>") || email.Contains("javascript:"))
    {
        return (false, "Email chứa ký tự không hợp lệ");
    }
    
    return (true, null);
}
```

**Method `ValidateVietnamesePhoneNumber`:**

```csharp
public static (bool isValid, string? errorMessage) ValidateVietnamesePhoneNumber(string? phoneNumber)
{
    if (string.IsNullOrWhiteSpace(phoneNumber))
    {
        return (false, "Số điện thoại không được để trống");
    }
    
    // Loại bỏ khoảng trắng và ký tự đặc biệt
    var cleaned = phoneNumber.Replace(" ", "").Replace("-", "").Replace(".", "");
    
    // Regex pattern cho số điện thoại VN
    var phoneRegex = new Regex(@"^(0|\+84)(3[2-9]|5[6|8|9]|7[0|6-9]|8[1-6|8|9]|9[0-4|6-9])[0-9]{7}$", 
        RegexOptions.Compiled);
    
    if (!phoneRegex.IsMatch(cleaned))
    {
        return (false, "Số điện thoại không hợp lệ. Ví dụ: 0912345678");
    }
    
    return (true, null);
}
```

**Method `ValidateName`:**

```csharp
public static (bool isValid, string? errorMessage) ValidateName(string? name)
{
    if (string.IsNullOrWhiteSpace(name))
    {
        return (false, "Tên không được để trống");
    }
    
    // Chỉ cho phép chữ cái, khoảng trắng, dấu tiếng Việt
    var nameRegex = new Regex(@"^[\p{L}\s]+$", RegexOptions.Compiled);
    
    if (!nameRegex.IsMatch(name))
    {
        return (false, "Tên chỉ được chứa chữ cái và khoảng trắng");
    }
    
    // Kiểm tra độ dài
    if (name.Length < 2 || name.Length > 100)
    {
        return (false, "Tên phải từ 2 đến 100 ký tự");
    }
    
    return (true, null);
}
```

**Method `SanitizeString` (chống XSS):**

```csharp
public static string SanitizeString(string? input)
{
    if (string.IsNullOrWhiteSpace(input))
    {
        return string.Empty;
    }
    
    // Loại bỏ HTML tags
    var sanitized = Regex.Replace(input, @"<[^>]+>", string.Empty);
    
    // Encode các ký tự đặc biệt
    sanitized = HttpUtility.HtmlEncode(sanitized);
    
    return sanitized.Trim();
}
```

**Sử dụng trong Controller:**

```csharp
// Validate
var (isValid, error) = InputValidationHelper.ValidateEmail(model.Email);
if (!isValid)
{
    ModelState.AddModelError(nameof(model.Email), error);
    return View(model);
}

// Sanitize
model.CustomerName = InputValidationHelper.SanitizeString(model.CustomerName);
```

### 5.6. Session & Cookie Security

| Thành phần | Thiết lập | Mục đích |
|------------|-----------|----------|
| **Auth Cookie** | `HttpOnly`, `SecurePolicy.Always`, `SameSite.Strict`, timeout 30 phút, SlidingExpiration | Ngăn script đọc cookie, chỉ gửi qua HTTPS, tránh CSRF. |
| **Session Cookie** | Cấu hình tương tự, `IdleTimeout = 30 phút`. | Lưu giỏ hàng khách vãng lai, coupon code, selected cart items. |
| **Giỏ hàng & session** | Khi logout, session được reset để tránh ai đó dùng cùng máy truy cập giỏ của user khác. | `CartService` kết hợp sessionId + userId. |
| **RememberMe** | Nếu bật, cookie auth dài hạn (theo config). Nên cân nhắc kết hợp với 2FA để an toàn hơn. |

### 5.7. Các điểm nên nhấn mạnh khi trình bày

1. **Phân quyền rõ ràng**:
   - Admin có toàn quyền (UsersController, Dashboard...).
   - Staff bị giới hạn (không quản lý user).
   - Customer chỉ truy cập khu vực khách.
2. **Soft delete & lockout**: Không xóa vĩnh viễn user để giữ lịch sử; lockout dài hạn để vô hiệu hóa an toàn.
3. **Email lifecycle**: Khi tạo user mới/khôi phục mật khẩu, hệ thống gửi email chính thức – tránh gửi mật khẩu qua kênh không an toàn.
4. **Đa lớp bảo vệ**: Identity policy + 2FA + rate limit + CSRF + security header + logging → defense-in-depth.
5. **Reference code**:

```
Areas/Admin/Controllers/UsersController.cs
Areas/Admin/Views/Users/*.cshtml
Services/Interfaces/IEmailService.cs
Helpers/PasswordGenerator.cs
Helpers/InputValidationHelper.cs
Program.cs (Identity, cookie, antiforgery, headers, rate limiting)
Models/Entities/User.cs
Models/Entities/LoginAttempt.cs
Models/Entities/UserTwoFactor.cs
Middleware/GlobalExceptionHandler.cs
Middleware/RateLimitingMiddleware.cs
```

6. **Service/Helper liên quan**:
   - `UserManager`, `SignInManager`, `RoleManager`.
   - `IEmailService` (gửi mail), `PasswordGenerator`.
   - `CartService` (dùng session + cookie bảo mật).

Với cấu trúc trên, người mới có thể dễ dàng theo dõi từng phần bảo mật, mở đúng file code và hiểu lý do thiết kế Security của dự án.

---

### 5.7. Troubleshooting & Best Practices

#### 5.7.1. Các lỗi thường gặp và cách xử lý

**Lỗi 1: "CSRF token validation failed"**

**Nguyên nhân:**
- Thiếu token trong form hoặc AJAX request
- Token không khớp (cookie và request không đồng bộ)
- Cookie bị xóa hoặc expire

**Cách xử lý:**
1. Đảm bảo form có `@Html.AntiForgeryToken()`:
```html
<form method="post">
    @Html.AntiForgeryToken()
    <!-- Form fields -->
</form>
```
2. Đảm bảo AJAX gửi token trong header:
```javascript
headers: {
    'X-CSRF-TOKEN': getCookie('XSRF-TOKEN')
}
```
3. Kiểm tra cookie có tồn tại không (F12 → Application → Cookies)

**Lỗi 2: "User không thể đăng nhập sau khi admin tạo tài khoản"**

**Nguyên nhân:**
- `EmailConfirmed = false` nhưng `RequireConfirmedEmail = true`
- Mật khẩu tạm không được gửi qua email
- Email bị spam

**Cách xử lý:**
1. Khi admin tạo user, set `EmailConfirmed = true`:
```csharp
user.EmailConfirmed = true;  // Admin tạo → không cần xác thực
```
2. Kiểm tra email có được gửi không (log email service)
3. User kiểm tra thư mục spam

**Lỗi 3: "Rate limit exceeded"**

**Nguyên nhân:**
- Quá nhiều request trong thời gian ngắn
- Bot hoặc script tự động

**Cách xử lý:**
1. Đợi 1 phút rồi thử lại
2. Kiểm tra log để xem có phải bot không
3. Có thể whitelist IP nếu cần (cho testing)

**Lỗi 4: "Tài khoản bị khóa"**

**Nguyên nhân:**
- Đăng nhập sai quá 5 lần
- Admin khóa tài khoản
- `LockoutEnd > DateTime.Now`

**Cách xử lý:**
1. Kiểm tra `LockoutEnd` trong database:
```sql
SELECT LockoutEnd, AccessFailedCount FROM AspNetUsers WHERE Email = 'user@example.com';
```
2. Admin mở khóa tài khoản:
```csharp
await _userManager.SetLockoutEndDateAsync(user, DateTimeOffset.MinValue);
await _userManager.ResetAccessFailedCountAsync(user);
```

#### 5.7.2. Best Practices

**1. Luôn validate input từ user**

❌ **Sai:**
```csharp
var user = new User { Email = model.Email };  // Không validate!
await _userManager.CreateAsync(user, model.Password);
```

✅ **Đúng:**
```csharp
var (isValid, error) = InputValidationHelper.ValidateEmail(model.Email);
if (!isValid)
{
    ModelState.AddModelError("Email", error);
    return View(model);
}
var user = new User { Email = model.Email };
```

**2. Không log mật khẩu plaintext**

❌ **Sai:**
```csharp
_logger.LogInformation("User password: {Password}", password);  // Nguy hiểm!
```

✅ **Đúng:**
```csharp
_logger.LogInformation("User {Email} đã được tạo", user.Email);
// Không log password!
```

**3. Luôn dùng HTTPS trong production**

❌ **Sai:**
```csharp
options.Cookie.SecurePolicy = CookieSecurePolicy.None;  // Không an toàn!
```

✅ **Đúng:**
```csharp
options.Cookie.SecurePolicy = CookieSecurePolicy.Always;  // Chỉ HTTPS
```

**4. Không cho phép tự khóa/xóa chính mình**

❌ **Sai:**
```csharp
await _userManager.SetLockoutEndDateAsync(user, DateTimeOffset.MaxValue);
// Không kiểm tra user có phải chính mình không!
```

✅ **Đúng:**
```csharp
var currentUserId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
if (user.Id == currentUserId)
{
    return Json(new { success = false, message = "Không thể khóa chính mình" });
}
await _userManager.SetLockoutEndDateAsync(user, DateTimeOffset.MaxValue);
```

**5. Sanitize HTML trước khi lưu**

❌ **Sai:**
```csharp
product.Description = model.Description;  // Có thể chứa script!
```

✅ **Đúng:**
```csharp
product.Description = InputValidationHelper.SanitizeString(model.Description);
// Hoặc dùng HtmlSanitizer library
```

**6. Ghi log đầy đủ cho audit**

✅ **Đúng:**
```csharp
_logger.LogInformation(
    "Admin {AdminId} đã tạo user {UserId} ({Email}), Role: {Role}",
    User.GetUserId(),
    user.Id,
    user.Email,
    model.Role
);
```

#### 5.7.3. Security Checklist

**Khi deploy production, đảm bảo:**

- [ ] HTTPS được bật và hoạt động
- [ ] HSTS được cấu hình (nếu cần)
- [ ] Security headers được thêm vào mọi response
- [ ] CSRF protection được bật cho tất cả POST request
- [ ] Rate limiting được cấu hình
- [ ] Password policy mạnh (≥ 8 ký tự, đủ loại ký tự)
- [ ] Email confirmation được bật
- [ ] Lockout được bật (sau 5 lần sai)
- [ ] Cookie `HttpOnly`, `Secure`, `SameSite=Strict`
- [ ] Input validation cho tất cả user input
- [ ] SQL injection được ngăn (dùng parameterized query, EF Core)
- [ ] XSS được ngăn (sanitize HTML, encode output)
- [ ] Exception không lộ thông tin nhạy cảm trong production
- [ ] Log đầy đủ cho audit trail
- [ ] Backup database định kỳ

#### 5.7.4. Performance Tips

**1. Cache roles để tránh query nhiều lần**

```csharp
var userRoles = await _cache.GetOrCreate($"user_roles_{userId}", async () =>
{
    return await _userManager.GetRolesAsync(user);
}, TimeSpan.FromMinutes(10));
```

**2. Index database cho các cột thường query**

- `AspNetUsers.Email` (unique index)
- `AspNetUsers.UserName` (unique index)
- `LoginAttempts.IpAddress`
- `LoginAttempts.AttemptAt`

**3. Async/await cho tất cả I/O operations**

```csharp
// Đúng
var user = await _userManager.FindByEmailAsync(email);

// Sai
var user = _userManager.FindByEmailAsync(email).Result;  // Blocking!
```

---

### 5.8. Tóm tắt nhanh

**Các controller chính:**
- `UsersController` - Quản lý user (chỉ Admin)

**Các service quan trọng:**
- `UserManager<User>` - Quản lý user (Identity)
- `RoleManager<IdentityRole>` - Quản lý role
- `IEmailService` - Gửi email
- `PasswordGenerator` - Tạo mật khẩu ngẫu nhiên

**Các khái niệm cần nhớ:**
- **Identity:** Framework quản lý authentication/authorization
- **Lockout:** Khóa tài khoản sau nhiều lần đăng nhập sai
- **Soft Delete:** Không xóa vĩnh viễn, chỉ đánh dấu `IsDeleted = true`
- **CSRF Protection:** Token bảo vệ chống tấn công CSRF
- **Rate Limiting:** Giới hạn số lượng request
- **Security Headers:** HTTP headers bảo vệ chống các tấn công phổ biến
- **Defense in Depth:** Nhiều lớp bảo vệ

**Luồng chung khi admin quản lý user:**
1. Validate input
2. Tạo/sửa user bằng UserManager
3. Gán role
4. Gửi email thông báo (nếu tạo mới)
5. Log thao tác
6. Redirect với thông báo

**Các lớp bảo mật:**
1. Identity (password policy, email confirmation, lockout)
2. 2FA (two-factor authentication)
3. CSRF Protection
4. Input Validation & Sanitization
5. Security Headers
6. Rate Limiting
7. HTTPS & HSTS
8. Exception Handling
9. Logging & Audit Trail

---

## 5.9. Các cảnh báo bảo mật cần ưu tiên (Audit 11/2025)

| Khu vực | Vấn đề | Mức độ | Khuyến nghị |
| --- | --- | --- | --- |
| `UsersController.ToggleLockout` | ĐÃ CẬP NHẬT: Action hiện là `[HttpPost][ValidateAntiForgeryToken]` và trả về JSON, không còn bỏ qua CSRF. Vẫn kiểm tra không cho admin tự khóa chính mình. | **Đã xử lý** | Giữ `[ValidateAntiForgeryToken]` và pattern AJAX hiện tại (gửi token giống các action khác trong Admin). Khi refactor thêm API riêng, tiếp tục yêu cầu bearer token/API key thay vì tắt CSRF. |
| Quy trình mật khẩu tạm thời | ĐÃ CẬP NHẬT: Khi admin tạo user mới, mật khẩu mạnh được sinh bằng `PasswordGenerator.GenerateRandomPassword`, gán vào user, set `EmailConfirmed = true` và bật cờ `MustChangePassword = true`. Ở lần đăng nhập đầu tiên vào khu vực Admin, user bị buộc đổi mật khẩu. | **Đã xử lý** | Middleware `ForcePasswordChangeMiddleware` + filter `PasswordExpirationFilter` đảm bảo: (1) user có `MustChangePassword = true` bị redirect sang trang đổi mật khẩu trước khi truy cập `/admin`, (2) mật khẩu quá 6 tháng cũng bị bắt đổi. Nên log lỗi khi gửi email thất bại (đã có trong `UsersController.Create`) để admin biết khi cần gửi lại thủ công. |

