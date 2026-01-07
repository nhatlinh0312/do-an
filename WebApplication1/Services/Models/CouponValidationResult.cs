using WebApplication1.Models.Entities;

namespace WebApplication1.Services.Models
{
    /// <summary>
    /// CouponValidationResult: Model chứa kết quả validation của coupon
    /// 
    /// Mục đích:
    /// - Trả về kết quả validation coupon từ CouponService.ValidateCouponAsync
    /// - Chứa thông tin về coupon hợp lệ hoặc lỗi validation
    /// - Hỗ trợ factory methods để tạo kết quả (Success hoặc Invalid)
    /// 
    /// Cách sử dụng:
    /// - Invalid(message): Tạo kết quả validation thất bại với error message
    /// - Success(coupon, discount): Tạo kết quả validation thành công với coupon và discount amount
    /// </summary>
    public class CouponValidationResult
    {
        /// <summary>
        /// IsValid: Flag cho biết coupon có hợp lệ không
        /// 
        /// - true: Coupon hợp lệ, có thể sử dụng
        /// - false: Coupon không hợp lệ, có lỗi (xem ErrorMessage)
        /// </summary>
        public bool IsValid { get; set; }
        
        /// <summary>
        /// ErrorMessage: Thông báo lỗi nếu coupon không hợp lệ
        /// 
        /// Chỉ có giá trị khi IsValid = false
        /// Ví dụ: "Mã giảm giá không tồn tại", "Mã giảm giá đã hết lượt sử dụng"
        /// </summary>
        public string? ErrorMessage { get; set; }
        
        /// <summary>
        /// Coupon: Coupon object nếu validation thành công
        /// 
        /// Chỉ có giá trị khi IsValid = true
        /// Chứa thông tin đầy đủ về coupon (code, discount type, discount value, etc.)
        /// </summary>
        public Coupon? Coupon { get; set; }
        
        /// <summary>
        /// DiscountAmount: Số tiền được giảm nếu coupon hợp lệ
        /// 
        /// Chỉ có giá trị khi IsValid = true
        /// Đã được tính toán dựa trên coupon type (Percentage hoặc Fixed) và order total
        /// </summary>
        public decimal DiscountAmount { get; set; }

        /// <summary>
        /// Invalid: Factory method tạo kết quả validation thất bại
        /// 
        /// Mục đích:
        /// - Tạo CouponValidationResult khi coupon không hợp lệ
        /// - Set IsValid = false và ErrorMessage = message
        /// 
        /// Sử dụng khi:
        /// - Coupon không tồn tại
        /// - Coupon đã hết hạn
        /// - Order total không đạt minimum order amount
        /// - Coupon đã hết lượt sử dụng
        /// - Các lỗi validation khác
        /// </summary>
        /// <param name="message">Thông báo lỗi giải thích tại sao coupon không hợp lệ</param>
        /// <returns>CouponValidationResult với IsValid = false và ErrorMessage = message</returns>
        public static CouponValidationResult Invalid(string message) => new()
        {
            IsValid = false,
            ErrorMessage = message
        };

        /// <summary>
        /// Success: Factory method tạo kết quả validation thành công
        /// 
        /// Mục đích:
        /// - Tạo CouponValidationResult khi coupon hợp lệ
        /// - Set IsValid = true, Coupon = coupon, DiscountAmount = discount
        /// 
        /// Sử dụng khi:
        /// - Tất cả validation rules đều pass
        /// - Coupon có thể được áp dụng vào order
        /// </summary>
        /// <param name="coupon">Coupon object đã được validate thành công</param>
        /// <param name="discount">Discount amount đã được tính toán</param>
        /// <returns>CouponValidationResult với IsValid = true, Coupon = coupon, DiscountAmount = discount</returns>
        public static CouponValidationResult Success(Coupon coupon, decimal discount) => new()
        {
            IsValid = true,
            Coupon = coupon,
            DiscountAmount = discount
        };
    }
}

