using WebApplication1.Models.Entities;

namespace WebApplication1.Services.Caching
{
    /// <summary>
    /// Smart cache invalidation service, xóa cache chính xác khi data thay đổi.
    /// </summary>
    public class CacheInvalidationService : ICacheInvalidationService
    {
        private readonly ICacheService _cache;

        public CacheInvalidationService(ICacheService cache)
        {
            _cache = cache;
        }

        /// <summary>
        /// Xóa tất cả cache liên quan đến một product.
        /// </summary>
        public void InvalidateProduct(Product product)
        {
            _cache.Remove(CacheKeys.ProductById(product.Id));
            _cache.Remove(CacheKeys.ProductBySlug(product.Slug));

            // Xóa lists và search results
            _cache.RemoveByPrefix(CacheKeys.ProductsListPrefix);
            InvalidateSearch();

            if (product.IsFeatured)
            {
                InvalidateHomepage();
            }
        }

        /// <summary>
        /// Xóa tất cả cache liên quan đến một category.
        /// </summary>
        public void InvalidateCategory(Category category)
        {
            _cache.Remove(CacheKeys.CategoryById(category.Id));
            _cache.Remove(CacheKeys.CategoryBySlug(category.Slug));

            _cache.Remove(CacheKeys.CategoriesActiveMenu);
            _cache.Remove(CacheKeys.CategoriesSidebar);

            // Products list sẽ chứa category info nên cần xóa
            _cache.RemoveByPrefix(CacheKeys.ProductsListPrefix);
        }

        /// <summary>
        /// Xóa tất cả cache liên quan đến một order.
        /// </summary>
        public void InvalidateOrder(Order order)
        {
            _cache.Remove(CacheKeys.OrderById(order.Id));
            _cache.Remove(CacheKeys.OrdersByUser(order.UserId));
            InvalidateDashboard();
        }

        /// <summary>
        /// Xóa tất cả cache search results.
        /// </summary>
        public void InvalidateSearch()
        {
            _cache.RemoveByPrefix(CacheKeys.SearchPrefix);
        }

        /// <summary>
        /// Xóa cache homepage.
        /// </summary>
        public void InvalidateHomepage()
        {
            _cache.Remove(CacheKeys.HomepageFeaturedProducts);
            _cache.Remove(CacheKeys.HomepageOtherProducts);
        }

        /// <summary>
        /// Xóa cache dashboard statistics.
        /// </summary>
        public void InvalidateDashboard()
        {
            _cache.Remove(CacheKeys.DashboardStats);
            _cache.Remove(CacheKeys.DashboardRecentOrders);
            _cache.Remove(CacheKeys.DashboardTopProducts);
        }

        /// <summary>
        /// Xóa TẤT CẢ product-related caches (dùng cho bulk operations).
        /// </summary>
        public void InvalidateAllProducts()
        {
            _cache.RemoveByPrefix(CacheKeys.ProductPrefix);
            _cache.RemoveByPrefix(CacheKeys.ProductsListPrefix);
            InvalidateHomepage();
            InvalidateSearch();
            InvalidateDashboard();
        }

        /// <summary>
        /// Xóa TẤT CẢ category-related caches (dùng cho bulk operations).
        /// </summary>
        public void InvalidateAllCategories()
        {
            _cache.RemoveByPrefix(CacheKeys.CategoryPrefix);
            _cache.RemoveByPrefix(CacheKeys.CategoriesPrefix);
            _cache.RemoveByPrefix(CacheKeys.ProductsListPrefix);
        }
    }
}
