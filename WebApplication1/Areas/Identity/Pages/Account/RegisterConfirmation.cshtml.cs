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
using System.Text;
using System.Text.Encodings.Web;
using WebApplication1.Models.Entities;

namespace WebApplication1.Areas.Identity.Pages.Account
{
    [AllowAnonymous]
    public class RegisterConfirmationModel : PageModel
    {
        private readonly UserManager<User> _userManager;
        private readonly IEmailSender _sender;
        private readonly IMemoryCache _memoryCache;

        private static readonly TimeSpan ResendCooldown = TimeSpan.FromMinutes(2);
        public RegisterConfirmationModel(UserManager<User> userManager, IEmailSender sender, IMemoryCache memoryCache)
        {
            _userManager = userManager;
            _sender = sender;
            _memoryCache = memoryCache;
        }

        public string Email { get; set; }

        public bool DisplayConfirmAccountLink { get; set; }

        public string EmailConfirmationUrl { get; set; }

        [TempData]
        public string StatusMessage { get; set; }

        public string ReturnUrl { get; set; }

        public async Task<IActionResult> OnGetAsync(string email, string returnUrl = null)
        {
            if (email == null)
            {
                return RedirectToPage("/Index");
            }
            ReturnUrl = returnUrl ?? Url.Content("~/");

            var user = await _userManager.FindByEmailAsync(email);
            if (user == null)
            {
                return NotFound($"Không thể tải người dùng với email '{email}'.");
            }

            Email = email;

            DisplayConfirmAccountLink = false;

            if (DisplayConfirmAccountLink)
            {
                var userId = await _userManager.GetUserIdAsync(user);
                var code = await _userManager.GenerateEmailConfirmationTokenAsync(user);
                code = WebEncoders.Base64UrlEncode(Encoding.UTF8.GetBytes(code));
                EmailConfirmationUrl = Url.Page(
                    "/Account/ConfirmEmail",
                    pageHandler: null,
                    values: new { area = "Identity", userId = userId, code = code, returnUrl = ReturnUrl },
                    protocol: Request.Scheme);
            }

            return Page(); 
        }

        public async Task<IActionResult> OnPostResendAsync(string email, string returnUrl = null)
        {
            returnUrl ??= Url.Content("~/");

            if (string.IsNullOrWhiteSpace(email))
            {
                StatusMessage = "Không tìm thấy email hợp lệ. Vui lòng đăng ký lại.";
                return RedirectToPage("/Index");
            }

            var user = await _userManager.FindByEmailAsync(email);
            if (user == null)
            {
                StatusMessage = "Email không tồn tại trong hệ thống. Vui lòng kiểm tra lại.";
                return RedirectToPage(new { email, returnUrl });
            }

            if (user.EmailConfirmed)
            {
                StatusMessage = "Tài khoản đã được xác minh trước đó. Bạn có thể đăng nhập ngay bây giờ.";
                return RedirectToPage("Login");
            }

            if (IsInCooldown(email, out var remaining))
            {
                StatusMessage = $"Bạn đã yêu cầu gửi lại gần đây. Vui lòng thử lại sau {Math.Ceiling(remaining.TotalSeconds)} giây.";
                return RedirectToPage(new { email, returnUrl });
            }

            var userId = await _userManager.GetUserIdAsync(user);
            var code = await _userManager.GenerateEmailConfirmationTokenAsync(user);
            code = WebEncoders.Base64UrlEncode(Encoding.UTF8.GetBytes(code)); 
            var callbackUrl = Url.Page(
                "/Account/ConfirmEmail",
                pageHandler: null,
                values: new { area = "Identity", userId = userId, code = code, returnUrl = returnUrl },
                protocol: Request.Scheme);
            await _sender.SendEmailAsync(
                email,
                "Xác nhận email tài khoản PickleBall Store",
                BuildConfirmationEmailBody(user.FullName, HtmlEncoder.Default.Encode(callbackUrl)));
            SetCooldown(email);
            StatusMessage = "Email xác nhận đã được gửi lại. Vui lòng kiểm tra hộp thư.";
            return RedirectToPage(new { email, returnUrl });
        }

        private static string BuildConfirmationEmailBody(string fullName, string encodedUrl)
        {
            var safeName = string.IsNullOrWhiteSpace(fullName) ? "bạn" : fullName;

            return $@"
<div style='font-family:Arial,sans-serif;font-size:14px;color:#2b2b2b;line-height:1.6;'>
    <p>Xin chào {safeName},</p>
    <p>Chúng tôi nhận được yêu cầu gửi email xác nhận cho tài khoản <strong>PickleBall Store</strong>. Vui lòng hoàn tất xác minh bằng nút bên dưới.</p>
    <p style='margin:24px 0;'>
        <a href='{encodedUrl}' style='display:inline-block;padding:12px 24px;background-color:#0d6efd;color:#ffffff;text-decoration:none;border-radius:6px;font-weight:600;'>
            Xác nhận tài khoản
        </a>
    </p>
    <p>Nếu nút trên không hoạt động, hãy sao chép đường dẫn sau và dán vào trình duyệt của bạn:</p>
    <p style='word-break:break-all;color:#0d6efd;margin-bottom:24px;'>{encodedUrl}</p>
    <p>Nếu bạn không thực hiện yêu cầu này, vui lòng bỏ qua email hoặc liên hệ với chúng tôi để được hỗ trợ.</p>
    <p>Trân trọng,<br/>Đội ngũ PickleBall Store</p>
</div>";
        }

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
            // Lưu thời gian gửi email cuối cùng, cache sẽ hết hạn sau 10 phút
            _memoryCache.Set(key, DateTime.UtcNow, DateTimeOffset.UtcNow.AddMinutes(10));
        }
        /// Tạo cache key cho email để lưu trữ thông tin cooldown.
        private static string BuildCacheKey(string email) =>
            $"register-confirm-resend:{email?.ToLowerInvariant()}";
    }
}
