using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace WebApplication1.Helpers.Filters
{
    public class AdminAuthorizationAttribute : Attribute, IAuthorizationFilter
    {
        private readonly ILogger<AdminAuthorizationAttribute>? _logger;

        public AdminAuthorizationAttribute()
        {
        }

        public AdminAuthorizationAttribute(ILogger<AdminAuthorizationAttribute> logger)
        {
            _logger = logger;
        }

        public void OnAuthorization(AuthorizationFilterContext context)
        {
            var isAjaxRequest = context.HttpContext.Request.Headers["X-Requested-With"] == "XMLHttpRequest" ||
                               context.HttpContext.Request.Headers["Accept"].ToString().Contains("application/json");

            if (!context.HttpContext.User.Identity?.IsAuthenticated ?? true)
            {
                _logger?.LogWarning("Cố gắng truy cập trái phép vào khu vực quản trị");
                
                if (isAjaxRequest)
                {
                    context.Result = new JsonResult(new { 
                        success = false, 
                        message = "Phiên đăng nhập đã hết hạn. Vui lòng đăng nhập lại.",
                        requiresLogin = true 
                    })
                    {
                        StatusCode = 401
                    };
                }
                else
                {
                    context.Result = new RedirectToActionResult("Login", "Account", new { area = "Identity" });
                }
                return; 
            }


            var isAdmin = context.HttpContext.User.HasClaim("role", "Admin") ||
                         context.HttpContext.User.IsInRole("Admin");

            if (!isAdmin)
            {
                _logger?.LogWarning($"Access denied for user {context.HttpContext.User.Identity?.Name} to admin area");
                
                if (isAjaxRequest)
                {
                    context.Result = new JsonResult(new { 
                        success = false, 
                        message = "Bạn không có quyền truy cập trang này.",
                        requiresLogin = false
                    })
                    {
                        StatusCode = 403
                    };
                }
                else
                {
                    context.Result = new RedirectToActionResult("AccessDenied", "Account", new { area = "Identity" });
                }
                return;
            }

            _logger?.LogInformation($"Admin access granted for user {context.HttpContext.User.Identity?.Name}");
        }
    }
}