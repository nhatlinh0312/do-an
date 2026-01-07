using System.ComponentModel.DataAnnotations;

namespace WebApplication1.Areas.Admin.ViewModels.Trash
{
    /// <summary>
    /// ViewModel đại diện cho từng bản ghi đang nằm trong thùng rác.
    /// </summary>
    public class TrashItemViewModel
    {
        [Required]
        [MaxLength(100)]
        public string Id { get; set; } = string.Empty;

        [Required]
        public string EntityType { get; set; } = TrashEntityTypes.Banner;

        [Required]
        [MaxLength(500)]
        public string Name { get; set; } = string.Empty;

        public DateTime DeletedAt { get; set; }

        public string? ExtraInfo { get; set; }

        public string? ThumbnailUrl { get; set; }

        public string? StatusBadge { get; set; }

        public string? StatusBadgeClass { get; set; }

        /// <summary>
        /// Tên người đã thực hiện thao tác xóa (Admin/Staff). Chỉ hiển thị cho Admin.
        /// </summary>
        public string? DeletedByName { get; set; }
    }
}

