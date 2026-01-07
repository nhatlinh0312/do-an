using WebApplication1.Models.Entities;
using WebApplication1.Services.Models;

namespace WebApplication1.Services.Interfaces
{
    /// <summary>
    /// ICouponService: Interface cho service xử lý validate và áp dụng mã giảm giá
    /// 
    /// Mục đích:
    /// - Validate coupon code (kiểm tra tính hợp lệ)
    /// - Tính toán discount amount
    /// - Áp dụng coupon vào order
    /// - Lấy danh sách coupons available
    /// 
    /// Các validation rules:
    /// - Coupon phải tồn tại và active
    /// - Coupon phải trong thời gian hiệu lực
    /// - Order total phải >= MinimumOrderAmount
    /// - Coupon chưa hết lượt sử dụng
    /// - User chưa dùng hết lượt (UsageLimitPerUser)
    /// </summary>
    public interface ICouponService
    {
        /// <summary>
        /// ValidateCouponAsync: Validate coupon code và trả về kết quả
        /// 
        /// Flow:
        /// 1. Validate code không null/empty
        /// 2. Tìm coupon trong database
        /// 3. Kiểm tra coupon active và thời gian hiệu lực
        /// 4. Kiểm tra minimum order amount
        /// 5. Kiểm tra usage limit (global và per user)
        /// 6. Tính toán discount amount
        /// 7. Trả về kết quả (Success hoặc Invalid)
        /// </summary>
        /// <param name="code">Coupon code cần validate</param>
        /// <param name="userId">User ID (optional, để kiểm tra usage limit per user)</param>
        /// <param name="orderTotal">Tổng tiền đơn hàng (để kiểm tra minimum order amount và tính discount)</param>
        /// <returns>CouponValidationResult chứa kết quả validation và discount amount (nếu hợp lệ)</returns>
        Task<CouponValidationResult> ValidateCouponAsync(string code, string? userId, decimal orderTotal);

        /// <summary>
        /// CalculateDiscountAsync: Tính toán discount amount dựa trên coupon và order total
        /// 
        /// Flow:
        /// - Nếu Percentage: discount = orderTotal * (DiscountValue / 100), áp dụng MaximumDiscountAmount nếu có
        /// - Nếu Fixed: discount = DiscountValue
        /// - Đảm bảo discount không vượt quá orderTotal và >= 0
        /// </summary>
        /// <param name="coupon">Coupon cần tính discount</param>
        /// <param name="orderTotal">Tổng tiền đơn hàng</param>
        /// <returns>Discount amount (>= 0, <= orderTotal)</returns>
        Task<decimal> CalculateDiscountAsync(Coupon coupon, decimal orderTotal);

        /// <summary>
        /// ApplyCouponToOrderAsync: Áp dụng coupon vào order
        /// 
        /// Flow:
        /// 1. Gắn coupon vào order (CouponId, DiscountAmount)
        /// 2. Tính lại order.Total = SubTotal + ShippingFee - DiscountAmount
        /// 3. Tăng coupon.UsedCount
        /// 4. Tạo CouponUsage record để track
        /// </summary>
        /// <param name="order">Order cần áp dụng coupon</param>
        /// <param name="coupon">Coupon cần áp dụng</param>
        /// <param name="discountAmount">Discount amount đã được tính toán</param>
        /// <param name="userId">User ID (optional, để track usage)</param>
        Task ApplyCouponToOrderAsync(Order order, Coupon coupon, decimal discountAmount, string? userId);

        /// <summary>
        /// GetAvailableCouponsAsync: Lấy danh sách coupons đang available
        /// 
        /// Điều kiện:
        /// - IsActive = true
        /// - StartDate <= now <= EndDate
        /// 
        /// Sắp xếp:
        /// - OrderBy EndDate (sắp xếp theo thời gian hết hạn, sớm nhất trước)
        /// </summary>
        /// <returns>Danh sách coupons đang available</returns>
        Task<List<Coupon>> GetAvailableCouponsAsync();
    }
}

