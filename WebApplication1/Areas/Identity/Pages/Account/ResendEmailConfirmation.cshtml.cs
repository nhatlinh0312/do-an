// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
#nullable disable

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.UI.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Caching.Memory;
using System;
using System.ComponentModel.DataAnnotations;
using System.Text;
using System.Text.Encodings.Web;
using WebApplication1.Models.Entities;

namespace WebApplication1.Areas.Identity.Pages.Account
{
    [AllowAnonymous]
    public class ResendEmailConfirmationModel : PageModel
    {
        private readonly UserManager<User> _userManager;
        private readonly IEmailSender _emailSender;
        private readonly IMemoryCache _memoryCache;
        private readonly ILogger<ResendEmailConfirmationModel> _logger;
        
        private static readonly TimeSpan ResendCooldown = TimeSpan.FromMinutes(2);

        private const int MAX_ATTEMPTS_PER_IP = 10; // Số lần yêu cầu gửi lại email xác nhận tối đa cho mỗi IP
        private const int TIME_WINDOW_MINUTES = 15;  // Khoảng thời gian (phút) cho việc giới hạn số lần hửt

        public ResendEmailConfirmationModel(
            UserManager<User> userManager, 
            IEmailSender emailSender, 
            IMemoryCache memoryCache,
            ILogger<ResendEmailConfirmationModel> logger)
        {
            _userManager = userManager;
            _emailSender = emailSender;
            _memoryCache = memoryCache;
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

        public void OnGet()
        {
        }

        public async Task<IActionResult> OnPostAsync()
        {
            if (!ModelState.IsValid)
            {
                return Page();
            }

            // Lấy địa chỉ IP của client để áp dụng rate limiting
            var clientIp = HttpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown";
            var normalizedEmail = Input.Email?.Trim().ToLowerInvariant() ?? string.Empty;
            var ipCacheKey = $"resend_email_confirmation_ip_{clientIp}";
            var ipAttempts = _memoryCache.Get<int>(ipCacheKey);
            
            if (ipAttempts >= MAX_ATTEMPTS_PER_IP)
            {
                _logger.LogWarning(
                    "Vượt quá giới hạn số lần gửi lại email xác nhận cho IP: {IP}. Số lần thử: {Attempts}",
                    clientIp, ipAttempts);
                ModelState.AddModelError(string.Empty, 
                    $"Bạn đã yêu cầu quá nhiều lần. Vui lòng thử lại sau {TIME_WINDOW_MINUTES} phút.");
                return Page();
            }
            _logger.LogInformation(
                "Yêu cầu gửi lại email xác nhận cho email: {Email} từ IP: {IP}",
                normalizedEmail, clientIp);

            var user = await _userManager.FindByEmailAsync(Input.Email);
            if (user == null)
            {
                _memoryCache.Set(ipCacheKey, ipAttempts + 1, TimeSpan.FromMinutes(TIME_WINDOW_MINUTES));
                ModelState.AddModelError(string.Empty, "Email xác minh đã được gửi. Vui lòng kiểm tra hộp thư của bạn.");
                return Page();
            }

            // Kiểm tra email đã được xác nhận chưa
            if (user.EmailConfirmed)
            {
                _logger.LogInformation(
                    "Nỗ lực gửi lại email xác nhận cho email đã được xác nhận: {Email} từ IP: {IP}",
                    normalizedEmail, clientIp);
                ModelState.AddModelError(string.Empty, "Email này đã được xác minh trước đó. Bạn có thể đăng nhập ngay bây giờ.");
                return Page();
            }

            // Kiểm tra cooldown (tránh spam email)
            if (IsInCooldown(Input.Email, out var remaining))
            {
                ModelState.AddModelError(string.Empty, $"Bạn vừa yêu cầu gửi lại. Vui lòng thử lại sau {Math.Ceiling(remaining.TotalSeconds)} giây.");
                return Page();
            }

            // Tạo token xác nhận email mới
            var userId = await _userManager.GetUserIdAsync(user);
            var code = await _userManager.GenerateEmailConfirmationTokenAsync(user);
            code = WebEncoders.Base64UrlEncode(Encoding.UTF8.GetBytes(code)); 
            // Tạo URL callback cho trang xác nhận email
            var callbackUrl = Url.Page(
                "/Account/ConfirmEmail",
                pageHandler: null,
                values: new { area = "Identity", userId = userId, code = code },
                protocol: Request.Scheme);

            // Tăng bộ đếm rate limit sau khi tạo token (để ngăn chặn spam token)
            _memoryCache.Set(ipCacheKey, ipAttempts + 1, TimeSpan.FromMinutes(TIME_WINDOW_MINUTES));

            // Gửi email xác nhận với nội dung HTML
            try
            {
                await _emailSender.SendEmailAsync(
                    Input.Email,
                    "Xác minh email tài khoản PickleBall Store",
                    BuildConfirmationEmailBody(user.FullName, HtmlEncoder.Default.Encode(callbackUrl)));

                _logger.LogInformation(
                    "Gửi lại email xác nhận thành công đến: {Email}",
                    normalizedEmail);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex,
                    "Thất bại khi gửi lại email xác nhận đến: {Email}",
                    normalizedEmail);
            }

            // Đặt cooldown cho email này (ngăn chặn spam)
            SetCooldown(Input.Email);
            ModelState.AddModelError(string.Empty, "Email xác minh đã được gửi. Vui lòng kiểm tra hộp thư của bạn.");
            return Page();
        }

        private static string BuildConfirmationEmailBody(string fullName, string encodedUrl)
        {
            var safeName = string.IsNullOrWhiteSpace(fullName) ? "bạn" : fullName;

            return $@"
<div style='font-family:Arial,sans-serif;font-size:14px;color:#2b2b2b;line-height:1.6;'>
    <p>Xin chào {safeName},</p>
    <p>Đây là email xác nhận lại dành cho tài khoản của bạn tại <strong>PickleBall Store</strong>. Vui lòng nhấp vào nút bên dưới để hoàn tất.</p>
    <p style='margin:24px 0;'>
        <a href='{encodedUrl}' style='display:inline-block;padding:12px 24px;background-color:#0d6efd;color:#ffffff;text-decoration:none;border-radius:6px;font-weight:600;'>
            Xác nhận tài khoản
        </a>
    </p>
    <p>Nếu nút trên không hoạt động, hãy sao chép đường dẫn sau và dán vào trình duyệt của bạn:</p>
    <p style='word-break:break-all;color:#0d6efd;margin-bottom:24px;'>{encodedUrl}</p>
    <p><strong>Lưu ý quan trọng:</strong></p>
    <ul>
        <li>Liên kết này sẽ hết hạn sau <strong>5 phút</strong>.</li>
        <li>Liên kết chỉ có thể sử dụng <strong>một lần duy nhất</strong>.</li>
        <li>Nếu bạn không yêu cầu việc này, hãy bỏ qua email.</li>
    </ul>
    <p>Trân trọng,<br/>Đội ngũ PickleBall Store</p>
</div>";
        }

        /// Kiểm tra xem email có đang trong thời gian cooldown hay không.
        private bool IsInCooldown(string email, out TimeSpan remaining)
        {
            remaining = TimeSpan.Zero;
            var key = BuildCacheKey(email);
            if (_memoryCache.TryGetValue(key, out DateTime lastSent))
            {
                var elapsed = DateTime.UtcNow - lastSent;
                if (elapsed < ResendCooldown)
                {
                    remaining = ResendCooldown - elapsed;
                    return true;
                }
            }
            return false;
        }

        /// Đặt cooldown cho email sau khi gửi email xác nhận.
        private void SetCooldown(string email)
        {
            var key = BuildCacheKey(email);
            _memoryCache.Set(key, DateTime.UtcNow, DateTimeOffset.UtcNow.AddMinutes(10));
        }

        /// Tạo cache key cho email để lưu trữ thông tin cooldown.
        private static string BuildCacheKey(string email) =>
            $"resend-email-confirm:{email?.ToLowerInvariant()}";
    }
}
