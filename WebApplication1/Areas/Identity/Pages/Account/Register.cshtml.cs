// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
#nullable disable

using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.UI.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using System.Text;
using System.Text.Encodings.Web;
using WebApplication1.Data;
using WebApplication1.Models.Entities;

namespace WebApplication1.Areas.Identity.Pages.Account
{

    public class RegisterModel : PageModel
    {
        private readonly SignInManager<User> _signInManager;
        
        private readonly UserManager<User> _userManager;
        
        private readonly IUserStore<User> _userStore;
        
        private readonly IUserEmailStore<User> _emailStore;
        private readonly ILogger<RegisterModel> _logger;
        
        private readonly IEmailSender _emailSender;
        private readonly RoleManager<IdentityRole> _roleManager;
        
        private readonly IMemoryCache _cache;
        private readonly ApplicationDbContext _context;
        private const int MAX_ATTEMPTS_PER_IP = 5;
        private const int TIME_WINDOW_MINUTES = 15;
        public RegisterModel(
            UserManager<User> userManager,         
            IUserStore<User> userStore,        
            SignInManager<User> signInManager, 
            ILogger<RegisterModel> logger, 
            IEmailSender emailSender,   
            RoleManager<IdentityRole> roleManager, 
            IMemoryCache cache, 
            ApplicationDbContext context)   
        {
            _userManager = userManager;
            _userStore = userStore;
            _emailStore = GetEmailStore();                  

            _signInManager = signInManager;
            _logger = logger;
            _emailSender = emailSender;
            _roleManager = roleManager;
            _cache = cache;
            _context = context;
        }

        [BindProperty]
        public InputModel Input { get; set; }
        public string ReturnUrl { get; set; }

        public IList<AuthenticationScheme> ExternalLogins { get; set; }

        public class InputModel
        {
            [Required]
            [EmailAddress]
            [Display(Name = "Email")]
            public string Email { get; set; }

            [Required]
            [Display(Name = "Họ tên")]
            public string FullName { get; set; }

            [Required]
            [StringLength(100, ErrorMessage = "{0} phải có ít nhất {2} ký tự và nhiều nhất {1} ký tự.", MinimumLength = 8)]
            [DataType(DataType.Password)]
            [Display(Name = "Password")]
            public string Password { get; set; }

            [DataType(DataType.Password)]
            [Display(Name = "Confirm password")]
            [Compare("Password", ErrorMessage = "Mật khẩu và mật khẩu xác nhận không khớp nhau.")]
            public string ConfirmPassword { get; set; }
        }

        public async Task OnGetAsync(string returnUrl = null)
        {
            ReturnUrl = returnUrl;
            ExternalLogins = (await _signInManager.GetExternalAuthenticationSchemesAsync()).ToList();
        }

        public async Task<IActionResult> OnPostAsync(string returnUrl = null)
        {
            returnUrl ??= Url.Content("~/");
            ExternalLogins = (await _signInManager.GetExternalAuthenticationSchemesAsync()).ToList();

            var clientIp = HttpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown";
            var normalizedEmail = Input?.Email?.Trim().ToLowerInvariant() ?? string.Empty;
            var ipCacheKey = $"register_ip_{clientIp}";
            var ipAttempts = _cache.Get<int>(ipCacheKey);

            if (ipAttempts >= MAX_ATTEMPTS_PER_IP)
            {
                _logger.LogWarning(
                    "Giới hạn đăng ký đã bị vượt quá đối với IP: {IP}. Số lần thử: {Attempts}",
                    clientIp, ipAttempts);
                ModelState.AddModelError(string.Empty, 
                    $"Bạn đã đăng ký quá nhiều lần. Vui lòng thử lại sau {TIME_WINDOW_MINUTES} phút.");
                return Page();
            }

            var updatedAttempts = ipAttempts + 1;
            _cache.Set(ipCacheKey, updatedAttempts, TimeSpan.FromMinutes(TIME_WINDOW_MINUTES));

            if (ModelState.IsValid)
            {
                _logger.LogInformation(
                    "Nỗ lực đăng ký với email: {Email} từ IP: {IP}",
                    normalizedEmail, clientIp);

                var existingUser = await _context.Users
                    .IgnoreQueryFilters()
                    .FirstOrDefaultAsync(u => u.NormalizedEmail == Input.Email.ToUpperInvariant() || 
                                             u.NormalizedUserName == Input.Email.ToUpperInvariant());
                if (existingUser != null)
                {

                    var isAnonymized = existingUser.Email != null && existingUser.Email.Contains("@anonymized.local");
                    var isDeleted = existingUser.IsDeleted;
                    var isEmailNotConfirmed = !existingUser.EmailConfirmed;

                    if (!isAnonymized && !isDeleted && existingUser.EmailConfirmed)
                    {
                        ModelState.AddModelError(string.Empty, "Email này đã được sử dụng. Vui lòng sử dụng email khác hoặc đăng nhập.");
                        _logger.LogWarning(
                            "Đăng ký bị chặn – email đã tồn tại và đã được xác nhận: {Email} từ IP: {IP}",
                            normalizedEmail, clientIp);
                        return Page();
                    }
                    
                    if (isEmailNotConfirmed && !isDeleted)
                    {
                        _logger.LogInformation(
                            "Đã tìm thấy người dùng chưa xác nhận email với địa chỉ: {Email}. Đang xóa để cho phép đăng ký lại. IP: {IP}",
                            normalizedEmail, clientIp);
                        
                        var deleteResult = await _userManager.DeleteAsync(existingUser);
                        if (!deleteResult.Succeeded)
                        {
                            _logger.LogError(
                                "Không thể xóa người dùng chưa xác nhận email với địa chỉ: {Email}. Lỗi: {Errors}",
                                normalizedEmail, string.Join(", ", deleteResult.Errors.Select(e => e.Description)));
                        }
                        else
                        {
                            _logger.LogInformation(
                                "Đã xóa thành công người dùng chưa xác nhận email với địa chỉ: {Email} để cho phép đăng ký lại. IP: {IP}",
                                normalizedEmail, clientIp);
                        }
                    }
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
                            "Đã cập nhật email của người dùng đã được ẩn danh/hủy kích hoạt từ {OldEmail} thành {NewEmail} để cho phép đăng ký lại. IP: {IP}",
                            normalizedEmail, newAnonymizedEmail, clientIp);
                    }
                }

                var user = CreateUser();

                await _userStore.SetUserNameAsync(user, Input.Email, CancellationToken.None);
                await _emailStore.SetEmailAsync(user, Input.Email, CancellationToken.None);

                user.FullName = Input.FullName;

                var result = await _userManager.CreateAsync(user, Input.Password);

                if (result.Succeeded)
                {
                    _logger.LogInformation(
                        "Người dùng đã tạo một tài khoản mới với mật khẩu. Email: {Email}, IP: {IP}",
                        normalizedEmail, clientIp);

                    await _userManager.AddToRoleAsync(user, "Customer");

                    var userId = await _userManager.GetUserIdAsync(user);
                    var code = await _userManager.GenerateEmailConfirmationTokenAsync(user);

                    code = WebEncoders.Base64UrlEncode(Encoding.UTF8.GetBytes(code));

                    var callbackUrl = Url.Page(
                        "/Account/ConfirmEmail",
                        pageHandler: null,
                        values: new { area = "Identity", userId = userId, code = code, returnUrl = returnUrl },
                        protocol: Request.Scheme);

                    var encodedUrl = HtmlEncoder.Default.Encode(callbackUrl);

                    try
                    {
                    await _emailSender.SendEmailAsync(
                        Input.Email,
                        "Xác nhận email tài khoản PickleBall Store",
                        BuildConfirmationEmailBody(Input.FullName, encodedUrl));
                        _logger.LogInformation(
                            "Email xác nhận đã được gửi thành công tới: {Email}",
                            normalizedEmail);
                    }
                    catch (Exception ex)
                    {
                        _logger.LogError(ex,
                            "Gửi email xác nhận đến {Email} không thành công.",
                            normalizedEmail);
                    }

                    if (_userManager.Options.SignIn.RequireConfirmedAccount)
                    {
                        return RedirectToPage("RegisterConfirmation", new { email = Input.Email, returnUrl = returnUrl });
                    }
                    else
                    {
                        await _signInManager.SignInAsync(user, isPersistent: false);
                        return LocalRedirect(returnUrl);
                    }
                }
                else
                {
                    _cache.Set(ipCacheKey, ipAttempts + 1, TimeSpan.FromMinutes(TIME_WINDOW_MINUTES));
                    
                    var duplicateError = result.Errors.FirstOrDefault(e => 
                        e.Code == "DuplicateUserName" ||      
                        e.Code == "DuplicateEmail" ||   
                        e.Description.Contains("already taken") ||
                        e.Description.Contains("is already taken"));
                    
                    if (duplicateError != null)
                    {
                        var duplicateUser = await _context.Users
                            .IgnoreQueryFilters()
                            .FirstOrDefaultAsync(u => u.NormalizedEmail == Input.Email.ToUpperInvariant() || 
                                                     u.NormalizedUserName == Input.Email.ToUpperInvariant());
                        
                        if (duplicateUser != null)
                        {
                            // Kiểm tra lại trạng thái của duplicate user
                            var isAnonymized = duplicateUser.Email != null && duplicateUser.Email.Contains("@anonymized.local");
                            var isDeleted = duplicateUser.IsDeleted;
                            var isEmailNotConfirmed = !duplicateUser.EmailConfirmed;

                            if (isEmailNotConfirmed && !isDeleted)
                            {
                                _logger.LogInformation(
                                    "Retry: Tìm thấy người dùng chưa xác nhận email với địa chỉ: {Email}. Đang xóa để cho phép đăng ký lại. IP: {IP}",
                                    normalizedEmail, clientIp);
                                
                                var deleteResult = await _userManager.DeleteAsync(duplicateUser);
                                if (!deleteResult.Succeeded)
                                {
                                    _logger.LogError(
                                        "Retry: Không thể xóa người dùng chưa xác nhận email với địa chỉ: {Email}. Lỗi: {Errors}",
                                        normalizedEmail, string.Join(", ", deleteResult.Errors.Select(e => e.Description)));
                                }
                                else
                                {
                                    _logger.LogInformation(
                                        "Retry: Đã xóa thành công người dùng chưa xác nhận email với địa chỉ: {Email} để cho phép đăng ký lại. IP: {IP}",
                                        normalizedEmail, clientIp);
                                    
                                    user = CreateUser();
                                    await _userStore.SetUserNameAsync(user, Input.Email, CancellationToken.None);
                                    await _emailStore.SetEmailAsync(user, Input.Email, CancellationToken.None);
                                    user.FullName = Input.FullName;
                                    
                                    result = await _userManager.CreateAsync(user, Input.Password);

                                    if (result.Succeeded)
                                    {
                                        _cache.Set(ipCacheKey, ipAttempts + 1, TimeSpan.FromMinutes(TIME_WINDOW_MINUTES));

                                        _logger.LogInformation(
                                            "Người dùng đã tạo một tài khoản mới với mật khẩu sau khi xóa người dùng chưa xác nhận email. Email: {Email}, IP: {IP}",
                                            normalizedEmail, clientIp);

                                        await _userManager.AddToRoleAsync(user, "Customer");
                                        var userId = await _userManager.GetUserIdAsync(user);

                                        var code = await _userManager.GenerateEmailConfirmationTokenAsync(user);
                                        code = WebEncoders.Base64UrlEncode(Encoding.UTF8.GetBytes(code));
                                        var callbackUrl = Url.Page(
                                            "/Account/ConfirmEmail",
                                            pageHandler: null,
                                            values: new { area = "Identity", userId = userId, code = code, returnUrl = returnUrl },
                                            protocol: Request.Scheme);

                                        var encodedUrl = HtmlEncoder.Default.Encode(callbackUrl);
                                        
                                        try
                                        {
                                            await _emailSender.SendEmailAsync(
                                                Input.Email,
                                                "Xác nhận email tài khoản PickleBall Store",
                                                BuildConfirmationEmailBody(Input.FullName, encodedUrl));
                                                
                                            _logger.LogInformation(
                                                "Email xác nhận đã được gửi thành công tới: {Email}",
                                                normalizedEmail);
                                        }
                                        catch (Exception ex)
                                        {
                                            _logger.LogError(ex,
                                                "Gửi email xác nhận đến {Email} không thành công.",
                                                normalizedEmail);
                                        }

                                        if (_userManager.Options.SignIn.RequireConfirmedAccount)
                                        {
                                            return RedirectToPage("RegisterConfirmation", new { email = Input.Email, returnUrl = returnUrl });
                                        }
                                        else
                                        {
                                            await _signInManager.SignInAsync(user, isPersistent: false);
                                            return LocalRedirect(returnUrl);
                                        }
                                    }
                                }
                            }
                            // RETRY CASE 2: User đã bị anonymize/deleted -> Cập nhật email và thử tạo lại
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
                                    "Retry: Đã cập nhật email của người dùng đã được ẩn danh/hủy kích hoạt từ {OldEmail} thành {NewEmail} để cho phép đăng ký lại. IP: {IP}",
                                    normalizedEmail, newAnonymizedEmail, clientIp);
                                user = CreateUser();
                                await _userStore.SetUserNameAsync(user, Input.Email, CancellationToken.None);
                                await _emailStore.SetEmailAsync(user, Input.Email, CancellationToken.None);
                                user.FullName = Input.FullName;
                                
                                result = await _userManager.CreateAsync(user, Input.Password);
                                
                                if (result.Succeeded)
                                {
                                    _cache.Set(ipCacheKey, ipAttempts + 1, TimeSpan.FromMinutes(TIME_WINDOW_MINUTES));

                                    _logger.LogInformation(
                                        "Người dùng đã tạo một tài khoản mới với mật khẩu sau khi cập nhật email của người dùng đã được ẩn danh/hủy kích hoạt. Email: {Email}, IP: {IP}",
                                        normalizedEmail, clientIp);

                                    await _userManager.AddToRoleAsync(user, "Customer");
                                    var userId = await _userManager.GetUserIdAsync(user);

                                    var code = await _userManager.GenerateEmailConfirmationTokenAsync(user);
                                    code = WebEncoders.Base64UrlEncode(Encoding.UTF8.GetBytes(code));
                                    var callbackUrl = Url.Page(
                                        "/Account/ConfirmEmail",
                                        pageHandler: null,
                                        values: new { area = "Identity", userId = userId, code = code, returnUrl = returnUrl },
                                        protocol: Request.Scheme);

                                    var encodedUrl = HtmlEncoder.Default.Encode(callbackUrl);
                                    
                                    try
                                    {
                                        await _emailSender.SendEmailAsync(
                                            Input.Email,
                                            "Xác nhận email tài khoản PickleBall Store",
                                            BuildConfirmationEmailBody(Input.FullName, encodedUrl));
                                            
                                        _logger.LogInformation(
                                            "Email xác nhận đã được gửi thành công tới: {Email}",
                                            normalizedEmail);
                                    }
                                    catch (Exception ex)
                                    {
                                        _logger.LogError(ex,
                                            "Gửi email xác nhận đến {Email} không thành công.",
                                            normalizedEmail);
                                    }

                                    if (_userManager.Options.SignIn.RequireConfirmedAccount)
                                    {
                                        return RedirectToPage("RegisterConfirmation", new { email = Input.Email, returnUrl = returnUrl });
                                    }
                                    else
                                    {
                                        await _signInManager.SignInAsync(user, isPersistent: false);
                                        return LocalRedirect(returnUrl);
                                    }
                                }
                            }
                        }
                    }
                    
                    if (result != null && !result.Succeeded)
                    {
                        _logger.LogWarning(
                            "Đăng ký thất bại cho email: {Email} từ IP: {IP}. Lỗi: {Errors}",
                            normalizedEmail, clientIp, string.Join(", ", result.Errors.Select(e => e.Description)));
                    }
                }
                
                // ========== HIỂN THỊ LỖI TRÊN FORM ==========
                // Thêm tất cả các lỗi từ Identity vào ModelState để hiển thị trên form
                if (result != null && result.Errors != null)
                {
                    foreach (var error in result.Errors)
                    {
                        ModelState.AddModelError(string.Empty, error.Description);
                    }
                }
            }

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
                throw new InvalidOperationException(
                    $"Không thể tạo instance của '{nameof(User)}'. " +
                    $"Hãy đảm bảo rằng '{nameof(User)}' không phải là abstract class " +
                    $"và có constructor không tham số. Hoặc bạn có thể override trang đăng ký " +
                    $"tại /Areas/Identity/Pages/Account/Register.cshtml."
                );
            }
        }

        private IUserEmailStore<User> GetEmailStore()
        {

            if (!_userManager.SupportsUserEmail)
            {
                throw new NotSupportedException(
                    "UI mặc định của Identity yêu cầu UserStore phải hỗ trợ email."
                );
            }

            // Ép kiểu IUserStore thành IUserEmailStore.
            // Thông thường các UserStore đều implement IUserEmailStore nên ép kiểu được.
            return (IUserEmailStore<User>)_userStore;
        }


        /// BuildConfirmationEmailBody: Tạo nội dung HTML cho email xác nhận
        private static string BuildConfirmationEmailBody(string fullName, string encodedUrl)
        {
            var safeName = string.IsNullOrWhiteSpace(fullName) ? "bạn" : fullName;

            return $@"
<div style='font-family:Arial,sans-serif;font-size:14px;color:#2b2b2b;line-height:1.6;'>
    <p>Xin chào {safeName},</p>
    <p>Cảm ơn bạn đã tạo tài khoản tại <strong>PickleBall Store</strong>. Để bắt đầu trải nghiệm, vui lòng xác nhận địa chỉ email của bạn.</p>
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
        <li>Nếu bạn không thực hiện yêu cầu này, vui lòng bỏ qua email hoặc liên hệ với chúng tôi để được hỗ trợ.</li>
    </ul>
    <p>Trân trọng,<br/>Đội ngũ PickleBall Store</p>
</div>";
        }
    }
}
