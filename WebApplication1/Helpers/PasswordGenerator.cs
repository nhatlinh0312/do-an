using System.Security.Cryptography;
using System.Text;

namespace WebApplication1.Helpers
{
    // Helper class để tạo mật khẩu ngẫu nhiên an toàn
    public static class PasswordGenerator
    {
        // Các ký tự được sử dụng để tạo mật khẩu
        private const string LowercaseChars = "abcdefghijklmnopqrstuvwxyz";
        private const string UppercaseChars = "ABCDEFGHIJKLMNOPQRSTUVWXYZ";
        private const string DigitChars = "0123456789";
        private const string SpecialChars = "!@#$%^&*()_+-=[]{}|;:,.<>?";

        // Tạo mật khẩu ngẫu nhiên an toàn
        public static string GenerateRandomPassword(int length = 12, bool includeSpecialChars = true)
        {
            if (length < 8)
            {
                throw new ArgumentException("Mật khẩu phải có ít nhất 8 ký tự", nameof(length));
            }

            var allChars = LowercaseChars + UppercaseChars + DigitChars;
            if (includeSpecialChars)
            {
                allChars += SpecialChars;
            }

            var password = new StringBuilder(length);
            var randomBytes = new byte[length];

            using (var rng = RandomNumberGenerator.Create())
            {
                // Đảm bảo mật khẩu có ít nhất 1 ký tự từ mỗi loại
                password.Append(GetRandomChar(LowercaseChars));
                password.Append(GetRandomChar(UppercaseChars));
                password.Append(GetRandomChar(DigitChars));
                
                if (includeSpecialChars)
                {
                    password.Append(GetRandomChar(SpecialChars));
                }

                // Điền các ký tự còn lại
                var remainingLength = length - password.Length;
                rng.GetBytes(randomBytes);

                for (int i = 0; i < remainingLength; i++)
                {
                    password.Append(allChars[randomBytes[i] % allChars.Length]);
                }
            }

            // Trộn ngẫu nhiên các ký tự trong mật khẩu
            return ShuffleString(password.ToString());
        }

        // Lấy một ký tự ngẫu nhiên từ chuỗi
        private static char GetRandomChar(string chars)
        {
            var randomBytes = new byte[1];
            using (var rng = RandomNumberGenerator.Create())
            {
                rng.GetBytes(randomBytes);
            }
            return chars[randomBytes[0] % chars.Length];
        }

        // Trộn ngẫu nhiên các ký tự trong chuỗi
        private static string ShuffleString(string str)
        {
            var chars = str.ToCharArray();
            var randomBytes = new byte[chars.Length];
            
            using (var rng = RandomNumberGenerator.Create())
            {
                rng.GetBytes(randomBytes);
            }

            for (int i = chars.Length - 1; i > 0; i--)
            {
                int j = randomBytes[i] % (i + 1);
                (chars[i], chars[j]) = (chars[j], chars[i]);
            }

            return new string(chars);
        }
    }
}

