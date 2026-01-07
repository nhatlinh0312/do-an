using System.Linq;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using WebApplication1.Models.Entities;

namespace WebApplication1.Helpers.Filters
{
    public class AdminTwoFactorEnforcementFilter : IAsyncAuthorizationFilter
    {
        private static readonly string[] ProtectedRoles = { "Admin", "Staff" };
        private readonly UserManager<User> _userManager;
        private readonly ILogger<AdminTwoFactorEnforcementFilter> _logger;

            public AdminTwoFactorEnforcementFilter(
            UserManager<User> userManager,
            ILogger<AdminTwoFactorEnforcementFilter> logger)
        {
            _userManager = userManager;
            _logger = logger;
        }

        public async Task OnAuthorizationAsync(AuthorizationFilterContext context)
        {
            var httpContext = context.HttpContext;
            var userPrincipal = httpContext.User;

            // Lấy đường dẫn (path) của request hiện tại
            var path = httpContext.Request.Path.HasValue
                ? httpContext.Request.Path.Value!
                : string.Empty;

            // Bỏ qua kiểm tra cho các trang đang dùng để bật/cấu hình 2FA
            // Điều này tránh vòng lặp redirect vô hạn (user vào trang 2FA -> filter redirect -> lại vào trang 2FA)
            if (!string.IsNullOrEmpty(path))
            {
                if (path.Contains("/Identity/Account/Manage/TwoFactorAuthentication", StringComparison.OrdinalIgnoreCase) ||
                    path.Contains("/Admin/Profile/TwoFactorAuthentication", StringComparison.OrdinalIgnoreCase) ||
                    path.Contains("/Admin/Profile/EnableAuthenticator", StringComparison.OrdinalIgnoreCase) ||
                    path.Contains("/Admin/Profile/ResetAuthenticator", StringComparison.OrdinalIgnoreCase))
                {
                    return; // Cho phép truy cập các trang này mà không kiểm tra 2FA
                }
            }

            // Kiểm tra user có role Admin hoặc Staff không
            // Nếu không có role này thì không cần kiểm tra 2FA (chỉ Admin/Staff mới bắt buộc)
            if (!ProtectedRoles.Any(userPrincipal.IsInRole))
            {
                return; 
            }

            // Lấy thông tin user từ database
            var user = await _userManager.GetUserAsync(userPrincipal);
            if (user == null)
            {
                return; // Không tìm thấy user, bỏ qua
            }

            // Kiểm tra user đã bật 2FA chưa
            var twoFactorEnabled = await _userManager.GetTwoFactorEnabledAsync(user);
            if (twoFactorEnabled)
            {
                return; // Đã bật 2FA, cho phép truy cập
            }

            // Nếu đến đây nghĩa là user có role Admin/Staff nhưng chưa bật 2FA
            var ip = httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown";
            _logger.LogWarning(
                "User {UserId} without 2FA tried to access {Path} from {Ip}.",
                user.Id, path, ip);

            // Tạo returnUrl để sau khi bật 2FA xong, user có thể quay lại trang ban đầu
            // Bao gồm cả path và query string (nếu có)
            var returnUrl = path + httpContext.Request.QueryString;
            // Redirect đến trang cấu hình 2FA dành riêng cho Admin (không phải trang Identity)
            // Tham số enforce = true để hiển thị thông báo bắt buộc bật 2FA
            context.Result = new RedirectToActionResult(
                actionName: "TwoFactorAuthentication",
                controllerName: "Profile",
                routeValues: new { area = "Admin", enforce = true, returnUrl });
        }
    }
}

