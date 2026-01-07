using WebApplication1.Models.Entities;

namespace WebApplication1.Services.Caching
{
    /// <summary>
    /// ICacheInvalidationService: Interface cho smart cache invalidation service
    /// 
    /// Mục đích:
    /// - Đảm bảo chỉ các cache liên quan được xóa khi data thay đổi
    /// - Tập trung hóa logic cache invalidation
    /// - Hỗ trợ cả single entity invalidation và bulk invalidation
    /// 
    /// Cách sử dụng:
    /// - Gọi method tương ứng khi entity thay đổi (create, update, delete)
    /// - Service sẽ tự động xóa các cache liên quan
    /// - Sử dụng "nuclear options" (InvalidateAll*) chỉ khi cần thiết (bulk operations)
    /// </summary>
    public interface ICacheInvalidationService
    {
        /// <summary>
        /// InvalidateProduct: Xóa tất cả cache liên quan đến một product
        /// 
        /// Được gọi khi:
        /// - Product được tạo mới (create)
        /// - Product được cập nhật (update)
        /// - Product bị xóa (delete)
        /// 
        /// Sẽ xóa:
        /// - Product cache (by ID, by slug)
        /// - Product list caches
        /// - Homepage cache (nếu product là featured)
        /// - Search result caches
        /// </summary>
        /// <param name="product">Product đã thay đổi</param>
        void InvalidateProduct(Product product);

        /// <summary>
        /// InvalidateCategory: Xóa tất cả cache liên quan đến một category
        /// 
        /// Được gọi khi:
        /// - Category được tạo mới (create)
        /// - Category được cập nhật (update)
        /// - Category bị xóa (delete)
        /// 
        /// Sẽ xóa:
        /// - Category cache (by ID, by slug)
        /// - Category menu và sidebar caches
        /// - Product list caches (vì hiển thị category info)
        /// </summary>
        /// <param name="category">Category đã thay đổi</param>
        void InvalidateCategory(Category category);

        /// <summary>
        /// InvalidateOrder: Xóa tất cả cache liên quan đến một order
        /// 
        /// Được gọi khi:
        /// - Order được tạo mới (create)
        /// - Order được cập nhật (update)
        /// - Order status thay đổi (status change)
        /// 
        /// Sẽ xóa:
        /// - Order cache (by ID)
        /// - User's order list cache
        /// - Dashboard caches (stats, recent orders)
        /// </summary>
        /// <param name="order">Order đã thay đổi</param>
        void InvalidateOrder(Order order);

        /// <summary>
        /// InvalidateSearch: Xóa tất cả search result caches
        /// 
        /// Được gọi khi:
        /// - Product thay đổi (có thể ảnh hưởng đến search results)
        /// - Cần refresh tất cả search results
        /// 
        /// Sẽ xóa:
        /// - Tất cả cache keys bắt đầu bằng "Search:"
        /// </summary>
        void InvalidateSearch();

        /// <summary>
        /// InvalidateHomepage: Xóa homepage caches
        /// 
        /// Được gọi khi:
        /// - Featured products thay đổi
        /// - Homepage content thay đổi
        /// 
        /// Sẽ xóa:
        /// - HomepageFeaturedProducts cache
        /// - HomepageOtherProducts cache
        /// </summary>
        void InvalidateHomepage();

        /// <summary>
        /// InvalidateDashboard: Xóa dashboard statistics và data caches
        /// 
        /// Được gọi khi:
        /// - Orders thay đổi (ảnh hưởng đến order stats)
        /// - Products thay đổi (ảnh hưởng đến top products)
        /// 
        /// Sẽ xóa:
        /// - DashboardStats cache
        /// - DashboardRecentOrders cache
        /// - DashboardTopProducts cache
        /// </summary>
        void InvalidateDashboard();

        /// <summary>
        /// InvalidateAllProducts: "Nuclear option" - Xóa TẤT CẢ product-related caches
        /// 
        /// Sử dụng khi:
        /// - Bulk import products
        /// - Bulk update products
        /// - Restructure product data
        /// - Khi không chắc chắn product nào bị ảnh hưởng
        /// 
        /// Lưu ý:
        /// - Chỉ sử dụng khi thực sự cần thiết (bulk operations)
        /// - Có thể gây performance impact
        /// </summary>
        void InvalidateAllProducts();

        /// <summary>
        /// InvalidateAllCategories: "Nuclear option" - Xóa TẤT CẢ category-related caches
        /// 
        /// Sử dụng khi:
        /// - Category restructuring
        /// - Bulk update categories
        /// - Import categories hàng loạt
        /// - Khi không chắc chắn category nào bị ảnh hưởng
        /// 
        /// Lưu ý:
        /// - Chỉ sử dụng khi thực sự cần thiết (bulk operations)
        /// - Có thể gây performance impact
        /// </summary>
        void InvalidateAllCategories();
    }
}
