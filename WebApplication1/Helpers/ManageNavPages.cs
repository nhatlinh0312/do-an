using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.AspNetCore.Mvc.ViewFeatures;

namespace WebApplication1.Helpers
{
    // Helper class để quản lý navigation pages trong Profile/Manage area.
    // Cung cấp các constants và methods để highlight active navigation item trong sidebar.
    // Được sử dụng chung cho cả Identity area và Admin area.
    public static class ManageNavPages
    {
        // Các constants định nghĩa tên của các trang trong Profile area
        public static string Index => "Index";
        public static string ChangePassword => "ChangePassword";
        public static string TwoFactorAuthentication => "TwoFactorAuthentication";

        // Trả về CSS class "active" nếu trang Index đang được active, ngược lại trả về null.
        // Sử dụng trong _ManageNav.cshtml để highlight navigation item.
        public static string? IndexNavClass(ViewContext viewContext) => PageNavClass(viewContext, Index);
        
        // Trả về CSS class "active" nếu trang ChangePassword đang được active, ngược lại trả về null.
        // Sử dụng trong _ManageNav.cshtml để highlight navigation item.
        public static string? ChangePasswordNavClass(ViewContext viewContext) => PageNavClass(viewContext, ChangePassword);
        
        // Trả về CSS class "active" nếu trang TwoFactorAuthentication đang được active, ngược lại trả về null.
        // Sử dụng trong _ManageNav.cshtml để highlight navigation item.
        public static string? TwoFactorAuthenticationNavClass(ViewContext viewContext) => PageNavClass(viewContext, TwoFactorAuthentication);

        // Helper method để kiểm tra xem một trang có đang active không.
        // So sánh ViewData["ActivePage"] với tên trang được truyền vào.
        private static string? PageNavClass(ViewContext viewContext, string page)
        {
            // Lấy giá trị ActivePage từ ViewData (được set trong ProfileController hoặc Identity page models)
            var activePage = viewContext.ViewData["ActivePage"] as string;
            
            // So sánh không phân biệt hoa thường và trả về "active" nếu khớp, null nếu không
            return string.Equals(activePage, page, StringComparison.OrdinalIgnoreCase) ? "active" : null;
        }
    }
}

