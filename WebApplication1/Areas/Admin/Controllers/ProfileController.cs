using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Text;
using WebApplication1.Areas.Admin.ViewModels;
using WebApplication1.Data;
using WebApplication1.Helpers;
using WebApplication1.Models.Entities;

namespace WebApplication1.Areas.Admin.Controllers
{
    /// <summary>
    /// ProfileController: Quản lý profile của admin/staff (thông tin cá nhân, đổi mật khẩu, 2FA).
    /// </summary>
    [Area("Admin")]
    [Authorize(Roles = "Admin,Staff")]
    public class ProfileController : Controller
    {
        private readonly UserManager<User> _userManager;
        private readonly SignInManager<User> _signInManager;
        private readonly ApplicationDbContext _context;
        private readonly ILogger<ProfileController> _logger;

        /// <summary>
        /// Khởi tạo controller với dependencies.
        /// </summary>
        public ProfileController(UserManager<User> userManager, SignInManager<User> signInManager, ApplicationDbContext context, ILogger<ProfileController> logger)
        {
            _userManager = userManager;
            _signInManager = signInManager;
            _context = context;
            _logger = logger;
        }

        /// <summary>
        /// Hiển thị thông tin cá nhân.
        /// </summary>
        // GET: Admin/Profile
        public async Task<IActionResult> Index()
        {
            try
            {
                var user = await _userManager.GetUserAsync(User);
                if (user == null)
                {
                    _logger.LogWarning("User not found for profile page");
                    return RedirectToAction("Index", "Dashboard", new { area = "Admin" });
                }

                // Tạo ProfileViewModel
                var viewModel = new ProfileViewModel
                {
                    Id = user.Id,
                    Email = user.Email ?? string.Empty,
                    FullName = user.FullName ?? string.Empty,
                    PhoneNumber = user.PhoneNumber ?? string.Empty,
                    UserName = user.UserName ?? string.Empty,
                    CreatedAt = user.CreatedAt
                };

                return View(viewModel);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Lỗi khi tải thông tin cá nhân");
                TempData["ErrorMessage"] = "Đã xảy ra lỗi khi tải thông tin cá nhân. Vui lòng thử lại sau.";
                return RedirectToAction("Index", "Dashboard", new { area = "Admin" });
            }
        }

        /// <summary>
        /// Cập nhật thông tin cá nhân (FullName, PhoneNumber).
        /// </summary>
        // POST: Admin/Profile/Update
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Update([FromForm] ProfileViewModel model)
        {
            try
            {
                // ========== BƯỚC 1: VALIDATE MODEL ==========
                if (model == null)
                {
                    return Json(new { success = false, message = "Dữ liệu không hợp lệ" });
                }

                var userId = _userManager.GetUserId(User);
                if (string.IsNullOrEmpty(userId))
                {
                    return Json(new { success = false, message = "Không tìm thấy người dùng" });
                }

                var user = await _context.Users.FindAsync(userId);
                if (user == null)
                {
                    return Json(new { success = false, message = "Không tìm thấy người dùng" });
                }

                // Validate Họ tên
                if (string.IsNullOrWhiteSpace(model.FullName))
                {
                    return Json(new { success = false, message = "Họ tên không được để trống" });
                }

                var trimmedFullName = model.FullName.Trim();
                if (string.IsNullOrEmpty(trimmedFullName))
                {
                    return Json(new { success = false, message = "Họ tên không được để trống" });
                }

                if (trimmedFullName.Length > 50)
                {
                    return Json(new { success = false, message = "Họ tên không được vượt quá 50 ký tự" });
                }

                // Validate số điện thoại
                if (!string.IsNullOrWhiteSpace(model.PhoneNumber))
                {
                    var trimmedPhone = model.PhoneNumber.Trim();
                    
                    if (trimmedPhone.Length > 20)
                    {
                        return Json(new { success = false, message = "Số điện thoại không được vượt quá 20 ký tự" });
                    }

                    var (isValidPhone, phoneErrorMessage) = InputValidationHelper.ValidateVietnamesePhoneNumber(trimmedPhone);
                    if (!isValidPhone)
                    {
                        return Json(new { success = false, message = phoneErrorMessage ?? "Số điện thoại không hợp lệ" });
                    }
                }

                // Cập nhật thông tin
                user.FullName = model.FullName.Trim();
                user.PhoneNumber = string.IsNullOrWhiteSpace(model.PhoneNumber) ? null : model.PhoneNumber.Trim();
                user.UpdatedAt = DateTime.Now;

                _context.Users.Update(user);
                var rowsAffected = await _context.SaveChangesAsync();
                
                _logger.LogInformation("SaveChangesAsync completed. Rows affected: {RowsAffected}", rowsAffected);

                _logger.LogInformation("User {UserId} updated profile successfully. FullName: {FullName}, PhoneNumber: {PhoneNumber}", 
                    user.Id, user.FullName, user.PhoneNumber);
                
                return Json(new { success = true, message = "Cập nhật thông tin cá nhân thành công!" });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Lỗi khi cập nhật thông tin cá nhân. Model: FullName={FullName}, PhoneNumber={PhoneNumber}", 
                    model?.FullName, model?.PhoneNumber);
                return Json(new { success = false, message = $"Đã xảy ra lỗi khi cập nhật thông tin: {ex.Message}" });
            }
        }

        /// <summary>
        /// Hiển thị trang quản lý Two-Factor Authentication (2FA).
        /// </summary>
        // GET: Admin/Profile/TwoFactorAuthentication
        public async Task<IActionResult> TwoFactorAuthentication()
        {
            try
            {
                var user = await _userManager.GetUserAsync(User);
                if (user == null)
                {
                    return RedirectToAction("Index", "Dashboard", new { area = "Admin" });
                }

                ViewData["ActivePage"] = Helpers.ManageNavPages.TwoFactorAuthentication;
                // Kiểm tra 2FA đã được bật chưa
                ViewData["Is2faEnabled"] = await _userManager.GetTwoFactorEnabledAsync(user);
                // Kiểm tra Authenticator Key đã tồn tại chưa (đã thiết lập Authenticator App)
                var authenticatorKey = await _userManager.GetAuthenticatorKeyAsync(user);
                ViewData["HasAuthenticator"] = !string.IsNullOrEmpty(authenticatorKey);

                return View();
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Lỗi khi tải trang TwoFactorAuthentication");
                return RedirectToAction("Index", "Profile", new { area = "Admin" });
            }
        }

        /// <summary>
        /// Hiển thị form đổi mật khẩu.
        /// </summary>
        // GET: Admin/Profile/ChangePassword
        public IActionResult ChangePassword()
        {
            ViewData["ActivePage"] = Helpers.ManageNavPages.ChangePassword;
            return View();
        }

        /// <summary>
        /// Xử lý đổi mật khẩu.
        /// </summary>
        // POST: Admin/Profile/ChangePassword
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ChangePassword(ChangePasswordViewModel model)
        {
            try
            {
                if (!ModelState.IsValid)
                {
                    var errors = ModelState.Values.SelectMany(v => v.Errors).Select(e => e.ErrorMessage);
                    return Json(new { success = false, message = "Dữ liệu không hợp lệ", errors = errors });
                }

                var user = await _userManager.GetUserAsync(User);
                if (user == null)
                {
                    return Json(new { success = false, message = "Không tìm thấy người dùng" });
                }

                // Đổi mật khẩu
                var result = await _userManager.ChangePasswordAsync(user, model.CurrentPassword, model.NewPassword);
                if (result.Succeeded)
                {
                    _logger.LogInformation("User {UserId} changed password successfully", user.Id);
                    
                    // Refresh sign-in và logout
                    await _signInManager.RefreshSignInAsync(user);
                    await _signInManager.SignOutAsync();
                    
                    return Json(new { success = true, message = "Đổi mật khẩu thành công!" });
                }
                else
                {
                    // Lấy danh sách lỗi từ IdentityResult
                    var errors = string.Join(", ", result.Errors.Select(e => e.Description));
                    return Json(new { success = false, message = $"Lỗi khi đổi mật khẩu: {errors}" });
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Lỗi khi đổi mật khẩu");
                return Json(new { success = false, message = "Đã xảy ra lỗi khi đổi mật khẩu. Vui lòng thử lại sau." });
            }
        }

        /// <summary>
        /// Hiển thị trang thiết lập ứng dụng xác minh (Authenticator App).
        /// </summary>
        // GET: Admin/Profile/EnableAuthenticator
        public async Task<IActionResult> EnableAuthenticator()
        {
            try
            {
                var user = await _userManager.GetUserAsync(User);
                if (user == null)
                {
                    return RedirectToAction("Index", "Dashboard", new { area = "Admin" });
                }

                ViewData["ActivePage"] = Helpers.ManageNavPages.TwoFactorAuthentication;
                
                // Lấy hoặc tạo Authenticator Key
                var unformattedKey = await _userManager.GetAuthenticatorKeyAsync(user);
                if (string.IsNullOrEmpty(unformattedKey))
                {
                    await _userManager.ResetAuthenticatorKeyAsync(user);
                    unformattedKey = await _userManager.GetAuthenticatorKeyAsync(user);
                }

                if (string.IsNullOrEmpty(unformattedKey))
                {
                    TempData["ErrorMessage"] = "Không thể tạo khóa xác thực. Vui lòng thử lại sau.";
                    return RedirectToAction("TwoFactorAuthentication", "Profile", new { area = "Admin" });
                }

                // Format key và generate QR code URI
                var sharedKey = FormatKey(unformattedKey);
                var email = await _userManager.GetEmailAsync(user) ?? string.Empty;
                // Generate QR code URI theo format otpauth://totp/...
                var authenticatorUri = GenerateQrCodeUri(email, unformattedKey);

                ViewData["SharedKey"] = sharedKey; // Key đã format để hiển thị
                ViewData["AuthenticatorUri"] = authenticatorUri; // URI để generate QR code

                return View();
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Lỗi khi tải trang EnableAuthenticator");
                return RedirectToAction("TwoFactorAuthentication", "Profile", new { area = "Admin" });
            }
        }

        /// <summary>
        /// Xác minh và kích hoạt 2FA với Authenticator App.
        /// </summary>
        // POST: Admin/Profile/EnableAuthenticator
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> EnableAuthenticator(string code)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(code))
                {
                    return Json(new { success = false, message = "Mã xác minh không được để trống" });
                }

                var user = await _userManager.GetUserAsync(User);
                if (user == null)
                {
                    return Json(new { success = false, message = "Không tìm thấy người dùng" });
                }

                // Strip spaces and hyphens
                var verificationCode = code.Replace(" ", string.Empty).Replace("-", string.Empty);

                // Verify code
                var is2faTokenValid = await _userManager.VerifyTwoFactorTokenAsync(
                    user, _userManager.Options.Tokens.AuthenticatorTokenProvider, verificationCode);

                if (!is2faTokenValid)
                {
                    return Json(new { success = false, message = "Mã xác minh không hợp lệ" });
                }

                // Enable 2FA
                await _userManager.SetTwoFactorEnabledAsync(user, true);
                _logger.LogInformation("User {UserId} has enabled 2FA with an authenticator app.", user.Id);

                // Generate recovery codes nếu chưa có
                string? redirectUrl = null;
                if (await _userManager.CountRecoveryCodesAsync(user) == 0)
                {
                    var recoveryCodes = await _userManager.GenerateNewTwoFactorRecoveryCodesAsync(user, 10);
                    if (recoveryCodes != null)
                    {
                        TempData["RecoveryCodes"] = recoveryCodes.ToArray();
                        redirectUrl = Url.Action("ShowRecoveryCodes", "Profile", new { area = "Admin" });
                    }
                }

                // Nếu đã có Recovery Codes thì redirect về TwoFactorAuthentication
                if (string.IsNullOrEmpty(redirectUrl))
                {
                    redirectUrl = Url.Action("TwoFactorAuthentication", "Profile", new { area = "Admin" });
                }

                return Json(new { 
                    success = true, 
                    message = "Ứng dụng xác thực (Authenticator) đã được xác minh.",
                    redirectUrl = redirectUrl
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Lỗi khi kích hoạt 2FA");
                return Json(new { success = false, message = "Đã xảy ra lỗi khi kích hoạt 2FA. Vui lòng thử lại sau." });
            }
        }

        /// <summary>
        /// Hiển thị trang xác nhận tắt 2FA.
        /// </summary>
        // GET: Admin/Profile/Disable2fa
        public async Task<IActionResult> Disable2fa()
        {
            try
            {
                var user = await _userManager.GetUserAsync(User);
                if (user == null)
                {
                    return RedirectToAction("Index", "Dashboard", new { area = "Admin" });
                }

                // Kiểm tra 2FA đã được bật chưa
                if (!await _userManager.GetTwoFactorEnabledAsync(user))
                {
                    TempData["ErrorMessage"] = "2FA chưa được bật";
                    return RedirectToAction("TwoFactorAuthentication", "Profile", new { area = "Admin" });
                }

                ViewData["ActivePage"] = Helpers.ManageNavPages.TwoFactorAuthentication;
                return View();
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Lỗi khi tải trang Disable2fa");
                return RedirectToAction("TwoFactorAuthentication", "Profile", new { area = "Admin" });
            }
        }

        /// <summary>
        /// Xử lý tắt 2FA.
        /// </summary>
        // POST: Admin/Profile/Disable2fa
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Disable2faPost()
        {
            try
            {
                var user = await _userManager.GetUserAsync(User);
                if (user == null)
                {
                    TempData["ErrorMessage"] = "Không tìm thấy người dùng.";
                    return RedirectToAction("TwoFactorAuthentication", "Profile", new { area = "Admin" });
                }

                // Tắt 2FA
                var disable2faResult = await _userManager.SetTwoFactorEnabledAsync(user, false);
                if (!disable2faResult.Succeeded)
                {
                    TempData["ErrorMessage"] = "Đã xảy ra lỗi khi tắt 2FA.";
                    return RedirectToAction("TwoFactorAuthentication", "Profile", new { area = "Admin" });
                }

                _logger.LogInformation("User {UserId} has disabled 2fa.", user.Id);
                TempData["SuccessMessage"] = "2FA đã được tắt. Bạn có thể bật lại 2FA khi thiết lập ứng dụng xác thực.";

                return RedirectToAction("TwoFactorAuthentication", "Profile", new { area = "Admin" });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Lỗi khi tắt 2FA");
                TempData["ErrorMessage"] = "Đã xảy ra lỗi khi tắt 2FA. Vui lòng thử lại sau.";
                return RedirectToAction("TwoFactorAuthentication", "Profile", new { area = "Admin" });
            }
        }

        /// <summary>
        /// Hiển thị trang xác nhận reset Authenticator Key.
        /// </summary>
        // GET: Admin/Profile/ResetAuthenticator
        public async Task<IActionResult> ResetAuthenticator()
        {
            try
            {
                // ========== BƯỚC 1: LẤY USER HIỆN TẠI ==========
                var user = await _userManager.GetUserAsync(User);
                if (user == null)
                {
                    return RedirectToAction("Index", "Dashboard", new { area = "Admin" });
                }

                ViewData["ActivePage"] = Helpers.ManageNavPages.TwoFactorAuthentication;
                return View();
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Lỗi khi tải trang ResetAuthenticator");
                return RedirectToAction("TwoFactorAuthentication", "Profile", new { area = "Admin" });
            }
        }

        /// <summary>
        /// ResetAuthenticatorPost: Xử lý reset Authenticator Key
        /// 
        /// Flow:
        /// 1. Lấy user hiện tại
        /// 2. Tắt 2FA (SetTwoFactorEnabled = false)
        /// 3. Reset Authenticator Key (tạo key mới)
        /// 4. Redirect đến EnableAuthenticator để thiết lập lại
        /// 
        /// Lưu ý:
        /// - Sau khi reset, Authenticator Key cũ sẽ không còn hợp lệ
        /// - User phải thiết lập lại Authenticator App với key mới
        /// - 2FA sẽ bị tắt, user phải enable lại
        /// - Recovery Codes cũ vẫn được giữ (có thể dùng nếu cần)
        /// </summary>
        /// <returns>JSON response với success/error message và redirectUrl đến EnableAuthenticator</returns>
        // POST: Admin/Profile/ResetAuthenticator
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ResetAuthenticatorPost()
        {
            try
            {
                var user = await _userManager.GetUserAsync(User);
                if (user == null)
                {
                    return Json(new { success = false, message = "Không tìm thấy người dùng" });
                }

                // Tắt 2FA và reset key
                await _userManager.SetTwoFactorEnabledAsync(user, false);
                // Reset Authenticator Key (tạo key mới)
                await _userManager.ResetAuthenticatorKeyAsync(user);
                _logger.LogInformation("User {UserId} has reset their authentication app key.", user.Id);

                TempData["SuccessMessage"] = "Khóa ứng dụng xác thực đã được đặt lại. Bạn cần cấu hình lại ứng dụng xác thực bằng khóa mới.";

                // Redirect đến EnableAuthenticator để thiết lập lại
                return Json(new { success = true, message = "Đã đặt lại khóa xác thực thành công", redirectUrl = Url.Action("EnableAuthenticator", "Profile", new { area = "Admin" }) });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Lỗi khi đặt lại khóa xác thực");
                return Json(new { success = false, message = "Đã xảy ra lỗi khi đặt lại khóa xác thực. Vui lòng thử lại sau." });
            }
        }

        /// <summary>
        /// Tạo mã khôi phục mới cho 2FA.
        /// </summary>
        // GET: Admin/Profile/GenerateRecoveryCodes
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> GenerateRecoveryCodes()
        {
            try
            {
                var user = await _userManager.GetUserAsync(User);
                if (user == null)
                {
                    return Json(new { success = false, message = "Không tìm thấy người dùng" });
                }

                if (!await _userManager.GetTwoFactorEnabledAsync(user))
                {
                    return Json(new { success = false, message = "2FA chưa được bật" });
                }

                // Tạo 10 Recovery Codes mới
                var recoveryCodes = await _userManager.GenerateNewTwoFactorRecoveryCodesAsync(user, 10);
                if (recoveryCodes == null)
                {
                    return Json(new { success = false, message = "Không thể tạo mã khôi phục. Vui lòng thử lại sau." });
                }
                
                // Lưu vào TempData để hiển thị ở ShowRecoveryCodes
                TempData["RecoveryCodes"] = recoveryCodes.ToArray();
                
                return Json(new { success = true, message = "Đã tạo mã khôi phục thành công", redirectUrl = Url.Action("ShowRecoveryCodes", "Profile", new { area = "Admin" }) });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Lỗi khi tạo mã khôi phục");
                return Json(new { success = false, message = "Đã xảy ra lỗi khi tạo mã khôi phục. Vui lòng thử lại sau." });
            }
        }

        /// <summary>
        /// Hiển thị mã khôi phục (Recovery Codes).
        /// </summary>
        // GET: Admin/Profile/ShowRecoveryCodes
        public IActionResult ShowRecoveryCodes()
        {
            var recoveryCodes = TempData["RecoveryCodes"] as string[];
            if (recoveryCodes == null || recoveryCodes.Length == 0)
            {
                return RedirectToAction("TwoFactorAuthentication", "Profile", new { area = "Admin" });
            }

            ViewData["ActivePage"] = Helpers.ManageNavPages.TwoFactorAuthentication;
            ViewData["RecoveryCodes"] = recoveryCodes; // 10 Recovery Codes
            return View();
        }

        /// <summary>
        /// Đăng xuất và redirect đến trang đăng nhập.
        /// </summary>
        // POST: Admin/Profile/Logout
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Logout()
        {
            try
            {
                await _signInManager.SignOutAsync();
                _logger.LogInformation("Admin user logged out");
                
                return RedirectToAction("Login", "Account", new { area = "Identity" });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Lỗi khi đăng xuất");
                return RedirectToAction("Login", "Account", new { area = "Identity" });
            }
        }

        // ========== HELPER METHODS ==========
        
        /// <summary>
        /// Format Authenticator Key thành dạng hiển thị (các nhóm 4 ký tự).
        /// </summary>
        private string FormatKey(string unformattedKey)
        {
            var result = new StringBuilder();
            int currentPosition = 0;
            // Chia key thành các nhóm 4 ký tự
            while (currentPosition + 4 < unformattedKey.Length)
            {
                result.Append(unformattedKey.AsSpan(currentPosition, 4)).Append(' ');
                currentPosition += 4;
            }
            // Thêm phần còn lại
            if (currentPosition < unformattedKey.Length)
            {
                result.Append(unformattedKey.AsSpan(currentPosition));
            }

            return result.ToString().ToLowerInvariant();
        }

        /// <summary>
        /// Generate QR code URI cho Authenticator App.
        /// </summary>
        private string GenerateQrCodeUri(string email, string unformattedKey)
        {
            const string AuthenticatorUriFormat = "otpauth://totp/{0}:{1}?secret={2}&issuer={0}&digits=6";
            return string.Format(
                System.Globalization.CultureInfo.InvariantCulture,
                AuthenticatorUriFormat,
                System.Text.Encodings.Web.UrlEncoder.Default.Encode("Pickleball Store"), // Issuer (URL encoded)
                System.Text.Encodings.Web.UrlEncoder.Default.Encode(email), // Email (URL encoded)
                unformattedKey); // Secret key
        }
    }
}

