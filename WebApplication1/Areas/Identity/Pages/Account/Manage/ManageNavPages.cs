// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
#nullable disable

using Microsoft.AspNetCore.Mvc.Rendering;

namespace WebApplication1.Areas.Identity.Pages.Account.Manage
{
    /// <summary>
    ///     Hỗ trợ hạ tầng UI mặc định của ASP.NET Core Identity; có thể thay đổi
    ///     hoặc bị loại bỏ ở các bản phát hành tương lai.
    /// </summary>
    public static class ManageNavPages
    {
        /// <summary>Trang thông tin chính.</summary>
        public static string Index => "Index";

        /// <summary>Trang đổi mật khẩu.</summary>
        public static string ChangePassword => "ChangePassword";

        /// <summary>Trang đăng nhập ngoài.</summary>
        public static string ExternalLogins => "ExternalLogins";

        /// <summary>Trang xác minh hai lớp.</summary>
        public static string TwoFactorAuthentication => "TwoFactorAuthentication";

        /// <summary>Trả về class "active" nếu đang ở trang Index.</summary>
        public static string IndexNavClass(ViewContext viewContext) => PageNavClass(viewContext, Index);

        /// <summary>Trả về class "active" nếu đang ở trang đổi mật khẩu.</summary>
        public static string ChangePasswordNavClass(ViewContext viewContext) => PageNavClass(viewContext, ChangePassword);

        /// <summary>Trả về class "active" nếu đang ở trang đăng nhập ngoài.</summary>
        public static string ExternalLoginsNavClass(ViewContext viewContext) => PageNavClass(viewContext, ExternalLogins);

        /// <summary>Trả về class "active" nếu đang ở trang xác minh hai lớp.</summary>
        public static string TwoFactorAuthenticationNavClass(ViewContext viewContext) => PageNavClass(viewContext, TwoFactorAuthentication);

        /// <summary>
        ///     Lấy trang đang active từ ViewData hoặc tên file action, so sánh với page;
        ///     trùng thì trả về "active", khác thì null.
        /// </summary>
        public static string PageNavClass(ViewContext viewContext, string page)
        {
            var activePage = viewContext.ViewData["ActivePage"] as string
                ?? System.IO.Path.GetFileNameWithoutExtension(viewContext.ActionDescriptor.DisplayName);
            return string.Equals(activePage, page, StringComparison.OrdinalIgnoreCase) ? "active" : null;
        }
    }
}
