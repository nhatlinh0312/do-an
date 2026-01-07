using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using WebApplication1.Areas.Admin.ViewModels;
using WebApplication1.Constants;
using WebApplication1.Data;
using WebApplication1.Helpers;
using WebApplication1.Helpers.Filters;
using WebApplication1.Models.Entities;
using WebApplication1.Services.Interfaces;

namespace WebApplication1.Areas.Admin.Controllers
{
    /// <summary>
    /// Quản lý người dùng (Customer, Admin/Staff).
    /// </summary>
    [Area("Admin")]
    [AdminAuthorization]
    [Authorize(Roles = "Admin")]
    public class UsersController : Controller
    {

        private readonly ApplicationDbContext _context;
        private readonly UserManager<User> _userManager;
        private readonly IEmailService _emailService;
        private readonly ILogger<UsersController> _logger;

        public UsersController(
            ApplicationDbContext context, 
            UserManager<User> userManager,
            IEmailService emailService,
            ILogger<UsersController> logger)
        {
            _context = context;
            _userManager = userManager;
            _emailService = emailService;
            _logger = logger;
        }

        /// Hiển thị danh sách khách hàng (chỉ role Customer) với phân trang và tìm kiếm.
        public async Task<IActionResult> Index(int page = 1, string search = "")
        {
            var pageSize = AppConstants.DefaultPageSize;

            var customerRoleId = await _context.Roles
                .Where(r => r.Name == "Customer")
                .Select(r => r.Id)
                .FirstOrDefaultAsync();

            var query = from u in _context.Users
                        join ur in _context.UserRoles on u.Id equals ur.UserId
                        where ur.RoleId == customerRoleId 
                            && !u.IsDeleted 
                            && u.EmailConfirmed == true
                            && (u.Email == null || !u.Email.Contains("@anonymized.local"))
                        select u;

            if (!string.IsNullOrEmpty(search))
            {
                query = query.Where(u => (u.Email != null && u.Email.Contains(search)) || (u.FullName != null && u.FullName.Contains(search)));
            }

            var totalUsers = await query.CountAsync();
            var totalPages = (int)Math.Ceiling((double)totalUsers / pageSize);

            var users = await query
                .OrderByDescending(u => u.CreatedAt)
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .ToListAsync();

            var userIds = users.Select(u => u.Id).ToList();

            var twoFactorMap = await _context.UserTwoFactors
                .AsNoTracking()
                .Where(tf => userIds.Contains(tf.UserId))
                .ToDictionaryAsync(tf => tf.UserId, tf => tf);

            var since = DateTime.UtcNow.AddHours(-24);
            var failedLoginCounts = await _context.LoginAttempts
                .AsNoTracking()
                .Where(a => a.UserId != null && userIds.Contains(a.UserId) && !a.IsSuccessful && a.AttemptAt >= since)
                .GroupBy(a => a.UserId)
                .Select(g => new { UserId = g.Key, Count = g.Count() })
                .ToDictionaryAsync(x => x.UserId!, x => x.Count);

            var userViewModels = new List<UserViewModel>();

            foreach (var user in users)
            {
                twoFactorMap.TryGetValue(user.Id, out var twoFactor);
                failedLoginCounts.TryGetValue(user.Id, out var failedCount);

                userViewModels.Add(new UserViewModel
                {
                    Id = user.Id,
                    Email = user.Email ?? string.Empty,
                    FullName = user.FullName ?? string.Empty,
                    PhoneNumber = user.PhoneNumber ?? string.Empty,
                    Role = "Customer",
                    IsBlocked = user.LockoutEnd != null && user.LockoutEnd > DateTimeOffset.UtcNow,
                    CreatedAt = user.CreatedAt,
                    LastLoginAt = user.LastLoginAt,
                    TwoFactorEnabled = twoFactor?.IsEnabled ?? false,
                    TwoFactorMethod = twoFactor?.Method ?? "Chưa bật",
                    LastPasswordChangedAt = user.LastPasswordChangedAt,
                    FailedLoginCountLast24h = failedCount
                });
            }

            var viewModel = new UserListViewModel
            {
                Users = userViewModels,
                CurrentPage = page,
                TotalPages = totalPages,
                TotalCount = totalUsers,
                PageSize = pageSize,
                SearchTerm = search
            };

            ViewBag.CurrentUserId = _userManager.GetUserId(User);
            return View(viewModel);
        }

        /// Hiển thị danh sách quản trị viên và nhân viên (role Admin và Staff) với phân trang và tìm kiếm.
        public async Task<IActionResult> Administrators(int page = 1, string search = "")
        {
            const int pageSize = 10;

            // Lấy ID của các role Admin và Staff để filter users
            var adminStaffRoleIds = await _context.Roles
                .Where(r => r.Name == "Admin" || r.Name == "Staff")
                .Select(r => r.Id)
                .ToListAsync();

            // Xây dựng query để lấy chỉ users có role Admin hoặc Staff
            // Lọc bỏ: users đã bị xóa (IsDeleted), chưa xác nhận email, và đã bị anonymize
            var query = from u in _context.Users
                        join ur in _context.UserRoles on u.Id equals ur.UserId
                        where adminStaffRoleIds.Contains(ur.RoleId) 
                            && !u.IsDeleted 
                            && u.EmailConfirmed == true
                            && (u.Email == null || !u.Email.Contains("@anonymized.local"))
                        select u;

            // Áp dụng filter tìm kiếm (nếu có)
            // Tìm kiếm theo email hoặc tên đầy đủ
            if (!string.IsNullOrEmpty(search))
            {
                query = query.Where(u => (u.Email != null && u.Email.Contains(search)) || (u.FullName != null && u.FullName.Contains(search)));
            }

            // Tính toán phân trang
            var totalUsers = await query.CountAsync();
            var totalPages = (int)Math.Ceiling((double)totalUsers / pageSize);

            // Lấy danh sách users cho trang hiện tại (sắp xếp theo ngày tạo mới nhất)
            var users = await query
                .OrderByDescending(u => u.CreatedAt)
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .ToListAsync();

            var userIds = users.Select(u => u.Id).ToList();

            // Lấy thông tin 2FA cho tất cả users trong danh sách
            var twoFactorMap = await _context.UserTwoFactors
                .AsNoTracking()
                .Where(tf => userIds.Contains(tf.UserId))
                .ToDictionaryAsync(tf => tf.UserId, tf => tf);

            //  Đếm số lần đăng nhập thất bại trong 24 giờ gần nhất cho từng user
            var since = DateTime.UtcNow.AddHours(-24);
            var failedLoginCounts = await _context.LoginAttempts
                .AsNoTracking()
                .Where(a => a.UserId != null && userIds.Contains(a.UserId) && !a.IsSuccessful && a.AttemptAt >= since)
                .GroupBy(a => a.UserId)
                .Select(g => new { UserId = g.Key, Count = g.Count() })
                .ToDictionaryAsync(x => x.UserId!, x => x.Count);

            // Xây dựng danh sách UserViewModel để hiển thị
            var userViewModels = new List<UserViewModel>();

            foreach (var user in users)
            {
                // Lấy vai trò của user từ database (một user có thể có nhiều role, lấy role đầu tiên)
                var userRoles = await (from ur in _context.UserRoles
                                       join r in _context.Roles on ur.RoleId equals r.Id
                                       where ur.UserId == user.Id
                                       select r.Name).ToListAsync();

                var userRole = userRoles.FirstOrDefault() ?? "Customer";

                // Lấy thông tin 2FA và failed login count (nếu có)
                twoFactorMap.TryGetValue(user.Id, out var twoFactor);
                failedLoginCounts.TryGetValue(user.Id, out var failedCount);

                userViewModels.Add(new UserViewModel
                {
                    Id = user.Id,
                    Email = user.Email ?? string.Empty,
                    FullName = user.FullName ?? string.Empty,
                    PhoneNumber = user.PhoneNumber ?? string.Empty,
                    Role = userRole,
                    IsBlocked = user.LockoutEnd != null && user.LockoutEnd > DateTimeOffset.UtcNow, // Kiểm tra tài khoản có bị khóa không
                    CreatedAt = user.CreatedAt,
                    LastLoginAt = user.LastLoginAt,
                    TwoFactorEnabled = twoFactor?.IsEnabled ?? false,
                    TwoFactorMethod = twoFactor?.Method ?? "Chưa bật",
                    LastPasswordChangedAt = user.LastPasswordChangedAt,
                    FailedLoginCountLast24h = failedCount
                });
            }

            // Tạo ViewModel với thông tin phân trang
            var viewModel = new UserListViewModel
            {
                Users = userViewModels,
                CurrentPage = page,
                TotalPages = totalPages,
                TotalCount = totalUsers,
                PageSize = pageSize,
                SearchTerm = search
            };

            // Lưu ID của admin hiện tại vào ViewBag để kiểm tra trong View
            ViewBag.CurrentUserId = _userManager.GetUserId(User);
            return View(viewModel);
        }

        /// Hiển thị chi tiết thông tin của một người dùng.
        public async Task<IActionResult> Details(string? id)
        {
            if (id == null)
            {
                return NotFound();
            }

            var user = await _context.Users.FindAsync(id);
            
            if (user == null || user.IsDeleted || !user.EmailConfirmed)
            {
                return NotFound();
            }

            var userRoles = await (from ur in _context.UserRoles
                                   join r in _context.Roles on ur.RoleId equals r.Id
                                   where ur.UserId == user.Id
                                   select r.Name).ToListAsync();

            var userRole = userRoles.FirstOrDefault() ?? "Customer";

            var userViewModel = new UserViewModel
            {
                Id = user.Id,
                Email = user.Email ?? string.Empty,
                FullName = user.FullName ?? string.Empty,
                PhoneNumber = user.PhoneNumber ?? string.Empty,
                Role = userRole,
                IsBlocked = user.LockoutEnd != null && user.LockoutEnd > DateTimeOffset.UtcNow,
                CreatedAt = user.CreatedAt,
                LastLoginAt = user.LastLoginAt
            };

            return View(userViewModel);
        }

        /// Hiển thị form tạo người dùng mới (GET request).

        public IActionResult Create()
        {
            return View();
        }

        /// Tạo user mới với mật khẩu ngẫu nhiên và gửi email.
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(UserViewModel userViewModel)
        {
            if (!ModelState.IsValid)
            {
                var errors = ModelState.Values
                    .SelectMany(v => v.Errors)
                    .Select(e => e.ErrorMessage)
                    .ToList();
                return Json(new { success = false, message = "Vui lòng kiểm tra lại thông tin", errors });
            }

            userViewModel.Email = InputValidationHelper.SanitizeInput(userViewModel.Email, 254);
            userViewModel.FullName = InputValidationHelper.SanitizeInput(userViewModel.FullName, 100);
            userViewModel.PhoneNumber = string.IsNullOrWhiteSpace(userViewModel.PhoneNumber) 
                ? null 
                : InputValidationHelper.SanitizeInput(userViewModel.PhoneNumber, 20);

            var emailValidation = InputValidationHelper.ValidateEmail(userViewModel.Email);
            if (!emailValidation.isValid)
            {
                return Json(new { success = false, message = emailValidation.errorMessage });
            }

            if (!string.IsNullOrWhiteSpace(userViewModel.PhoneNumber))
            {
                var phoneValidation = InputValidationHelper.ValidateVietnamesePhoneNumber(userViewModel.PhoneNumber);
                if (!phoneValidation.isValid)
                {
                    return Json(new { success = false, message = phoneValidation.errorMessage });
                }
            }

            var nameValidation = InputValidationHelper.ValidateName(userViewModel.FullName);
            if (!nameValidation.isValid)
            {
                return Json(new { success = false, message = nameValidation.errorMessage });
            }

            var existingUser = await _userManager.FindByEmailAsync(userViewModel.Email);
            if (existingUser != null)
            {
                return Json(new { success = false, message = "Email đã tồn tại trong hệ thống" });
            }

            var user = new User
            {
                Id = Guid.NewGuid().ToString(),
                Email = userViewModel.Email,
                FullName = userViewModel.FullName,
                PhoneNumber = userViewModel.PhoneNumber,
                CreatedAt = DateTime.Now,
                EmailConfirmed = true,
                UserName = userViewModel.Email,
                LockoutEnabled = true,
                MustChangePassword = true
            };

            if (userViewModel.IsBlocked)
            {
                user.LockoutEnd = DateTimeOffset.UtcNow.AddYears(100);
            }

            var tempPassword = PasswordGenerator.GenerateRandomPassword(12, includeSpecialChars: true);
            
            var result = await _userManager.CreateAsync(user, tempPassword);

            if (result.Succeeded)
            {
                var roleResult = await _userManager.AddToRoleAsync(user, userViewModel.Role);
                if (!roleResult.Succeeded)
                {
                    await _userManager.DeleteAsync(user);
                    var roleErrors = roleResult.Errors.Select(e => e.Description).ToList();
                    return Json(new { success = false, message = "Không thể gán vai trò cho người dùng", errors = roleErrors });
                }

                try
                {
                    var emailSubject = "Tài khoản mới - PickleBall Store";
                    var emailBody = $@"
                        <html>
                        <body style='font-family: Arial, sans-serif;'>
                            <h2>Chào mừng đến với PickleBall Store!</h2>
                            <p>Xin chào <strong>{userViewModel.FullName}</strong>,</p>
                            <p>Tài khoản của bạn đã được tạo thành công với vai trò: <strong>{userViewModel.Role}</strong></p>
                            <p><strong>Thông tin đăng nhập:</strong></p>
                            <ul>
                                <li>Email: {userViewModel.Email}</li>
                                <li>Mật khẩu tạm thời: <strong style='color: #007bff; font-size: 16px;'>{tempPassword}</strong></li>
                            </ul>
                            <p style='color: #dc3545;'><strong>⚠️ Lưu ý quan trọng:</strong> Vui lòng đổi mật khẩu ngay sau khi đăng nhập lần đầu để bảo mật tài khoản của bạn.</p>
                            <p>Trân trọng,<br/>Đội ngũ PickleBall Store</p>
                        </body>
                        </html>";

                    await _emailService.SendEmailAsync(userViewModel.Email, emailSubject, emailBody);
                    _logger.LogInformation("Đã gửi email mật khẩu tạm thời cho user {UserId} - {Email}", user.Id, userViewModel.Email);
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Lỗi khi gửi email mật khẩu tạm thời cho user {UserId} - {Email}", user.Id, userViewModel.Email);
                    return Json(new { 
                        success = true, 
                        message = "Tạo người dùng thành công! Tuy nhiên, không thể gửi email mật khẩu. Vui lòng liên hệ quản trị viên.",
                        warning = true
                    });
                }

                return Json(new { success = true, message = "Tạo người dùng thành công! Mật khẩu tạm thời đã được gửi qua email." });
            }

            var createErrors = result.Errors.Select(e => e.Description).ToList();
            return Json(new { success = false, message = "Không thể tạo người dùng", errors = createErrors });
        }


        /// Hiển thị form chỉnh sửa thông tin người dùng (GET request).
        public async Task<IActionResult> Edit(string? id)
        {
            // Kiểm tra ID có hợp lệ không
            if (id == null)
            {
                return NotFound();
            }

            // Tìm user theo ID
            var user = await _context.Users.FindAsync(id);
            
            // Kiểm tra user có tồn tại, chưa bị xóa, và đã xác nhận email không
            if (user == null || user.IsDeleted || !user.EmailConfirmed)
            {
                return NotFound();
            }

            // Lấy vai trò của user từ database
            var userRoles = await (from ur in _context.UserRoles
                                   join r in _context.Roles on ur.RoleId equals r.Id
                                   where ur.UserId == user.Id
                                   select r.Name).ToListAsync();

            var userRole = userRoles.FirstOrDefault() ?? "Customer";

            // Tạo UserViewModel để hiển thị trong form
            var userViewModel = new UserViewModel
            {
                Id = user.Id,
                Email = user.Email ?? string.Empty,
                FullName = user.FullName ?? string.Empty,
                PhoneNumber = user.PhoneNumber ?? string.Empty,
                Role = userRole,
                IsBlocked = user.LockoutEnd != null && user.LockoutEnd > DateTimeOffset.UtcNow, // Kiểm tra tài khoản có bị khóa không
                CreatedAt = user.CreatedAt,
                LastLoginAt = user.LastLoginAt
            };

            return View(userViewModel);
        }

        /// Cập nhật thông tin người dùng.
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(string id, UserViewModel userViewModel)
        {
            if (id != userViewModel.Id)
            {
                return NotFound();
            }

            if (ModelState.IsValid)
            {
                try
                {
                    var user = await _context.Users.FindAsync(id);
                    if (user == null || user.IsDeleted || !user.EmailConfirmed)
                    {
                        return NotFound();
                    }

                    var duplicateEmailUser = await _context.Users
                        .FirstOrDefaultAsync(u => u.Email == userViewModel.Email && u.Id != id && !u.IsDeleted);
                    if (duplicateEmailUser != null)
                    {
                        ModelState.AddModelError("Email", "Email đã được sử dụng bởi tài khoản khác.");
                        return View(userViewModel);
                    }

                    userViewModel.Email = InputValidationHelper.SanitizeInput(userViewModel.Email, 254);
                    userViewModel.FullName = InputValidationHelper.SanitizeInput(userViewModel.FullName, 100);
                    userViewModel.PhoneNumber = string.IsNullOrWhiteSpace(userViewModel.PhoneNumber) 
                        ? null 
                        : InputValidationHelper.SanitizeInput(userViewModel.PhoneNumber, 20);

                    var emailValidation = InputValidationHelper.ValidateEmail(userViewModel.Email);
                    if (!emailValidation.isValid)
                    {
                        ModelState.AddModelError("Email", emailValidation.errorMessage ?? "Email không hợp lệ");
                        return View(userViewModel);
                    }

                    if (!string.IsNullOrWhiteSpace(userViewModel.PhoneNumber))
                    {
                        var phoneValidation = InputValidationHelper.ValidateVietnamesePhoneNumber(userViewModel.PhoneNumber);
                        if (!phoneValidation.isValid)
                        {
                            ModelState.AddModelError("PhoneNumber", phoneValidation.errorMessage ?? "Số điện thoại không hợp lệ");
                            return View(userViewModel);
                        }
                    }

                    var nameValidation = InputValidationHelper.ValidateName(userViewModel.FullName);
                    if (!nameValidation.isValid)
                    {
                        ModelState.AddModelError("FullName", nameValidation.errorMessage ?? "Tên không hợp lệ");
                        return View(userViewModel);
                    }

                    var oldEmail = user.Email;
                    var oldFullName = user.FullName;
                    var oldPhoneNumber = user.PhoneNumber;

                    user.Email = userViewModel.Email;
                    user.FullName = userViewModel.FullName;
                    user.PhoneNumber = userViewModel.PhoneNumber;
                    user.UserName = userViewModel.Email;

                    _context.Update(user);
                    await _context.SaveChangesAsync();

                    var adminId = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value ?? "Unknown";
                    var adminName = User.Identity?.Name ?? "Unknown";

                    _logger.LogInformation("Cập nhật user thành công - UserId: {UserId}, Email: {Email} (trước: {OldEmail}), FullName: {FullName} (trước: {OldFullName}), Cập nhật bởi: {AdminId} ({AdminName})", 
                        user.Id, user.Email, oldEmail, user.FullName, oldFullName, adminId, adminName);
                }
                catch (DbUpdateConcurrencyException ex)
                {
                    _logger.LogWarning(ex, "Lỗi concurrency khi cập nhật user {UserId}", userViewModel.Id);
                    if (!await UserExists(userViewModel.Id))
                    {
                        return NotFound();
                    }
                    else
                    {
                        throw;
                    }
                }
                return RedirectToAction(nameof(Index));
            }
            return View(userViewModel);
        }

        /// Xóa người dùng (soft delete).
        [HttpPost, ActionName("Delete")]
        [ValidateAntiForgeryToken]

        public async Task<IActionResult> DeleteConfirmed(string id)
        {
            try
            {
                if (string.IsNullOrEmpty(id))
                {
                    _logger.LogWarning("Nỗ lực xóa user với ID null hoặc rỗng");
                    return Json(new { success = false, message = "ID người dùng không hợp lệ" });
                }

                var user = await _context.Users.FindAsync(id);
                if (user == null)
                {
                    _logger.LogWarning("Nỗ lực xóa user không tồn tại với id {UserId}", id);
                    return Json(new { success = false, message = "Không tìm thấy người dùng" });
                }

                if (user.IsDeleted)
                {
                    _logger.LogWarning("Nỗ lực xóa user đã bị xóa với id {UserId}", id);
                    return Json(new { success = false, message = "Người dùng này đã bị xóa trước đó" });
                }

                var adminId = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value ?? "Unknown";
                var adminName = User.Identity?.Name ?? "Unknown";

                if (user.Id == adminId)
                {
                    _logger.LogWarning("Admin {AdminId} ({AdminName}) cố gắng xóa chính tài khoản của mình", adminId, adminName);
                    return Json(new { success = false, message = "Bạn không thể xóa chính tài khoản của mình. Vui lòng nhờ quản trị viên khác thực hiện." });
                }

                user.IsDeleted = true;
                user.UpdatedAt = DateTime.Now;
                
                user.LockoutEnd = DateTimeOffset.UtcNow.AddYears(100);
                user.AccessFailedCount = 5;

                await _context.SaveChangesAsync();

                _logger.LogWarning("User đã bị soft delete - UserId: {UserId}, Email: {Email}, FullName: {FullName}, Xóa bởi: {AdminId} ({AdminName})", 
                    user.Id, user.Email, user.FullName, adminId, adminName);

                return Json(new { success = true, message = "Đã xóa người dùng thành công" });
            }
            catch (DbUpdateException ex)
            {
                _logger.LogError(ex, "Lỗi database khi xóa user {UserId}", id);
                return Json(new { success = false, message = "Không thể xóa người dùng. Có thể người dùng này đang được sử dụng trong hệ thống (đơn hàng, giỏ hàng, v.v.)" });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Lỗi không mong đợi khi xóa user {UserId}", id);
                return Json(new { success = false, message = "Đã có lỗi xảy ra khi xóa người dùng. Vui lòng thử lại sau." });
            }
        }

        /// Khóa hoặc mở khóa tài khoản người dùng.

        [HttpPost]
        [ValidateAntiForgeryToken]

        public async Task<IActionResult> ToggleLockout(string id, bool isLocked)
        {
            try
            {
                var user = await _userManager.FindByIdAsync(id);
                if (user == null || user.IsDeleted)
                {
                    _logger.LogWarning("Nỗ lực toggle lockout cho user không tồn tại hoặc đã bị xóa với id {UserId}", id);
                    return Json(new { success = false, message = "Không tìm thấy người dùng hoặc người dùng đã bị xóa" });
                }

                var adminId = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value ?? "Unknown";
                var adminName = User.Identity?.Name ?? "Unknown";

                if (user.Id == adminId && isLocked)
                {
                    _logger.LogWarning("Admin {AdminId} ({AdminName}) cố gắng khóa chính tài khoản của mình", adminId, adminName);
                    return Json(new { success = false, message = "Bạn không thể khóa chính tài khoản của mình. Vui lòng nhờ quản trị viên khác thực hiện." });
                }

                var wasLocked = await _userManager.IsLockedOutAsync(user);
                IdentityResult lockoutResult;

                if (isLocked)
                {
                    user.LockoutEnabled = true;
                    lockoutResult = await _userManager.SetLockoutEndDateAsync(user, DateTimeOffset.UtcNow.AddYears(100));
                    if (lockoutResult.Succeeded)
                    {
                        await _userManager.AccessFailedAsync(user);
                    }
                }
                else
                {
                    lockoutResult = await _userManager.SetLockoutEndDateAsync(user, null);
                    if (lockoutResult.Succeeded)
                    {
                        await _userManager.ResetAccessFailedCountAsync(user);
                    }
                }

                if (!lockoutResult.Succeeded)
                {
                    var errors = string.Join(", ", lockoutResult.Errors.Select(e => e.Description));
                    _logger.LogError("Thất bại khi toggle lockout cho user {UserId}. Lỗi: {Errors}", user.Id, errors);
                    return Json(new { success = false, message = "Không thể cập nhật trạng thái khóa tài khoản: " + errors });
                }

                _logger.LogWarning("User lockout đã được toggle - UserId: {UserId}, Email: {Email}, IsLocked: {IsLocked} (trước: {WasLocked}), Thực hiện bởi: {AdminId} ({AdminName})",
                    user.Id, user.Email, isLocked, wasLocked, adminId, adminName);

                return Json(new { success = true, message = isLocked ? "Đã khóa tài khoản" : "Đã mở khóa tài khoản" });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Lỗi khi toggle lockout cho user {UserId}", id);
                return Json(new { success = false, message = "Có lỗi xảy ra" });
            }
        }

        /// Kiểm tra xem user có tồn tại trong database hay không.
        private async Task<bool> UserExists(string id)
        {
            return await _context.Users.AnyAsync(e => e.Id == id);
        }
    }
}