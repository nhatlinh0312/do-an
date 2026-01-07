using System.ComponentModel.DataAnnotations;

namespace WebApplication1.Models.Entities
{
    public abstract class BaseEntity
    {
        public int Id { get; set; }

        public DateTime CreatedAt { get; set; } = DateTime.Now;

        public DateTime? UpdatedAt { get; set; }

        public bool IsDeleted { get; set; } = false;

        /// <summary>
        /// ID của user (Admin/Staff) đã tạo entity này. Null nếu được tạo tự động hoặc không xác định.
        /// </summary>
        [MaxLength(450)] // Độ dài tối đa của UserId trong Identity
        public string? CreatedBy { get; set; }

        /// <summary>
        /// ID của user (Admin/Staff) đã cập nhật entity này lần cuối. Null nếu chưa được cập nhật.
        /// </summary>
        [MaxLength(450)]
        public string? UpdatedBy { get; set; }

        /// <summary>
        /// ID của user (Admin/Staff) đã xóa entity này. Null nếu chưa bị xóa.
        /// </summary>
        [MaxLength(450)]
        public string? DeletedBy { get; set; }
    }
}