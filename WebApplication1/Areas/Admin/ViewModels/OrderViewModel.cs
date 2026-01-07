namespace WebApplication1.Areas.Admin.ViewModels
{
    public class OrderViewModel
    {
        public int Id { get; set; }
        public string OrderNumber { get; set; } = string.Empty;
        public string UserId { get; set; } = string.Empty;
        public decimal SubTotal { get; set; }
        public decimal ShippingFee { get; set; }
        public decimal Total { get; set; }
        public string Status { get; set; } = string.Empty;
        public string CustomerName { get; set; } = string.Empty;
        public string CustomerEmail { get; set; } = string.Empty;
        public string CustomerPhone { get; set; } = string.Empty;
        public string ShippingAddress { get; set; } = string.Empty;
        public string Note { get; set; } = string.Empty;
        public DateTime OrderDate { get; set; }

        // Computed properties
        public string StatusBadgeClass => GetStatusBadgeClass();
        public string StatusDisplay => GetStatusDisplay();

        private string GetStatusBadgeClass()
        {
            return Status switch
            {
                "Pending" => "text-bg-warning",
                "Confirmed" => "text-bg-info",
                "Processing" => "text-bg-primary",
                "Shipped" => "text-bg-primary",
                "Delivered" => "text-bg-success",
                "Cancelled" => "text-bg-danger",
                "Returned" => "text-bg-warning",
                "Refunded" => "text-bg-secondary",
                // Giữ tương thích với dữ liệu cũ
                "Success" => "text-bg-success",
                _ => "text-bg-secondary"
            };
        }

        private string GetStatusDisplay()
        {
            return Status switch
            {
                "Pending" => "Chờ Duyệt",
                "Confirmed" => "Đã Xác Nhận",
                "Processing" => "Đang Xử Lý",
                "Shipped" => "Đã Giao Vận",
                "Delivered" => "Đã Giao Hàng",
                "Cancelled" => "Đã Hủy",
                "Returned" => "Đã Hoàn Trả",
                "Refunded" => "Đã Hoàn Tiền",
                // Giữ tương thích với dữ liệu cũ
                "Success" => "Đã Xác Nhận",
                _ => Status
            };
        }
    }

    public class OrderDetailViewModel
    {
        public int Id { get; set; }
        public int OrderId { get; set; }
        public int ProductId { get; set; }
        public string ProductName { get; set; } = string.Empty;
        public decimal UnitPrice { get; set; }
        public int Quantity { get; set; }
        public decimal TotalPrice { get; set; }
    }
}