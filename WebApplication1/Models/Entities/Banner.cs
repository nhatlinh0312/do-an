using System.ComponentModel.DataAnnotations;

namespace WebApplication1.Models.Entities
{
    public class Banner : BaseEntity
    {
        [Required, MaxLength(500)]
        public string ImageUrl { get; set; } = string.Empty;

        public int DisplayOrder { get; set; } = 0;

        public bool IsActive { get; set; } = true;

        [MaxLength(200)]
        public string? CloudinaryPublicId { get; set; }
    }
}
