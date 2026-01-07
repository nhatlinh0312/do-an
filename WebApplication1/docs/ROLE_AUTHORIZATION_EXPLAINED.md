# Giải Thích Chức Năng Phân Quyền (Role-Based Authorization) - Cho Người Mới Bắt Đầu

## Câu hỏi

**Phân quyền là gì? Tại sao cần phân quyền? Cách hoạt động như thế nào?**

## Trả lời ngắn gọn

**Phân quyền (Authorization)** là kiểm tra xem user có quyền truy cập một trang/chức năng hay không:
- **Admin:** Toàn quyền (quản lý user, đơn hàng, sản phẩm, v.v.)
- **Staff:** Quyền hạn chế (quản lý đơn hàng, sản phẩm, nhưng không quản lý user)
- **Customer:** Chỉ mua hàng (không truy cập khu vực Admin)

**Tại sao cần phân quyền?**
- Bảo mật: Ngăn user truy cập chức năng không được phép
- Quản lý: Phân chia trách nhiệm rõ ràng
- Kiểm soát: Admin toàn quyền, Staff chỉ làm việc, Customer chỉ mua hàng

---

## 📚 Khái Niệm Cơ Bản (Cho Người Mới)

### 1. Role (Vai trò) là gì?

**Role** là vai trò của user trong hệ thống:
- Mỗi user có 1 hoặc nhiều role
- Role quyết định user có quyền làm gì
- Ví dụ: Admin, Staff, Customer

**Ví dụ thực tế:**
```
Giống như công ty:
- Giám đốc (Admin) → Toàn quyền
- Nhân viên (Staff) → Quyền hạn chế
- Khách hàng (Customer) → Chỉ mua hàng
```

### 2. Authorization (Phân quyền) là gì?

**Authorization** là kiểm tra quyền truy cập:
- **Authentication (Xác thực):** Bạn là ai? (đăng nhập)
- **Authorization (Phân quyền):** Bạn có quyền làm gì? (kiểm tra role)

**Ví dụ:**
```
Authentication:
- User đăng nhập → Hệ thống biết: "Đây là Nguyễn Văn A"

Authorization:
- User muốn truy cập /Admin/Users
- Hệ thống kiểm tra: "Nguyễn Văn A có role Admin không?"
- Nếu có → Cho phép truy cập
- Nếu không → Từ chối
```

### 3. Các Role trong hệ thống

**3 role chính:**

1. **Admin (Quản trị viên)**
   - Toàn quyền trong hệ thống
   - Quản lý user (tạo, sửa, xóa, khóa)
   - Quản lý đơn hàng, sản phẩm, banner
   - Xem dashboard, thống kê

2. **Staff (Nhân viên)**
   - Quyền hạn chế
   - Quản lý đơn hàng, sản phẩm, banner
   - **KHÔNG** quản lý user
   - Xem dashboard, thống kê

3. **Customer (Khách hàng)**
   - Chỉ mua hàng
   - Xem sản phẩm, đặt hàng
   - Quản lý tài khoản cá nhân
   - **KHÔNG** truy cập khu vực Admin

**So sánh quyền hạn:**

| Chức năng | Admin | Staff | Customer |
|-----------|-------|-------|----------|
| Quản lý User | ✅ | ❌ | ❌ |
| Quản lý Đơn hàng | ✅ | ✅ | ❌ |
| Quản lý Sản phẩm | ✅ | ✅ | ❌ |
| Quản lý Banner | ✅ | ✅ | ❌ |
| Xem Dashboard | ✅ | ✅ | ❌ |
| Mua hàng | ✅ | ✅ | ✅ |
| Quản lý tài khoản cá nhân | ✅ | ✅ | ✅ |

---

## 🔍 Giải Thích Từng Bước Chi Tiết

### Bước 1: Khởi tạo Roles trong hệ thống

**Ví dụ thực tế:**
Khi hệ thống khởi động, cần có 3 role: Admin, Staff, Customer.

**Cấu hình trong Program.cs:**

```csharp
// Dòng 63-88: Cấu hình Identity với Role
builder.Services.AddIdentity<User, IdentityRole>(options =>
{
    // ... các cấu hình khác
    
    // Dòng 84: Cấu hình Role Claim Type
    options.ClaimsIdentity.RoleClaimType = "role";
    // Khi user đăng nhập, role được lưu trong claim "role"
})
.AddEntityFrameworkStores<ApplicationDbContext>()
.AddDefaultTokenProviders()
.AddDefaultUI();
```

**Giải thích:**
- `IdentityRole` = Entity Framework quản lý roles
- Roles được lưu trong bảng `AspNetRoles`
- User-Role được lưu trong bảng `AspNetUserRoles`

**Database trông như thế nào?**

```
Bảng AspNetRoles:
┌─────────────┬──────────┬────────────────────┐
│ Id          │ Name     │ NormalizedName     │
├─────────────┼──────────┼────────────────────┤
│ role-1      │ Admin    │ ADMIN              │
│ role-2      │ Staff    │ STAFF              │
│ role-3      │ Customer │ CUSTOMER           │
└─────────────┴──────────┴────────────────────┘

Bảng AspNetUserRoles:
┌─────────────┬──────────┐
│ UserId      │ RoleId   │
├─────────────┼──────────┤
│ user-1      │ role-1   │ ← User "user-1" có role "Admin"
│ user-2      │ role-2   │ ← User "user-2" có role "Staff"
│ user-3      │ role-3   │ ← User "user-3" có role "Customer"
└─────────────┴──────────┘
```

**Lưu ý:**
- Roles thường được tạo thủ công lần đầu (migration hoặc seed data)
- Sau đó được quản lý qua `RoleManager`

### Bước 2: Gán Role cho User

**Ví dụ thực tế:**
Admin tạo user mới và gán role "Staff" cho user đó.

**File:** `Areas/Admin/Controllers/UsersController.cs`

```csharp
// Dòng 348-356: Gán role cho user
var roleResult = await _userManager.AddToRoleAsync(user, userViewModel.Role);
// userViewModel.Role = "Staff"

if (!roleResult.Succeeded)
{
    // Nếu gán role thất bại → Xóa user (rollback)
    await _userManager.DeleteAsync(user);
    var roleErrors = roleResult.Errors.Select(e => e.Description).ToList();
    return Json(new { success = false, message = "Không thể gán vai trò cho người dùng", errors = roleErrors });
}
```

**Giải thích chi tiết:**

1. **`AddToRoleAsync(user, "Staff")` làm gì?**
   ```
   Bước 1: Tìm role "Staff" trong bảng AspNetRoles
           SELECT * FROM AspNetRoles WHERE Name = 'Staff'
           → RoleId = "role-2"
   
   Bước 2: Thêm record vào bảng AspNetUserRoles
           INSERT INTO AspNetUserRoles (UserId, RoleId)
           VALUES ('user-2', 'role-2')
   
   Bước 3: User "user-2" bây giờ có role "Staff"
   ```

2. **Database trông như thế nào?**
   ```
   TRƯỚC khi gán role:
   Bảng AspNetUserRoles:
   ┌─────────────┬──────────┐
   │ UserId      │ RoleId   │
   └─────────────┴──────────┘
   (Trống)
   
   SAU khi gán role:
   Bảng AspNetUserRoles:
   ┌─────────────┬──────────┐
   │ UserId      │ RoleId   │
   ├─────────────┼──────────┤
   │ user-2      │ role-2   │ ← User "user-2" có role "Staff"
   └─────────────┴──────────┘
   ```

3. **User có thể có nhiều role không?**
   - Có, user có thể có nhiều role
   - Ví dụ: User vừa là Admin vừa là Staff (hiếm)
   - Thường mỗi user chỉ có 1 role

**Ví dụ đăng ký thông thường:**

```csharp
// File: Register.cshtml.cs (dòng 239)
await _userManager.AddToRoleAsync(user, "Customer");
// User tự đăng ký → Mặc định role "Customer"
```

### Bước 3: User đăng nhập và nhận Role Claims

**Ví dụ thực tế:**
User đăng nhập, hệ thống lấy roles của user và lưu vào claims.

**File:** `Areas/Identity/Pages/Account/Login.cshtml.cs`

```csharp
// Dòng 425-426: Lấy roles của user sau khi đăng nhập thành công
var roles = await _userManager.GetRolesAsync(user);
// roles = ["Admin"] hoặc ["Staff"] hoặc ["Customer"]

if (roles.Contains("Staff") || roles.Contains("Admin"))
{
    // Admin/Staff → Redirect đến Admin Dashboard
    return LocalRedirect("~/Admin/Dashboard");
}
else
{
    // Customer → Redirect về trang chủ
    return LocalRedirect(returnUrl);
}
```

**Giải thích chi tiết:**

1. **`GetRolesAsync(user)` làm gì?**
   ```
   Bước 1: Tìm user trong bảng AspNetUsers
           SELECT * FROM AspNetUsers WHERE Id = 'user-1'
   
   Bước 2: Tìm roles của user trong bảng AspNetUserRoles
           SELECT r.Name 
           FROM AspNetRoles r
           JOIN AspNetUserRoles ur ON r.Id = ur.RoleId
           WHERE ur.UserId = 'user-1'
           → ["Admin"]
   
   Bước 3: Trả về danh sách roles
   ```

2. **Role Claims là gì?**
   - Khi user đăng nhập, roles được lưu trong **claims**
   - Claims là thông tin về user (ID, email, role, v.v.)
   - Claims được lưu trong cookie (mã hóa)

3. **Cấu hình Role Claim Type:**
   ```csharp
   // Program.cs (dòng 84)
   options.ClaimsIdentity.RoleClaimType = "role";
   // Role được lưu trong claim có tên "role"
   ```

**Claims trông như thế nào?**

```
User đăng nhập thành công → Claims được tạo:

┌──────────────────┬──────────────────────────────┐
│ Claim Type       │ Claim Value                  │
├──────────────────┼──────────────────────────────┤
│ NameIdentifier   │ "user-1" (UserId)            │
│ Name             │ "nguyenvana@example.com"     │
│ Email            │ "nguyenvana@example.com"    │
│ role             │ "Admin"                      │ ← Role claim
└──────────────────┴──────────────────────────────┘

Claims được lưu trong cookie (mã hóa):
Cookie: ".AspNetCore.Identity.Application=xyz..."
```

### Bước 4: Kiểm tra quyền khi truy cập trang

**Ví dụ thực tế:**
User muốn truy cập `/Admin/Users`, hệ thống kiểm tra quyền.

**File:** `Areas/Admin/Controllers/UsersController.cs`

```csharp
// Dòng 15-18: Controller có attribute [Authorize]
[Area("Admin")]
[AdminAuthorization]
[Authorize(Roles = "Admin")]
public class UsersController : Controller
{
    // Chỉ user có role "Admin" mới truy cập được
}
```

**Giải thích chi tiết:**

1. **`[Authorize(Roles = "Admin")]` làm gì?**
   ```
   Khi user truy cập action trong controller:
   
   Bước 1: Hệ thống kiểm tra user đã đăng nhập chưa?
           - Nếu chưa đăng nhập → Redirect đến trang đăng nhập
   
   Bước 2: Hệ thống kiểm tra user có role "Admin" không?
           - Lấy role từ claims: User.HasClaim("role", "Admin")
           - Hoặc: User.IsInRole("Admin")
   
   Bước 3: Nếu có role "Admin" → Cho phép truy cập ✅
           Nếu không có → Từ chối (403 Forbidden) ❌
   ```

2. **`[AdminAuthorization]` là gì?**
   - Custom authorization filter
   - Kiểm tra user có role "Admin" không
   - Xử lý AJAX request và normal request khác nhau

**File:** `Helpers/Filters/AdminAuthorizationAttribute.cs`

```csharp
// Dòng 19-78: Custom authorization filter
public void OnAuthorization(AuthorizationFilterContext context)
{
    // Kiểm tra user đã đăng nhập chưa
    if (!context.HttpContext.User.Identity?.IsAuthenticated ?? true)
    {
        // Chưa đăng nhập → Redirect đến trang đăng nhập
        context.Result = new RedirectToActionResult("Login", "Account", new { area = "Identity" });
        return;
    }

    // Kiểm tra user có role "Admin" không
    var isAdmin = context.HttpContext.User.HasClaim("role", "Admin") ||
                 context.HttpContext.User.IsInRole("Admin");

    if (!isAdmin)
    {
        // Không có role "Admin" → Từ chối truy cập
        context.Result = new RedirectToActionResult("AccessDenied", "Account", new { area = "Identity" });
        return;
    }

    // Có role "Admin" → Cho phép truy cập
}
```

**Luồng kiểm tra quyền:**

```
User truy cập: /Admin/Users
        ↓
Bước 1: Kiểm tra [Authorize]
        ├─ Chưa đăng nhập → Redirect đến /Identity/Account/Login
        └─ Đã đăng nhập → Tiếp tục
           ↓
Bước 2: Kiểm tra [Authorize(Roles = "Admin")]
        ├─ Không có role "Admin" → 403 Forbidden
        │  Redirect đến /Identity/Account/AccessDenied
        │
        └─ Có role "Admin" → ✅ Cho phép truy cập
           ↓
Bước 3: Kiểm tra [AdminAuthorization]
        ├─ Không có role "Admin" → 403 Forbidden
        └─ Có role "Admin" → ✅ Cho phép truy cập
           ↓
Bước 4: Thực thi action trong controller
```

### Bước 5: Ví dụ phân quyền trong các Controller

**Ví dụ 1: UsersController (Chỉ Admin)**

```csharp
// File: Areas/Admin/Controllers/UsersController.cs
[Area("Admin")]
[AdminAuthorization]
[Authorize(Roles = "Admin")]  // ← CHỈ Admin
public class UsersController : Controller
{
    // Quản lý user (tạo, sửa, xóa, khóa)
    // Staff KHÔNG thể truy cập
}
```

**Giải thích:**
- `[Authorize(Roles = "Admin")]` → Chỉ user có role "Admin" mới truy cập được
- Staff truy cập → 403 Forbidden
- Customer truy cập → 403 Forbidden

**Ví dụ 2: OrdersController (Admin và Staff)**

```csharp
// File: Areas/Admin/Controllers/OrdersController.cs
[Area("Admin")]
[Authorize(Roles = "Admin,Staff")]  // ← Admin HOẶC Staff
public class OrdersController : Controller
{
    // Quản lý đơn hàng
    // Admin và Staff đều có thể truy cập
}
```

**Giải thích:**
- `[Authorize(Roles = "Admin,Staff")]` → User có role "Admin" HOẶC "Staff" đều truy cập được
- Admin truy cập → ✅ Cho phép
- Staff truy cập → ✅ Cho phép
- Customer truy cập → ❌ 403 Forbidden

**Ví dụ 3: BannersController (Admin và Staff)**

```csharp
// File: Areas/Admin/Controllers/BannersController.cs
[Area("Admin")]
[Authorize(Roles = "Admin,Staff")]  // ← Admin HOẶC Staff
public class BannersController : Controller
{
    // Quản lý banner
    // Admin và Staff đều có thể truy cập
}
```

**Ví dụ 4: DashboardController (Admin và Staff)**

```csharp
// File: Areas/Admin/Controllers/DashboardController.cs
[Area("Admin")]
[Authorize(Roles = "Admin,Staff")]  // ← Admin HOẶC Staff
public class DashboardController : Controller
{
    // Xem dashboard, thống kê
    // Admin và Staff đều có thể truy cập
}
```

**Tóm tắt phân quyền:**

| Controller | Roles được phép | Mô tả |
|------------|-----------------|-------|
| `UsersController` | `Admin` | Chỉ Admin quản lý user |
| `OrdersController` | `Admin, Staff` | Admin và Staff quản lý đơn hàng |
| `BannersController` | `Admin, Staff` | Admin và Staff quản lý banner |
| `DashboardController` | `Admin, Staff` | Admin và Staff xem dashboard |

---

## 🔐 Cơ Chế Hoạt Động Chi Tiết

### 1. [Authorize] Attribute

**Cách hoạt động:**

```csharp
[Authorize(Roles = "Admin")]
public class UsersController : Controller
{
    // Tất cả action trong controller này yêu cầu role "Admin"
}
```

**Giải thích:**
- `[Authorize]` = Bắt buộc đăng nhập
- `[Authorize(Roles = "Admin")]` = Bắt buộc đăng nhập VÀ có role "Admin"
- `[Authorize(Roles = "Admin,Staff")]` = Bắt buộc đăng nhập VÀ có role "Admin" HOẶC "Staff"

**Ví dụ:**
```
User truy cập: /Admin/Users

Hệ thống kiểm tra:
1. User đã đăng nhập? → ✅ Có
2. User có role "Admin"? → ✅ Có
3. Cho phép truy cập ✅

Nếu user có role "Staff":
1. User đã đăng nhập? → ✅ Có
2. User có role "Admin"? → ❌ Không (chỉ có "Staff")
3. Từ chối truy cập ❌ (403 Forbidden)
```

### 2. AdminAuthorizationAttribute (Custom Filter)

**Cách hoạt động:**

```csharp
[AdminAuthorization]
public class UsersController : Controller
{
    // Custom filter kiểm tra role "Admin"
}
```

**File:** `Helpers/Filters/AdminAuthorizationAttribute.cs`

```csharp
// Dòng 19-78: Custom authorization filter
public void OnAuthorization(AuthorizationFilterContext context)
{
    // Bước 1: Kiểm tra đã đăng nhập chưa
    if (!context.HttpContext.User.Identity?.IsAuthenticated ?? true)
    {
        // Chưa đăng nhập → Redirect đến trang đăng nhập
        if (isAjaxRequest)
        {
            context.Result = new JsonResult(new { 
                success = false, 
                message = "Phiên đăng nhập đã hết hạn. Vui lòng đăng nhập lại.",
                requiresLogin = true 
            }) { StatusCode = 401 };
        }
        else
        {
            context.Result = new RedirectToActionResult("Login", "Account", new { area = "Identity" });
        }
        return;
    }

    // Bước 2: Kiểm tra có role "Admin" không
    var isAdmin = context.HttpContext.User.HasClaim("role", "Admin") ||
                 context.HttpContext.User.IsInRole("Admin");

    if (!isAdmin)
    {
        // Không có role "Admin" → Từ chối
        if (isAjaxRequest)
        {
            context.Result = new JsonResult(new { 
                success = false, 
                message = "Bạn không có quyền truy cập trang này.",
                requiresLogin = false 
            }) { StatusCode = 403 };
        }
        else
        {
            context.Result = new RedirectToActionResult("AccessDenied", "Account", new { area = "Identity" });
        }
        return;
    }

    // Có role "Admin" → Cho phép truy cập
}
```

**Giải thích chi tiết:**

1. **Kiểm tra đã đăng nhập:**
   - `User.Identity?.IsAuthenticated` → Kiểm tra user đã đăng nhập chưa
   - Nếu chưa → Redirect đến trang đăng nhập

2. **Kiểm tra role:**
   - `User.HasClaim("role", "Admin")` → Kiểm tra có claim "role" = "Admin" không
   - `User.IsInRole("Admin")` → Kiểm tra có role "Admin" không
   - Nếu không có → Từ chối (403 Forbidden)

3. **Xử lý AJAX request:**
   - Nếu là AJAX request → Trả về JSON (không redirect)
   - Nếu là normal request → Redirect đến trang AccessDenied

**Tại sao cần cả [Authorize] và [AdminAuthorization]?**
- `[Authorize]` = Kiểm tra đăng nhập (built-in)
- `[AdminAuthorization]` = Kiểm tra role "Admin" (custom)
- Có thể dùng riêng hoặc kết hợp

### 3. Kiểm tra quyền trong code

**Ví dụ 1: Kiểm tra trong Controller**

```csharp
public async Task<IActionResult> SomeAction()
{
    // Lấy user hiện tại
    var user = await _userManager.GetUserAsync(User);
    
    // Lấy roles của user
    var roles = await _userManager.GetRolesAsync(user);
    
    // Kiểm tra role
    if (roles.Contains("Admin"))
    {
        // User là Admin → Làm gì đó
    }
    else if (roles.Contains("Staff"))
    {
        // User là Staff → Làm gì đó khác
    }
}
```

**Ví dụ 2: Kiểm tra trong View**

```razor
@if (User.IsInRole("Admin"))
{
    <a href="/Admin/Users">Quản lý User</a>
}

@if (User.IsInRole("Admin") || User.IsInRole("Staff"))
{
    <a href="/Admin/Orders">Quản lý Đơn hàng</a>
}
```

**Ví dụ 3: Kiểm tra trong Login**

```csharp
// File: Login.cshtml.cs (dòng 425-426)
var roles = await _userManager.GetRolesAsync(user);

if (roles.Contains("Staff") || roles.Contains("Admin"))
{
    // Admin/Staff → Redirect đến Admin Dashboard
    return LocalRedirect("~/Admin/Dashboard");
}
else
{
    // Customer → Redirect về trang chủ
    return LocalRedirect(returnUrl);
}
```

---

## 📊 Sơ Đồ Phân Quyền

### Sơ đồ Roles và Quyền hạn:

```
┌─────────────────────────────────────────────────────────────┐
│                    ROLE: ADMIN                              │
│                                                             │
│  Quyền hạn:                                                 │
│  ✅ Quản lý User (tạo, sửa, xóa, khóa)                     │
│  ✅ Quản lý Đơn hàng                                        │
│  ✅ Quản lý Sản phẩm                                        │
│  ✅ Quản lý Banner                                          │
│  ✅ Xem Dashboard, Thống kê                                │
│  ✅ Mua hàng                                                │
│  ✅ Quản lý tài khoản cá nhân                               │
└─────────────────────────────────────────────────────────────┘

┌─────────────────────────────────────────────────────────────┐
│                    ROLE: STAFF                              │
│                                                             │
│  Quyền hạn:                                                 │
│  ❌ Quản lý User (KHÔNG có quyền)                          │
│  ✅ Quản lý Đơn hàng                                        │
│  ✅ Quản lý Sản phẩm                                        │
│  ✅ Quản lý Banner                                          │
│  ✅ Xem Dashboard, Thống kê                                │
│  ✅ Mua hàng                                                │
│  ✅ Quản lý tài khoản cá nhân                               │
└─────────────────────────────────────────────────────────────┘

┌─────────────────────────────────────────────────────────────┐
│                    ROLE: CUSTOMER                           │
│                                                             │
│  Quyền hạn:                                                 │
│  ❌ Quản lý User (KHÔNG có quyền)                          │
│  ❌ Quản lý Đơn hàng (KHÔNG có quyền)                      │
│  ❌ Quản lý Sản phẩm (KHÔNG có quyền)                      │
│  ❌ Quản lý Banner (KHÔNG có quyền)                        │
│  ❌ Xem Dashboard (KHÔNG có quyền)                         │
│  ✅ Mua hàng                                                │
│  ✅ Quản lý tài khoản cá nhân                               │
└─────────────────────────────────────────────────────────────┘
```

### Sơ đồ luồng kiểm tra quyền:

```
User truy cập: /Admin/Users
        ↓
┌─────────────────────────────────────────────────────────────┐
│ Bước 1: Kiểm tra [Authorize]                                │
│         User đã đăng nhập?                                  │
│         ├─ Chưa → Redirect đến /Identity/Account/Login   │
│         └─ Có → Tiếp tục                                    │
└────────────────────┬────────────────────────────────────────┘
                     │
                     ▼
┌─────────────────────────────────────────────────────────────┐
│ Bước 2: Kiểm tra [Authorize(Roles = "Admin")]              │
│         User có role "Admin"?                                │
│         ├─ Không → 403 Forbidden                            │
│         └─ Có → Tiếp tục                                    │
└────────────────────┬────────────────────────────────────────┘
                     │
                     ▼
┌─────────────────────────────────────────────────────────────┐
│ Bước 3: Kiểm tra [AdminAuthorization]                        │
│         User có role "Admin"?                                │
│         ├─ Không → 403 Forbidden                            │
│         └─ Có → Tiếp tục                                    │
└────────────────────┬────────────────────────────────────────┘
                     │
                     ▼
┌─────────────────────────────────────────────────────────────┐
│ Bước 4: Thực thi action trong controller                     │
│         → Cho phép truy cập ✅                               │
└─────────────────────────────────────────────────────────────┘
```

---

## 🔄 So Sánh: Admin vs Staff vs Customer

### Bảng so sánh chi tiết:

| Chức năng | Admin | Staff | Customer |
|-----------|:-----:|:-----:|:--------:|
| **Quản lý User** | ✅ | ❌ | ❌ |
| - Tạo user | ✅ | ❌ | ❌ |
| - Sửa user | ✅ | ❌ | ❌ |
| - Xóa user | ✅ | ❌ | ❌ |
| - Khóa/Mở khóa user | ✅ | ❌ | ❌ |
| **Quản lý Đơn hàng** | ✅ | ✅ | ❌ |
| - Xem danh sách đơn hàng | ✅ | ✅ | ❌ |
| - Xem chi tiết đơn hàng | ✅ | ✅ | ❌ |
| - Cập nhật trạng thái đơn hàng | ✅ | ✅ | ❌ |
| **Quản lý Sản phẩm** | ✅ | ✅ | ❌ |
| - Tạo sản phẩm | ✅ | ✅ | ❌ |
| - Sửa sản phẩm | ✅ | ✅ | ❌ |
| - Xóa sản phẩm | ✅ | ✅ | ❌ |
| **Quản lý Banner** | ✅ | ✅ | ❌ |
| - Tạo banner | ✅ | ✅ | ❌ |
| - Sửa banner | ✅ | ✅ | ❌ |
| - Xóa banner | ✅ | ✅ | ❌ |
| **Xem Dashboard** | ✅ | ✅ | ❌ |
| - Thống kê doanh thu | ✅ | ✅ | ❌ |
| - Thống kê đơn hàng | ✅ | ✅ | ❌ |
| - Thống kê khách hàng | ✅ | ✅ | ❌ |
| **Mua hàng** | ✅ | ✅ | ✅ |
| - Xem sản phẩm | ✅ | ✅ | ✅ |
| - Thêm vào giỏ hàng | ✅ | ✅ | ✅ |
| - Đặt hàng | ✅ | ✅ | ✅ |
| **Quản lý tài khoản cá nhân** | ✅ | ✅ | ✅ |
| - Xem thông tin | ✅ | ✅ | ✅ |
| - Sửa thông tin | ✅ | ✅ | ✅ |
| - Đổi mật khẩu | ✅ | ✅ | ✅ |
| - Bật 2FA | ✅ | ✅ | ✅ |

### Ví dụ minh họa:

**Kịch bản 1: Admin truy cập /Admin/Users**
```
1. Admin đăng nhập → Role: "Admin"
2. Truy cập: /Admin/Users
3. Hệ thống kiểm tra:
   - Đã đăng nhập? → ✅
   - Có role "Admin"? → ✅
4. Cho phép truy cập ✅
5. Admin thấy danh sách user
```

**Kịch bản 2: Staff truy cập /Admin/Users**
```
1. Staff đăng nhập → Role: "Staff"
2. Truy cập: /Admin/Users
3. Hệ thống kiểm tra:
   - Đã đăng nhập? → ✅
   - Có role "Admin"? → ❌ (chỉ có "Staff")
4. Từ chối truy cập ❌
5. Redirect đến /Identity/Account/AccessDenied
6. Hiển thị: "Bạn không có quyền truy cập trang này"
```

**Kịch bản 3: Staff truy cập /Admin/Orders**
```
1. Staff đăng nhập → Role: "Staff"
2. Truy cập: /Admin/Orders
3. Hệ thống kiểm tra:
   - Đã đăng nhập? → ✅
   - Có role "Admin" HOẶC "Staff"? → ✅ (có "Staff")
4. Cho phép truy cập ✅
5. Staff thấy danh sách đơn hàng
```

**Kịch bản 4: Customer truy cập /Admin/Dashboard**
```
1. Customer đăng nhập → Role: "Customer"
2. Truy cập: /Admin/Dashboard
3. Hệ thống kiểm tra:
   - Đã đăng nhập? → ✅
   - Có role "Admin" HOẶC "Staff"? → ❌ (chỉ có "Customer")
4. Từ chối truy cập ❌
5. Redirect đến /Identity/Account/AccessDenied
```

---

## 🔐 Bảo Mật và Lưu Ý Quan Trọng

### 1. Luôn kiểm tra quyền ở cả Controller và Action

**Tại sao?**
- Bảo vệ nhiều lớp (defense in depth)
- Ngăn chặn truy cập trái phép
- Đảm bảo an toàn

**Ví dụ:**
```csharp
[Authorize(Roles = "Admin")]  // ← Kiểm tra ở Controller
public class UsersController : Controller
{
    [Authorize(Roles = "Admin")]  // ← Kiểm tra lại ở Action (nếu cần)
    public async Task<IActionResult> Delete(string id)
    {
        // Chỉ Admin mới xóa được user
    }
}
```

### 2. Không tin tưởng client-side

**Tại sao?**
- Client có thể bị hack, sửa đổi
- Phải kiểm tra quyền ở server-side

**Ví dụ:**
```
❌ SAI (chỉ kiểm tra ở client):
// JavaScript
if (userRole === "Admin") {
    showDeleteButton();  // Attacker có thể sửa JavaScript
}

✅ ĐÚNG (kiểm tra ở server):
// Controller
[Authorize(Roles = "Admin")]
public async Task<IActionResult> Delete(string id)
{
    // Server kiểm tra quyền → Attacker không thể bypass
}
```

### 3. Kiểm tra quyền trong View (UI)

**Tại sao?**
- Ẩn nút/chức năng user không có quyền
- Trải nghiệm tốt hơn (không hiển thị nút rồi báo lỗi)

**Ví dụ:**
```razor
@if (User.IsInRole("Admin"))
{
    <a href="/Admin/Users">Quản lý User</a>
    <!-- Chỉ Admin mới thấy nút này -->
}

@if (User.IsInRole("Admin") || User.IsInRole("Staff"))
{
    <a href="/Admin/Orders">Quản lý Đơn hàng</a>
    <!-- Admin và Staff mới thấy nút này -->
}
```

**Lưu ý:**
- Kiểm tra ở View chỉ để ẩn/hiện UI
- **VẪN PHẢI** kiểm tra quyền ở Controller (bảo mật)

### 4. Không cho phép user tự nâng quyền

**Ví dụ nguy hiểm:**
```
❌ SAI:
// User tự đổi role của mình
user.Role = "Admin";  // Attacker có thể sửa
await _userManager.UpdateAsync(user);

✅ ĐÚNG:
// Chỉ Admin mới có thể đổi role
[Authorize(Roles = "Admin")]
public async Task<IActionResult> ChangeUserRole(string userId, string newRole)
{
    // Chỉ Admin mới gọi được action này
    await _userManager.AddToRoleAsync(user, newRole);
}
```

---

## ❓ Câu Hỏi Thường Gặp (FAQ)

### Q1: Tại sao cần phân quyền?

**A:** Để bảo mật và quản lý:
- **Bảo mật:** Ngăn user truy cập chức năng không được phép
- **Quản lý:** Phân chia trách nhiệm rõ ràng
- **Kiểm soát:** Admin toàn quyền, Staff chỉ làm việc, Customer chỉ mua hàng

**Ví dụ:**
```
❌ Không có phân quyền:
- Customer có thể truy cập /Admin/Users
- Customer có thể xóa user, sửa đơn hàng
- Hệ thống không an toàn!

✅ Có phân quyền:
- Customer chỉ truy cập được khu vực mua hàng
- Chỉ Admin mới quản lý user
- Hệ thống an toàn!
```

### Q2: User có thể có nhiều role không?

**A:** Có, nhưng thường không cần:
- User có thể có nhiều role: `["Admin", "Staff"]`
- Thường mỗi user chỉ có 1 role
- Nếu có nhiều role → User có quyền của tất cả role đó

**Ví dụ:**
```
User có roles: ["Admin", "Staff"]

User truy cập /Admin/Users:
- [Authorize(Roles = "Admin")] → ✅ Có role "Admin" → Cho phép

User truy cập /Admin/Orders:
- [Authorize(Roles = "Admin,Staff")] → ✅ Có role "Staff" → Cho phép
```

### Q3: Tại sao Staff không quản lý được User?

**A:** Vì bảo mật:
- Quản lý user là chức năng nhạy cảm (tạo, xóa, khóa user)
- Chỉ Admin mới có quyền này
- Staff chỉ quản lý đơn hàng, sản phẩm (công việc hàng ngày)

**Ví dụ:**
```
❌ Nếu Staff quản lý được User:
- Staff có thể tạo user Admin mới
- Staff có thể xóa Admin hiện tại
- Staff có thể chiếm quyền Admin
- Hệ thống không an toàn!

✅ Chỉ Admin quản lý User:
- Staff không thể tạo/xóa user
- Chỉ Admin mới có quyền này
- Hệ thống an toàn!
```

### Q4: Làm sao để thay đổi role của user?

**A:** Chỉ Admin mới có thể:
1. Truy cập `/Admin/Users`
2. Tìm user cần đổi role
3. Sửa thông tin user (có thể đổi role)
4. Hoặc xóa user và tạo lại với role mới

**Lưu ý:**
- Không có chức năng "Đổi role" trực tiếp (có thể thêm nếu cần)
- Phải sửa thông tin user hoặc tạo lại

### Q5: Nếu user không có role thì sao?

**A:** User không thể làm gì:
- Không truy cập được khu vực Admin
- Chỉ có thể mua hàng (nếu có role Customer)
- Nên gán role cho user khi tạo

**Ví dụ:**
```
User không có role:
- Truy cập /Admin/Dashboard → ❌ 403 Forbidden
- Truy cập /Admin/Orders → ❌ 403 Forbidden
- Truy cập /Admin/Users → ❌ 403 Forbidden
- Mua hàng → ❌ Có thể không được (tùy cấu hình)
```

---

## 🎯 Tóm Tắt Cho Người Mới Bắt Đầu

### Phân quyền là gì?

**Phân quyền = Kiểm tra quyền truy cập:**
- User có role gì?
- User có quyền truy cập trang/chức năng này không?
- Nếu có → Cho phép
- Nếu không → Từ chối

### Các Role:

1. **Admin:** Toàn quyền (quản lý user, đơn hàng, sản phẩm, v.v.)
2. **Staff:** Quyền hạn chế (quản lý đơn hàng, sản phẩm, nhưng không quản lý user)
3. **Customer:** Chỉ mua hàng (không truy cập khu vực Admin)

### Cách hoạt động:

```
1. User đăng nhập → Hệ thống lấy roles của user
2. User truy cập trang → Hệ thống kiểm tra quyền
3. Nếu có quyền → Cho phép truy cập ✅
4. Nếu không có quyền → Từ chối (403 Forbidden) ❌
```

### Ví dụ thực tế:

**Giống như công ty:**
- Giám đốc (Admin) → Vào được tất cả phòng
- Nhân viên (Staff) → Vào được phòng làm việc, không vào được phòng giám đốc
- Khách hàng (Customer) → Chỉ vào được phòng tiếp khách

**Trong website:**
- Admin → Truy cập được tất cả trang
- Staff → Truy cập được trang đơn hàng, sản phẩm, không truy cập được trang quản lý user
- Customer → Chỉ truy cập được trang mua hàng

---

## Kết luận

**Phân quyền là gì?**
- Kiểm tra quyền truy cập dựa trên role của user
- Bảo vệ hệ thống khỏi truy cập trái phép

**Tại sao cần phân quyền?**
- Bảo mật: Ngăn user truy cập chức năng không được phép
- Quản lý: Phân chia trách nhiệm rõ ràng
- Kiểm soát: Admin toàn quyền, Staff quyền hạn chế, Customer chỉ mua hàng

**Cách hoạt động:**
- Gán role cho user khi tạo
- Kiểm tra quyền bằng `[Authorize(Roles = "...")]`
- User có quyền → Cho phép, không có quyền → Từ chối

**Lưu ý quan trọng:**
- Luôn kiểm tra quyền ở server-side (Controller)
- Không tin tưởng client-side (JavaScript)
- Kiểm tra quyền ở View chỉ để ẩn/hiện UI
- Chỉ Admin mới quản lý được user

