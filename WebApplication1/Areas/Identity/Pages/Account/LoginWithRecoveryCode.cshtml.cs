// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
#nullable disable

using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using System.ComponentModel.DataAnnotations;
using System.Text;
using Microsoft.AspNetCore.WebUtilities;
using WebApplication1.Models.Entities;

namespace WebApplication1.Areas.Identity.Pages.Account
{
    public class LoginWithRecoveryCodeModel : PageModel
    {
        private readonly SignInManager<User> _signInManager;
        private readonly ILogger<LoginWithRecoveryCodeModel> _logger;

        public LoginWithRecoveryCodeModel(SignInManager<User> signInManager, ILogger<LoginWithRecoveryCodeModel> logger)
        {
            _signInManager = signInManager;
            _logger = logger;
        }

        [BindProperty]
        public InputModel Input { get; set; }

        public string ReturnUrl { get; set; }

        public class InputModel
        {
            [Required]
            [DataType(DataType.Text)]
            [Display(Name = "Mã khôi phục")]
            public string RecoveryCode { get; set; }
        }

  
        public async Task<IActionResult> OnGetAsync(string returnUrl = null)
        {
            // Người dùng phải đã đi qua bước nhập username/password hoặc LoginWith2fa trước đó.
            // SignInManager lưu trữ thông tin user trong session tạm thời để sử dụng ở bước 2FA này.
            var user = await _signInManager.GetTwoFactorAuthenticationUserAsync();

            if (user == null)
            {
                // Nếu không tìm thấy user trong session 2FA, có nghĩa là:
                // - Người dùng truy cập trực tiếp URL này mà không qua bước đăng nhập
                // - Session 2FA đã hết hạn
                // -> Chuyển hướng về trang đăng nhập
                _logger.LogWarning("Không thể tải thông tin người dùng 2FA cho đăng nhập bằng mã khôi phục. UserId: null");
                return RedirectToPage("./Login");
            }

            ReturnUrl = returnUrl ?? Url.Content("~/");

            return Page();
        }

        public async Task<IActionResult> OnPostAsync(string returnUrl = null)
        {
            if (!ModelState.IsValid)
            {
                return Page();
            }

            // Lấy thông tin user từ session 2FA 
            var user = await _signInManager.GetTwoFactorAuthenticationUserAsync();
            if (user == null)
            {
                // Nếu không tìm thấy user trong session 2FA, có nghĩa là session đã hết hạn
                // -> Chuyển hướng về trang đăng nhập
                _logger.LogWarning("Không thể tải thông tin người dùng 2FA cho đăng nhập bằng mã khôi phục (POST). UserId: null");
                return RedirectToPage("./Login");
            }

            returnUrl ??= Url.Content("~/");

            var recoveryCode = Input.RecoveryCode.Replace(" ", string.Empty);

            var result = await _signInManager.TwoFactorRecoveryCodeSignInAsync(recoveryCode);

            if (result.Succeeded)
            {
                _logger.LogInformation("Người dùng với ID '{UserId}' đã đăng nhập bằng mã khôi phục.", user.Id);
                return LocalRedirect(returnUrl);
            }
            if (result.IsLockedOut)
            {
                _logger.LogWarning("Tài khoản người dùng với ID '{UserId}' đã bị khóa.", user.Id);
                return RedirectToPage("./Lockout");
            }
            else
            {
                _logger.LogWarning("Mã khôi phục không hợp lệ được nhập cho người dùng với ID '{UserId}'.", user.Id);
                ModelState.AddModelError(string.Empty, "Mã khôi phục không hợp lệ.");
                return Page();
            }
        }
    }
}


