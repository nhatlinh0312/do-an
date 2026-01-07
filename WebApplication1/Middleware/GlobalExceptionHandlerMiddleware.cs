using System.Net;
using System.Text.Json;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.EntityFrameworkCore;

namespace WebApplication1.Middleware
{
    /// GlobalExceptionHandlerMiddleware: Middleware xử lý lỗi toàn cục cho ứng dụng
    /// - Bắt tất cả các exception chưa được xử lý trong ứng dụng
    /// - Trả về response thân thiện với người dùng thay vì stack trace
    /// - Ghi log đầy đủ exception để developer debug
    /// - Tránh crash ứng dụng khi có lỗi không mong đợi
    public class GlobalExceptionHandlerMiddleware
    {
        private readonly RequestDelegate _next;
        private readonly ILogger<GlobalExceptionHandlerMiddleware> _logger;
        private readonly IWebHostEnvironment _environment;
        public GlobalExceptionHandlerMiddleware(
            RequestDelegate next,
            ILogger<GlobalExceptionHandlerMiddleware> logger,
            IWebHostEnvironment environment)
        {
            _next = next;
            _logger = logger;
            _environment = environment;
        }
        /// InvokeAsync: Xử lý request và bắt các exception chưa được xử lý
        public async Task InvokeAsync(HttpContext context)
        {
            try
            {
                // GỌI MIDDLEWARE TIẾP THEO
                await _next(context);
            }
            catch (Exception ex)
            {
                // LOG EXCEPTION
                _logger.LogError(ex, "Đã xảy ra lỗi không mong muốn: {Message}", ex.Message);
                
                // XỬ LÝ EXCEPTION
                await HandleExceptionAsync(context, ex);
            }
        }
        /// HandleExceptionAsync: Xử lý exception và trả về response phù hợp
        private async Task HandleExceptionAsync(HttpContext context, Exception exception)
        {
            // SET CONTENT TYPE
            context.Response.ContentType = "application/json";
            
            // XÁC ĐỊNH STATUS CODE VÀ MESSAGE
            var (statusCode, message, detail) = GetExceptionDetails(exception);

            // Set HTTP status code
            context.Response.StatusCode = (int)statusCode;

            //TẠO RESPONSE OBJECT 
            var response = new
            {
                error = new
                {
                    message = message,
                    detail = _environment.IsDevelopment() ? detail : null,
                    statusCode = statusCode 
                }
            };

            // SERIALIZE VÀ GỬI RESPONSE 
            var jsonResponse = JsonSerializer.Serialize(response, new JsonSerializerOptions
            {
                PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
                WriteIndented = _environment.IsDevelopment()
            });
            await context.Response.WriteAsync(jsonResponse);
        }

        /// GetExceptionDetails: Xác định status code và message dựa trên loại exception
        private (HttpStatusCode statusCode, string message, string? detail) GetExceptionDetails(Exception exception)
        {
            return exception switch
            {
                // LỖI KHÔNG TÌM THẤY TÀI NGUYÊN 
                // -> HTTP 404 Not Found
                KeyNotFoundException or FileNotFoundException
                    => (HttpStatusCode.NotFound, "Không tìm thấy tài nguyên yêu cầu", exception.Message),

                // LỖI KHÔNG ĐƯỢC PHÉP TRUY CẬP 
                // -> HTTP 403 Forbidden
                UnauthorizedAccessException
                    => (HttpStatusCode.Forbidden, "Bạn không có quyền truy cập tài nguyên này", exception.Message),

                // LỖI DỮ LIỆU KHÔNG HỢP LỆ 
                // -> HTTP 400 Bad Request
                ArgumentException or ArgumentNullException or InvalidOperationException
                    => (HttpStatusCode.BadRequest, "Dữ liệu không hợp lệ. Vui lòng kiểm tra lại thông tin.", exception.Message),

                // LỖI ĐỊNH DẠNG DỮ LIỆU 
                // FormatException: Định dạng dữ liệu không đúng (ví dụ: parse string thành number thất bại)
                // -> HTTP 400 Bad Request
                FormatException
                    => (HttpStatusCode.BadRequest, "Định dạng dữ liệu không đúng. Vui lòng kiểm tra lại.", exception.Message),

                // LỖI TIMEOUT 
                // TimeoutException: Request đã hết thời gian chờ
                // -> HTTP 408 Request Timeout
                TimeoutException
                    => (HttpStatusCode.RequestTimeout, "Yêu cầu đã hết thời gian chờ. Vui lòng thử lại.", exception.Message),

                // LỖI DATABASE 
                // DbUpdateException: Lỗi khi cập nhật database (Entity Framework)
                // -> HTTP 500 Internal Server Error
                DbUpdateException
                    => (HttpStatusCode.InternalServerError, "Đã xảy ra lỗi khi lưu dữ liệu. Vui lòng thử lại sau.", 
                        _environment.IsDevelopment() ? exception.InnerException?.Message : null),

                // CÁC LỖI KHÁC 
                // Fallback case: Xử lý tất cả các exception không xác định
                // -> HTTP 500 Internal Server Error
                _
                    => (HttpStatusCode.InternalServerError, 
                        "Đã xảy ra lỗi không mong muốn. Vui lòng thử lại sau hoặc liên hệ hỗ trợ nếu vấn đề vẫn tiếp tục.", 
                        _environment.IsDevelopment() ? exception.ToString() : null)
            };
        }
    }
}

