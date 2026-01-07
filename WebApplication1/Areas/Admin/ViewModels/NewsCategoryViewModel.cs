using System.ComponentModel.DataAnnotations;

namespace WebApplication1.Areas.Admin.ViewModels
{
    public class NewsCategoryViewModel
    {
        public int Id { get; set; }

        [Required(ErrorMessage = "Tên danh mục không được để trống")]
        [MaxLength(200, ErrorMessage = "Tên danh mục không được vượt quá 200 ký tự")]
        [Display(Name = "Tên danh mục")]
        public string Name { get; set; } = string.Empty;

        [Required(ErrorMessage = "Slug không được để trống")]
        [MaxLength(200, ErrorMessage = "Slug không được vượt quá 200 ký tự")]
        [Display(Name = "Slug")]
        public string Slug { get; set; } = string.Empty;

        [MaxLength(500, ErrorMessage = "Mô tả không được vượt quá 500 ký tự")]
        [Display(Name = "Mô tả")]
        public string? Description { get; set; }

        [Display(Name = "Thứ tự hiển thị")]
        public int DisplayOrder { get; set; } = 0;

        [Display(Name = "Kích hoạt")]
        public bool IsActive { get; set; } = true;

        public DateTime CreatedAt { get; set; }

        public DateTime? UpdatedAt { get; set; }

        public int NewsCount { get; set; }

        // Audit fields (chỉ Admin mới nhìn thấy)
        public string? CreatedBy { get; set; }
        public string? UpdatedBy { get; set; }
        public string? DeletedBy { get; set; }
        public string? CreatedByName { get; set; }
        public string? UpdatedByName { get; set; }
        public string? DeletedByName { get; set; }
    }

    public class NewsCategoryListViewModel
    {
        public List<NewsCategoryViewModel> Items { get; set; } = new();

        public string? SearchTerm { get; set; }

        public int TotalItems { get; set; }

        public int CurrentPage { get; set; } = 1;

        public int TotalPages { get; set; } = 1;

        public int PageSize { get; set; } = 10;
    }
}

