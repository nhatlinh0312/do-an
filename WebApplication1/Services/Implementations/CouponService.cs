using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using WebApplication1.Data;
using WebApplication1.Models.Entities;
using WebApplication1.Services.Interfaces;
using WebApplication1.Services.Models;

namespace WebApplication1.Services.Implementations
{
    /// <summary>
    /// Service xử lý validate, tính toán và áp dụng mã giảm giá.
    /// </summary>
    public class CouponService : ICouponService
    {
        private readonly ApplicationDbContext _context;
        private readonly ILogger<CouponService> _logger;

        public CouponService(ApplicationDbContext context, ILogger<CouponService> logger)
        {
            _context = context;
            _logger = logger;
        }

        /// <summary>
        /// Validate tính hợp lệ của coupon code.
        /// </summary>
        public async Task<CouponValidationResult> ValidateCouponAsync(string code, string? userId, decimal orderTotal)
        {
            if (string.IsNullOrWhiteSpace(code))
                return CouponValidationResult.Invalid("Vui lòng nhập mã giảm giá.");

            var normalizedCode = code.Trim().ToUpperInvariant();
            var coupon = await _context.Coupons
                .AsNoTracking()
                .FirstOrDefaultAsync(c => c.Code == normalizedCode && c.IsActive);

            if (coupon == null)
                return CouponValidationResult.Invalid("Mã giảm giá không tồn tại hoặc đã bị vô hiệu hoá.");

            var now = DateTime.Now;
            if (now < coupon.StartDate || now > coupon.EndDate)
                return CouponValidationResult.Invalid("Mã giảm giá này không còn hiệu lực.");

            if (coupon.MinimumOrderAmount.HasValue && orderTotal < coupon.MinimumOrderAmount.Value)
                return CouponValidationResult.Invalid($"Đơn hàng cần tối thiểu {coupon.MinimumOrderAmount.Value:N0}đ để áp dụng mã này.");

            if (coupon.UsageLimit.HasValue && coupon.UsedCount >= coupon.UsageLimit.Value)
                return CouponValidationResult.Invalid("Mã giảm giá đã hết lượt sử dụng.");

            if (coupon.UsageLimitPerUser.HasValue && !string.IsNullOrEmpty(userId))
            {
                var userUsageCount = await _context.CouponUsages
                    .CountAsync(cu => cu.CouponId == coupon.Id && cu.UserId == userId);

                if (userUsageCount >= coupon.UsageLimitPerUser.Value)
                    return CouponValidationResult.Invalid("Bạn đã sử dụng hết số lần cho phép của mã giảm giá này.");
            }

            var discountAmount = await CalculateDiscountAsync(coupon, orderTotal);
            
            if (discountAmount <= 0)
                return CouponValidationResult.Invalid("Mã giảm giá không mang lại ưu đãi cho đơn hàng hiện tại.");

            return CouponValidationResult.Success(coupon, discountAmount);
        }

        /// <summary>
        /// Tính toán số tiền được giảm giá (Percentage hoặc Fixed).
        /// </summary>
        public Task<decimal> CalculateDiscountAsync(Coupon coupon, decimal orderTotal)
        {
            decimal discount = 0;

            if (coupon.DiscountType.Equals("Percentage", StringComparison.OrdinalIgnoreCase))
            {
                discount = orderTotal * (coupon.DiscountValue / 100m);
                if (coupon.MaximumDiscountAmount.HasValue)
                {
                    discount = Math.Min(discount, coupon.MaximumDiscountAmount.Value);
                }
            }
            else
            {
                discount = coupon.DiscountValue;
            }

            discount = Math.Min(discount, orderTotal);
            return Task.FromResult(Math.Max(0, discount));
        }

        /// <summary>
        /// Áp dụng coupon vào đơn hàng và ghi nhận lịch sử sử dụng.
        /// </summary>
        public Task ApplyCouponToOrderAsync(Order order, Coupon coupon, decimal discountAmount, string? userId)
        {
            order.CouponId = coupon.Id;
            order.DiscountAmount = discountAmount;
            order.Total = Math.Max(0, order.SubTotal + order.ShippingFee - discountAmount);

            coupon.UsedCount += 1;
            _context.Coupons.Update(coupon);

            var usage = new CouponUsage
            {
                CouponId = coupon.Id,
                UserId = userId,
                OrderId = order.Id,
                DiscountAmount = discountAmount,
                OrderTotalBeforeDiscount = order.SubTotal + order.ShippingFee,
                OrderTotalAfterDiscount = order.Total,
                UsedAt = DateTime.Now
            };

            _context.CouponUsages.Add(usage);
            _logger.LogInformation("Applied coupon {Code} to order {OrderId} with discount {Discount}", coupon.Code, order.Id, discountAmount);
            return Task.CompletedTask;
        }

        /// <summary>
        /// Lấy danh sách các coupon đang khả dụng.
        /// </summary>
        public async Task<List<Coupon>> GetAvailableCouponsAsync()
        {
            var now = DateTime.Now;
            return await _context.Coupons
                .AsNoTracking()
                .Where(c => c.IsActive && c.StartDate <= now && c.EndDate >= now)
                .OrderBy(c => c.EndDate)
                .ToListAsync();
        }
    }
}
