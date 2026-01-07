using Microsoft.AspNetCore.Identity.UI.Services;
using System;
using System.Threading.Tasks;
using WebApplication1.Services.Interfaces;

namespace WebApplication1.Services.Implementations
{
    /// <summary>
    /// Adapter class cho IEmailSender interface của ASP.NET Core Identity.
    /// </summary>
    public class EmailSender : IEmailSender
    {
        private readonly IEmailService _emailService;

        public EmailSender(IEmailService emailService)
        {
            _emailService = emailService;
        }

        public async Task SendEmailAsync(string email, string subject, string htmlMessage)
        {
            await _emailService.SendEmailAsync(email, subject, htmlMessage);
        }
    }
}
