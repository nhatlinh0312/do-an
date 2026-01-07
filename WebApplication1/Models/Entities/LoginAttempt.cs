using System.ComponentModel.DataAnnotations;

namespace WebApplication1.Models.Entities
{
    public class LoginAttempt
    {
        public int Id { get; set; }

        public string? UserId { get; set; }
        public virtual User? User { get; set; }

        [MaxLength(100)]
        public string Username { get; set; } = string.Empty;

        [MaxLength(50)]
        public string IpAddress { get; set; } = string.Empty;

        [MaxLength(500)]
        public string UserAgent { get; set; } = string.Empty;

        public bool IsSuccessful { get; set; }

        [MaxLength(200)]
        public string? FailureReason { get; set; }

        public DateTime AttemptAt { get; set; } = DateTime.Now;
    }
}