// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
#nullable disable

using System;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.UI.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;
using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using System.Text;
using System.Text.Encodings.Web;
using WebApplication1.Data;
using WebApplication1.Models.Entities;
using WebApplication1.Services.Interfaces;

namespace WebApplication1.Areas.Identity.Pages.Account
{
    [AllowAnonymous]
    public class ExternalLoginModel : PageModel
    {
        private readonly SignInManager<User> _signInManager;
        private readonly UserManager<User> _userManager;
        private readonly IUserStore<User> _userStore;
        private readonly IUserEmailStore<User> _emailStore;
        private readonly IEmailSender _emailSender;
        private readonly ILogger<ExternalLoginModel> _logger;
        private readonly ICartService _cartService;
        private readonly ApplicationDbContext _context;

        public ExternalLoginModel(
            SignInManager<User> signInManager,
            UserManager<User> userManager,
            IUserStore<User> userStore,
            ILogger<ExternalLoginModel> logger,
            IEmailSender emailSender,
            ICartService cartService,
            ApplicationDbContext context)
        {
            _signInManager = signInManager;
            _userManager = userManager;
            _userStore = userStore;
            _emailStore = GetEmailStore();
            _logger = logger;
            _emailSender = emailSender;
            _cartService = cartService;
            _context = context;
        }
        [BindProperty]
        public InputModel Input { get; set; }

        public string ProviderDisplayName { get; set; }

        public string ReturnUrl { get; set; }

        [TempData]
        public string ErrorMessage { get; set; }

        public class InputModel
        {
            [Required]
            [EmailAddress]
            public string Email { get; set; }
        }


        public IActionResult OnGet() => RedirectToPage("./Login");

        public IActionResult OnPost(string provider, string returnUrl = null)
        {
            var redirectUrl = Url.Page("./ExternalLogin", pageHandler: "Callback", values: new { returnUrl });
            var properties = _signInManager.ConfigureExternalAuthenticationProperties(provider, redirectUrl);
            return new ChallengeResult(provider, properties);
        }

        /// Xử lý callback từ nhà cung cấp external login (ví dụ: Google) sau khi người dùng đã xác thực thành công.
        public async Task<IActionResult> OnGetCallbackAsync(string returnUrl = null, string remoteError = null)
        {
            returnUrl = returnUrl ?? Url.Content("~/");
            
            // Kiểm tra lỗi từ nhà cung cấp external login
            if (remoteError != null)
            {
                ErrorMessage = $"Lỗi từ nhà cung cấp: {remoteError}";
                return RedirectToPage("./Login", new { ReturnUrl = returnUrl });
            }
            
            // Lấy thông tin đăng nhập từ external provider (Google)
            var info = await _signInManager.GetExternalLoginInfoAsync();
            if (info == null)
            {
                ErrorMessage = "Lỗi khi tải thông tin đăng nhập từ Google.";
                return RedirectToPage("./Login", new { ReturnUrl = returnUrl });
            }

            // Thử đăng nhập user nếu đã có tài khoản liên kết với Google

            var result = await _signInManager.ExternalLoginSignInAsync(
                info.LoginProvider,
                info.ProviderKey,
                isPersistent: false,
                bypassTwoFactor: false);
            if (result.Succeeded)
            {
                _logger.LogInformation("{Name} đăng nhập bằng {LoginProvider}.", info.Principal.Identity.Name, info.LoginProvider);
                
                // Cập nhật thời gian đăng nhập cuối cùng & điều hướng theo vai trò 
                var email = info.Principal.FindFirstValue(ClaimTypes.Email);
                if (!string.IsNullOrEmpty(email))
                {
                    var user = await _userManager.FindByEmailAsync(email);
                    if (user != null)
                    {
                        // Cập nhật thời gian đăng nhập cuối cùng
                        user.LastLoginAt = DateTime.UtcNow;
                        user.UpdatedAt = DateTime.UtcNow;
                        await _userManager.UpdateAsync(user);

                        await _signInManager.SignInAsync(user, isPersistent: false);

                        var roles = await _userManager.GetRolesAsync(user);
                        string targetUrl;
                        if (roles.Contains("Staff") || roles.Contains("Admin"))
                        {
                            targetUrl = "~/Admin/Dashboard";
                        }
                        else
                        {
                            targetUrl = returnUrl;
                        }
                
                        return LocalRedirect(PrepareRedirectUrl(targetUrl));
                    }
                }

                return LocalRedirect(PrepareRedirectUrl(returnUrl));
            }
            
            // Nếu user đã bật 2FA, chuyển sang trang nhập mã 2FA
            if (result.RequiresTwoFactor)
            {
                var twoFactorReturnUrl = PrepareRedirectUrl(returnUrl);
                return RedirectToPage("./LoginWith2fa", new { ReturnUrl = twoFactorReturnUrl, RememberMe = false });
            }
            
            if (result.IsLockedOut)
            {
                return RedirectToPage("./Lockout");
            }
            // User chưa có tài khoản hoặc chưa liên kết với Google
            else
            {
                // Lấy email từ Google claims
                var email = info.Principal.FindFirstValue(ClaimTypes.Email);
                if (!string.IsNullOrEmpty(email))
                {
                    // Lấy FullName từ Google claims
                    var fullNameFromGoogle = info.Principal.FindFirstValue(ClaimTypes.Name) 
                        ?? info.Principal.FindFirstValue("name") 
                        ?? info.Principal.Identity?.Name 
                        ?? email.Split('@')[0];
                    
                    // Tìm user đã tồn tại với email này (bao gồm cả user đã bị deleted)
                    var existingUser = await _context.Users
                        .IgnoreQueryFilters()
                        .FirstOrDefaultAsync(u => u.NormalizedEmail == email.ToUpperInvariant() || 
                                                 u.NormalizedUserName == email.ToUpperInvariant());
                    
                    if (existingUser != null)
                    {
                        // Kiểm tra trạng thái của user (anonymized, deleted, chưa xác nhận email)
                        var isAnonymized = existingUser.Email != null && existingUser.Email.Contains("@anonymized.local");
                        var isDeleted = existingUser.IsDeleted;
                        var isEmailNotConfirmed = !existingUser.EmailConfirmed;
                        
                        // User chưa xác nhận email -> xóa user cũ để cho phép đăng ký lại
                        if (isEmailNotConfirmed && !isDeleted)
                        {
                            _logger.LogInformation(
                                "Tìm thấy user chưa xác nhận email: {Email} trong quá trình đăng nhập Google. Xóa để cho phép đăng ký lại.",
                                email);
                            
                            var deleteResult = await _userManager.DeleteAsync(existingUser);
                            if (deleteResult.Succeeded)
                            {
                                _logger.LogInformation(
                                    "Đã xóa thành công user chưa xác nhận email: {Email} để cho phép đăng ký lại bằng Google.",
                                    email);
                                existingUser = null;
                            }
                            else
                            {
                                _logger.LogError(
                                    "Thất bại khi xóa user chưa xác nhận email: {Email}. Lỗi: {Errors}",
                                    email, string.Join(", ", deleteResult.Errors.Select(e => e.Description)));
                            }
                        }
                        // user đã bị anonymize/deleted -> cập nhật email của user cũ để giải phóng email cho user mới
                        else if (isAnonymized || isDeleted)
                        {
                            var newAnonymizedEmail = $"deleted_{Guid.NewGuid():N}.{DateTime.UtcNow.Ticks}@anonymized.local";
                            existingUser.Email = newAnonymizedEmail;
                            existingUser.NormalizedEmail = newAnonymizedEmail.ToUpperInvariant();
                            existingUser.UserName = newAnonymizedEmail;
                            existingUser.NormalizedUserName = newAnonymizedEmail.ToUpperInvariant();
                            existingUser.UpdatedAt = DateTime.UtcNow;
                            
                            await _context.SaveChangesAsync();
                            
                            _logger.LogInformation(
                                "Đã cập nhật email của user đã bị anonymize/deleted từ {OldEmail} sang {NewEmail} để cho phép đăng ký lại bằng Google.",
                                email, newAnonymizedEmail);
                            existingUser = null;
                        }
                    }
                    
                    // Nếu user tồn tại và hợp lệ (đã xác nhận email, chưa bị anonymize/deleted)
                    // -> Liên kết Google account với tài khoản hiện có
                    if (existingUser != null && existingUser.EmailConfirmed && !existingUser.IsDeleted && 
                        (existingUser.Email == null || !existingUser.Email.Contains("@anonymized.local")))
                    {
                        var addLoginResult = await _userManager.AddLoginAsync(existingUser, info);
                        if (addLoginResult.Succeeded)
                        {
                            if (string.IsNullOrEmpty(existingUser.FullName) && !string.IsNullOrEmpty(fullNameFromGoogle))
                            {
                                existingUser.FullName = fullNameFromGoogle;
                                existingUser.UpdatedAt = DateTime.UtcNow;
                                await _userManager.UpdateAsync(existingUser);
                            }
                            
                            await _signInManager.SignInAsync(existingUser, isPersistent: false);
                            existingUser.LastLoginAt = DateTime.UtcNow;
                            existingUser.UpdatedAt = DateTime.UtcNow;
                            await _userManager.UpdateAsync(existingUser);

                            // Hợp nhất giỏ hàng từ session vào tài khoản người dùng TRƯỚC KHI regenerate session.
                            try
                            {
                                await _cartService.MergeCartAsync(existingUser.Id);
                                _logger.LogInformation("Hợp nhất giỏ hàng thành công cho user {UserId} sau external login", existingUser.Id);
                            }
                            catch (Exception ex)
                            {
                                _logger.LogError(ex, "Thất bại khi hợp nhất giỏ hàng cho user {UserId} sau external login", existingUser.Id);
                            }

                            HttpContext.Session.Clear();
                            await HttpContext.Session.CommitAsync();

                            var roles = await _userManager.GetRolesAsync(existingUser);
                            if (roles.Contains("Staff") || roles.Contains("Admin"))
                            {
                                _logger.LogInformation("Người dùng Admin/Staff {Email} đăng nhập bằng Google, chuyển sang Admin Dashboard.", email);
                                return LocalRedirect(PrepareRedirectUrl("~/Admin/Dashboard"));
                            }
                            
                            _logger.LogInformation("Đã liên kết tài khoản Google với user {Email}.", email);
                            return LocalRedirect(PrepareRedirectUrl(returnUrl));
                        }
                        else
                        {
                            foreach (var error in addLoginResult.Errors)
                            {
                                ModelState.AddModelError(string.Empty, error.Description);
                            }
                        }
                    }
                }
                
                // Nếu user chưa có tài khoản, hiển thị form xác nhận đăng ký
                ReturnUrl = returnUrl;
                ProviderDisplayName = info.ProviderDisplayName;
                if (info.Principal.HasClaim(c => c.Type == ClaimTypes.Email))
                {
                    Input = new InputModel
                    {
                        Email = info.Principal.FindFirstValue(ClaimTypes.Email)
                    };
                }
                return Page();
            }
        }

        public async Task<IActionResult> OnPostConfirmationAsync(string returnUrl = null)
        {
            returnUrl = returnUrl ?? Url.Content("~/");
            
            // Lấy thông tin user từ Google (đã được lưu trong session từ bước callback trước đó)
            var info = await _signInManager.GetExternalLoginInfoAsync();
            if (info == null)
            {
                ErrorMessage = "Lỗi khi tải thông tin đăng nhập từ Google trong quá trình xác nhận.";
                return RedirectToPage("./Login", new { ReturnUrl = returnUrl });
            }

            if (ModelState.IsValid)
            {
                // Lấy FullName từ Google claims
                var fullNameFromGoogle = info.Principal.FindFirstValue(ClaimTypes.Name) 
                    ?? info.Principal.FindFirstValue("name") 
                    ?? info.Principal.Identity?.Name 
                    ?? Input.Email.Split('@')[0];
                
                //  Kiểm tra xem email đã tồn tại chưa (bao gồm cả user đã bị anonymize/deleted)
                var existingUser = await _context.Users
                    .IgnoreQueryFilters()
                    .FirstOrDefaultAsync(u => u.NormalizedEmail == Input.Email.ToUpperInvariant() || 
                                             u.NormalizedUserName == Input.Email.ToUpperInvariant());
                
                // Nếu tìm thấy user, xử lý các trường hợp khác nhau
                if (existingUser != null)
                {
                    // Kiểm tra xem user có bị anonymize (email chứa @anonymized.local) hoặc deleted không
                    var isAnonymized = existingUser.Email != null && existingUser.Email.Contains("@anonymized.local");
                    var isDeleted = existingUser.IsDeleted;
                    var isEmailNotConfirmed = !existingUser.EmailConfirmed;
                    
                    // Nếu user đã xác nhận email và chưa bị anonymize/deleted -> không cho phép đăng ký
                    if (!isAnonymized && !isDeleted && existingUser.EmailConfirmed)
                    {
                        // User đã tồn tại và đã xác nhận email -> thử liên kết Google account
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
                            
                            // Đăng nhập user sau khi liên kết Google
                            await _signInManager.SignInAsync(existingUser, isPersistent: false, info.LoginProvider);
                            existingUser.LastLoginAt = DateTime.UtcNow;
                            existingUser.UpdatedAt = DateTime.UtcNow;
                            await _userManager.UpdateAsync(existingUser);

                            // Merge giỏ hàng
                            try
                            {
                                await _cartService.MergeCartAsync(existingUser.Id);
                                _logger.LogInformation("Giỏ hàng đã được gộp thành công cho người dùng {UserId} sau khi đăng nhập bằng Google", existingUser.Id);
                            }
                            catch (Exception ex)
                            {
                                _logger.LogError(ex, "Không thể gộp giỏ hàng cho người dùng {UserId} sau khi đăng nhập bằng Google", existingUser.Id);
                            }

                            HttpContext.Session.Clear();
                            await HttpContext.Session.CommitAsync();
                            
                            return LocalRedirect(PrepareRedirectUrl(returnUrl));
                        }
                        else
                        {
                            ModelState.AddModelError(string.Empty, "Email này đã được sử dụng. Vui lòng đăng nhập hoặc liên kết tài khoản Google với tài khoản hiện có.");
                            _logger.LogWarning(
                                "Đăng ký Google bị chặn - email đã tồn tại và đã được xác nhận: {Email}",
                                Input.Email);
                            ProviderDisplayName = info.ProviderDisplayName;
                            ReturnUrl = returnUrl;
                            return Page();
                        }
                    }
                    
                    // User chưa xác nhận email -> xóa user cũ để cho phép đăng ký lại
                    if (isEmailNotConfirmed && !isDeleted)
                    {
                        _logger.LogInformation(
                            "Đã tìm thấy người dùng chưa xác nhận với email: {Email} trong quá trình đăng ký Google. Xóa để cho phép đăng ký lại.",
                            Input.Email);
                        
                        var deleteResult = await _userManager.DeleteAsync(existingUser);
                        if (deleteResult.Succeeded)
                        {
                            _logger.LogInformation(
                                "Đã xóa thành công người dùng chưa xác nhận với email: {Email} để cho phép đăng ký lại bằng Google.",
                                Input.Email);
                            existingUser = null;
                        }
                        else
                        {
                            _logger.LogError(
                                "Không thể xóa người dùng chưa được xác nhận với email: {Email}. Lỗi: {Errors}",
                                Input.Email, string.Join(", ", deleteResult.Errors.Select(e => e.Description)));
                        }
                    }
                    // Nếu user đã bị anonymize hoặc deleted -> cập nhật email của user cũ để giải phóng email cho user mới
                    else if (isAnonymized || isDeleted)
                    {
                        // Tạo email mới với timestamp để đảm bảo uniqueness
                        var newAnonymizedEmail = $"deleted_{Guid.NewGuid():N}.{DateTime.UtcNow.Ticks}@anonymized.local";
                        existingUser.Email = newAnonymizedEmail;
                        existingUser.NormalizedEmail = newAnonymizedEmail.ToUpperInvariant();
                        existingUser.UserName = newAnonymizedEmail;
                        existingUser.NormalizedUserName = newAnonymizedEmail.ToUpperInvariant();
                        existingUser.UpdatedAt = DateTime.UtcNow;
                        
                        await _context.SaveChangesAsync();
                        
                        _logger.LogInformation(
                            "Updated anonymized/deleted user email from {OldEmail} to {NewEmail} to allow Google re-registration.",
                            Input.Email, newAnonymizedEmail);
                        existingUser = null; // Đặt lại để cho phép tạo user mới
                    }
                }

                // Chỉ tạo user mới nếu không có existingUser hợp lệ
                IdentityResult result = null;
                if (existingUser == null)
                {
                    // Tạo đối tượng User mới
                    var user = CreateUser();

                    // Thiết lập username và email cho user
                    await _userStore.SetUserNameAsync(user, Input.Email, CancellationToken.None);
                    await _emailStore.SetEmailAsync(user, Input.Email, CancellationToken.None);
                    
                    // Sử dụng FullName đã lấy từ Google claims ở đầu method
                    user.FullName = fullNameFromGoogle;
                    
                    //  Đặt thời gian tạo và đăng nhập
                    user.CreatedAt = DateTime.UtcNow;
                    user.LastLoginAt = DateTime.UtcNow;

                    //  Tạo user trong hệ thống Identity
                    result = await _userManager.CreateAsync(user);
                    if (result.Succeeded)
                    {
                        // Thêm role Customer cho user mới
                        await _userManager.AddToRoleAsync(user, "Customer");
                        
                        // Liên kết Google account với user mới
                        result = await _userManager.AddLoginAsync(user, info);
                        if (result.Succeeded)
                        {
                            _logger.LogInformation("Người dùng đã tạo tài khoản bằng nhà cung cấp {Name}.", info.LoginProvider);

                            // Tạo token xác nhận email (nếu cần)
                            var userId = await _userManager.GetUserIdAsync(user);
                            var code = await _userManager.GenerateEmailConfirmationTokenAsync(user);
                            code = WebEncoders.Base64UrlEncode(Encoding.UTF8.GetBytes(code)); 
                            var callbackUrl = Url.Page(
                                "/Account/ConfirmEmail",
                                pageHandler: null,
                                values: new { area = "Identity", userId = userId, code = code },
                                protocol: Request.Scheme);

                            // Gửi email xác nhận (có thể comment lại nếu chưa cần)
                            //await _emailSender.SendEmailAsync(Input.Email, "Xác nhận email của bạn",
                            //    $"Vui lòng xác nhận tài khoản bằng cách <a href='{HtmlEncoder.Default.Encode(callbackUrl)}'>click vào đây</a>.");

                            // Nếu yêu cầu xác nhận email, chuyển đến trang xác nhận
                            if (_userManager.Options.SignIn.RequireConfirmedAccount)
                            {
                                return RedirectToPage("./RegisterConfirmation", new { Email = Input.Email });
                            }

                            //  Tự động đăng nhập sau khi đăng ký thành công
                            await _signInManager.SignInAsync(user, isPersistent: false, info.LoginProvider);
                            
                            try
                            {
                                await _cartService.MergeCartAsync(user.Id);
                                _logger.LogInformation("Hợp nhất giỏ hàng thành công cho user mới {UserId} sau external registration", user.Id);
                            }
                            catch (Exception ex)
                            {
                                _logger.LogError(ex, "Thất bại khi hợp nhất giỏ hàng cho user mới {UserId} sau external registration", user.Id);
                            }

                            HttpContext.Session.Clear();
                            await HttpContext.Session.CommitAsync();
                            
                            return LocalRedirect(PrepareRedirectUrl(returnUrl));
                        }
                    }
                    else
                    {
                        // Kiểm tra xem lỗi có phải do email/username đã tồn tại không
                        var duplicateError = result.Errors.FirstOrDefault(e => 
                            e.Code == "DuplicateUserName" || 
                            e.Code == "DuplicateEmail" ||
                            e.Description.Contains("already taken") ||
                            e.Description.Contains("is already taken"));
                        
                        if (duplicateError != null)
                        {
                            // Kiểm tra lại trong database xem có user nào với email này không
                            var duplicateUser = await _context.Users
                                .IgnoreQueryFilters()
                                .FirstOrDefaultAsync(u => u.NormalizedEmail == Input.Email.ToUpperInvariant() || 
                                                         u.NormalizedUserName == Input.Email.ToUpperInvariant());
                            
                            if (duplicateUser != null)
                            {
                                var isAnonymized = duplicateUser.Email != null && duplicateUser.Email.Contains("@anonymized.local");
                                var isDeleted = duplicateUser.IsDeleted;
                                var isEmailNotConfirmed = !duplicateUser.EmailConfirmed;
                                
                                // User chưa xác nhận email -> xóa user cũ để cho phép đăng ký lại
                                if (isEmailNotConfirmed && !isDeleted)
                                {
                                    _logger.LogInformation(
                                        "Retry: Found unconfirmed user with email: {Email} during Google registration. Deleting to allow re-registration.",
                                        Input.Email);
                                    
                                    var deleteResult = await _userManager.DeleteAsync(duplicateUser);
                                    if (deleteResult.Succeeded)
                                    {
                                        _logger.LogInformation(
                                            "Retry: Successfully deleted unconfirmed user with email: {Email} to allow Google re-registration.",
                                            Input.Email);
                                        
                                        // Thử tạo lại user
                                        user = CreateUser();
                                        await _userStore.SetUserNameAsync(user, Input.Email, CancellationToken.None);
                                        await _emailStore.SetEmailAsync(user, Input.Email, CancellationToken.None);
                                        
                                        // Sử dụng FullName đã lấy từ Google claims ở đầu method
                                        user.FullName = fullNameFromGoogle;
                                        user.CreatedAt = DateTime.UtcNow;
                                        user.LastLoginAt = DateTime.UtcNow;
                                        
                                        result = await _userManager.CreateAsync(user);
                                        
                                        if (result.Succeeded)
                                        {
                                            await _userManager.AddToRoleAsync(user, "Customer");
                                            result = await _userManager.AddLoginAsync(user, info);
                                            
                                            if (result.Succeeded)
                                            {
                                                _logger.LogInformation("User đã tạo tài khoản bằng {Name} provider sau khi xóa user chưa xác nhận.", info.LoginProvider);

                                                var userId = await _userManager.GetUserIdAsync(user);
                                                var code = await _userManager.GenerateEmailConfirmationTokenAsync(user);
                                                code = WebEncoders.Base64UrlEncode(Encoding.UTF8.GetBytes(code));
                                                var callbackUrl = Url.Page(
                                                    "/Account/ConfirmEmail",
                                                    pageHandler: null,
                                                    values: new { area = "Identity", userId = userId, code = code },
                                                    protocol: Request.Scheme);

                                                if (_userManager.Options.SignIn.RequireConfirmedAccount)
                                                {
                                                    return RedirectToPage("./RegisterConfirmation", new { Email = Input.Email });
                                                }

                                                await _signInManager.SignInAsync(user, isPersistent: false, info.LoginProvider);
                                                
                                                try
                                                {
                                                    await _cartService.MergeCartAsync(user.Id);
                                                    _logger.LogInformation("Cart merged successfully for new user {UserId} after Google registration", user.Id);
                                                }
                                                catch (Exception ex)
                                                {
                                                    _logger.LogError(ex, "Failed to merge cart for new user {UserId} after Google registration", user.Id);
                                                }

                                                HttpContext.Session.Clear();
                                                await HttpContext.Session.CommitAsync();
                                                
                                                return LocalRedirect(PrepareRedirectUrl(returnUrl));
                                            }
                                        }
                                    }
                                }
                                // Nếu user đã bị anonymize/deleted -> cập nhật email của user cũ
                                else if (isAnonymized || isDeleted)
                                {
                                    var newAnonymizedEmail = $"deleted_{Guid.NewGuid():N}.{DateTime.UtcNow.Ticks}@anonymized.local";
                                    duplicateUser.Email = newAnonymizedEmail;
                                    duplicateUser.NormalizedEmail = newAnonymizedEmail.ToUpperInvariant();
                                    duplicateUser.UserName = newAnonymizedEmail;
                                    duplicateUser.NormalizedUserName = newAnonymizedEmail.ToUpperInvariant();
                                    duplicateUser.UpdatedAt = DateTime.UtcNow;
                                    
                                    await _context.SaveChangesAsync();
                                    
                                    _logger.LogInformation(
                                        "Retry: Updated anonymized/deleted user email from {OldEmail} to {NewEmail} to allow Google re-registration.",
                                        Input.Email, newAnonymizedEmail);
                                    
                                    // Thử tạo lại user
                                    user = CreateUser();
                                    await _userStore.SetUserNameAsync(user, Input.Email, CancellationToken.None);
                                    await _emailStore.SetEmailAsync(user, Input.Email, CancellationToken.None);
                                    
                                    // Sử dụng FullName đã lấy từ Google claims ở đầu method
                                    user.FullName = fullNameFromGoogle;
                                    user.CreatedAt = DateTime.UtcNow;
                                    user.LastLoginAt = DateTime.UtcNow;
                                    
                                    result = await _userManager.CreateAsync(user);
                                    
                                    if (result.Succeeded)
                                    {
                                        await _userManager.AddToRoleAsync(user, "Customer");
                                        result = await _userManager.AddLoginAsync(user, info);
                                        
                                        if (result.Succeeded)
                                        {
                                            _logger.LogInformation("User đã tạo tài khoản bằng {Name} provider sau khi cập nhật user anonymized.", info.LoginProvider);

                                            var userId = await _userManager.GetUserIdAsync(user);
                                            var code = await _userManager.GenerateEmailConfirmationTokenAsync(user);
                                            code = WebEncoders.Base64UrlEncode(Encoding.UTF8.GetBytes(code));
                                            var callbackUrl = Url.Page(
                                                "/Account/ConfirmEmail",
                                                pageHandler: null,
                                                values: new { area = "Identity", userId = userId, code = code },
                                                protocol: Request.Scheme);

                                            if (_userManager.Options.SignIn.RequireConfirmedAccount)
                                            {
                                                return RedirectToPage("./RegisterConfirmation", new { Email = Input.Email });
                                            }

                                            await _signInManager.SignInAsync(user, isPersistent: false, info.LoginProvider);
                                            
                                            try
                                            {
                                                await _cartService.MergeCartAsync(user.Id);
                                                _logger.LogInformation("Cart merged successfully for new user {UserId} after Google registration", user.Id);
                                            }
                                            catch (Exception ex)
                                            {
                                                _logger.LogError(ex, "Failed to merge cart for new user {UserId} after Google registration", user.Id);
                                            }

                                            HttpContext.Session.Clear();
                                            await HttpContext.Session.CommitAsync();
                                            
                                            return LocalRedirect(PrepareRedirectUrl(returnUrl));
                                        }
                                    }
                                }
                            }
                        }
                    }
                    
                    if (result != null && result.Errors != null)
                    {
                        foreach (var error in result.Errors)
                        {
                            ModelState.AddModelError(string.Empty, error.Description);
                        }
                    }
                }
            }

            ProviderDisplayName = info.ProviderDisplayName;
            ReturnUrl = returnUrl;
            return Page();
        }

        private User CreateUser()
        {
            try
            {
                return Activator.CreateInstance<User>();
            }
            catch
            {
                throw new InvalidOperationException($"Không thể tạo instance của '{nameof(User)}'. " +
                    $"Đảm bảo rằng '{nameof(User)}' không phải là abstract class và có parameterless constructor, hoặc " +
                    $"override trang external login trong /Areas/Identity/Pages/Account/ExternalLogin.cshtml");
            }
        }

        private IUserEmailStore<User> GetEmailStore()
        {
            if (!_userManager.SupportsUserEmail)
            {
                throw new NotSupportedException("UI mặc định yêu cầu user store hỗ trợ email.");
            }
            return (IUserEmailStore<User>)_userStore;
        }

        private string PrepareRedirectUrl(string targetUrl)
        {
            var normalizedUrl = targetUrl;
            if (string.IsNullOrWhiteSpace(normalizedUrl))
            {
                normalizedUrl = Url.Content("~/");
            }
            else if (normalizedUrl.StartsWith("~/", StringComparison.Ordinal))
            {
                normalizedUrl = Url.Content(normalizedUrl);
            }

            var cacheBusterValue = Guid.NewGuid().ToString("N");
            return QueryHelpers.AddQueryString(normalizedUrl, "_authRefresh", cacheBusterValue);
        }
    }
}
