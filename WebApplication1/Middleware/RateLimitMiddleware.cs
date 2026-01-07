using Microsoft.Extensions.Caching.Distributed;
using System.Linq;
using System.Net;
using System.Text;

namespace WebApplication1.Middleware
{

    /// RateLimitOptions: Class chứa các cấu hình cho Rate Limit Middleware
    public class RateLimitOptions
    {
        public int MaxRequests { get; set; }
        public TimeSpan Window { get; set; }
        public string? Whitelist { get; set; }
        public int MaxAuthRequests { get; set; } = 5;
        public TimeSpan AuthWindow { get; set; } = TimeSpan.FromMinutes(5);
    }
    /// RateLimitMiddleware: Middleware giới hạn số lượng requests từ một IP address
    public class RateLimitMiddleware
    {
        /// _next: RequestDelegate tiếp theo trong pipeline
        private readonly RequestDelegate _next;
        private readonly IDistributedCache _cache;
        
        private readonly ILogger<RateLimitMiddleware> _logger;

        private readonly RateLimitOptions _options;
        
        private readonly HashSet<string>? _whitelistIps;

        public RateLimitMiddleware(
            RequestDelegate next,
            IDistributedCache cache,
            ILogger<RateLimitMiddleware> logger,
            Microsoft.Extensions.Options.IOptions<RateLimitOptions> options)
        {
            _next = next;
            _cache = cache;
            _logger = logger;
            _options = options.Value;

            // CHUẨN HÓA WHITELIST 
            // Chuẩn hóa whitelist: tách theo dấu phẩy, RemoveEmptyEntries, Trim và đưa vào HashSet
            // Lý do dùng HashSet:
            // - O(1) lookup time (nhanh hơn List hoặc Array)
            // - Tự động loại bỏ duplicate IPs
            // - So sánh không phân biệt hoa thường (StringComparer.OrdinalIgnoreCase)
            if (!string.IsNullOrWhiteSpace(_options.Whitelist))
            {
                _whitelistIps = _options.Whitelist
                    .Split(',', StringSplitOptions.RemoveEmptyEntries) // Tách theo dấu phẩy, bỏ entries rỗng
                    .Select(ip => ip.Trim()) // Loại bỏ spaces ở đầu và cuối
                    .Where(ip => !string.IsNullOrWhiteSpace(ip)) // Bỏ qua IP rỗng
                    .ToHashSet(StringComparer.OrdinalIgnoreCase); // Chuyển sang HashSet để lookup nhanh
            }
        }

        /// InvokeAsync: Xử lý request và áp dụng rate limiting

        public async Task InvokeAsync(HttpContext context)
        {
            // BỎ QUA STATIC FILES 
            // Skip static files - không áp dụng rate limit cho static resources
            if (IsStaticFile(context))
            {
                await _next(context);
                return;
            }

            // LẤY IP ADDRESS 
            // Lấy IP address của client để đếm requests
            // GetClientIpAddress: Xử lý proxy headers (X-Forwarded-For, X-Real-IP)
            var clientIp = GetClientIpAddress(context);

            // KIỂM TRA WHITELIST 
            // Kiểm tra IP có trong whitelist không
            // Nếu có -> Bỏ qua rate limit (cho phép unlimited requests)
            // Dùng cho: Development, testing, hoặc trusted IPs (admin, monitoring tools)
            if (_whitelistIps != null && _whitelistIps.Contains(clientIp))
            {
                await _next(context);
                return;
            }

            // KIỂM TRA AUTHENTICATION ENDPOINTS 
            // Kiểm tra nếu là endpoint authentication (login, register, forgot password)
            // Áp dụng rate limit chặt chẽ hơn để chống brute force attacks
            // MaxAuthRequests: 5 requests (mặc định)
            // AuthWindow: 5 phút (mặc định)
            if (IsAuthenticationEndpoint(context.Request.Path))
            {
                // Tạo cache key dựa trên IP và time bucket
                // Format: "rate_limit:auth:{ip}:{bucket}"
                var authCacheKey = BuildCounterKey("auth", clientIp, _options.AuthWindow);
                
                // Tăng counter và lấy số lượng requests hiện tại
                var authRequestCount = await IncrementAsync(authCacheKey, _options.AuthWindow);

                _logger.LogDebug("IP {Ip} has made {Count} auth requests", clientIp, authRequestCount);

                // Kiểm tra xem có vượt quá giới hạn không
                if (authRequestCount > _options.MaxAuthRequests)
                {
                    _logger.LogWarning($"Auth rate limit exceeded for IP: {clientIp} on path: {context.Request.Path}");

                    // TẠO RESPONSE HTTP 429 
                    // Retry-After: Thời gian (giây) client nên đợi trước khi thử lại
                    var retryAfterSeconds = ((int)_options.AuthWindow.TotalSeconds).ToString();
                    context.Response.StatusCode = (int)HttpStatusCode.TooManyRequests;
                    context.Response.Headers.Append("Retry-After", retryAfterSeconds);

                    // XÁC ĐỊNH FORMAT RESPONSE 
                    // Kiểm tra Accept header để quyết định trả về HTML hay JSON
                    // text/html: Browser request -> Trả về HTML page
                    // application/json: API request -> Trả về JSON
                    var acceptHeader = context.Request.Headers["Accept"].ToString();
                    var isHtmlRequest = acceptHeader.Contains("text/html", StringComparison.OrdinalIgnoreCase);

                    if (isHtmlRequest)
                    {
                        // TRẢ VỀ HTML PAGE 
                        context.Response.ContentType = "text/html; charset=utf-8";
                        await context.Response.WriteAsync($@"
<!DOCTYPE html>
<html lang=""vi"">
<head>
    <meta charset=""utf-8"" />
    <title>Quá nhiều yêu cầu đăng nhập</title>
    <style>
        body {{ font-family: system-ui, -apple-system, BlinkMacSystemFont, 'Segoe UI', sans-serif; background:#f8fafc; margin:0; padding:0; display:flex; align-items:center; justify-content:center; min-height:100vh; }}
        .card {{ background:white; padding:2.5rem 2rem; border-radius:1.25rem; box-shadow:0 18px 45px rgba(15,23,42,.15); max-width:460px; width:100%; text-align:center; }}
        h1 {{ margin-bottom:1rem; font-size:1.5rem; color:#111827; }}
        p {{ margin:.35rem 0; color:#4b5563; }}
        .badge {{ display:inline-block; margin-top:1rem; padding:.4rem .9rem; border-radius:999px; background:#fee2e2; color:#b91c1c; font-weight:600; font-size:.85rem; }}
        small {{ display:block; margin-top:1rem; color:#6b7280; }}
        a {{ color:#dc2626; text-decoration:none; font-weight:600; }}
    </style>
</head>
<body>
    <div class=""card"">
        <h1>Quá nhiều lần thử đăng nhập</h1>
        <p>Bạn đã thử đăng nhập/đăng ký quá nhiều lần trong thời gian ngắn.</p>
        <p>Vui lòng đợi thêm trước khi thử lại để bảo vệ tài khoản của bạn.</p>
        <span class=""badge"">Thử lại sau khoảng {retryAfterSeconds} giây</span>
        <small>Nếu bạn không thực hiện các lần đăng nhập này, hãy đổi mật khẩu ngay khi có thể.</small>
    </div>
</body>
</html>");
                    }
                    else
                    {
                        // TRẢ VỀ JSON RESPONSE 
                        context.Response.ContentType = "application/json; charset=utf-8";
                        await context.Response.WriteAsync($@"{{""error"":""TooManyRequests"",""message"":""Bạn đã thử đăng nhập/đăng ký quá nhiều lần. Vui lòng thử lại sau."",""retryAfter"":{retryAfterSeconds}}}");
                    }
                    return;
                }
            }

            // RATE LIMIT CHUNG CHO TẤT CẢ REQUEST KHÁC 
            // Rate limit chung cho tất cả các request khác (không phải authentication endpoints)
            // MaxRequests và Window được cấu hình trong RateLimitOptions
            // Thường giới hạn cao hơn authentication endpoints (ví dụ: 100 requests trong 15 phút)
            var cacheKey = BuildCounterKey("global", clientIp, _options.Window);
            var requestCount = await IncrementAsync(cacheKey, _options.Window);

            _logger.LogDebug("IP {Ip} has made {Count} requests", clientIp, requestCount);

            // Kiểm tra xem có vượt quá giới hạn không
            if (requestCount > _options.MaxRequests)
            {
                _logger.LogWarning($"Rate limit exceeded for IP: {clientIp}");

                // TẠO RESPONSE HTTP 429 
                var retryAfterSeconds = ((int)_options.Window.TotalSeconds).ToString();
                context.Response.StatusCode = (int)HttpStatusCode.TooManyRequests;
                context.Response.Headers.Append("Retry-After", retryAfterSeconds);

                // XÁC ĐỊNH FORMAT RESPONSE 
                var acceptHeader = context.Request.Headers["Accept"].ToString();
                var isHtmlRequest = acceptHeader.Contains("text/html", StringComparison.OrdinalIgnoreCase);

                if (isHtmlRequest)
                {
                    //TRẢ VỀ HTML PAGE 
                    context.Response.ContentType = "text/html; charset=utf-8";
                    await context.Response.WriteAsync($@"
<!DOCTYPE html>
<html lang=""vi"">
<head>
    <meta charset=""utf-8"" />
    <title>Quá nhiều yêu cầu</title>
    <style>
        body {{ font-family: system-ui, -apple-system, BlinkMacSystemFont, 'Segoe UI', sans-serif; background:#f8fafc; margin:0; padding:0; display:flex; align-items:center; justify-content:center; min-height:100vh; }}
        .card {{ background:white; padding:2.5rem 2rem; border-radius:1.25rem; box-shadow:0 18px 45px rgba(15,23,42,.15); max-width:480px; width:100%; text-align:center; }}
        h1 {{ margin-bottom:1rem; font-size:1.5rem; color:#111827; }}
        p {{ margin:.35rem 0; color:#4b5563; }}
        .badge {{ display:inline-block; margin-top:1rem; padding:.4rem .9rem; border-radius:999px; background:#e0f2fe; color:#1d4ed8; font-weight:600; font-size:.85rem; }}
        small {{ display:block; margin-top:1rem; color:#6b7280; }}
        a {{ color:#2563eb; text-decoration:none; font-weight:600; }}
    </style>
</head>
<body>
    <div class=""card"">
        <h1>Quá nhiều yêu cầu từ địa chỉ IP của bạn</h1>
        <p>Bạn đã gửi quá nhiều yêu cầu trong một khoảng thời gian ngắn.</p>
        <p>Vui lòng đợi thêm trước khi tiếp tục sử dụng hệ thống.</p>
        <span class=""badge"">Thử lại sau khoảng {retryAfterSeconds} giây</span>
        <small>Nếu bạn không thao tác gì mà vẫn gặp thông báo này, hãy kiểm tra lại kết nối mạng hoặc trình duyệt.</small>
    </div>
</body>
</html>");
                }
                else
                {
                    // TRẢ VỀ JSON RESPONSE 
                    context.Response.ContentType = "application/json; charset=utf-8";
                    await context.Response.WriteAsync($@"{{""error"":""TooManyRequests"",""message"":""Bạn đã gửi quá nhiều yêu cầu. Vui lòng thử lại sau."",""retryAfter"":{retryAfterSeconds}}}");
                }
                return;
            }
            
            // CHO PHÉP REQUEST TIẾP TỤC 
            // Nếu không vượt quá giới hạn -> Cho phép request tiếp tục đến middleware tiếp theo
            await _next(context);
        }
        /// BuildCounterKey: Tạo cache key dựa trên prefix, IP và time bucket
        private string BuildCounterKey(string prefix, string ip, TimeSpan window)
        {
            // Tính bucket number: Chia current time ticks cho window ticks
            // Mỗi bucket đại diện cho một time window
            // Ví dụ: Window = 5 phút -> Mỗi 5 phút là một bucket mới
            var bucket = DateTime.UtcNow.Ticks / window.Ticks;
            return $"rate_limit:{prefix}:{ip}:{bucket}";
        }

        /// IncrementAsync: Tăng counter trong distributed cache và trả về giá trị mới
        private async Task<int> IncrementAsync(string key, TimeSpan window)
        {
            // Lấy giá trị counter từ cache (string format)
            var value = await _cache.GetStringAsync(key);
            var count = 0;
            
            // Parse string thành integer
            // Nếu không có giá trị hoặc parse thất bại -> count = 0
            if (!string.IsNullOrEmpty(value) && int.TryParse(value, out var parsed))
            {
                count = parsed;
            }

            // Tăng counter lên 1
            count++;
            
            // Lưu giá trị mới vào cache với expiration = window
            // AbsoluteExpirationRelativeToNow: Cache sẽ tự động expire sau window duration
            await _cache.SetStringAsync(key, count.ToString(), new DistributedCacheEntryOptions
            {
                AbsoluteExpirationRelativeToNow = window
            });

            // TRẢ VỀ GIÁ TRỊ MỚI
            return count;
        }

        /// IsAuthenticationEndpoint: Kiểm tra xem request có phải là endpoint authentication không
        private bool IsAuthenticationEndpoint(PathString path)
        {
            // Chuyển path về lowercase để so sánh không phân biệt hoa thường
            var pathValue = path.Value?.ToLowerInvariant() ?? string.Empty;
            
            // Kiểm tra các path liên quan đến authentication
            // Contains: Kiểm tra path có chứa substring không (không cần exact match)
            return pathValue.Contains("/identity/account/login") ||
                   pathValue.Contains("/identity/account/register") ||
                   pathValue.Contains("/identity/account/forgotpassword") ||
                   pathValue.Contains("/account/login") ||
                   pathValue.Contains("/account/register") ||
                   pathValue.Contains("/account/forgotpassword");
        }

        /// IsStaticFile: Kiểm tra request có phải là static file không
        private bool IsStaticFile(HttpContext context)
        {
            var path = context.Request.Path.Value?.ToLower();
            if (string.IsNullOrEmpty(path))
                return false;

            // KIỂM TRA STATIC FILE PATHS 
            // Kiểm tra path có bắt đầu bằng các thư mục static files không
            if (path.StartsWith("/css/") ||
                path.StartsWith("/js/") ||
                path.StartsWith("/lib/") ||
                path.StartsWith("/img/") ||
                path.StartsWith("/images/") ||
                path.StartsWith("/fonts/") ||
                path.StartsWith("/webfonts/"))
            {
                return true;
            }

            // KIỂM TRA STATIC FILE EXTENSIONS 
            // Kiểm tra path có kết thúc bằng các extension của static files không
            var staticExtensions = new[] { ".css", ".js", ".map", ".png", ".jpg", ".jpeg", ".gif", ".svg",
                                          ".ico", ".woff", ".woff2", ".ttf", ".eot", ".webp", ".pdf" };

            return staticExtensions.Any(ext => path.EndsWith(ext));
        }
        /// GetClientIpAddress: Lấy IP address thực của client (xử lý proxy/load balancer)
        private string GetClientIpAddress(HttpContext context)
        {
            // KIỂM TRA X-FORWARDED-FOR 
            var forwardedFor = context.Request.Headers["X-Forwarded-For"].FirstOrDefault();
            if (!string.IsNullOrEmpty(forwardedFor))
            {
                // Split theo dấu phẩy và lấy phần tử đầu tiên
                return forwardedFor.Split(',')[0].Trim();
            }

            // KIỂM TRA X-REAL-IP 
            var realIp = context.Request.Headers["X-Real-IP"].FirstOrDefault();
            if (!string.IsNullOrEmpty(realIp))
            {
                return realIp;
            }

            // FALLBACK 
            return context.Connection.RemoteIpAddress?.ToString() ?? "unknown";
        }
    }
}