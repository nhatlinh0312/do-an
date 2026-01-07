// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
#nullable disable

using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;
using WebApplication1.Data;
using WebApplication1.Models.Entities;
using WebApplication1.Services.Interfaces;

namespace WebApplication1.Areas.Identity.Pages.Account
{
    public class LoginModel : PageModel
    {
        private readonly SignInManager<User> _signInManager;
        private readonly UserManager<User> _userManager;
        private readonly ApplicationDbContext _context;
        private readonly ILogger<LoginModel> _logger;
        
        private readonly ICartService _cartService;
        
        private readonly IEmailService _emailService;

        public LoginModel(
            SignInManager<User> signInManager, 
            UserManager<User> userManager, 
            ApplicationDbContext context, 
            ILogger<LoginModel> logger,
            ICartService cartService,
            IEmailService emailService)
        {
            _signInManager = signInManager;
            _userManager = userManager;
            _context = context;
            _logger = logger;
            _cartService = cartService;
            _emailService = emailService;
        }

        [BindProperty]
        public InputModel Input { get; set; }


        public IList<AuthenticationScheme> ExternalLogins { get; set; }

        public string ReturnUrl { get; set; }

        [TempData]
        public string ErrorMessage { get; set; }

        public class InputModel
        {

            [Required]
            [EmailAddress]
            public string Email { get; set; }

            [Required]
            [DataType(DataType.Password)]
            public string Password { get; set; }

            [Display(Name = "Remember me?")]
            public bool RememberMe { get; set; }
        }

        private async Task LogLoginAttemptAsync(string email, bool isSuccessful, string failureReason = null)
        {
            // TÌM USER ĐỂ GẮN USERID 
            User user = null;
            try
            {
                user = await _userManager.FindByEmailAsync(email);
            }
            catch
            {
                // Nếu có lỗi khi truy vấn user (ví dụ: database issue), vẫn ghi lại attempt nhưng không gắn UserId
                // Không throw exception để không chặn luồng đăng nhập
            }

            // TẠO LOGIN ATTEMPT RECORD 
            var loginAttempt = new LoginAttempt
            {
                Username = email,
                IpAddress = HttpContext.Connection.RemoteIpAddress?.ToString() ?? "Unknown",
                UserAgent = Request.Headers["User-Agent"].ToString(),
                IsSuccessful = isSuccessful,
                FailureReason = failureReason,
                AttemptAt = DateTime.UtcNow
            };

            // Gắn UserId nếu tìm được user tương ứng
                if (user != null)
                {
                    loginAttempt.UserId = user.Id;
            }

            // LƯU VÀO DATABASE 
            _context.LoginAttempts.Add(loginAttempt);
            await _context.SaveChangesAsync();

            if (!isSuccessful)
            {
                var windowStart = DateTime.UtcNow.AddMinutes(-10);

                // Đếm số lần đăng nhập thất bại trong 10 phút qua
                // Kiểm tra theo email HOẶC IP (có thể là attacker dùng nhiều email từ cùng IP)
                var failedAttempts = await _context.LoginAttempts
                    .Where(a =>
                        !a.IsSuccessful &&
                        a.AttemptAt >= windowStart &&
                        (a.Username == email || a.IpAddress == loginAttempt.IpAddress))
                    .CountAsync();
                if (failedAttempts > 10)
                {
                    _logger.LogWarning("Nhiều lần đăng nhập thất bại phát hiện: Email={Email}, IP={IpAddress}, FailedCountLast10Min={Count}",
                        email,
                        loginAttempt.IpAddress,
                        failedAttempts);
                }
            }
        }

        private async Task UpdateUserLastLoginAsync(string email)
        {
            var user = await _userManager.FindByEmailAsync(email);
            if (user != null)
            {
                // Cập nhật LastLoginAt = thời điểm hiện tại (UTC)
                user.LastLoginAt = DateTime.UtcNow;
                user.UpdatedAt = DateTime.UtcNow;
                await _userManager.UpdateAsync(user);
            }
        }

        /// CheckAndSendSecurityAlertAsync: Kiểm tra và gửi email cảnh báo nếu phát hiện có người đang cố xâm nhập tài khoản
        private async Task CheckAndSendSecurityAlertAsync(User user, string email)
        {
            if (user == null) return;

            try
            {
                var since24h = DateTime.UtcNow.AddHours(-24);
                
                // Kiểm tra xem user đã từng bị khóa trong 24h qua chưa
                var hasBeenLockedOut = await _context.LoginAttempts
                    .AsNoTracking()
                    .AnyAsync(a => a.UserId == user.Id 
                                && !a.IsSuccessful 
                                && a.FailureReason == "Account locked out"
                                && a.AttemptAt >= since24h);

                if (!hasBeenLockedOut)
                {
                    return;
                }

                // Đếm số lần đăng nhập thất bại trong 24h
                var failedCount = await _context.LoginAttempts
                    .AsNoTracking()
                    .CountAsync(a => a.UserId == user.Id 
                                  && !a.IsSuccessful 
                                  && a.AttemptAt >= since24h);

                if (failedCount >= 6)
                {
                    // Kiểm tra xem đã gửi email cảnh báo chưa 
                    var last24h = DateTime.UtcNow.AddHours(-24);
                    var hasRecentAlert = await _context.LoginAttempts
                        .AsNoTracking()
                        .AnyAsync(a => a.UserId == user.Id 
                                    && !a.IsSuccessful 
                                    && a.FailureReason != null
                                    && a.FailureReason.Contains("Security alert sent")
                                    && a.AttemptAt >= last24h);

                    if (!hasRecentAlert)
                    {
                        // Gửi email cảnh báo
                        var ipAddress = HttpContext.Connection.RemoteIpAddress?.ToString() ?? "Unknown";
                        var userAgent = Request.Headers["User-Agent"].ToString();
                        var alertTime = DateTime.UtcNow;

                        var emailSubject = "⚠️ Cảnh báo bảo mật - Có người đang cố xâm nhập tài khoản của bạn";
                        var emailBody = $@"
                            <html>
                            <body style='font-family: Arial, sans-serif; line-height: 1.6; color: #333;'>
                                <div style='max-width: 600px; margin: 0 auto; padding: 20px; border: 1px solid #ddd; border-radius: 5px;'>
                                    <h2 style='color: #dc3545;'>⚠️ Cảnh báo bảo mật</h2>
                                    <p>Xin chào <strong>{user.FullName ?? user.Email}</strong>,</p>
                                    <p>Chúng tôi phát hiện có <strong style='color: #dc3545;'>{failedCount} lần đăng nhập thất bại</strong> vào tài khoản của bạn trong vòng 24 giờ qua.</p>
                                    
                                    <div style='background-color: #fff3cd; border-left: 4px solid #ffc107; padding: 15px; margin: 20px 0;'>
                                        <p style='margin: 0;'><strong>⚠️ Lưu ý quan trọng:</strong></p>
                                        <ul style='margin: 10px 0; padding-left: 20px;'>
                                            <li>Tài khoản của bạn đã bị khóa tạm thời sau 5 lần đăng nhập sai</li>
                                            <li>Nhưng vẫn có người tiếp tục cố gắng đăng nhập sai</li>
                                            <li>Điều này có thể là dấu hiệu của một cuộc tấn công</li>
                                        </ul>
                                    </div>

                                    <h3 style='color: #333; margin-top: 30px;'>Thông tin chi tiết:</h3>
                                    <table style='width: 100%; border-collapse: collapse; margin: 15px 0;'>
                                        <tr>
                                            <td style='padding: 8px; border-bottom: 1px solid #eee;'><strong>Email:</strong></td>
                                            <td style='padding: 8px; border-bottom: 1px solid #eee;'>{user.Email}</td>
                                        </tr>
                                        <tr>
                                            <td style='padding: 8px; border-bottom: 1px solid #eee;'><strong>Số lần thất bại:</strong></td>
                                            <td style='padding: 8px; border-bottom: 1px solid #eee; color: #dc3545;'><strong>{failedCount} lần</strong></td>
                                        </tr>
                                        <tr>
                                            <td style='padding: 8px; border-bottom: 1px solid #eee;'><strong>Thời gian:</strong></td>
                                            <td style='padding: 8px; border-bottom: 1px solid #eee;'>{alertTime:dd/MM/yyyy HH:mm:ss} UTC</td>
                                        </tr>
                                        <tr>
                                            <td style='padding: 8px; border-bottom: 1px solid #eee;'><strong>Địa chỉ IP:</strong></td>
                                            <td style='padding: 8px; border-bottom: 1px solid #eee;'>{ipAddress}</td>
                                        </tr>
                                    </table>

                                    <h3 style='color: #333; margin-top: 30px;'>Bạn nên làm gì?</h3>
                                    <ol style='padding-left: 20px;'>
                                        <li><strong>Đổi mật khẩu ngay lập tức</strong> nếu bạn không phải là người đăng nhập</li>
                                        <li>Kiểm tra các hoạt động đăng nhập gần đây trong tài khoản</li>
                                        <li>Bật xác thực 2 yếu tố (2FA) để tăng cường bảo mật</li>
                                        <li>Liên hệ với chúng tôi nếu bạn nghi ngờ tài khoản bị xâm nhập</li>
                                    </ol>

                                    <div style='margin-top: 30px; padding: 15px; background-color: #f8f9fa; border-radius: 5px;'>
                                        <p style='margin: 0; font-size: 14px; color: #666;'>
                                            <strong>Lưu ý:</strong> Email này được gửi tự động khi hệ thống phát hiện hoạt động đăng nhập bất thường. 
                                            Nếu bạn là người đăng nhập, bạn có thể bỏ qua email này.
                                        </p>
                                    </div>

                                    <p style='margin-top: 30px; color: #666; font-size: 14px;'>
                                        Trân trọng,<br/>
                                        <strong>Đội ngũ PickleBall Store</strong>
                                    </p>
                                </div>
                            </body>
                            </html>";

                        await _emailService.SendEmailAsync(user.Email, emailSubject, emailBody);

                        // Ghi log để đánh dấu đã gửi email 
                        var alertAttempt = new LoginAttempt
                        {
                            UserId = user.Id,
                            Username = email,
                            IpAddress = ipAddress,
                            UserAgent = userAgent,
                            IsSuccessful = false,
                            FailureReason = $"Cảnh báo bảo mật đã gửi - {failedCount} lần thử không thành công trong 24 giờ",
                            AttemptAt = DateTime.UtcNow
                        };
                        _context.LoginAttempts.Add(alertAttempt);
                        await _context.SaveChangesAsync();

                        _logger.LogWarning(
                            "Email cảnh báo bảo mật đã được gửi tới người dùng {UserId} ({Email}) - {FailedCount} lần thử thất bại trong 24 giờ, IP: {IpAddress}",
                            user.Id, user.Email, failedCount, ipAddress);
                    }
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Lỗi khi kiểm tra và gửi cảnh báo bảo mật cho người dùng {UserId}", user.Id);
            }
        }

        public async Task OnGetAsync(string returnUrl = null, string email = null, string message = null)
        {
            if (!string.IsNullOrEmpty(ErrorMessage))
            {
                ModelState.AddModelError(string.Empty, ErrorMessage);
            }
            // Kiểm tra lỗi từ query string (từ Google authentication failure)
            var error = Request.Query["error"];
            if (error == "google_auth_failed")
            {
                ModelState.AddModelError(string.Empty, 
                    "Đăng nhập bằng Google thất bại. Vui lòng kiểm tra lại cấu hình ClientId và ClientSecret trong Google Cloud Console, " +
                    "hoặc đảm bảo Redirect URI đã được thêm: http://localhost:5044/signin-google và https://localhost:7124/signin-google");
            }

            if (message == "password_reset_success")
            {
                ViewData["SuccessMessage"] = "Mật khẩu đã được đặt lại thành công! Vui lòng đăng nhập với mật khẩu mới.";
            }

            returnUrl ??= Url.Content("~/");

            // Xóa cookie cũ để tránh conflict khi đăng nhập lại
            await HttpContext.SignOutAsync(IdentityConstants.ExternalScheme);

            // Lấy danh sách các external login providers (Google, Facebook, etc.)
            // Để hiển thị các nút "Đăng nhập bằng Google", "Đăng nhập bằng Facebook", etc.
            ExternalLogins = (await _signInManager.GetExternalAuthenticationSchemesAsync()).ToList();

            ReturnUrl = returnUrl;
            // Tự động điền email nếu có trong query string
            if (!string.IsNullOrEmpty(email))
            {
                Input = new InputModel
                {
                    Email = email
                };
            }
        }

        public async Task<IActionResult> OnPostAsync(string returnUrl = null)
        {
            returnUrl ??= Url.Content("~/");

            ExternalLogins = (await _signInManager.GetExternalAuthenticationSchemesAsync()).ToList();

            if (ModelState.IsValid)
            {
                // Tìm user theo email
                var user = await _userManager.FindByEmailAsync(Input.Email);
                
                //User không tồn tại
                if (user == null)
                {
                    await LogLoginAttemptAsync(Input.Email, false, "Người dùng không tìm thấy");
                    ModelState.AddModelError(string.Empty, "Sai tài khoản hoặc mật khẩu.");
                    return Page();
                }

                // User đã bị xóa (soft delete)
                if (user.IsDeleted)
                {
                    await LogLoginAttemptAsync(Input.Email, false, "Tài khoản đã được đánh dấu là đã xóa");
                    ModelState.AddModelError(string.Empty, "Tài khoản của bạn đã bị vô hiệu hóa. Vui lòng liên hệ quản trị viên.");
                    return Page();
                }

                // Email chưa được xác nhận
                if (!await _userManager.IsEmailConfirmedAsync(user))
                {
                    await LogLoginAttemptAsync(Input.Email, false, "Email chưa được xác nhận");
                    ModelState.AddModelError(string.Empty, "Email chưa được xác nhận. Vui lòng kiểm tra hộp thư để xác nhận tài khoản.");
                    return Page();
                }

                // XỬ LÝ REMEMBERME 
                if (!Input.RememberMe)
                {
                    await _signInManager.SignOutAsync();
                }

                // XÁC THỰC MẬT KHẨU 
                var result = await _signInManager.PasswordSignInAsync(
                    Input.Email,
                    Input.Password,
                    Input.RememberMe,
                    lockoutOnFailure: true);
                
                // XỬ LÝ KẾT QUẢ ĐĂNG NHẬP 
                // Đăng nhập thành công
                if (result.Succeeded)
                {
                    _logger.LogInformation("Người dùng đã đăng nhập.");

                    await LogLoginAttemptAsync(Input.Email, true);

                    await UpdateUserLastLoginAsync(Input.Email);

                    if (user != null)
                    {
                        try
                        {
                            await _cartService.MergeCartAsync(user.Id);
                            _logger.LogInformation("Đã gộp giỏ hàng thành công cho người dùng {UserId}.", user.Id);
                        }
                        catch (Exception ex)
                        {
                            _logger.LogError(ex, "Không thể gộp giỏ hàng cho người dùng {UserId}.", user.Id);
                        }

                        //  ÁP DỤNG REMEMBERME POLICY THEO ROLE 
                        int? rememberDays = null;
                        var roles = await _userManager.GetRolesAsync(user);
                        
                        // Xử lý cho Admin/Staff
                        if (roles.Contains("Staff") || roles.Contains("Admin"))
                        {
                            if (Input.RememberMe)
                            {
                                rememberDays = 1; // Admin/Staff: 1 ngày
                            }

                            _logger.LogInformation("Người dùng Admin đã đăng nhập, đang chuyển hướng đến trang quản trị.");
                            
                            if (rememberDays.HasValue)
                            {
                                // SignOut trước để xóa cookie cũ
                                await _signInManager.SignOutAsync();
                                
                                // Tạo authentication cookie mới với expiration
                                var authProps = new AuthenticationProperties
                                {
                                    IsPersistent = true, // Persistent cookie (không mất khi đóng browser)
                                    ExpiresUtc = DateTimeOffset.UtcNow.AddDays(rememberDays.Value)
                                };
                                await _signInManager.SignInAsync(user, authProps);
                            }
     
                            HttpContext.Session.Clear();
                            await HttpContext.Session.CommitAsync();

                            // Redirect đến trang quản trị
                            return LocalRedirect("~/Admin/Dashboard");
                        }
                        // Xử lý cho Customer
                        else if (Input.RememberMe)
                        {
                            rememberDays = 30; 

                            // Tạo persistent cookie với expiration 30 ngày
                            await _signInManager.SignOutAsync();
                            var authProps = new AuthenticationProperties
                            {
                                IsPersistent = true,
                                ExpiresUtc = DateTimeOffset.UtcNow.AddDays(rememberDays.Value)
                            };
                            await _signInManager.SignInAsync(user, authProps);
                        }

                        //REGENERATE SESSION (CHỐNG SESSION FIXATION) 

                        HttpContext.Session.Clear();
                        await HttpContext.Session.CommitAsync();
                    }

                    return LocalRedirect(returnUrl);
                }
                //  Yêu cầu 2FA (Two-Factor Authentication)
                if (result.RequiresTwoFactor)
                {
                    await LogLoginAttemptAsync(Input.Email, true, "2FA required");
                    return RedirectToPage("./LoginWith2fa", new { ReturnUrl = returnUrl, RememberMe = Input.RememberMe });
                }
                
                // Account bị khóa (lockout)
                if (result.IsLockedOut)
                {
                    await LogLoginAttemptAsync(Input.Email, false, "Tài khoản bị khóa");
                    _logger.LogWarning("Tài khoản người dùng đã bị khóa.");
                    return RedirectToPage("./Lockout");
                }
                
                // Đăng nhập thất bại (sai password)
                else
                {
                    await LogLoginAttemptAsync(Input.Email, false, "Sai tài khoản hoặc mật khẩu");
                    
                    // KIỂM TRA VÀ GỬI EMAIL CẢNH BÁO
                    if (user != null)
                    {
                        await CheckAndSendSecurityAlertAsync(user, Input.Email);
                    }
                    
                    ModelState.AddModelError(string.Empty, "Sai tài khoản hoặc mật khẩu.");
                    return Page();
                }
            }

            return Page();
        }
    }
}
