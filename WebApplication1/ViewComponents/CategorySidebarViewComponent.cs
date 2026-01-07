using Microsoft.AspNetCore.Mvc;
using WebApplication1.Data;
using WebApplication1.Services.Caching;

namespace WebApplication1.ViewComponents
{
    /// <summary>
    /// CategorySidebarViewComponent: Hiển thị danh sách danh mục ở sidebar (Customer)
    ///
    /// Mục đích:
    /// - Tải danh mục active để hiển thị ở sidebar
    /// - Đánh dấu danh mục hiện tại (currentCategorySlug) để highlight
    /// - Cache danh mục để giảm truy vấn DB
    ///
    /// Caching:
    /// - Cache key: CacheKeys.CategoriesSidebar
    /// - TTL: 1 giờ (danh mục ít thay đổi)
    /// </summary>
    public class CategorySidebarViewComponent : ViewComponent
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
        public CategorySidebarViewComponent(ApplicationDbContext context, ICacheService cache)
        {
            _context = context;
            _cache = cache;
        }

        /// <summary>
        /// InvokeAsync: Lấy danh sách danh mục active cho sidebar
        /// </summary>
        /// <param name="currentCategorySlug">Slug danh mục hiện tại để highlight</param>
        public async Task<IViewComponentResult> InvokeAsync(string? currentCategorySlug)
        {
            // Lưu slug hiện tại để view biết category nào đang được chọn
            ViewBag.CurrentCategorySlug = currentCategorySlug;

            // Lấy categories từ cache; nếu chưa có thì query DB rồi cache 1 giờ
            var categories = await _cache.GetOrCreateAsync(CacheKeys.CategoriesSidebar, async () =>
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
