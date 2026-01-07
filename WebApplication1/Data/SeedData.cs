using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Logging;
using Microsoft.EntityFrameworkCore;
using Microsoft.Data.SqlClient;
using WebApplication1.Models.Entities;

namespace WebApplication1.Data
{
    public static class SeedData
    {
        private static readonly string[] DefaultRoles = { "Admin", "Staff", "Customer" };

        public static async Task InitializeAsync(
            ApplicationDbContext context,
            RoleManager<IdentityRole> roleManager,
            ILogger logger)
        {
            try
            {
                // Kiểm tra kết nối database với timeout ngắn hơn và retry
                logger.LogInformation("Đang kiểm tra kết nối database...");
                
                var maxRetries = 3;
                var retryDelay = TimeSpan.FromSeconds(2);
                var canConnect = false;
                
                for (int i = 0; i < maxRetries; i++)
                {
                    try
                    {
                        // Sử dụng cancellation token với timeout 5 giây
                        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(5));
                        canConnect = await context.Database.CanConnectAsync(cts.Token);
                        
                        if (canConnect)
                        {
                            logger.LogInformation("Kết nối database thành công.");
                            break;
                        }
                    }
                    catch (OperationCanceledException)
                    {
                        logger.LogWarning("Kết nối database timeout (lần thử {Attempt}/{MaxRetries})", i + 1, maxRetries);
                        if (i < maxRetries - 1)
                        {
                            await Task.Delay(retryDelay);
                        }
                    }
                    catch (Exception ex)
                    {
                        logger.LogWarning(ex, "Lỗi khi kiểm tra kết nối database (lần thử {Attempt}/{MaxRetries}): {Message}", i + 1, maxRetries, ex.Message);
                        if (i < maxRetries - 1)
                        {
                            await Task.Delay(retryDelay);
                        }
                    }
                }
                
                if (!canConnect)
                {
                    logger.LogWarning("SeedData: Warning: Không thể kết nối đến database sau {MaxRetries} lần thử. Vui lòng kiểm tra:", maxRetries);
                    logger.LogWarning("SeedData: Warning: 1. SQL Server đã được cài đặt và đang chạy");
                    logger.LogWarning("SeedData: Warning: 2. Connection string trong appsettings.json");
                    logger.LogWarning("SeedData: Warning: 3. Instance name và database name đúng");
                    logger.LogWarning("SeedData: Warning: Bỏ qua seeding dữ liệu. Ứng dụng vẫn có thể chạy nhưng cần database để hoạt động đầy đủ.");
                    return;
                }

                // Thực hiện migration
                logger.LogInformation("Đang thực hiện database migration...");
                await context.Database.MigrateAsync();
                logger.LogInformation("Database migration đã hoàn tất.");

                // Tạo các roles mặc định
                logger.LogInformation("Đang tạo các roles mặc định...");
                foreach (var role in DefaultRoles)
                {
                    if (!await roleManager.RoleExistsAsync(role))
                    {
                        await roleManager.CreateAsync(new IdentityRole(role));
                        logger.LogInformation("Đã tạo role mặc định: {Role}", role);
                    }
                }

                logger.LogInformation("Seeding dữ liệu đã hoàn tất.");
            }
            catch (SqlException sqlEx)
            {
                logger.LogError(sqlEx, "Lỗi kết nối SQL Server:");
                logger.LogError("  - Kiểm tra SQL Server đã được cài đặt và đang chạy");
                logger.LogError("  - Kiểm tra connection string trong appsettings.json");
                logger.LogError("  - Kiểm tra SQL Server Browser service đang chạy (nếu dùng named instance)");
                logger.LogError("  - Thử kết nối bằng SQL Server Management Studio với cùng connection string");
                logger.LogError("  - Chi tiết lỗi: {ErrorNumber} - {Message}", sqlEx.Number, sqlEx.Message);
                // Không throw exception để app vẫn có thể chạy (nhưng sẽ lỗi khi cần DB)
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Lỗi không mong muốn khi seeding dữ liệu: {Message}", ex.Message);
                logger.LogError("  - Stack trace: {StackTrace}", ex.StackTrace);
                // Không throw exception để app vẫn có thể chạy
            }
        }
    }
}

