namespace WebApplication1.Models.Enums
{
    /// <summary>
    /// Trạng thái đơn hàng
    /// </summary>
    public enum OrderStatus
    {
        /// <summary>
        /// Chờ Duyệt - Đơn hàng mới, chưa được xác nhận
        /// </summary>
        Pending = 0,
        
        /// <summary>
        /// Đã Xác Nhận - Đơn hàng đã được xác nhận, đang chuẩn bị
        /// </summary>
        Confirmed = 1,
        
        /// <summary>
        /// Đang Xử Lý - Đang đóng gói, chuẩn bị giao hàng
        /// </summary>
        Processing = 2,
        
        /// <summary>
        /// Đã Giao Vận - Đã giao cho đơn vị vận chuyển
        /// </summary>
        Shipped = 3,
        
        /// <summary>
        /// Đã Giao Hàng - Đã giao đến khách hàng
        /// </summary>
        Delivered = 4,
        
        /// <summary>
        /// Đã Hủy - Đơn hàng bị hủy
        /// </summary>
        Cancelled = 5,
        
        /// <summary>
        /// Đã Hoàn Trả - Khách hàng trả lại hàng
        /// </summary>
        Returned = 6,
        
        /// <summary>
        /// Đã Hoàn Tiền - Đã hoàn tiền cho khách hàng
        /// </summary>
        Refunded = 7
    }
}