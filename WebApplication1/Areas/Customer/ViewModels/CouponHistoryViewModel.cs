namespace WebApplication1.Areas.Customer.ViewModels
{
    public class CouponHistoryItemViewModel
    {
        public string Code { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public decimal DiscountAmount { get; set; }
        public decimal OrderTotalBeforeDiscount { get; set; }
        public decimal OrderTotalAfterDiscount { get; set; }
        public DateTime UsedAt { get; set; }
        public string OrderNumber { get; set; } = string.Empty;
    }

    public class CouponHistoryViewModel
    {
        public List<CouponHistoryItemViewModel> Items { get; set; } = new();
        public int CurrentPage { get; set; } = 1;
        public int TotalPages { get; set; }
        public int TotalItems { get; set; }
    }
}

