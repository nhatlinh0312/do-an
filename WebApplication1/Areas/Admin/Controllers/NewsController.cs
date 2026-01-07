using Ganss.Xss;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;
using WebApplication1.Areas.Admin.ViewModels;
using WebApplication1.Data;
using WebApplication1.Helpers;
using WebApplication1.Models.Entities;
using WebApplication1.Services.Caching;
using WebApplication1.Services.Interfaces;

namespace WebApplication1.Areas.Admin.Controllers
{
    [Area("Admin")]
    [Authorize(Roles = "Admin,Staff")]
    public class NewsController : Controller
    {
        private const int PageSize = 10;
        private readonly ApplicationDbContext _context;
        private readonly ICloudinaryService _cloudinaryService;
        private readonly ICacheService _cache;
        private readonly ILogger<NewsController> _logger;
        private readonly UserManager<User> _userManager;
        private readonly HtmlSanitizer _htmlSanitizer;
        public NewsController(
            ApplicationDbContext context,
            ICloudinaryService cloudinaryService,
            ICacheService cache,
            ILogger<NewsController> logger,
            UserManager<User> userManager)
        {
            _context = context;
            _cloudinaryService = cloudinaryService;
            _cache = cache;
            _logger = logger;
            _userManager = userManager;
            _htmlSanitizer = new HtmlSanitizer();
            _htmlSanitizer.AllowedSchemes.Add("data");
        }
        public async Task<IActionResult> Index(string? search, int? category, bool? published, int page = 1)
        {
            if (page < 1)
            {
                page = 1;
            }
            var query = _context.News
                .Include(n => n.Author) 
                .Include(n => n.Category) 
                .AsQueryable();
            if (!string.IsNullOrWhiteSpace(search))
            {
                var keyword = search.Trim();
                query = query.Where(n =>
                    EF.Functions.Like(n.Title, $"%{keyword}%") || 
                    EF.Functions.Like(n.Summary ?? string.Empty, $"%{keyword}%") || 
                    EF.Functions.Like(n.Tags ?? string.Empty, $"%{keyword}%")); 
            }
            if (category.HasValue)
            {
                query = query.Where(n => n.CategoryId == category.Value);
            }
            if (published.HasValue)
            {
                query = query.Where(n => n.IsPublished == published.Value);
            }
            var totalItems = await query.CountAsync();
            var totalPages = (int)Math.Ceiling(totalItems / (double)PageSize);
            var pagedNews = await query
                .OrderByDescending(n => n.PublishedAt ?? n.CreatedAt) 
                .ThenByDescending(n => n.CreatedAt) 
                .Skip((page - 1) * PageSize)
                .Take(PageSize)
                .ToListAsync();
            var userIds = pagedNews
                .Where(n => !string.IsNullOrEmpty(n.CreatedBy) || !string.IsNullOrEmpty(n.UpdatedBy))
                .SelectMany(n => new[] { n.CreatedBy, n.UpdatedBy })
                .Where(id => !string.IsNullOrEmpty(id))
                .Distinct()
                .ToList();
            var users = await _userManager.Users
                .Where(u => userIds.Contains(u.Id))
                .Select(u => new { u.Id, u.FullName, u.UserName, u.Email })
                .ToListAsync();
            var userLookup = users.ToDictionary(u => u.Id, u => u);
            var isAdmin = User.IsInRole("Admin");
            var items = pagedNews.Select(n =>
            {
                var item = new NewsListItemViewModel
                {
                    Id = n.Id,
                    Title = n.Title,
                    Category = n.Category != null ? n.Category.Name : null, 
                    AuthorName = n.Author == null
                        ? "Hệ thống" 
                        : (!string.IsNullOrEmpty(n.Author.FullName) ? n.Author.FullName : n.Author.Email), 
                    PublishedAt = n.PublishedAt,
                    ViewCount = n.ViewCount,
                    IsPublished = n.IsPublished,
                    IsFeatured = n.IsFeatured,
                    ImageUrl = n.ImageUrl,
                    CreatedAt = n.CreatedAt,
                    UpdatedAt = n.UpdatedAt
                };
                if (isAdmin)
                {
                    if (!string.IsNullOrEmpty(n.CreatedBy) && userLookup.TryGetValue(n.CreatedBy, out var createdUser))
                    {
                        item.CreatedByName = !string.IsNullOrEmpty(createdUser.FullName)
                            ? createdUser.FullName
                            : (createdUser.UserName ?? createdUser.Email ?? "N/A");
                    }
                    if (!string.IsNullOrEmpty(n.UpdatedBy) && userLookup.TryGetValue(n.UpdatedBy, out var updatedUser))
                    {
                        item.UpdatedByName = !string.IsNullOrEmpty(updatedUser.FullName)
                            ? updatedUser.FullName
                            : (updatedUser.UserName ?? updatedUser.Email ?? "N/A");
                    }
                }

                return item;
            }).ToList();

            var viewModel = new NewsListViewModel
            {
                Items = items,
                CurrentPage = page,
                TotalPages = totalPages,
                TotalItems = totalItems,
                SearchTerm = search,
                CategoryFilter = category,
                PublishedFilter = published,
                CategoryOptions = await BuildCategoryFilterOptionsAsync(category)
            };

            return View(viewModel);
        }
        public async Task<IActionResult> Create()
        {
            var viewModel = new NewsViewModel
            {
                CategoryOptions = await BuildCategoryOptionsAsync() 
            };

            return View(viewModel);
        }
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(NewsViewModel viewModel)
        {
            try
            {
                viewModel.CategoryOptions = await BuildCategoryOptionsAsync(viewModel.CategoryId);
                if (!ModelState.IsValid)
                {
                    var errors = ModelState.Values.SelectMany(v => v.Errors).Select(e => e.ErrorMessage);
                    _logger.LogWarning("Model validation failed: {Errors}", string.Join(", ", errors));
                    return Json(new { success = false, message = "Dữ liệu không hợp lệ", errors });
                }
                if (string.IsNullOrWhiteSpace(viewModel.Content))
                {
                    return Json(new { success = false, message = "Nội dung không được để trống." });
                }
                var normalizedSlug = (viewModel.Slug ?? string.Empty).Trim().ToLowerInvariant();
                if (string.IsNullOrWhiteSpace(normalizedSlug) && !string.IsNullOrWhiteSpace(viewModel.Title))
                {
                    normalizedSlug = viewModel.Title.Trim().ToLowerInvariant()
                        .Replace(" ", "-")
                        .Replace("đ", "d")
                        .Replace("Đ", "d");
                }
                if (string.IsNullOrWhiteSpace(normalizedSlug))
                {
                    return Json(new { success = false, message = "Slug không được để trống." });
                }
                if (await _context.News.AnyAsync(n => n.Slug == normalizedSlug))
                {
                    return Json(new { success = false, message = "Slug đã tồn tại. Vui lòng chọn slug khác." });
                }
                if (viewModel.NewImage == null)
                {
                    return Json(new { success = false, message = "Vui lòng tải lên ảnh đại diện cho bài viết." });
                }
                var (isValidImage, imageError) = FileValidationHelper.ValidateImageFile(viewModel.NewImage, maxSizeInMB: 5);
                if (!isValidImage)
                {
                    return Json(new { success = false, message = imageError });
                }
                string? imageUrl = null;
                try
                {
                    var uploadedImages = await _cloudinaryService.UploadImagesAsync(new List<IFormFile> { viewModel.NewImage }, "news/featured");
                    imageUrl = uploadedImages.FirstOrDefault();
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Error uploading news image");
                    return Json(new { success = false, message = "Không thể upload ảnh. Vui lòng thử lại." });
                }
                if (string.IsNullOrEmpty(imageUrl))
                {
                    return Json(new { success = false, message = "Không nhận được URL ảnh sau khi upload." });
                }
                var sanitizedContent = _htmlSanitizer.Sanitize(viewModel.Content);
                if (string.IsNullOrWhiteSpace(sanitizedContent))
                {
                    return Json(new { success = false, message = "Nội dung sau khi xử lý không hợp lệ." });
                }
                var authorId = User.FindFirstValue(ClaimTypes.NameIdentifier);
                if (string.IsNullOrEmpty(authorId))
                {
                    _logger.LogWarning("User ID not found for user: {UserName}", User.Identity?.Name);
                    return Json(new { success = false, message = "Không xác định được người dùng. Vui lòng đăng nhập lại." });
                }
                var news = new News
                {
                    Title = viewModel.Title.Trim(),
                    Slug = normalizedSlug, 
                    Content = sanitizedContent, 
                    Summary = viewModel.Summary?.Trim(), 
                    ImageUrl = imageUrl, 
                    CloudinaryPublicId = CloudinaryHelper.ExtractPublicId(imageUrl), 
                    CategoryId = viewModel.CategoryId,
                    Tags = viewModel.Tags?.Trim(), 
                    IsPublished = viewModel.IsPublished,
                    IsFeatured = viewModel.IsFeatured,
                    MetaDescription = viewModel.MetaDescription?.Trim(), 
                    MetaKeywords = viewModel.MetaKeywords?.Trim(), 
                    PublishedAt = viewModel.IsPublished ? (viewModel.PublishedAt ?? DateTime.Now) : null, 
                    AuthorId = authorId, 
                    CreatedBy = authorId 
                };
                _context.News.Add(news);
                await _context.SaveChangesAsync();
                InvalidateNewsCache();
                _logger.LogInformation("News created: {Title} by {User}", news.Title, User.Identity?.Name);

                return Json(new { success = true, message = "Tin tức đã được tạo thành công.", redirectUrl = Url.Action("Index") });
            }
            catch (DbUpdateException ex)
            {
                _logger.LogError(ex, "Database error while creating news");
                var innerException = ex.InnerException?.Message ?? ex.Message;
                return Json(new { success = false, message = $"Lỗi cơ sở dữ liệu: {innerException}" });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Unexpected error while creating news");
                return Json(new { success = false, message = $"Đã xảy ra lỗi: {ex.Message}" });
            }
        }
        public async Task<IActionResult> Edit(int id)
        {
            var news = await _context.News
                .IgnoreQueryFilters() 
                .FirstOrDefaultAsync(n => n.Id == id);
            if (news == null)
            {
                return NotFound();
            }
            var viewModel = new NewsViewModel
            {
                Id = news.Id,
                Title = news.Title,
                Slug = news.Slug,
                Content = news.Content,
                Summary = news.Summary,
                ImageUrl = news.ImageUrl,
                CloudinaryPublicId = news.CloudinaryPublicId, 
                CategoryId = news.CategoryId,
                Tags = news.Tags,
                IsPublished = news.IsPublished,
                IsFeatured = news.IsFeatured,
                MetaDescription = news.MetaDescription,
                MetaKeywords = news.MetaKeywords,
                PublishedAt = news.PublishedAt,
                CreatedAt = news.CreatedAt,
                UpdatedAt = news.UpdatedAt,
                CategoryOptions = await BuildCategoryOptionsAsync(news.CategoryId) 
            };
            if (User.IsInRole("Admin"))
            {
                if (!string.IsNullOrEmpty(news.CreatedBy))
                {
                    var createdUser = await _userManager.FindByIdAsync(news.CreatedBy);
                    if (createdUser != null)
                    {
                        viewModel.CreatedByName = !string.IsNullOrEmpty(createdUser.FullName)
                            ? createdUser.FullName
                            : (createdUser.UserName ?? createdUser.Email ?? "N/A");
                    }
                }
                if (!string.IsNullOrEmpty(news.UpdatedBy))
                {
                    var updatedUser = await _userManager.FindByIdAsync(news.UpdatedBy);
                    if (updatedUser != null)
                    {
                        viewModel.UpdatedByName = !string.IsNullOrEmpty(updatedUser.FullName)
                            ? updatedUser.FullName
                            : (updatedUser.UserName ?? updatedUser.Email ?? "N/A");
                    }
                }
                if (!string.IsNullOrEmpty(news.DeletedBy))
                {
                    var deletedUser = await _userManager.FindByIdAsync(news.DeletedBy);
                    if (deletedUser != null)
                    {
                        viewModel.DeletedByName = !string.IsNullOrEmpty(deletedUser.FullName)
                            ? deletedUser.FullName
                            : (deletedUser.UserName ?? deletedUser.Email ?? "N/A");
                    }
                }
            }

            return View(viewModel);
        }
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(int id, NewsViewModel viewModel)
        {
            try
            {
                if (id != viewModel.Id)
                {
                    return Json(new { success = false, message = "ID không hợp lệ." });
                }
                viewModel.CategoryOptions = await BuildCategoryOptionsAsync(viewModel.CategoryId);
                if (!ModelState.IsValid)
                {
                    var errors = ModelState.Values.SelectMany(v => v.Errors).Select(e => e.ErrorMessage);
                    _logger.LogWarning("Model validation failed for Edit: {Errors}", string.Join(", ", errors));
                    return Json(new { success = false, message = "Dữ liệu không hợp lệ", errors });
                }
                if (string.IsNullOrWhiteSpace(viewModel.Content))
                {
                    return Json(new { success = false, message = "Nội dung không được để trống." });
                }
                var normalizedSlug = (viewModel.Slug ?? string.Empty).Trim().ToLowerInvariant();
                if (string.IsNullOrWhiteSpace(normalizedSlug) && !string.IsNullOrWhiteSpace(viewModel.Title))
                {
                    normalizedSlug = viewModel.Title.Trim().ToLowerInvariant()
                        .Replace(" ", "-")
                        .Replace("đ", "d")
                        .Replace("Đ", "d");
                }
                if (string.IsNullOrWhiteSpace(normalizedSlug))
                {
                    return Json(new { success = false, message = "Slug không được để trống." });
                }
                var news = await _context.News
                    .IgnoreQueryFilters() 
                    .FirstOrDefaultAsync(n => n.Id == id);
                if (news == null)
                {
                    return Json(new { success = false, message = "Không tìm thấy bài viết." });
                }
                var slugExists = await _context.News.AnyAsync(n => n.Id != id && n.Slug == normalizedSlug);
                if (slugExists)
                {
                    return Json(new { success = false, message = "Slug đã tồn tại. Vui lòng chọn slug khác." });
                }
                if (viewModel.NewImage != null)
                {
                    var (isValidImage, imageError) = FileValidationHelper.ValidateImageFile(viewModel.NewImage, maxSizeInMB: 5);
                    if (!isValidImage)
                    {
                        return Json(new { success = false, message = imageError });
                    }
                    string? newImageUrl = null;
                    try
                    {
                        var uploadedImages = await _cloudinaryService.UploadImagesAsync(new List<IFormFile> { viewModel.NewImage }, "news/featured");
                        newImageUrl = uploadedImages.FirstOrDefault();
                    }
                    catch (Exception ex)
                    {
                        _logger.LogError(ex, "Error uploading news image during edit");
                        return Json(new { success = false, message = "Không thể upload ảnh mới. Vui lòng thử lại." });
                    }
                    if (!string.IsNullOrEmpty(newImageUrl))
                    {
                        if (!string.IsNullOrEmpty(news.CloudinaryPublicId))
                        {
                            try
                            {
                                await _cloudinaryService.DeleteImageAsync(news.CloudinaryPublicId);
                            }
                            catch (Exception deleteEx)
                            {
                                _logger.LogWarning(deleteEx, "Không thể xóa ảnh cũ trên Cloudinary cho news {NewsId}", news.Id);
                            }
                        }
                        news.ImageUrl = newImageUrl;
                        news.CloudinaryPublicId = CloudinaryHelper.ExtractPublicId(newImageUrl);
                    }
                }
                var sanitizedContent = _htmlSanitizer.Sanitize(viewModel.Content);
                if (string.IsNullOrWhiteSpace(sanitizedContent))
                {
                    return Json(new { success = false, message = "Nội dung sau khi xử lý không hợp lệ." });
                }
                news.Title = viewModel.Title.Trim();
                news.Slug = normalizedSlug; 
                news.Content = sanitizedContent; 
                news.Summary = viewModel.Summary?.Trim(); 
                news.CategoryId = viewModel.CategoryId;
                news.Tags = viewModel.Tags?.Trim(); 
                news.IsFeatured = viewModel.IsFeatured;
                if (viewModel.IsPublished && !news.IsPublished)
                {
                    news.PublishedAt = DateTime.Now;
                }
                else if (!viewModel.IsPublished)
                {
                    news.PublishedAt = null;
                }
                var currentUserId = User.FindFirstValue(ClaimTypes.NameIdentifier);
                news.IsPublished = viewModel.IsPublished;
                news.MetaDescription = viewModel.MetaDescription?.Trim(); 
                news.MetaKeywords = viewModel.MetaKeywords?.Trim(); 
                news.UpdatedAt = DateTime.Now;
                news.UpdatedBy = currentUserId; 
                await _context.SaveChangesAsync();
                InvalidateNewsCache();
                _logger.LogInformation("News updated: {NewsId} by {User}", news.Id, User.Identity?.Name);

                return Json(new { success = true, message = "Cập nhật bài viết thành công.", redirectUrl = Url.Action("Index") });
            }
            catch (DbUpdateException ex)
            {
                _logger.LogError(ex, "Database error while updating news");
                var innerException = ex.InnerException?.Message ?? ex.Message;
                return Json(new { success = false, message = $"Lỗi cơ sở dữ liệu: {innerException}" });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Unexpected error while updating news");
                return Json(new { success = false, message = $"Đã xảy ra lỗi: {ex.Message}" });
            }
        }
        public async Task<IActionResult> Details(int id)
        {
            var news = await _context.News
                .IgnoreQueryFilters() 
                .Include(n => n.Author)
                .FirstOrDefaultAsync(n => n.Id == id);

            if (news == null)
            {
                return NotFound();
            }

            var viewModel = new NewsViewModel
            {
                Id = news.Id,
                Title = news.Title,
                Slug = news.Slug,
                Content = news.Content,
                Summary = news.Summary,
                ImageUrl = news.ImageUrl,
                CategoryId = news.CategoryId,
                Tags = news.Tags,
                IsPublished = news.IsPublished,
                IsFeatured = news.IsFeatured,
                MetaDescription = news.MetaDescription,
                MetaKeywords = news.MetaKeywords,
                PublishedAt = news.PublishedAt,
                CreatedAt = news.CreatedAt,
                UpdatedAt = news.UpdatedAt
            };

            ViewBag.CategoryName = news.Category?.Name;

            ViewBag.AuthorName = !string.IsNullOrEmpty(news.Author?.FullName)
                ? news.Author.FullName
                : news.Author?.Email;

            if (User.IsInRole("Admin"))
            {
                if (!string.IsNullOrEmpty(news.CreatedBy))
                {
                    var createdUser = await _userManager.FindByIdAsync(news.CreatedBy);
                    if (createdUser != null)
                    {
                        viewModel.CreatedByName = !string.IsNullOrEmpty(createdUser.FullName)
                            ? createdUser.FullName
                            : (createdUser.UserName ?? createdUser.Email ?? "N/A");
                    }
                }

                if (!string.IsNullOrEmpty(news.UpdatedBy))
                {
                    var updatedUser = await _userManager.FindByIdAsync(news.UpdatedBy);
                    if (updatedUser != null)
                    {
                        viewModel.UpdatedByName = !string.IsNullOrEmpty(updatedUser.FullName)
                            ? updatedUser.FullName
                            : (updatedUser.UserName ?? updatedUser.Email ?? "N/A");
                    }
                }

                if (!string.IsNullOrEmpty(news.DeletedBy))
                {
                    var deletedUser = await _userManager.FindByIdAsync(news.DeletedBy);
                    if (deletedUser != null)
                    {
                        viewModel.DeletedByName = !string.IsNullOrEmpty(deletedUser.FullName)
                            ? deletedUser.FullName
                            : (deletedUser.UserName ?? deletedUser.Email ?? "N/A");
                    }
                }
            }

            return View(viewModel);
        }
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Delete(int id)
        {
            var news = await _context.News.FirstOrDefaultAsync(n => n.Id == id);
            if (news == null)
            {
                return Json(new { success = false, message = "Không tìm thấy bài viết." });
            }
            var currentUserId = User.FindFirstValue(ClaimTypes.NameIdentifier);

            news.IsDeleted = true;
            news.UpdatedAt = DateTime.Now;
            news.DeletedBy = currentUserId; 
            await _context.SaveChangesAsync();
            InvalidateNewsCache();

            _logger.LogWarning("News soft deleted: {NewsId} by {User}", news.Id, User.Identity?.Name);

            return Json(new { success = true, message = "Đã đưa bài viết vào thùng rác." });
        }
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> TogglePublished(int id)
        {
            var news = await _context.News.FirstOrDefaultAsync(n => n.Id == id);
            if (news == null)
            {
                return Json(new { success = false, message = "Không tìm thấy bài viết." });
            }

            news.IsPublished = !news.IsPublished;
            news.PublishedAt = news.IsPublished ? DateTime.Now : null;
            news.UpdatedAt = DateTime.Now;

            await _context.SaveChangesAsync();
            InvalidateNewsCache();

            _logger.LogInformation("News published toggled: {NewsId} -> {Status}", news.Id, news.IsPublished);

            return Json(new
            {
                success = true,
                message = $"Đã {(news.IsPublished ? "xuất bản" : "gỡ xuống")} bài viết.",
                isPublished = news.IsPublished
            });
        }
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ToggleFeatured(int id)
        {
            var news = await _context.News.FirstOrDefaultAsync(n => n.Id == id);
            if (news == null)
            {
                return Json(new { success = false, message = "Không tìm thấy bài viết." });
            }

            news.IsFeatured = !news.IsFeatured;
            news.UpdatedAt = DateTime.Now;
            await _context.SaveChangesAsync();
            InvalidateNewsCache();

            _logger.LogInformation("News featured toggled: {NewsId} -> {Status}", news.Id, news.IsFeatured);

            return Json(new
            {
                success = true,
                message = news.IsFeatured ? "Đã đánh dấu tin nổi bật." : "Đã bỏ đánh dấu nổi bật.",
                isFeatured = news.IsFeatured
            });
        }
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> UploadImage(IFormFile file)
        {
            try
            {
                if (file == null || file.Length == 0)
                {
                    return Json(new { success = false, message = "Không có file được chọn." });
                }

                var (isValid, errorMessage) = FileValidationHelper.ValidateImageFile(file, maxSizeInMB: 5);
                if (!isValid)
                {
                    return Json(new { success = false, message = errorMessage });
                }

                var imageUrl = await _cloudinaryService.UploadImageAsync(file, "news/content");
                if (string.IsNullOrEmpty(imageUrl))
                {
                    return Json(new { success = false, message = "Không thể upload ảnh." });
                }

                return Json(new { success = true, url = imageUrl });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error uploading CKEditor image");
                return Json(new { success = false, message = "Lỗi khi upload ảnh." });
            }
        }
        private async Task<List<SelectListItem>> BuildCategoryOptionsAsync(int? selected = null)
        {
            var categories = await _context.NewsCategories
                .Where(c => c.IsActive && !c.IsDeleted)
                .OrderBy(c => c.DisplayOrder)
                .ThenBy(c => c.Name)
                .Select(c => new SelectListItem
                {
                    Value = c.Id.ToString(),
                    Text = c.Name,
                    Selected = selected.HasValue && c.Id == selected.Value
                })
                .ToListAsync();

            categories.Insert(0, new SelectListItem
            {
                Value = "",
                Text = "Tất cả",
                Selected = !selected.HasValue
            });

            return categories;
        }
        private async Task<List<SelectListItem>> BuildCategoryFilterOptionsAsync(int? selected = null)
        {
            var categories = await _context.NewsCategories
                .Where(c => c.IsActive && !c.IsDeleted)
                .OrderBy(c => c.DisplayOrder)
                .ThenBy(c => c.Name)
                .Select(c => new SelectListItem
                {
                    Value = c.Id.ToString(),
                    Text = c.Name,
                    Selected = selected.HasValue && c.Id == selected.Value
                })
                .ToListAsync();

            categories.Insert(0, new SelectListItem
            {
                Value = "",
                Text = "Tất cả",
                Selected = !selected.HasValue
            });

            return categories;
        }
        private void InvalidateNewsCache()
        {
            _cache.RemoveByPrefix(CacheKeys.NewsPrefix);
        }
    }
}

