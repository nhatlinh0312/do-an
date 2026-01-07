// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
#nullable disable

using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Caching.Memory;
using System.Linq;
using System.Text;
using WebApplication1.Models.Entities;

namespace WebApplication1.Areas.Identity.Pages.Account
{
    public class ConfirmEmailModel : PageModel
    {

        private readonly UserManager<User> _userManager;
        private readonly IMemoryCache _cache;
        private readonly ILogger<ConfirmEmailModel> _logger;

        private const int MAX_ATTEMPTS_PER_USER = 10;
        private const int MAX_ATTEMPTS_PER_IP = 20;
        private const int TIME_WINDOW_MINUTES = 15;

        public ConfirmEmailModel(
            UserManager<User> userManager,
            IMemoryCache cache,
            ILogger<ConfirmEmailModel> logger)
        {
            _userManager = userManager;
            _cache = cache;
            _logger = logger;
        }

        [TempData]
        public string StatusMessage { get; set; }

        public async Task<IActionResult> OnGetAsync(string userId, string code)
        {
            if (userId == null || code == null)
            {
                return RedirectToPage("/Index");
            }
            var clientIp = HttpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown";

            var userCacheKey = $"confirm_email_user_{userId}";
            var userAttempts = _cache.Get<int>(userCacheKey);
            
            if (userAttempts >= MAX_ATTEMPTS_PER_USER)
            {
                _logger.LogWarning(
                    "Vượt quá giới hạn số lần xác nhận email cho userId: {UserId} từ IP: {IP}. Số lần thử: {Attempts}",
                    userId, clientIp, userAttempts);
                StatusMessage = "Bạn đã thử xác nhận quá nhiều lần. Vui lòng yêu cầu email xác nhận mới.";
                return Page();
            }

            var ipCacheKey = $"confirm_email_ip_{clientIp}";
            var ipAttempts = _cache.Get<int>(ipCacheKey);
            
            if (ipAttempts >= MAX_ATTEMPTS_PER_IP)
            {
                _logger.LogWarning(
                    "Vượt quá giới hạn số lần xác nhận email cho IP: {IP}. Số lần thử: {Attempts}",
                    clientIp, ipAttempts);
                StatusMessage = "Bạn đã thử quá nhiều lần. Vui lòng thử lại sau 15 phút.";
                return Page();
            }

            _cache.Set(userCacheKey, userAttempts + 1, TimeSpan.FromMinutes(TIME_WINDOW_MINUTES));
            _cache.Set(ipCacheKey, ipAttempts + 1, TimeSpan.FromMinutes(TIME_WINDOW_MINUTES));

            var user = await _userManager.FindByIdAsync(userId);
            if (user == null)
            {
                _logger.LogWarning(
                    "Nỗ lực xác nhận email cho userId không tồn tại: {UserId} từ IP: {IP}",
                    userId, clientIp);
                StatusMessage = "Liên kết xác nhận không hợp lệ hoặc đã hết hạn.";
                return Page();
            }

            var tokenUsedKey = $"email_confirmation_token_used_{userId}_{code}";
            if (_cache.TryGetValue(tokenUsedKey, out bool _))
            {
                _logger.LogWarning(
                    "Token xác nhận email đã được sử dụng cho userId: {UserId} từ IP: {IP}",
                    userId, clientIp);
                StatusMessage = "Liên kết xác nhận đã được sử dụng. Vui lòng yêu cầu email xác nhận mới.";
                return Page();
            }

            if (await _userManager.IsEmailConfirmedAsync(user))
            {
                _logger.LogInformation(
                    "Nỗ lực xác nhận email đã được xác nhận trước đó. UserId: {UserId}, IP: {IP}",
                    userId, clientIp);
                StatusMessage = "Email này đã được xác nhận trước đó.";
                return Page();
            }

            code = Encoding.UTF8.GetString(WebEncoders.Base64UrlDecode(code));
            
            var result = await _userManager.ConfirmEmailAsync(user, code);
            
            if (result.Succeeded)
            {
                _cache.Set(tokenUsedKey, true, TimeSpan.FromMinutes(5));
                
                _logger.LogInformation(
                    "Xác nhận email thành công. UserId: {UserId}, Email: {Email}, IP: {IP}",
                    userId, user.Email, clientIp);
                StatusMessage = "Tài khoản đã được xác minh.";
            }
            else
            {
                _logger.LogWarning(
                    "Xác nhận email thất bại. UserId: {UserId}, IP: {IP}, Lỗi: {Errors}",
                    userId, clientIp, string.Join(", ", result.Errors.Select(e => e.Description)));
                StatusMessage = "Liên kết xác nhận không hợp lệ hoặc đã hết hạn. Vui lòng yêu cầu email xác nhận mới.";
            }
            
            return Page();
        }
    }
}
