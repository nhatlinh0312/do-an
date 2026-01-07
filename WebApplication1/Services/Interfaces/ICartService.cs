using WebApplication1.Models.Entities;

namespace WebApplication1.Services.Interfaces
{
    /// <summary>
    /// ICartService: Interface cho service quản lý giỏ hàng
    /// 
    /// Mục đích:
    /// - Quản lý session giỏ hàng cho guest users (chưa đăng nhập)
    /// - Merge giỏ hàng từ session vào user account khi đăng nhập
    /// - Quản lý coupon code và selected items trong session
    /// 
    /// Các chức năng:
    /// - Session management: Tạo và lấy cart session ID
    /// - Cart merging: Merge guest cart vào user account
    /// - Coupon management: Lưu và lấy coupon code từ session
    /// - Selection management: Lưu và lấy selected cart items từ session
    /// </summary>
    public interface ICartService
    {
        /// <summary>
        /// GetOrCreateCartSessionId: Lấy session ID hiện tại, nếu chưa tồn tại sẽ tạo mới
        /// 
        /// Mục đích:
        /// - Tạo unique session ID để identify guest cart
        /// - Lưu session ID trong session để reuse trong các requests tiếp theo
        /// 
        /// Sử dụng khi:
        /// - Guest user thêm sản phẩm vào giỏ hàng
        /// - Cần identify guest cart trong database
        /// </summary>
        /// <returns>Cart session ID (GUID string)</returns>
        /// <exception cref="InvalidOperationException">Nếu không thể truy cập HttpContext</exception>
        string GetOrCreateCartSessionId();

        /// <summary>
        /// GetCurrentCartSessionId: Lấy session ID hiện tại (có thể null)
        /// 
        /// Khác với GetOrCreateCartSessionId:
        /// - Không tạo mới nếu chưa có
        /// - Trả về null nếu không có session ID
        /// 
        /// Sử dụng khi:
        /// - Chỉ muốn kiểm tra session ID có tồn tại không
        /// - Không muốn tạo mới session ID
        /// </summary>
        /// <returns>Cart session ID nếu có, null nếu không</returns>
        string? GetCurrentCartSessionId();

        /// <summary>
        /// MergeCartAsync: Merge giỏ hàng của guest vào tài khoản user sau khi đăng nhập
        /// 
        /// Mục đích:
        /// - Khi user đăng nhập, merge giỏ hàng từ session vào database
        /// - Đảm bảo user không mất sản phẩm đã thêm vào giỏ khi chưa đăng nhập
        /// 
        /// Flow:
        /// - Nếu user đã có cart -> Xóa guest cart (không merge)
        /// - Nếu user chưa có cart -> Merge session items vào user account
        /// - Chỉ merge các sản phẩm hợp lệ (active, có stock, có price > 0)
        /// - Merge quantity nếu cùng product, không vượt quá stock
        /// </summary>
        /// <param name="userId">User ID của user đã đăng nhập</param>
        Task MergeCartAsync(string userId);

        /// <summary>
        /// SetAppliedCouponCode: Lưu mã coupon đã áp dụng vào session
        /// 
        /// Mục đích:
        /// - Lưu coupon code trong session để áp dụng khi checkout
        /// - Code được normalize (trim, uppercase) để đảm bảo consistency
        /// </summary>
        /// <param name="code">Coupon code cần lưu</param>
        void SetAppliedCouponCode(string code);

        /// <summary>
        /// GetAppliedCouponCode: Lấy mã coupon đã áp dụng trong session (nếu có)
        /// 
        /// Sử dụng khi:
        /// - Hiển thị coupon code đã áp dụng trên cart page
        /// - Validate coupon khi checkout
        /// </summary>
        /// <returns>Coupon code nếu có, null nếu không</returns>
        string? GetAppliedCouponCode();

        /// <summary>
        /// ClearAppliedCouponCode: Xóa mã coupon khỏi session
        /// 
        /// Sử dụng khi:
        /// - User xóa coupon khỏi cart
        /// - Coupon không hợp lệ
        /// </summary>
        void ClearAppliedCouponCode();

        /// <summary>
        /// SetSelectedCartItems: Lưu danh sách cart item đã chọn để checkout
        /// 
        /// Mục đích:
        /// - Lưu danh sách cart items được chọn để checkout
        /// - Hỗ trợ partial checkout (chỉ checkout một số items)
        /// 
        /// Format:
        /// - Lưu dưới dạng string: "1,2,3,4"
        /// - Chỉ lưu các IDs hợp lệ (> 0), distinct
        /// </summary>
        /// <param name="cartItemIds">Danh sách cart item IDs cần lưu</param>
        void SetSelectedCartItems(IEnumerable<int> cartItemIds);

        /// <summary>
        /// GetSelectedCartItems: Lấy danh sách cart item đã chọn trong session
        /// 
        /// Flow:
        /// - Lấy string từ session
        /// - Split theo dấu phẩy
        /// - Parse thành integers
        /// - Lọc các IDs hợp lệ (> 0) và distinct
        /// </summary>
        /// <returns>Danh sách cart item IDs đã được chọn</returns>
        List<int> GetSelectedCartItems();

        /// <summary>
        /// ClearSelectedCartItems: Xóa danh sách cart item đã chọn khỏi session
        /// 
        /// Sử dụng khi:
        /// - Sau khi checkout thành công
        /// - User xóa selection
        /// </summary>
        void ClearSelectedCartItems();
    }
}

