// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
#nullable disable

using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.UI.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Caching.Memory;
using System.ComponentModel.DataAnnotations;
using System.Text;
using System.Text.Encodings.Web;
using WebApplication1.Models.Entities;

namespace WebApplication1.Areas.Identity.Pages.Account
{

    public class ForgotPasswordModel : PageModel
    {
        private readonly UserManager<User> _userManager;
        private readonly IEmailSender _emailSender;
        private readonly IMemoryCache _cache;        
        private readonly ILogger<ForgotPasswordModel> _logger;
        private const int MAX_ATTEMPTS_PER_EMAIL = 3;
        
        private const int MAX_ATTEMPTS_PER_IP = 5;

        private const int TIME_WINDOW_MINUTES = 15;

        public ForgotPasswordModel(
            UserManager<User> userManager, 
            IEmailSender emailSender,
            IMemoryCache cache,
            ILogger<ForgotPasswordModel> logger)
        {
            _userManager = userManager;
            _emailSender = emailSender;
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
        }

        public async Task<IActionResult> OnPostAsync()
        {
            //  VALIDATE MODELSTATE 
            if (!ModelState.IsValid)
            {
                return Page();
            }

            // RATE LIMITING - CHỐNG SPAM/ABUSE 
            var clientIp = HttpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown";
            // Chuẩn hóa email
            var normalizedEmail = Input.Email?.Trim().ToLowerInvariant() ?? string.Empty;

            // RATE LIMITING Kiểm tra per email
            var emailCacheKey = $"forgot_password_email_{normalizedEmail}";
            var emailAttempts = _cache.Get<int>(emailCacheKey);

            if (emailAttempts >= MAX_ATTEMPTS_PER_EMAIL)
            {
                _logger.LogWarning(
                    "Giới hạn đặt lại mật khẩu đã bị vượt quá cho email: {Email} từ IP: {IP}. Số lần thử: {Attempts}",
                    normalizedEmail, clientIp, emailAttempts);

                return RedirectToPage("./ForgotPasswordConfirmation");
            }

            // RATE LIMITING Kiểm tra per IP
            var ipCacheKey = $"forgot_password_ip_{clientIp}";
            var ipAttempts = _cache.Get<int>(ipCacheKey);
            
            if (ipAttempts >= MAX_ATTEMPTS_PER_IP)
            {
                _logger.LogWarning(
                    "Password reset rate limit exceeded for IP: {IP}. Attempts: {Attempts}",
                    clientIp, ipAttempts);

                ModelState.AddModelError(string.Empty, 
                    $"Bạn đã yêu cầu quá nhiều lần. Vui lòng thử lại sau {TIME_WINDOW_MINUTES} phút.");
                return Page();
            }

            _logger.LogInformation(
                "Password reset requested for email: {Email} from IP: {IP}",
                normalizedEmail, clientIp);

            // TÌM USER THEO EMAIL 
            var user = await _userManager.FindByEmailAsync(Input.Email);
            
            // User không tồn tại
            if (user == null)
            {
                _cache.Set(emailCacheKey, emailAttempts + 1, TimeSpan.FromMinutes(TIME_WINDOW_MINUTES));
                _cache.Set(ipCacheKey, ipAttempts + 1, TimeSpan.FromMinutes(TIME_WINDOW_MINUTES));
                
                return RedirectToPage("./ForgotPasswordConfirmation");
            }

            // KIỂM TRA EMAIL ĐÃ ĐƯỢC XÁC NHẬN CHƯA 
            if (!(await _userManager.IsEmailConfirmedAsync(user)))
            {
                _logger.LogWarning(
                    "Đã cố gắng đặt lại mật khẩu cho email chưa xác nhận: {Email} từ IP: {IP}",
                    normalizedEmail, clientIp);

                _cache.Set(emailCacheKey, emailAttempts + 1, TimeSpan.FromMinutes(TIME_WINDOW_MINUTES));
                _cache.Set(ipCacheKey, ipAttempts + 1, TimeSpan.FromMinutes(TIME_WINDOW_MINUTES));

                return RedirectToPage("./ForgotPasswordConfirmation");
            }

            // TẠO PASSWORD RESET TOKEN 
            var code = await _userManager.GeneratePasswordResetTokenAsync(user);
            
            code = WebEncoders.Base64UrlEncode(Encoding.UTF8.GetBytes(code));
            
            var callbackUrl = Url.Page(
                "/Account/ResetPassword",
                pageHandler: null,
                values: new { area = "Identity", code, email = Input.Email },
                protocol: Request.Scheme);

            // TĂNG RATE LIMIT COUNTER 

            _cache.Set(emailCacheKey, emailAttempts + 1, TimeSpan.FromMinutes(TIME_WINDOW_MINUTES));
            _cache.Set(ipCacheKey, ipAttempts + 1, TimeSpan.FromMinutes(TIME_WINDOW_MINUTES));

            var emailBody = $@"
                <div style='font-family: Arial, sans-serif; max-width: 600px; margin: 0 auto;'>
                    <h2 style='color: #ce010b;'>Đặt Lại Mật Khẩu</h2>
                    <p>Xin chào,</p>
                    <p>Chúng tôi nhận được yêu cầu đặt lại mật khẩu cho tài khoản của bạn.</p>
                    <p>Vui lòng nhấp vào liên kết bên dưới để đặt lại mật khẩu:</p>
                    <p style='margin: 20px 0;'>
                        <a href='{HtmlEncoder.Default.Encode(callbackUrl)}' 
                           style='background-color: #ce010b; color: white; padding: 12px 24px; 
                                  text-decoration: none; border-radius: 5px; display: inline-block;'>
                            Đặt Lại Mật Khẩu
                        </a>
                    </p>
                    <p>Hoặc sao chép và dán liên kết sau vào trình duyệt:</p>
                    <p style='word-break: break-all; color: #666;'>{HtmlEncoder.Default.Encode(callbackUrl)}</p>
                    <p><strong>Lưu ý quan trọng:</strong></p>
                    <ul>
                        <li>Liên kết này sẽ hết hạn sau <strong>5 phút</strong>.</li>
                        <li>Liên kết chỉ có thể sử dụng <strong>một lần duy nhất</strong>.</li>
                        <li>Nếu bạn không yêu cầu đặt lại mật khẩu, vui lòng bỏ qua email này.</li>
                    </ul>
                    <p>Nếu bạn không yêu cầu đặt lại mật khẩu, vui lòng bỏ qua email này.</p>
                    <hr style='border: none; border-top: 1px solid #eee; margin: 20px 0;' />
                    <p style='color: #999; font-size: 12px;'>
                        Email này được gửi tự động, vui lòng không trả lời.
                    </p>
                </div>";
            try
            {
                await _emailSender.SendEmailAsync(
                    Input.Email,
                    "Đặt Lại Mật Khẩu - PickleBall Store",
                    emailBody);

                _logger.LogInformation(
                    "Email đặt lại mật khẩu đã được gửi thành công đến: {Email}",
                    normalizedEmail);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex,
                    "Failed to send password reset email to: {Email}",
                    normalizedEmail);
                
            }

            return RedirectToPage("./ForgotPasswordConfirmation");
        }
    }
}
