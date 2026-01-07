using System.ComponentModel.DataAnnotations;

namespace WebApplication1.Models.Entities
{
    public class OrderStatusHistory
    {
        public int Id { get; set; }

        [Required]
        public int OrderId { get; set; }

        [Required, MaxLength(50)]
        public string OldStatus { get; set; } = string.Empty;

        [Required, MaxLength(50)]
        public string NewStatus { get; set; } = string.Empty;

        [Required, MaxLength(200)]
        public string ChangedBy { get; set; } = string.Empty;

        public DateTime ChangedAt { get; set; } = DateTime.UtcNow;

        [MaxLength(500)]
        public string? Note { get; set; }

        public virtual Order Order { get; set; } = null!;
    }
}

