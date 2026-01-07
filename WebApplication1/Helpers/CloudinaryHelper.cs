namespace WebApplication1.Helpers
{
    // Helper class để xử lý các thao tác liên quan đến Cloudinary (dịch vụ lưu trữ ảnh)
    public static class CloudinaryHelper
    {
        // Trích xuất Public ID từ Cloudinary URL
        // Public ID là định danh duy nhất của ảnh, dùng để xóa hoặc thao tác với ảnh
        // Ví dụ: https://res.cloudinary.com/.../v123/folder/image.jpg -> "folder/image"
        public static string ExtractPublicId(string? imageUrl)
        {
            if (string.IsNullOrWhiteSpace(imageUrl))
            {
                return string.Empty;
            }

            try
            {
                // Parse URL để dễ xử lý
                var uri = new Uri(imageUrl);
                var segments = uri.AbsolutePath
                    .Split('/', StringSplitOptions.RemoveEmptyEntries)
                    .ToList();

                // Tìm vị trí của segment "upload" - đánh dấu bắt đầu public ID
                var uploadIndex = segments.FindIndex(s => s.Equals("upload", StringComparison.OrdinalIgnoreCase));
                if (uploadIndex < 0 || uploadIndex + 1 >= segments.Count)
                {
                    return string.Empty;
                }

                // Lấy tất cả segment sau "upload"
                var publicIdSegments = segments.Skip(uploadIndex + 1).ToList();

                if (publicIdSegments.Count == 0)
                {
                    return string.Empty;
                }

                // Bỏ qua version segment nếu có (v1234567890)
                var versionSegment = publicIdSegments.First();
                if (versionSegment.StartsWith("v") && versionSegment.Length > 1 && versionSegment.Skip(1).All(char.IsDigit))
                {
                    publicIdSegments = publicIdSegments.Skip(1).ToList();
                }

                if (publicIdSegments.Count == 0)
                {
                    return string.Empty;
                }

                // Loại bỏ extension (phần mở rộng file) khỏi segment cuối
                var lastIndex = publicIdSegments.Count - 1;
                var lastSegment = publicIdSegments[lastIndex];
                var dotIndex = lastSegment.LastIndexOf('.');
                if (dotIndex >= 0)
                {
                    publicIdSegments[lastIndex] = lastSegment[..dotIndex];
                }

                // Nối các segment lại bằng "/" để tạo public ID
                return string.Join('/', publicIdSegments);
            }
            catch
            {
                // Nếu có lỗi parse URL, trả về string rỗng
                return string.Empty;
            }
        }
    }
}

