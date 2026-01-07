using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using WebApplication1.Data;
using WebApplication1.Services.Caching;
using WebApplication1.Areas.Customer.ViewModels;

namespace WebApplication1.Areas.Customer.Controllers
{
    [Area("Customer")]
    public class ProductsController : Controller
    {
        private readonly ApplicationDbContext _context;

        private readonly ICacheService _cache;

        public ProductsController(ApplicationDbContext context, ICacheService cache)
        {
            _context = context;
            _cache = cache;
        }

        public IActionResult Index(string? categorySlug, string? sort, bool? featured, string? search, decimal? minPrice, decimal? maxPrice, string? brand, int page = 1)
        {
            string categoryName = "Tất Cả Sản Phẩm";
            int? categoryId = null;

            if (!string.IsNullOrEmpty(categorySlug))
            {
                var category = _cache.GetOrCreate(CacheKeys.CategoryBySlug(categorySlug), () =>
                {
                    return _context.Categories
                        .Where(c => c.Slug == categorySlug && c.IsActive)
                        .Select(c => new { c.Id, c.Name })
                        .FirstOrDefault();
                }, TimeSpan.FromHours(1));

                if (category != null)
                {
                    categoryId = category.Id;
                    categoryName = category.Name;
                }
            }

            if (!string.IsNullOrWhiteSpace(search))
            {
                categoryName = $"Kết quả tìm kiếm: \"{search}\"";
            }

            var normalizedMinPrice = (minPrice.HasValue && minPrice.Value >= 0) ? minPrice : null;
            var normalizedMaxPrice = (maxPrice.HasValue && maxPrice.Value >= 0) ? maxPrice : null;
            if (normalizedMinPrice.HasValue && normalizedMaxPrice.HasValue && normalizedMinPrice > normalizedMaxPrice)
            {
                (normalizedMinPrice, normalizedMaxPrice) = (normalizedMaxPrice, normalizedMinPrice);
            }

            var sortKey = sort ?? "newest";
            var isFeatured = featured ?? false;
            var brandFilter = !string.IsNullOrWhiteSpace(brand) ? brand : string.Empty;

            var products = _cache.GetOrCreate(CacheKeys.ProductsList(categorySlug, sortKey, isFeatured, search ?? string.Empty, normalizedMinPrice, normalizedMaxPrice, brandFilter), () =>
            {
                var query = _context.Products
                    .Include(p => p.Category)
                    .Include(p => p.Images.Where(i => !i.IsDeleted))
                    .Where(p => p.IsActive && !p.IsDeleted)
                    .AsQueryable();

                if (categoryId.HasValue)
                {
                    query = query.Where(p => p.CategoryId == categoryId.Value);
                }

                if (isFeatured)
                {
                    query = query.Where(p => p.IsFeatured);
                }

                if (normalizedMinPrice.HasValue)
                {
                    query = query.Where(p => (p.DiscountPrice ?? p.Price) >= normalizedMinPrice.Value);
                }

                if (normalizedMaxPrice.HasValue)
                {
                    query = query.Where(p => (p.DiscountPrice ?? p.Price) <= normalizedMaxPrice.Value);
                }

                if (!string.IsNullOrWhiteSpace(search))
                {
                    query = query.Where(p => p.Name.Contains(search) || p.Description.Contains(search));
                }

                if (!string.IsNullOrWhiteSpace(brand))
                {
                    query = query.Where(p => p.Brand == brand);
                }

                query = sortKey switch
                {
                    "nameAsc" => query.OrderBy(p => p.Name),
                    "nameDesc" => query.OrderByDescending(p => p.Name),
                    "priceAsc" => query.OrderBy(p => p.DiscountPrice ?? p.Price),
                    "priceDesc" => query.OrderByDescending(p => p.DiscountPrice ?? p.Price),
                    "newest" => query.OrderByDescending(p => p.CreatedAt),
                    _ => query.OrderByDescending(p => p.CreatedAt)
                };

                return query.ToList();
            }, TimeSpan.FromMinutes(10));

            const int pageSize = 12;
            var totalItems = products.Count;
            var totalPages = (int)Math.Ceiling((double)totalItems / pageSize);
            
            if (page < 1) page = 1;
            if (page > totalPages && totalPages > 0) page = totalPages;
            
            var pagedProducts = products
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .ToList();

            var availableBrands = _cache.GetOrCreate($"AvailableBrands_{categoryId?.ToString() ?? "all"}", () =>
            {
                var brandQuery = _context.Products
                    .Where(p => p.IsActive && !p.IsDeleted && !string.IsNullOrEmpty(p.Brand))
                    .AsQueryable();

                if (categoryId.HasValue)
                {
                    brandQuery = brandQuery.Where(p => p.CategoryId == categoryId.Value);
                }

                return brandQuery
                    .Select(p => p.Brand)
                    .Distinct()
                    .OrderBy(b => b)
                    .ToList();
            }, TimeSpan.FromHours(1));

            var viewModel = new ProductListViewModel
            {
                Products = pagedProducts,
                CategoryName = categoryName,
                CurrentCategorySlug = categorySlug,
                CurrentSort = sortKey,
                IsFeaturedFilter = isFeatured,
                SearchKeyword = search,
                MinPriceFilter = normalizedMinPrice,
                MaxPriceFilter = normalizedMaxPrice,
                BrandFilter = brand,
                AvailableBrands = availableBrands,
                CurrentPage = page,
                PageSize = pageSize,
                TotalItems = totalItems
            };

            return View(viewModel);
        }
    }
}
