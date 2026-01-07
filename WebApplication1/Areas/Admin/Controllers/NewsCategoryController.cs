using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;
using WebApplication1.Areas.Admin.ViewModels;
using WebApplication1.Data;
using WebApplication1.Models.Entities;
using WebApplication1.Services.Caching;
using WebApplication1.Services.Interfaces;
using WebApplication1.Constants;

namespace WebApplication1.Areas.Admin.Controllers
{
    [Area("Admin")]
    [Authorize(Roles = "Admin,Staff")]
    public class NewsCategoryController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly ICacheService _cache;
        private readonly ILogger<NewsCategoryController> _logger;
        private readonly UserManager<User> _userManager;
        public NewsCategoryController(
            ApplicationDbContext context,
            ICacheService cache,
            ILogger<NewsCategoryController> logger,
            UserManager<User> userManager)
        {
            _context = context;
            _cache = cache;
            _logger = logger;
            _userManager = userManager;
        }
        public async Task<IActionResult> Index(string? search, int page = 1)
        {
            var query = _context.NewsCategories
                .AsQueryable();
            if (!string.IsNullOrWhiteSpace(search))
            {
                var keyword = search.Trim();
                query = query.Where(c =>
                    EF.Functions.Like(c.Name, $"%{keyword}%") || 
                    EF.Functions.Like(c.Slug, $"%{keyword}%") || 
                    EF.Functions.Like(c.Description ?? string.Empty, $"%{keyword}%")); 
            }
            var pageSize = AppConstants.DefaultPageSize;
            if (page < 1)
            {
                page = 1;
            }
            var totalItems = await query.CountAsync();
            var totalPages = (int)Math.Ceiling(totalItems / (double)pageSize);
            if (totalPages == 0)
            {
                totalPages = 1;
            }
            if (page > totalPages)
            {
                page = totalPages;
            }
            var pagedCategories = await query
                .OrderBy(c => c.DisplayOrder) 
                .ThenBy(c => c.Name) 
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .Include(c => c.News) 
                .ToListAsync();
            var userIds = pagedCategories
                .Where(c => !string.IsNullOrEmpty(c.CreatedBy) || !string.IsNullOrEmpty(c.UpdatedBy))
                .SelectMany(c => new[] { c.CreatedBy, c.UpdatedBy })
                .Where(id => !string.IsNullOrEmpty(id))
                .Distinct()
                .ToList();
            var users = await _userManager.Users
                .Where(u => userIds.Contains(u.Id))
                .Select(u => new { u.Id, u.FullName, u.UserName, u.Email })
                .ToListAsync();
            var userLookup = users.ToDictionary(u => u.Id, u => u);
            var isAdmin = User.IsInRole("Admin");
            var categories = pagedCategories.Select(c =>
            {
                var vm = new NewsCategoryViewModel
                {
                    Id = c.Id,
                    Name = c.Name,
                    Slug = c.Slug,
                    Description = c.Description,
                    DisplayOrder = c.DisplayOrder,
                    IsActive = c.IsActive,
                    CreatedAt = c.CreatedAt,
                    UpdatedAt = c.UpdatedAt,
                    NewsCount = c.News.Count(n => !n.IsDeleted) 
                };
                if (isAdmin)
                {
                    if (!string.IsNullOrEmpty(c.CreatedBy) && userLookup.TryGetValue(c.CreatedBy, out var createdUser))
                    {
                        vm.CreatedByName = !string.IsNullOrEmpty(createdUser.FullName)
                            ? createdUser.FullName
                            : (createdUser.UserName ?? createdUser.Email ?? "N/A");
                    }
                    if (!string.IsNullOrEmpty(c.UpdatedBy) && userLookup.TryGetValue(c.UpdatedBy, out var updatedUser))
                    {
                        vm.UpdatedByName = !string.IsNullOrEmpty(updatedUser.FullName)
                            ? updatedUser.FullName
                            : (updatedUser.UserName ?? updatedUser.Email ?? "N/A");
                    }
                }

                return vm;
            }).ToList();
            var viewModel = new NewsCategoryListViewModel
            {
                Items = categories,
                SearchTerm = search,
                TotalItems = totalItems,
                CurrentPage = page,
                TotalPages = totalPages,
                PageSize = pageSize
            };

            return View(viewModel);
        }
        public IActionResult Create()
        {
            return View(new NewsCategoryViewModel());
        }
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(NewsCategoryViewModel viewModel)
        {
            try
            {
                if (!ModelState.IsValid)
                {
                    var errors = ModelState.Values.SelectMany(v => v.Errors).Select(e => e.ErrorMessage);
                    _logger.LogWarning("Model validation failed: {Errors}", string.Join(", ", errors));
                    return Json(new { success = false, message = "Dữ liệu không hợp lệ", errors });
                }
                var normalizedSlug = (viewModel.Slug ?? string.Empty).Trim().ToLowerInvariant();
                if (string.IsNullOrWhiteSpace(normalizedSlug) && !string.IsNullOrWhiteSpace(viewModel.Name))
                {
                    normalizedSlug = viewModel.Name.Trim().ToLowerInvariant()
                        .Replace(" ", "-")
                        .Replace("đ", "d")
                        .Replace("Đ", "d");
                }
                if (string.IsNullOrWhiteSpace(normalizedSlug))
                {
                    return Json(new { success = false, message = "Slug không được để trống." });
                }
                if (await _context.NewsCategories.AnyAsync(c => c.Slug == normalizedSlug))
                {
                    return Json(new { success = false, message = "Slug đã tồn tại. Vui lòng chọn slug khác." });
                }
                var currentUserId = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
                var category = new NewsCategory
                {
                    Name = viewModel.Name.Trim(),
                    Slug = normalizedSlug, 
                    Description = viewModel.Description?.Trim(), 
                    DisplayOrder = viewModel.DisplayOrder,
                    IsActive = viewModel.IsActive,
                    CreatedBy = currentUserId 
                };
                _context.NewsCategories.Add(category);
                await _context.SaveChangesAsync();
                InvalidateCache();
                _logger.LogInformation("News category created: {Name} by {User}", category.Name, User.Identity?.Name);

                return Json(new { success = true, message = "Danh mục đã được tạo thành công.", redirectUrl = Url.Action("Index") });
            }
            catch (DbUpdateException ex)
            {
                _logger.LogError(ex, "Database error while creating news category");
                var innerException = ex.InnerException?.Message ?? ex.Message;
                return Json(new { success = false, message = $"Lỗi cơ sở dữ liệu: {innerException}" });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Unexpected error while creating news category");
                return Json(new { success = false, message = $"Đã xảy ra lỗi: {ex.Message}" });
            }
        }
        public async Task<IActionResult> Edit(int id)
        {
            var category = await _context.NewsCategories
                .IgnoreQueryFilters() 
                .FirstOrDefaultAsync(c => c.Id == id);

            if (category == null)
            {
                return NotFound();
            }
            var viewModel = new NewsCategoryViewModel
            {
                Id = category.Id,
                Name = category.Name,
                Slug = category.Slug,
                Description = category.Description,
                DisplayOrder = category.DisplayOrder,
                IsActive = category.IsActive,
                CreatedAt = category.CreatedAt,
                UpdatedAt = category.UpdatedAt
            };
            if (User.IsInRole("Admin"))
            {
                if (!string.IsNullOrEmpty(category.CreatedBy))
                {
                    var createdUser = await _userManager.FindByIdAsync(category.CreatedBy);
                    if (createdUser != null)
                    {
                        viewModel.CreatedByName = !string.IsNullOrEmpty(createdUser.FullName)
                            ? createdUser.FullName
                            : (createdUser.UserName ?? createdUser.Email ?? "N/A");
                    }
                }
                if (!string.IsNullOrEmpty(category.UpdatedBy))
                {
                    var updatedUser = await _userManager.FindByIdAsync(category.UpdatedBy);
                    if (updatedUser != null)
                    {
                        viewModel.UpdatedByName = !string.IsNullOrEmpty(updatedUser.FullName)
                            ? updatedUser.FullName
                            : (updatedUser.UserName ?? updatedUser.Email ?? "N/A");
                    }
                }
                if (!string.IsNullOrEmpty(category.DeletedBy))
                {
                    var deletedUser = await _userManager.FindByIdAsync(category.DeletedBy);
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
        public async Task<IActionResult> Edit(int id, NewsCategoryViewModel viewModel)
        {
            try
            {
                if (id != viewModel.Id)
                {
                    return Json(new { success = false, message = "ID không hợp lệ." });
                }
                if (!ModelState.IsValid)
                {
                    var errors = ModelState.Values.SelectMany(v => v.Errors).Select(e => e.ErrorMessage);
                    _logger.LogWarning("Model validation failed for Edit: {Errors}", string.Join(", ", errors));
                    return Json(new { success = false, message = "Dữ liệu không hợp lệ", errors });
                }
                var category = await _context.NewsCategories
                    .IgnoreQueryFilters() 
                    .FirstOrDefaultAsync(c => c.Id == id);

                if (category == null)
                {
                    return Json(new { success = false, message = "Không tìm thấy danh mục." });
                }
                var normalizedSlug = (viewModel.Slug ?? string.Empty).Trim().ToLowerInvariant();
                if (string.IsNullOrWhiteSpace(normalizedSlug) && !string.IsNullOrWhiteSpace(viewModel.Name))
                {
                    normalizedSlug = viewModel.Name.Trim().ToLowerInvariant()
                        .Replace(" ", "-")
                        .Replace("đ", "d")
                        .Replace("Đ", "d");
                }
                if (string.IsNullOrWhiteSpace(normalizedSlug))
                {
                    return Json(new { success = false, message = "Slug không được để trống." });
                }
                var slugExists = await _context.NewsCategories.AnyAsync(c => c.Id != id && c.Slug == normalizedSlug);
                if (slugExists)
                {
                    return Json(new { success = false, message = "Slug đã tồn tại. Vui lòng chọn slug khác." });
                }
                var currentUserId = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
                category.Name = viewModel.Name.Trim();
                category.Slug = normalizedSlug; 
                category.Description = viewModel.Description?.Trim(); 
                category.DisplayOrder = viewModel.DisplayOrder;
                category.IsActive = viewModel.IsActive;
                category.UpdatedAt = DateTime.Now;
                category.UpdatedBy = currentUserId; 
                await _context.SaveChangesAsync();
                InvalidateCache();
                _logger.LogInformation("News category updated: {CategoryId} by {User}", category.Id, User.Identity?.Name);

                return Json(new { success = true, message = "Cập nhật danh mục thành công.", redirectUrl = Url.Action("Index") });
            }
            catch (DbUpdateException ex)
            {
                _logger.LogError(ex, "Database error while updating news category");
                var innerException = ex.InnerException?.Message ?? ex.Message;
                return Json(new { success = false, message = $"Lỗi cơ sở dữ liệu: {innerException}" });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Unexpected error while updating news category");
                return Json(new { success = false, message = $"Đã xảy ra lỗi: {ex.Message}" });
            }
        }
        public async Task<IActionResult> Details(int id)
        {
            var category = await _context.NewsCategories
                .IgnoreQueryFilters() 
                .Include(c => c.News) 
                .FirstOrDefaultAsync(c => c.Id == id);

            if (category == null)
            {
                return NotFound();
            }
            var viewModel = new NewsCategoryViewModel
            {
                Id = category.Id,
                Name = category.Name,
                Slug = category.Slug,
                Description = category.Description,
                DisplayOrder = category.DisplayOrder,
                IsActive = category.IsActive,
                CreatedAt = category.CreatedAt,
                UpdatedAt = category.UpdatedAt,
                NewsCount = category.News.Count(n => !n.IsDeleted) 
            };
            if (User.IsInRole("Admin"))
            {
                if (!string.IsNullOrEmpty(category.CreatedBy))
                {
                    var createdUser = await _userManager.FindByIdAsync(category.CreatedBy);
                    if (createdUser != null)
                    {
                        viewModel.CreatedByName = !string.IsNullOrEmpty(createdUser.FullName)
                            ? createdUser.FullName
                            : (createdUser.UserName ?? createdUser.Email ?? "N/A");
                    }
                }
                if (!string.IsNullOrEmpty(category.UpdatedBy))
                {
                    var updatedUser = await _userManager.FindByIdAsync(category.UpdatedBy);
                    if (updatedUser != null)
                    {
                        viewModel.UpdatedByName = !string.IsNullOrEmpty(updatedUser.FullName)
                            ? updatedUser.FullName
                            : (updatedUser.UserName ?? updatedUser.Email ?? "N/A");
                    }
                }
                if (!string.IsNullOrEmpty(category.DeletedBy))
                {
                    var deletedUser = await _userManager.FindByIdAsync(category.DeletedBy);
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
            try
            {
                var category = await _context.NewsCategories
                    .IgnoreQueryFilters() 
                    .FirstOrDefaultAsync(c => c.Id == id);

                if (category == null)
                {
                    return Json(new { success = false, message = "Không tìm thấy danh mục." });
                }
                var hasNews = await _context.News.AnyAsync(n => n.CategoryId == id && !n.IsDeleted);
                if (hasNews)
                {
                    return Json(new { success = false, message = "Không thể xóa danh mục này vì đang có tin tức sử dụng. Vui lòng xóa hoặc chuyển tin tức sang danh mục khác trước." });
                }
                var currentUserId = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
                category.IsDeleted = true;
                category.UpdatedAt = DateTime.Now;
                category.DeletedBy = currentUserId; 
                await _context.SaveChangesAsync();
                InvalidateCache();
                _logger.LogInformation("News category deleted: {CategoryId} by {User}", category.Id, User.Identity?.Name);

                return Json(new { success = true, message = "Danh mục đã được xóa thành công." });
            }
            catch (DbUpdateException ex)
            {
                _logger.LogError(ex, "Database error while deleting news category");
                var innerException = ex.InnerException?.Message ?? ex.Message;
                return Json(new { success = false, message = $"Lỗi cơ sở dữ liệu: {innerException}" });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Unexpected error while deleting news category");
                return Json(new { success = false, message = $"Đã xảy ra lỗi: {ex.Message}" });
            }
        }
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ToggleActive(int id)
        {
            try
            {
                var category = await _context.NewsCategories
                    .IgnoreQueryFilters() 
                    .FirstOrDefaultAsync(c => c.Id == id);

                if (category == null)
                {
                    return Json(new { success = false, message = "Không tìm thấy danh mục." });
                }
                var currentUserId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
                category.IsActive = !category.IsActive;
                category.UpdatedAt = DateTime.Now;
                category.UpdatedBy = currentUserId; 
                await _context.SaveChangesAsync();
                InvalidateCache();
                var status = category.IsActive ? "kích hoạt" : "vô hiệu hóa";
                _logger.LogInformation("News category {Status}: {CategoryId} by {User}", status, category.Id, User.Identity?.Name);

                return Json(new { success = true, message = $"Danh mục đã được {status} thành công.", isActive = category.IsActive });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error toggling news category active status");
                return Json(new { success = false, message = "Không thể cập nhật trạng thái." });
            }
        }
        private void InvalidateCache()
        {
            _cache.RemoveByPrefix("News:");
        }
    }
}

