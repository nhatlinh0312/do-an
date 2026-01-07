using System.ComponentModel.DataAnnotations;

namespace WebApplication1.Models.Entities
{
    public class NewsCategory : BaseEntity
    {
        [Required, MaxLength(200)]
        public string Name { get; set; } = string.Empty;

        [Required, MaxLength(200)]
        public string Slug { get; set; } = string.Empty;

        [MaxLength(500)]
        public string? Description { get; set; }

        [MaxLength(500)]
        public string? ImageUrl { get; set; }

        [MaxLength(200)]
        public string? CloudinaryPublicId { get; set; }

        public int DisplayOrder { get; set; } = 0;

        public bool IsActive { get; set; } = true;

        // Navigation property
        public virtual ICollection<News> News { get; set; } = new List<News>();
    }
}

