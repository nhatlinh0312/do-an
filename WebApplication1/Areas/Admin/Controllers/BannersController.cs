using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using WebApplication1.Areas.Admin.ViewModels;
using WebApplication1.Data;
using WebApplication1.Helpers;
using WebApplication1.Models.Entities;
using WebApplication1.Services.Caching;
using WebApplication1.Services.Interfaces;
using WebApplication1.Constants;

namespace WebApplication1.Areas.Admin.Controllers
{
    [Area("Admin")]
    [Authorize(Roles = "Admin,Staff")]
    public class BannersController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly ICloudinaryService _cloudinaryService;
        private readonly ICacheService _cache;
        private readonly ILogger<BannersController> _logger;
        private readonly UserManager<User> _userManager;
        public BannersController(
            ApplicationDbContext context, 
            ICloudinaryService cloudinaryService, 
            ICacheService cache,
            ILogger<BannersController> logger,
            UserManager<User> userManager)
        {
            _context = context;
            _cloudinaryService = cloudinaryService;
            _cache = cache;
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
            var query = _context.Banners
                .OrderBy(b => b.DisplayOrder)
                .ThenByDescending(b => b.CreatedAt)
                .AsQueryable();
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
            var banners = await query
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .ToListAsync();
            var userIds = banners
                .Where(b => !string.IsNullOrEmpty(b.CreatedBy) || !string.IsNullOrEmpty(b.UpdatedBy) || !string.IsNullOrEmpty(b.DeletedBy))
                .SelectMany(b => new[] { b.CreatedBy, b.UpdatedBy, b.DeletedBy })
                .Where(id => !string.IsNullOrEmpty(id))
                .Distinct()
                .ToList();
            var users = await _userManager.Users
                .Where(u => userIds.Contains(u.Id))
                .Select(u => new { u.Id, u.UserName, u.Email, u.FullName })
                .ToListAsync();
            var userLookup = users.ToDictionary(u => u.Id, u => u);
            var isAdmin = User.IsInRole("Admin");
            var viewModel = new BannerListViewModel
            {
                Banners = banners.Select(b =>
                {
                    var vm = new BannerViewModel
                    {
                        Id = b.Id,
                        ImageUrl = b.ImageUrl,
                        DisplayOrder = b.DisplayOrder,
                        IsActive = b.IsActive,
                        CreatedAt = b.CreatedAt,
                        UpdatedAt = b.UpdatedAt,
                        CloudinaryPublicId = b.CloudinaryPublicId
                    };
                    if (isAdmin)
                    {
                        vm.CreatedBy = b.CreatedBy;
                        vm.UpdatedBy = b.UpdatedBy;
                        vm.DeletedBy = b.DeletedBy;
                        if (!string.IsNullOrEmpty(b.CreatedBy) && userLookup.TryGetValue(b.CreatedBy, out var createdUser))
                        {
                            vm.CreatedByName = !string.IsNullOrEmpty(createdUser.FullName)
                                ? createdUser.FullName
                                : (createdUser.UserName ?? createdUser.Email ?? "N/A");
                        }
                        if (!string.IsNullOrEmpty(b.UpdatedBy) && userLookup.TryGetValue(b.UpdatedBy, out var updatedUser))
                        {
                            vm.UpdatedByName = !string.IsNullOrEmpty(updatedUser.FullName)
                                ? updatedUser.FullName
                                : (updatedUser.UserName ?? updatedUser.Email ?? "N/A");
                        }
                        if (!string.IsNullOrEmpty(b.DeletedBy) && userLookup.TryGetValue(b.DeletedBy, out var deletedUser))
                        {
                            vm.DeletedByName = !string.IsNullOrEmpty(deletedUser.FullName)
                                ? deletedUser.FullName
                                : (deletedUser.UserName ?? deletedUser.Email ?? "N/A");
                        }
                    }

                    return vm;
                }).ToList(),
                CurrentPage = page,
                TotalPages = totalPages,
                TotalItems = totalItems,
                PageSize = pageSize
            };

            return View(viewModel);
        }
        public async Task<IActionResult> Create()
        {
            var maxDisplayOrder = await _context.Banners
                .Where(b => !b.IsDeleted)
                .MaxAsync(b => (int?)b.DisplayOrder) ?? -1;
            var viewModel = new BannerViewModel
            {
                DisplayOrder = maxDisplayOrder + 1  // Tự động gán DisplayOrder tiếp theo
            };
            ViewBag.SuggestedDisplayOrder = maxDisplayOrder + 1;
            ViewBag.MaxDisplayOrder = maxDisplayOrder;

            return View(viewModel);
        }
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(BannerViewModel viewModel)
        {
            try
            {
                if (!ModelState.IsValid)
                {
                    var errors = ModelState.Values.SelectMany(v => v.Errors).Select(e => e.ErrorMessage);
                    return Json(new { success = false, message = "Dữ liệu không hợp lệ", errors = errors });
                }
                if (viewModel.NewImage == null)
                {
                    return Json(new { success = false, message = "Vui lòng chọn ảnh banner" });
                }
                if (viewModel.DisplayOrder < 0)
                {
                    return Json(new { success = false, message = "Thứ tự hiển thị không được nhỏ hơn 0" });
                }

                if (viewModel.DisplayOrder > 999)
                {
                    return Json(new { success = false, message = "Thứ tự hiển thị không được lớn hơn 999" });
                }
                var (isValid, errorMessage) = FileValidationHelper.ValidateImageFile(viewModel.NewImage, maxSizeInMB: 5);
                if (!isValid)
                {
                    return Json(new { success = false, message = errorMessage });
                }
                int finalDisplayOrder = viewModel.DisplayOrder;
                if (viewModel.DisplayOrder == 0)
                {
                    var maxDisplayOrder = await _context.Banners
                        .Where(b => !b.IsDeleted)
                        .MaxAsync(b => (int?)b.DisplayOrder) ?? -1;
                    finalDisplayOrder = maxDisplayOrder + 1;
                }
                string imageUrl;
                try
                {
                    var imageUrls = await _cloudinaryService.UploadImagesAsync(new List<IFormFile> { viewModel.NewImage }, "banners");
                    imageUrl = imageUrls.FirstOrDefault() ?? string.Empty;
                    if (string.IsNullOrEmpty(imageUrl))
                    {
                        return Json(new { success = false, message = "Lỗi khi upload ảnh: Không nhận được URL" });
                    }
                }
                catch (Exception ex)
                {
                    return Json(new { success = false, message = $"Lỗi khi upload ảnh: {ex.Message}" });
                }
                var currentUserId = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
                var banner = new Banner
                {
                    ImageUrl = imageUrl, 
                    DisplayOrder = finalDisplayOrder, 
                    IsActive = viewModel.IsActive, 
                    CreatedAt = DateTime.Now, 
                    CloudinaryPublicId = CloudinaryHelper.ExtractPublicId(imageUrl), 
                    CreatedBy = currentUserId 
                };
                _context.Banners.Add(banner);
                await _context.SaveChangesAsync();
                var userId = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value ?? "Unknown";
                var userName = User.Identity?.Name ?? "Unknown";
                _cache.RemoveByPrefix(CacheKeys.BannerPrefix);
                _cache.Remove(CacheKeys.HomepageBanners);
                _logger.LogInformation("Banner created successfully - BannerId: {BannerId}, DisplayOrder: {DisplayOrder}, IsActive: {IsActive}, CreatedBy: {UserId} ({UserName})", 
                    banner.Id, banner.DisplayOrder, banner.IsActive, userId, userName);

                return Json(new { success = true, message = "Banner đã được tạo thành công!" });
            }
            catch (Exception ex)
            {
                var userId = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value ?? "Unknown";
                _logger.LogError(ex, "Error creating banner - CreatedBy: {UserId}", userId);
                return Json(new { success = false, message = $"Lỗi: {ex.Message}" });
            }
        }
        public async Task<IActionResult> Edit(int? id)
        {
            if (id == null)
            {
                return NotFound();
            }
            var banner = await _context.Banners.FindAsync(id);
            if (banner == null)
            {
                return NotFound();
            }
            var isAdmin = User.IsInRole("Admin");
            var viewModel = new BannerViewModel
            {
                Id = banner.Id,
                ImageUrl = banner.ImageUrl,
                DisplayOrder = banner.DisplayOrder,
                IsActive = banner.IsActive,
                CreatedAt = banner.CreatedAt,
                UpdatedAt = banner.UpdatedAt,
                CloudinaryPublicId = banner.CloudinaryPublicId
            };
            if (isAdmin)
            {
                viewModel.CreatedBy = banner.CreatedBy;
                viewModel.UpdatedBy = banner.UpdatedBy;
                viewModel.DeletedBy = banner.DeletedBy;
                if (!string.IsNullOrEmpty(banner.CreatedBy))
                {
                    var createdUser = await _userManager.FindByIdAsync(banner.CreatedBy);
                    if (createdUser != null)
                    {
                        viewModel.CreatedByName = !string.IsNullOrEmpty(createdUser.FullName)
                            ? createdUser.FullName
                            : (createdUser.UserName ?? createdUser.Email ?? "N/A");
                    }
                }
                if (!string.IsNullOrEmpty(banner.UpdatedBy))
                {
                    var updatedUser = await _userManager.FindByIdAsync(banner.UpdatedBy);
                    if (updatedUser != null)
                    {
                        viewModel.UpdatedByName = !string.IsNullOrEmpty(updatedUser.FullName)
                            ? updatedUser.FullName
                            : (updatedUser.UserName ?? updatedUser.Email ?? "N/A");
                    }
                }
                if (!string.IsNullOrEmpty(banner.DeletedBy))
                {
                    var deletedUser = await _userManager.FindByIdAsync(banner.DeletedBy);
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
        public async Task<IActionResult> Edit(int id, BannerViewModel viewModel)
        {
            if (id != viewModel.Id)
            {
                return Json(new { success = false, message = "ID không hợp lệ" });
            }

            try
            {
                if (!ModelState.IsValid)
                {
                    var errors = ModelState.Values.SelectMany(v => v.Errors).Select(e => e.ErrorMessage);
                    return Json(new { success = false, message = "Dữ liệu không hợp lệ", errors = errors });
                }
                if (viewModel.DisplayOrder < 0)
                {
                    return Json(new { success = false, message = "Thứ tự hiển thị không được nhỏ hơn 0" });
                }

                if (viewModel.DisplayOrder > 999)
                {
                    return Json(new { success = false, message = "Thứ tự hiển thị không được lớn hơn 999" });
                }
                var banner = await _context.Banners.FindAsync(id);
                if (banner == null)
                {
                    return Json(new { success = false, message = "Không tìm thấy banner" });
                }
                var oldDisplayOrder = banner.DisplayOrder;
                var oldIsActive = banner.IsActive;
                var oldPublicId = banner.CloudinaryPublicId;

                string? uploadedUrl = null;
                if (viewModel.NewImage != null)
                {
                    var (isValid, errorMessage) = FileValidationHelper.ValidateImageFile(viewModel.NewImage, maxSizeInMB: 5);
                    if (!isValid)
                    {
                        return Json(new { success = false, message = errorMessage });
                    }
                    try
                    {
                        var imageUrls = await _cloudinaryService.UploadImagesAsync(new List<IFormFile> { viewModel.NewImage }, "banners");
                        uploadedUrl = imageUrls.FirstOrDefault();
                    }
                    catch (Exception ex)
                    {
                        return Json(new { success = false, message = $"Lỗi khi upload ảnh: {ex.Message}" });
                    }
                    if (!string.IsNullOrEmpty(uploadedUrl))
                    {
                        if (!string.IsNullOrEmpty(oldPublicId))
                        {
                            try
                            {
                                await _cloudinaryService.DeleteImageAsync(oldPublicId);
                            }
                            catch (Exception deleteEx)
                            {
                                _logger.LogWarning(deleteEx, "Không thể xóa ảnh cũ trên Cloudinary cho banner {BannerId}", banner.Id);
                            }
                        }
                        banner.ImageUrl = uploadedUrl;
                        banner.CloudinaryPublicId = CloudinaryHelper.ExtractPublicId(uploadedUrl);
                    }
                }
                var currentUserId = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
                banner.DisplayOrder = viewModel.DisplayOrder;
                banner.IsActive = viewModel.IsActive;
                banner.UpdatedAt = DateTime.Now;
                banner.UpdatedBy = currentUserId; 
                _context.Update(banner);
                await _context.SaveChangesAsync();
                var userId = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value ?? "Unknown";
                var userName = User.Identity?.Name ?? "Unknown";
                _cache.RemoveByPrefix(CacheKeys.BannerPrefix);
                _cache.Remove(CacheKeys.HomepageBanners);
                _logger.LogInformation("Banner updated successfully - BannerId: {BannerId}, DisplayOrder: {DisplayOrder} (was: {OldDisplayOrder}), IsActive: {IsActive} (was: {OldIsActive}), UpdatedBy: {UserId} ({UserName})", 
                    banner.Id, banner.DisplayOrder, oldDisplayOrder, banner.IsActive, oldIsActive, userId, userName);

                return Json(new { success = true, message = "Banner đã được cập nhật thành công!" });
            }
            catch (Exception ex)
            {
                var userId = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value ?? "Unknown";
                _logger.LogError(ex, "Error updating banner {BannerId} - UpdatedBy: {UserId}", id, userId);
                return Json(new { success = false, message = $"Lỗi: {ex.Message}" });
            }
        }
        [HttpPost, ActionName("Delete")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteConfirmed(int id)
        {
            var banner = await _context.Banners.FindAsync(id);
            if (banner != null)
            {
                var userId = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value ?? "Unknown";
                var userName = User.Identity?.Name ?? "Unknown";
                var currentUserId = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
                banner.IsDeleted = true;
                banner.UpdatedAt = DateTime.Now;
                banner.DeletedBy = currentUserId; 
                await _context.SaveChangesAsync();
                _cache.RemoveByPrefix(CacheKeys.BannerPrefix);
                _cache.Remove(CacheKeys.HomepageBanners);
                _logger.LogWarning("Banner soft deleted - BannerId: {BannerId}, DisplayOrder: {DisplayOrder}, IsActive: {IsActive}, DeletedBy: {UserId} ({UserName})", 
                    banner.Id, banner.DisplayOrder, banner.IsActive, userId, userName);

                return Json(new { success = true });
            }
            _logger.LogWarning("Attempted to delete non-existent banner with id {BannerId}", id);
            return Json(new { success = false, message = "Không tìm thấy banner" });
        }
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ToggleActive(int id, bool isActive)
        {
            try
            {
                var banner = await _context.Banners.FindAsync(id);
                if (banner == null)
                {
                    return Json(new { success = false, message = "Không tìm thấy banner" });
                }
                var oldIsActive = banner.IsActive;
                banner.IsActive = isActive;
                banner.UpdatedAt = DateTime.Now;
                await _context.SaveChangesAsync();
                var userId = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value ?? "Unknown";
                var userName = User.Identity?.Name ?? "Unknown";
                _cache.RemoveByPrefix(CacheKeys.BannerPrefix);
                _cache.Remove(CacheKeys.HomepageBanners);
                _logger.LogInformation("Banner status toggled - BannerId: {BannerId}, IsActive: {IsActive} (was: {OldIsActive}), UpdatedBy: {UserId} ({UserName})", 
                    id, isActive, oldIsActive, userId, userName);

                return Json(new { success = true, message = "Cập nhật trạng thái thành công" });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error toggling banner status {BannerId}", id);
                return Json(new { success = false, message = "Có lỗi xảy ra" });
            }
        }
    }
}
