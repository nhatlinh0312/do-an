# Giải Thích Chức Năng Rate Limiting - Cho Người Mới Bắt Đầu

## Câu hỏi

**Rate limiting là gì? Tại sao cần rate limiting? Cách hoạt động như thế nào?**

## Trả lời ngắn gọn

**Rate limiting** là giới hạn số lượng request trong một khoảng thời gian:
- Chống brute force attack (thử nhiều mật khẩu)
- Chống DDoS attack (gửi quá nhiều request)
- Chống email enumeration (tìm email hợp lệ)
- Bảo vệ hệ thống khỏi spam

**Có 2 loại rate limiting:**
1. **RateLimitMiddleware** - Rate limit chung cho toàn bộ ứng dụng
2. **Rate limiting trong page** - Rate limit riêng cho từng chức năng (ForgotPassword, ResetPassword)

---

## 📚 Khái Niệm Cơ Bản (Cho Người Mới)

### 1. Rate Limiting là gì?

**Rate limiting** là giới hạn số lượng request trong một khoảng thời gian:
- Ví dụ: Tối đa 50 requests/phút từ 1 IP
- Nếu vượt quá → Từ chối request (429 Too Many Requests)
- User phải đợi một khoảng thời gian trước khi thử lại

**Ví dụ thực tế:**
```
Giống như giới hạn tốc độ trên đường:
- Tối đa 60 km/h
- Nếu vượt quá → Bị phạt
- Phải giảm tốc độ

Rate limiting:
- Tối đa 50 requests/phút
- Nếu vượt quá → Từ chối request
- Phải đợi trước khi thử lại
```

### 2. Tại sao cần Rate Limiting?

**Bảo mật:**
- Chống brute force attack: Attacker thử nhiều mật khẩu
- Chống DDoS attack: Attacker gửi quá nhiều request
- Chống email enumeration: Attacker tìm email hợp lệ

**Hiệu năng:**
- Bảo vệ server khỏi quá tải
- Đảm bảo server phục vụ được user hợp lệ
- Giảm chi phí tài nguyên

**Ví dụ:**
```
❌ Không có rate limiting:
- Attacker thử 1000 mật khẩu/phút → Server quá tải
- Attacker gửi 10000 request/phút → Server crash
- User hợp lệ không thể truy cập

✅ Có rate limiting:
- Attacker chỉ thử được 5 mật khẩu/phút → Bị chặn
- Attacker chỉ gửi được 50 request/phút → Bị chặn
- User hợp lệ vẫn truy cập bình thường
```

### 3. Các loại Rate Limiting

**1. Rate limit theo IP:**
- Giới hạn số lượng request từ 1 IP
- Ví dụ: Tối đa 50 requests/phút từ IP `192.168.1.1`

**2. Rate limit theo email:**
- Giới hạn số lượng request cho 1 email
- Ví dụ: Tối đa 3 lần reset password cho email `user@gmail.com` trong 15 phút

**3. Rate limit theo endpoint:**
- Giới hạn số lượng request đến 1 endpoint
- Ví dụ: Tối đa 5 requests/phút đến `/Identity/Account/Login`

**4. Rate limit chung:**
- Giới hạn số lượng request tổng thể
- Ví dụ: Tối đa 50 requests/phút cho tất cả request

---

## 🔍 Giải Thích Từng Bước Chi Tiết

### Loại 1: RateLimitMiddleware (Rate Limit Chung)

**Ví dụ thực tế:**
Middleware chạy trước mọi request, kiểm tra rate limit.

**File:** `Middleware/RateLimitMiddleware.cs`

#### Bước 1: Cấu hình Rate Limit Options

**File:** `Program.cs`

```csharp
// Dòng 184-192: Cấu hình rate limit options
builder.Services.Configure<RateLimitOptions>(options =>
{
    options.MaxRequests = 50;  // Rate limit chung: 50 requests/phút
    options.Window = TimeSpan.FromMinutes(1);  // Trong 1 phút
    // Rate limit chặt chẽ hơn cho login/register (5 requests/phút)
    options.MaxAuthRequests = 5;  // 5 requests cho auth endpoints
    options.AuthWindow = TimeSpan.FromMinutes(1);  // Trong 1 phút
});
```

**Giải thích:**
- `MaxRequests = 50` → Tối đa 50 requests/phút cho tất cả request
- `MaxAuthRequests = 5` → Tối đa 5 requests/phút cho auth endpoints (login, register, forgot password)
- `Window = 1 phút` → Thời gian cửa sổ rate limit

#### Bước 2: Đăng ký Middleware

**File:** `Program.cs`

```csharp
// Dòng 391: Đăng ký rate limiting middleware
app.UseRateLimiting();
```

**Giải thích:**
- Middleware chạy trước mọi request
- Kiểm tra rate limit trước khi xử lý request

#### Bước 3: Middleware xử lý request

**File:** `Middleware/RateLimitMiddleware.cs`

```csharp
// Dòng 48-180: Xử lý request
public async Task InvokeAsync(HttpContext context)
{
    // Bỏ qua static files (CSS, JS, images, v.v.)
    if (IsStaticFile(context))
    {
        await _next(context);
        return;
    }

    // Lấy IP address
    var clientIp = GetClientIpAddress(context);

    // Kiểm tra whitelist (IP được phép không bị rate limit)
    if (_whitelistIps != null && _whitelistIps.Contains(clientIp))
    {
        await _next(context);
        return;
    }

    // Kiểm tra nếu là endpoint authentication (login, register, forgot password)
    if (IsAuthenticationEndpoint(context.Request.Path))
    {
        // Rate limit chặt chẽ hơn cho auth endpoints
        var authCacheKey = BuildCounterKey("auth", clientIp, _options.AuthWindow);
        var authRequestCount = await IncrementAsync(authCacheKey, _options.AuthWindow);

        if (authRequestCount > _options.MaxAuthRequests)  // Vượt quá 5 requests
        {
            _logger.LogWarning($"Auth rate limit exceeded for IP: {clientIp} on path: {context.Request.Path}");

            // Trả về 429 Too Many Requests
            context.Response.StatusCode = (int)HttpStatusCode.TooManyRequests;
            context.Response.Headers.Append("Retry-After", retryAfterSeconds);

            // Trả về HTML hoặc JSON tùy theo Accept header
            if (isHtmlRequest)
            {
                // Hiển thị trang HTML thân thiện
                await context.Response.WriteAsync(htmlErrorPage);
            }
            else
            {
                // Trả về JSON
                await context.Response.WriteAsync(jsonError);
            }
            return;  // Không tiếp tục xử lý request
        }
    }

    // Rate limit chung cho tất cả các request khác
    var cacheKey = BuildCounterKey("global", clientIp, _options.Window);
    var requestCount = await IncrementAsync(cacheKey, _options.Window);

    if (requestCount > _options.MaxRequests)  // Vượt quá 50 requests
    {
        _logger.LogWarning($"Rate limit exceeded for IP: {clientIp}");

        // Trả về 429 Too Many Requests
        context.Response.StatusCode = (int)HttpStatusCode.TooManyRequests;
        context.Response.Headers.Append("Retry-After", retryAfterSeconds);

        // Trả về HTML hoặc JSON
        if (isHtmlRequest)
        {
            await context.Response.WriteAsync(htmlErrorPage);
        }
        else
        {
            await context.Response.WriteAsync(jsonError);
        }
        return;  // Không tiếp tục xử lý request
    }

    // Nếu không vượt quá rate limit → Tiếp tục xử lý request
    await _next(context);
}
```

**Giải thích chi tiết:**

1. **Bỏ qua static files:**
   - CSS, JS, images không bị rate limit
   - Giảm tải cho server

2. **Lấy IP address:**
   - Ưu tiên `X-Forwarded-For` (proxy/load balancer)
   - Sau đó `X-Real-IP`
   - Cuối cùng `RemoteIpAddress`

3. **Kiểm tra whitelist:**
   - IP trong whitelist không bị rate limit
   - Dùng cho admin, monitoring tools, v.v.

4. **Rate limit cho auth endpoints:**
   - Login, register, forgot password → 5 requests/phút
   - Chống brute force attack

5. **Rate limit chung:**
   - Tất cả request khác → 50 requests/phút
   - Chống DDoS attack

#### Bước 4: Tạo cache key và đếm request

**File:** `Middleware/RateLimitMiddleware.cs`

```csharp
// Dòng 182-186: Tạo cache key
private string BuildCounterKey(string prefix, string ip, TimeSpan window)
{
    var bucket = DateTime.UtcNow.Ticks / window.Ticks;
    return $"rate_limit:{prefix}:{ip}:{bucket}";
}

// Dòng 188-204: Đếm request
private async Task<int> IncrementAsync(string key, TimeSpan window)
{
    // Lấy số lượng request hiện tại từ cache
    var value = await _cache.GetStringAsync(key);
    var count = 0;
    if (!string.IsNullOrEmpty(value) && int.TryParse(value, out var parsed))
    {
        count = parsed;
    }

    // Tăng số lượng request lên 1
    count++;
    
    // Lưu lại vào cache với thời gian hết hạn = window
    await _cache.SetStringAsync(key, count.ToString(), new DistributedCacheEntryOptions
    {
        AbsoluteExpirationRelativeToNow = window
    });

    return count;
}
```

**Giải thích chi tiết:**

1. **`BuildCounterKey(...)` làm gì?**
   ```
   Tạo key duy nhất cho mỗi IP và time window:
   - prefix: "auth" hoặc "global"
   - ip: "192.168.1.1"
   - bucket: Thời gian hiện tại / window (để chia thành các bucket thời gian)
   
   Ví dụ:
   - Key: "rate_limit:auth:192.168.1.1:1234567890"
   - Key: "rate_limit:global:192.168.1.1:1234567890"
   ```

2. **`IncrementAsync(...)` làm gì?**
   ```
   Bước 1: Lấy số lượng request hiện tại từ cache
           count = 0 (nếu chưa có)
           count = 5 (nếu đã có 5 requests)
   
   Bước 2: Tăng số lượng request lên 1
           count = 6
   
   Bước 3: Lưu lại vào cache với thời gian hết hạn = window
           Cache: "rate_limit:auth:192.168.1.1:1234567890" = "6"
           Expiration: 1 phút (sau 1 phút sẽ tự động xóa)
   
   Bước 4: Trả về số lượng request hiện tại
   ```

3. **Time bucket là gì?**
   - Chia thời gian thành các bucket (cửa sổ thời gian)
   - Mỗi bucket có thời gian = window (1 phút)
   - Sau khi hết hạn, bucket mới được tạo → Reset counter

**Ví dụ:**
```
Time: 10:00:00 → Bucket: 1234567890
- Request 1: count = 1
- Request 2: count = 2
- Request 3: count = 3
- ...

Time: 10:01:00 → Bucket: 1234567891 (bucket mới)
- Request 1: count = 1 (reset về 0)
- Request 2: count = 2
```

#### Bước 5: Kiểm tra authentication endpoint

**File:** `Middleware/RateLimitMiddleware.cs`

```csharp
// Dòng 209-220: Kiểm tra authentication endpoint
private bool IsAuthenticationEndpoint(PathString path)
{
    var pathValue = path.Value?.ToLowerInvariant() ?? string.Empty;
    
    // Kiểm tra các path liên quan đến authentication
    return pathValue.Contains("/identity/account/login") ||
           pathValue.Contains("/identity/account/register") ||
           pathValue.Contains("/identity/account/forgotpassword") ||
           pathValue.Contains("/account/login") ||
           pathValue.Contains("/account/register") ||
           pathValue.Contains("/account/forgotpassword");
}
```

**Giải thích:**
- Kiểm tra path có phải là authentication endpoint không
- Nếu có → Áp dụng rate limit chặt chẽ hơn (5 requests/phút)
- Nếu không → Áp dụng rate limit chung (50 requests/phút)

### Loại 2: Rate Limiting trong Page (ForgotPassword, ResetPassword)

**Ví dụ thực tế:**
Rate limiting riêng cho từng chức năng, sử dụng `IMemoryCache`.

**File:** `Areas/Identity/Pages/Account/ForgotPassword.cshtml.cs`

#### Bước 1: Định nghĩa rate limiting constants

```csharp
// Dòng 25-28: Rate limiting constants
private const int MAX_ATTEMPTS_PER_EMAIL = 3;  // Tối đa 3 lần cho 1 email
private const int MAX_ATTEMPTS_PER_IP = 5;     // Tối đa 5 lần cho 1 IP
private const int TIME_WINDOW_MINUTES = 15;    // Trong 15 phút
```

**Giải thích:**
- `MAX_ATTEMPTS_PER_EMAIL = 3` → Tối đa 3 lần yêu cầu reset password cho 1 email trong 15 phút
- `MAX_ATTEMPTS_PER_IP = 5` → Tối đa 5 lần yêu cầu reset password từ 1 IP trong 15 phút
- `TIME_WINDOW_MINUTES = 15` → Thời gian cửa sổ rate limit là 15 phút

#### Bước 2: Kiểm tra rate limit per email

```csharp
// Dòng 75-87: Kiểm tra rate limit per email
var normalizedEmail = Input.Email?.Trim().ToLowerInvariant() ?? string.Empty;

// Rate limiting: Check per email
var emailCacheKey = $"forgot_password_email_{normalizedEmail}";
var emailAttempts = _cache.Get<int>(emailCacheKey);

if (emailAttempts >= MAX_ATTEMPTS_PER_EMAIL)
{
    _logger.LogWarning(
        "Password reset rate limit exceeded for email: {Email} from IP: {IP}. Attempts: {Attempts}",
        normalizedEmail, clientIp, emailAttempts);
    
    // Không tiết lộ rate limiting - hiển thị thông báo giống như email không tồn tại
    return RedirectToPage("./ForgotPasswordConfirmation");
}
```

**Giải thích chi tiết:**

1. **Tạo cache key:**
   - Key: `"forgot_password_email_user@gmail.com"`
   - Key duy nhất cho mỗi email

2. **Lấy số lần thử từ cache:**
   - Nếu chưa có → `emailAttempts = 0`
   - Nếu đã có → `emailAttempts = 1, 2, 3, ...`

3. **Kiểm tra vượt quá rate limit:**
   - Nếu `emailAttempts >= 3` → Vượt quá rate limit
   - Redirect đến trang xác nhận (không tiết lộ lỗi)

#### Bước 3: Kiểm tra rate limit per IP

```csharp
// Dòng 89-102: Kiểm tra rate limit per IP
var clientIp = HttpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown";

// Rate limiting: Check per IP
var ipCacheKey = $"forgot_password_ip_{clientIp}";
var ipAttempts = _cache.Get<int>(ipCacheKey);

if (ipAttempts >= MAX_ATTEMPTS_PER_IP)
{
    _logger.LogWarning(
        "Password reset rate limit exceeded for IP: {IP}. Attempts: {Attempts}",
        clientIp, ipAttempts);
    
    ModelState.AddModelError(string.Empty, 
        $"Bạn đã yêu cầu quá nhiều lần. Vui lòng thử lại sau {TIME_WINDOW_MINUTES} phút.");
    return Page();
}
```

**Giải thích:**
- Tương tự như rate limit per email
- Nhưng kiểm tra theo IP thay vì email
- Hiển thị thông báo lỗi rõ ràng (khác với rate limit per email)

#### Bước 4: Tăng counter sau khi xử lý

```csharp
// Dòng 141-143: Tăng counter sau khi xử lý
_cache.Set(emailCacheKey, emailAttempts + 1, TimeSpan.FromMinutes(TIME_WINDOW_MINUTES));
_cache.Set(ipCacheKey, ipAttempts + 1, TimeSpan.FromMinutes(TIME_WINDOW_MINUTES));
```

**Giải thích:**
- Tăng số lần thử lên 1
- Lưu vào cache với thời gian hết hạn = 15 phút
- Sau 15 phút, counter sẽ tự động reset về 0

**Cache trông như thế nào?**

```
TRƯỚC khi yêu cầu reset password:
Cache:
┌─────────────────────────────────────┬───────┐
│ Key                                 │ Value │
└─────────────────────────────────────┴───────┘
(Trống)

SAU khi yêu cầu reset password lần 1:
Cache:
┌─────────────────────────────────────┬───────┐
│ Key                                 │ Value │
├─────────────────────────────────────┼───────┤
│ forgot_password_email_user@gmail.com│ 1     │
│ forgot_password_ip_192.168.1.1      │ 1     │
└─────────────────────────────────────┴───────┘

SAU khi yêu cầu reset password lần 2:
Cache:
┌─────────────────────────────────────┬───────┐
│ Key                                 │ Value │
├─────────────────────────────────────┼───────┤
│ forgot_password_email_user@gmail.com│ 2     │
│ forgot_password_ip_192.168.1.1      │ 2     │
└─────────────────────────────────────┴───────┘

SAU khi yêu cầu reset password lần 3:
Cache:
┌─────────────────────────────────────┬───────┐
│ Key                                 │ Value │
├─────────────────────────────────────┼───────┤
│ forgot_password_email_user@gmail.com│ 3     │
│ forgot_password_ip_192.168.1.1      │ 3     │
└─────────────────────────────────────┴───────┘

SAU khi yêu cầu reset password lần 4:
- emailAttempts = 3 >= MAX_ATTEMPTS_PER_EMAIL (3) → ❌ Vượt quá rate limit
- Redirect đến trang xác nhận (không tiết lộ lỗi)
```

---

## 🔄 So Sánh: RateLimitMiddleware vs Rate Limiting trong Page

### Giống nhau:

| Điểm | RateLimitMiddleware | Rate Limiting trong Page |
|------|---------------------|-------------------------|
| Mục đích | Chống brute force, DDoS | Chống brute force, enumeration |
| Sử dụng cache | ✅ (IDistributedCache) | ✅ (IMemoryCache) |
| Kiểm tra theo IP | ✅ | ✅ |
| Trả về 429 Too Many Requests | ✅ | ❌ (Redirect hoặc hiển thị lỗi) |

### Khác nhau:

| Điểm | RateLimitMiddleware | Rate Limiting trong Page |
|------|---------------------|-------------------------|
| **Phạm vi** | Toàn bộ ứng dụng | Từng chức năng cụ thể |
| **Áp dụng** | Tất cả request | Chỉ request đến page đó |
| **Cache** | IDistributedCache (Redis) | IMemoryCache (in-memory) |
| **Rate limit** | 50 requests/phút (chung), 5 requests/phút (auth) | 3 lần/email, 5 lần/IP trong 15 phút |
| **Time window** | 1 phút | 15 phút |
| **Kiểm tra theo email** | ❌ | ✅ |
| **Xử lý khi vượt quá** | 429 Too Many Requests | Redirect hoặc hiển thị lỗi |

### Ví dụ minh họa:

**RateLimitMiddleware:**
```
User gửi request đến /Identity/Account/Login:
1. Middleware kiểm tra: IP đã gửi 5 requests/phút chưa?
2. Nếu chưa → Cho phép request
3. Nếu rồi → Trả về 429 Too Many Requests
```

**Rate Limiting trong Page:**
```
User yêu cầu reset password:
1. Page kiểm tra: Email đã yêu cầu 3 lần trong 15 phút chưa?
2. Page kiểm tra: IP đã yêu cầu 5 lần trong 15 phút chưa?
3. Nếu chưa → Cho phép request
4. Nếu rồi → Redirect hoặc hiển thị lỗi
```

---

## 📊 Sơ Đồ Luồng Hoàn Chỉnh

### Sơ đồ RateLimitMiddleware:

```
┌─────────────────────────────────────────────────────────────┐
│ 1. Request đến server                                       │
│    URL: /Identity/Account/Login                             │
│    IP: 192.168.1.1                                          │
└────────────────────┬────────────────────────────────────────┘
                     │
                     ▼
┌─────────────────────────────────────────────────────────────┐
│ 2. RateLimitMiddleware xử lý                                │
│    - Bỏ qua static files (CSS, JS, images)                  │
│    - Lấy IP address                                         │
│    - Kiểm tra whitelist                                     │
└────────────────────┬────────────────────────────────────────┘
                     │
                     ▼
┌─────────────────────────────────────────────────────────────┐
│ 3. Kiểm tra authentication endpoint                         │
│    - Path có chứa "/login", "/register", "/forgotpassword"? │
│    ├─ Có → Áp dụng rate limit chặt chẽ (5 requests/phút)   │
│    └─ Không → Áp dụng rate limit chung (50 requests/phút)   │
└────────────────────┬────────────────────────────────────────┘
                     │
                     ▼
┌─────────────────────────────────────────────────────────────┐
│ 4. Tạo cache key và đếm request                              │
│    - Key: "rate_limit:auth:192.168.1.1:1234567890"          │
│    - Lấy số lượng request hiện tại từ cache                 │
│    - Tăng số lượng request lên 1                             │
│    - Lưu lại vào cache với thời gian hết hạn                 │
└────────────────────┬────────────────────────────────────────┘
                     │
                     ▼
┌─────────────────────────────────────────────────────────────┐
│ 5. Kiểm tra vượt quá rate limit                             │
│    ├─ Vượt quá → Trả về 429 Too Many Requests              │
│    │  - Status Code: 429                                     │
│    │  - Header: Retry-After: 60 (giây)                      │
│    │  - Body: HTML hoặc JSON thông báo lỗi                  │
│    │                                                         │
│    └─ Chưa vượt quá → Tiếp tục xử lý request                │
└────────────────────┬────────────────────────────────────────┘
                     │
                     ▼
┌─────────────────────────────────────────────────────────────┐
│ 6. Request được xử lý bình thường                           │
│    - Controller/Page xử lý request                          │
│    - Trả về response                                        │
└─────────────────────────────────────────────────────────────┘
```

### Sơ đồ Rate Limiting trong Page:

```
┌─────────────────────────────────────────────────────────────┐
│ 1. User yêu cầu reset password                               │
│    Email: user@gmail.com                                     │
│    IP: 192.168.1.1                                           │
└────────────────────┬────────────────────────────────────────┘
                     │
                     ▼
┌─────────────────────────────────────────────────────────────┐
│ 2. Kiểm tra rate limit per email                             │
│    - Key: "forgot_password_email_user@gmail.com"             │
│    - Lấy số lần thử từ cache                                 │
│    - Kiểm tra: emailAttempts >= 3?                           │
│    ├─ Có → Redirect đến trang xác nhận (không tiết lộ lỗi)  │
│    └─ Không → Tiếp tục                                       │
└────────────────────┬────────────────────────────────────────┘
                     │
                     ▼
┌─────────────────────────────────────────────────────────────┐
│ 3. Kiểm tra rate limit per IP                                │
│    - Key: "forgot_password_ip_192.168.1.1"                  │
│    - Lấy số lần thử từ cache                                 │
│    - Kiểm tra: ipAttempts >= 5?                              │
│    ├─ Có → Hiển thị lỗi "Bạn đã yêu cầu quá nhiều lần"     │
│    └─ Không → Tiếp tục                                       │
└────────────────────┬────────────────────────────────────────┘
                     │
                     ▼
┌─────────────────────────────────────────────────────────────┐
│ 4. Xử lý request (gửi email reset password)                  │
│    - Tạo token                                                │
│    - Gửi email                                                │
└────────────────────┬────────────────────────────────────────┘
                     │
                     ▼
┌─────────────────────────────────────────────────────────────┐
│ 5. Tăng counter sau khi xử lý                                │
│    - emailAttempts = emailAttempts + 1                        │
│    - ipAttempts = ipAttempts + 1                             │
│    - Lưu vào cache với thời gian hết hạn = 15 phút           │
└─────────────────────────────────────────────────────────────┘
```

---

## 🔐 Bảo Mật và Lưu Ý Quan Trọng

### 1. Không tiết lộ rate limiting per email

**Tại sao?**
- Chống email enumeration attack
- Attacker không thể biết email nào hợp lệ
- Luôn hiển thị thông báo giống nhau

**Code:**
```csharp
// ForgotPassword.cshtml.cs (dòng 79-87)
if (emailAttempts >= MAX_ATTEMPTS_PER_EMAIL)
{
    // Không tiết lộ rate limiting - hiển thị thông báo giống như email không tồn tại
    return RedirectToPage("./ForgotPasswordConfirmation");
}
```

**Ví dụ:**
```
❌ Tiết lộ rate limiting:
- Attacker thử: "attacker@gmail.com" → "Bạn đã yêu cầu quá nhiều lần"
- Attacker thử: "user@gmail.com" → "Email đã được gửi"
- Attacker biết: "user@gmail.com" là email hợp lệ!

✅ Không tiết lộ:
- Attacker thử: "attacker@gmail.com" → "Email đã được gửi" (giả)
- Attacker thử: "user@gmail.com" → "Email đã được gửi" (thật)
- Attacker không biết email nào hợp lệ!
```

### 2. Rate limit chặt chẽ hơn cho auth endpoints

**Tại sao?**
- Auth endpoints (login, register, forgot password) dễ bị brute force attack
- Rate limit chặt chẽ hơn (5 requests/phút) → Chống brute force tốt hơn

**Code:**
```csharp
// RateLimitMiddleware.cs (dòng 68-122)
if (IsAuthenticationEndpoint(context.Request.Path))
{
    // Rate limit chặt chẽ hơn: 5 requests/phút
    var authRequestCount = await IncrementAsync(authCacheKey, _options.AuthWindow);
    
    if (authRequestCount > _options.MaxAuthRequests)  // Vượt quá 5 requests
    {
        // Trả về 429 Too Many Requests
        return;
    }
}
```

### 3. Sử dụng DistributedCache (Redis) cho production

**Tại sao?**
- IMemoryCache chỉ hoạt động trong 1 instance
- Nếu có nhiều instance → Rate limit không đồng bộ
- DistributedCache (Redis) → Rate limit đồng bộ giữa các instance

**Lưu ý:**
```csharp
// Hiện tại dùng IDistributedCache nhưng có thể fallback về in-memory
// Nên cấu hình Redis cho production để rate limit hoạt động đúng
```

### 4. Time bucket để reset counter

**Tại sao?**
- Chia thời gian thành các bucket (cửa sổ thời gian)
- Mỗi bucket có thời gian = window
- Sau khi hết hạn, bucket mới được tạo → Reset counter tự động

**Code:**
```csharp
// RateLimitMiddleware.cs (dòng 182-186)
private string BuildCounterKey(string prefix, string ip, TimeSpan window)
{
    var bucket = DateTime.UtcNow.Ticks / window.Ticks;
    return $"rate_limit:{prefix}:{ip}:{bucket}";
}
```

**Ví dụ:**
```
Window = 1 phút:
- 10:00:00 - 10:00:59 → Bucket: 1234567890
- 10:01:00 - 10:01:59 → Bucket: 1234567891 (bucket mới, counter reset)
```

### 5. Whitelist IP để bypass rate limit

**Tại sao?**
- Admin, monitoring tools cần bypass rate limit
- Whitelist IP → Không bị rate limit

**Code:**
```csharp
// RateLimitMiddleware.cs (dòng 60-65)
if (_whitelistIps != null && _whitelistIps.Contains(clientIp))
{
    await _next(context);
    return;  // Bypass rate limit
}
```

---

## ❓ Câu Hỏi Thường Gặp (FAQ)

### Q1: Tại sao cần rate limiting?

**A:** Vì bảo mật và hiệu năng:
- **Bảo mật:** Chống brute force attack, DDoS attack, email enumeration
- **Hiệu năng:** Bảo vệ server khỏi quá tải, đảm bảo server phục vụ được user hợp lệ

**Ví dụ:**
```
❌ Không có rate limiting:
- Attacker thử 1000 mật khẩu/phút → Server quá tải
- Attacker gửi 10000 request/phút → Server crash
- User hợp lệ không thể truy cập

✅ Có rate limiting:
- Attacker chỉ thử được 5 mật khẩu/phút → Bị chặn
- Attacker chỉ gửi được 50 request/phút → Bị chặn
- User hợp lệ vẫn truy cập bình thường
```

### Q2: Rate limit chung và rate limit cho auth endpoints khác nhau như thế nào?

**A:** Khác nhau về số lượng request:
- **Rate limit chung:** 50 requests/phút cho tất cả request
- **Rate limit cho auth endpoints:** 5 requests/phút cho login, register, forgot password

**Ví dụ:**
```
User gửi request:
- /Home/Index → Rate limit chung (50 requests/phút)
- /Identity/Account/Login → Rate limit auth (5 requests/phút)
```

### Q3: Rate limit per email và per IP khác nhau như thế nào?

**A:** Khác nhau về đối tượng kiểm tra:
- **Per email:** Giới hạn số lần yêu cầu cho 1 email (ví dụ: 3 lần/email trong 15 phút)
- **Per IP:** Giới hạn số lần yêu cầu từ 1 IP (ví dụ: 5 lần/IP trong 15 phút)

**Ví dụ:**
```
Rate limit per email:
- user@gmail.com yêu cầu reset password lần 1 → ✅ Cho phép
- user@gmail.com yêu cầu reset password lần 2 → ✅ Cho phép
- user@gmail.com yêu cầu reset password lần 3 → ✅ Cho phép
- user@gmail.com yêu cầu reset password lần 4 → ❌ Từ chối (vượt quá 3 lần)

Rate limit per IP:
- IP 192.168.1.1 yêu cầu reset password lần 1 → ✅ Cho phép
- IP 192.168.1.1 yêu cầu reset password lần 2 → ✅ Cho phép
- ...
- IP 192.168.1.1 yêu cầu reset password lần 6 → ❌ Từ chối (vượt quá 5 lần)
```

### Q4: Tại sao không tiết lộ rate limiting per email?

**A:** Vì chống email enumeration attack:
- Attacker không thể biết email nào hợp lệ
- Luôn hiển thị thông báo giống nhau (dù email có tồn tại hay không)

**Ví dụ:**
```
❌ Tiết lộ rate limiting:
- Attacker thử: "attacker@gmail.com" → "Bạn đã yêu cầu quá nhiều lần"
- Attacker thử: "user@gmail.com" → "Email đã được gửi"
- Attacker biết: "user@gmail.com" là email hợp lệ!

✅ Không tiết lộ:
- Attacker thử: "attacker@gmail.com" → "Email đã được gửi" (giả)
- Attacker thử: "user@gmail.com" → "Email đã được gửi" (thật)
- Attacker không biết email nào hợp lệ!
```

### Q5: Time bucket là gì?

**A:** Time bucket là cửa sổ thời gian để reset counter:
- Chia thời gian thành các bucket (ví dụ: mỗi bucket = 1 phút)
- Mỗi bucket có counter riêng
- Sau khi hết hạn, bucket mới được tạo → Counter reset tự động

**Ví dụ:**
```
Window = 1 phút:
- 10:00:00 - 10:00:59 → Bucket: 1234567890
  - Request 1: count = 1
  - Request 2: count = 2
  - Request 3: count = 3
  - ...

- 10:01:00 - 10:01:59 → Bucket: 1234567891 (bucket mới)
  - Request 1: count = 1 (reset về 0)
  - Request 2: count = 2
  - ...
```

---

## 🎯 Tóm Tắt Cho Người Mới Bắt Đầu

### Rate limiting là gì?

**Rate limiting = Giới hạn số lượng request trong một khoảng thời gian:**
- Ví dụ: Tối đa 50 requests/phút từ 1 IP
- Nếu vượt quá → Từ chối request (429 Too Many Requests)
- User phải đợi một khoảng thời gian trước khi thử lại

### Có 2 loại rate limiting:

1. **RateLimitMiddleware** - Rate limit chung cho toàn bộ ứng dụng
   - 50 requests/phút cho tất cả request
   - 5 requests/phút cho auth endpoints (login, register, forgot password)

2. **Rate limiting trong page** - Rate limit riêng cho từng chức năng
   - 3 lần/email trong 15 phút (ForgotPassword)
   - 5 lần/IP trong 15 phút (ForgotPassword)

### Cách hoạt động:

```
1. Request đến server
   ↓
2. Middleware/Page kiểm tra rate limit
   ↓
3. Lấy số lượng request hiện tại từ cache
   ↓
4. Tăng số lượng request lên 1
   ↓
5. Kiểm tra vượt quá rate limit
   ├─ Vượt quá → Từ chối request (429 hoặc redirect)
   └─ Chưa vượt quá → Tiếp tục xử lý request
```

### Ví dụ thực tế:

**Giống như giới hạn tốc độ trên đường:**
- Tối đa 60 km/h
- Nếu vượt quá → Bị phạt
- Phải giảm tốc độ

**Rate limiting:**
- Tối đa 50 requests/phút
- Nếu vượt quá → Từ chối request
- Phải đợi trước khi thử lại

---

## Kết luận

**Rate limiting là gì?**
- Giới hạn số lượng request trong một khoảng thời gian
- Chống brute force attack, DDoS attack, email enumeration
- Bảo vệ server khỏi quá tải

**Có 2 loại rate limiting:**
1. **RateLimitMiddleware** - Rate limit chung (50 requests/phút, 5 requests/phút cho auth)
2. **Rate limiting trong page** - Rate limit riêng (3 lần/email, 5 lần/IP trong 15 phút)

**Cách hoạt động:**
- Kiểm tra số lượng request từ cache
- Tăng counter và lưu vào cache
- Nếu vượt quá rate limit → Từ chối request

**Lưu ý quan trọng:**
- Không tiết lộ rate limiting per email (chống email enumeration)
- Rate limit chặt chẽ hơn cho auth endpoints (chống brute force)
- Sử dụng DistributedCache (Redis) cho production (đồng bộ giữa các instance)
- Time bucket để reset counter tự động
- Whitelist IP để bypass rate limit (admin, monitoring tools)

