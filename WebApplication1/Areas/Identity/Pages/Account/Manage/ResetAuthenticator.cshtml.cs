// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
#nullable disable

using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using WebApplication1.Models.Entities;

namespace WebApplication1.Areas.Identity.Pages.Account.Manage
{

    public class ResetAuthenticatorModel : PageModel
    {
        private readonly UserManager<User> _userManager;
        private readonly SignInManager<User> _signInManager;
        private readonly ILogger<ResetAuthenticatorModel> _logger;

        public ResetAuthenticatorModel(
            UserManager<User> userManager,
            SignInManager<User> signInManager,
            ILogger<ResetAuthenticatorModel> logger)
        {
            _userManager = userManager;
            _signInManager = signInManager;
            _logger = logger;
        }

        [TempData]
        public string StatusMessage { get; set; }

        public async Task<IActionResult> OnGet()
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null)
            {
                return NotFound($"Không thể tải user với ID '{_userManager.GetUserId(User)}'.");
            }

            return Page();
        }

        public async Task<IActionResult> OnPostAsync()
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null)
            {
                return NotFound($"Không thể tải user với ID '{_userManager.GetUserId(User)}'.");
            }

            // Tắt 2FA  

            await _userManager.SetTwoFactorEnabledAsync(user, false);
            
            //  Reset authenticator key
            await _userManager.ResetAuthenticatorKeyAsync(user);
            
            var userId = await _userManager.GetUserIdAsync(user);
            
            _logger.LogInformation("Người dùng với ID '{UserId}' đã đặt lại khóa ứng dụng xác thực của họ.", user.Id);

            // Refresh authentication cookie
            await _signInManager.RefreshSignInAsync(user);
            
            // Set thông báo thành công
            StatusMessage = "Khóa xác thực của bạn đã được đặt lại. Bạn cần cấu hình lại ứng dụng xác thực bằng khóa mới.";

            return RedirectToPage("./EnableAuthenticator");
        }
    }
}
