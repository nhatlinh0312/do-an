using System.ComponentModel.DataAnnotations;

namespace WebApplication1.Areas.Admin.ViewModels
{
    public class BannerViewModel
    {
        public int Id { get; set; }
        public string ImageUrl { get; set; } = string.Empty;
        
        [Range(0, 999, ErrorMessage = "Thứ tự hiển thị phải từ 0 đến 999")]
        [Display(Name = "Thứ Tự Hiển Thị")]
        public int DisplayOrder { get; set; } = 0;
        
        public bool IsActive { get; set; } = true;
        public DateTime CreatedAt { get; set; }
        public DateTime? UpdatedAt { get; set; }
        public string? CloudinaryPublicId { get; set; }

        // Audit fields (chỉ Admin mới nhìn thấy)
        public string? CreatedBy { get; set; }
        public string? UpdatedBy { get; set; }
        public string? DeletedBy { get; set; }
        public string? CreatedByName { get; set; }
        public string? UpdatedByName { get; set; }
        public string? DeletedByName { get; set; }

        // For image upload
        public IFormFile? NewImage { get; set; }

        // Computed properties
        public string CreatedAtFormatted => CreatedAt.ToString("dd/MM/yyyy HH:mm");
        public string UpdatedAtFormatted => UpdatedAt?.ToString("dd/MM/yyyy HH:mm") ?? "Chưa cập nhật";
        public string StatusDisplay => IsActive ? "Hoạt động" : "Tạm dừng";
    }

    public class BannerListViewModel
    {
        public List<BannerViewModel> Banners { get; set; } = new();
        public int CurrentPage { get; set; } = 1;
        public int TotalPages { get; set; } = 1;
        public int TotalItems { get; set; }
        public int PageSize { get; set; }
    }
}
