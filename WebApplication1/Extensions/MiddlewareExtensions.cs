using WebApplication1.Middleware;

namespace WebApplication1.Extensions
{
    public static class MiddlewareExtensions
    {
        public static IApplicationBuilder UseRateLimiting(this IApplicationBuilder builder)
        {
            // Thêm RateLimitMiddleware vào pipeline
            return builder.UseMiddleware<RateLimitMiddleware>();
        }


        /// - Cho phép tùy chỉnh các tham số rate limiting (số requests, thời gian window, etc.)
        /// - Linh hoạt hơn so với overload không có tham số
        public static IApplicationBuilder UseRateLimiting(this IApplicationBuilder builder, Action<RateLimitOptions> configureOptions)
        {
            //  TẠO OPTIONS MỚI 
            var options = new RateLimitOptions();
            
            // CẤU HÌNH OPTIONS 
            configureOptions?.Invoke(options);

            // THÊM MIDDLEWARE VÀO PIPELINE 
            return builder.UseMiddleware<RateLimitMiddleware>();
        }

        public static IApplicationBuilder UseGlobalExceptionHandler(this IApplicationBuilder builder)
        {
            // Thêm GlobalExceptionHandlerMiddleware vào pipeline
            return builder.UseMiddleware<GlobalExceptionHandlerMiddleware>();
        }
    }
}