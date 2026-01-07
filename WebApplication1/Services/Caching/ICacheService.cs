namespace WebApplication1.Services.Caching
{
    /// <summary>
    /// ICacheService: Interface cho cache service để quản lý application caching
    /// 
    /// Mục đích:
    /// - Cung cấp interface thống nhất cho caching operations
    /// - Hỗ trợ GetOrCreate pattern để tránh lặp lại code
    /// - Hỗ trợ prefix-based removal để cache invalidation hiệu quả
    /// - Cho phép thay đổi implementation (MemoryCache, Redis, etc.) mà không ảnh hưởng code
    /// 
    /// Các operations:
    /// - GetOrCreate: Lấy từ cache hoặc tạo mới nếu không có
    /// - TryGetValue: Thử lấy từ cache (không tự động tạo mới)
    /// - Set: Lưu giá trị vào cache với expiration
    /// - Remove: Xóa một cache entry cụ thể
    /// - RemoveByPrefix: Xóa tất cả cache entries có prefix
    /// - Clear: Xóa toàn bộ cache
    /// </summary>
    public interface ICacheService
    {
        /// <summary>
        /// GetOrCreate: Lấy giá trị từ cache hoặc tạo mới nếu không có
        /// 
        /// Flow:
        /// 1. Kiểm tra cache có chứa key không
        /// 2. Nếu có: Trả về giá trị từ cache
        /// 3. Nếu không: Gọi factory function để tạo giá trị mới, lưu vào cache, rồi trả về
        /// 
        /// Lợi ích:
        /// - Thread-safe
        /// - Hiệu năng: Tránh tạo lại object không cần thiết
        /// - Tự động cache: Không cần kiểm tra và set thủ công
        /// </summary>
        /// <typeparam name="T">Kiểu dữ liệu của item trong cache</typeparam>
        /// <param name="key">Cache key (phải unique)</param>
        /// <param name="factory">Factory function để tạo giá trị mới nếu cache không có</param>
        /// <param name="expiration">Thời gian hết hạn (mặc định: 30 phút)</param>
        /// <returns>Giá trị từ cache hoặc giá trị mới được tạo bởi factory</returns>
        T GetOrCreate<T>(string key, Func<T> factory, TimeSpan? expiration = null);

        /// <summary>
        /// GetOrCreateAsync: Async version của GetOrCreate
        /// 
        /// Flow tương tự GetOrCreate nhưng hỗ trợ async factory function
        /// Hữu ích khi factory function cần gọi database hoặc API
        /// </summary>
        /// <typeparam name="T">Kiểu dữ liệu của item trong cache</typeparam>
        /// <param name="key">Cache key (phải unique)</param>
        /// <param name="factory">Async factory function để tạo giá trị mới</param>
        /// <param name="expiration">Thời gian hết hạn (mặc định: 30 phút)</param>
        /// <returns>Task chứa giá trị từ cache hoặc giá trị mới được tạo bởi factory</returns>
        Task<T> GetOrCreateAsync<T>(string key, Func<Task<T>> factory, TimeSpan? expiration = null);

        /// <summary>
        /// TryGetValue: Thử lấy giá trị từ cache
        /// 
        /// Khác với GetOrCreate:
        /// - Không tự động tạo giá trị mới nếu không có
        /// - Trả về false nếu cache không có key
        /// 
        /// Sử dụng khi:
        /// - Chỉ muốn kiểm tra cache có giá trị không
        /// - Không muốn tự động tạo giá trị mới
        /// </summary>
        /// <typeparam name="T">Kiểu dữ liệu của item trong cache</typeparam>
        /// <param name="key">Cache key cần lấy</param>
        /// <param name="value">Giá trị từ cache (nếu có)</param>
        /// <returns>True nếu tìm thấy, False nếu không</returns>
        bool TryGetValue<T>(string key, out T value);

        /// <summary>
        /// Set: Lưu giá trị vào cache với expiration
        /// 
        /// Sử dụng khi:
        /// - Muốn lưu giá trị vào cache một cách thủ công
        /// - Không muốn dùng GetOrCreate pattern
        /// </summary>
        /// <typeparam name="T">Kiểu dữ liệu của item</typeparam>
        /// <param name="key">Cache key</param>
        /// <param name="value">Giá trị cần lưu</param>
        /// <param name="expiration">Thời gian hết hạn (mặc định: 30 phút)</param>
        void Set<T>(string key, T value, TimeSpan? expiration = null);

        /// <summary>
        /// Remove: Xóa một cache entry cụ thể
        /// 
        /// Sử dụng khi:
        /// - Cần xóa một cache entry cụ thể
        /// - Cache invalidation cho một entity
        /// </summary>
        /// <param name="key">Cache key cần xóa</param>
        void Remove(string key);

        /// <summary>
        /// RemoveByPrefix: Xóa tất cả cache entries có key bắt đầu bằng prefix
        /// 
        /// Mục đích:
        /// - Hữu ích cho cache invalidation khi cần xóa nhiều related cache entries
        /// - Ví dụ: Xóa tất cả product caches khi có product mới
        /// 
        /// Sử dụng khi:
        /// - Cache invalidation cho một nhóm entities
        /// - Cần xóa tất cả cache có cùng prefix
        /// </summary>
        /// <param name="prefix">Prefix của keys cần xóa (ví dụ: "Product:")</param>
        void RemoveByPrefix(string prefix);

        /// <summary>
        /// Clear: Xóa toàn bộ cache entries
        /// 
        /// Sử dụng khi:
        /// - Cần reset cache hoàn toàn
        /// - Testing
        /// - Khi có thay đổi lớn trong ứng dụng
        /// 
        /// Lưu ý:
        /// - Có thể gây performance impact
        /// - Chỉ sử dụng khi thực sự cần thiết
        /// </summary>
        void Clear();
    }
}
