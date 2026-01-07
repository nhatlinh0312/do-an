using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using WebApplication1.Areas.Customer.ViewModels;
using WebApplication1.Data;
using WebApplication1.Services.Caching;

namespace WebApplication1.Areas.Customer.Controllers
{
    [Area("Customer")]
    public class NewsController : Controller
    {
        private const int PageSize = 9;
        
        private readonly ApplicationDbContext _context;
        
        private readonly ICacheService _cache;

        public NewsController(ApplicationDbContext context, ICacheService cache)
        {
            _context = context;
            _cache = cache;
        }

        public async Task<IActionResult> Index(int? category, string? search, int page = 1)
        {
            if (page < 1)
            {
                page = 1;
            }

            var cacheKey = CacheKeys.NewsList(category, page, search);

            var viewModel = await _cache.GetOrCreateAsync(cacheKey, async () =>
            {
                var query = _context.News
                    .Include(n => n.Author)
                    .Include(n => n.Category)
                    .Where(n => n.IsPublished && !n.IsDeleted)
                    .AsQueryable();

                if (category.HasValue)
                {
                    query = query.Where(n => n.CategoryId == category.Value);
                }

                if (!string.IsNullOrWhiteSpace(search))
                {
                    var keyword = search.Trim();
                    query = query.Where(n =>
                        EF.Functions.Like(n.Title, $"%{keyword}%") ||
                        EF.Functions.Like(n.Summary ?? string.Empty, $"%{keyword}%") ||
                        EF.Functions.Like(n.Tags ?? string.Empty, $"%{keyword}%"));
                }

                var featuredNews = page == 1
                    ? await query.Where(n => n.IsFeatured)
                        .OrderByDescending(n => n.PublishedAt ?? n.CreatedAt)
                        .Take(2)
                        .Select(n => new CustomerNewsItemViewModel
                        {
                            Id = n.Id,
                            Title = n.Title,
                            Slug = n.Slug,
                            Summary = n.Summary,
                            ImageUrl = n.ImageUrl,
                            Category = n.Category != null ? n.Category.Name : null,
                            AuthorName = n.Author == null
                                ? "Hệ thống"
                                : (!string.IsNullOrEmpty(n.Author.FullName) ? n.Author.FullName : n.Author.Email),
                            PublishedAt = n.PublishedAt,
                            ViewCount = n.ViewCount,
                            IsFeatured = n.IsFeatured,
                            Tags = n.Tags
                        })
                        .ToListAsync()
                    : new List<CustomerNewsItemViewModel>();

                var newsQuery = query.Where(n => !n.IsFeatured || page > 1);
                var totalItems = await newsQuery.CountAsync();
                var totalPages = totalItems > 0 ? (int)Math.Ceiling(totalItems / (double)PageSize) : 1;

                var news = await newsQuery
                    .OrderByDescending(n => n.PublishedAt ?? n.CreatedAt)
                    .ThenByDescending(n => n.CreatedAt)
                    .Skip((page - 1) * PageSize)
                    .Take(PageSize)
                    .Select(n => new CustomerNewsItemViewModel
                    {
                        Id = n.Id,
                        Title = n.Title,
                        Slug = n.Slug,
                        Summary = n.Summary,
                        ImageUrl = n.ImageUrl,
                        Category = n.Category != null ? n.Category.Name : null,
                        AuthorName = n.Author == null
                            ? "Hệ thống"
                            : (!string.IsNullOrEmpty(n.Author.FullName) ? n.Author.FullName : n.Author.Email),
                        PublishedAt = n.PublishedAt,
                        ViewCount = n.ViewCount,
                        IsFeatured = n.IsFeatured,
                        Tags = n.Tags
                    })
                    .ToListAsync();

                var categories = await _context.NewsCategories
                    .Where(c => c.IsActive && !c.IsDeleted)
                    .OrderBy(c => c.DisplayOrder)
                    .ThenBy(c => c.Name)
                    .Select(c => new CustomerNewsCategoryViewModel
                    {
                        Id = c.Id,
                        Name = c.Name
                    })
                    .ToListAsync();

                return new CustomerNewsListViewModel
                {
                    FeaturedNews = featuredNews,
                    News = news,
                    CurrentPage = page,
                    TotalPages = totalPages,
                    SearchTerm = search,
                    CategoryFilter = category,
                    Categories = categories
                };
            }, TimeSpan.FromMinutes(10));

            if (viewModel.TotalPages > 0 && page > viewModel.TotalPages)
            {
                return RedirectToAction("Index", new { category, search, page = viewModel.TotalPages });
            }

            return View(viewModel);
        }

        public async Task<IActionResult> Details(string slug)
        {
            if (string.IsNullOrWhiteSpace(slug))
            {
                return NotFound();
            }

            var cacheKey = CacheKeys.NewsBySlug(slug);
            var news = await _cache.GetOrCreateAsync(cacheKey, async () =>
            {
                return await _context.News
                    .Include(n => n.Author)
                    .Include(n => n.Category)
                    .FirstOrDefaultAsync(n => n.Slug == slug && n.IsPublished && !n.IsDeleted);
            }, TimeSpan.FromMinutes(15));

            if (news == null)
            {
                return NotFound();
            }

            news.ViewCount++;
            _context.News.Update(news);
            await _context.SaveChangesAsync();

            _cache.Remove(cacheKey);
            _cache.RemoveByPrefix(CacheKeys.NewsPrefix);

            var relatedNews = await _cache.GetOrCreateAsync($"{CacheKeys.NewsPrefix}Related:{news.Id}", async () =>
            {
                var query = _context.News
                    .Include(n => n.Author)
                    .Include(n => n.Category)
                    .Where(n => n.IsPublished && !n.IsDeleted && n.Id != news.Id);

                if (news.CategoryId.HasValue)
                {
                    query = query.Where(n => n.CategoryId == news.CategoryId.Value);
                }

                return await query
                    .OrderByDescending(n => n.PublishedAt ?? n.CreatedAt)
                    .Take(3)
                    .Select(n => new CustomerNewsItemViewModel
                    {
                        Id = n.Id,
                        Title = n.Title,
                        Slug = n.Slug,
                        Summary = n.Summary,
                        ImageUrl = n.ImageUrl,
                        Category = n.Category != null ? n.Category.Name : null,
                        AuthorName = n.Author == null
                            ? "Hệ thống"
                            : (!string.IsNullOrEmpty(n.Author.FullName) ? n.Author.FullName : n.Author.Email),
                        PublishedAt = n.PublishedAt,
                        ViewCount = n.ViewCount,
                        IsFeatured = n.IsFeatured,
                        Tags = n.Tags
                    })
                    .ToListAsync();
            }, TimeSpan.FromMinutes(30));

            var viewModel = new CustomerNewsDetailsViewModel
            {
                News = new CustomerNewsItemViewModel
                {
                    Id = news.Id,
                    Title = news.Title,
                    Slug = news.Slug,
                    Summary = news.Summary,
                    ImageUrl = news.ImageUrl,
                    Category = news.Category?.Name,
                    AuthorName = news.Author == null
                        ? "Hệ thống"
                        : (!string.IsNullOrEmpty(news.Author.FullName) ? news.Author.FullName : news.Author.Email),
                    PublishedAt = news.PublishedAt,
                    ViewCount = news.ViewCount,
                    IsFeatured = news.IsFeatured,
                    Tags = news.Tags
                },
                RelatedNews = relatedNews
            };

            ViewBag.Content = news.Content;
            ViewBag.MetaDescription = news.MetaDescription;
            ViewBag.MetaKeywords = news.MetaKeywords;

            return View(viewModel);
        }
    }
}

