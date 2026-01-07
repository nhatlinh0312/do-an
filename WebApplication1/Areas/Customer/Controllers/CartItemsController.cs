using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using WebApplication1.Data;
using WebApplication1.Helpers;
using WebApplication1.Models.Entities;
using WebApplication1.Services.Interfaces;
using WebApplication1.Services.Models;
using WebApplication1.Areas.Customer.ViewModels;

namespace WebApplication1.Areas.Customer.Controllers
{
    [Area("Customer")]
    public class CartItemsController : Controller
    {
        private readonly ApplicationDbContext _context;
        
        private readonly ILogger<CartItemsController> _logger;
        
        private readonly ICartService _cartService;
        
        private readonly ICouponService _couponService;
        
        private static readonly ConcurrentDictionary<int, SemaphoreSlim> _productLocks = new();

        public CartItemsController(
            ApplicationDbContext context,
            ILogger<CartItemsController> logger,
            ICartService cartService,
            ICouponService couponService)
        {
            _context = context;
            _logger = logger;
            _cartService = cartService;
            _couponService = couponService;
        }

        [AllowAnonymous]
        public async Task<IActionResult> Index()
        {
            var userId = GetUserId();
            var sessionId = _cartService.GetOrCreateCartSessionId();

            if (!string.IsNullOrEmpty(userId))
            {
                await _cartService.MergeCartAsync(userId);
            }

            var cartItems = await QueryCartItems(userId, sessionId)
                .Include(c => c.Product)
                    .ThenInclude(p => p.Images.Where(i => !i.IsDeleted))
                .OrderByDescending(c => c.AddedAt)
                .ToListAsync();

            var alerts = new List<string>();
            var itemStatuses = new Dictionary<int, CartItemStatus>();
            var itemsChanged = false;

            foreach (var cartItem in cartItems.ToList())
            {
                var product = cartItem.Product;
                var status = new CartItemStatus();

                if (product == null || product.IsDeleted || !product.IsActive)
                {
                    _context.CartItems.Remove(cartItem);
                    cartItems.Remove(cartItem);
                    alerts.Add($"Sản phẩm \"{product?.Name ?? $"#{cartItem.ProductId}"}\" không còn kinh doanh nên đã bị gỡ khỏi giỏ hàng.");
                    itemsChanged = true;
                    continue;
                }

                if (product.Stock <= 0)
                {
                    _context.CartItems.Remove(cartItem);
                    cartItems.Remove(cartItem);
                    alerts.Add($"\"{product.Name}\" đã hết hàng và được xoá khỏi giỏ hàng của bạn.");
                    itemsChanged = true;
                    continue;
                }

                var latestUnitPrice = product.DiscountPrice ?? product.Price;
                if (latestUnitPrice > 0 && cartItem.UnitPrice != latestUnitPrice)
                {
                    status.PriceAdjusted = true;
                    status.OriginalUnitPrice = cartItem.UnitPrice;
                    status.WarningMessage = "Giá sản phẩm đã thay đổi, hệ thống đã tự cập nhật.";
                    cartItem.UnitPrice = latestUnitPrice;
                    cartItem.UpdatedAt = DateTime.Now;
                    itemsChanged = true;
                }

                if (cartItem.Quantity > product.Stock)
                {
                    status.StockAdjusted = true;
                    status.WarningMessage = $"Số lượng đã được điều chỉnh xuống {product.Stock} do tồn kho thay đổi.";
                    cartItem.Quantity = product.Stock;
                    cartItem.UpdatedAt = DateTime.Now;
                    itemsChanged = true;
                }

                if (status.PriceAdjusted || status.StockAdjusted)
                {
                    itemStatuses[cartItem.Id] = status;
                }
            }

            if (itemsChanged)
            {
                await _context.SaveChangesAsync();
            }

            var viewModel = new CartViewModel
            {
                Items = cartItems.Select(c =>
                {
                    itemStatuses.TryGetValue(c.Id, out var status);
                    return new CartItemViewModel
                    {
                        CartItemId = c.Id,
                        ProductId = c.ProductId,
                        ProductName = c.Product.Name,
                        ProductSlug = c.Product.Slug,
                        ProductImageUrl = c.Product.Images
                            .OrderBy(i => i.DisplayOrder)
                            .Select(i => i.ImageUrl)
                            .FirstOrDefault() ?? "/img/product/default.jpg",
                        UnitPrice = c.UnitPrice,
                        OriginalUnitPrice = status?.OriginalUnitPrice,
                        Quantity = c.Quantity,
                        MaxStock = c.Product.Stock,
                        PriceAdjusted = status?.PriceAdjusted ?? false,
                        StockAdjusted = status?.StockAdjusted ?? false,
                        WarningMessage = status?.WarningMessage
                    };
                }).ToList()
            };

            viewModel.TotalQuantity = CartCalculationHelper.CalculateTotalQuantityFromViewModels(viewModel.Items);
            viewModel.TotalPrice = CartCalculationHelper.CalculateTotalPriceFromViewModels(viewModel.Items);

            var couponCode = _cartService.GetAppliedCouponCode();
            if (!string.IsNullOrEmpty(couponCode) && viewModel.TotalPrice > 0)
            {
                var validation = await _couponService.ValidateCouponAsync(couponCode, userId, viewModel.TotalPrice);
                if (validation.IsValid && validation.Coupon != null)
                {
                    viewModel.CouponCode = couponCode;
                    viewModel.DiscountAmount = validation.DiscountAmount;
                    viewModel.AppliedCoupon = new AppliedCouponViewModel
                    {
                        Code = validation.Coupon.Code,
                        Name = validation.Coupon.Name,
                        DiscountAmount = validation.DiscountAmount,
                        Description = validation.Coupon.Description
                    };
                }
                else
                {
                    _cartService.ClearAppliedCouponCode();
                    var errorMessage = validation.ErrorMessage ?? "Mã giảm giá không hợp lệ.";
                    viewModel.CouponError = errorMessage;
                    alerts.Add(errorMessage);
                }
            }

            if (alerts.Any())
            {
                ViewBag.CartAlerts = alerts;
            }

            return View(viewModel);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> UpdateQuantity(int cartItemId, int quantity)
        {
            try
            {
                var userId = GetUserId();
                var sessionId = _cartService.GetOrCreateCartSessionId();

                if (!string.IsNullOrEmpty(userId))
                {
                    await _cartService.MergeCartAsync(userId);
                }

                var cartItem = await QueryCartItems(userId, sessionId)
                    .Include(c => c.Product)
                    .FirstOrDefaultAsync(c => c.Id == cartItemId);

                if (cartItem == null)
                {
                    _logger.LogWarning("Cart item {CartItemId} not found", cartItemId);
                    return Json(new { success = false, message = "Không tìm thấy sản phẩm trong giỏ hàng" });
                }

                var product = cartItem.Product;
                if (product == null || !product.IsActive || product.IsDeleted)
                {
                    return Json(new { success = false, message = "Sản phẩm không còn kinh doanh" });
                }

                if (product.Stock <= 0)
                {
                    return Json(new { success = false, message = "Sản phẩm đã tạm hết hàng" });
                }

                if (quantity <= 0)
                {
                    return Json(new { success = false, message = "Số lượng phải lớn hơn 0" });
                }

                if (quantity > product.Stock)
                {
                    return Json(new { success = false, message = $"Số lượng tối đa là {product.Stock}" });
                }

                var productLock = _productLocks.GetOrAdd(product.Id, _ => new SemaphoreSlim(1, 1));
                var priceChanged = false;
                var previousUnitPrice = cartItem.UnitPrice;
                
                await productLock.WaitAsync();
                try
                {
                    cartItem.Quantity = quantity;

                    var latestUnitPrice = product.DiscountPrice ?? product.Price;
                    priceChanged = latestUnitPrice != cartItem.UnitPrice;
                    if (priceChanged)
                    {
                        cartItem.UnitPrice = latestUnitPrice;
                    }

                    cartItem.UpdatedAt = DateTime.Now;
                    _context.Update(cartItem);
                    await _context.SaveChangesAsync();
                }
                finally
                {
                    productLock.Release();
                }

                var totals = await CalculateCartTotalsAsync(userId, sessionId);

                var subTotal = CartCalculationHelper.CalculateItemSubTotal(cartItem.UnitPrice, cartItem.Quantity);
                var cartCount = totals.TotalQuantity;

                _logger.LogInformation("Cart item {CartItemId} quantity updated to {Quantity}", cartItemId, quantity);

                return Json(new
                {
                    success = true,
                    message = priceChanged
                        ? "Giá sản phẩm đã thay đổi, hệ thống đã cập nhật đơn giá mới."
                        : "Đã cập nhật số lượng",
                    subTotal,
                    unitPrice = cartItem.UnitPrice,
                    originalUnitPrice = priceChanged ? previousUnitPrice : (decimal?)null,
                    priceChanged,
                    quantity = cartItem.Quantity,
                    maxStock = product.Stock,
                    totalQuantity = totals.TotalQuantity,
                    totalPrice = totals.TotalPrice,
                    discountAmount = totals.DiscountAmount,
                    grandTotal = totals.GrandTotal,
                    cartCount,
                    couponCode = totals.AppliedCoupon?.Code,
                    appliedCoupon = totals.AppliedCoupon
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Lỗi khi cập nhật số lượng sản phẩm trong giỏ hàng với cartItemId {CartItemId}, quantity {Quantity}", 
                    cartItemId, quantity);
                return Json(new { success = false, message = "Đã xảy ra lỗi khi cập nhật số lượng. Vui lòng thử lại sau." });
            }
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> RemoveItem(int cartItemId)
        {
            var userId = GetUserId();
            var sessionId = _cartService.GetOrCreateCartSessionId();

            if (!string.IsNullOrEmpty(userId))
            {
                await _cartService.MergeCartAsync(userId);
            }

            var cartItem = await QueryCartItems(userId, sessionId)
                .Include(c => c.Product)
                .FirstOrDefaultAsync(c => c.Id == cartItemId);

            if (cartItem == null)
            {
                _logger.LogWarning("Cart item {CartItemId} not found when trying to remove", cartItemId);
                return Json(new { success = false, message = "Không tìm thấy sản phẩm trong giỏ hàng" });
            }

            var productName = cartItem.Product?.Name ?? "Unknown";
            var productId = cartItem.ProductId;
            var quantity = cartItem.Quantity;

            _context.CartItems.Remove(cartItem);
            await _context.SaveChangesAsync();

            var totals = await CalculateCartTotalsAsync(userId, sessionId);
            var cartCount = await QueryCartItems(userId, sessionId).SumAsync(c => (int?)c.Quantity) ?? 0;

            if (totals.TotalQuantity == 0)
            {
                _cartService.ClearSelectedCartItems();
            }

            _logger.LogInformation("Cart item removed - CartItemId: {CartItemId}, ProductId: {ProductId}, ProductName: {ProductName}, Quantity: {Quantity}", 
                cartItemId, productId, productName, quantity);

            return Json(new
            {
                success = true,
                message = "Đã xóa sản phẩm khỏi giỏ hàng",
                totalQuantity = totals.TotalQuantity,
                totalPrice = totals.TotalPrice,
                discountAmount = totals.DiscountAmount,
                grandTotal = totals.GrandTotal,
                cartCount,
                couponCode = totals.AppliedCoupon?.Code,
                appliedCoupon = totals.AppliedCoupon
            });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> BulkDelete(List<int> cartItemIds)
        {
            if (cartItemIds == null || !cartItemIds.Any())
            {
                return Json(new { success = false, message = "Vui lòng chọn ít nhất một sản phẩm." });
            }

            var userId = GetUserId();
            var sessionId = _cartService.GetOrCreateCartSessionId();

            if (!string.IsNullOrEmpty(userId))
            {
                await _cartService.MergeCartAsync(userId);
            }

            var items = await QueryCartItems(userId, sessionId)
                .Include(c => c.Product)
                .Where(c => cartItemIds.Contains(c.Id))
                .ToListAsync();

            if (!items.Any())
            {
                return Json(new { success = false, message = "Không tìm thấy sản phẩm phù hợp với lựa chọn của bạn." });
            }

            _context.CartItems.RemoveRange(items);
            await _context.SaveChangesAsync();

            var totals = await CalculateCartTotalsAsync(userId, sessionId);

            if (totals.TotalQuantity == 0)
            {
                _cartService.ClearSelectedCartItems();
            }

            _logger.LogInformation("Bulk delete {Count} cart items for user {UserId} session {SessionId}",
                items.Count, userId ?? "guest", sessionId);

            return Json(new
            {
                success = true,
                message = $"Đã xoá {items.Count} sản phẩm khỏi giỏ hàng",
                removedIds = items.Select(i => i.Id),
                totalQuantity = totals.TotalQuantity,
                totalPrice = totals.TotalPrice,
                discountAmount = totals.DiscountAmount,
                grandTotal = totals.GrandTotal,
                cartCount = totals.TotalQuantity,
                couponCode = totals.AppliedCoupon?.Code,
                appliedCoupon = totals.AppliedCoupon
            });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> BulkUpdateQuantity(List<int> cartItemIds, int quantity)
        {
            if (cartItemIds == null || !cartItemIds.Any())
            {
                return Json(new { success = false, message = "Vui lòng chọn ít nhất một sản phẩm." });
            }

            if (quantity <= 0)
            {
                return Json(new { success = false, message = "Số lượng phải lớn hơn 0." });
            }

            var userId = GetUserId();
            var sessionId = _cartService.GetOrCreateCartSessionId();

            if (!string.IsNullOrEmpty(userId))
            {
                await _cartService.MergeCartAsync(userId);
            }

            var cartItems = await QueryCartItems(userId, sessionId)
                .Include(c => c.Product)
                .Where(c => cartItemIds.Contains(c.Id))
                .ToListAsync();

            if (!cartItems.Any())
            {
                return Json(new { success = false, message = "Không tìm thấy sản phẩm phù hợp với lựa chọn của bạn." });
            }

            var removedItems = new List<CartItem>();
            var updatedItems = new List<object>();
            var warnings = new List<string>();

            foreach (var cartItem in cartItems)
            {
                if (cartItem.Product == null || cartItem.Product.IsDeleted || !cartItem.Product.IsActive)
                {
                    removedItems.Add(cartItem);
                    warnings.Add($"Sản phẩm \"{cartItem.Product?.Name ?? $"#{cartItem.ProductId}"}\" không còn kinh doanh nên đã bị gỡ khỏi giỏ hàng.");
                    continue;
                }

                var product = cartItem.Product;

                if (product.Stock <= 0)
                {
                    removedItems.Add(cartItem);
                    warnings.Add($"\"{product.Name}\" đã hết hàng và được xoá khỏi giỏ.");
                    continue;
                }

                var productLock = _productLocks.GetOrAdd(product.Id, _ => new SemaphoreSlim(1, 1));
                await productLock.WaitAsync();
                try
                {
                    var targetQuantity = Math.Min(quantity, product.Stock);
                    if (targetQuantity <= 0)
                    {
                        removedItems.Add(cartItem);
                        warnings.Add($"\"{product.Name}\" không còn đủ hàng và đã bị xoá khỏi giỏ.");
                        continue;
                    }

                    var latestUnitPrice = product.DiscountPrice ?? product.Price;
                    if (latestUnitPrice <= 0)
                    {
                        latestUnitPrice = cartItem.UnitPrice;
                    }

                    var priceAdjusted = latestUnitPrice != cartItem.UnitPrice;
                    var originalUnitPrice = priceAdjusted ? cartItem.UnitPrice : (decimal?)null;
                    var stockAdjusted = targetQuantity != quantity;

                    cartItem.Quantity = targetQuantity;
                    if (priceAdjusted)
                    {
                        cartItem.UnitPrice = latestUnitPrice;
                    }
                    cartItem.UpdatedAt = DateTime.Now;

                    updatedItems.Add(new
                    {
                        cartItemId = cartItem.Id,
                        quantity = cartItem.Quantity,
                        maxStock = product.Stock,
                        unitPrice = cartItem.UnitPrice,
                        originalUnitPrice,
                        priceAdjusted,
                        stockAdjusted,
                        subTotal = CartCalculationHelper.CalculateItemSubTotal(cartItem.UnitPrice, cartItem.Quantity),
                        warningMessage = stockAdjusted
                            ? $"Số lượng đã được điều chỉnh xuống {product.Stock} do tồn kho thay đổi."
                            : (priceAdjusted ? "Giá sản phẩm đã thay đổi, hệ thống đã cập nhật đơn giá mới." : null)
                    });
                }
                finally
                {
                    productLock.Release();
                }
            }

            if (removedItems.Any())
            {
                _context.CartItems.RemoveRange(removedItems);
            }

            await _context.SaveChangesAsync();

            var totals = await CalculateCartTotalsAsync(userId, sessionId);

            _logger.LogInformation("Bulk update quantities for {Count} cart items - User {UserId} Session {SessionId}",
                cartItems.Count, userId ?? "guest", sessionId);

            if (totals.TotalQuantity == 0)
            {
                _cartService.ClearSelectedCartItems();
            }

            return Json(new
            {
                success = true,
                message = "Đã cập nhật số lượng cho sản phẩm đã chọn",
                updatedItems,
                removedIds = removedItems.Select(i => i.Id),
                warnings,
                totalQuantity = totals.TotalQuantity,
                totalPrice = totals.TotalPrice,
                discountAmount = totals.DiscountAmount,
                grandTotal = totals.GrandTotal,
                cartCount = totals.TotalQuantity,
                couponCode = totals.AppliedCoupon?.Code,
                appliedCoupon = totals.AppliedCoupon
            });
        }

        [HttpPost]
        [AllowAnonymous]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CalculateSelectionTotals(List<int> cartItemIds)
        {
            try
            {
            if (cartItemIds == null || !cartItemIds.Any())
            {
                return Json(new { success = false, message = "Vui lòng chọn ít nhất một sản phẩm." });
            }

            var userId = GetUserId();
            var sessionId = _cartService.GetOrCreateCartSessionId();

            if (!string.IsNullOrEmpty(userId))
            {
                await _cartService.MergeCartAsync(userId);
            }

            var validIds = await QueryCartItems(userId, sessionId)
                .Where(c => cartItemIds.Contains(c.Id))
                .Select(c => c.Id)
                .ToListAsync();

            if (!validIds.Any())
            {
                return Json(new { success = false, message = "Không tìm thấy sản phẩm phù hợp với lựa chọn của bạn." });
            }

            var totals = await CalculateCartTotalsAsync(userId, sessionId, validIds, invalidateCouponOnFailure: false);

            if (totals.TotalQuantity <= 0)
            {
                return Json(new { success = false, message = "Các sản phẩm đã chọn không khả dụng." });
            }

            var couponCode = _cartService.GetAppliedCouponCode();
            var message = string.Empty;
            if (!string.IsNullOrEmpty(couponCode) && totals.AppliedCoupon == null)
            {
                message = "Mã giảm giá chưa đủ điều kiện cho các sản phẩm đã chọn.";
            }

            return Json(new
            {
                success = true,
                message,
                totalQuantity = totals.TotalQuantity,
                totalPrice = totals.TotalPrice,
                discountAmount = totals.DiscountAmount,
                grandTotal = totals.GrandTotal,
                appliedCoupon = totals.AppliedCoupon
            });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Lỗi khi tính tổng cho sản phẩm đã chọn - CartItemIds: {CartItemIds}, UserId: {UserId}, Exception: {ExceptionMessage}, StackTrace: {StackTrace}",
                    cartItemIds != null ? string.Join(", ", cartItemIds) : "null",
                    GetUserId() ?? "guest",
                    ex.Message,
                    ex.StackTrace);
                return Json(new { success = false, message = "Không thể tính tổng cho sản phẩm đã chọn. Vui lòng thử lại." });
            }
        }

        [HttpPost]
        [AllowAnonymous]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> SaveSelection(List<int> cartItemIds)
        {
            if (cartItemIds == null || !cartItemIds.Any())
            {
                return Json(new { success = false, message = "Vui lòng chọn ít nhất một sản phẩm." });
            }

            var userId = GetUserId();
            var sessionId = _cartService.GetOrCreateCartSessionId();

            if (!string.IsNullOrEmpty(userId))
            {
                await _cartService.MergeCartAsync(userId);
            }

            var validIds = await QueryCartItems(userId, sessionId)
                .Where(c => cartItemIds.Contains(c.Id))
                .Select(c => c.Id)
                .ToListAsync();

            if (!validIds.Any())
            {
                return Json(new { success = false, message = "Các sản phẩm đã chọn không còn trong giỏ hàng." });
            }

            _cartService.SetSelectedCartItems(validIds);

            return Json(new
            {
                success = true,
                redirectUrl = Url.Action("Index", "Checkout", new { area = "Customer" })
            });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ClearCart()
        {
            var userId = GetUserId();
            var sessionId = _cartService.GetOrCreateCartSessionId();

            var cartItems = await QueryCartItems(userId, sessionId).ToListAsync();
            if (!cartItems.Any())
            {
                _cartService.ClearSelectedCartItems();
                return Json(new { success = true, message = "Giỏ hàng của bạn đang trống." });
            }

            var itemCount = cartItems.Count;
            var totalQuantity = CartCalculationHelper.CalculateTotalQuantity(cartItems);

            _context.CartItems.RemoveRange(cartItems);
            await _context.SaveChangesAsync();

            _cartService.ClearAppliedCouponCode();
            _cartService.ClearSelectedCartItems();

            _logger.LogInformation("Cart cleared - UserId: {UserId}, SessionId: {SessionId}, ItemCount: {ItemCount}, TotalQuantity: {TotalQuantity}",
                userId ?? "guest", sessionId, itemCount, totalQuantity);

            return Json(new
            {
                success = true,
                message = "Đã xóa toàn bộ giỏ hàng",
                totalQuantity = 0,
                totalPrice = 0,
                discountAmount = 0,
                grandTotal = 0,
                cartCount = 0,
                appliedCoupon = (AppliedCouponViewModel?)null
            });
        }
        [HttpPost]
        [AllowAnonymous]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> AddToCart(int productId, int quantity = 1)
        {
            if (quantity <= 0)
            {
                return Json(new { success = false, message = "Số lượng phải lớn hơn 0" });
            }

            var userId = GetUserId();
            var sessionId = _cartService.GetOrCreateCartSessionId();

            if (!string.IsNullOrEmpty(userId))
            {
                await _cartService.MergeCartAsync(userId);
            }

            var product = await _context.Products
                .FirstOrDefaultAsync(p => p.Id == productId && p.IsActive && !p.IsDeleted);

            if (product == null)
            {
                return Json(new { success = false, message = "Sản phẩm không tồn tại hoặc không khả dụng" });
            }

            if (product.Stock <= 0)
            {
                return Json(new { success = false, message = "Sản phẩm đã tạm hết hàng" });
            }

            if (quantity > product.Stock)
            {
                return Json(new { success = false, message = $"Chỉ còn {product.Stock} sản phẩm trong kho" });
            }

            var latestUnitPrice = product.DiscountPrice ?? product.Price;
            if (latestUnitPrice <= 0)
            {
                _logger.LogWarning("Product {ProductId} has invalid price when adding to cart", productId);
                return Json(new { success = false, message = "Giá sản phẩm không hợp lệ, vui lòng thử lại sau." });
            }

            var productLock = _productLocks.GetOrAdd(product.Id, _ => new SemaphoreSlim(1, 1));
            var priceChanged = false;
            await productLock.WaitAsync();
            try
            {
                var existingCartItem = await QueryCartItems(userId, sessionId)
                    .FirstOrDefaultAsync(c => c.ProductId == productId);

                if (existingCartItem != null)
                {
                    var newQuantity = existingCartItem.Quantity + quantity;
                    if (newQuantity > product.Stock)
                    {
                        return Json(new { success = false, message = $"Chỉ còn {product.Stock} sản phẩm trong kho" });
                    }

                    existingCartItem.Quantity = newQuantity;
                    if (existingCartItem.UnitPrice != latestUnitPrice)
                    {
                        priceChanged = true;
                        existingCartItem.UnitPrice = latestUnitPrice;
                    }
                    existingCartItem.UpdatedAt = DateTime.Now;
                    _context.Update(existingCartItem);
                }
                else
                {
                    var cartItem = new CartItem
                    {
                        UserId = userId,
                        SessionId = string.IsNullOrEmpty(userId) ? sessionId : null,
                        ProductId = productId,
                        Quantity = quantity,
                        UnitPrice = latestUnitPrice,
                        AddedAt = DateTime.Now
                    };
                    _context.Add(cartItem);
                }

                await _context.SaveChangesAsync();
            }
            finally
            {
                productLock.Release();
            }

            var totals = await CalculateCartTotalsAsync(userId, sessionId);
            var cartCount = await QueryCartItems(userId, sessionId).SumAsync(c => c.Quantity);

            _logger.LogInformation("Product added to cart - ProductId: {ProductId}, Quantity: {Quantity}, UserId: {UserId}, SessionId: {SessionId}", 
                productId, quantity, userId ?? "guest", sessionId);

            return Json(new
            {
                success = true,
                message = priceChanged
                    ? "Đã cập nhật số lượng và đơn giá mới cho sản phẩm trong giỏ."
                    : "Đã thêm sản phẩm vào giỏ hàng thành công!",
                cartCount,
                totalQuantity = totals.TotalQuantity,
                totalPrice = totals.TotalPrice,
                discountAmount = totals.DiscountAmount,
                grandTotal = totals.GrandTotal,
                couponCode = totals.AppliedCoupon?.Code,
                appliedCoupon = totals.AppliedCoupon
            });
        }

        [HttpGet]
        [AllowAnonymous]
        public async Task<IActionResult> GetCartCount()
        {
            var userId = GetUserId();
            var sessionId = _cartService.GetOrCreateCartSessionId();

            var cartCount = await QueryCartItems(userId, sessionId)
                .SumAsync(c => (int?)c.Quantity) ?? 0;

            return Json(new { success = true, cartCount });
        }

        [HttpPost]
        [AllowAnonymous]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ApplyCoupon(string code)
        {
            var userId = GetUserId();
            var sessionId = _cartService.GetOrCreateCartSessionId();

            var cartItems = await QueryCartItems(userId, sessionId).ToListAsync();
            if (!cartItems.Any())
            {
                return Json(new { success = false, message = "Giỏ hàng đang trống, không thể áp dụng mã giảm giá." });
            }

            var totalPrice = CartCalculationHelper.CalculateTotalPrice(cartItems);
            var totalQuantity = CartCalculationHelper.CalculateTotalQuantity(cartItems);

            var validation = await _couponService.ValidateCouponAsync(code, userId, totalPrice);
            if (!validation.IsValid || validation.Coupon == null)
            {
                var currentTotals = await CalculateCartTotalsAsync(userId, sessionId);
                return Json(new
                {
                    success = false,
                    message = validation.ErrorMessage ?? "Mã giảm giá không hợp lệ.",
                    totalQuantity = currentTotals.TotalQuantity,
                    totalPrice = currentTotals.TotalPrice,
                    discountAmount = currentTotals.DiscountAmount,
                    grandTotal = currentTotals.GrandTotal,
                    appliedCoupon = currentTotals.AppliedCoupon
                });
            }

            _cartService.SetAppliedCouponCode(validation.Coupon.Code);
            var totalsAfterApply = await CalculateCartTotalsAsync(userId, sessionId);

            return Json(new
            {
                success = true,
                message = "Áp dụng mã giảm giá thành công.",
                appliedCoupon = new
                {
                    validation.Coupon.Code,
                    validation.Coupon.Name,
                    validation.Coupon.Description,
                    DiscountAmount = validation.DiscountAmount
                },
                totalQuantity = totalsAfterApply.TotalQuantity,
                totalPrice = totalsAfterApply.TotalPrice,
                discountAmount = totalsAfterApply.DiscountAmount,
                grandTotal = totalsAfterApply.GrandTotal
            });
        }

        [HttpPost]
        [AllowAnonymous]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> RemoveCoupon()
        {
            var userId = GetUserId();
            var sessionId = _cartService.GetOrCreateCartSessionId();

            _cartService.ClearAppliedCouponCode();
            
            var totals = await CalculateCartTotalsAsync(userId, sessionId);

            return Json(new
            {
                success = true,
                message = "Đã xoá mã giảm giá.",
                totalQuantity = totals.TotalQuantity,
                totalPrice = totals.TotalPrice,
                discountAmount = 0,
                grandTotal = totals.GrandTotal,
                appliedCoupon = (AppliedCouponViewModel?)null
            });
        }

        private string? GetUserId()
        {
            return User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
        }

        private IQueryable<CartItem> QueryCartItems(string? userId, string sessionId)
        {
            var query = _context.CartItems.Where(c => !c.IsDeleted);

            if (!string.IsNullOrEmpty(userId))
            {
                query = query.Where(c => c.UserId == userId);
            }
            else
            {
                query = query.Where(c => c.SessionId == sessionId);
            }

            return query;
        }

        private async Task<CartTotalsResult> CalculateCartTotalsAsync(string? userId, string sessionId, IEnumerable<int>? cartItemFilter = null, bool invalidateCouponOnFailure = true)
        {
            try
        {
            var filterList = cartItemFilter?.Distinct().ToList();

            var query = QueryCartItems(userId, sessionId);
            if (filterList != null && filterList.Count > 0)
            {
                query = query.Where(c => filterList.Contains(c.Id));
            }

                var cartItems = await query
                    .Include(c => c.Product)
                    .ToListAsync();

                cartItems = cartItems.Where(c => c.Product != null && !c.Product.IsDeleted && c.Product.IsActive).ToList();

            var totalQuantity = CartCalculationHelper.CalculateTotalQuantity(cartItems);
            var totalPrice = CartCalculationHelper.CalculateTotalPrice(cartItems);
            var discountAmount = 0m;
            AppliedCouponViewModel? appliedCoupon = null;

            var couponCode = _cartService.GetAppliedCouponCode();
            if (!string.IsNullOrEmpty(couponCode) && totalPrice > 0)
                {
                    try
            {
                var validation = await _couponService.ValidateCouponAsync(couponCode, userId, totalPrice);
                if (validation.IsValid && validation.Coupon != null)
                {
                    discountAmount = validation.DiscountAmount;
                    appliedCoupon = new AppliedCouponViewModel
                    {
                        Code = validation.Coupon.Code,
                        Name = validation.Coupon.Name,
                        DiscountAmount = validation.DiscountAmount,
                        Description = validation.Coupon.Description
                    };
                }
                else if (invalidateCouponOnFailure)
                {
                    _cartService.ClearAppliedCouponCode();
                        }
                    }
                    catch (Exception couponEx)
                    {
                        _logger.LogWarning(couponEx, "Lỗi khi validate coupon - CouponCode: {CouponCode}, UserId: {UserId}, TotalPrice: {TotalPrice}",
                            couponCode, userId ?? "guest", totalPrice);
                        if (invalidateCouponOnFailure)
                        {
                            _cartService.ClearAppliedCouponCode();
                        }
                }
            }

            var grandTotal = Math.Max(0, totalPrice - discountAmount);

            return new CartTotalsResult
            {
                TotalPrice = totalPrice,
                TotalQuantity = totalQuantity,
                DiscountAmount = discountAmount,
                GrandTotal = grandTotal,
                AppliedCoupon = appliedCoupon
            };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Lỗi trong CalculateCartTotalsAsync - UserId: {UserId}, SessionId: {SessionId}, CartItemFilter: {CartItemFilter}, Exception: {ExceptionMessage}",
                    userId ?? "guest", sessionId, cartItemFilter != null ? string.Join(", ", cartItemFilter) : "null", ex.Message);
                return new CartTotalsResult
                {
                    TotalPrice = 0,
                    TotalQuantity = 0,
                    DiscountAmount = 0,
                    GrandTotal = 0,
                    AppliedCoupon = null
                };
            }
        }

        private sealed class CartTotalsResult
        {
            public decimal TotalPrice { get; set; }
            public int TotalQuantity { get; set; }
            public decimal DiscountAmount { get; set; }
            public decimal GrandTotal { get; set; }
            public AppliedCouponViewModel? AppliedCoupon { get; set; }
        }

        private sealed class CartItemStatus
        {
            public bool PriceAdjusted { get; set; }
            public bool StockAdjusted { get; set; }
            public decimal? OriginalUnitPrice { get; set; }
            public string? WarningMessage { get; set; }
        }
    }
}
