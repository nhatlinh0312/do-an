using System.ComponentModel.DataAnnotations.Schema;

namespace WebApplication1.Models.Entities
{
    /// <summary>
    /// Entity ghi nhận lịch sử sử dụng mã giảm giá
    /// </summary>
    public class CouponUsage : BaseEntity
    {
        public int CouponId { get; set; }
        public virtual Coupon Coupon { get; set; } = null!;

        public string? UserId { get; set; }
        public virtual User? User { get; set; }

        public int OrderId { get; set; }
        public virtual Order Order { get; set; } = null!;

        [Column(TypeName = "decimal(18,2)")]
        public decimal DiscountAmount { get; set; }

        [Column(TypeName = "decimal(18,2)")]
        public decimal OrderTotalBeforeDiscount { get; set; }

        [Column(TypeName = "decimal(18,2)")]
        public decimal OrderTotalAfterDiscount { get; set; }

        public DateTime UsedAt { get; set; } = DateTime.Now;
    }
}

