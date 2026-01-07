using System.Linq;
using System.Text.RegularExpressions;

namespace WebApplication1.Helpers
{
    // Helper class để validate input từ user
    public static class InputValidationHelper
    {
        // Regex pattern cho số điện thoại Việt Nam
        private static readonly Regex VietnamesePhoneRegex = new Regex(@"^(0|\+84)(3[2-9]|5[6|8|9]|7[0|6-9]|8[1-6|8|9]|9[0-4|6-9])[0-9]{7}$", RegexOptions.Compiled);

        // Validate số điện thoại Việt Nam
        public static (bool isValid, string? errorMessage) ValidateVietnamesePhoneNumber(string? phoneNumber)
        {
            if (string.IsNullOrWhiteSpace(phoneNumber))
            {
                return (false, "Số điện thoại không được để trống");
            }

            // Loại bỏ khoảng trắng và ký tự đặc biệt
            var cleanedPhone = phoneNumber.Replace(" ", "").Replace("-", "").Replace(".", "");

            // Kiểm tra độ dài
            if (cleanedPhone.Length < 10 || cleanedPhone.Length > 11)
            {
                return (false, "Số điện thoại phải có 10 hoặc 11 chữ số");
            }

            // Kiểm tra format
            if (!VietnamesePhoneRegex.IsMatch(cleanedPhone))
            {
                return (false, "Số điện thoại không hợp lệ. Vui lòng nhập đúng định dạng số điện thoại Việt Nam (ví dụ: 0912345678 hoặc +84912345678)");
            }

            return (true, null);
        }

        // Validate email
        public static (bool isValid, string? errorMessage) ValidateEmail(string? email)
        {
            if (string.IsNullOrWhiteSpace(email))
            {
                return (false, "Email không được để trống");
            }

            try
            {
                var addr = new System.Net.Mail.MailAddress(email);
                if (addr.Address != email)
                {
                    return (false, "Email không hợp lệ");
                }
            }
            catch
            {
                return (false, "Email không hợp lệ. Vui lòng nhập đúng định dạng email (ví dụ: example@email.com)");
            }

            // Kiểm tra độ dài
            if (email.Length > 254)
            {
                return (false, "Email quá dài (tối đa 254 ký tự)");
            }

            return (true, null);
        }

        // Sanitize input string - loại bỏ các ký tự nguy hiểm
        public static string SanitizeInput(string? input, int maxLength = 1000)
        {
            if (string.IsNullOrWhiteSpace(input))
            {
                return string.Empty;
            }

            // Loại bỏ các ký tự điều khiển
            var sanitized = new string(input.Where(c => !char.IsControl(c) || char.IsWhiteSpace(c)).ToArray());

            // Giới hạn độ dài
            if (sanitized.Length > maxLength)
            {
                sanitized = sanitized.Substring(0, maxLength);
            }

            return sanitized.Trim();
        }

        // Validate địa chỉ
        public static (bool isValid, string? errorMessage) ValidateAddress(string? address)
        {
            if (string.IsNullOrWhiteSpace(address))
            {
                return (false, "Địa chỉ không được để trống");
            }

            // Kiểm tra độ dài
            if (address.Length < 10)
            {
                return (false, "Địa chỉ quá ngắn. Vui lòng nhập địa chỉ chi tiết hơn (tối thiểu 10 ký tự)");
            }

            if (address.Length > 500)
            {
                return (false, "Địa chỉ quá dài (tối đa 500 ký tự)");
            }

            // Kiểm tra ký tự nguy hiểm
            var dangerousChars = new[] { "<", ">", "script", "javascript:", "onerror", "onload" };
            var lowerAddress = address.ToLowerInvariant();
            if (dangerousChars.Any(dc => lowerAddress.Contains(dc)))
            {
                return (false, "Địa chỉ chứa ký tự không hợp lệ");
            }

            return (true, null);
        }

        // Validate tên người dùng
        public static (bool isValid, string? errorMessage) ValidateName(string? name)
        {
            if (string.IsNullOrWhiteSpace(name))
            {
                return (false, "Tên không được để trống");
            }

            // Kiểm tra độ dài
            if (name.Length < 2)
            {
                return (false, "Tên quá ngắn (tối thiểu 2 ký tự)");
            }

            if (name.Length > 100)
            {
                return (false, "Tên quá dài (tối đa 100 ký tự)");
            }

            // Kiểm tra ký tự đặc biệt nguy hiểm
            var dangerousChars = new[] { "<", ">", "script", "javascript:" };
            var lowerName = name.ToLowerInvariant();
            if (dangerousChars.Any(dc => lowerName.Contains(dc)))
            {
                return (false, "Tên chứa ký tự không hợp lệ");
            }

            return (true, null);
        }
    }
}

