namespace WebApplication1.Services.Interfaces
{
    /// <summary>
    /// ICloudinaryService: Interface cho service upload và quản lý images trên Cloudinary
    /// 
    /// Mục đích:
    /// - Upload images lên Cloudinary cloud storage
    /// - Quản lý images (upload, delete)
    /// - Hỗ trợ upload một hoặc nhiều images
    /// 
    /// Cách hoạt động:
    /// - Sử dụng Cloudinary SDK để upload images
    /// - Images được lưu trong folder được chỉ định (mặc định: "products")
    /// - Trả về secure URL để truy cập images
    /// </summary>
    public interface ICloudinaryService
    {
        /// <summary>
        /// UploadImageAsync: Upload một ảnh lên Cloudinary
        /// 
        /// Mục đích:
        /// - Upload một image file lên Cloudinary cloud storage
        /// - Trả về secure URL để truy cập image
        /// 
        /// Upload Options:
        /// - UseFilename: true -> Sử dụng tên file gốc
        /// - UniqueFilename: true -> Tự động thêm suffix nếu trùng tên
        /// - Overwrite: false -> Không ghi đè file đã tồn tại
        /// </summary>
        /// <param name="file">IFormFile cần upload</param>
        /// <param name="folder">Folder name trên Cloudinary (mặc định: "products")</param>
        /// <returns>Secure URL của image đã upload</returns>
        /// <exception cref="ArgumentException">Nếu file null hoặc empty</exception>
        /// <exception cref="Exception">Nếu upload thất bại</exception>
        Task<string> UploadImageAsync(IFormFile file, string folder = "products");

        /// <summary>
        /// UploadImagesAsync: Upload nhiều ảnh lên Cloudinary
        /// 
        /// Mục đích:
        /// - Upload nhiều images cùng lúc
        /// - Hỗ trợ upload batch (ví dụ: product gallery)
        /// 
        /// Flow:
        /// - Duyệt qua từng file và upload
        /// - Nếu một file upload thất bại -> Log error nhưng tiếp tục với các file khác
        /// - Trả về danh sách URLs của các images đã upload thành công
        /// </summary>
        /// <param name="files">Danh sách IFormFile cần upload</param>
        /// <param name="folder">Folder name trên Cloudinary (mặc định: "products")</param>
        /// <returns>Danh sách secure URLs của các images đã upload thành công</returns>
        Task<List<string>> UploadImagesAsync(List<IFormFile> files, string folder = "products");

        /// <summary>
        /// DeleteImageAsync: Xóa một image từ Cloudinary
        /// 
        /// Mục đích:
        /// - Xóa image đã upload lên Cloudinary
        /// - Sử dụng public ID của image để xóa
        /// 
        /// Lưu ý:
        /// - PublicId thường là: "{folder}/{filename}" hoặc "{filename}"
        /// - Nếu xóa thất bại -> Trả về false, không throw exception
        /// </summary>
        /// <param name="publicId">Public ID của image cần xóa (ví dụ: "products/image123")</param>
        /// <returns>True nếu xóa thành công, False nếu thất bại</returns>
        Task<bool> DeleteImageAsync(string publicId);
    }
}