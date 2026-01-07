using CloudinaryDotNet;
using CloudinaryDotNet.Actions;
using System;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using WebApplication1.Services.Interfaces;

namespace WebApplication1.Services.Implementations
{
    /// <summary>
    /// Service quản lý upload và xóa ảnh trên Cloudinary.
    /// </summary>
    public class CloudinaryService : ICloudinaryService
    {
        private readonly Cloudinary _cloudinary;
        private readonly string _folder;

        public CloudinaryService(IConfiguration configuration, ILogger<CloudinaryService> logger)
        {
            var cloudName = configuration["Cloudinary:CloudName"];
            var apiKey = configuration["Cloudinary:ApiKey"];
            var apiSecret = configuration["Cloudinary:ApiSecret"];

            if (string.IsNullOrEmpty(cloudName) || string.IsNullOrEmpty(apiKey) || string.IsNullOrEmpty(apiSecret))
            {
                throw new Exception("Chưa cấu hình Cloudinary (appsettings.json)");
            }

            var apiKeyPreview = string.IsNullOrEmpty(apiKey) ? "null" : apiKey.Substring(0, Math.Min(6, apiKey.Length)) + "...";
            logger.LogInformation("Cloudinary Init: CloudName={CloudName}, ApiKey={ApiKey}...", cloudName, apiKeyPreview);

            var account = new Account(cloudName, apiKey, apiSecret);
            _cloudinary = new Cloudinary(account);

            var folderFromConfig = configuration["Cloudinary:Folder"];
            _folder = string.IsNullOrWhiteSpace(folderFromConfig) ? "products" : folderFromConfig;
        }

        /// <summary>
        /// Upload một ảnh lên Cloudinary trả về Secure URL.
        /// </summary>
        public async Task<string> UploadImageAsync(IFormFile file, string? folder = null)
        {
            if (file == null || file.Length == 0)
                throw new ArgumentException("File trống");

            var targetFolder = string.IsNullOrWhiteSpace(folder) ? _folder : folder.Trim();

            using var stream = file.OpenReadStream();
            var uploadParams = new ImageUploadParams
            {
                File = new FileDescription(file.FileName, stream),
                Folder = targetFolder,
                UseFilename = true,
                UniqueFilename = true,
                Overwrite = false
            };

            var uploadResult = await _cloudinary.UploadAsync(uploadParams);

            if (uploadResult.Error != null)
            {
                throw new Exception($"Lỗi upload ảnh: {uploadResult.Error.Message}");
            }

            return uploadResult.SecureUrl.ToString();
        }

        /// <summary>
        /// Upload nhiều ảnh cùng lúc, bỏ qua ảnh lỗi.
        /// </summary>
        public async Task<List<string>> UploadImagesAsync(List<IFormFile> files, string? folder = null)
        {
            var imageUrls = new List<string>();

            if (files == null || files.Count == 0)
                return imageUrls;

            foreach (var file in files)
            {
                if (file != null && file.Length > 0)
                {
                    try
                    {
                        var imageUrl = await UploadImageAsync(file, folder);
                        imageUrls.Add(imageUrl);
                    }
                    catch (Exception ex)
                    {
                        Console.WriteLine($"Lỗi upload file {file.FileName}: {ex.Message}");
                    }
                }
            }

            return imageUrls;
        }

        /// <summary>
        /// Xóa ảnh trên Cloudinary theo PublicId.
        /// </summary>
        public async Task<bool> DeleteImageAsync(string publicId)
        {
            if (string.IsNullOrEmpty(publicId)) return false;

            try
            {
                var deletionParams = new DeletionParams(publicId);
                var deletionResult = await _cloudinary.DestroyAsync(deletionParams);
                return deletionResult.Result == "ok";
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Lỗi xóa ảnh {publicId}: {ex.Message}");
                return false;
            }
        }
    }
}