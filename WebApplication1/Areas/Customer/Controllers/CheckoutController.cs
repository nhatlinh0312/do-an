using System.Linq;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using WebApplication1.Constants;
using WebApplication1.Data;
using WebApplication1.Helpers;
using WebApplication1.Models.Entities;
using WebApplication1.Services.Caching;
using WebApplication1.Services.Interfaces;
using WebApplication1.Areas.Customer.ViewModels;

namespace WebApplication1.Areas.Customer.Controllers
{
    [Area("Customer")]
    [Authorize]
    public class CheckoutController : Controller
    {
        private readonly ApplicationDbContext _context;
        
        private readonly ILogger<CheckoutController> _logger;
        
        private readonly ICacheService _cache;
        
        private readonly ICartService _cartService;
        
        private readonly ICouponService _couponService;

        public CheckoutController(
            ApplicationDbContext context,
            ILogger<CheckoutController> logger,
            ICacheService cache,
            ICartService cartService,
            ICouponService couponService)
        {
            _context = context;
            _logger = logger;
            _cache = cache;
            _cartService = cartService;
            _couponService = couponService;
        }

        public async Task<IActionResult> Index()
        {
            var userId = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
            if (string.IsNullOrEmpty(userId))
            {
                return RedirectToPage("/Account/Login", new { area = "Identity" });
            }

            await _cartService.MergeCartAsync(userId);

            var cartItems = await _context.CartItems
                .Include(c => c.Product)
                .ThenInclude(p => p.Images.Where(i => !i.IsDeleted))
                .Where(c => c.UserId == userId && !c.IsDeleted)
                .ToListAsync();

            var selectedCartItemIds = _cartService.GetSelectedCartItems();
            if (!selectedCartItemIds.Any())
            {
                TempData["ErrorMessage"] = "Vui lòng quay lại giỏ hàng và chọn sản phẩm muốn thanh toán.";
                return RedirectToAction("Index", "CartItems");
            }

            cartItems = cartItems
                .Where(c => selectedCartItemIds.Contains(c.Id))
                .ToList();

            if (!cartItems.Any())
            {
                _cartService.ClearSelectedCartItems();
                TempData["ErrorMessage"] = "Các sản phẩm đã chọn không còn trong giỏ hàng.";
                return RedirectToAction("Index", "CartItems");
            }

            var user = await _context.Users.FindAsync(userId);

            var viewModel = new CheckoutViewModel
            {
                CustomerName = user?.FullName ?? string.Empty,
                CustomerEmail = user?.Email ?? string.Empty,
                CustomerPhone = user?.PhoneNumber ?? string.Empty,
                SelectedCartItemIds = cartItems.Select(c => c.Id).ToList(),
                CartItems = cartItems.Select(c => new CartItemViewModel
                {
                    CartItemId = c.Id,
                    ProductId = c.ProductId,
                    ProductName = c.Product.Name,
                    ProductSlug = c.Product.Slug,
                    ProductImageUrl = c.Product.Images != null && c.Product.Images.Any()
                        ? c.Product.Images
                            .OrderBy(i => i.DisplayOrder)
                            .Select(i => i.ImageUrl)
                            .FirstOrDefault() ?? "/img/product/default.jpg"
                        : "/img/product/default.jpg",
                    UnitPrice = c.UnitPrice,
                    Quantity = c.Quantity,
                    MaxStock = c.Product.Stock
                }).ToList()
            };

            viewModel.SubTotal = CartCalculationHelper.CalculateTotalPriceFromViewModels(viewModel.CartItems);
            
            var couponCode = _cartService.GetAppliedCouponCode();
            if (!string.IsNullOrEmpty(couponCode))
            {
                var validation = await _couponService.ValidateCouponAsync(couponCode, userId, viewModel.SubTotal);
                if (validation.IsValid && validation.Coupon != null)
                {
                    viewModel.CouponCode = couponCode;
                    viewModel.Discount = validation.DiscountAmount;
                    ViewBag.AppliedCouponName = validation.Coupon.Name;
                    ViewBag.AppliedCouponDescription = validation.Coupon.Description;
                }
                else
                {
                    _cartService.ClearAppliedCouponCode();
                    ViewBag.CouponError = validation.ErrorMessage;
                }
            }

            viewModel.Total = CartCalculationHelper.CalculateOrderTotal(viewModel.SubTotal, viewModel.ShippingFee, viewModel.Discount);

            return View(viewModel);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> PlaceOrder(CheckoutViewModel model)
        {
            var userId = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
            
            _logger.LogInformation("PlaceOrder action called - UserId: {UserId}, PaymentMethod: {PaymentMethod}, CustomerName: {CustomerName}", 
                userId, model.PaymentMethod, model.CustomerName);
            if (string.IsNullOrEmpty(userId))
            {
                _logger.LogWarning("User not authenticated");
                TempData["ErrorMessage"] = "Phiên đăng nhập đã hết hạn";
                return RedirectToPage("/Account/Login", new { area = "Identity" });
            }

            await _cartService.MergeCartAsync(userId);

            if (!ModelState.IsValid)
            {
                _logger.LogWarning("Model validation failed");
                foreach (var error in ModelState.Values.SelectMany(v => v.Errors))
                {
                    _logger.LogWarning($"Validation error: {error.ErrorMessage}");
                }
                
                var (isValidPhone, phoneError) = InputValidationHelper.ValidateVietnamesePhoneNumber(model.CustomerPhone);
                if (!isValidPhone)
                {
                    ModelState.AddModelError(nameof(model.CustomerPhone), phoneError ?? "Số điện thoại không hợp lệ");
                }

                var (isValidEmail, emailError) = InputValidationHelper.ValidateEmail(model.CustomerEmail);
                if (!isValidEmail && !ModelState.ContainsKey(nameof(model.CustomerEmail)))
                {
                    ModelState.AddModelError(nameof(model.CustomerEmail), emailError ?? "Email không hợp lệ");
                }

                var (isValidAddress, addressError) = InputValidationHelper.ValidateAddress(model.AddressDetail);
                if (!isValidAddress)
                {
                    ModelState.AddModelError(nameof(model.AddressDetail), addressError ?? "Địa chỉ không hợp lệ");
                }

                var (isValidName, nameError) = InputValidationHelper.ValidateName(model.CustomerName);
                if (!isValidName)
                {
                    ModelState.AddModelError(nameof(model.CustomerName), nameError ?? "Tên không hợp lệ");
                }

                var userCartItems = await _context.CartItems
                    .Include(c => c.Product)
                    .ThenInclude(p => p.Images.Where(i => !i.IsDeleted))
                    .Where(c => c.UserId == userId && !c.IsDeleted)
                    .ToListAsync();

                model.CartItems = userCartItems.Select(c => new CartItemViewModel
                {
                    CartItemId = c.Id,
                    ProductId = c.ProductId,
                    ProductName = c.Product.Name,
                    ProductSlug = c.Product.Slug,
                    ProductImageUrl = c.Product.Images != null && c.Product.Images.Any()
                        ? c.Product.Images
                            .OrderBy(i => i.DisplayOrder)
                            .Select(i => i.ImageUrl)
                            .FirstOrDefault() ?? "/img/product/default.jpg"
                        : "/img/product/default.jpg",
                    UnitPrice = c.UnitPrice,
                    Quantity = c.Quantity,
                    MaxStock = c.Product.Stock
                }).ToList();

                model.SubTotal = CartCalculationHelper.CalculateTotalPriceFromViewModels(model.CartItems);
                var couponCodeOnValidation = _cartService.GetAppliedCouponCode();
                if (!string.IsNullOrEmpty(couponCodeOnValidation))
                {
                    var validation = await _couponService.ValidateCouponAsync(couponCodeOnValidation, userId, model.SubTotal);
                    if (validation.IsValid && validation.Coupon != null)
                    {
                        model.CouponCode = couponCodeOnValidation;
                        model.Discount = validation.DiscountAmount;
                        ViewBag.AppliedCouponName = validation.Coupon.Name;
                        ViewBag.AppliedCouponDescription = validation.Coupon.Description;
                    }
                    else
                    {
                        _cartService.ClearAppliedCouponCode();
                        ViewBag.CouponError = validation.ErrorMessage;
                        model.Discount = 0;
                    }
                }
                model.Total = CartCalculationHelper.CalculateOrderTotal(model.SubTotal, model.ShippingFee, model.Discount);

                return View("Index", model);
            }

            var cartItems = await _context.CartItems
                .Include(c => c.Product)
                    .ThenInclude(p => p.Images.Where(i => !i.IsDeleted))
                .Where(c => c.UserId == userId && !c.IsDeleted)
                .ToListAsync();

            var selectedCartItemIds = _cartService.GetSelectedCartItems();
            if (!selectedCartItemIds.Any())
            {
                TempData["ErrorMessage"] = "Vui lòng quay lại giỏ hàng và chọn sản phẩm muốn thanh toán.";
                return RedirectToAction("Index", "CartItems");
            }

            cartItems = cartItems
                .Where(c => selectedCartItemIds.Contains(c.Id))
                .ToList();

            if (!cartItems.Any())
            {
                _cartService.ClearSelectedCartItems();
                TempData["ErrorMessage"] = "Các sản phẩm đã chọn không còn tồn tại.";
                return RedirectToAction("Index", "CartItems");
            }

            var removedMessages = new List<string>();
            foreach (var item in cartItems.ToList())
            {
                var product = item.Product;
                
                if (product == null || product.IsDeleted || !product.IsActive || product.Stock <= 0)
                {
                    removedMessages.Add($"\"{product?.Name ?? $"#{item.ProductId}"}\" không còn kinh doanh hoặc đã hết hàng, đã gỡ khỏi đơn.");
                    _context.CartItems.Remove(item);
                    cartItems.Remove(item);
                    continue;
                }

                var latestPrice = product.DiscountPrice ?? product.Price;
                if (latestPrice <= 0)
                {
                    removedMessages.Add($"\"{product.Name}\" có giá không hợp lệ, đã gỡ khỏi đơn.");
                    _context.CartItems.Remove(item);
                    cartItems.Remove(item);
                    continue;
                }

                item.UnitPrice = latestPrice;

                if (item.Quantity > product.Stock)
                {
                    removedMessages.Add($"\"{product.Name}\" chỉ còn {product.Stock} sản phẩm; số lượng đã được điều chỉnh.");
                    item.Quantity = product.Stock;
                }
            }

            if (!cartItems.Any())
            {
                await _context.SaveChangesAsync();
                _cartService.ClearSelectedCartItems();
                TempData["ErrorMessage"] = "Các sản phẩm đã hết hàng hoặc không còn kinh doanh.";
                return RedirectToAction("Index", "CartItems");
            }

            await _context.SaveChangesAsync();
            if (removedMessages.Any())
            {
                TempData["InfoMessage"] = string.Join(" ", removedMessages);
            }

            var subTotal = CartCalculationHelper.CalculateTotalPrice(cartItems);
            var shippingFee = 0m;
            var discount = 0m;
            Coupon? appliedCoupon = null;

            var couponCode = _cartService.GetAppliedCouponCode();
            if (!string.IsNullOrEmpty(couponCode))
            {
                var validation = await _couponService.ValidateCouponAsync(couponCode, userId, subTotal);
                if (validation.IsValid && validation.Coupon != null)
                {
                    discount = validation.DiscountAmount;
                    appliedCoupon = validation.Coupon;
                }
                else
                {
                    _cartService.ClearAppliedCouponCode();
                }
            }

            var total = CartCalculationHelper.CalculateOrderTotal(subTotal, shippingFee, discount);

            var strategy = _context.Database.CreateExecutionStrategy();

            var result = await strategy.ExecuteAsync(async () =>
            {
                using var transaction = await _context.Database.BeginTransactionAsync();
                try
                {
                    var orderNumber = $"ORD{DateTime.Now:yyyyMMddHHmmss}";

                    var order = new Order
                    {
                        OrderNumber = orderNumber,
                        UserId = userId,
                        SubTotal = subTotal,
                        ShippingFee = shippingFee,
                        Total = total,
                        DiscountAmount = discount,
                        Status = AppConstants.OrderStatus.Pending,
                        CustomerName = model.CustomerName,
                        CustomerEmail = model.CustomerEmail,
                        CustomerPhone = model.CustomerPhone,
                        ShippingAddress = model.AddressDetail,
                        Note = model.Note ?? string.Empty,
                        OrderDate = DateTime.Now,
                        CreatedAt = DateTime.Now
                    };

                    _context.Orders.Add(order);
                    await _context.SaveChangesAsync();

                    foreach (var cartItem in cartItems)
                    {
                        var orderDetail = new OrderDetail
                        {
                            OrderId = order.Id,
                            ProductId = cartItem.ProductId,
                            ProductName = cartItem.Product.Name,
                            ProductImage = cartItem.Product.Images != null && cartItem.Product.Images.Any()
                                ? cartItem.Product.Images
                                    .OrderBy(i => i.DisplayOrder)
                                    .Select(i => i.ImageUrl)
                                    .FirstOrDefault() ?? "/img/product/default.jpg"
                                : "/img/product/default.jpg",
                            UnitPrice = cartItem.UnitPrice,
                            Quantity = cartItem.Quantity,
                            Discount = 0,
                            Total = CartCalculationHelper.CalculateItemSubTotal(cartItem.UnitPrice, cartItem.Quantity)
                        };

                        _context.OrderDetails.Add(orderDetail);

                        if (model.PaymentMethod == AppConstants.PaymentMethod.COD)
                        {
                            cartItem.Product.Stock -= cartItem.Quantity;
                            _context.Products.Update(cartItem.Product);
                        }
                    }

                    var payment = new Payment
                    {
                        OrderId = order.Id,
                        PaymentMethod = model.PaymentMethod,
                        Amount = total,
                        Status = AppConstants.PaymentStatus.Pending,
                        TransactionId = string.Empty,
                        FailureReason = string.Empty,
                        GatewayResponse = string.Empty,
                        PaymentDate = null,
                        CreatedAt = DateTime.Now
                    };

                    _context.Payments.Add(payment);

                    if (model.PaymentMethod == AppConstants.PaymentMethod.COD)
                    {
                        _context.CartItems.RemoveRange(cartItems);
                    }

                    if (appliedCoupon != null)
                    {
                        await _couponService.ApplyCouponToOrderAsync(order, appliedCoupon, discount, userId);
                        _cartService.ClearAppliedCouponCode();
                    }

                    await _context.SaveChangesAsync();
                    await transaction.CommitAsync();

                    _cache.RemoveByPrefix("Dashboard_");

                    _logger.LogInformation("Order created successfully - OrderId: {OrderId}, OrderNumber: {OrderNumber}, UserId: {UserId}, Total: {Total}, PaymentMethod: {PaymentMethod}, ItemCount: {ItemCount}", 
                        order.Id, orderNumber, userId, total, model.PaymentMethod, cartItems.Count);

                    if (model.PaymentMethod == AppConstants.PaymentMethod.COD)
                    {
                        _cartService.ClearSelectedCartItems();
                        TempData["SuccessMessage"] = "Đặt hàng thành công!";
                        return RedirectToAction("OrderSuccess", new { orderId = order.Id });
                    }
                    else if (model.PaymentMethod == AppConstants.PaymentMethod.MOMO)
                    {
                        _cartService.ClearSelectedCartItems();
                        return RedirectToAction("CreatePaymentUrl", "Momo", new { area = "Customer", orderId = order.Id });
                    }
                    else
                    {
                        TempData["ErrorMessage"] = "Phương thức thanh toán không hợp lệ";
                        return RedirectToAction("Index");
                    }
                }
                catch (Exception ex)
                {
                    await transaction.RollbackAsync();
                    _logger.LogError(ex, "Error creating order - UserId: {UserId}, PaymentMethod: {PaymentMethod}, CartItemCount: {CartItemCount}", 
                        userId, model.PaymentMethod, cartItems.Count);
                    TempData["ErrorMessage"] = "Có lỗi xảy ra khi đặt hàng. Vui lòng thử lại." + ex.ToString();
                    return RedirectToAction("Index");
                }
            });

            return result;
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ApplyCoupon(string code)
        {
            var userId = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
            if (string.IsNullOrEmpty(userId))
            {
                return Json(new { success = false, requireLogin = true, message = "Vui lòng đăng nhập để áp dụng mã giảm giá." });
            }

            var cartItems = await _context.CartItems
                .Include(c => c.Product)
                .Where(c => c.UserId == userId && !c.IsDeleted)
                .ToListAsync();

            if (!cartItems.Any())
            {
                return Json(new { success = false, message = "Giỏ hàng của bạn đang trống." });
            }

            var subTotal = CartCalculationHelper.CalculateTotalPrice(cartItems);
            
            var validation = await _couponService.ValidateCouponAsync(code, userId, subTotal);
            if (!validation.IsValid || validation.Coupon == null)
            {
                _cartService.ClearAppliedCouponCode();
                var summaryInvalid = await BuildCheckoutSummaryAsync(userId);
                return Json(new
                {
                    success = false,
                    message = validation.ErrorMessage ?? "Mã giảm giá không hợp lệ.",
                    subTotal = summaryInvalid.SubTotal,
                    discount = summaryInvalid.Discount,
                    total = summaryInvalid.Total,
                    appliedCoupon = summaryInvalid.AppliedCoupon
                });
            }

            _cartService.SetAppliedCouponCode(validation.Coupon.Code);
            
            var summary = await BuildCheckoutSummaryAsync(userId);

            return Json(new
            {
                success = true,
                message = "Áp dụng mã giảm giá thành công.",
                subTotal = summary.SubTotal,
                discount = summary.Discount,
                total = summary.Total,
                appliedCoupon = summary.AppliedCoupon
            });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> RemoveCoupon()
        {
            var userId = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
            if (string.IsNullOrEmpty(userId))
            {
                return Json(new { success = false, requireLogin = true, message = "Vui lòng đăng nhập để tiếp tục." });
            }

            _cartService.ClearAppliedCouponCode();
            
            var summary = await BuildCheckoutSummaryAsync(userId);

            return Json(new
            {
                success = true,
                message = "Đã xoá mã giảm giá.",
                subTotal = summary.SubTotal,
                discount = summary.Discount,
                total = summary.Total,
                appliedCoupon = summary.AppliedCoupon
            });
        }

        public async Task<IActionResult> OrderSuccess(int orderId)
        {
            var userId = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;

            var order = await _context.Orders
                .Include(o => o.OrderDetails)
                .Include(o => o.Payments)
                .FirstOrDefaultAsync(o => o.Id == orderId && o.UserId == userId && !o.IsDeleted);

            if (order == null)
            {
                return NotFound();
            }

            var payment = order.Payments?.FirstOrDefault(p =>
                p.PaymentMethod == AppConstants.PaymentMethod.COD &&
                (p.Status == AppConstants.PaymentStatus.Pending || string.IsNullOrEmpty(p.TransactionId)));

            if (payment == null)
            {
                payment = new Payment
                {
                    OrderId = orderId,
                    PaymentMethod = AppConstants.PaymentMethod.COD,
                    Amount = order.Total,
                    Status = AppConstants.PaymentStatus.Pending,
                    CreatedAt = DateTime.Now
                };
                _context.Payments.Add(payment);
            }

            order.Status = AppConstants.OrderStatus.Success;
            payment.Status = AppConstants.PaymentStatus.Success;

            await _context.SaveChangesAsync();
            ViewBag.Order = order;
            return View();
        }

        private async Task<CheckoutSummaryResult> BuildCheckoutSummaryAsync(string userId)
        {
            var selectedIds = _cartService.GetSelectedCartItems();
            if (!selectedIds.Any())
            {
                return new CheckoutSummaryResult();
            }

            var cartItems = await _context.CartItems
                .Include(c => c.Product)
                .Where(c => c.UserId == userId && !c.IsDeleted && selectedIds.Contains(c.Id))
                .ToListAsync();

            foreach (var item in cartItems.ToList())
            {
                var product = item.Product;
                
                if (product == null || product.IsDeleted || !product.IsActive || product.Stock <= 0)
                {
                    _context.CartItems.Remove(item);
                    cartItems.Remove(item);
                    continue;
                }

                var latestPrice = product.DiscountPrice ?? product.Price;
                if (latestPrice <= 0)
                {
                    _context.CartItems.Remove(item);
                    cartItems.Remove(item);
                    continue;
                }

                item.UnitPrice = latestPrice;
                item.Quantity = Math.Min(item.Quantity, product.Stock);
            }

            await _context.SaveChangesAsync();

            var summary = new CheckoutSummaryResult
            {
                SubTotal = CartCalculationHelper.CalculateTotalPrice(cartItems),
                Discount = 0m,
                Total = 0m
            };

            if (!cartItems.Any())
            {
                return summary;
            }

            var couponCode = _cartService.GetAppliedCouponCode();
            if (!string.IsNullOrEmpty(couponCode) && summary.SubTotal > 0)
            {
                var validation = await _couponService.ValidateCouponAsync(couponCode, userId, summary.SubTotal);
                if (validation.IsValid && validation.Coupon != null)
                {
                    summary.Discount = validation.DiscountAmount;
                    summary.AppliedCoupon = new AppliedCouponViewModel
                    {
                        Code = validation.Coupon.Code,
                        Name = validation.Coupon.Name,
                        Description = validation.Coupon.Description,
                        DiscountAmount = validation.DiscountAmount
                    };
                }
                else
                {
                    _cartService.ClearAppliedCouponCode();
                }
            }

            summary.Total = CartCalculationHelper.CalculateOrderTotal(summary.SubTotal, 0, summary.Discount);
            return summary;
        }

        private sealed class CheckoutSummaryResult
        {
            public decimal SubTotal { get; set; }
            public decimal Discount { get; set; }
            public decimal Total { get; set; }
            public AppliedCouponViewModel? AppliedCoupon { get; set; }
        }
    }
}
