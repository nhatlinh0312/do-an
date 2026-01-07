using System.ComponentModel.DataAnnotations;

namespace WebApplication1.Areas.Admin.ViewModels
{
    public class CouponViewModel
    {
        public int Id { get; set; }

        [Required(ErrorMessage = "Mã giảm giá không được để trống")]
        [MaxLength(50)]
        [RegularExpression(@"^[A-Z0-9\-]+$", ErrorMessage = "Mã chỉ chứa chữ in hoa, số và dấu gạch ngang")]
        public string Code { get; set; } = string.Empty;

        [Required(ErrorMessage = "Tên mã không được để trống")]
        [MaxLength(200)]
        public string Name { get; set; } = string.Empty;

        [MaxLength(500)]
        public string? Description { get; set; }

        [Required(ErrorMessage = "Vui lòng chọn loại giảm giá")]
        public string DiscountType { get; set; } = "Percentage"; // Percentage | FixedAmount

        [Required(ErrorMessage = "Giá trị giảm không được để trống")]
        [Range(0.01, double.MaxValue, ErrorMessage = "Giá trị giảm phải lớn hơn 0")]
        public decimal DiscountValue { get; set; }

        [Range(0, double.MaxValue, ErrorMessage = "Đơn hàng tối thiểu không hợp lệ")]
        public decimal? MinimumOrderAmount { get; set; }

        [Range(0, double.MaxValue, ErrorMessage = "Giảm tối đa không hợp lệ")]
        public decimal? MaximumDiscountAmount { get; set; }

        [Required(ErrorMessage = "Ngày bắt đầu không được để trống")]
        public DateTime StartDate { get; set; } = DateTime.Now;

        [Required(ErrorMessage = "Ngày kết thúc không được để trống")]
        public DateTime EndDate { get; set; } = DateTime.Now.AddMonths(1);

        [Range(1, int.MaxValue, ErrorMessage = "Lượt sử dụng phải lớn hơn 0")]
        public int? UsageLimit { get; set; }

        [Range(1, int.MaxValue, ErrorMessage = "Số lần mỗi người dùng phải lớn hơn 0")]
        public int? UsageLimitPerUser { get; set; }

        public bool IsActive { get; set; } = true;
        public bool IsPublic { get; set; } = true;

        // Display only
        public int UsedCount { get; set; }

        // Audit fields (chỉ Admin mới nhìn thấy)
        public string? CreatedBy { get; set; }
        public string? UpdatedBy { get; set; }
        public string? DeletedBy { get; set; }
        public string? CreatedByName { get; set; }
        public string? UpdatedByName { get; set; }
        public string? DeletedByName { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime? UpdatedAt { get; set; }
    }

    public class CouponListItemViewModel
    {
        public int Id { get; set; }
        public string Code { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string DiscountType { get; set; } = string.Empty;
        public decimal DiscountValue { get; set; }
        public DateTime StartDate { get; set; }
        public DateTime EndDate { get; set; }
        public int UsedCount { get; set; }
        public int? UsageLimit { get; set; }
        public bool IsActive { get; set; }
        public bool IsExpired { get; set; }
        public bool IsExhausted { get; set; }
        public bool IsPublic { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime? UpdatedAt { get; set; }
        public string? CreatedByName { get; set; }
        public string? UpdatedByName { get; set; }
    }

    public class CouponListViewModel
    {
        public List<CouponListItemViewModel> Items { get; set; } = new();
        public int CurrentPage { get; set; } = 1;
        public int TotalPages { get; set; }
        public int TotalItems { get; set; }
        public string? SearchTerm { get; set; }
        public string? StatusFilter { get; set; }
        public string? TypeFilter { get; set; }
        public string? PublicationFilter { get; set; }
    }
}

