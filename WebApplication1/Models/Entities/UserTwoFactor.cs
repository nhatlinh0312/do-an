using System.ComponentModel.DataAnnotations;

namespace WebApplication1.Models.Entities
{

    // bảng này hiện không dùng vì identity hỗ trợ tận răng 2fa rồi :v
    public class UserTwoFactor
    {
        public int Id { get; set; }

        public string UserId { get; set; } = string.Empty;
        public virtual User User { get; set; } = null!;

        [Required, MaxLength(500)]
        public string SecretKey { get; set; } = string.Empty;

        [Required, MaxLength(50)]
        public string Method { get; set; } = string.Empty;

        public bool IsEnabled { get; set; } = false;

        [MaxLength(500)]
        public string BackupCodes { get; set; } = string.Empty;

        public DateTime? EnabledAt { get; set; }

        public DateTime? LastUsedAt { get; set; }

        public DateTime CreatedAt { get; set; } = DateTime.Now;
    }
}