using Microsoft.Extensions.Caching.Memory;

namespace WebApplication1.Extensions
{
    public static class MemoryCacheExtensions
    {
        /// GetOrCreate: Lấy giá trị từ cache hoặc tạo mới nếu chưa tồn tại
        public static TItem GetOrCreate<TItem>(this IMemoryCache cache, object key, Func<TItem> factory, MemoryCacheEntryOptions? options = null)
        {
            // KIỂM TRA CACHE 
            if (!cache.TryGetValue(key, out TItem? result))
            {
                // TẠO GIÁ TRỊ MỚI
                result = factory();
                
                // LƯU VÀO CACHE 
                cache.Set(key, result, options);
            }
            
            // TRẢ VỀ KẾT QUẢ
            return result!;
        }

        /// GetOrCreate: Lấy giá trị từ cache hoặc tạo mới với thời gian hết hạn
        public static TItem GetOrCreate<TItem>(this IMemoryCache cache, object key, Func<TItem> factory, TimeSpan absoluteExpiration)
        {
            // Tạo MemoryCacheEntryOptions với AbsoluteExpirationRelativeToNow
            var cacheEntryOptions = new MemoryCacheEntryOptions
            {
                AbsoluteExpirationRelativeToNow = absoluteExpiration
            };

            // GỌI OVERLOAD CHÍNH 
            // Gọi overload GetOrCreate với cacheEntryOptions đã tạo
            // Overload này sẽ xử lý logic kiểm tra cache và tạo mới
            return GetOrCreate(cache, key, factory, cacheEntryOptions);
        }
    }
}