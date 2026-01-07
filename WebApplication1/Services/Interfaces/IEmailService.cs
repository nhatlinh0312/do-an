namespace WebApplication1.Services.Interfaces
{
    /// <summary>
    /// IEmailService: Interface cho service gửi email
    /// 
    /// Mục đích:
    /// - Gửi email qua SMTP hoặc email service provider
    /// - Hỗ trợ HTML email
    /// - Logging email sending status
    /// 
    /// Cách sử dụng:
    /// - Được sử dụng bởi EmailSender (adapter cho ASP.NET Core Identity)
    /// - Có thể được gọi trực tiếp từ các services khác
    /// 
    /// Implementation:
    /// - EmailService: Gửi email qua SMTP
    /// - Có thể thay đổi implementation (ví dụ: SendGrid, Mailgun) mà không ảnh hưởng code
    /// </summary>
    public interface IEmailService
    {
        /// <summary>
        /// SendEmailAsync: Gửi email
        /// 
        /// Mục đích:
        /// - Gửi email đến một địa chỉ email cụ thể
        /// - Hỗ trợ HTML content
        /// 
        /// Flow:
        /// 1. Tạo MailMessage với sender, subject, body
        /// 2. Gửi email qua SMTP hoặc email service provider
        /// 3. Log kết quả (thành công hoặc lỗi)
        /// </summary>
        /// <param name="toEmail">Email address của người nhận</param>
        /// <param name="subject">Subject của email</param>
        /// <param name="htmlMessage">Nội dung email (HTML format)</param>
        /// <exception cref="Exception">Nếu gửi email thất bại</exception>
        Task SendEmailAsync(string toEmail, string subject, string htmlMessage);
    }
}