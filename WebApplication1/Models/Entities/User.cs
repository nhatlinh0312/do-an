using Microsoft.AspNetCore.Identity;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;

namespace WebApplication1.Models.Entities
{
    public class User : IdentityUser, IBaseEntity
    {
        [MaxLength(200)]
        public string? FullName { get; set; }

        [MaxLength(500)]
        public string? Address { get; set; }

        public DateTime CreatedAt { get; set; } = DateTime.Now;
        public DateTime? LastLoginAt { get; set; }
        public DateTime? UpdatedAt { get; set; }
        
        /// <summary>
        /// Thời điểm thay đổi mật khẩu gần nhất. Dùng để kiểm tra yêu cầu đổi mật khẩu sau 6 tháng.
        /// </summary>
        public DateTime? LastPasswordChangedAt { get; set; }
        public bool IsDeleted { get; set; } = false;
        public bool MustChangePassword { get; set; } = false;

        public virtual ICollection<Order> Orders { get; set; } = new List<Order>();
        public virtual ICollection<CartItem> CartItems { get; set; } = new List<CartItem>();
        public virtual UserTwoFactor? TwoFactor { get; set; }
        public virtual ICollection<LoginAttempt> LoginAttempts { get; set; } = new List<LoginAttempt>();
        public virtual ICollection<News> News { get; set; } = new List<News>();
    }










    public interface IBaseEntity
    {
        DateTime CreatedAt { get; set; }
        DateTime? UpdatedAt { get; set; }
        bool IsDeleted { get; set; }
    }
}