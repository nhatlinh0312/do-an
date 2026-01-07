using Microsoft.AspNetCore.Html;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.AspNetCore.WebUtilities;
using System.Text;

namespace WebApplication1.Helpers
{
    // Helper class để tạo HTML phân trang (pagination) cho danh sách dữ liệu
    // Tạo ra các nút Previous, Next, số trang và ellipsis (...)
    public static class PaginationHelper
    {
        // Tạo HTML phân trang với các nút điều hướng và số trang
        public static IHtmlContent Pagination(this IHtmlHelper html, string action, string controller, int page, int total)
        {
            // Nếu chỉ có 1 trang hoặc không có trang nào thì không hiển thị phân trang
            if (total <= 1) return HtmlString.Empty;

            // Lấy thông tin request hiện tại để giữ lại các query parameters khác (như search, filter)
            var request = html.ViewContext?.HttpContext?.Request;
            // Dictionary để lưu các query parameters (không phân biệt hoa thường)
            var preservedQuery = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);
            // Lấy đường dẫn hiện tại (path)
            var basePath = request?.Path.Value ?? string.Empty;

            // Duyệt qua tất cả query parameters trong URL hiện tại
            if (request != null)
            {
                foreach (var key in request.Query.Keys)
                {
                    // Bỏ qua parameter "page" vì sẽ được thay thế bằng giá trị mới
                    if (string.Equals(key, "page", StringComparison.OrdinalIgnoreCase))
                    {
                        continue;
                    }

                    // Lưu lại các query parameters khác để giữ nguyên filter/search khi chuyển trang
                    var value = request.Query[key].ToString();
                    if (!string.IsNullOrWhiteSpace(value))
                    {
                        preservedQuery[key] = value;
                    }
                }
            }

            // Hàm local để xây dựng URL cho một trang cụ thể
            // Giữ nguyên các query parameters hiện tại và thay đổi parameter "page"
            string BuildUrl(int targetPage)
            {
                // Tạo dictionary query mới từ các parameters đã lưu, thêm parameter "page" mới
                var query = new Dictionary<string, string?>(preservedQuery)
                {
                    ["page"] = targetPage.ToString()
                };

                // Nếu không có basePath thì tạo query string từ rỗng, ngược lại thêm vào basePath
                return string.IsNullOrEmpty(basePath)
                    ? QueryHelpers.AddQueryString(string.Empty, query)
                    : QueryHelpers.AddQueryString(basePath, query);
            }

            // Bắt đầu xây dựng HTML cho pagination
            var sb = new StringBuilder("<nav aria-label=\"Page navigation\"><ul class=\"pagination pagination-danger\">");

            // Nút Previous (Trang trước)
            // Disable nút nếu đang ở trang đầu tiên (page == 1)
            var prevDisabled = page == 1 ? "disabled" : string.Empty;
            sb.Append($"<li class=\"page-item {prevDisabled}\">");
            if (page == 1)
            {
                // Nếu ở trang đầu, hiển thị span (không click được) thay vì link
                sb.Append("<span class=\"page-link\" tabindex=\"-1\"><i class=\"fas fa-chevron-left\"></i></span>");
            }
            else
            {
                // Nếu không ở trang đầu, tạo link đến trang trước
                sb.Append($"<a href=\"{BuildUrl(page - 1)}\" class=\"page-link\" tabindex=\"-1\"><i class=\"fas fa-chevron-left\"></i></a>");
            }
            sb.Append("</li>");

            // Tính toán phạm vi trang sẽ hiển thị
            // Hiển thị 2 trang trước và 2 trang sau trang hiện tại
            // Math.Max và Math.Min để đảm bảo không vượt quá giới hạn [1, total]
            int startPage = Math.Max(1, page - 2);  // Trang bắt đầu (tối thiểu là 1)
            int endPage = Math.Min(total, page + 2); // Trang kết thúc (tối đa là total)

            // Hiển thị số trang đầu tiên (1) nếu phạm vi hiển thị không bắt đầu từ 1
            if (startPage > 1)
            {
                sb.Append("<li class=\"page-item\">");
                sb.Append($"<a href=\"{BuildUrl(1)}\" class=\"page-link\">1</a>");
                sb.Append("</li>");

                // Nếu khoảng cách từ trang 1 đến startPage > 1, hiển thị ellipsis (...)
                // Ví dụ: 1 ... 5 6 7 (nếu đang ở trang 6)
                if (startPage > 2)
                {
                    sb.Append("<li class=\"page-item disabled\"><span class=\"page-link\">...</span></li>");
                }
            }

            // Hiển thị các số trang trong phạm vi [startPage, endPage]
            for (int i = startPage; i <= endPage; i++)
            {
                // Thêm class "active" cho trang hiện tại
                var activeClass = i == page ? "active" : string.Empty;
                sb.Append($"<li class=\"page-item {activeClass}\">");

                if (i == page)
                {
                    // Trang hiện tại hiển thị dạng span (không click được)
                    sb.Append($"<span class=\"page-link\">{i}</span>");
                }
                else
                {
                    // Các trang khác hiển thị dạng link (có thể click)
                    sb.Append($"<a href=\"{BuildUrl(i)}\" class=\"page-link\">{i}</a>");
                }
                sb.Append("</li>");
            }

            // Hiển thị số trang cuối cùng (total) nếu phạm vi hiển thị không kết thúc ở total
            if (endPage < total)
            {
                // Nếu khoảng cách từ endPage đến total > 1, hiển thị ellipsis (...)
                // Ví dụ: 5 6 7 ... 10 (nếu có 10 trang và đang ở trang 6)
                if (endPage < total - 1)
                {
                    sb.Append("<li class=\"page-item disabled\"><span class=\"page-link\">...</span></li>");
                }
                // Hiển thị số trang cuối cùng
                sb.Append("<li class=\"page-item\">");
                sb.Append($"<a href=\"{BuildUrl(total)}\" class=\"page-link\">{total}</a>");
                sb.Append("</li>");
            }

            // Nút Next (Trang sau)
            // Disable nút nếu đang ở trang cuối cùng (page == total)
            var nextDisabled = page == total ? "disabled" : string.Empty;
            sb.Append($"<li class=\"page-item {nextDisabled}\">");
            if (page == total)
            {
                // Nếu ở trang cuối, hiển thị span (không click được) thay vì link
                sb.Append("<span class=\"page-link\"><i class=\"fas fa-chevron-right\"></i></span>");
            }
            else
            {
                // Nếu không ở trang cuối, tạo link đến trang sau
                sb.Append($"<a href=\"{BuildUrl(page + 1)}\" class=\"page-link\"><i class=\"fas fa-chevron-right\"></i></a>");
            }
            sb.Append("</li>");

            // Đóng các thẻ HTML và trả về kết quả
            sb.Append("</ul></nav>");
            return new HtmlString(sb.ToString());
        }
    }
}