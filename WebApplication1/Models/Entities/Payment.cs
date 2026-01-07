using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace WebApplication1.Models.Entities
{
    public class Payment : BaseEntity
    {
        public int OrderId { get; set; }
        public virtual Order Order { get; set; } = null!;

        [Required, MaxLength(50)]
        public string PaymentMethod { get; set; } = string.Empty;

        [Required, MaxLength(200)]
        public string TransactionId { get; set; } = string.Empty;

        [Column(TypeName = "decimal(18,2)")]
        public decimal Amount { get; set; }

        [Required, MaxLength(50)]
        public string Status { get; set; } = string.Empty;

        [Required, MaxLength(2000)]
        public string GatewayResponse { get; set; } = string.Empty;

        [Required, MaxLength(500)]
        public string FailureReason { get; set; } = string.Empty;

        public DateTime? PaymentDate { get; set; }
    }
}