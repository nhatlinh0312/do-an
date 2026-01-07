# Giải Thích Chức Năng Xóa Mềm, Xóa Cứng và Khóa Tài Khoản - Cho Người Mới Bắt Đầu

## Câu hỏi

**Xóa mềm, xóa cứng và khóa tài khoản là gì? Tại sao cần các chức năng này? Cách hoạt động như thế nào?**

## Trả lời ngắn gọn

**Xóa mềm (Soft Delete):**
- Đánh dấu `IsDeleted = true` → User không hiển thị trong danh sách
- Dữ liệu vẫn còn trong database → Có thể khôi phục
- User không thể đăng nhập (bị khóa)

**Xóa cứng (Hard Delete):**
- Xóa vĩnh viễn khỏi database → Không thể khôi phục
- Chỉ dùng khi user chưa có đơn hàng (giữ lịch sử)
- Nếu user có đơn hàng → Ẩn danh (anonymize) thay vì xóa

**Khóa tài khoản (Lockout):**
- Đặt `LockoutEnd` = thời điểm trong tương lai → User không thể đăng nhập
- Có thể mở khóa → User đăng nhập lại được

---

## 📚 Khái Niệm Cơ Bản (Cho Người Mới)

### 1. Xóa mềm (Soft Delete) là gì?

**Xóa mềm** là đánh dấu user đã bị xóa nhưng vẫn giữ dữ liệu trong database:
- `IsDeleted = true` → User không hiển thị trong danh sách
- Dữ liệu vẫn còn trong database → Có thể khôi phục
- User không thể đăng nhập (bị khóa)

**Ví dụ thực tế:**
```
Giống như đưa file vào thùng rác:
- File không hiển thị trong thư mục
- File vẫn còn trong ổ cứng
- Có thể khôi phục từ thùng rác
```

### 2. Xóa cứng (Hard Delete) là gì?

**Xóa cứng** là xóa vĩnh viễn khỏi database:
- Xóa record khỏi bảng `AspNetUsers`
- Không thể khôi phục
- Chỉ dùng khi user chưa có đơn hàng (giữ lịch sử)

**Ví dụ thực tế:**
```
Giống như xóa vĩnh viễn file:
- File bị xóa khỏi ổ cứng
- Không thể khôi phục
- Dữ liệu mất vĩnh viễn
```

### 3. Khóa tài khoản (Lockout) là gì?

**Khóa tài khoản** là vô hiệu hóa tài khoản tạm thời hoặc vĩnh viễn:
- `LockoutEnd` = thời điểm trong tương lai → User không thể đăng nhập
- Có thể mở khóa → User đăng nhập lại được
- Khác với xóa mềm: User vẫn hiển thị trong danh sách

**Ví dụ thực tế:**
```
Giống như khóa tài khoản ngân hàng:
- Tài khoản bị khóa → Không thể sử dụng
- Có thể mở khóa → Sử dụng lại được
- Không xóa tài khoản
```

### 4. Ẩn danh (Anonymize) là gì?

**Ẩn danh** là thay đổi thông tin user thành dữ liệu ẩn danh:
- Email → `deleted_abc123@anonymized.local`
- FullName → `[ĐÃ ẨN DANH]`
- PhoneNumber → `null`
- Giữ `IsDeleted = true` → Không hiển thị trong danh sách
- Dùng khi user có đơn hàng (giữ lịch sử đơn hàng)

**Ví dụ thực tế:**
```
User có đơn hàng:
- Không thể xóa vĩnh viễn (mất lịch sử đơn hàng)
- Ẩn danh thông tin → Bảo vệ quyền riêng tư
- Giữ lịch sử đơn hàng → Phục vụ tra soát
```

---

## 🔍 Giải Thích Từng Bước Chi Tiết

### Chức năng 1: Xóa Mềm (Soft Delete)

**Ví dụ thực tế:**
Admin xóa user → Hệ thống đánh dấu `IsDeleted = true`.

**File:** `Areas/Admin/Controllers/UsersController.cs`

```csharp
// Dòng 536-600: Xóa mềm user
[HttpPost, ActionName("Delete")]
[ValidateAntiForgeryToken]
public async Task<IActionResult> DeleteConfirmed(string id)
{
    try
    {
        if (string.IsNullOrEmpty(id))
        {
            _logger.LogWarning("Attempted to delete user with null or empty id");
            return Json(new { success = false, message = "ID người dùng không hợp lệ" });
        }

        // Tìm user
        var user = await _context.Users.FindAsync(id);
        if (user == null)
        {
            _logger.LogWarning("Attempted to delete non-existent user with id {UserId}", id);
            return Json(new { success = false, message = "Không tìm thấy người dùng" });
        }

        // Kiểm tra xem user đã bị xóa chưa
        if (user.IsDeleted)
        {
            _logger.LogWarning("Attempted to delete already deleted user with id {UserId}", id);
            return Json(new { success = false, message = "Người dùng này đã bị xóa trước đó" });
        }

        // Lấy thông tin admin đang thực hiện
        var adminId = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value ?? "Unknown";
        var adminName = User.Identity?.Name ?? "Unknown";

        // Bảo vệ: Không cho phép admin xóa chính mình
        if (user.Id == adminId)
        {
            _logger.LogWarning("Admin {AdminId} ({AdminName}) attempted to delete their own account", adminId, adminName);
            return Json(new { success = false, message = "Bạn không thể xóa chính tài khoản của mình. Vui lòng nhờ quản trị viên khác thực hiện." });
        }

        // Soft delete: đánh dấu IsDeleted và cập nhật UpdatedAt
        user.IsDeleted = true;
        user.UpdatedAt = DateTime.Now;
        
        // Cũng vô hiệu hóa tài khoản (lockout) để đảm bảo không thể đăng nhập
        user.LockoutEnd = DateTimeOffset.UtcNow.AddYears(100);
        user.AccessFailedCount = 5;

        await _context.SaveChangesAsync();

        _logger.LogWarning("User soft deleted - UserId: {UserId}, Email: {Email}, FullName: {FullName}, DeletedBy: {AdminId} ({AdminName})", 
            user.Id, user.Email, user.FullName, adminId, adminName);

        return Json(new { success = true, message = "Đã xóa người dùng thành công" });
    }
    catch (DbUpdateException ex)
    {
        _logger.LogError(ex, "Database error when deleting user {UserId}", id);
        return Json(new { success = false, message = "Không thể xóa người dùng. Có thể người dùng này đang được sử dụng trong hệ thống (đơn hàng, giỏ hàng, v.v.)" });
    }
    catch (Exception ex)
    {
        _logger.LogError(ex, "Unexpected error when deleting user {UserId}", id);
        return Json(new { success = false, message = "Đã có lỗi xảy ra khi xóa người dùng. Vui lòng thử lại sau." });
    }
}
```

**Giải thích chi tiết:**

1. **Kiểm tra user có tồn tại:**
   - Tìm user trong database
   - Nếu không tìm thấy → Trả về lỗi

2. **Kiểm tra user đã bị xóa chưa:**
   - Nếu `IsDeleted = true` → Đã bị xóa rồi → Trả về lỗi

3. **Bảo vệ: Không cho phép admin xóa chính mình:**
   - Nếu `user.Id == adminId` → Trả về lỗi
   - Bảo mật: Tránh admin vô tình xóa chính mình

4. **Soft delete:**
   ```
   user.IsDeleted = true;  // Đánh dấu đã bị xóa
   user.UpdatedAt = DateTime.Now;  // Cập nhật thời gian
   ```

5. **Vô hiệu hóa tài khoản (lockout):**
   ```
   user.LockoutEnd = DateTimeOffset.UtcNow.AddYears(100);  // Khóa đến năm 2099 (vĩnh viễn)
   user.AccessFailedCount = 5;  // Đặt số lần thất bại = 5 (đảm bảo Identity không cho đăng nhập)
   ```

6. **Database trông như thế nào?**

```
TRƯỚC khi xóa mềm:
Bảng AspNetUsers:
┌─────────────┬──────────────────────┬──────────┬──────────────────────────┐
│ Id          │ Email               │ IsDeleted│ LockoutEnd               │
├─────────────┼──────────────────────┼──────────┼──────────────────────────┤
│ user-1      │ user@gmail.com      │ false    │ null                     │
└─────────────┴──────────────────────┴──────────┴──────────────────────────┘

SAU khi xóa mềm:
Bảng AspNetUsers:
┌─────────────┬──────────────────────┬──────────┬──────────────────────────┐
│ Id          │ Email               │ IsDeleted│ LockoutEnd               │
├─────────────┼──────────────────────┼──────────┼──────────────────────────┤
│ user-1      │ user@gmail.com      │ true     │ 2124-07-15 14:30:00      │
└─────────────┴──────────────────────┴──────────┴──────────────────────────┘

Lưu ý:
- IsDeleted = true → User không hiển thị trong danh sách
- LockoutEnd = 2124-07-15 → User không thể đăng nhập
- Dữ liệu vẫn còn trong database → Có thể khôi phục
```

**Tại sao vừa xóa mềm vừa khóa tài khoản?**
- Xóa mềm (`IsDeleted = true`) → User không hiển thị trong danh sách
- Khóa tài khoản (`LockoutEnd`) → Đảm bảo user không thể đăng nhập
- Bảo mật: Kép lớp bảo vệ

### Chức năng 2: Khôi Phục User (Restore)

**Ví dụ thực tế:**
Admin khôi phục user từ thùng rác → `IsDeleted = false`.

**File:** `Areas/Admin/Controllers/TrashController.cs`

```csharp
// Dòng 708-750: Khôi phục user
[HttpPost]
[Authorize(Roles = "Admin")] // Chỉ Admin được khôi phục user
[ValidateAntiForgeryToken]
public async Task<IActionResult> RestoreUser(string id)
{
    try
    {
        if (string.IsNullOrWhiteSpace(id))
        {
            return Json(new { success = false, message = "ID người dùng không hợp lệ." });
        }

        // Tìm user đã bị xóa mềm (sử dụng IgnoreQueryFilters để tìm cả user đã bị xóa)
        var user = await _context.Users
            .IgnoreQueryFilters()
            .FirstOrDefaultAsync(u => u.Id == id && u.IsDeleted);

        if (user == null)
        {
            return Json(new { success = false, message = "Không tìm thấy người dùng trong thùng rác." });
        }

        // Khôi phục user
        user.IsDeleted = false;
        user.LockoutEnd = null;  // Mở khóa tài khoản
        user.AccessFailedCount = 0;  // Reset số lần thất bại
        user.UpdatedAt = DateTime.Now;

        await _context.SaveChangesAsync();

        var (adminId, adminName) = GetCurrentUser();
        _logger.LogInformation(
            "User restored from trash - UserId: {UserId}, RestoredBy: {AdminId} ({AdminName})",
            user.Id,
            adminId,
            adminName);

        return Json(new { success = true, message = "Khôi phục người dùng thành công." });
    }
    catch (Exception ex)
    {
        _logger.LogError(ex, "Error restoring user {UserId} from trash", id);
        return Json(new { success = false, message = "Không thể khôi phục người dùng ngay lúc này." });
    }
}
```

**Giải thích chi tiết:**

1. **`IgnoreQueryFilters()` là gì?**
   - Bỏ qua global query filter (thường lọc `IsDeleted = false`)
   - Cho phép tìm cả user đã bị xóa mềm

2. **Khôi phục user:**
   ```
   user.IsDeleted = false;  // Bỏ đánh dấu xóa
   user.LockoutEnd = null;  // Mở khóa tài khoản
   user.AccessFailedCount = 0;  // Reset số lần thất bại
   user.UpdatedAt = DateTime.Now;  // Cập nhật thời gian
   ```

3. **Database trông như thế nào?**

```
TRƯỚC khi khôi phục:
Bảng AspNetUsers:
┌─────────────┬──────────────────────┬──────────┬──────────────────────────┐
│ Id          │ Email               │ IsDeleted│ LockoutEnd               │
├─────────────┼──────────────────────┼──────────┼──────────────────────────┤
│ user-1      │ user@gmail.com      │ true     │ 2124-07-15 14:30:00      │
└─────────────┴──────────────────────┴──────────┴──────────────────────────┘

SAU khi khôi phục:
Bảng AspNetUsers:
┌─────────────┬──────────────────────┬──────────┬──────────────────────────┐
│ Id          │ Email               │ IsDeleted│ LockoutEnd               │
├─────────────┼──────────────────────┼──────────┼──────────────────────────┤
│ user-1      │ user@gmail.com      │ false    │ null                     │
└─────────────┴──────────────────────┴──────────┴──────────────────────────┘

Lưu ý:
- IsDeleted = false → User hiển thị lại trong danh sách
- LockoutEnd = null → User có thể đăng nhập lại
- Dữ liệu được khôi phục hoàn toàn
```

### Chức năng 3: Xóa Cứng (Hard Delete)

**Ví dụ thực tế:**
Admin xóa vĩnh viễn user từ thùng rác → Xóa khỏi database.

**File:** `Areas/Admin/Controllers/TrashController.cs`

```csharp
// Dòng 752-826: Xóa cứng user
[HttpPost]
[Authorize(Roles = "Admin")] // Chỉ Admin được xóa vĩnh viễn
[ValidateAntiForgeryToken]
public async Task<IActionResult> DeleteUserPermanently(string id)
{
    try
    {
        if (string.IsNullOrWhiteSpace(id))
        {
            return Json(new { success = false, message = "ID người dùng không hợp lệ." });
        }

        // Tìm user đã bị xóa mềm
        var user = await _context.Users
            .IgnoreQueryFilters()
            .FirstOrDefaultAsync(u => u.Id == id && u.IsDeleted);

        if (user == null)
        {
            return Json(new { success = false, message = "Không tìm thấy người dùng trong thùng rác." });
        }

        var (adminId, adminName) = GetCurrentUser();

        // Bảo vệ: Không cho phép admin xóa chính mình
        if (user.Id == adminId)
        {
            return Json(new { success = false, message = "Không thể xóa vĩnh viễn chính tài khoản của bạn." });
        }

        // Kiểm tra user có đơn hàng không
        var hasOrders = await _context.Orders
            .IgnoreQueryFilters()
            .AnyAsync(o => o.UserId == user.Id);

        if (hasOrders)
        {
            // User có đơn hàng → Ẩn danh thay vì xóa vĩnh viễn
            AnonymizeUser(user);
            await _context.SaveChangesAsync();

            _logger.LogWarning(
                "User anonymized instead of hard delete - UserId: {UserId}, AnonymizedBy: {AdminId} ({AdminName})",
                id,
                adminId,
                adminName);

            return Json(new
            {
                success = true,
                message = "Người dùng đã có đơn hàng nên được ẩn danh thay vì xóa vĩnh viễn."
            });
        }

        // User chưa có đơn hàng → Xóa vĩnh viễn
        var deleteResult = await _userManager.DeleteAsync(user);
        if (!deleteResult.Succeeded)
        {
            var errors = string.Join("; ", deleteResult.Errors.Select(e => e.Description));
            _logger.LogWarning(
                "Failed to permanently delete user {UserId}. Errors: {Errors}",
                user.Id,
                errors);
            return Json(new { success = false, message = "Không thể xóa vĩnh viễn người dùng: " + errors });
        }

        _logger.LogWarning(
            "User permanently deleted - UserId: {UserId}, DeletedBy: {AdminId} ({AdminName})",
            id,
            adminId,
            adminName);

        return Json(new { success = true, message = "Đã xóa vĩnh viễn người dùng." });
    }
    catch (Exception ex)
    {
        _logger.LogError(ex, "Error permanently deleting user {UserId}", id);
        return Json(new { success = false, message = "Không thể xóa vĩnh viễn người dùng ngay lúc này." });
    }
}
```

**Giải thích chi tiết:**

1. **Kiểm tra user có đơn hàng:**
   ```
   var hasOrders = await _context.Orders
       .IgnoreQueryFilters()
       .AnyAsync(o => o.UserId == user.Id);
   ```

2. **Nếu user có đơn hàng → Ẩn danh:**
   - Không thể xóa vĩnh viễn (mất lịch sử đơn hàng)
   - Ẩn danh thông tin → Bảo vệ quyền riêng tư
   - Giữ lịch sử đơn hàng → Phục vụ tra soát

3. **Nếu user chưa có đơn hàng → Xóa vĩnh viễn:**
   ```
   var deleteResult = await _userManager.DeleteAsync(user);
   // Xóa user khỏi database
   ```

4. **`DeleteAsync(user)` làm gì?**
   ```
   Bước 1: Xóa user khỏi bảng AspNetUsers
           DELETE FROM AspNetUsers WHERE Id = 'user-1'
   
   Bước 2: Xóa các liên kết liên quan
           - AspNetUserRoles (roles)
           - AspNetUserLogins (external logins)
           - AspNetUserClaims (claims)
           - AspNetUserTokens (tokens)
   
   Bước 3: User bị xóa vĩnh viễn → Không thể khôi phục
   ```

**Database trông như thế nào?**

```
TRƯỚC khi xóa cứng:
Bảng AspNetUsers:
┌─────────────┬──────────────────────┬──────────┐
│ Id          │ Email               │ IsDeleted│
├─────────────┼──────────────────────┼──────────┤
│ user-1      │ user@gmail.com      │ true     │
└─────────────┴──────────────────────┴──────────┘

SAU khi xóa cứng:
Bảng AspNetUsers:
┌─────────────┬──────────────────────┬──────────┐
│ Id          │ Email               │ IsDeleted│
└─────────────┴──────────────────────┴──────────┘
(Trống - user đã bị xóa vĩnh viễn)

Lưu ý:
- User không còn trong database
- Không thể khôi phục
- Dữ liệu mất vĩnh viễn
```

### Chức năng 4: Ẩn Danh User (Anonymize)

**Ví dụ thực tế:**
User có đơn hàng → Không thể xóa vĩnh viễn → Ẩn danh thông tin.

**File:** `Areas/Admin/Controllers/TrashController.cs`

```csharp
// Dòng 1237-1257: Ẩn danh user
private void AnonymizeUser(User user)
{
    var suffix = Guid.NewGuid().ToString("N").Substring(0, 8);
    var anonymizedEmail = $"deleted_{suffix}@anonymized.local";

    user.FullName = "[ĐÃ ẨN DANH]";
    user.Email = anonymizedEmail;
    user.NormalizedEmail = anonymizedEmail.ToUpperInvariant();
    user.UserName = anonymizedEmail;
    user.NormalizedUserName = user.NormalizedEmail;
    user.PhoneNumber = null;
    user.Address = null;
    user.LastLoginAt = null;
    user.AccessFailedCount = 5;
    user.LockoutEnd = DateTimeOffset.UtcNow.AddYears(100);
    user.SecurityStamp = Guid.NewGuid().ToString();
    // Giữ IsDeleted = true để user không hiển thị trong danh sách quản lý user
    // nhưng vẫn tồn tại trong DB để giữ lịch sử đơn hàng
    user.IsDeleted = true;
    user.UpdatedAt = DateTime.Now;
}
```

**Giải thích chi tiết:**

1. **Tạo email ẩn danh:**
   ```
   suffix = Guid.NewGuid().ToString("N").Substring(0, 8)
   // Ví dụ: "abc12345"
   
   anonymizedEmail = $"deleted_{suffix}@anonymized.local"
   // Ví dụ: "deleted_abc12345@anonymized.local"
   ```

2. **Thay đổi thông tin user:**
   ```
   FullName = "[ĐÃ ẨN DANH]"
   Email = "deleted_abc12345@anonymized.local"
   PhoneNumber = null
   Address = null
   LastLoginAt = null
   ```

3. **Vô hiệu hóa tài khoản:**
   ```
   AccessFailedCount = 5
   LockoutEnd = DateTimeOffset.UtcNow.AddYears(100)  // Khóa vĩnh viễn
   SecurityStamp = Guid.NewGuid().ToString()  // Invalidate session
   ```

4. **Giữ IsDeleted = true:**
   - User không hiển thị trong danh sách quản lý
   - Vẫn tồn tại trong database → Giữ lịch sử đơn hàng

**Database trông như thế nào?**

```
TRƯỚC khi ẩn danh:
Bảng AspNetUsers:
┌─────────────┬──────────────────────┬──────────────────┬──────────┐
│ Id          │ Email               │ FullName         │ IsDeleted│
├─────────────┼──────────────────────┼──────────────────┼──────────┤
│ user-1      │ user@gmail.com      │ Nguyễn Văn A     │ true     │
└─────────────┴──────────────────────┴──────────────────┴──────────┘

SAU khi ẩn danh:
Bảng AspNetUsers:
┌─────────────┬──────────────────────┬──────────────────┬──────────┐
│ Id          │ Email               │ FullName         │ IsDeleted│
├─────────────┼──────────────────────┼──────────────────┼──────────┤
│ user-1      │ deleted_abc12345@    │ [ĐÃ ẨN DANH]     │ true     │
│             │ anonymized.local     │                  │          │
└─────────────┴──────────────────────┴──────────────────┴──────────┘

Lưu ý:
- Email → anonymized
- FullName → "[ĐÃ ẨN DANH]"
- PhoneNumber → null
- IsDeleted = true → Không hiển thị trong danh sách
- User vẫn tồn tại → Giữ lịch sử đơn hàng
```

**Tại sao ẩn danh thay vì xóa vĩnh viễn?**
- User có đơn hàng → Cần giữ lịch sử đơn hàng
- Xóa vĩnh viễn → Mất lịch sử đơn hàng (không thể tra soát)
- Ẩn danh → Bảo vệ quyền riêng tư + Giữ lịch sử đơn hàng

### Chức năng 5: Khóa/Mở Khóa Tài Khoản (Toggle Lockout)

**Ví dụ thực tế:**
Admin khóa/mở khóa tài khoản user.

**File:** `Areas/Admin/Controllers/UsersController.cs`

```csharp
// Dòng 602-666: Khóa/mở khóa tài khoản
[HttpPost]
[ValidateAntiForgeryToken]
public async Task<IActionResult> ToggleLockout(string id, bool isLocked)
{
    try
    {
        var user = await _userManager.FindByIdAsync(id);
        if (user == null || user.IsDeleted)
        {
            _logger.LogWarning("Attempted to toggle lockout for non-existent or deleted user with id {UserId}", id);
            return Json(new { success = false, message = "Không tìm thấy người dùng hoặc người dùng đã bị xóa" });
        }

        // Lấy thông tin admin đang thực hiện
        var adminId = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value ?? "Unknown";
        var adminName = User.Identity?.Name ?? "Unknown";

        // Bảo vệ: Không cho phép admin khóa chính mình
        if (user.Id == adminId && isLocked)
        {
            _logger.LogWarning("Admin {AdminId} ({AdminName}) attempted to lock their own account", adminId, adminName);
            return Json(new { success = false, message = "Bạn không thể khóa chính tài khoản của mình. Vui lòng nhờ quản trị viên khác thực hiện." });
        }

        var wasLocked = await _userManager.IsLockedOutAsync(user);
        IdentityResult lockoutResult;

        if (isLocked)
        {
            // Khóa tài khoản
            user.LockoutEnabled = true;
            lockoutResult = await _userManager.SetLockoutEndDateAsync(user, DateTimeOffset.UtcNow.AddYears(100));
            if (lockoutResult.Succeeded)
            {
                // Thiết lập AccessFailedCount để đảm bảo Identity không cho đăng nhập
                await _userManager.AccessFailedAsync(user);
            }
        }
        else
        {
            // Mở khóa tài khoản
            lockoutResult = await _userManager.SetLockoutEndDateAsync(user, null);
            if (lockoutResult.Succeeded)
            {
                await _userManager.ResetAccessFailedCountAsync(user);
            }
        }

        if (!lockoutResult.Succeeded)
        {
            var errors = string.Join(", ", lockoutResult.Errors.Select(e => e.Description));
            _logger.LogError("Failed to toggle lockout for user {UserId}. Errors: {Errors}", user.Id, errors);
            return Json(new { success = false, message = "Không thể cập nhật trạng thái khóa tài khoản: " + errors });
        }

        _logger.LogWarning("User lockout toggled - UserId: {UserId}, Email: {Email}, IsLocked: {IsLocked} (was: {WasLocked}), ActionBy: {AdminId} ({AdminName})",
            user.Id, user.Email, isLocked, wasLocked, adminId, adminName);

        return Json(new { success = true, message = isLocked ? "Đã khóa tài khoản" : "Đã mở khóa tài khoản" });
    }
    catch (Exception ex)
    {
        _logger.LogError(ex, "Error toggling user lockout for user {UserId}", id);
        return Json(new { success = false, message = "Có lỗi xảy ra" });
    }
}
```

**Giải thích chi tiết:**

1. **Khóa tài khoản (`isLocked = true`):**
   ```
   user.LockoutEnabled = true;
   lockoutResult = await _userManager.SetLockoutEndDateAsync(user, DateTimeOffset.UtcNow.AddYears(100));
   // LockoutEnd = 2124-07-15 (khóa đến năm 2099 - vĩnh viễn)
   
   await _userManager.AccessFailedAsync(user);
   // AccessFailedCount = 5 (đảm bảo Identity không cho đăng nhập)
   ```

2. **Mở khóa tài khoản (`isLocked = false`):**
   ```
   lockoutResult = await _userManager.SetLockoutEndDateAsync(user, null);
   // LockoutEnd = null (mở khóa)
   
   await _userManager.ResetAccessFailedCountAsync(user);
   // AccessFailedCount = 0 (reset số lần thất bại)
   ```

3. **Bảo vệ: Không cho phép admin khóa chính mình:**
   - Nếu `user.Id == adminId && isLocked` → Trả về lỗi
   - Bảo mật: Tránh admin vô tình khóa chính mình

4. **Database trông như thế nào?**

```
TRƯỚC khi khóa tài khoản:
Bảng AspNetUsers:
┌─────────────┬──────────────────────┬──────────┬──────────────────────────┐
│ Id          │ Email               │ IsDeleted│ LockoutEnd               │
├─────────────┼──────────────────────┼──────────┼──────────────────────────┤
│ user-1      │ user@gmail.com      │ false    │ null                     │
└─────────────┴──────────────────────┴──────────┴──────────────────────────┘

SAU khi khóa tài khoản:
Bảng AspNetUsers:
┌─────────────┬──────────────────────┬──────────┬──────────────────────────┐
│ Id          │ Email               │ IsDeleted│ LockoutEnd               │
├─────────────┼──────────────────────┼──────────┼──────────────────────────┤
│ user-1      │ user@gmail.com      │ false    │ 2124-07-15 14:30:00      │
└─────────────┴──────────────────────┴──────────┴──────────────────────────┘

Lưu ý:
- IsDeleted = false → User vẫn hiển thị trong danh sách
- LockoutEnd = 2124-07-15 → User không thể đăng nhập
- Có thể mở khóa → User đăng nhập lại được
```

---

## 🔄 So Sánh: Xóa Mềm vs Xóa Cứng vs Khóa Tài Khoản

### Giống nhau:

| Điểm | Xóa Mềm | Xóa Cứng | Khóa Tài Khoản |
|------|---------|----------|----------------|
| User không thể đăng nhập | ✅ | ✅ | ✅ |
| Có thể khôi phục | ✅ | ❌ | ✅ (mở khóa) |

### Khác nhau:

| Điểm | Xóa Mềm | Xóa Cứng | Khóa Tài Khoản |
|------|---------|----------|----------------|
| **IsDeleted** | `true` | N/A (đã xóa) | `false` |
| **Hiển thị trong danh sách** | ❌ | ❌ | ✅ |
| **Dữ liệu trong database** | ✅ (còn) | ❌ (đã xóa) | ✅ (còn) |
| **Có thể khôi phục** | ✅ | ❌ | ✅ (mở khóa) |
| **Khi nào dùng** | Xóa tạm thời | Xóa vĩnh viễn | Khóa tạm thời/vĩnh viễn |

### Ví dụ minh họa:

**Xóa mềm:**
```
1. Admin xóa user → IsDeleted = true
2. User không hiển thị trong danh sách
3. User không thể đăng nhập
4. Dữ liệu vẫn còn trong database
5. Admin có thể khôi phục → IsDeleted = false
```

**Xóa cứng:**
```
1. Admin xóa vĩnh viễn user từ thùng rác
2. User bị xóa khỏi database
3. User không thể đăng nhập
4. Dữ liệu mất vĩnh viễn
5. Không thể khôi phục
```

**Khóa tài khoản:**
```
1. Admin khóa user → LockoutEnd = 2124-07-15
2. User vẫn hiển thị trong danh sách
3. User không thể đăng nhập
4. Dữ liệu vẫn còn trong database
5. Admin có thể mở khóa → LockoutEnd = null
```

---

## 📊 Sơ Đồ Luồng Hoàn Chỉnh

### Sơ đồ xóa mềm:

```
┌─────────────────────────────────────────────────────────────┐
│ 1. Admin xóa user                                           │
│    UserId: "user-1"                                         │
│    Action: Delete                                           │
└────────────────────┬────────────────────────────────────────┘
                     │
                     ▼
┌─────────────────────────────────────────────────────────────┐
│ 2. Kiểm tra user có tồn tại và chưa bị xóa                  │
│    ├─ Không tồn tại → ❌ Lỗi                                 │
│    ├─ Đã bị xóa → ❌ Lỗi "Đã bị xóa trước đó"              │
│    └─ Tồn tại và chưa bị xóa → Tiếp tục                      │
└────────────────────┬────────────────────────────────────────┘
                     │
                     ▼
┌─────────────────────────────────────────────────────────────┐
│ 3. Kiểm tra admin có xóa chính mình không                    │
│    ├─ Có → ❌ Lỗi "Không thể xóa chính mình"                 │
│    └─ Không → Tiếp tục                                       │
└────────────────────┬────────────────────────────────────────┘
                     │
                     ▼
┌─────────────────────────────────────────────────────────────┐
│ 4. Soft delete                                               │
│    - IsDeleted = true                                        │
│    - UpdatedAt = DateTime.Now                                │
│    - LockoutEnd = DateTimeOffset.UtcNow.AddYears(100)        │
│    - AccessFailedCount = 5                                   │
└────────────────────┬────────────────────────────────────────┘
                     │
                     ▼
┌─────────────────────────────────────────────────────────────┐
│ 5. Lưu vào database                                          │
│    - User không hiển thị trong danh sách                     │
│    - User không thể đăng nhập                                │
│    - Dữ liệu vẫn còn trong database                          │
└─────────────────────────────────────────────────────────────┘
```

### Sơ đồ khôi phục:

```
┌─────────────────────────────────────────────────────────────┐
│ 1. Admin khôi phục user từ thùng rác                        │
│    UserId: "user-1"                                         │
│    Action: Restore                                           │
└────────────────────┬────────────────────────────────────────┘
                     │
                     ▼
┌─────────────────────────────────────────────────────────────┐
│ 2. Tìm user đã bị xóa mềm                                    │
│    - Sử dụng IgnoreQueryFilters() để tìm cả user đã bị xóa   │
│    - WHERE Id = 'user-1' AND IsDeleted = true               │
└────────────────────┬────────────────────────────────────────┘
                     │
                     ▼
┌─────────────────────────────────────────────────────────────┐
│ 3. Khôi phục user                                            │
│    - IsDeleted = false                                       │
│    - LockoutEnd = null                                       │
│    - AccessFailedCount = 0                                   │
│    - UpdatedAt = DateTime.Now                                │
└────────────────────┬────────────────────────────────────────┘
                     │
                     ▼
┌─────────────────────────────────────────────────────────────┐
│ 4. Lưu vào database                                          │
│    - User hiển thị lại trong danh sách                       │
│    - User có thể đăng nhập lại                               │
│    - Dữ liệu được khôi phục hoàn toàn                        │
└─────────────────────────────────────────────────────────────┘
```

### Sơ đồ xóa cứng:

```
┌─────────────────────────────────────────────────────────────┐
│ 1. Admin xóa vĩnh viễn user từ thùng rác                    │
│    UserId: "user-1"                                         │
│    Action: DeletePermanently                                 │
└────────────────────┬────────────────────────────────────────┘
                     │
                     ▼
┌─────────────────────────────────────────────────────────────┐
│ 2. Tìm user đã bị xóa mềm                                    │
│    - Sử dụng IgnoreQueryFilters()                           │
│    - WHERE Id = 'user-1' AND IsDeleted = true               │
└────────────────────┬────────────────────────────────────────┘
                     │
                     ▼
┌─────────────────────────────────────────────────────────────┐
│ 3. Kiểm tra admin có xóa chính mình không                    │
│    ├─ Có → ❌ Lỗi "Không thể xóa chính mình"                 │
│    └─ Không → Tiếp tục                                       │
└────────────────────┬────────────────────────────────────────┘
                     │
                     ▼
┌─────────────────────────────────────────────────────────────┐
│ 4. Kiểm tra user có đơn hàng không                           │
│    ├─ Có đơn hàng → Ẩn danh thay vì xóa                     │
│    │  - Email → "deleted_abc12345@anonymized.local"         │
│    │  - FullName → "[ĐÃ ẨN DANH]"                            │
│    │  - IsDeleted = true (giữ để không hiển thị)            │
│    │  - Giữ lịch sử đơn hàng                                 │
│    │                                                         │
│    └─ Chưa có đơn hàng → Xóa vĩnh viễn                       │
│       - DeleteAsync(user)                                    │
│       - Xóa khỏi database                                    │
└─────────────────────────────────────────────────────────────┘
```

### Sơ đồ khóa/mở khóa tài khoản:

```
┌─────────────────────────────────────────────────────────────┐
│ 1. Admin khóa/mở khóa user                                   │
│    UserId: "user-1"                                         │
│    Action: ToggleLockout(isLocked: true/false)              │
└────────────────────┬────────────────────────────────────────┘
                     │
                     ▼
┌─────────────────────────────────────────────────────────────┐
│ 2. Kiểm tra user có tồn tại và chưa bị xóa                  │
│    ├─ Không tồn tại hoặc đã bị xóa → ❌ Lỗi                  │
│    └─ Tồn tại và chưa bị xóa → Tiếp tục                     │
└────────────────────┬────────────────────────────────────────┘
                     │
                     ▼
┌─────────────────────────────────────────────────────────────┐
│ 3. Kiểm tra admin có khóa chính mình không                   │
│    ├─ Có (isLocked = true) → ❌ Lỗi "Không thể khóa chính mình"│
│    └─ Không → Tiếp tục                                       │
└────────────────────┬────────────────────────────────────────┘
                     │
                     ▼
┌─────────────────────────────────────────────────────────────┐
│ 4. Khóa hoặc mở khóa tài khoản                               │
│    ├─ isLocked = true → Khóa                                 │
│    │  - LockoutEnd = DateTimeOffset.UtcNow.AddYears(100)    │
│    │  - AccessFailedCount = 5                                │
│    │                                                         │
│    └─ isLocked = false → Mở khóa                             │
│       - LockoutEnd = null                                    │
│       - AccessFailedCount = 0                                │
└────────────────────┬────────────────────────────────────────┘
                     │
                     ▼
┌─────────────────────────────────────────────────────────────┐
│ 5. Lưu vào database                                          │
│    - User vẫn hiển thị trong danh sách                       │
│    - User không thể đăng nhập (nếu bị khóa)                 │
│    - User có thể đăng nhập (nếu mở khóa)                     │
└─────────────────────────────────────────────────────────────┘
```

---

## 🔐 Bảo Mật và Lưu Ý Quan Trọng

### 1. Không cho phép admin xóa/khóa chính mình

**Tại sao?**
- Bảo mật: Tránh admin vô tình xóa/khóa chính mình
- Nếu admin xóa/khóa chính mình → Không thể đăng nhập → Cần admin khác giải quyết

**Code:**
```csharp
// UsersController.cs (dòng 569-573)
if (user.Id == adminId)
{
    return Json(new { success = false, message = "Bạn không thể xóa chính tài khoản của mình. Vui lòng nhờ quản trị viên khác thực hiện." });
}
```

**Ví dụ:**
```
❌ Admin xóa chính mình:
- Admin xóa tài khoản của mình
- Admin không thể đăng nhập
- Cần admin khác khôi phục

✅ Không cho phép:
- Hệ thống từ chối: "Bạn không thể xóa chính mình"
- Admin vẫn có thể đăng nhập
```

### 2. User có đơn hàng → Ẩn danh thay vì xóa vĩnh viễn

**Tại sao?**
- Giữ lịch sử đơn hàng → Phục vụ tra soát
- Bảo vệ quyền riêng tư → Ẩn danh thông tin
- Tuân thủ quy định → Không xóa dữ liệu liên quan đến giao dịch

**Code:**
```csharp
// TrashController.cs (dòng 780-800)
var hasOrders = await _context.Orders
    .IgnoreQueryFilters()
    .AnyAsync(o => o.UserId == user.Id);

if (hasOrders)
{
    // User có đơn hàng → Ẩn danh thay vì xóa vĩnh viễn
    AnonymizeUser(user);
    await _context.SaveChangesAsync();
    
    return Json(new
    {
        success = true,
        message = "Người dùng đã có đơn hàng nên được ẩn danh thay vì xóa vĩnh viễn."
    });
}
```

**Ví dụ:**
```
User có đơn hàng:
- Không thể xóa vĩnh viễn (mất lịch sử đơn hàng)
- Ẩn danh thông tin:
  - Email: "deleted_abc12345@anonymized.local"
  - FullName: "[ĐÃ ẨN DANH]"
  - PhoneNumber: null
- Giữ lịch sử đơn hàng → Phục vụ tra soát
```

### 3. Xóa mềm + Khóa tài khoản

**Tại sao?**
- Xóa mềm (`IsDeleted = true`) → User không hiển thị trong danh sách
- Khóa tài khoản (`LockoutEnd`) → Đảm bảo user không thể đăng nhập
- Bảo mật: Kép lớp bảo vệ

**Code:**
```csharp
// UsersController.cs (dòng 575-581)
// Soft delete: đánh dấu IsDeleted và cập nhật UpdatedAt
user.IsDeleted = true;
user.UpdatedAt = DateTime.Now;

// Cũng vô hiệu hóa tài khoản (lockout) để đảm bảo không thể đăng nhập
user.LockoutEnd = DateTimeOffset.UtcNow.AddYears(100);
user.AccessFailedCount = 5;
```

### 4. IgnoreQueryFilters() để tìm user đã bị xóa

**Tại sao?**
- Global query filter thường lọc `IsDeleted = false`
- `IgnoreQueryFilters()` → Bỏ qua filter → Tìm cả user đã bị xóa

**Code:**
```csharp
// TrashController.cs (dòng 720-722)
var user = await _context.Users
    .IgnoreQueryFilters()
    .FirstOrDefaultAsync(u => u.Id == id && u.IsDeleted);
```

**Ví dụ:**
```
Không có IgnoreQueryFilters():
- Query: SELECT * FROM AspNetUsers WHERE Id = 'user-1'
- Global filter: AND IsDeleted = false
- Kết quả: Không tìm thấy (vì IsDeleted = true)

Có IgnoreQueryFilters():
- Query: SELECT * FROM AspNetUsers WHERE Id = 'user-1' AND IsDeleted = true
- Bỏ qua global filter
- Kết quả: Tìm thấy user đã bị xóa
```

### 5. Khôi phục user → Mở khóa tài khoản

**Tại sao?**
- Khôi phục user → `IsDeleted = false`
- Mở khóa tài khoản → `LockoutEnd = null`
- Reset số lần thất bại → `AccessFailedCount = 0`
- User có thể đăng nhập lại

**Code:**
```csharp
// TrashController.cs (dòng 729-732)
user.IsDeleted = false;
user.LockoutEnd = null;  // Mở khóa tài khoản
user.AccessFailedCount = 0;  // Reset số lần thất bại
user.UpdatedAt = DateTime.Now;
```

---

## ❓ Câu Hỏi Thường Gặp (FAQ)

### Q1: Xóa mềm và xóa cứng khác nhau như thế nào?

**A:** Khác nhau về việc xóa dữ liệu:
- **Xóa mềm:** Đánh dấu `IsDeleted = true` → Dữ liệu vẫn còn trong database → Có thể khôi phục
- **Xóa cứng:** Xóa vĩnh viễn khỏi database → Dữ liệu mất vĩnh viễn → Không thể khôi phục

**Ví dụ:**
```
Xóa mềm:
- IsDeleted = true
- Dữ liệu vẫn còn trong database
- Có thể khôi phục → IsDeleted = false

Xóa cứng:
- DELETE FROM AspNetUsers WHERE Id = 'user-1'
- Dữ liệu mất vĩnh viễn
- Không thể khôi phục
```

### Q2: Tại sao vừa xóa mềm vừa khóa tài khoản?

**A:** Vì bảo mật kép lớp:
- Xóa mềm (`IsDeleted = true`) → User không hiển thị trong danh sách
- Khóa tài khoản (`LockoutEnd`) → Đảm bảo user không thể đăng nhập
- Bảo mật: Kép lớp bảo vệ

**Ví dụ:**
```
Chỉ xóa mềm:
- IsDeleted = true → User không hiển thị
- LockoutEnd = null → User vẫn có thể đăng nhập (nếu biết cách)

Vừa xóa mềm vừa khóa:
- IsDeleted = true → User không hiển thị
- LockoutEnd = 2124-07-15 → User không thể đăng nhập
- Bảo mật tốt hơn ✅
```

### Q3: Tại sao user có đơn hàng không thể xóa vĩnh viễn?

**A:** Vì giữ lịch sử đơn hàng:
- User có đơn hàng → Cần giữ lịch sử đơn hàng (tra soát, báo cáo, v.v.)
- Xóa vĩnh viễn → Mất lịch sử đơn hàng
- Ẩn danh → Bảo vệ quyền riêng tư + Giữ lịch sử đơn hàng

**Ví dụ:**
```
User có đơn hàng:
- Không thể xóa vĩnh viễn (mất lịch sử đơn hàng)
- Ẩn danh thông tin:
  - Email: "deleted_abc12345@anonymized.local"
  - FullName: "[ĐÃ ẨN DANH]"
- Giữ lịch sử đơn hàng → Phục vụ tra soát
```

### Q4: Ẩn danh (Anonymize) là gì?

**A:** Thay đổi thông tin user thành dữ liệu ẩn danh:
- Email → `deleted_abc12345@anonymized.local`
- FullName → `[ĐÃ ẨN DANH]`
- PhoneNumber → `null`
- Giữ `IsDeleted = true` → Không hiển thị trong danh sách
- Dùng khi user có đơn hàng (giữ lịch sử đơn hàng)

**Ví dụ:**
```
TRƯỚC khi ẩn danh:
- Email: "user@gmail.com"
- FullName: "Nguyễn Văn A"
- PhoneNumber: "0912345678"

SAU khi ẩn danh:
- Email: "deleted_abc12345@anonymized.local"
- FullName: "[ĐÃ ẨN DANH]"
- PhoneNumber: null
```

### Q5: Khóa tài khoản và xóa mềm khác nhau như thế nào?

**A:** Khác nhau về hiển thị:
- **Khóa tài khoản:** `IsDeleted = false` → User vẫn hiển thị trong danh sách, không thể đăng nhập
- **Xóa mềm:** `IsDeleted = true` → User không hiển thị trong danh sách, không thể đăng nhập

**Ví dụ:**
```
Khóa tài khoản:
- IsDeleted = false → User hiển thị trong danh sách
- LockoutEnd = 2124-07-15 → User không thể đăng nhập
- Có thể mở khóa → User đăng nhập lại được

Xóa mềm:
- IsDeleted = true → User không hiển thị trong danh sách
- LockoutEnd = 2124-07-15 → User không thể đăng nhập
- Có thể khôi phục → User hiển thị lại và đăng nhập được
```

---

## 🎯 Tóm Tắt Cho Người Mới Bắt Đầu

### Xóa mềm, xóa cứng và khóa tài khoản là gì?

**Xóa mềm = Đánh dấu đã bị xóa nhưng vẫn giữ dữ liệu:**
- `IsDeleted = true` → User không hiển thị trong danh sách
- Dữ liệu vẫn còn trong database → Có thể khôi phục

**Xóa cứng = Xóa vĩnh viễn khỏi database:**
- Xóa record khỏi database
- Không thể khôi phục
- Chỉ dùng khi user chưa có đơn hàng

**Khóa tài khoản = Vô hiệu hóa tài khoản tạm thời/vĩnh viễn:**
- `LockoutEnd` = thời điểm trong tương lai → User không thể đăng nhập
- Có thể mở khóa → User đăng nhập lại được

### Cách hoạt động:

```
Xóa mềm:
1. Admin xóa user → IsDeleted = true
2. User không hiển thị trong danh sách
3. User không thể đăng nhập
4. Admin có thể khôi phục → IsDeleted = false

Xóa cứng:
1. Admin xóa vĩnh viễn user từ thùng rác
2. Kiểm tra user có đơn hàng?
   ├─ Có → Ẩn danh thay vì xóa
   └─ Không → Xóa vĩnh viễn khỏi database

Khóa tài khoản:
1. Admin khóa user → LockoutEnd = 2124-07-15
2. User vẫn hiển thị trong danh sách
3. User không thể đăng nhập
4. Admin có thể mở khóa → LockoutEnd = null
```

### Ví dụ thực tế:

**Giống như đưa file vào thùng rác:**
- Xóa mềm = Đưa vào thùng rác (có thể khôi phục)
- Xóa cứng = Xóa vĩnh viễn (không thể khôi phục)
- Khóa tài khoản = Khóa file (không thể mở, nhưng vẫn còn)

**Trong website:**
- Xóa mềm = Đánh dấu `IsDeleted = true` (có thể khôi phục)
- Xóa cứng = Xóa khỏi database (không thể khôi phục)
- Khóa tài khoản = Đặt `LockoutEnd` (có thể mở khóa)

---

## Kết luận

**Xóa mềm, xóa cứng và khóa tài khoản là gì?**
- **Xóa mềm:** Đánh dấu `IsDeleted = true` → Có thể khôi phục
- **Xóa cứng:** Xóa vĩnh viễn khỏi database → Không thể khôi phục
- **Khóa tài khoản:** Đặt `LockoutEnd` → Có thể mở khóa

**Tại sao cần các chức năng này?**
- **Xóa mềm:** Xóa tạm thời, có thể khôi phục nếu nhầm
- **Xóa cứng:** Xóa vĩnh viễn khi chắc chắn không cần
- **Khóa tài khoản:** Vô hiệu hóa tạm thời, có thể mở khóa

**Lưu ý quan trọng:**
- Không cho phép admin xóa/khóa chính mình (bảo mật)
- User có đơn hàng → Ẩn danh thay vì xóa vĩnh viễn (giữ lịch sử)
- Xóa mềm + Khóa tài khoản (bảo mật kép lớp)
- IgnoreQueryFilters() để tìm user đã bị xóa
- Khôi phục user → Mở khóa tài khoản

