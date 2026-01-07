using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using WebApplication1.Constants;
using WebApplication1.Data;
using WebApplication1.Services.Caching;
using WebApplication1.Areas.Customer.ViewModels;

namespace WebApplication1.Areas.Customer.Controllers
{
    [Area("Customer")]
    public class ProductDetailsController : Controller
    {
        private readonly ApplicationDbContext _context;
        
        private readonly ICacheService _cache;

        public ProductDetailsController(ApplicationDbContext context, ICacheService cache)
        {
            _context = context;
            _cache = cache;
        }

        [HttpGet]
        public async Task<IActionResult> Index(string slug)
        {
            if (string.IsNullOrEmpty(slug))
            {
                return NotFound();
            }

            var product = await _context.Products
                .Include(p => p.Category)
                .Include(p => p.Images.Where(i => !i.IsDeleted))
                .FirstOrDefaultAsync(p => p.Slug == slug && p.IsActive);

            if (product == null)
            {
                return NotFound();
            }

            product.ViewCount++;
            await _context.SaveChangesAsync();

            var relatedProducts = _cache.GetOrCreate($"{CacheKeys.ProductPrefix}Related:Category_{product.CategoryId}", () =>
            {
                return _context.Products
                    .Where(p => p.IsActive && p.CategoryId == product.CategoryId)
                    .Select(p => new RelatedProductViewModel
                    {
                        Id = p.Id,
                        Name = p.Name,
                        Slug = p.Slug,
                        Price = p.Price,
                        DiscountPrice = p.DiscountPrice,
                        MainImageUrl = p.Images
                            .Where(i => !i.IsDeleted)
                            .OrderBy(i => i.DisplayOrder)
                            .Select(i => i.ImageUrl)
                            .FirstOrDefault(),
                        IsFeatured = p.IsFeatured
                    })
                    .ToList();
            }, TimeSpan.FromMinutes(15));

            var random = new Random();
            relatedProducts = relatedProducts
                .Where(p => p.Id != product.Id)
                .OrderBy(x => random.Next())
                .Take(AppConstants.MaxRelatedProducts)
                .ToList();

            var viewModel = new ProductDetailViewModel
            {
                Id = product.Id,
                Name = product.Name,
                Slug = product.Slug,
                Description = product.Description ?? string.Empty,
                Price = product.Price,
                DiscountPrice = product.DiscountPrice,
                Stock = product.Stock,
                Brand = product.Brand ?? string.Empty,
                Weight = product.Weight ?? string.Empty,
                GripSize = product.GripSize ?? string.Empty,
                Material = product.Material ?? string.Empty,
                Colors = product.Colors ?? string.Empty,
                CategoryId = product.CategoryId,
                CategoryName = product.Category?.Name ?? string.Empty,
                CategorySlug = product.Category?.Slug ?? string.Empty,
                IsActive = product.IsActive,
                IsFeatured = product.IsFeatured,
                ViewCount = product.ViewCount,
                ProductImages = product.Images
                    .Where(i => !i.IsDeleted)
                    .OrderBy(i => i.DisplayOrder)
                    .Select(i => new ProductDetailImageViewModel
                    {
                        Id = i.Id,
                        ImageUrl = i.ImageUrl,
                        DisplayOrder = i.DisplayOrder,
                        IsPrimary = i.IsPrimary,
                        AltText = i.AltText ?? string.Empty
                    })
                    .ToList(),
                RelatedProducts = relatedProducts
            };

            return View(viewModel);
        }
    }
}
