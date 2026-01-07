namespace WebApplication1.Areas.Admin.ViewModels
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
        public string? Weight { get; set; }
        public string? GripSize { get; set; }
        public string Material { get; set; } = string.Empty;
        /// <summary>
        /// Chuỗi màu sắc dạng "#ff00ff,#a832ff,#ffe680,#000000". Không bắt buộc.
        /// </summary>
        public string? Colors { get; set; }
        public int CategoryId { get; set; }
        public string CategoryName { get; set; } = string.Empty;
        public bool IsActive { get; set; } = true;
        public bool IsFeatured { get; set; } = false;
        public int ViewCount { get; set; } = 0;
        public string? MainImageUrl { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime? UpdatedAt { get; set; }

        // Audit fields (chỉ Admin mới nhìn thấy)
        public string? CreatedBy { get; set; }
        public string? UpdatedBy { get; set; }
        public string? DeletedBy { get; set; }
        public string? CreatedByName { get; set; }
        public string? UpdatedByName { get; set; }
        public string? DeletedByName { get; set; }

        // Image management properties
        public List<ProductImageViewModel> ProductImages { get; set; } = new();
        public List<IFormFile> NewImages { get; set; } = new();
        public List<int> ImagesToDelete { get; set; } = new();

        // Computed properties
        public decimal FinalPrice => DiscountPrice ?? Price;
        //public int DiscountPercent => DiscountPrice.HasValue ? (int)Math.Round((Price - DiscountPrice.Value) / Price * 100) : 0;
        public string CreatedAtFormatted => CreatedAt.ToString("dd/MM/yyyy");
        public string UpdatedAtFormatted => UpdatedAt?.ToString("dd/MM/yyyy HH:mm") ?? "Chưa cập nhật";
        public string StatusDisplay => IsActive ? "Hoạt động" : "Tạm dừng";
        public bool IsFlashSale => IsFeatured; // Using IsFeatured as Flash Sale flag
    }

    public class ProductListViewModel
    {
        public List<ProductViewModel> Products { get; set; } = new();
        public int CurrentPage { get; set; }
        public int TotalPages { get; set; }
        public int TotalCount { get; set; }
        public int PageSize { get; set; } = 10;
    }
}