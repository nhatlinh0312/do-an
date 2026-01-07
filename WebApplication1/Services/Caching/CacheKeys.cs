using System;
using System.Globalization;

namespace WebApplication1.Services.Caching
{
    /// <summary>
    /// Centralized cache keys management.
    /// Naming Convention: "{Entity}:{Type}:{Identifier}"
    /// </summary>
    public static class CacheKeys
    {
        // ==================== PRODUCT ====================
        public const string ProductPrefix = "Product:";
        public const string ProductsListPrefix = "Products:List:";

        public static string ProductById(int productId) => $"Product:Id:{productId}";
        public static string ProductBySlug(string slug) => $"Product:Slug:{slug}";

        public static string ProductsList(string? categorySlug, string sort, bool isFeatured, string search, decimal? minPrice, decimal? maxPrice, string brand = "")
        {
            var category = categorySlug ?? "all";
            var searchKey = string.IsNullOrWhiteSpace(search) ? "none" : search.ToLower().Trim();
            var minKey = minPrice.HasValue ? minPrice.Value.ToString("0.##", CultureInfo.InvariantCulture) : "none";
            var maxKey = maxPrice.HasValue ? maxPrice.Value.ToString("0.##", CultureInfo.InvariantCulture) : "none";
            var brandKey = string.IsNullOrWhiteSpace(brand) ? "none" : brand.ToLower().Trim();
            
            return $"Products:List:Category_{category}_Sort_{sort}_Featured_{isFeatured}_Search_{searchKey}_Min_{minKey}_Max_{maxKey}_Brand_{brandKey}";
        }

        // ==================== CATEGORY ====================
        public const string CategoryPrefix = "Category:";
        public const string CategoriesPrefix = "Categories:";
        public const string CategoriesActiveMenu = "Categories:Active:Menu";
        public const string CategoriesSidebar = "Categories:Sidebar";

        public static string CategoryById(int categoryId) => $"Category:Id:{categoryId}";
        public static string CategoryBySlug(string slug) => $"Category:Slug:{slug}";

        // ==================== HOMEPAGE ====================
        public const string HomepagePrefix = "Homepage:";
        public const string HomepageFeaturedProducts = "Homepage:FeaturedProducts";
        public const string HomepageOtherProducts = "Homepage:OtherProducts";
        public const string HomepageBanners = "Homepage:Banners";
        public const string BannerPrefix = "Banner:";

        // ==================== SEARCH ====================
        public const string SearchPrefix = "Search:";
        public static string SearchResults(string query) => $"Search:{query.ToLower().Trim()}";

        // ==================== DASHBOARD ====================
        public const string DashboardPrefix = "Dashboard:";
        public const string DashboardStats = "Dashboard:Stats";
        public const string DashboardRecentOrders = "Dashboard:RecentOrders";
        public const string DashboardTopProducts = "Dashboard:TopProducts";

        // ==================== ORDER ====================
        public const string OrderPrefix = "Order:";
        public static string OrderById(int orderId) => $"Order:Id:{orderId}";
        public static string OrdersByUser(string userId) => $"Orders:User:{userId}";

        // ==================== CART ====================
        public const string CartPrefix = "Cart:";
        public static string CartByUser(string userId) => $"Cart:User:{userId}";

        // ==================== NEWS ====================
        public const string NewsPrefix = "News:";
        public const string NewsFeatured = "News:Featured";
        public const string NewsCategories = "News:Categories";

        public static string NewsList(int? category, int page, string? search = null)
        {
            var categoryKey = category.HasValue ? category.Value.ToString() : "all";
            var searchKey = string.IsNullOrWhiteSpace(search) ? "none" : search.ToLower().Trim();
            return $"News:List:Category_{categoryKey}:Page_{page}:Search_{searchKey}";
        }

        public static string NewsBySlug(string slug) => $"News:Slug:{slug}";
    }
}
