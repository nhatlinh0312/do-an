using System.ComponentModel.DataAnnotations;

namespace WebApplication1.Areas.Admin.ViewModels
{
    public class OrderStatusHistoryItemViewModel
    {
        public int Id { get; set; }
        public int OrderId { get; set; }
        public string OrderNumber { get; set; } = string.Empty;
        public string OldStatus { get; set; } = string.Empty;
        public string NewStatus { get; set; } = string.Empty;
        public string ChangedBy { get; set; } = string.Empty;
        public string ChangedByDisplay { get; set; } = string.Empty;
        public DateTime ChangedAt { get; set; }
        public string? Note { get; set; }
    }

    public class OrderStatusHistoryListViewModel
    {
        public List<OrderStatusHistoryItemViewModel> Histories { get; set; } = new();

        [Display(Name = "Từ khóa")]
        public string Search { get; set; } = string.Empty;

        [Display(Name = "Trạng thái mới")]
        public string Status { get; set; } = string.Empty;

        [Display(Name = "Từ ngày")]
        public string DateFrom { get; set; } = string.Empty;

        [Display(Name = "Đến ngày")]
        public string DateTo { get; set; } = string.Empty;
    }
}

