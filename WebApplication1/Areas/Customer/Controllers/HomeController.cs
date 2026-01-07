using System.Linq;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using WebApplication1.Constants;
using WebApplication1.Data;
using WebApplication1.Services.Caching;
using WebApplication1.Services.Interfaces;

namespace WebApplication1.Areas.Customer.Controllers
{
    [Area("Customer")]
    public class HomeController : Controller
    {
        private readonly ApplicationDbContext _context;
        
        private readonly ICacheService _cache;
        
        private readonly ICouponService _couponService;

        public HomeController(ApplicationDbContext context, ICacheService cache, ICouponService couponService)
        {
            _context = context;
            _cache = cache;
            _couponService = couponService;
        }

        public async Task<IActionResult> Index()
        {
            var banners = _cache.GetOrCreate(CacheKeys.HomepageBanners, () =>
            {
                return _context.Banners
                    .Where(b => b.IsActive && !b.IsDeleted)
                    .OrderBy(b => b.DisplayOrder)
                    .ThenByDescending(b => b.CreatedAt)
                    .ToList();
            }, TimeSpan.FromMinutes(15));

            var featuredProducts = _cache.GetOrCreate(CacheKeys.HomepageFeaturedProducts, () =>
            {
                return _context.Products
                    .Include(p => p.Images)
                    .Include(p => p.Category)
                    .Where(p => p.IsActive && !p.IsDeleted && p.IsFeatured)
                    .OrderByDescending(p => p.CreatedAt)
                    .Take(AppConstants.MaxFeaturedProducts)
                    .ToList();
            }, TimeSpan.FromMinutes(15));

            var otherProducts = _cache.GetOrCreate(CacheKeys.HomepageOtherProducts, () =>
            {
                return _context.Products
                    .Include(p => p.Images)
                    .Include(p => p.Category)
                    .Where(p => p.IsActive && !p.IsDeleted && !p.IsFeatured)
                    .OrderByDescending(p => p.CreatedAt)
                    .Take(12)
                    .ToList();
            }, TimeSpan.FromMinutes(15));

            var availableCoupons = await _couponService.GetAvailableCouponsAsync();

            ViewBag.Banners = banners;
            ViewBag.FeaturedProducts = featuredProducts;
            ViewBag.OtherProducts = otherProducts;
            
            ViewBag.AvailableCoupons = availableCoupons
                .Where(c => c.IsPublic)
                .OrderBy(c => c.EndDate)
                .Take(6)
                .ToList();

            return View();
        }

        [HttpGet]
        public IActionResult Search(string query)
        {
            if (string.IsNullOrWhiteSpace(query))
            {
                return Json(new List<object>());
            }

            var products = _cache.GetOrCreate(CacheKeys.SearchResults(query), () =>
            {
                return _context.Products
                    .Include(p => p.Images)
                    .Where(p => p.IsActive && !p.IsDeleted &&
                           (p.Name.Contains(query) || p.Description.Contains(query)))
                    .OrderByDescending(p => p.ViewCount)
                    .Take(AppConstants.MaxFeaturedProducts)
                    .Select(p => new
                    {
                        id = p.Id,
                        name = p.Name,
                        slug = p.Slug,
                        price = p.Price,
                        discountPrice = p.DiscountPrice,
                        imageUrl = p.Images
                            .OrderBy(i => i.DisplayOrder)
                            .Select(i => i.ImageUrl)
                            .FirstOrDefault() ?? "/img/product/default.jpg"
                    })
                    .ToList();
            }, TimeSpan.FromMinutes(5));

            return Json(products);
        }
    }
}
