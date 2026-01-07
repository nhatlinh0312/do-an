using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using WebApplication1.Areas.Admin.ViewModels;
using WebApplication1.Data;
using WebApplication1.Models.Entities;
using WebApplication1.Services.Caching;
using WebApplication1.Constants;

namespace WebApplication1.Areas.Admin.Controllers
{
    [Area("Admin")]
    [Authorize(Roles = "Admin,Staff")]
    public class CategoriesController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly ICacheInvalidationService _cacheInvalidation;
        private readonly ILogger<CategoriesController> _logger;
        private readonly UserManager<User> _userManager;
        public CategoriesController(
            ApplicationDbContext context, 
            ICacheInvalidationService cacheInvalidation,
            ILogger<CategoriesController> logger,
            UserManager<User> userManager)
        {
            _context = context;
            _cacheInvalidation = cacheInvalidation;
            _logger = logger;
            _userManager = userManager;
        }
        public async Task<IActionResult> Index(int page = 1)
        {
            var pageSize = AppConstants.DefaultPageSize;
            if (page < 1)
            {
                page = 1;
            }
            var query = _context.Categories
                .OrderBy(c => c.DisplayOrder)
                .ThenBy(c => c.Name)
                .AsQueryable();
            var totalCategories = await query.CountAsync();
            var totalPages = (int)Math.Ceiling(totalCategories / (double)pageSize);
            if (totalPages == 0)
            {
                totalPages = 1;
            }
            if (page > totalPages)
            {
                page = totalPages;
            }
            var categories = await query
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .ToListAsync();
            var userIds = categories
                .Where(c => !string.IsNullOrEmpty(c.CreatedBy) || !string.IsNullOrEmpty(c.UpdatedBy) || !string.IsNullOrEmpty(c.DeletedBy))
                .SelectMany(c => new[] { c.CreatedBy, c.UpdatedBy, c.DeletedBy })
                .Where(id => !string.IsNullOrEmpty(id))
                .Distinct()
                .ToList();
            var users = await _userManager.Users
                .Where(u => userIds.Contains(u.Id))
                .Select(u => new { u.Id, u.UserName, u.Email, u.FullName })
                .ToListAsync();
            var userLookup = users.ToDictionary(u => u.Id, u => u);
            var isAdmin = User.IsInRole("Admin");
            var categoryViewModels = categories.Select(c =>
            {
                var vm = new CategoryViewModel
                {
                    Id = c.Id,
                    Name = c.Name,
                    Slug = c.Slug,
                    Description = c.Description,
                    IsActive = c.IsActive,
                    DisplayOrder = c.DisplayOrder,
                    CreatedAt = c.CreatedAt,
                    UpdatedAt = c.UpdatedAt,
                    ProductCount = _context.Products.Count(p => p.CategoryId == c.Id), 
                    CreatedAtFormatted = c.CreatedAt.ToString("dd/MM/yyyy") 
                };
                if (isAdmin)
                {
                    vm.CreatedBy = c.CreatedBy;
                    vm.UpdatedBy = c.UpdatedBy;
                    vm.DeletedBy = c.DeletedBy;
                    if (!string.IsNullOrEmpty(c.CreatedBy) && userLookup.TryGetValue(c.CreatedBy, out var createdUser))
                    {
                        vm.CreatedByName = !string.IsNullOrEmpty(createdUser.FullName) ? createdUser.FullName : (createdUser.UserName ?? createdUser.Email ?? "N/A");
                    }
                    if (!string.IsNullOrEmpty(c.UpdatedBy) && userLookup.TryGetValue(c.UpdatedBy, out var updatedUser))
                    {
                        vm.UpdatedByName = !string.IsNullOrEmpty(updatedUser.FullName) ? updatedUser.FullName : (updatedUser.UserName ?? updatedUser.Email ?? "N/A");
                    }
                    if (!string.IsNullOrEmpty(c.DeletedBy) && userLookup.TryGetValue(c.DeletedBy, out var deletedUser))
                    {
                        vm.DeletedByName = !string.IsNullOrEmpty(deletedUser.FullName) ? deletedUser.FullName : (deletedUser.UserName ?? deletedUser.Email ?? "N/A");
                    }
                }

                return vm;
            }).ToList();
            var viewModel = new CategoryListViewModel
            {
                Categories = categoryViewModels,
                CurrentPage = page,
                TotalPages = totalPages,
                TotalCount = totalCategories,
                PageSize = pageSize
            };

            return View(viewModel);
        }
        public async Task<IActionResult> Details(int? id)
        {
            if (id == null)
            {
                return NotFound();
            }
            var category = await _context.Categories
                .FirstOrDefaultAsync(m => m.Id == id);
            if (category == null)
            {
                return NotFound();
            }
            var isAdmin = User.IsInRole("Admin");
            var viewModel = new CategoryViewModel
            {
                Id = category.Id,
                Name = category.Name,
                Slug = category.Slug,
                Description = category.Description,
                IsActive = category.IsActive,
                DisplayOrder = category.DisplayOrder,
                CreatedAt = category.CreatedAt,
                UpdatedAt = category.UpdatedAt,
                ProductCount = _context.Products.Count(p => p.CategoryId == category.Id), 
                CreatedAtFormatted = category.CreatedAt.ToString("dd/MM/yyyy") 
            };
            if (isAdmin)
            {
                viewModel.CreatedBy = category.CreatedBy;
                viewModel.UpdatedBy = category.UpdatedBy;
                viewModel.DeletedBy = category.DeletedBy;
                if (!string.IsNullOrEmpty(category.CreatedBy))
                {
                    var createdUser = await _userManager.FindByIdAsync(category.CreatedBy);
                    if (createdUser != null)
                    {
                        viewModel.CreatedByName = !string.IsNullOrEmpty(createdUser.FullName) ? createdUser.FullName : (createdUser.UserName ?? createdUser.Email ?? "N/A");
                    }
                }
                if (!string.IsNullOrEmpty(category.UpdatedBy))
                {
                    var updatedUser = await _userManager.FindByIdAsync(category.UpdatedBy);
                    if (updatedUser != null)
                    {
                        viewModel.UpdatedByName = !string.IsNullOrEmpty(updatedUser.FullName) ? updatedUser.FullName : (updatedUser.UserName ?? updatedUser.Email ?? "N/A");
                    }
                }
                if (!string.IsNullOrEmpty(category.DeletedBy))
                {
                    var deletedUser = await _userManager.FindByIdAsync(category.DeletedBy);
                    if (deletedUser != null)
                    {
                        viewModel.DeletedByName = !string.IsNullOrEmpty(deletedUser.FullName) ? deletedUser.FullName : (deletedUser.UserName ?? deletedUser.Email ?? "N/A");
                    }
                }
            }

            return View(viewModel);
        }
        public IActionResult Create()
        {
            var maxOrder = _context.Categories
                .Where(c => !c.IsDeleted)
                .Max(c => (int?)c.DisplayOrder) ?? 0;
            ViewBag.NextDisplayOrder = maxOrder + 1;
            var viewModel = new CategoryViewModel();
            return View(viewModel);
        }
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(CategoryViewModel categoryViewModel)
        {
            if (string.IsNullOrWhiteSpace(categoryViewModel.Name))
            {
                ModelState.AddModelError("Name", "Tên danh mục không được để trống");
            }
            if (string.IsNullOrWhiteSpace(categoryViewModel.Slug) && !string.IsNullOrWhiteSpace(categoryViewModel.Name))
            {
                categoryViewModel.Slug = categoryViewModel.Name.Trim().ToLower()
                    .Replace(" ", "-")
                    .Replace("đ", "d")
                    .Replace("Đ", "d");
            }
            if (ModelState.IsValid)
            {
                int displayOrder = categoryViewModel.DisplayOrder;

                if (displayOrder <= 0)
                {
                    var maxOrder = await _context.Categories
                        .Where(c => !c.IsDeleted)
                        .MaxAsync(c => (int?)c.DisplayOrder) ?? 0;
                    displayOrder = maxOrder + 1;
                }
                else
                {
                    var conflictingCategories = await _context.Categories
                        .Where(c => !c.IsDeleted && c.DisplayOrder >= displayOrder)
                        .OrderByDescending(c => c.DisplayOrder) 
                        .ToListAsync();
                    foreach (var cat in conflictingCategories)
                    {
                        cat.DisplayOrder += 1;
                        cat.UpdatedAt = DateTime.Now;
                    }
                    if (conflictingCategories.Any())
                    {
                        await _context.SaveChangesAsync();
                        foreach (var cat in conflictingCategories)
                        {
                            _cacheInvalidation.InvalidateCategory(cat);
                        }
                    }
                }
                var currentUserId = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
                var category = new Category
                {
                    Name = categoryViewModel.Name?.Trim() ?? string.Empty,
                    Slug = categoryViewModel.Slug?.Trim() ?? string.Empty,
                    Description = categoryViewModel.Description?.Trim() ?? string.Empty,
                    IsActive = categoryViewModel.IsActive,
                    DisplayOrder = displayOrder, 
                    CreatedAt = DateTime.Now,
                    CreatedBy = currentUserId 
                };
                _context.Categories.Add(category);
                await _context.SaveChangesAsync();
                var userId = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value ?? "Unknown";
                var userName = User.Identity?.Name ?? "Unknown";
                _cacheInvalidation.InvalidateCategory(category);
                _logger.LogInformation("Category created successfully - CategoryId: {CategoryId}, Name: {CategoryName}, Slug: {Slug}, CreatedBy: {UserId} ({UserName})", 
                    category.Id, category.Name, category.Slug, userId, userName);

                return RedirectToAction(nameof(Index));
            }
            return View(categoryViewModel);
        }
        public async Task<IActionResult> Edit(int? id)
        {
            if (id == null)
            {
                return NotFound();
            }
            var category = await _context.Categories.FindAsync(id);
            if (category == null)
            {
                return NotFound();
            }
            var isAdmin = User.IsInRole("Admin");
            var viewModel = new CategoryViewModel
            {
                Id = category.Id,
                Name = category.Name,
                Slug = category.Slug,
                Description = category.Description,
                IsActive = category.IsActive,
                DisplayOrder = category.DisplayOrder,
                CreatedAt = category.CreatedAt,
                UpdatedAt = category.UpdatedAt,
                ProductCount = _context.Products.Count(p => p.CategoryId == category.Id) 
            };
            if (isAdmin)
            {
                viewModel.CreatedBy = category.CreatedBy;
                viewModel.UpdatedBy = category.UpdatedBy;
                viewModel.DeletedBy = category.DeletedBy;
                if (!string.IsNullOrEmpty(category.CreatedBy))
                {
                    var createdUser = await _userManager.FindByIdAsync(category.CreatedBy);
                    if (createdUser != null)
                    {
                        viewModel.CreatedByName = !string.IsNullOrEmpty(createdUser.FullName) ? createdUser.FullName : (createdUser.UserName ?? createdUser.Email ?? "N/A");
                    }
                }
                if (!string.IsNullOrEmpty(category.UpdatedBy))
                {
                    var updatedUser = await _userManager.FindByIdAsync(category.UpdatedBy);
                    if (updatedUser != null)
                    {
                        viewModel.UpdatedByName = !string.IsNullOrEmpty(updatedUser.FullName) ? updatedUser.FullName : (updatedUser.UserName ?? updatedUser.Email ?? "N/A");
                    }
                }
                if (!string.IsNullOrEmpty(category.DeletedBy))
                {
                    var deletedUser = await _userManager.FindByIdAsync(category.DeletedBy);
                    if (deletedUser != null)
                    {
                        viewModel.DeletedByName = !string.IsNullOrEmpty(deletedUser.FullName) ? deletedUser.FullName : (deletedUser.UserName ?? deletedUser.Email ?? "N/A");
                    }
                }
            }

            return View(viewModel);
        }
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(int id, CategoryViewModel categoryViewModel)
        {
            if (id != categoryViewModel.Id)
            {
                return NotFound();
            }
            if (string.IsNullOrWhiteSpace(categoryViewModel.Name))
            {
                ModelState.AddModelError("Name", "Tên danh mục không được để trống");
            }
            if (string.IsNullOrWhiteSpace(categoryViewModel.Slug) && !string.IsNullOrWhiteSpace(categoryViewModel.Name))
            {
                categoryViewModel.Slug = categoryViewModel.Name.Trim().ToLower()
                    .Replace(" ", "-")
                    .Replace("đ", "d")
                    .Replace("Đ", "d");
            }
            if (ModelState.IsValid)
            {
                try
                {
                    var category = await _context.Categories.FindAsync(id);
                    if (category == null)
                    {
                        return NotFound();
                    }
                    var oldName = category.Name;
                    var oldSlug = category.Slug;
                    var oldDisplayOrder = category.DisplayOrder;
                    var currentUserId = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
                    category.Name = categoryViewModel.Name;
                    category.Slug = categoryViewModel.Slug;
                    category.Description = categoryViewModel.Description;
                    category.IsActive = categoryViewModel.IsActive;
                    if (categoryViewModel.DisplayOrder > 0 && categoryViewModel.DisplayOrder != oldDisplayOrder)
                    {
                        int newDisplayOrder = categoryViewModel.DisplayOrder;
                        var categoriesToUpdate = new List<Category>();

                        if (newDisplayOrder > oldDisplayOrder)
                        {
                            categoriesToUpdate = await _context.Categories
                                .Where(c => !c.IsDeleted && c.Id != category.Id && 
                                           c.DisplayOrder > oldDisplayOrder && 
                                           c.DisplayOrder <= newDisplayOrder)
                                .ToListAsync();

                            foreach (var cat in categoriesToUpdate)
                            {
                                cat.DisplayOrder -= 1;
                                cat.UpdatedAt = DateTime.Now;
                                cat.UpdatedBy = currentUserId; 
                            }
                        }
                        else 
                        {
                            categoriesToUpdate = await _context.Categories
                                .Where(c => !c.IsDeleted && c.Id != category.Id && 
                                           c.DisplayOrder >= newDisplayOrder && 
                                           c.DisplayOrder < oldDisplayOrder)
                                .ToListAsync();

                            foreach (var cat in categoriesToUpdate)
                            {
                                cat.DisplayOrder += 1;
                                cat.UpdatedAt = DateTime.Now;
                                cat.UpdatedBy = currentUserId; 
                            }
                        }
                        if (categoriesToUpdate.Any())
                        {
                            await _context.SaveChangesAsync();
                            foreach (var cat in categoriesToUpdate)
                            {
                                _cacheInvalidation.InvalidateCategory(cat);
                            }
                        }
                        category.DisplayOrder = newDisplayOrder;
                    }
                    category.UpdatedAt = DateTime.Now;
                    category.UpdatedBy = currentUserId; 
                    _context.Update(category);
                    await _context.SaveChangesAsync();
                    var userId = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value ?? "Unknown";
                    var userName = User.Identity?.Name ?? "Unknown";
                    _cacheInvalidation.InvalidateCategory(category);
                    _logger.LogInformation("Category updated successfully - CategoryId: {CategoryId}, Name: {CategoryName} (was: {OldName}), Slug: {Slug} (was: {OldSlug}), DisplayOrder: {DisplayOrder} (was: {OldDisplayOrder}), UpdatedBy: {UserId} ({UserName})", 
                        category.Id, category.Name, oldName, category.Slug, oldSlug, category.DisplayOrder, oldDisplayOrder, userId, userName);
                }
                catch (DbUpdateConcurrencyException ex)
                {
                    _logger.LogWarning(ex, "Concurrency exception when updating category {CategoryId}", categoryViewModel.Id);
                    if (!CategoryExists(categoryViewModel.Id))
                    {
                        return NotFound();
                    }
                    else
                    {
                        throw;
                    }
                }
                return RedirectToAction(nameof(Index));
            }
            return View(categoryViewModel);
        }
        public async Task<IActionResult> Delete(int? id)
        {
            if (id == null)
            {
                return NotFound();
            }
            var category = await _context.Categories
                .FirstOrDefaultAsync(m => m.Id == id);
            if (category == null)
            {
                return NotFound();
            }
            var viewModel = new CategoryViewModel
            {
                Id = category.Id,
                Name = category.Name,
                Description = category.Description,
                IsActive = category.IsActive,
                CreatedAt = category.CreatedAt,
                ProductCount = _context.Products.Count(p => p.CategoryId == category.Id) 
            };

            return View(viewModel);
        }
        [HttpPost, ActionName("Delete")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteConfirmed(int id)
        {
            try
            {
                var category = await _context.Categories.FindAsync(id);
                if (category == null)
                {
                    _logger.LogWarning("Attempted to delete non-existent category with id {CategoryId}", id);
                    return Json(new { success = false, message = "Không tìm thấy danh mục" });
                }
                if (category.IsDeleted)
                {
                    _logger.LogWarning("Attempted to delete already deleted category with id {CategoryId}", id);
                    return Json(new { success = false, message = "Danh mục này đã bị xóa trước đó" });
                }
                var userId = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value ?? "Unknown";
                var userName = User.Identity?.Name ?? "Unknown";
                var currentUserId = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
                var productCount = await _context.Products.CountAsync(p => p.CategoryId == category.Id && !p.IsDeleted);
                if (productCount > 0)
                {
                    _logger.LogWarning("Attempted to delete category with products - CategoryId: {CategoryId}, Name: {CategoryName}, ProductCount: {ProductCount}, AttemptedBy: {UserId} ({UserName})", 
                        category.Id, category.Name, productCount, userId, userName);
                    return Json(new { success = false, message = $"Không thể xóa danh mục này vì đang có {productCount} sản phẩm. Vui lòng xóa hoặc chuyển các sản phẩm sang danh mục khác trước." });
                }
                category.IsDeleted = true;
                category.IsActive = false;
                category.UpdatedAt = DateTime.Now;
                category.DeletedBy = currentUserId; 
                await _context.SaveChangesAsync();
                _cacheInvalidation.InvalidateCategory(category);
                _logger.LogWarning("Category soft deleted - CategoryId: {CategoryId}, Name: {CategoryName}, Slug: {Slug}, ProductCount: {ProductCount}, DeletedBy: {UserId} ({UserName})", 
                    category.Id, category.Name, category.Slug, productCount, userId, userName);

                return Json(new { success = true, message = "Đã xóa danh mục thành công" });
            }
            catch (DbUpdateException ex)
            {
                _logger.LogError(ex, "Database error when deleting category {CategoryId}", id);
                return Json(new { success = false, message = "Không thể xóa danh mục. Có thể danh mục này đang được sử dụng trong hệ thống." });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Unexpected error when deleting category {CategoryId}", id);
                return Json(new { success = false, message = "Đã có lỗi xảy ra khi xóa danh mục. Vui lòng thử lại sau." });
            }
        }
        private bool CategoryExists(int id)
        {
            return _context.Categories.Any(e => e.Id == id);
        }
        [HttpPost]
        [IgnoreAntiforgeryToken]
        public async Task<IActionResult> Reorder([FromBody] List<int> categoryIds)
        {
            try
            {
                if (categoryIds == null || categoryIds.Count == 0)
                {
                    return Json(new { success = false, message = "Danh sách rỗng" });
                }
                for (int i = 0; i < categoryIds.Count; i++)
                {
                    var category = await _context.Categories.FindAsync(categoryIds[i]);
                    if (category != null)
                    {
                        category.DisplayOrder = i + 1; 
                        category.UpdatedAt = DateTime.Now;
                    }
                }
                await _context.SaveChangesAsync();
                var allCategories = await _context.Categories.ToListAsync();
                foreach (var cat in allCategories)
                {
                    _cacheInvalidation.InvalidateCategory(cat);
                }

                return Json(new { success = true, message = "Đã cập nhật thứ tự thành công" });
            }
            catch (Exception ex)
            {
                return Json(new { success = false, message = $"Lỗi: {ex.Message}" });
            }
        }
        [HttpPost]
        [IgnoreAntiforgeryToken]
        public async Task<IActionResult> NormalizeOrder()
        {
            try
            {
                var categories = await _context.Categories
                    .OrderBy(c => c.DisplayOrder) 
                    .ThenBy(c => c.Name) 
                    .ToListAsync();
                for (int i = 0; i < categories.Count; i++)
                {
                    categories[i].DisplayOrder = i + 1; 
                    categories[i].UpdatedAt = DateTime.Now;
                }
                await _context.SaveChangesAsync();
                foreach (var cat in categories)
                {
                    _cacheInvalidation.InvalidateCategory(cat);
                }

                return Json(new { success = true, message = "Đã chuẩn hóa thứ tự thành công" });
            }
            catch (Exception ex)
            {
                return Json(new { success = false, message = $"Lỗi: {ex.Message}" });
            }
        }
    }
}
