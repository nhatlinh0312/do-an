using Microsoft.AspNetCore.Mvc;
using WebApplication1.Data;
using WebApplication1.Services.Caching;

namespace WebApplication1.ViewComponents
{
    /// <summary>
    /// CategoryMenuViewComponent: Hiển thị menu danh mục (navigation) cho Customer
    ///
    /// Mục đích:
    /// - Tải danh sách danh mục active để hiển thị trên menu
    /// - Sắp xếp theo DisplayOrder, sau đó theo Name
    /// - Cache danh sách để giảm truy vấn DB
    ///
    /// Caching:
    /// - Cache key: CacheKeys.CategoriesActiveMenu
    /// - TTL: 1 giờ (danh mục ít thay đổi)
    /// </summary>
    public class CategoryMenuViewComponent : ViewComponent
    {
        /// <summary>
        /// _context: DbContext để truy vấn Categories
        /// </summary>
        private readonly ApplicationDbContext _context;

        /// <summary>
        /// _cache: Cache service để cache danh sách categories
        /// </summary>
        private readonly ICacheService _cache;

        /// <summary>
        /// Constructor: Khởi tạo ViewComponent với DI
        /// </summary>
        public CategoryMenuViewComponent(ApplicationDbContext context, ICacheService cache)
        {
            _context = context;
            _cache = cache;
        }

        /// <summary>
        /// InvokeAsync: Lấy danh sách danh mục active cho menu
        /// </summary>
        public async Task<IViewComponentResult> InvokeAsync()
        {
            // Lấy categories từ cache; nếu chưa có thì query DB rồi cache 1 giờ
            var categories = await _cache.GetOrCreateAsync(CacheKeys.CategoriesActiveMenu, async () =>
            {
                // Chỉ lấy danh mục active, chưa bị xóa; sắp xếp theo DisplayOrder -> Name
                return await Task.FromResult(_context.Categories
                    .Where(c => c.IsActive && !c.IsDeleted)
                    .OrderBy(c => c.DisplayOrder)
                    .ThenBy(c => c.Name)
                    .ToList());
            }, TimeSpan.FromHours(1));

            return View(categories);
        }
    }
}
