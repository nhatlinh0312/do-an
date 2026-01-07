using System.ComponentModel.DataAnnotations;

namespace WebApplication1.Models.Entities
{
    public class News : BaseEntity
    {
        [Required, MaxLength(500)]
        public string Title { get; set; } = string.Empty;

        [Required, MaxLength(500)]
        public string Slug { get; set; } = string.Empty;

        [Required]
        public string Content { get; set; } = string.Empty;

        [MaxLength(1000)]
        public string? Summary { get; set; }

        [MaxLength(500)]
        public string? ImageUrl { get; set; }

        [MaxLength(200)]
        public string? CloudinaryPublicId { get; set; }

        public int? CategoryId { get; set; }

        public virtual NewsCategory? Category { get; set; }

        [MaxLength(500)]
        public string? Tags { get; set; }

        public bool IsPublished { get; set; }

        public bool IsFeatured { get; set; }

        public int ViewCount { get; set; }

        [MaxLength(450)]
        public string? AuthorId { get; set; }

        public virtual User? Author { get; set; }

        [MaxLength(500)]
        public string? MetaDescription { get; set; }

        [MaxLength(500)]
        public string? MetaKeywords { get; set; }

        public DateTime? PublishedAt { get; set; }
    }
}




