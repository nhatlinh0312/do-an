namespace WebApplication1.Constants
{
    /// <summary>
    /// Lớp chứa các hằng số được sử dụng trong toàn bộ ứng dụng
    /// Giúp tránh magic numbers và dễ dàng thay đổi cấu hình
    /// </summary>
    public static class AppConstants
    {
        /// <summary>
        /// Kích thước trang mặc định cho pagination
        /// </summary>
        public const int DefaultPageSize = 10;

        /// <summary>
        /// Số lượng sản phẩm liên quan hiển thị tối đa
        /// </summary>
        public const int MaxRelatedProducts = 4;

        /// <summary>
        /// Số lượng sản phẩm nổi bật hiển thị trên trang chủ
        /// </summary>
        public const int MaxFeaturedProducts = 8;

        /// <summary>
        /// Kích thước file tối đa cho upload ảnh (MB)
        /// </summary>
        public const int MaxFileSizeInMB = 5;

        /// <summary>
        /// Kích thước file tối đa cho upload ảnh (Bytes)
        /// </summary>
        public const int MaxFileSizeInBytes = MaxFileSizeInMB * 1024 * 1024;

        /// <summary>
        /// Các định dạng file ảnh được phép upload
        /// </summary>
        public static readonly string[] AllowedImageExtensions = { ".jpg", ".jpeg", ".png", ".webp" };

        /// <summary>
        /// Các trạng thái đơn hàng
        /// </summary>
        public static class OrderStatus
        {
            /// <summary>
            /// Đơn hàng đang chờ xử lý
            /// </summary>
            public const string Pending = "Pending";

            /// <summary>
            /// Đơn hàng đã thành công
            /// </summary>
            public const string Success = "Success";

            /// <summary>
            /// Đơn hàng đã bị hủy
            /// </summary>
            public const string Cancelled = "Cancelled";
        }

        /// <summary>
        /// Các phương thức thanh toán
        /// </summary>
        public static class PaymentMethod
        {
            /// <summary>
            /// Thanh toán khi nhận hàng (Cash on Delivery)
            /// </summary>
            public const string COD = "COD";

            /// <summary>
            /// Thanh toán qua MoMo
            /// </summary>
            public const string MOMO = "MOMO";
        }

        /// <summary>
        /// Các trạng thái thanh toán
        /// </summary>
        public static class PaymentStatus
        {
            /// <summary>
            /// Thanh toán đang chờ xử lý
            /// </summary>
            public const string Pending = "Pending";

            /// <summary>
            /// Thanh toán thành công
            /// </summary>
            public const string Success = "Success";

            /// <summary>
            /// Thanh toán thất bại
            /// </summary>
            public const string Failed = "Failed";
        }
    }
}

