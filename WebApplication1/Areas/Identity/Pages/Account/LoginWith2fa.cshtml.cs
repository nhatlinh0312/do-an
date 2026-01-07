// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
#nullable disable

using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using System.ComponentModel.DataAnnotations;
using WebApplication1.Models.Entities;
using WebApplication1.Services.Interfaces;

namespace WebApplication1.Areas.Identity.Pages.Account
{
    public class LoginWith2faModel : PageModel
    {

        private readonly SignInManager<User> _signInManager;
        private readonly UserManager<User> _userManager;
        private readonly ILogger<LoginWith2faModel> _logger;
        private readonly ICartService _cartService;

        public LoginWith2faModel(
            SignInManager<User> signInManager,
            UserManager<User> userManager,
            ILogger<LoginWith2faModel> logger,
            ICartService cartService)
        {
            _signInManager = signInManager;
            _userManager = userManager;
            _logger = logger;
            _cartService = cartService;
        }

        [BindProperty]
        public InputModel Input { get; set; }
        public bool RememberMe { get; set; }
        public string ReturnUrl { get; set; }
        public class InputModel
        {

            [Required]
            [StringLength(7, ErrorMessage = "Mã {0} phải có ít nhất {2} và tối đa {1} ký tự.", MinimumLength = 6)]
            [DataType(DataType.Text)]
            [Display(Name = "Mã xác thực")]
            public string TwoFactorCode { get; set; }

            [Display(Name = "Nhớ thiết bị này")]
            public bool RememberMachine { get; set; }
        }

        public async Task<IActionResult> OnGetAsync(bool rememberMe, string returnUrl = null)
        {
            var user = await _signInManager.GetTwoFactorAuthenticationUserAsync();

            if (user == null)
            {
                // Nếu không tìm thấy user trong session 2FA, có nghĩa là:
                // - Người dùng truy cập trực tiếp URL này mà không qua bước đăng nhập
                // - Session 2FA đã hết hạn
                // -> Chuyển hướng về trang đăng nhập
                _logger.LogWarning("Không thể tải thông tin người dùng 2FA trên GET. Chuyển hướng về trang đăng nhập.");
                return RedirectToPage("./Login", new { ReturnUrl = returnUrl ?? Url.Content("~/") });
            }

            ReturnUrl = returnUrl ?? Url.Content("~/");
            RememberMe = rememberMe;

            return Page();
        }

        public async Task<IActionResult> OnPostAsync(bool rememberMe, string returnUrl = null)
        {
            if (!ModelState.IsValid)
            {
                return Page();
            }

            returnUrl = returnUrl ?? Url.Content("~/");

            var user = await _signInManager.GetTwoFactorAuthenticationUserAsync();
            if (user == null)
            {
                _logger.LogWarning("Không thể tải thông tin người dùng 2FA trên POST. Chuyển hướng về trang đăng nhập.");
                ModelState.AddModelError(string.Empty, "Phiên xác thực đã hết hạn, vui lòng đăng nhập lại.");
                return RedirectToPage("./Login", new { ReturnUrl = returnUrl });
            }
            var authenticatorCode = Input.TwoFactorCode.Replace(" ", string.Empty).Replace("-", string.Empty);

            var result = await _signInManager.TwoFactorAuthenticatorSignInAsync(
                authenticatorCode,
                isPersistent: false,     
                rememberClient: false); 

            var userId = await _userManager.GetUserIdAsync(user);

            if (result.Succeeded)
            {
                _logger.LogInformation("Người dùng với ID '{UserId}' đã đăng nhập bằng 2FA.", user.Id);

                try
                {
                    await _cartService.MergeCartAsync(user.Id);
                    _logger.LogInformation("Hợp nhất giỏ hàng thành công cho người dùng {UserId} sau 2FA", user.Id);
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Thất bại khi hợp nhất giỏ hàng cho người dùng {UserId} sau 2FA", user.Id);
                }

                HttpContext.Session.Clear();
                await HttpContext.Session.CommitAsync();

                // Chuyển hướng theo vai trò của người dùng
                var roles = await _userManager.GetRolesAsync(user);
                if (roles.Contains("Staff") || roles.Contains("Admin"))
                {
                    _logger.LogInformation("Người dùng Admin đã đăng nhập bằng 2FA, chuyển hướng đến trang quản trị");
                    return LocalRedirect("~/Admin/Dashboard");
                }
                else
                {
                    _logger.LogInformation("Người dùng Customer đã đăng nhập bằng 2FA, chuyển hướng về trang chủ");
                    return LocalRedirect(returnUrl);
                }
            }
            else if (result.IsLockedOut)
            {
                _logger.LogWarning("Tài khoản người dùng với ID '{UserId}' đã bị khóa.", user.Id);
                return RedirectToPage("./Lockout");
            }
            else
            {
                _logger.LogWarning("Mã xác thực không hợp lệ được nhập cho người dùng với ID '{UserId}'.", user.Id);
                ModelState.AddModelError(string.Empty, "Mã xác thực không hợp lệ.");
                return Page();
            }
        }
    }
}
