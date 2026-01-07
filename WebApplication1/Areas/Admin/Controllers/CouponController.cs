using System;
using System.Linq;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using WebApplication1.Areas.Admin.ViewModels;
using WebApplication1.Data;
using WebApplication1.Models.Entities;

namespace WebApplication1.Areas.Admin.Controllers
{
    [Area("Admin")]
    [Authorize(Roles = "Admin,Staff")]
    public class CouponController : Controller
    {
        private const int PageSize = 10;
        private readonly ApplicationDbContext _context;
        private readonly ILogger<CouponController> _logger;
        private readonly UserManager<User> _userManager;
        public CouponController(ApplicationDbContext context, ILogger<CouponController> logger, UserManager<User> userManager)
        {
            _context = context;
            _logger = logger;
            _userManager = userManager;
        }
        public async Task<IActionResult> Index(string? search, string? status, string? type, string? publication, int page = 1)
        {
            if (page < 1) page = 1;
            var query = _context.Coupons.AsNoTracking();
            if (!string.IsNullOrWhiteSpace(search))
            {
                var keyword = search.Trim().ToUpperInvariant();
                query = query.Where(c => c.Code.ToUpper().Contains(keyword) || c.Name.Contains(search));
            }
            if (!string.IsNullOrWhiteSpace(status))
            {
                var now = DateTime.Now;
                switch (status)
                {
                    case "active":
                        query = query.Where(c => c.IsActive && c.StartDate <= now && c.EndDate >= now);
                        break;
                    case "inactive":
                        query = query.Where(c => !c.IsActive);
                        break;
                    case "expired":
                        query = query.Where(c => c.EndDate < now);
                        break;
                    case "exhausted":
                        query = query.Where(c => c.UsageLimit.HasValue && c.UsedCount >= c.UsageLimit.Value);
                        break;
                }
            }
            if (!string.IsNullOrWhiteSpace(type))
            {
                query = query.Where(c => c.DiscountType == type);
            }
            if (!string.IsNullOrWhiteSpace(publication))
            {
                switch (publication)
                {
                    case "public":
                        query = query.Where(c => c.IsPublic);
                        break;
                    case "private":
                        query = query.Where(c => !c.IsPublic);
                        break;
                }
            }
            var totalItems = await query.CountAsync();
            var totalPages = (int)Math.Ceiling(totalItems / (double)PageSize);
            if (totalPages == 0) totalPages = 1;
            if (page > totalPages) page = totalPages;
            var pagedCoupons = await query
                .OrderByDescending(c => c.CreatedAt)
                .Skip((page - 1) * PageSize)
                .Take(PageSize)
                .ToListAsync();
            var userIds = pagedCoupons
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
            var items = pagedCoupons.Select(c =>
            {
                var item = new CouponListItemViewModel
                {
                    Id = c.Id,
                    Code = c.Code,
                    Name = c.Name,
                    DiscountType = c.DiscountType,
                    DiscountValue = c.DiscountValue,
                    StartDate = c.StartDate,
                    EndDate = c.EndDate,
                    UsedCount = c.UsedCount,
                    UsageLimit = c.UsageLimit,
                    IsActive = c.IsActive,
                    IsPublic = c.IsPublic,
                    IsExpired = c.EndDate < DateTime.Now,
                    IsExhausted = c.UsageLimit.HasValue && c.UsedCount >= c.UsageLimit.Value,
                    CreatedAt = c.CreatedAt,
                    UpdatedAt = c.UpdatedAt
                };
                if (isAdmin)
                {
                    if (!string.IsNullOrEmpty(c.CreatedBy) && userLookup.TryGetValue(c.CreatedBy, out var createdUser))
                    {
                        item.CreatedByName = !string.IsNullOrEmpty(createdUser.FullName)
                            ? createdUser.FullName
                            : (createdUser.UserName ?? createdUser.Email ?? "N/A");
                    }
                    if (!string.IsNullOrEmpty(c.UpdatedBy) && userLookup.TryGetValue(c.UpdatedBy, out var updatedUser))
                    {
                        item.UpdatedByName = !string.IsNullOrEmpty(updatedUser.FullName)
                            ? updatedUser.FullName
                            : (updatedUser.UserName ?? updatedUser.Email ?? "N/A");
                    }
                }

                return item;
            }).ToList();
            var viewModel = new CouponListViewModel
            {
                Items = items,
                CurrentPage = page,
                TotalPages = totalPages,
                TotalItems = totalItems,
                SearchTerm = search,
                StatusFilter = status,
                TypeFilter = type,
                PublicationFilter = publication
            };

            return View(viewModel);
        }
        public IActionResult Create()
        {
            var viewModel = new CouponViewModel
            {
                StartDate = DateTime.Now, 
                EndDate = DateTime.Now.AddMonths(1), 
                DiscountType = "Percentage", 
                IsActive = true, 
                IsPublic = true 
            };
            return View(viewModel);
        }
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(CouponViewModel model)
        {
            await ValidateCouponViewModel(model, isEdit: false);
            if (!ModelState.IsValid)
            {
                return View(model);
            }
            var currentUserId = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
            var coupon = new Coupon
            {
                Code = model.Code.Trim().ToUpperInvariant(), 
                Name = model.Name.Trim(), 
                Description = string.IsNullOrWhiteSpace(model.Description) ? null : model.Description.Trim(), 
                DiscountType = model.DiscountType, 
                DiscountValue = model.DiscountValue, 
                MinimumOrderAmount = model.MinimumOrderAmount, 
                MaximumDiscountAmount = model.DiscountType.Equals("Percentage", StringComparison.OrdinalIgnoreCase)
                    ? model.MaximumDiscountAmount
                    : null,
                StartDate = model.StartDate, 
                EndDate = model.EndDate, 
                UsageLimit = model.UsageLimit, 
                UsageLimitPerUser = model.UsageLimitPerUser, 
                IsActive = model.IsActive, 
                IsPublic = model.IsPublic,
                CreatedBy = currentUserId 
            };
            _context.Coupons.Add(coupon);
            await _context.SaveChangesAsync();
            TempData["Success"] = "Đã tạo mã giảm giá thành công.";
            return RedirectToAction(nameof(Index));
        }
        public async Task<IActionResult> Edit(int id)
        {
            var coupon = await _context.Coupons.FindAsync(id);
            if (coupon == null)
            {
                return NotFound();
            }
            var viewModel = new CouponViewModel
            {
                Id = coupon.Id,
                Code = coupon.Code,
                Name = coupon.Name,
                Description = coupon.Description,
                DiscountType = coupon.DiscountType,
                DiscountValue = coupon.DiscountValue,
                MinimumOrderAmount = coupon.MinimumOrderAmount,
                MaximumDiscountAmount = coupon.MaximumDiscountAmount,
                StartDate = coupon.StartDate,
                EndDate = coupon.EndDate,
                UsageLimit = coupon.UsageLimit,
                UsageLimitPerUser = coupon.UsageLimitPerUser,
                IsActive = coupon.IsActive,
                IsPublic = coupon.IsPublic,
                UsedCount = coupon.UsedCount, 
                CreatedAt = coupon.CreatedAt,
                UpdatedAt = coupon.UpdatedAt
            };
            if (User.IsInRole("Admin"))
            {
                if (!string.IsNullOrEmpty(coupon.CreatedBy))
                {
                    var createdUser = await _userManager.FindByIdAsync(coupon.CreatedBy);
                    if (createdUser != null)
                    {
                        viewModel.CreatedByName = !string.IsNullOrEmpty(createdUser.FullName)
                            ? createdUser.FullName
                            : (createdUser.UserName ?? createdUser.Email ?? "N/A");
                    }
                }
                if (!string.IsNullOrEmpty(coupon.UpdatedBy))
                {
                    var updatedUser = await _userManager.FindByIdAsync(coupon.UpdatedBy);
                    if (updatedUser != null)
                    {
                        viewModel.UpdatedByName = !string.IsNullOrEmpty(updatedUser.FullName)
                            ? updatedUser.FullName
                            : (updatedUser.UserName ?? updatedUser.Email ?? "N/A");
                    }
                }
                if (!string.IsNullOrEmpty(coupon.DeletedBy))
                {
                    var deletedUser = await _userManager.FindByIdAsync(coupon.DeletedBy);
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
        public async Task<IActionResult> Edit(int id, CouponViewModel model)
        {
            if (id != model.Id)
            {
                return BadRequest();
            }
            var coupon = await _context.Coupons.FindAsync(id);
            if (coupon == null)
            {
                return NotFound();
            }
            await ValidateCouponViewModel(model, isEdit: true, coupon);
            if (!ModelState.IsValid)
            {
                model.UsedCount = coupon.UsedCount;
                model.CreatedAt = coupon.CreatedAt;
                model.UpdatedAt = coupon.UpdatedAt;
                return View(model);
            }
            if (coupon.UsedCount == 0)
            {
                coupon.Code = model.Code.Trim().ToUpperInvariant();
            }
            var currentUserId = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
            coupon.Name = model.Name.Trim();
            coupon.Description = string.IsNullOrWhiteSpace(model.Description) ? null : model.Description.Trim();
            coupon.DiscountType = model.DiscountType;
            coupon.DiscountValue = model.DiscountValue;
            coupon.MinimumOrderAmount = model.MinimumOrderAmount;
            coupon.MaximumDiscountAmount = model.DiscountType.Equals("Percentage", StringComparison.OrdinalIgnoreCase)
                ? model.MaximumDiscountAmount
                : null;
            coupon.StartDate = model.StartDate;
            coupon.EndDate = model.EndDate;
            coupon.UsageLimit = model.UsageLimit;
            coupon.UsageLimitPerUser = model.UsageLimitPerUser;
            coupon.IsActive = model.IsActive;
            coupon.IsPublic = model.IsPublic;
            coupon.UpdatedAt = DateTime.Now;
            coupon.UpdatedBy = currentUserId; 
            _context.Coupons.Update(coupon);
            await _context.SaveChangesAsync();
            TempData["Success"] = "Đã cập nhật mã giảm giá.";
            return RedirectToAction(nameof(Index));
        }
        public async Task<IActionResult> Details(int id)
        {
            var coupon = await _context.Coupons
                .Include(c => c.Usages) 
                .FirstOrDefaultAsync(c => c.Id == id);

            if (coupon == null)
            {
                return NotFound();
            }
            var viewModel = new CouponViewModel
            {
                Id = coupon.Id,
                Code = coupon.Code,
                Name = coupon.Name,
                Description = coupon.Description,
                DiscountType = coupon.DiscountType,
                DiscountValue = coupon.DiscountValue,
                MinimumOrderAmount = coupon.MinimumOrderAmount,
                MaximumDiscountAmount = coupon.MaximumDiscountAmount,
                StartDate = coupon.StartDate,
                EndDate = coupon.EndDate,
                UsageLimit = coupon.UsageLimit,
                UsageLimitPerUser = coupon.UsageLimitPerUser,
                IsActive = coupon.IsActive,
                IsPublic = coupon.IsPublic,
                UsedCount = coupon.UsedCount,
                CreatedAt = coupon.CreatedAt,
                UpdatedAt = coupon.UpdatedAt
            };
            ViewBag.TotalDiscountAmount = coupon.Usages?.Sum(u => u.DiscountAmount) ?? 0;
            ViewBag.Usages = coupon.Usages?
                .OrderByDescending(u => u.UsedAt)
                .Take(10)
                .ToList();

            return View(viewModel);
        }
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Delete(int id)
        {
            var coupon = await _context.Coupons.FindAsync(id);
            if (coupon == null)
            {
                return NotFound();
            }
            var currentUserId = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
            coupon.IsDeleted = true;
            coupon.IsActive = false;
            coupon.UpdatedAt = DateTime.Now;
            coupon.DeletedBy = currentUserId; 
            _context.Coupons.Update(coupon);
            await _context.SaveChangesAsync();
            TempData["Success"] = "Đã xóa mã giảm giá.";
            return RedirectToAction(nameof(Index));
        }
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ToggleActive(int id)
        {
            var coupon = await _context.Coupons.FindAsync(id);
            if (coupon == null)
            {
                return Json(new { success = false, message = "Không tìm thấy mã giảm giá." });
            }
            var currentUserId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            coupon.IsActive = !coupon.IsActive;
            coupon.UpdatedAt = DateTime.Now;
            coupon.UpdatedBy = currentUserId; 
            _context.Coupons.Update(coupon);
            await _context.SaveChangesAsync();
            return Json(new { success = true, isActive = coupon.IsActive });
        }
        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult GenerateCode()
        {
            const string chars = "ABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789";
            var random = new Random();
            var code = $"CPN{DateTime.Now:MMddHHmm}";
            code += new string(Enumerable.Repeat(chars, 4).Select(s => s[random.Next(s.Length)]).ToArray());
            return Json(new { success = true, code });
        }
        private async Task ValidateCouponViewModel(CouponViewModel model, bool isEdit, Coupon? existingCoupon = null)
        {
            if (model.StartDate >= model.EndDate)
            {
                ModelState.AddModelError(nameof(model.EndDate), "Ngày kết thúc phải lớn hơn ngày bắt đầu.");
            }
            if (model.DiscountType.Equals("Percentage", StringComparison.OrdinalIgnoreCase))
            {
                if (model.DiscountValue > 100)
                {
                    ModelState.AddModelError(nameof(model.DiscountValue), "Giảm theo % không được lớn hơn 100.");
                }
            }
            if (model.DiscountType.Equals("FixedAmount", StringComparison.OrdinalIgnoreCase))
            {
                model.MaximumDiscountAmount = null;
            }
            if (model.UsageLimit.HasValue && model.UsageLimitPerUser.HasValue &&
                model.UsageLimitPerUser.Value > model.UsageLimit.Value)
            {
                ModelState.AddModelError(nameof(model.UsageLimitPerUser), "Số lượt mỗi người dùng không được vượt quá tổng lượt sử dụng.");
            }
            var normalizedCode = model.Code?.Trim().ToUpperInvariant();
            if (!string.IsNullOrWhiteSpace(normalizedCode))
            {
                var query = _context.Coupons.AsNoTracking().Where(c => c.Code == normalizedCode);
                if (isEdit && existingCoupon != null)
                {
                    query = query.Where(c => c.Id != existingCoupon.Id);
                }
                if (await query.AnyAsync())
                {
                    ModelState.AddModelError(nameof(model.Code), "Mã giảm giá đã tồn tại, vui lòng chọn mã khác.");
                }
            }
        }
    }
}

