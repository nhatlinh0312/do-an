using System.Linq;
using System.Text.RegularExpressions;

namespace WebApplication1.Helpers
{
    // Helper class để validate file upload (kích thước, định dạng)
    public static class FileValidationHelper
    {
        // Các hằng số cho validation
        public const int MaxFileSizeInMB = 5;
        public const long MaxFileSizeInBytes = MaxFileSizeInMB * 1024 * 1024; // 5MB
        public static readonly string[] AllowedImageExtensions = { ".jpg", ".jpeg", ".png", ".webp", ".gif" };
        public static readonly string[] AllowedImageMimeTypes = { 
            "image/jpeg", 
            "image/jpg", 
            "image/png", 
            "image/webp", 
            "image/gif" 
        };

        // Validate file upload - kiểm tra kích thước và định dạng
        public static (bool isValid, string? errorMessage) ValidateImageFile(
            IFormFile? file, 
            int maxSizeInMB = MaxFileSizeInMB,
            string[]? allowedExtensions = null)
        {
            if (file == null)
            {
                return (true, null); // File null là hợp lệ (optional)
            }

            // Kiểm tra kích thước file
            var maxSizeInBytes = maxSizeInMB * 1024 * 1024;
            if (file.Length > maxSizeInBytes)
            {
                return (false, $"Kích thước file '{file.FileName}' vượt quá {maxSizeInMB}MB. Kích thước hiện tại: {file.Length / 1024.0 / 1024.0:F2}MB");
            }

            // Kiểm tra file rỗng
            if (file.Length == 0)
            {
                return (false, $"File '{file.FileName}' rỗng. Vui lòng chọn file khác.");
            }

            // Sử dụng allowedExtensions được truyền vào hoặc mặc định
            var extensions = allowedExtensions ?? AllowedImageExtensions;

            // Kiểm tra extension
            var extension = Path.GetExtension(file.FileName)?.ToLowerInvariant();
            if (string.IsNullOrEmpty(extension) || !extensions.Contains(extension))
            {
                return (false, $"File '{file.FileName}' không đúng định dạng. Chỉ chấp nhận các định dạng: {string.Join(", ", extensions)}");
            }

            // Kiểm tra MIME type để đảm bảo an toàn hơn
            if (!string.IsNullOrEmpty(file.ContentType) && !AllowedImageMimeTypes.Contains(file.ContentType.ToLowerInvariant()))
            {
                return (false, $"File '{file.FileName}' có MIME type không hợp lệ. Chỉ chấp nhận file ảnh.");
            }

            return (true, null);
        }

        // Validate danh sách file upload
        public static (bool isValid, string? errorMessage) ValidateImageFiles(
            IEnumerable<IFormFile>? files,
            int maxSizeInMB = MaxFileSizeInMB,
            int maxFiles = 10,
            string[]? allowedExtensions = null)
        {
            if (files == null || !files.Any())
            {
                return (true, null); // Không có file là hợp lệ (optional)
            }

            var fileList = files.ToList();

            // Kiểm tra số lượng file
            if (fileList.Count > maxFiles)
            {
                return (false, $"Số lượng file vượt quá giới hạn. Tối đa {maxFiles} file, hiện tại: {fileList.Count} file");
            }

            // Validate từng file
            foreach (var file in fileList)
            {
                var (isValid, errorMessage) = ValidateImageFile(file, maxSizeInMB, allowedExtensions);
                if (!isValid)
                {
                    return (false, errorMessage);
                }
            }

            return (true, null);
        }

        // Validate tên file - kiểm tra ký tự đặc biệt nguy hiểm
        public static (bool isValid, string? errorMessage) ValidateFileName(string fileName)
        {
            if (string.IsNullOrWhiteSpace(fileName))
            {
                return (false, "Tên file không được để trống");
            }

            // Kiểm tra ký tự nguy hiểm
            var dangerousChars = new[] { "..", "/", "\\", ":", "*", "?", "\"", "<", ">", "|" };
            if (dangerousChars.Any(fileName.Contains))
            {
                return (false, $"Tên file '{fileName}' chứa ký tự không hợp lệ");
            }

            // Kiểm tra độ dài tên file
            if (fileName.Length > 255)
            {
                return (false, "Tên file quá dài (tối đa 255 ký tự)");
            }

            return (true, null);
        }
    }
}

