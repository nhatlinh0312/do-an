// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
#nullable disable

using System;
using System.Linq;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.UI.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.WebUtilities;
using System.ComponentModel.DataAnnotations;
using System.Text;
using WebApplication1.Models.Entities;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Caching.Memory;

namespace WebApplication1.Areas.Identity.Pages.Account
{
    public class ResetPasswordModel : PageModel
    {
        private readonly UserManager<User> _userManager;
        
        private readonly SignInManager<User> _signInManager;

        private readonly IMemoryCache _cache;
        
        private readonly ILogger<ResetPasswordModel> _logger;

        private const int MAX_ATTEMPTS_PER_EMAIL = 5;
        private const int MAX_ATTEMPTS_PER_IP = 10;
        private const int TIME_WINDOW_MINUTES = 15;

        public ResetPasswordModel(
            UserManager<User> userManager, 
            SignInManager<User> signInManager,
            IMemoryCache cache,
            ILogger<ResetPasswordModel> logger)
        {
            _userManager = userManager;
            _signInManager = signInManager;
            _cache = cache;
            _logger = logger;
        }

        [BindProperty]
        public InputModel Input { get; set; }

        public class InputModel
        {

            [Required]
            [EmailAddress]
            public string Email { get; set; }

            [Required(ErrorMessage = "Vui lòng nhập mật khẩu mới.")]
            [StringLength(100, ErrorMessage = "{0} phải có ít nhất {2} ký tự và tối đa {1} ký tự.", MinimumLength = 8)]
            [DataType(DataType.Password)]
            [Display(Name = "Mật khẩu mới")]
            public string Password { get; set; }

            [DataType(DataType.Password)]
            [Display(Name = "Xác nhận mật khẩu mới")]
            [Compare("Password", ErrorMessage = "Mật khẩu mới và mật khẩu xác nhận không trùng khớp.")]
            public string ConfirmPassword { get; set; }

            [Required]
            public string Code { get; set; }

        }

        public IActionResult OnGet(string code = null, string email = null)
        {
            // Kiểm tra code có trong query string không
            if (code == null)
            {
                return BadRequest("Phải cung cấp một mã để đặt lại mật khẩu.");
            }
            else
            {
                Input = new InputModel
                {
                    Code = Encoding.UTF8.GetString(WebEncoders.Base64UrlDecode(code)),
                    Email = email // Lấy email từ query string (đã có trong URL từ ForgotPassword)
                };
                
                return Page();
            }
        }

        public async Task<IActionResult> OnPostAsync()
        {

            if (!ModelState.IsValid)
            {
                return Page();
            }

            var clientIp = HttpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown";
            // Chuẩn hóa email: trim spaces, chuyển về lowercase để so sánh
            var normalizedEmail = Input.Email?.Trim().ToLowerInvariant() ?? string.Empty;

            var emailCacheKey = $"reset_password_email_{normalizedEmail}";
            var emailAttempts = _cache.Get<int>(emailCacheKey);
            
            if (emailAttempts >= MAX_ATTEMPTS_PER_EMAIL)
            {
                _logger.LogWarning(
                    "Giới hạn đặt lại mật khẩu đã bị vượt quá cho email: {Email} từ IP: {IP}. Số lần thử: {Attempts}",
                    normalizedEmail, clientIp, emailAttempts);
                ModelState.AddModelError(string.Empty, 
                    $"Bạn đã thử đặt lại mật khẩu quá nhiều lần. Vui lòng thử lại sau {TIME_WINDOW_MINUTES} phút.");
                return Page();
            }

            var ipCacheKey = $"reset_password_ip_{clientIp}";
            var ipAttempts = _cache.Get<int>(ipCacheKey);
            
            if (ipAttempts >= MAX_ATTEMPTS_PER_IP)
            {
                _logger.LogWarning(
                    "Giới hạn đặt lại mật khẩu đã bị vượt quá đối với IP: {IP}. Số lần thử: {Attempts}",
                    clientIp, ipAttempts);
                ModelState.AddModelError(string.Empty, 
                    $"Bạn đã thử quá nhiều lần. Vui lòng thử lại sau {TIME_WINDOW_MINUTES} phút.");
                return Page();
            }

            _logger.LogInformation(
                "Nỗ lực đặt lại mật khẩu cho email: {Email} từ IP: {IP}",
                normalizedEmail, clientIp);

            var user = await _userManager.FindByEmailAsync(Input.Email);
            
            // User không tồn tại
            if (user == null)
            {
 
                _cache.Set(emailCacheKey, emailAttempts + 1, TimeSpan.FromMinutes(TIME_WINDOW_MINUTES));
                _cache.Set(ipCacheKey, ipAttempts + 1, TimeSpan.FromMinutes(TIME_WINDOW_MINUTES));

                return RedirectToPage("./ResetPasswordConfirmation");
            }

            //  KIỂM TRA TOKEN ĐÃ ĐƯỢC SỬ DỤNG CHƯA 

            var tokenUsedKey = $"password_reset_token_used_{normalizedEmail}_{Input.Code}";
            
            // Kiểm tra trong cache xem token đã được đánh dấu là "đã sử dụng" chưa
            if (_cache.TryGetValue(tokenUsedKey, out bool _))
            {
                _logger.LogWarning(
                    "Token đặt lại mật khẩu đã được sử dụng cho email: {Email} từ IP: {IP}",
                    normalizedEmail, clientIp);
                ModelState.AddModelError(string.Empty, 
                    "Liên kết đặt lại mật khẩu đã được sử dụng. Vui lòng yêu cầu liên kết mới.");
                return Page();
            }

            // VERIFY TOKEN VÀ RESET PASSWORD 
            var result = await _userManager.ResetPasswordAsync(user, Input.Code, Input.Password);
            
            if (result.Succeeded)
            {
                // ĐÁNH DẤU TOKEN ĐÃ SỬ DỤNG 
                _cache.Set(tokenUsedKey, true, TimeSpan.FromMinutes(5));

                // Tăng rate limit counter 
                _cache.Set(emailCacheKey, emailAttempts + 1, TimeSpan.FromMinutes(TIME_WINDOW_MINUTES));
                _cache.Set(ipCacheKey, ipAttempts + 1, TimeSpan.FromMinutes(TIME_WINDOW_MINUTES));

                //  CẬP NHẬT THÔNG TIN USER 
                user.LastPasswordChangedAt = DateTime.UtcNow;
                
                user.MustChangePassword = false;

                await _userManager.UpdateAsync(user);

                _logger.LogInformation(
                    "Đặt lại mật khẩu thành công cho email: {Email} từ IP: {IP}",
                    normalizedEmail, clientIp);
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
                        "Email thông báo đặt lại mật khẩu đã được gửi tới: {Email}",
                        normalizedEmail);
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex,
                        "Gửi email thông báo đặt lại mật khẩu đến {Email} không thành công.",
                        normalizedEmail);
                }

                return RedirectToPage("./Login", new { email = Input.Email, message = "password_reset_success" });
            }

            //XỬ LÝ LỖI KHI RESET PASSWORD THẤT BẠI
            _cache.Set(emailCacheKey, emailAttempts + 1, TimeSpan.FromMinutes(TIME_WINDOW_MINUTES));
            _cache.Set(ipCacheKey, ipAttempts + 1, TimeSpan.FromMinutes(TIME_WINDOW_MINUTES));

            _logger.LogWarning(
                "Đặt lại mật khẩu thất bại cho email: {Email} từ IP: {IP}. Lỗi: {Errors}",
                normalizedEmail, clientIp, string.Join(", ", result.Errors.Select(e => e.Description)));


            foreach (var error in result.Errors)
            {
                ModelState.AddModelError(string.Empty, error.Description);
            }
            return Page();
        }
    }
}
