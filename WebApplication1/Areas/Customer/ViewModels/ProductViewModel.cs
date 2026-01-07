namespace WebApplication1.Areas.Customer.ViewModels
{
    public class ProductImageViewModel
    {
        public int Id { get; set; }
        public string ImageUrl { get; set; } = string.Empty;
        public int DisplayOrder { get; set; }
        public bool IsPrimary { get; set; }
        public string AltText { get; set; } = string.Empty;
        public bool IsDeleted { get; set; } = false;
    }

    public class ProductViewModel
    {
        public int Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public string Slug { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        public decimal Price { get; set; }
        public decimal? DiscountPrice { get; set; }
        public int Stock { get; set; }
        public string Brand { get; set; } = string.Empty;
        public string Weight { get; set; } = string.Empty;
        public string GripSize { get; set; } = string.Empty;
        public string Material { get; set; } = string.Empty;
        public int CategoryId { get; set; }
        public string CategoryName { get; set; } = string.Empty;
        public bool IsActive { get; set; } = true;
        public bool IsFeatured { get; set; } = false;
        public int ViewCount { get; set; } = 0;
        public string? MainImageUrl { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime? UpdatedAt { get; set; }

        public List<ProductImageViewModel> ProductImages { get; set; } = new();
        public List<IFormFile> NewImages { get; set; } = new();
        public List<int> ImagesToDelete { get; set; } = new();

        public decimal FinalPrice => DiscountPrice ?? Price;
        public string CreatedAtFormatted => CreatedAt.ToString("dd/MM/yyyy");
        public string UpdatedAtFormatted => UpdatedAt?.ToString("dd/MM/yyyy HH:mm") ?? "Chưa cập nhật";
        public string StatusDisplay => IsActive ? "Hoạt động" : "Tạm dừng";
        public bool IsFlashSale => IsFeatured;
    }

}