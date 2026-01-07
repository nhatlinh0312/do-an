using System;

namespace WebApplication1.Areas.Customer.ViewModels
{
    public class CartViewModel
    {
        public List<CartItemViewModel> Items { get; set; } = new List<CartItemViewModel>();
        public decimal TotalPrice { get; set; }
        public int TotalQuantity { get; set; }
        public decimal DiscountAmount { get; set; }
        public decimal GrandTotal => Math.Max(0, TotalPrice - DiscountAmount);
        public string? CouponCode { get; set; }
        public AppliedCouponViewModel? AppliedCoupon { get; set; }
        public string? CouponError { get; set; }
    }

    public class CartItemViewModel
    {
        public int CartItemId { get; set; }
        public int ProductId { get; set; }
        public string ProductName { get; set; } = string.Empty;
        public string ProductSlug { get; set; } = string.Empty;
        public string ProductImageUrl { get; set; } = string.Empty;
        public decimal UnitPrice { get; set; }
        public decimal? OriginalUnitPrice { get; set; }
        public int Quantity { get; set; }
        public decimal SubTotal => UnitPrice * Quantity;
        public int MaxStock { get; set; }
        public bool PriceAdjusted { get; set; }
        public bool StockAdjusted { get; set; }
        public bool IsOutOfStock { get; set; }
        public string? WarningMessage { get; set; }
    }

    public class AppliedCouponViewModel
    {
        public string Code { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public decimal DiscountAmount { get; set; }
        public string? Description { get; set; }
    }
}

