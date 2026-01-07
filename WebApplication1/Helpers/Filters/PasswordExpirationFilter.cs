using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using WebApplication1.Models.Entities;

namespace WebApplication1.Helpers.Filters
{
    public class PasswordExpirationFilter : IAsyncAuthorizationFilter
    {
        private readonly UserManager<User> _userManager;
        private readonly ILogger<PasswordExpirationFilter> _logger;
        private readonly int _expirationMonths;

        private static readonly string[] ExcludedPaths = new[]
        {
            "/Identity/Account/Manage/ChangePassword",
            "/Identity/Account/Logout",
            "/Identity/Account/Login"
        };

        public PasswordExpirationFilter(
            UserManager<User> userManager,
            ILogger<PasswordExpirationFilter> logger,
            IConfiguration configuration)
        {
            _userManager = userManager;
            _logger = logger;
            // Đọc số tháng hết hạn từ config "Security:PasswordExpirationMonths", mặc định là 6 tháng
            _expirationMonths = configuration.GetValue<int>("Security:PasswordExpirationMonths", 6);
        }

        public async Task OnAuthorizationAsync(AuthorizationFilterContext context)
        {
            var userPrincipal = context.HttpContext.User;

            if (userPrincipal?.Identity?.IsAuthenticated != true)
            {
                return;
            }

            var path = context.HttpContext.Request.Path.Value ?? string.Empty;
            if (ExcludedPaths.Any(p => path.StartsWith(p, StringComparison.OrdinalIgnoreCase)))
            {
                return; 
            }

            var user = await _userManager.GetUserAsync(userPrincipal);
            if (user == null)
            {
                return; 
            }

            var lastChanged = user.LastPasswordChangedAt ?? user.CreatedAt;
            var expirationDate = lastChanged.AddMonths(_expirationMonths);

            if (DateTime.UtcNow > expirationDate)
            {
                _logger.LogWarning(
                    "Mật khẩu của user {UserId} đã hết hạn (lần đổi cuối: {LastChanged}). Yêu cầu đổi mật khẩu.",
                    user.Id, lastChanged);

                context.Result = new RedirectToPageResult(
                    "/Account/Manage/ChangePassword",
                    new { area = "Identity", expired = true });
            }
        }
    }
}

