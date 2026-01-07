using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace WebApplication1.Models.Entities
{
    public class Product : BaseEntity
    {
        [Required, MaxLength(200)]
        public string Name { get; set; } = string.Empty;

        [Required, MaxLength(250)]
        public string Slug { get; set; } = string.Empty;

        [MaxLength(2000)]
        public string Description { get; set; } = string.Empty;

        [Column(TypeName = "decimal(18,2)")]
        public decimal Price { get; set; }

        [Column(TypeName = "decimal(18,2)")]
        public decimal? DiscountPrice { get; set; }

        public int Stock { get; set; }

        [MaxLength(100)]
        public string Brand { get; set; } = string.Empty;

        [MaxLength(50)]
        public string? Weight { get; set; }

        [MaxLength(50)]
        public string? GripSize { get; set; }

        [MaxLength(100)]
        public string Material { get; set; } = string.Empty;

        /// <summary>
        /// Danh sách màu sắc của sản phẩm, lưu dạng chuỗi mã màu hex phân tách bởi dấu phẩy.
        /// VD: "#ff00ff,#a832ff,#ffe680,#000000"
        /// Không bắt buộc, có thể null hoặc rỗng nếu sản phẩm không khai báo màu.
        /// </summary>
        [MaxLength(300)]
        public string? Colors { get; set; }

        //[MaxLength(100)]
        //public string CoreMaterial { get; set; }

        public int CategoryId { get; set; }
        public virtual Category Category { get; set; } = null!;

        public bool IsActive { get; set; } = true;

        public bool IsFeatured { get; set; } = false;

        public int ViewCount { get; set; } = 0;

        public virtual ICollection<ProductImage> Images { get; set; } = new List<ProductImage>();
        public virtual ICollection<OrderDetail> OrderDetails { get; set; } = new List<OrderDetail>();
        public virtual ICollection<CartItem> CartItems { get; set; } = new List<CartItem>();
    }
}