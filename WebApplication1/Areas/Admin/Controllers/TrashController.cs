using System.Globalization;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using WebApplication1.Areas.Admin.ViewModels.Trash;
using WebApplication1.Data;
using WebApplication1.Models.Entities;
using WebApplication1.Services.Caching;
using WebApplication1.Services.Interfaces;
using WebApplication1.Constants;

namespace WebApplication1.Areas.Admin.Controllers
{
    [Area("Admin")]
    [Authorize(Roles = "Admin,Staff")] // Staff có thể xem thùng rác và khôi phục, nhưng chỉ Admin được xóa vĩnh viễn
    public class TrashController : Controller
    {
        private static readonly IReadOnlyDictionary<string, string> EntityLabels = new Dictionary<string, string>
        {
            [TrashEntityTypes.Banner] = "Banner",
            [TrashEntityTypes.Product] = "Sản phẩm",
            [TrashEntityTypes.Category] = "Danh mục sản phẩm",
            [TrashEntityTypes.News] = "Tin tức",
            [TrashEntityTypes.NewsCategory] = "Danh mục tin tức",
            [TrashEntityTypes.Coupon] = "Mã giảm giá",
            [TrashEntityTypes.Order] = "Đơn hàng",
            [TrashEntityTypes.User] = "Người dùng"
        };
        private static readonly CultureInfo VietnamCulture = CultureInfo.GetCultureInfo("vi-VN");
        private readonly ApplicationDbContext _context;
        private readonly ICloudinaryService _cloudinaryService;
        private readonly ICacheService _cache;
        private readonly ICacheInvalidationService _cacheInvalidation;
        private readonly UserManager<User> _userManager;
        private readonly ILogger<TrashController> _logger;
        public TrashController(
            ApplicationDbContext context,
            ICloudinaryService cloudinaryService,
            ICacheService cache,
            ICacheInvalidationService cacheInvalidation,
            UserManager<User> userManager,
            ILogger<TrashController> logger)
        {
            _context = context;
            _cloudinaryService = cloudinaryService;
            _cache = cache;
            _cacheInvalidation = cacheInvalidation;
            _userManager = userManager;
            _logger = logger;
        }
        [HttpGet]
        public async Task<IActionResult> Index(string? type, string? search, string? dateFrom, string? dateTo, string? sortBy, int page = 1)
        {
            var normalizedType = NormalizeType(type);
            var metadata = GetEntityMetadata(normalizedType);
            var pageSize = AppConstants.DefaultPageSize;
            if (page < 1)
            {
                page = 1;
            }
            var allItems = metadata.IsSupported
                ? await LoadTrashItemsAsync(normalizedType, null, null, null, null)
                : new List<TrashItemViewModel>();
            var filteredItems = metadata.IsSupported
                ? await LoadTrashItemsAsync(normalizedType, search, dateFrom, dateTo, sortBy)
                : new List<TrashItemViewModel>();
            var filteredCount = filteredItems.Count;
            var totalPages = (int)Math.Ceiling(filteredCount / (double)pageSize);
            if (totalPages == 0)
            {
                totalPages = 1;
            }
            if (page > totalPages)
            {
                page = totalPages;
            }
            var pagedItems = filteredItems
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .ToList();

            var viewModel = new TrashListViewModel
            {
                SelectedEntityType = normalizedType,
                EntityTypeOptions = BuildEntityOptions(normalizedType),
                Items = pagedItems,
                IsEntityTypeSupported = metadata.IsSupported,
                UnsupportedMessage = metadata.IsSupported ? null : metadata.UnsupportedMessage,
                EntityDisplayName = metadata.DisplayName,
                RestoreActionName = metadata.RestoreAction,
                DeleteActionName = metadata.DeleteAction,
                SupportsPermanentDelete = metadata.SupportsPermanentDelete && !string.IsNullOrEmpty(metadata.DeleteAction),
                Search = search,
                DateFrom = dateFrom,
                DateTo = dateTo,
                SortBy = sortBy ?? "date-desc",
                TotalCount = allItems.Count,
                FilteredCount = filteredCount,
                CurrentPage = filteredCount == 0 ? 1 : page,
                TotalPages = totalPages,
                PageSize = pageSize
            };

            return View(viewModel);
        }
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> RestoreBanner(int id)
        {
            try
            {
                var banner = await _context.Banners
                    .IgnoreQueryFilters()
                    .FirstOrDefaultAsync(b => b.Id == id && b.IsDeleted);

                if (banner == null)
                {
                    return Json(new { success = false, message = "Không tìm thấy banner trong thùng rác." });
                }
                banner.IsDeleted = false;
                banner.UpdatedAt = DateTime.Now;

                await _context.SaveChangesAsync();
                InvalidateBannerCaches();

                var (userId, userName) = GetCurrentUser();

                _logger.LogInformation(
                    "Banner restored from trash - BannerId: {BannerId}, RestoredBy: {UserId} ({UserName})",
                    banner.Id,
                    userId,
                    userName);

                return Json(new { success = true, message = "Khôi phục banner thành công." });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error restoring banner {BannerId} from trash", id);
                return Json(new { success = false, message = "Không thể khôi phục banner ngay lúc này." });
            }
        }
        [HttpPost]
        [Authorize(Roles = "Admin")] // Chỉ Admin được xóa vĩnh viễn
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteBannerPermanently(int id)
        {
            try
            {
                var banner = await _context.Banners
                    .IgnoreQueryFilters()
                    .FirstOrDefaultAsync(b => b.Id == id && b.IsDeleted);

                if (banner == null)
                {
                    return Json(new { success = false, message = "Không tìm thấy banner trong thùng rác." });
                }
                if (!string.IsNullOrEmpty(banner.CloudinaryPublicId))
                {
                    try
                    {
                        await _cloudinaryService.DeleteImageAsync(banner.CloudinaryPublicId);
                    }
                    catch (Exception cloudEx)
                    {
                        _logger.LogWarning(
                            cloudEx,
                            "Không thể xóa ảnh Cloudinary cho banner {BannerId} với PublicId {PublicId}",
                            banner.Id,
                            banner.CloudinaryPublicId);
                    }
                }
                _context.Banners.Remove(banner);
                await _context.SaveChangesAsync();
                InvalidateBannerCaches();

                var (userId, userName) = GetCurrentUser();
                _logger.LogWarning(
                    "Banner permanently deleted - BannerId: {BannerId}, DeletedBy: {UserId} ({UserName})",
                    banner.Id,
                    userId,
                    userName);

                return Json(new { success = true, message = "Đã xóa vĩnh viễn banner." });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error permanently deleting banner {BannerId}", id);
                return Json(new { success = false, message = "Không thể xóa vĩnh viễn banner ngay lúc này." });
            }
        }
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> RestoreProduct(int id)
        {
            try
            {
                var product = await _context.Products
                    .IgnoreQueryFilters()
                    .FirstOrDefaultAsync(p => p.Id == id && p.IsDeleted);

                if (product == null)
                {
                    return Json(new { success = false, message = "Không tìm thấy sản phẩm trong thùng rác." });
                }
                var deletedImages = await _context.ProductImages
                    .IgnoreQueryFilters()
                    .Where(pi => pi.ProductId == product.Id && pi.IsDeleted)
                    .ToListAsync();

                foreach (var image in deletedImages)
                {
                    image.IsDeleted = false;
                    image.UpdatedAt = DateTime.Now;
                }
                product.IsDeleted = false;
                product.IsActive = true; 
                product.UpdatedAt = DateTime.Now;

                await _context.SaveChangesAsync();
                _cacheInvalidation.InvalidateProduct(product);

                var (userId, userName) = GetCurrentUser();
                _logger.LogInformation(
                    "Product restored from trash - ProductId: {ProductId}, RestoredBy: {UserId} ({UserName})",
                    product.Id,
                    userId,
                    userName);

                return Json(new { success = true, message = "Khôi phục sản phẩm thành công." });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error restoring product {ProductId} from trash", id);
                return Json(new { success = false, message = "Không thể khôi phục sản phẩm ngay lúc này." });
            }
        }
        [HttpPost]
        [Authorize(Roles = "Admin")] 
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteProductPermanently(int id)
        {
            try
            {
                var product = await _context.Products
                    .IgnoreQueryFilters()
                    .FirstOrDefaultAsync(p => p.Id == id && p.IsDeleted);

                if (product == null)
                {
                    return Json(new { success = false, message = "Không tìm thấy sản phẩm trong thùng rác." });
                }
                var hasActiveOrderHistory = await (
                    from od in _context.OrderDetails
                    join o in _context.Orders.IgnoreQueryFilters() on od.OrderId equals o.Id
                    where od.ProductId == product.Id && !o.IsDeleted
                    select od
                ).AnyAsync();

                if (hasActiveOrderHistory)
                {
                    var activeOrderCount = await (
                        from od in _context.OrderDetails
                        join o in _context.Orders.IgnoreQueryFilters() on od.OrderId equals o.Id
                        where od.ProductId == product.Id && !o.IsDeleted
                        select o.Id
                    ).Distinct().CountAsync();

                    return Json(new
                    {
                        success = false,
                        message = $"Không thể xóa vĩnh viễn vì sản phẩm đã xuất hiện trong {activeOrderCount} đơn hàng còn hiệu lực. Vui lòng giữ lại để phục vụ tra soát."
                    });
                }
                var productImages = await _context.ProductImages
                    .IgnoreQueryFilters()
                    .Where(pi => pi.ProductId == product.Id)
                    .ToListAsync();
                await DeleteProductImagesAsync(productImages);
                _context.Products.Remove(product);
                await _context.SaveChangesAsync();
                _cacheInvalidation.InvalidateProduct(product);

                var (userId, userName) = GetCurrentUser();
                _logger.LogWarning(
                    "Product permanently deleted - ProductId: {ProductId}, DeletedBy: {UserId} ({UserName})",
                    product.Id,
                    userId,
                    userName);

                return Json(new { success = true, message = "Đã xóa vĩnh viễn sản phẩm." });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error permanently deleting product {ProductId}", id);
                return Json(new { success = false, message = "Không thể xóa vĩnh viễn sản phẩm ngay lúc này." });
            }
        }
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> RestoreCategory(int id)
        {
            try
            {
                var category = await _context.Categories
                    .IgnoreQueryFilters()
                    .FirstOrDefaultAsync(c => c.Id == id && c.IsDeleted);

                if (category == null)
                {
                    return Json(new { success = false, message = "Không tìm thấy danh mục trong thùng rác." });
                }

                category.IsDeleted = false;
                category.IsActive = true;
                category.UpdatedAt = DateTime.Now;

                await _context.SaveChangesAsync();
                _cacheInvalidation.InvalidateCategory(category);

                var (userId, userName) = GetCurrentUser();
                _logger.LogInformation(
                    "Category restored from trash - CategoryId: {CategoryId}, RestoredBy: {UserId} ({UserName})",
                    category.Id,
                    userId,
                    userName);

                return Json(new { success = true, message = "Khôi phục danh mục thành công." });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error restoring category {CategoryId} from trash", id);
                return Json(new { success = false, message = "Không thể khôi phục danh mục ngay lúc này." });
            }
        }
        [HttpPost]
        [Authorize(Roles = "Admin")] 
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteCategoryPermanently(int id)
        {
            try
            {
                var category = await _context.Categories
                    .IgnoreQueryFilters()
                    .FirstOrDefaultAsync(c => c.Id == id && c.IsDeleted);

                if (category == null)
                {
                    return Json(new { success = false, message = "Không tìm thấy danh mục trong thùng rác." });
                }
                var productCount = await _context.Products
                    .IgnoreQueryFilters()
                    .CountAsync(p => p.CategoryId == category.Id);

                if (productCount > 0)
                {
                    return Json(new
                    {
                        success = false,
                        message = $"Không thể xóa vĩnh viễn vì vẫn còn {productCount} sản phẩm (bao gồm cả sản phẩm đã xóa mềm). Vui lòng chuyển hoặc xóa hết sản phẩm trước."
                    });
                }

                _context.Categories.Remove(category);
                await _context.SaveChangesAsync();

                _cacheInvalidation.InvalidateCategory(category);

                var (userId, userName) = GetCurrentUser();
                _logger.LogWarning(
                    "Category permanently deleted - CategoryId: {CategoryId}, DeletedBy: {UserId} ({UserName})",
                    category.Id,
                    userId,
                    userName);

                return Json(new { success = true, message = "Đã xóa vĩnh viễn danh mục." });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error permanently deleting category {CategoryId}", id);
                return Json(new { success = false, message = "Không thể xóa vĩnh viễn danh mục ngay lúc này." });
            }
        }
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> RestoreNews(int id)
        {
            try
            {
                var news = await _context.News
                    .IgnoreQueryFilters()
                    .FirstOrDefaultAsync(n => n.Id == id && n.IsDeleted);

                if (news == null)
                {
                    return Json(new { success = false, message = "Không tìm thấy bài viết trong thùng rác." });
                }

                news.IsDeleted = false;
                news.UpdatedAt = DateTime.Now;

                await _context.SaveChangesAsync();
                InvalidateNewsCaches();

                var (userId, userName) = GetCurrentUser();
                _logger.LogInformation(
                    "News restored from trash - NewsId: {NewsId}, RestoredBy: {UserId} ({UserName})",
                    news.Id,
                    userId,
                    userName);

                return Json(new { success = true, message = "Khôi phục bài viết thành công." });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error restoring news {NewsId} from trash", id);
                return Json(new { success = false, message = "Không thể khôi phục bài viết ngay lúc này." });
            }
        }
        [HttpPost]
        [Authorize(Roles = "Admin")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteNewsPermanently(int id)
        {
            try
            {
                var news = await _context.News
                    .IgnoreQueryFilters()
                    .FirstOrDefaultAsync(n => n.Id == id && n.IsDeleted);

                if (news == null)
                {
                    return Json(new { success = false, message = "Không tìm thấy bài viết trong thùng rác." });
                }

                if (!string.IsNullOrEmpty(news.CloudinaryPublicId))
                {
                    try
                    {
                        await _cloudinaryService.DeleteImageAsync(news.CloudinaryPublicId);
                    }
                    catch (Exception cloudEx)
                    {
                        _logger.LogWarning(
                            cloudEx,
                            "Không thể xóa ảnh Cloudinary cho news {NewsId} với PublicId {PublicId}",
                            news.Id,
                            news.CloudinaryPublicId);
                    }
                }

                _context.News.Remove(news);
                await _context.SaveChangesAsync();
                InvalidateNewsCaches();

                var (userId, userName) = GetCurrentUser();
                _logger.LogWarning(
                    "News permanently deleted - NewsId: {NewsId}, DeletedBy: {UserId} ({UserName})",
                    news.Id,
                    userId,
                    userName);

                return Json(new { success = true, message = "Đã xóa vĩnh viễn bài viết." });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error permanently deleting news {NewsId}", id);
                return Json(new { success = false, message = "Không thể xóa vĩnh viễn bài viết ngay lúc này." });
            }
        }
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> RestoreNewsCategory(int id)
        {
            try
            {
                var category = await _context.NewsCategories
                    .IgnoreQueryFilters()
                    .FirstOrDefaultAsync(c => c.Id == id && c.IsDeleted);

                if (category == null)
                {
                    return Json(new { success = false, message = "Không tìm thấy danh mục tin trong thùng rác." });
                }
                var slugConflict = await _context.NewsCategories
                    .IgnoreQueryFilters()
                    .AnyAsync(c => c.Id != category.Id && !c.IsDeleted && c.Slug == category.Slug);

                if (slugConflict)
                {
                    return Json(new
                    {
                        success = false,
                        message = "Slug của danh mục này đang được sử dụng. Vui lòng chỉnh sửa slug trước khi khôi phục."
                    });
                }

                category.IsDeleted = false;
                category.IsActive = true;
                category.UpdatedAt = DateTime.Now;

                await _context.SaveChangesAsync();
                InvalidateNewsCaches();

                var (userId, userName) = GetCurrentUser();
                _logger.LogInformation(
                    "News category restored from trash - CategoryId: {CategoryId}, RestoredBy: {UserId} ({UserName})",
                    category.Id,
                    userId,
                    userName);

                return Json(new { success = true, message = "Khôi phục danh mục tin thành công." });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error restoring news category {CategoryId} from trash", id);
                return Json(new { success = false, message = "Không thể khôi phục danh mục tin ngay lúc này." });
            }
        }
        [HttpPost]
        [Authorize(Roles = "Admin")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteNewsCategoryPermanently(int id)
        {
            try
            {
                var category = await _context.NewsCategories
                    .IgnoreQueryFilters()
                    .FirstOrDefaultAsync(c => c.Id == id && c.IsDeleted);

                if (category == null)
                {
                    return Json(new { success = false, message = "Không tìm thấy danh mục tin trong thùng rác." });
                }

                var newsCount = await _context.News
                    .IgnoreQueryFilters()
                    .CountAsync(n => n.CategoryId == category.Id);

                if (newsCount > 0)
                {
                    return Json(new
                    {
                        success = false,
                        message = $"Không thể xóa vĩnh viễn vì vẫn còn {newsCount} bài viết (bao gồm cả bài đã xóa mềm) thuộc danh mục này."
                    });
                }

                if (!string.IsNullOrEmpty(category.CloudinaryPublicId))
                {
                    try
                    {
                        await _cloudinaryService.DeleteImageAsync(category.CloudinaryPublicId);
                    }
                    catch (Exception cloudEx)
                    {
                        _logger.LogWarning(
                            cloudEx,
                            "Không thể xóa ảnh Cloudinary cho news category {CategoryId} với PublicId {PublicId}",
                            category.Id,
                            category.CloudinaryPublicId);
                    }
                }

                _context.NewsCategories.Remove(category);
                await _context.SaveChangesAsync();
                InvalidateNewsCaches();

                var (userId, userName) = GetCurrentUser();
                _logger.LogWarning(
                    "News category permanently deleted - CategoryId: {CategoryId}, DeletedBy: {UserId} ({UserName})",
                    category.Id,
                    userId,
                    userName);

                return Json(new { success = true, message = "Đã xóa vĩnh viễn danh mục tin." });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error permanently deleting news category {CategoryId}", id);
                return Json(new { success = false, message = "Không thể xóa vĩnh viễn danh mục tin ngay lúc này." });
            }
        }
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> RestoreCoupon(int id)
        {
            try
            {
                var coupon = await _context.Coupons
                    .IgnoreQueryFilters()
                    .FirstOrDefaultAsync(c => c.Id == id && c.IsDeleted);

                if (coupon == null)
                {
                    return Json(new { success = false, message = "Không tìm thấy mã giảm giá trong thùng rác." });
                }

                coupon.IsDeleted = false;
                coupon.IsActive = true;
                coupon.UpdatedAt = DateTime.Now;

                await _context.SaveChangesAsync();

                var (userId, userName) = GetCurrentUser();
                _logger.LogInformation(
                    "Coupon restored from trash - CouponId: {CouponId}, RestoredBy: {UserId} ({UserName})",
                    coupon.Id,
                    userId,
                    userName);

                return Json(new { success = true, message = "Khôi phục mã giảm giá thành công." });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error restoring coupon {CouponId} from trash", id);
                return Json(new { success = false, message = "Không thể khôi phục mã giảm giá ngay lúc này." });
            }
        }
        [HttpPost]
        [Authorize(Roles = "Admin")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteCouponPermanently(int id)
        {
            try
            {
                var coupon = await _context.Coupons
                    .IgnoreQueryFilters()
                    .FirstOrDefaultAsync(c => c.Id == id && c.IsDeleted);

                if (coupon == null)
                {
                    return Json(new { success = false, message = "Không tìm thấy mã giảm giá trong thùng rác." });
                }
                var relatedOrders = await _context.Orders
                    .IgnoreQueryFilters()
                    .Where(o => o.CouponId == coupon.Id)
                    .ToListAsync();
                foreach (var order in relatedOrders)
                {
                    order.CouponId = null;
                    order.Coupon = null;
                }

                _context.Coupons.Remove(coupon);
                await _context.SaveChangesAsync();

                var (userId, userName) = GetCurrentUser();
                _logger.LogWarning(
                    "Coupon permanently deleted - CouponId: {CouponId}, DeletedBy: {UserId} ({UserName})",
                    coupon.Id,
                    userId,
                    userName);

                return Json(new { success = true, message = "Đã xóa vĩnh viễn mã giảm giá." });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error permanently deleting coupon {CouponId}", id);
                return Json(new { success = false, message = "Không thể xóa vĩnh viễn mã giảm giá ngay lúc này." });
            }
        }
        [HttpPost]
        [Authorize(Roles = "Admin")] 
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> RestoreUser(string id)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(id))
                {
                    return Json(new { success = false, message = "ID người dùng không hợp lệ." });
                }

                var user = await _context.Users
                    .IgnoreQueryFilters()
                    .FirstOrDefaultAsync(u => u.Id == id && u.IsDeleted);

                if (user == null)
                {
                    return Json(new { success = false, message = "Không tìm thấy người dùng trong thùng rác." });
                }
                user.IsDeleted = false;
                user.LockoutEnd = null;
                user.AccessFailedCount = 0;
                user.UpdatedAt = DateTime.Now;

                await _context.SaveChangesAsync();

                var (adminId, adminName) = GetCurrentUser();
                _logger.LogInformation(
                    "User restored from trash - UserId: {UserId}, RestoredBy: {AdminId} ({AdminName})",
                    user.Id,
                    adminId,
                    adminName);

                return Json(new { success = true, message = "Khôi phục người dùng thành công." });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error restoring user {UserId} from trash", id);
                return Json(new { success = false, message = "Không thể khôi phục người dùng ngay lúc này." });
            }
        }
        [HttpPost]
        [Authorize(Roles = "Admin")] 
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteUserPermanently(string id)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(id))
                {
                    return Json(new { success = false, message = "ID người dùng không hợp lệ." });
                }

                var user = await _context.Users
                    .IgnoreQueryFilters()
                    .FirstOrDefaultAsync(u => u.Id == id && u.IsDeleted);

                if (user == null)
                {
                    return Json(new { success = false, message = "Không tìm thấy người dùng trong thùng rác." });
                }

                var (adminId, adminName) = GetCurrentUser();
                if (user.Id == adminId)
                {
                    return Json(new { success = false, message = "Không thể xóa vĩnh viễn chính tài khoản của bạn." });
                }
                var hasOrders = await _context.Orders
                    .IgnoreQueryFilters()
                    .AnyAsync(o => o.UserId == user.Id);

                if (hasOrders)
                {
                    AnonymizeUser(user);
                    await _context.SaveChangesAsync();

                    _logger.LogWarning(
                        "User anonymized instead of hard delete - UserId: {UserId}, AnonymizedBy: {AdminId} ({AdminName})",
                        id,
                        adminId,
                        adminName);

                    return Json(new
                    {
                        success = true,
                        message = "Người dùng đã có đơn hàng nên được ẩn danh thay vì xóa vĩnh viễn."
                    });
                }
                var deleteResult = await _userManager.DeleteAsync(user);
                if (!deleteResult.Succeeded)
                {
                    var errors = string.Join("; ", deleteResult.Errors.Select(e => e.Description));
                    _logger.LogWarning(
                        "Failed to permanently delete user {UserId}. Errors: {Errors}",
                        user.Id,
                        errors);
                    return Json(new { success = false, message = "Không thể xóa vĩnh viễn người dùng: " + errors });
                }

                _logger.LogWarning(
                    "User permanently deleted - UserId: {UserId}, DeletedBy: {AdminId} ({AdminName})",
                    id,
                    adminId,
                    adminName);

                return Json(new { success = true, message = "Đã xóa vĩnh viễn người dùng." });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error permanently deleting user {UserId}", id);
                return Json(new { success = false, message = "Không thể xóa vĩnh viễn người dùng ngay lúc này." });
            }
        }
        private async Task<List<TrashItemViewModel>> LoadTrashItemsAsync(
            string entityType, 
            string? search = null, 
            string? dateFrom = null, 
            string? dateTo = null, 
            string? sortBy = null)
        {
            switch (entityType)
            {
                case TrashEntityTypes.Banner:
                    var banners = await _context.Banners
                        .IgnoreQueryFilters()
                        .Where(b => b.IsDeleted)
                        .ToListAsync();
                    var bannerDeletedIds = banners
                        .Where(b => !string.IsNullOrEmpty(b.DeletedBy))
                        .Select(b => b.DeletedBy!)
                        .Distinct()
                        .ToList();
                    var bannerDeletedUsers = await _userManager.Users
                        .Where(u => bannerDeletedIds.Contains(u.Id))
                        .Select(u => new
                        {
                            u.Id,
                            DisplayName = !string.IsNullOrWhiteSpace(u.FullName)
                                ? u.FullName
                                : (u.UserName ?? u.Email ?? "N/A")
                        })
                        .ToDictionaryAsync(u => u.Id, u => u.DisplayName);
                    var bannerItems = banners.Select(b => new TrashItemViewModel
                    {
                        Id = b.Id.ToString(),
                        EntityType = TrashEntityTypes.Banner,
                        Name = $"Banner #{b.Id}",
                        DeletedAt = b.UpdatedAt ?? b.CreatedAt, 
                        ExtraInfo = $"Thứ tự: {b.DisplayOrder} • {(b.IsActive ? "Đang hiển thị" : "Đang ẩn")}",
                        ThumbnailUrl = b.ImageUrl,
                        DeletedByName = !string.IsNullOrWhiteSpace(b.DeletedBy) && bannerDeletedUsers.TryGetValue(b.DeletedBy!, out var bannerDeletedName)
                            ? bannerDeletedName
                            : null
                    }).ToList();

                    return ApplyFiltersAndSort(bannerItems, search, dateFrom, dateTo, sortBy);
                case TrashEntityTypes.Product:
                    var products = await _context.Products
                        .IgnoreQueryFilters()
                        .Where(p => p.IsDeleted)
                        .Include(p => p.Category) 
                        .Include(p => p.Images) 
                        .ToListAsync();
                    var productDeletedIds = products
                        .Where(p => !string.IsNullOrEmpty(p.DeletedBy))
                        .Select(p => p.DeletedBy!)
                        .Distinct()
                        .ToList();

                    var productDeletedUsers = await _userManager.Users
                        .Where(u => productDeletedIds.Contains(u.Id))
                        .Select(u => new
                        {
                            u.Id,
                            DisplayName = !string.IsNullOrWhiteSpace(u.FullName)
                                ? u.FullName
                                : (u.UserName ?? u.Email ?? "N/A")
                        })
                        .ToDictionaryAsync(u => u.Id, u => u.DisplayName);
                    var productItems = products.Select(p =>
                    {
                        var thumbnail = p.Images
                            .OrderBy(i => i.DisplayOrder)
                            .FirstOrDefault();
                        var price = p.DiscountPrice ?? p.Price;
                        var categoryName = string.IsNullOrWhiteSpace(p.Category?.Name) ? "Chưa gán" : p.Category!.Name;

                        return new TrashItemViewModel
                        {
                            Id = p.Id.ToString(),
                            EntityType = TrashEntityTypes.Product,
                            Name = p.Name,
                            DeletedAt = p.UpdatedAt ?? p.CreatedAt,
                            ExtraInfo = $"Danh mục: {categoryName} • Giá hiển thị: {FormatCurrency(price)} • Tồn kho: {p.Stock}",
                            ThumbnailUrl = thumbnail?.ImageUrl, 
                            DeletedByName = !string.IsNullOrWhiteSpace(p.DeletedBy) && productDeletedUsers.TryGetValue(p.DeletedBy!, out var productDeletedName)
                                ? productDeletedName
                                : null
                        };
                    }).ToList();

                    return ApplyFiltersAndSort(productItems, search, dateFrom, dateTo, sortBy);
                case TrashEntityTypes.Category:
                    var categories = await _context.Categories
                        .IgnoreQueryFilters()
                        .Where(c => c.IsDeleted)
                        .ToListAsync();
                    var productCountLookup = await _context.Products
                        .IgnoreQueryFilters()
                        .GroupBy(p => p.CategoryId)
                        .Select(group => new { group.Key, Count = group.Count() })
                        .ToDictionaryAsync(x => x.Key, x => x.Count);
                    var categoryDeletedIds = categories
                        .Where(c => !string.IsNullOrEmpty(c.DeletedBy))
                        .Select(c => c.DeletedBy!)
                        .Distinct()
                        .ToList();

                    var categoryDeletedUsers = await _userManager.Users
                        .Where(u => categoryDeletedIds.Contains(u.Id))
                        .Select(u => new
                        {
                            u.Id,
                            DisplayName = !string.IsNullOrWhiteSpace(u.FullName)
                                ? u.FullName
                                : (u.UserName ?? u.Email ?? "N/A")
                        })
                        .ToDictionaryAsync(u => u.Id, u => u.DisplayName);
                    var categoryItems = categories.Select(c =>
                    {
                        productCountLookup.TryGetValue(c.Id, out var count);
                        return new TrashItemViewModel
                        {
                            Id = c.Id.ToString(),
                            EntityType = TrashEntityTypes.Category,
                            Name = c.Name,
                            DeletedAt = c.UpdatedAt ?? c.CreatedAt,
                            ExtraInfo = $"Slug: {c.Slug} • Tổng sản phẩm (bao gồm đã xóa): {count}",
                            DeletedByName = !string.IsNullOrWhiteSpace(c.DeletedBy) && categoryDeletedUsers.TryGetValue(c.DeletedBy!, out var categoryDeletedName)
                                ? categoryDeletedName
                                : null
                        };
                    }).ToList();

                    return ApplyFiltersAndSort(categoryItems, search, dateFrom, dateTo, sortBy);
                case TrashEntityTypes.News:
                    var newsItems = await _context.News
                        .IgnoreQueryFilters()
                        .Where(n => n.IsDeleted)
                        .Include(n => n.Category) 
                        .Include(n => n.Author) 
                        .ToListAsync();
                    var newsDeletedIds = newsItems
                        .Where(n => !string.IsNullOrEmpty(n.DeletedBy))
                        .Select(n => n.DeletedBy!)
                        .Distinct()
                        .ToList();

                    var newsDeletedUsers = await _userManager.Users
                        .Where(u => newsDeletedIds.Contains(u.Id))
                        .Select(u => new
                        {
                            u.Id,
                            DisplayName = !string.IsNullOrWhiteSpace(u.FullName)
                                ? u.FullName
                                : (u.UserName ?? u.Email ?? "N/A")
                        })
                        .ToDictionaryAsync(u => u.Id, u => u.DisplayName);
                    var newsItemViewModels = newsItems.Select(n =>
                    {
                        var categoryName = string.IsNullOrWhiteSpace(n.Category?.Name) ? "Chưa gán" : n.Category!.Name;
                        var authorName = !string.IsNullOrWhiteSpace(n.Author?.FullName)
                            ? n.Author!.FullName
                            : n.Author?.UserName ?? "Không rõ";
                        var publishedLabel = n.PublishedAt.HasValue
                            ? n.PublishedAt.Value.ToString("dd/MM/yyyy HH:mm")
                            : "Chưa xuất bản";
                        var statusBadge = n.IsPublished ? "Đã xuất bản" : "Bản nháp";
                        var statusClass = n.IsPublished
                            ? "bg-success-subtle text-success"
                            : "bg-warning-subtle text-warning";

                        return new TrashItemViewModel
                        {
                            Id = n.Id.ToString(),
                            EntityType = TrashEntityTypes.News,
                            Name = n.Title,
                            DeletedAt = n.UpdatedAt ?? n.CreatedAt,
                            ExtraInfo = $"Danh mục: {categoryName} • Tác giả: {authorName} • Xuất bản: {publishedLabel}",
                            ThumbnailUrl = n.ImageUrl,
                            StatusBadge = statusBadge,
                            StatusBadgeClass = statusClass,
                            DeletedByName = !string.IsNullOrWhiteSpace(n.DeletedBy) && newsDeletedUsers.TryGetValue(n.DeletedBy!, out var newsDeletedName)
                                ? newsDeletedName
                                : null
                        };
                    }).ToList();

                    return ApplyFiltersAndSort(newsItemViewModels, search, dateFrom, dateTo, sortBy);
                case TrashEntityTypes.NewsCategory:
                    var newsCategories = await _context.NewsCategories
                        .IgnoreQueryFilters()
                        .Where(c => c.IsDeleted)
                        .ToListAsync();
                    var newsCountLookup = await _context.News
                        .IgnoreQueryFilters()
                        .Where(n => n.CategoryId.HasValue)
                        .GroupBy(n => n.CategoryId!.Value)
                        .Select(group => new { group.Key, Count = group.Count() })
                        .ToDictionaryAsync(x => x.Key, x => x.Count);
                    var newsCategoryDeletedIds = newsCategories
                        .Where(c => !string.IsNullOrEmpty(c.DeletedBy))
                        .Select(c => c.DeletedBy!)
                        .Distinct()
                        .ToList();

                    var newsCategoryDeletedUsers = await _userManager.Users
                        .Where(u => newsCategoryDeletedIds.Contains(u.Id))
                        .Select(u => new
                        {
                            u.Id,
                            DisplayName = !string.IsNullOrWhiteSpace(u.FullName)
                                ? u.FullName
                                : (u.UserName ?? u.Email ?? "N/A")
                        })
                        .ToDictionaryAsync(u => u.Id, u => u.DisplayName);
                    var newsCategoryItems = newsCategories.Select(c =>
                    {
                        newsCountLookup.TryGetValue(c.Id, out var totalNews);
                        return new TrashItemViewModel
                        {
                            Id = c.Id.ToString(),
                            EntityType = TrashEntityTypes.NewsCategory,
                            Name = c.Name,
                            DeletedAt = c.UpdatedAt ?? c.CreatedAt,
                            ExtraInfo = $"Slug: {c.Slug} • Tổng bài viết (bao gồm đã xóa): {totalNews}",
                            ThumbnailUrl = c.ImageUrl,
                            StatusBadge = c.IsActive ? "Đang bật" : "Đang tắt",
                            StatusBadgeClass = c.IsActive
                                ? "bg-primary-subtle text-primary"
                                : "bg-secondary-subtle text-secondary",
                            DeletedByName = !string.IsNullOrWhiteSpace(c.DeletedBy) && newsCategoryDeletedUsers.TryGetValue(c.DeletedBy!, out var newsCategoryDeletedName)
                                ? newsCategoryDeletedName
                                : null
                        };
                    }).ToList();

                    return ApplyFiltersAndSort(newsCategoryItems, search, dateFrom, dateTo, sortBy);
                case TrashEntityTypes.Coupon:
                    var coupons = await _context.Coupons
                        .IgnoreQueryFilters()
                        .Where(c => c.IsDeleted)
                        .ToListAsync();

                    var now = DateTime.Now;
                    var couponItems = coupons.Select(c =>
                    {
                        var discountLabel = c.DiscountType.Equals("Percentage", StringComparison.OrdinalIgnoreCase)
                            ? $"{c.DiscountValue:N0}%"
                            : $"{c.DiscountValue:N0}đ";
                        var statusBadge = c.IsActive ? "Đang bật" : "Đang tắt";
                        var statusClass = c.IsActive
                            ? "bg-success-subtle text-success"
                            : "bg-secondary-subtle text-secondary";
                        if (c.EndDate < now)
                        {
                            statusBadge = "Hết hạn";
                            statusClass = "bg-danger-subtle text-danger";
                        }
                        else if (c.UsageLimit.HasValue && c.UsedCount >= c.UsageLimit.Value)
                        {
                            statusBadge = "Hết lượt";
                            statusClass = "bg-warning-subtle text-warning";
                        }

                        return new TrashItemViewModel
                        {
                            Id = c.Id.ToString(),
                            EntityType = TrashEntityTypes.Coupon,
                            Name = $"{c.Code} • {c.Name}", 
                            DeletedAt = c.UpdatedAt ?? c.CreatedAt,
                            ExtraInfo = $"Giảm: {discountLabel} • Hiệu lực: {c.StartDate:dd/MM/yyyy} - {c.EndDate:dd/MM/yyyy}",
                            StatusBadge = statusBadge,
                            StatusBadgeClass = statusClass
                        };
                    }).ToList();

                    return ApplyFiltersAndSort(couponItems, search, dateFrom, dateTo, sortBy);
                case TrashEntityTypes.User:
                    var users = await _context.Users
                        .IgnoreQueryFilters()
                        .Where(u => u.IsDeleted)
                        .ToListAsync();

                    if (!users.Any())
                    {
                        return new List<TrashItemViewModel>();
                    }

                    var userIds = users.Select(u => u.Id).ToList();
                    var roleLookup = await (from ur in _context.UserRoles
                                            join r in _context.Roles on ur.RoleId equals r.Id
                                            where userIds.Contains(ur.UserId)
                                            select new { ur.UserId, RoleName = r.Name })
                                            .ToListAsync();
                    var roleDictionary = roleLookup
                        .GroupBy(x => x.UserId)
                        .ToDictionary(
                            g => g.Key,
                            g => string.Join(", ", g.Select(x => x.RoleName)));
                    var userItems = users.Select(u =>
                    {
                        var displayName = !string.IsNullOrWhiteSpace(u.FullName)
                            ? u.FullName
                            : u.Email ?? u.UserName ?? $"User {u.Id}";
                        roleDictionary.TryGetValue(u.Id, out var roles);
                        var phone = string.IsNullOrWhiteSpace(u.PhoneNumber) ? "Chưa cập nhật" : u.PhoneNumber;

                        return new TrashItemViewModel
                        {
                            Id = u.Id,
                            EntityType = TrashEntityTypes.User,
                            Name = displayName,
                            DeletedAt = u.UpdatedAt ?? u.CreatedAt,
                            ExtraInfo = $"Email: {u.Email ?? "N/A"} • SĐT: {phone} • Vai trò: {roles ?? "Chưa gán"}"
                        };
                    }).ToList();

                    return ApplyFiltersAndSort(userItems, search, dateFrom, dateTo, sortBy);

                default:
                    return new List<TrashItemViewModel>();
            }
        }
        private static string NormalizeType(string? type)
        {
            if (string.IsNullOrWhiteSpace(type))
            {
                return TrashEntityTypes.Banner;
            }

            var normalized = type.Trim().ToLowerInvariant();
            return TrashEntityTypes.All.Contains(normalized)
                ? normalized
                : TrashEntityTypes.Banner;
        }
        private static TrashEntityMetadata GetEntityMetadata(string entityType)
        {
            var displayName = EntityLabels.TryGetValue(entityType, out var label) ? label : "Dữ liệu";

            return entityType switch
            {
                TrashEntityTypes.Banner => new TrashEntityMetadata(true, displayName, nameof(RestoreBanner), nameof(DeleteBannerPermanently), true, string.Empty),
                TrashEntityTypes.Product => new TrashEntityMetadata(true, displayName, nameof(RestoreProduct), nameof(DeleteProductPermanently), true, string.Empty),
                TrashEntityTypes.Category => new TrashEntityMetadata(true, displayName, nameof(RestoreCategory), nameof(DeleteCategoryPermanently), true, string.Empty),
                TrashEntityTypes.News => new TrashEntityMetadata(true, displayName, nameof(RestoreNews), nameof(DeleteNewsPermanently), true, string.Empty),
                TrashEntityTypes.NewsCategory => new TrashEntityMetadata(true, displayName, nameof(RestoreNewsCategory), nameof(DeleteNewsCategoryPermanently), true, string.Empty),
                TrashEntityTypes.Coupon => new TrashEntityMetadata(true, displayName, nameof(RestoreCoupon), nameof(DeleteCouponPermanently), true, string.Empty),
                TrashEntityTypes.Order => new TrashEntityMetadata(false, displayName, string.Empty, null, false, "Đơn hàng không hỗ trợ xóa nên không xuất hiện trong thùng rác."),
                TrashEntityTypes.User => new TrashEntityMetadata(true, displayName, nameof(RestoreUser), nameof(DeleteUserPermanently), true, string.Empty),
                _ => new TrashEntityMetadata(false, displayName, string.Empty, null, false, "Loại dữ liệu này sẽ được hỗ trợ trong các phiên bản tiếp theo.")
            };
        }
        private static List<SelectListItem> BuildEntityOptions(string selectedType)
        {
            return EntityLabels.Select(entry => new SelectListItem
            {
                Value = entry.Key,
                Text = entry.Value,
                Selected = entry.Key == selectedType
            }).ToList();
        }
        private sealed record TrashEntityMetadata(
            bool IsSupported,
            string DisplayName,
            string RestoreAction,
            string? DeleteAction,
            bool SupportsPermanentDelete,
            string UnsupportedMessage);
        private void InvalidateBannerCaches()
        {
            _cache.RemoveByPrefix(CacheKeys.BannerPrefix);
            _cache.Remove(CacheKeys.HomepageBanners);
        }
        private void InvalidateNewsCaches()
        {
            _cache.RemoveByPrefix(CacheKeys.NewsPrefix);
            _cache.Remove(CacheKeys.NewsCategories);
        }
        private void AnonymizeUser(User user)
        {
            var suffix = Guid.NewGuid().ToString("N").Substring(0, 8);
            var anonymizedEmail = $"deleted_{suffix}@anonymized.local";
            user.FullName = "[ĐÃ ẨN DANH]";
            user.Email = anonymizedEmail;
            user.NormalizedEmail = anonymizedEmail.ToUpperInvariant();
            user.UserName = anonymizedEmail;
            user.NormalizedUserName = user.NormalizedEmail;
            user.PhoneNumber = null;
            user.Address = null;
            user.LastLoginAt = null;
            user.AccessFailedCount = 5;
            user.LockoutEnd = DateTimeOffset.UtcNow.AddYears(100);
            user.SecurityStamp = Guid.NewGuid().ToString();
            user.IsDeleted = true;
            user.UpdatedAt = DateTime.Now;
        }
        private async Task DeleteProductImagesAsync(IEnumerable<ProductImage> productImages)
        {
            foreach (var image in productImages)
            {
                if (!string.IsNullOrEmpty(image.CloudinaryPublicId))
                {
                    try
                    {
                        await _cloudinaryService.DeleteImageAsync(image.CloudinaryPublicId);
                    }
                    catch (Exception ex)
                    {
                        _logger.LogWarning(
                            ex,
                            "Không thể xóa ảnh Cloudinary {PublicId} của product image {ImageId}",
                            image.CloudinaryPublicId,
                            image.Id);
                    }
                }
            }
            if (productImages.Any())
            {
                _context.ProductImages.RemoveRange(productImages);
            }
        }
        private static string FormatCurrency(decimal value)
        {
            return string.Format(VietnamCulture, "{0:N0} ₫", value);
        }
        private (string userId, string userName) GetCurrentUser()
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? "Unknown";
            var userName = User.Identity?.Name ?? "Unknown";
            return (userId, userName);
        }
        private List<TrashItemViewModel> ApplyFiltersAndSort(
            List<TrashItemViewModel> items,
            string? search,
            string? dateFrom,
            string? dateTo,
            string? sortBy)
        {
            IEnumerable<TrashItemViewModel> filtered = items;
            if (!string.IsNullOrWhiteSpace(search))
            {
                var searchTerm = search.Trim().ToLowerInvariant();
                filtered = filtered.Where(item =>
                    item.Name.ToLower().Contains(searchTerm) ||
                    (item.ExtraInfo != null && item.ExtraInfo.ToLower().Contains(searchTerm)) ||
                    item.Id.ToLower().Contains(searchTerm));
            }
            if (!string.IsNullOrWhiteSpace(dateFrom) && DateTime.TryParse(dateFrom, out var fromDate))
            {
                filtered = filtered.Where(item => item.DeletedAt >= fromDate);
            }
            if (!string.IsNullOrWhiteSpace(dateTo) && DateTime.TryParse(dateTo, out var toDate))
            {
                toDate = toDate.AddDays(1);
                filtered = filtered.Where(item => item.DeletedAt < toDate);
            }
            filtered = sortBy?.ToLowerInvariant() switch
            {
                "date-asc" => filtered.OrderBy(item => item.DeletedAt), 
                "date-desc" => filtered.OrderByDescending(item => item.DeletedAt), 
                "name-asc" => filtered.OrderBy(item => item.Name), 
                "name-desc" => filtered.OrderByDescending(item => item.Name), 
                _ => filtered.OrderByDescending(item => item.DeletedAt) 
            };

            return filtered.ToList();
        }
    }
}

