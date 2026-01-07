using System;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using WebApplication1.Models.Entities;

namespace WebApplication1.Middleware;

public class ForcePasswordChangeMiddleware
{
    private static readonly PathString[] AllowedPaths =
    [
        new PathString("/identity/account/manage/changepassword"),
        new PathString("/identity/account/logout")
    ];

    private readonly RequestDelegate _next;

    public ForcePasswordChangeMiddleware(RequestDelegate next)
    {
        _next = next;
    }

    public async Task InvokeAsync(HttpContext context, UserManager<User> userManager)
    {
        if (context.User.Identity?.IsAuthenticated == true 
            && RequiresAdminProtection(context.Request.Path)
            && context.Request.Method.Equals("GET", StringComparison.OrdinalIgnoreCase))
        {
            var user = await userManager.GetUserAsync(context.User);
            
            if (user?.MustChangePassword == true && !IsAllowedPath(context.Request.Path))
            {
                var returnUrl = Uri.EscapeDataString(context.Request.Path + context.Request.QueryString);
                var redirectUrl = $"/Identity/Account/Manage/ChangePassword?force=true&returnUrl={returnUrl}";
                
                context.Response.Redirect(redirectUrl);
                return;
            }
        }

        await _next(context);
    }

    private static bool RequiresAdminProtection(PathString path)
    {
        // Kiểm tra path có giá trị và bắt đầu bằng "/admin"
        // StringComparison.OrdinalIgnoreCase: So sánh không phân biệt hoa thường
        // Ví dụ: "/admin/dashboard", "/Admin/Users", "/ADMIN/Settings" đều trả về true
        return path.HasValue && path.StartsWithSegments("/admin", StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// IsAllowedPath: Kiểm tra path có trong danh sách được phép không
    /// 
    /// Mục đích:
    /// - Cho phép user truy cập một số path nhất định ngay cả khi MustChangePassword = true
    /// - Ví dụ: Trang ChangePassword (để user có thể đổi mật khẩu)
    /// 
    /// Logic:
    /// 1. Kiểm tra path có giá trị không
    /// 2. Duyệt qua AllowedPaths
    /// 3. Kiểm tra path có bắt đầu bằng allowed path không
    /// 4. Trả về true nếu tìm thấy, false nếu không
    /// </summary>
    /// <param name="path">PathString của request cần kiểm tra</param>
    /// <returns>True nếu path được phép, False nếu không</returns>
    private static bool IsAllowedPath(PathString path)
    {
        // Kiểm tra path có giá trị không
        if (!path.HasValue)
        {
            return false;
        }

        // Duyệt qua danh sách AllowedPaths
        // Kiểm tra path có bắt đầu bằng allowed path không (không phân biệt hoa thường)
        foreach (var allowed in AllowedPaths)
        {
            if (path.StartsWithSegments(allowed, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        // Không tìm thấy trong AllowedPaths -> không được phép
        return false;
    }
}

