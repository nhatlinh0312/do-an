## Hướng dẫn chi tiết dự án PickleBallStore

Tài liệu này mô tả toàn bộ cấu trúc, cách khởi chạy, luồng nghiệp vụ và các lưu ý mở rộng của ứng dụng `WebApplication1` (ASP.NET Core MVC + Identity). Mọi nội dung đều được giải thích lại bằng tiếng Việt nhằm giúp thành viên mới dễ nắm bắt và triển khai.

---

### 1. Chuẩn bị & khởi chạy

**1.1. Yêu cầu môi trường**
- .NET SDK 9.0 trở lên.
- SQL Server (local hoặc remote).
- Node.js + Yarn (dùng cho asset trong `Areas/*/Assets` nếu cần build lại).

**1.2. Thiết lập dự án**
1. `cd WebApplication1`
2. `dotnet restore`
3. (Tuỳ chọn) di chuyển vào `Areas/Admin/Assets` và `Areas/Customer/Assets`, chạy `yarn install` nếu muốn rebuild CSS/JS riêng.

**1.3. Cấu hình kết nối & secrets**
- Mở `appsettings.json` → chỉnh `ConnectionStrings:DefaultConnection`.
- Đối với môi trường cụ thể, override trong `appsettings.Development.json` hoặc `appsettings.Production.json`.
- Thông số OAuth (Google), Cloudinary, SMTP nằm ở các section tương ứng.

**1.4. Database & migration**
- `dotnet ef database update` (hoặc dùng Package Manager Console trong Visual Studio) để apply toàn bộ migration trong `Data/Migrations`.

**1.5. Chạy ứng dụng**
- `dotnet run` hoặc bấm F5 (Visual Studio). `Properties/launchSettings.json` đã khai báo profile cho IIS Express và Kestrel (`http` và `https`).

---

### 2. Tổng quan kiến trúc ứng dụng

Ứng dụng tuân thủ mô hình MVC mở rộng với các Area (`Admin`, `Customer`, `Identity`). Toàn bộ cấu hình tập trung tại `Program.cs`.

#### 2.1. `Program.cs` – điểm khởi đầu
**Đăng ký dịch vụ (DI container)**
  - `ApplicationDbContext` kết nối SQL Server, bật `EnableRetryOnFailure` và tăng `CommandTimeout` để tránh timeout khi migration.
  - ASP.NET Identity (`AddIdentity<User, IdentityRole>`) với chính sách mật khẩu mạnh, yêu cầu xác thực email (`RequireConfirmedEmail/RequireConfirmedAccount = true`) và cấu hình lockout, claim `"role"`.
  - Các dịch vụ nghiệp vụ: `ICartService`, `ICouponService`, `ICacheService`, `IEmailService`, `ICloudinaryService`, `IEmailSender`, repository, helper và các filter như `AdminTwoFactorEnforcementFilter`, `PasswordExpirationFilter`.

- **Authentication / Authorization**
  - Cookie login tùy chỉnh đường dẫn `Login`, `Logout`, `AccessDenied`, timeout 30 phút, `SlidingExpiration = true`.
  - Cookie auth `HttpOnly = true`, `SecurePolicy = SameAsRequest` ở Development và `SecurePolicy = Always` ở Production, `SameSite = Lax` để tương thích Google OAuth.
  - Google OAuth đọc cấu hình từ `Authentication:Google` và log lỗi rõ ràng nếu thiếu cấu hình.

- **Bảo mật**
  - `AddAntiforgery` + `AutoValidateAntiforgeryTokenAttribute` để mọi POST (kể cả AJAX) đều cần token.
  - `RateLimitMiddleware` + extension `UseRateLimiting()` (dựa trên `RateLimitOptions`) giới hạn 50 request/phút chung và áp dụng rate limit chặt hơn cho các endpoint login/register/forgot password.
  - Security header (`X-Content-Type-Options`, `X-Frame-Options`, `X-XSS-Protection`, `Referrer-Policy`, `Permissions-Policy`, `Content-Security-Policy`) được thêm vào pipeline cho mọi response.

- **Hiệu năng**
  - `WebOptimizer`: bundle/minify CSS/JS thành `/css/bundle.css`, `/js/bundle.js` và minify tất cả file lẻ.
  - `AddResponseCaching`, `AddDistributedMemoryCache` hoặc Redis + `AddMemoryCache`, custom cache service để cache dashboard/sản phẩm/homepage.

- **Middleware pipeline**
  1. Exception handling  
     - Development: `UseMigrationsEndPoint()` + `UseDeveloperExceptionPage()`.  
     - Production: `UseGlobalExceptionHandler()` + `UseExceptionHandler("/Home/Error")` + `UseHsts()`.
  2. Security headers + Content Security Policy (CSP) cho Cloudinary, CDN, CKEditor.
  3. `UseWebOptimizer()`, `UseHttpsRedirection()` (chỉ Production), `UseStaticFiles()` (wwwroot).
  4. `UseRateLimiting()` (RateLimitMiddleware).
  5. `UseRouting()`, `UseResponseCaching()`.
  6. `UseAuthentication()`, `UseMiddleware<ForcePasswordChangeMiddleware>()`, `UseAuthorization()`.
  7. `UseSession()` (cookie `HttpOnly`, `SameSite = Lax`, `SecurePolicy` phụ thuộc môi trường).
  8. Route mapping: area Admin (`{area:exists}/{controller=Dashboard}/{action=Index}/{id?}`), route slug (`product/{slug}`, `category/{slug}`), route mặc định Customer, `MapRazorPages()` cho Identity.

- **Seeder (Development)**
  - Trong `if (app.Environment.IsDevelopment())` tạo scope, log connection string (ẩn password) và gọi `SeedData.InitializeAsync(context, roleManager, logger)` để seed roles (`Admin`, `Staff`, `Customer`) và dữ liệu mặc định; Production không seed tự động.

---

### 3. Cấu trúc thư mục chi tiết

#### 3.1. `Areas/Admin/` - Module quản trị hệ thống

**Mục đích:** Chứa toàn bộ code phục vụ quản trị viên (Admin) và nhân viên (Staff) quản lý cửa hàng.

**Cấu trúc:**
- **`Controllers/`** (12 controllers):
  - `DashboardController.cs` - Trang tổng quan với thống kê doanh thu, đơn hàng, khách hàng mới. Sử dụng cache để tối ưu hiệu năng.
  - `ProductsController.cs` - CRUD sản phẩm, upload ảnh lên Cloudinary, quản lý tồn kho, đánh dấu featured, soft delete.
  - `CategoriesController.cs` - Quản lý danh mục sản phẩm (tạo, sửa, xóa, sắp xếp thứ tự hiển thị).
  - `OrdersController.cs` - Quản lý đơn hàng: xem danh sách, chi tiết, thay đổi trạng thái (Pending → Confirmed → Processing → Shipped → Delivered), xử lý trả hàng/hoàn tiền.
  - `UsersController.cs` - Quản lý người dùng (chỉ Admin): tạo user mới, gán role, gửi email mật khẩu tạm, khóa/mở khóa tài khoản.
  - `CouponsController.cs` - Tạo và quản lý mã giảm giá, thiết lập điều kiện áp dụng, thời hạn sử dụng.
  - `BannersController.cs` - Quản lý banner quảng cáo trên trang chủ.
  - `NewsController.cs` - Quản lý tin tức/bài viết blog.
  - `NewsCategoryController.cs` - Quản lý danh mục tin tức.
  - `PaymentsController.cs` - Xem lịch sử thanh toán, chi tiết giao dịch.
  - `ProfileController.cs` - Quản lý profile admin/staff, đổi mật khẩu, cấu hình 2FA.
  - `TrashController.cs` - Xem và khôi phục các bản ghi đã bị soft delete.

- **`Views/`** (49 views): Các Razor view tương ứng với từng controller (Index, Create, Edit, Details, Delete).
- **`ViewModels/`** (13 viewmodels): Các ViewModel riêng cho Admin, ví dụ `BannerViewModel`, `CategoryViewModel`, `CouponViewModel`, `DashboardViewModel`, `NewsCategoryViewModel`, `NewsListViewModel`, `NewsViewModel`, `OrderListViewModel`, `OrderStatusHistoryViewModel`, `OrderViewModel`, `ProductViewModel`, `ProfileViewModel`, `UserViewModel`, và thư mục con `Trash/`.
- **`Assets/css/`**: CSS riêng cho admin (ví dụ `switches.css` cho toggle switch đẹp).
- **`Assets/js/`**: JavaScript riêng (ví dụ `admin-slug.js` tự động tạo slug từ tên).

#### 3.2. `Areas/Customer/` - Module khách hàng

**Mục đích:** Chứa code phục vụ trải nghiệm mua sắm của khách hàng.

**Cấu trúc:**
- **`Controllers/`** (9 controllers):
  - `HomeController.cs` - Trang chủ: hiển thị banner, sản phẩm nổi bật (featured), mã giảm giá đang áp dụng.
  - `ProductsController.cs` - Danh sách sản phẩm với filter theo danh mục, sắp xếp, phân trang.
  - `ProductDetailsController.cs` - Chi tiết sản phẩm: gallery ảnh, mô tả, thông số kỹ thuật, sản phẩm liên quan.
  - `CartItemsController.cs` - Xử lý giỏ hàng qua AJAX: thêm, xóa, cập nhật số lượng, áp dụng mã giảm giá.
  - `CheckoutController.cs` - Trang thanh toán: hiển thị form thông tin giao hàng, xử lý đặt hàng (COD và các cổng thanh toán online).
  - `OrderHistoryController.cs` - Lịch sử đơn hàng của người dùng đã đăng nhập.
  - `CouponHistoryController.cs` - Lịch sử mã giảm giá đã sử dụng.
  - `NewsController.cs` - Danh sách tin tức và chi tiết bài viết.
  - `MomoController.cs` - Tích hợp thanh toán MoMo (tạo URL thanh toán, xử lý callback và kết quả giao dịch).

- **`Views/`** (15 views): Giao diện khách hàng với phong cách hiện đại, gradient, animation.
- **`ViewModels/`** (11 viewmodels): `CartViewModel`, `CheckoutViewModel`, `ProductListViewModel`, `ProductDetailViewModel`, `CouponHistoryViewModel`, `CategoryViewModel`, `DashboardViewModel`, `NewsViewModels`, `OrderListViewModel`, `OrderViewModel`, `ProductViewModel`.
- **`Assets/css/`**: CSS cho animation và hiệu ứng UI (3 files: `animation.css`, `boostrap.min.css`, `custom.css`).
- **`Assets/js/`**: Đã trống (các file Angular và JavaScript không dùng đã được xóa).

#### 3.3. `Areas/Identity/` - Hệ thống xác thực

**Mục đích:** Razor Pages được scaffold từ ASP.NET Core Identity để xử lý đăng nhập, đăng ký, quản lý tài khoản.

**Cấu trúc:**
- **`Pages/Account/`**: 
  - `Login.cshtml` - Trang đăng nhập
  - `Register.cshtml` - Trang đăng ký
  - `ForgotPassword.cshtml` - Quên mật khẩu
  - `ResetPassword.cshtml` - Đặt lại mật khẩu
  - `Manage/` - Quản lý tài khoản: đổi mật khẩu, email, 2FA, recovery codes

**Tổng cộng:** 59 file (Razor Pages + code-behind).

#### 3.4. `Data/` - Tầng dữ liệu

**Mục đích:** Quản lý kết nối database và migrations.

**Cấu trúc:**
- **`ApplicationDbContext.cs`**: 
  - DbContext chính kế thừa từ `DbContext` và `IdentityDbContext<User, IdentityRole, string>`
  - Khai báo tất cả `DbSet<T>` cho các entity
  - Cấu hình Fluent API trong `OnModelCreating()`: relationships, indexes, default values, query filters cho soft delete
  - Xử lý `SaveChangesAsync()` để tự động set `CreatedAt`/`UpdatedAt`

- **`Migrations/`** (thư mục riêng `Migrations/` ở root, không nằm trong `Data/`): 
  - 37 file migration (từ 2025-10 đến 2025-11, bao gồm các lần refactor, thêm cột audit, chỉnh sửa schema).
  - Mỗi migration có file `.cs` (code) và `.Designer.cs` (metadata).
  - `ApplicationDbContextModelSnapshot.cs` - Snapshot hiện tại của model.

#### 3.5. `Models/Entities/` - Định nghĩa entities

**Mục đích:** Chứa các class entity được EF Core map sang bảng trong database.

**Các file chính (17 entities):**
- `BaseEntity.cs` - Base class cung cấp `Id`, `CreatedAt`, `UpdatedAt`, `IsDeleted` và các trường audit `CreatedBy`, `UpdatedBy`, `DeletedBy` cho tất cả entity kế thừa
- `User.cs` - Kế thừa `IdentityUser`, thêm `FullName`, `Address`, `CreatedAt`, `LastLoginAt`, `UpdatedAt`, `IsDeleted`, `LastPasswordChangedAt`, `MustChangePassword` và các navigation (`Orders`, `CartItems`, `LoginAttempts`, `UserTwoFactor`, `News`)
- `Product.cs` - Thông tin sản phẩm: tên, giá, tồn kho, danh mục, featured
- `ProductImage.cs` - Ảnh sản phẩm với Cloudinary URL và PublicId
- `Category.cs` - Danh mục sản phẩm
- `CartItem.cs` - Mục trong giỏ hàng (có thể gắn với User hoặc SessionId)
- `Order.cs` - Đơn hàng với thông tin khách hàng snapshot
- `OrderDetail.cs` - Chi tiết từng sản phẩm trong đơn (snapshot)
- `Payment.cs` - Thông tin thanh toán (COD/MoMo)
- `OrderStatusHistory.cs` - Lịch sử thay đổi trạng thái đơn hàng
- `Coupon.cs` - Mã giảm giá
- `CouponUsage.cs` - Lịch sử sử dụng coupon
- `Banner.cs` - Banner quảng cáo
- `News.cs` - Tin tức/bài viết
- `NewsCategory.cs` - Danh mục tin tức
- `LoginAttempt.cs` - Log các lần đăng nhập (thành công/thất bại)
- `UserTwoFactor.cs` - Cấu hình 2FA cho user

#### 3.6. `Services/` - Business Logic Layer

**Mục đích:** Chứa các service xử lý logic nghiệp vụ, tách biệt khỏi Controller.

**Cấu trúc:**
- **`Interfaces/`** (4 interfaces):
  - `ICartService.cs` - Interface quản lý giỏ hàng: merge cart session/user, lưu selected items, coupon code
  - `ICouponService.cs` - Interface validate và áp dụng mã giảm giá
  - `ICloudinaryService.cs` - Interface upload/xóa ảnh lên Cloudinary
  - `IEmailService.cs` - Interface gửi email (SMTP/SendGrid)

- **`Implementations/`** (5 implementations):
  - `CartService.cs` - Triển khai `ICartService`: quản lý giỏ hàng, merge/cart logic giữa guest (SessionId) và user login
  - `CouponService.cs` - Triển khai `ICouponService`: kiểm tra thời hạn, điều kiện, usage limit
  - `CloudinaryService.cs` - Triển khai `ICloudinaryService`: upload ảnh, lưu URL và PublicId
  - `EmailService.cs` - Triển khai `IEmailService`: gửi email mật khẩu tạm, hóa đơn, thông báo
  - `EmailSender.cs` - Triển khai `IEmailSender` của ASP.NET Core Identity

- **`Caching/`** (5 files):
  - `ICacheService.cs` - Interface cache service
  - `MemoryCacheService.cs` - Triển khai cache bằng MemoryCache
  - `ICacheInvalidationService.cs` - Interface invalidate cache
  - `CacheInvalidationService.cs` - Xóa cache khi dữ liệu thay đổi
  - `CacheKeys.cs` - Định nghĩa các key cache (ví dụ: `DashboardStats`, `FeaturedProducts`)

- **`Models/`**:
  - `CouponValidationResult.cs` - Model kết quả validate coupon

#### 3.7. `Repositories/` - Data Access Layer

**Mục đích:** Pattern Repository để tách biệt logic truy vấn database.

**Cấu trúc:**
- **`Interfaces/`** (3 interfaces):
  - `IGenericRepository<T>.cs` - Interface generic repository với CRUD cơ bản
  - `IProductRepository.cs` - Interface repository sản phẩm: lọc theo slug, category, featured
  - `IOrderRepository.cs` - Interface repository đơn hàng: lọc theo status, user, date range

- **`Implementations/`** (3 implementations):
  - `GenericRepository<T>.cs` - Triển khai generic repository: `GetAll()`, `GetById()`, `Add()`, `Update()`, `Delete()`
  - `ProductRepository.cs` - Triển khai `IProductRepository`: query sản phẩm với include navigation, filter
  - `OrderRepository.cs` - Triển khai `IOrderRepository`: query đơn hàng với thống kê, filter phức tạp

#### 3.8. `Helpers/` - Utility Functions

**Mục đích:** Chứa các hàm tiện ích tái sử dụng.

**Các file (9 helpers):**
- `InputValidationHelper.cs` - Validate và sanitize input: email, số điện thoại VN, tên, địa chỉ (chống XSS/SQL injection)
- `CartCalculationHelper.cs` - Tính toán giỏ hàng: SubTotal, Discount, Total, ShippingFee
- `PasswordGenerator.cs` - Tạo mật khẩu ngẫu nhiên mạnh (dùng khi admin tạo user mới)
- `SlugGenerator.cs` - Tạo slug URL-friendly từ tên (bỏ dấu, thay khoảng trắng bằng dấu gạch ngang)
- `FileUploadHelper.cs` - Helper upload file lên server
- `FileValidationHelper.cs` - Validate file upload: kiểm tra extension, size, MIME type
- `PaginationHelper.cs` - Helper tính toán phân trang: total pages, skip, take
- `CloudinaryHelper.cs` - Helper cho các thao tác với Cloudinary
- **`Filters/`** (3 filters):
  - `AdminAuthorizationAttribute.cs` - Custom authorization filter kiểm tra user là Admin (kiểm tra claim "role")
  - `AdminTwoFactorEnforcementFilter.cs` - Filter bắt buộc Admin bật 2FA
  - `PasswordExpirationFilter.cs` - Filter kiểm tra mật khẩu hết hạn

#### 3.9. `Middleware/` - Cross-cutting Concerns

**Mục đích:** Xử lý các vấn đề chung cho toàn bộ request.

**Các file (3 middleware):**
- `GlobalExceptionHandlerMiddleware.cs` - Bắt tất cả exception chưa xử lý, log chi tiết, trả về response thân thiện (ẩn stack trace ở production, hiển thị đầy đủ trong development để debug)
- `RateLimitMiddleware.cs` - Giới hạn số lượng request theo IP và endpoint để chống brute-force, DDoS; dùng `RateLimitOptions` để cấu hình MaxRequests, Window, MaxAuthRequests, AuthWindow, Whitelist
- `ForcePasswordChangeMiddleware.cs` - Ép user (đặc biệt Admin/Staff) có `MustChangePassword = true` phải đổi mật khẩu trước khi truy cập `/admin/*` (chỉ chặn GET, không chặn POST/AJAX)

#### 3.10. `Extensions/` - Extension Methods

**Mục đích:** Cung cấp extension methods để code gọn gàng hơn.

**Các file (3 extensions):**
- `MemoryCacheExtensions.cs` - Extension methods cho MemoryCache: `GetOrCreate()`, `Remove()`
- `MiddlewareExtensions.cs` - Extension methods để đăng ký middleware:
  - `UseRateLimiting()` → thêm `RateLimitMiddleware` vào pipeline
  - `UseGlobalExceptionHandler()` → thêm `GlobalExceptionHandlerMiddleware` vào pipeline
- `AdminAreaTwoFactorConvention.cs` - Convention tự động gắn filter 2FA cho toàn bộ Admin Area thông qua `options.Conventions.Add(...)`

#### 3.11. `Configurations/` - Configuration Classes

**Mục đích:** Class binding cấu hình từ `appsettings.json`.

**Các file (4 configurations):**
- `EmailSettings.cs` - Cấu hình email: SMTP server, port, username, password, SendGrid API key
- `PaymentSettings.cs` - Cấu hình cổng thanh toán (ví dụ MoMo): endpoints, khóa bí mật
- `SecuritySettings.cs` - Cấu hình bảo mật: password policy, lockout settings
- `SmsSettings.cs` - Cấu hình SMS (có thể chưa sử dụng)

#### 3.12. `Constants/` - Hằng số

**Mục đích:** Định nghĩa các hằng số dùng chung trong toàn bộ ứng dụng.

**File:**
- `AppConstants.cs` - Chứa các hằng số:
  - `OrderStatus`: Pending, Confirmed, Processing, Shipped, Delivered, Returned, Refunded, Cancelled, Success
  - `PaymentMethod`: COD, MoMo
  - `PaymentStatus`: Pending, Success, Failed, Refunded
  - `DefaultPageSize`: Kích thước phân trang mặc định
  - `MaxFeaturedProducts`: Số lượng sản phẩm featured tối đa

#### 3.13. `ViewComponents/` - Reusable UI Components

**Mục đích:** Tạo các component UI tái sử dụng.

**Các file (2 view components):**
- `CategoryMenuViewComponent.cs` - Component hiển thị menu danh mục sản phẩm (dùng trong header)
- `CategorySidebarViewComponent.cs` - Component hiển thị sidebar danh mục (dùng trong trang Products)

#### 3.14. `wwwroot/` - Static Files

**Mục đích:** Chứa các file tĩnh được phục vụ trực tiếp.

**Cấu trúc:**
- `css/` - CSS files: `site.css` (CSS chính), `bundle.css` (bundle sau khi minify)
- `js/` - JavaScript files: `site.js`, `utils.js`, `search.js`, `bundle.js`
- `img/` - Hình ảnh: logo, banner, icon, placeholder
- `lib/` - Third-party libraries: Bootstrap, jQuery, jQuery Validation, QR code generator
- `favicon.ico` - Favicon của website

#### 3.15. `docs/` - Tài liệu

**Mục đích:** Chứa toàn bộ tài liệu hướng dẫn dự án.

**Các file (10 tài liệu):**
- `PROJECT_STRUCTURE.md` - Tài liệu này, mô tả cấu trúc dự án
- `DATABASE_SCHEMA.md` - Mô tả chi tiết database schema, bảng, quan hệ
- `FEATURES.md` - Tổng hợp tất cả features
- `FEATURES_CUSTOMER_EXPERIENCE.md` - Features trải nghiệm khách hàng
- `FEATURES_CART_CHECKOUT.md` - Features giỏ hàng và thanh toán
- `FEATURES_ADMIN_CONTENT.md` - Features quản lý nội dung admin
- `FEATURES_ADMIN_ORDERS_STATS.md` - Features quản lý đơn hàng và thống kê
- `FEATURES_USER_SECURITY.md` - Features quản lý user và bảo mật
- `BANNER_DISPLAY_ORDER_ANALYSIS.md` - Phân tích chi tiết logic `DisplayOrder` cho Banner
- `IMPROVEMENT_BACKLOG.md` - Backlog cải tiến, đề xuất tối ưu/refactor

---

### 4. Phân tích chi tiết từng Area

#### 4.1. Admin Area - Khu vực quản trị

**Mục đích:** Cung cấp giao diện và chức năng cho Admin và Staff quản lý toàn bộ hệ thống cửa hàng.

##### 4.1.1. Controllers chi tiết (12 controllers)

**`DashboardController.cs`**
- **Chức năng:** Trang tổng quan với thống kê và biểu đồ
- **Actions:**
  - `Index()` - Hiển thị dashboard với các metrics: tổng doanh thu, số đơn hàng, số khách hàng mới, số sản phẩm
  - Lấy dữ liệu từ cache để tối ưu hiệu năng (cache 5 phút cho stats, 2 phút cho recent orders)
  - Hiển thị biểu đồ doanh thu theo tháng, danh sách đơn hàng gần đây, khách hàng mới
- **Dependencies:** `ICacheService`, `ApplicationDbContext`, `UserManager<User>`

**`ProductsController.cs`**
- **Chức năng:** Quản lý sản phẩm (CRUD đầy đủ)
- **Actions:**
  - `Index()` - Danh sách sản phẩm với filter, search, pagination
  - `Create()` - Form tạo sản phẩm mới
  - `Create(ProductFormViewModel)` - Xử lý POST tạo sản phẩm, upload ảnh lên Cloudinary
  - `Edit(int id)` - Form sửa sản phẩm
  - `Edit(ProductFormViewModel)` - Xử lý POST cập nhật sản phẩm
  - `Details(int id)` - Chi tiết sản phẩm
  - `Delete(int id)` - Xác nhận xóa (soft delete)
  - `DeleteConfirmed(int id)` - Xử lý xóa mềm
  - `ToggleFeatured(int id)` - Bật/tắt đánh dấu featured
- **Dependencies:** `ICloudinaryService`, `ICacheInvalidationService`, `ApplicationDbContext`

**`CategoriesController.cs`**
- **Chức năng:** Quản lý danh mục sản phẩm
- **Actions:** CRUD đầy đủ (Index, Create, Edit, Details, Delete)
- **Đặc biệt:** Tự động tạo slug từ tên danh mục, kiểm tra không cho xóa nếu còn sản phẩm

**`OrdersController.cs`**
- **Chức năng:** Quản lý vòng đời đơn hàng
- **Actions:**
  - `Index()` - Danh sách đơn hàng với filter theo status, ngày, search
  - `Details(int id)` - Chi tiết đơn hàng, lịch sử thay đổi trạng thái
  - `Confirm(int id)` - Xác nhận đơn hàng (Pending → Confirmed)
  - `Processing(int id)` - Chuyển sang xử lý (Confirmed → Processing)
  - `Shipped(int id)` - Đánh dấu đã giao hàng (Processing → Shipped)
  - `Delivered(int id)` - Xác nhận đã nhận hàng (Shipped → Delivered)
  - `Returned(int id)` - Xử lý trả hàng
  - `Refunded(int id)` - Hoàn tiền
  - `Cancel(int id)` - Hủy đơn hàng
  - `Delete(int id)` - Soft delete đơn hàng
  - `History(int id)` - Xem lịch sử thay đổi trạng thái
- **Đặc biệt:** Mỗi thay đổi trạng thái đều ghi vào `OrderStatusHistory` với thông tin ai thực hiện và ghi chú

**`UsersController.cs`**
- **Chức năng:** Quản lý người dùng (chỉ Admin)
- **Actions:**
  - `Index()` - Danh sách khách hàng
  - `Administrators()` - Danh sách Admin và Staff
  - `Create()` - Form tạo user mới
  - `Create(UserViewModel)` - Xử lý POST: tạo user, gán role, gửi email mật khẩu tạm
  - `Edit(string id)` - Form sửa user
  - `Details(string id)` - Chi tiết user
  - `Lock(string id)` - Khóa tài khoản
  - `Unlock(string id)` - Mở khóa tài khoản
  - `Delete(string id)` - Soft delete user
- **Đặc biệt:** 
  - Sử dụng `PasswordGenerator` để tạo mật khẩu mạnh
  - Gửi email mật khẩu tạm qua `EmailService`
  - Chặn admin tự xóa/chặn chính mình
  - Có filter `AdminAuthorizationAttribute` bảo vệ kỹ

**`CouponsController.cs`**
- **Chức năng:** Quản lý mã giảm giá
- **Actions:** CRUD đầy đủ, generate code tự động
- **Đặc biệt:** Validate điều kiện áp dụng, thời hạn, usage limit

**`BannersController.cs`**
- **Chức năng:** Quản lý banner quảng cáo trên trang chủ
- **Actions:** CRUD, upload ảnh, sắp xếp thứ tự hiển thị

**`NewsController.cs`**
- **Chức năng:** Quản lý tin tức/bài viết blog
- **Actions:** CRUD, publish/unpublish, đánh dấu featured

**`NewsCategoryController.cs`**
- **Chức năng:** Quản lý danh mục tin tức
- **Actions:** CRUD đầy đủ

**`PaymentsController.cs`**
- **Chức năng:** Xem lịch sử thanh toán
- **Actions:** `Index()` - Danh sách payment với filter, `Details(int id)` - Chi tiết giao dịch

**`ProfileController.cs`**
- **Chức năng:** Quản lý profile admin/staff
- **Actions:** 
  - `Index()` - Thông tin profile
  - `ChangePassword()` - Đổi mật khẩu
  - `Email()` - Quản lý email
  - `TwoFactorAuthentication()` - Cấu hình 2FA
  - `EnableAuthenticator()` - Kích hoạt authenticator app
  - `Disable2fa()` - Tắt 2FA
  - `ShowRecoveryCodes()` - Hiển thị recovery codes

**`TrashController.cs`**
- **Chức năng:** Xem và khôi phục các bản ghi đã soft delete
- **Actions:** `Index()` - Danh sách items đã xóa, `Restore(int id, string type)` - Khôi phục

##### 4.1.2. Phân quyền

- **Mặc định:** Tất cả controller có `[Authorize(Roles = "Admin,Staff")]` → Admin và Staff đều truy cập được
- **Ngoại lệ:** `UsersController` có thêm `[Authorize(Roles = "Admin")]` + `[AdminAuthorizationAttribute]` → chỉ Admin

##### 4.1.3. Views & Assets

- **49 Razor views** theo chuẩn MVC pattern:
  - Mỗi controller có các view: `Index.cshtml`, `Create.cshtml`, `Edit.cshtml`, `Details.cshtml`, `Delete.cshtml`
  - Layout riêng: `_AdminLayout.cshtml` tách biệt UI quản trị với UI khách hàng
  - Partial views: `_CouponForm.cshtml`, `_CouponScripts.cshtml` để tái sử dụng

- **Assets:**
  - `Assets/css/switches.css` - Style cho toggle switch đẹp
  - `Assets/js/admin-slug.js` - JavaScript tự động tạo slug từ tên (dùng cho Product, Category, News)

##### 4.1.4. ViewModels (13 viewmodels)

- `BannerViewModel` - Form banner quảng cáo
- `CategoryViewModel` - Form danh mục sản phẩm
- `CouponViewModel` - Form mã giảm giá
- `DashboardViewModel` - Dữ liệu dashboard
- `NewsCategoryViewModel` - Form danh mục tin tức
- `NewsListViewModel` - Danh sách tin tức với filter
- `NewsViewModel` - Form tin tức/bài viết
- `OrderListViewModel` - Danh sách đơn hàng với filter
- `OrderStatusHistoryViewModel` - Lịch sử thay đổi trạng thái đơn hàng
- `OrderViewModel` - Chi tiết đơn hàng
- `ProductViewModel` - Form sản phẩm
- `ProfileViewModel` - Form quản lý profile
- `UserViewModel` - Form user
- `Trash/TrashItemViewModel` - ViewModel cho item trong thùng rác
- `Trash/TrashListViewModel` - Danh sách items đã xóa

#### 4.2. Customer Area - Khu vực khách hàng

**Mục đích:** Cung cấp trải nghiệm mua sắm cho khách hàng: xem sản phẩm, thêm giỏ hàng, thanh toán, xem lịch sử đơn.

##### 4.2.1. Controllers chi tiết (9 controllers)

**`HomeController.cs`**
- **Chức năng:** Trang chủ của website
- **Actions:**
  - `Index()` - Hiển thị:
    - Banner quảng cáo (từ bảng `Banners`, `IsActive = true`)
    - Sản phẩm nổi bật (featured products)
    - Sản phẩm mới nhất
    - Mã giảm giá đang áp dụng (active coupons)
- **Dependencies:** `ApplicationDbContext`, `ICacheService` (cache featured products)

**`ProductsController.cs`**
- **Chức năng:** Danh sách sản phẩm với filter và search
- **Actions:**
  - `Index(string? categorySlug, string? sortBy, int page = 1)` - Danh sách sản phẩm:
    - Filter theo danh mục (categorySlug)
    - Sắp xếp: giá tăng/giảm, mới nhất, bán chạy
    - Phân trang
    - Search theo tên sản phẩm
- **Dependencies:** `IProductRepository`, `ApplicationDbContext`

**`ProductDetailsController.cs`**
- **Chức năng:** Chi tiết sản phẩm
- **Actions:**
  - `Index(string slug)` - Hiển thị:
    - Thông tin sản phẩm đầy đủ
    - Gallery ảnh (ảnh chính + thumbnails)
    - Thông số kỹ thuật (Weight, GripSize, Material)
    - Sản phẩm liên quan (cùng danh mục)
    - Tăng `ViewCount` khi xem
- **Dependencies:** `ApplicationDbContext`, `ICacheService`

**`CartItemsController.cs`**
- **Chức năng:** Xử lý giỏ hàng qua AJAX
- **Actions:**
  - `Index()` - Trang giỏ hàng: hiển thị danh sách items, tổng tiền, form áp dụng coupon
  - `AddToCart(int productId, int quantity)` - Thêm sản phẩm vào giỏ (AJAX POST)
  - `UpdateQuantity(int cartItemId, int quantity)` - Cập nhật số lượng (AJAX POST)
  - `Remove(int cartItemId)` - Xóa item khỏi giỏ (AJAX POST)
  - `ApplyCoupon(string code)` - Áp dụng mã giảm giá (AJAX POST)
  - `RemoveCoupon()` - Xóa mã giảm giá (AJAX POST)
- **Đặc biệt:** 
  - Hỗ trợ cả user đã login (lưu vào DB) và guest (lưu vào session)
  - Khi user đăng nhập, `CartService.MergeCartAsync()` sẽ gộp giỏ hàng session vào giỏ hàng user
- **Dependencies:** `ICartService`, `ICouponService`, `ApplicationDbContext`

**`CheckoutController.cs`**
- **Chức năng:** Trang thanh toán và xử lý đặt hàng
- **Authorization:** `[Authorize]` - Bắt buộc đăng nhập
- **Actions:**
  - `Index()` - Form thanh toán:
    - Load thông tin user từ profile
    - Load các sản phẩm đã chọn từ `CartService.GetSelectedCartItems()`
    - Tính toán SubTotal, Discount (từ coupon), ShippingFee, Total
    - Nếu không có item nào được chọn → redirect về giỏ hàng
  - `PlaceOrder(CheckoutViewModel model)` - Xử lý đặt hàng (POST):
    - Validate ModelState và sanitize input (`InputValidationHelper`)
    - Kiểm tra tồn kho
    - Dùng transaction để tạo `Order`, `OrderDetails`, `Payment`
    - Nếu COD: trừ stock, xóa cart items, set Order status `Pending`, Payment `Pending`, redirect `OrderSuccess`
    - Nếu thanh toán online: tạo Payment `Pending`, redirect sang cổng thanh toán
  - `OrderSuccess(int orderId)` - Trang xác nhận đặt hàng thành công
- **Dependencies:** `ICartService`, `ICouponService`, `ApplicationDbContext`, `InputValidationHelper`

**`OrderHistoryController.cs`**
- **Chức năng:** Lịch sử đơn hàng của user
- **Actions:**
  - `Index()` - Danh sách tất cả đơn hàng của user hiện tại
  - `Details(int id)` - Chi tiết đơn hàng, lịch sử thay đổi trạng thái
- **Lưu ý:** Hiện tự kiểm tra `userId`, nên bổ sung `[Authorize]` để middleware xử lý đồng nhất
- **Dependencies:** `ApplicationDbContext`

**`CouponHistoryController.cs`**
- **Chức năng:** Lịch sử mã giảm giá đã sử dụng
- **Actions:**
  - `Index()` - Danh sách coupon đã dùng của user hiện tại
- **Lưu ý:** Tương tự `OrderHistoryController`, nên bổ sung `[Authorize]`
- **Dependencies:** `ApplicationDbContext`

**`NewsController.cs`**
- **Chức năng:** Tin tức và bài viết
- **Actions:**
  - `Index()` - Danh sách tin tức với pagination
  - `Details(string slug)` - Chi tiết bài viết, tăng `ViewCount`
- **Dependencies:** `ApplicationDbContext`

**`MomoController.cs`**
- **Chức năng:** Xử lý thanh toán qua MoMo
- **Actions:**
  - `CreatePaymentUrl(int orderId)` - Tạo URL thanh toán MoMo, redirect khách hàng đến cổng thanh toán
  - `PaymentCallback()` - Xử lý callback từ MoMo:
    - Xác thực checksum
    - Cập nhật Payment status (Success/Failed)
    - Nếu thành công: trừ stock, xóa cart items, cập nhật Order status
    - Redirect đến `PaymentSuccess` hoặc `PaymentFailed`
  - `PaymentSuccess(int orderId)` - Trang thanh toán thành công
  - `PaymentFailed()` - Trang thanh toán thất bại
- **Đặc biệt:** Sử dụng lock mechanism để tránh race condition khi xử lý callback và cập nhật stock
- **Dependencies:** `IConfiguration`, `ApplicationDbContext`, `IHttpClientFactory`, `ILogger<MomoController>`

**Lưu ý:** Chức năng thanh toán online (MoMo) được tích hợp vào `CheckoutController`; không có controller riêng cho VNPAY.

##### 4.2.2. Views & Assets

- **15 Razor views:**
  - `Home/Index.cshtml` - Trang chủ với banner, sản phẩm nổi bật
  - `Products/Index.cshtml` - Danh sách sản phẩm với filter sidebar
  - `ProductDetails/Index.cshtml` - Chi tiết sản phẩm với gallery
  - `CartItems/Index.cshtml` - Trang giỏ hàng
  - `Checkout/Index.cshtml` - Form thanh toán
  - `Checkout/OrderSuccess.cshtml` - Xác nhận đặt hàng
  - `OrderHistory/Index.cshtml` - Lịch sử đơn hàng
  - `OrderHistory/Details.cshtml` - Chi tiết đơn hàng
  - `CouponHistory/Index.cshtml` - Lịch sử coupon
  - `News/Index.cshtml` - Danh sách tin tức
  - `News/Details.cshtml` - Chi tiết tin tức
  - `Momo/PaymentSuccess.cshtml` - Thanh toán thành công
  - `Momo/PaymentFailed.cshtml` - Thanh toán thất bại
  - Layout chung: `_Layout.cshtml` từ `Views/Shared/`

- **Assets:**
  - `Assets/css/animation.css` - CSS cho các hiệu ứng animation, transition
  - `Assets/css/boostrap.min.css` - Bootstrap CSS (đã được sửa các cảnh báo tương thích)
  - `Assets/css/custom.css` - CSS tùy chỉnh cho Customer Area
  - `Assets/js/` - Đã trống (các file Angular và JavaScript không dùng đã được xóa)

##### 4.2.3. ViewModels (11 viewmodels)

- `CartViewModel` - Dữ liệu giỏ hàng: items, subtotal, discount, total
- `CheckoutViewModel` - Form checkout: thông tin giao hàng, phương thức thanh toán
- `ProductListViewModel` - Danh sách sản phẩm với pagination, filter
- `ProductDetailViewModel` - Chi tiết sản phẩm: thông tin, ảnh, sản phẩm liên quan
- `CouponHistoryViewModel` - Lịch sử mã giảm giá đã sử dụng
- `CategoryViewModel` - Dữ liệu danh mục sản phẩm
- `DashboardViewModel` - Dữ liệu dashboard khách hàng
- `NewsViewModels` - ViewModels cho tin tức/bài viết
- `OrderListViewModel` - Danh sách đơn hàng với filter
- `OrderViewModel` - Chi tiết đơn hàng
- `ProductViewModel` - ViewModel cho sản phẩm

#### 4.3. Identity Area
- Scaffold từ ASP.NET Identity (59 file) bao gồm Login, Register, ForgotPassword, Manage Account, 2FA.
- Đã bật confirm email, reset password, lockout, quản lý MFA (Authenticator app, recovery codes).

---

### 5. Tầng dữ liệu & dịch vụ chi tiết

#### 5.1. Entities (`Models/Entities/`)

**Mục đích:** Định nghĩa các class entity được EF Core map sang bảng trong database.

**Các entity chính (17 entities):**

- **`BaseEntity.cs`** - Base class cung cấp:
  - `CreatedAt` (DateTime) - Thời điểm tạo, tự động set khi tạo
  - `UpdatedAt` (DateTime) - Thời điểm cập nhật, tự động cập nhật khi sửa
  - `IsDeleted` (bool) - Cờ xóa mềm
  - Method `UpdateTimestamps()` để set/update thời gian

- **`User.cs`** - Kế thừa `IdentityUser`, thêm:
  - `FullName` - Họ tên đầy đủ
  - `Address` - Địa chỉ
  - `IsDeleted` - Xóa mềm
  - `LastLoginAt` - Lần đăng nhập gần nhất
  - Navigation properties: `Orders`, `CartItems`, `LoginAttempts`, `UserTwoFactor`

- **`Product.cs`** - Thông tin sản phẩm:
  - `Name`, `Slug`, `Description`, `Price`, `DiscountPrice`
  - `Stock` - Tồn kho
  - `Brand`, `Weight`, `GripSize`, `Material` - Thông số kỹ thuật
  - `CategoryId` - FK đến Category
  - `IsActive`, `IsFeatured`, `ViewCount`
  - Navigation: `Category`, `Images`, `OrderDetails`, `CartItems`

- **`ProductImage.cs`** - Ảnh sản phẩm:
  - `ProductId` - FK đến Product
  - `ImageUrl` - URL ảnh trên Cloudinary
  - `CloudinaryPublicId` - ID để xóa ảnh trên Cloudinary
  - `DisplayOrder`, `IsPrimary`, `AltText`

- **`Category.cs`** - Danh mục sản phẩm:
  - `Name`, `Slug`, `Description`
  - `IsActive`, `DisplayOrder`
  - Navigation: `Products`

- **`CartItem.cs`** - Mục trong giỏ hàng:
  - `UserId` (nullable) - FK đến User (nếu đã login)
  - `SessionId` (nullable) - ID session (nếu chưa login)
  - `ProductId` - FK đến Product
  - `Quantity`, `UnitPrice` (snapshot giá tại thời điểm thêm vào giỏ)

- **`Order.cs`** - Đơn hàng:
  - `OrderNumber` - Mã đơn duy nhất
  - `UserId` - FK đến User
  - `SubTotal`, `ShippingFee`, `Total`, `DiscountAmount`
  - `CouponId` (nullable) - FK đến Coupon
  - `Status` - Trạng thái đơn hàng
  - Thông tin khách snapshot: `CustomerName`, `CustomerEmail`, `CustomerPhone`, `ShippingAddress`, `Note`
  - `OrderDate`
  - Navigation: `User`, `OrderDetails`, `Payments`, `OrderStatusHistories`, `Coupon`

- **`OrderDetail.cs`** - Chi tiết đơn hàng:
  - `OrderId`, `ProductId` - FK
  - Snapshot: `ProductName`, `ProductImage`, `UnitPrice`
  - `Quantity`, `Discount`, `Total`

- **`Payment.cs`** - Thanh toán:
  - `OrderId` - FK đến Order
  - `PaymentMethod` - COD hoặc MoMo
  - `Amount`, `Status`
  - `TransactionId`, `GatewayResponse`, `FailureReason`
  - `PaymentDate`

- **`OrderStatusHistory.cs`** - Lịch sử thay đổi trạng thái:
  - `OrderId` - FK đến Order
  - `OldStatus`, `NewStatus`
  - `ChangedBy` - User ID hoặc "System"
  - `ChangedAt`, `Note`

- **`Coupon.cs`** - Mã giảm giá:
  - `Code` - Mã coupon (unique)
  - `Name`, `Description`
  - `DiscountType` - Percentage hoặc FixedAmount
  - `DiscountValue`, `MaximumDiscountAmount`, `MinimumOrderAmount`
  - `StartDate`, `EndDate`
  - `UsageLimit`, `UsageLimitPerUser`
  - `IsActive`, `IsPublic`

- **`CouponUsage.cs`** - Lịch sử sử dụng coupon:
  - `CouponId`, `UserId`, `OrderId` - FK
  - `DiscountAmount`, `UsedAt`

- **`Banner.cs`** - Banner quảng cáo:
  - `Title`, `ImageUrl`, `LinkUrl`
  - `DisplayOrder`, `IsActive`

- **`News.cs`** - Tin tức:
  - `Title`, `Slug`, `Content`, `ThumbnailUrl`
  - `CategoryId`, `AuthorId` - FK
  - `IsPublished`, `IsFeatured`, `ViewCount`

- **`NewsCategory.cs`** - Danh mục tin tức:
  - `Name`, `Slug`, `Description`
  - `DisplayOrder`, `IsActive`

- **`LoginAttempt.cs`** - Log đăng nhập:
  - `UserId` (nullable), `Username`
  - `IpAddress`, `UserAgent`
  - `IsSuccessful`, `AttemptAt`

- **`UserTwoFactor.cs`** - Cấu hình 2FA:
  - `UserId` - FK đến User (one-to-one)
  - `SecretKey`, `Method`, `BackupCodes`

#### 5.2. DbContext (`Data/ApplicationDbContext.cs`)

**Mục đích:** Quản lý kết nối database và cấu hình EF Core.

**Chức năng chính:**
- Kế thừa `DbContext` và `IdentityDbContext<User, IdentityRole, string>`
- Khai báo tất cả `DbSet<T>` cho các entity
- **`OnModelCreating()`** - Cấu hình Fluent API:
  - Relationships: `HasOne()`, `HasMany()`, `WithOne()`, `WithMany()`
  - Delete behaviors: `OnDelete(DeleteBehavior.Restrict/Cascade/SetNull)`
  - Indexes: `HasIndex()` cho các cột thường query
  - Default values: `HasDefaultValue()`
  - Query filters: `HasQueryFilter(e => !e.IsDeleted)` cho soft delete
- **`SaveChangesAsync()`** override:
  - Tự động set `CreatedAt` khi tạo entity mới
  - Tự động update `UpdatedAt` khi sửa entity
  - Gọi `UpdateTimestamps()` cho các entity kế thừa `BaseEntity`

**Migrations:**
- Thư mục `Migrations/` (ở root dự án) chứa 37 migration files
- Mỗi migration có `.cs` (code) và `.Designer.cs` (metadata)
- `ApplicationDbContextModelSnapshot.cs` - Snapshot hiện tại của model

#### 5.3. Repositories - Data Access Layer

**Mục đích:** Pattern Repository để tách biệt logic truy vấn database khỏi business logic.

**`IGenericRepository<T>.cs`** - Interface generic repository:
- `GetAll()` - Lấy tất cả
- `GetById(int id)` - Lấy theo ID
- `Find(Expression<Func<T, bool>> predicate)` - Tìm theo điều kiện
- `Add(T entity)` - Thêm mới
- `Update(T entity)` - Cập nhật
- `Delete(T entity)` - Xóa
- `SaveChangesAsync()` - Lưu thay đổi

**`GenericRepository<T>.cs`** - Triển khai:
- Sử dụng `ApplicationDbContext` để truy vấn
- Tự động áp dụng query filter (soft delete)
- Có thể dùng `IgnoreQueryFilters()` để lấy cả bản ghi đã xóa

**`IProductRepository.cs`** - Interface repository sản phẩm:
- `GetBySlugAsync(string slug)` - Lấy sản phẩm theo slug
- `GetFeaturedProductsAsync(int count)` - Lấy sản phẩm featured
- `GetByCategoryAsync(int categoryId, int page, int pageSize)` - Lấy theo danh mục với pagination
- `SearchAsync(string keyword)` - Tìm kiếm sản phẩm
- `GetRelatedProductsAsync(int productId, int count)` - Lấy sản phẩm liên quan

**`ProductRepository.cs`** - Triển khai:
- Include navigation properties (`Category`, `Images`)
- Filter theo `IsActive`, `IsDeleted`
- Sắp xếp, phân trang

**`IOrderRepository.cs`** - Interface repository đơn hàng:
- `GetByUserIdAsync(string userId)` - Lấy đơn hàng của user
- `GetByStatusAsync(string status)` - Lấy theo trạng thái
- `GetByDateRangeAsync(DateTime start, DateTime end)` - Lấy theo khoảng thời gian
- `GetStatisticsAsync()` - Thống kê đơn hàng (tổng doanh thu, số đơn, ...)

**`OrderRepository.cs`** - Triển khai:
- Include navigation properties (`User`, `OrderDetails`, `Payments`)
- Filter phức tạp, sắp xếp, phân trang

#### 5.4. Services - Business Logic Layer

**Mục đích:** Chứa logic nghiệp vụ, tách biệt khỏi Controller và Data Access.

**`ICartService.cs` & `CartService.cs`** - Quản lý giỏ hàng:
- `GetOrCreateCartSessionId()` - Lấy hoặc tạo session ID cho guest
- `GetCurrentCartSessionId()` - Lấy session ID hiện tại (có thể null)
- `MergeCartAsync(string userId)` - **Chức năng quan trọng:** Gộp giỏ hàng từ session vào giỏ hàng của user sau khi đăng nhập
- `SetAppliedCouponCode(string code)` - Lưu mã coupon đã áp dụng vào session
- `GetAppliedCouponCode()` - Lấy mã coupon từ session
- `SetSelectedCartItems(IEnumerable<int> cartItemIds)` - Lưu danh sách items đã chọn để checkout
- `GetSelectedCartItems()` - Lấy danh sách items đã chọn
- **Dependencies:** `IHttpContextAccessor` (để truy cập session), `ApplicationDbContext`

**`ICouponService.cs` & `CouponService.cs`** - Quản lý mã giảm giá:
- `ValidateCouponAsync(string code, string userId, decimal orderTotal)` - Validate coupon:
  - Kiểm tra coupon tồn tại và `IsActive = true`
  - Kiểm tra thời hạn (`StartDate` ≤ now ≤ `EndDate`)
  - Kiểm tra `MinimumOrderAmount` ≤ `orderTotal`
  - Kiểm tra `UsageLimit` (tổng số lần dùng toàn hệ thống)
  - Kiểm tra `UsageLimitPerUser` (số lần user đã dùng)
  - Trả về `CouponValidationResult` với thông tin lỗi nếu không hợp lệ
- `ApplyCouponToOrder(Coupon coupon, decimal orderTotal)` - Tính số tiền giảm:
  - Nếu Percentage: `discount = orderTotal * DiscountValue / 100`, giới hạn bởi `MaximumDiscountAmount`
  - Nếu FixedAmount: `discount = DiscountValue`
- **Dependencies:** `ApplicationDbContext`

**`ICloudinaryService.cs` & `CloudinaryService.cs`** - Quản lý ảnh:
- `UploadImageAsync(IFormFile file, string folder)` - Upload ảnh lên Cloudinary:
  - Validate file (size, extension)
  - Upload lên Cloudinary
  - Trả về `ImageUrl` và `CloudinaryPublicId`
- `DeleteImageAsync(string publicId)` - Xóa ảnh trên Cloudinary
- **Dependencies:** `Cloudinary` SDK, `IConfiguration`

**`IEmailService.cs` & `EmailService.cs`** - Gửi email:
- `SendEmailAsync(string to, string subject, string body)` - Gửi email đơn giản
- `SendPasswordResetEmailAsync(string to, string resetLink)` - Gửi email reset password
- `SendOrderConfirmationEmailAsync(string to, Order order)` - Gửi email xác nhận đơn hàng
- `SendTemporaryPasswordEmailAsync(string to, string password)` - Gửi email mật khẩu tạm (khi admin tạo user)
- **Dependencies:** `IEmailSender`, `EmailSettings`

**`EmailSender.cs`** - Triển khai `IEmailSender`:
- Gửi email qua SMTP hoặc SendGrid API
- Cấu hình từ `EmailSettings`

**`ICacheService.cs` & `MemoryCacheService.cs`** - Cache service:
- `GetOrCreate<T>(string key, Func<T> factory, TimeSpan? expiration)` - Lấy từ cache hoặc tạo mới:
  - Nếu có trong cache → trả về
  - Nếu không → gọi `factory()` để tạo, lưu vào cache, trả về
- `Remove(string key)` - Xóa khỏi cache
- `Clear()` - Xóa toàn bộ cache
- **Dependencies:** `IMemoryCache`

**`ICacheInvalidationService.cs` & `CacheInvalidationService.cs`** - Invalidate cache:
- `InvalidateDashboardCache()` - Xóa cache dashboard khi có thay đổi dữ liệu
- `InvalidateProductCache(int? productId)` - Xóa cache sản phẩm
- `InvalidateCategoryCache(int? categoryId)` - Xóa cache danh mục
- **Dependencies:** `ICacheService`

**`CacheKeys.cs`** - Định nghĩa các key cache:
- `DashboardStats` - Key cho thống kê dashboard
- `DashboardRecentOrders` - Key cho đơn hàng gần đây
- `FeaturedProducts` - Key cho sản phẩm featured
- `Category_{categoryId}` - Key cho danh mục

*(Không còn interface dành riêng cho VNPAY; thanh toán online được xử lý qua gateway hiện tại như MoMo.)*

#### 5.5. Helpers - Utility Functions

**Mục đích:** Các hàm tiện ích tái sử dụng trong toàn bộ ứng dụng.

**`InputValidationHelper.cs`** - Validate và sanitize input:
- `ValidateVietnamesePhoneNumber(string phoneNumber)` - Validate số điện thoại VN (regex pattern)
- `ValidateEmail(string email)` - Validate email format
- `SanitizeString(string input)` - Loại bỏ HTML tags, script để chống XSS
- `ValidateName(string name)` - Validate tên (không chứa ký tự đặc biệt)
- `ValidateAddress(string address)` - Validate địa chỉ
- **Mục đích:** Bảo vệ chống XSS, SQL injection, input không hợp lệ

**`CartCalculationHelper.cs`** - Tính toán giỏ hàng:
- `CalculateSubTotal(IEnumerable<CartItem> items)` - Tổng giá trị hàng hóa
- `CalculateDiscount(decimal subTotal, Coupon coupon)` - Tính số tiền giảm từ coupon
- `CalculateTotal(decimal subTotal, decimal discount, decimal shippingFee)` - Tổng cuối cùng
- **Mục đích:** Tập trung logic tính toán, đảm bảo nhất quán

**`PasswordGenerator.cs`** - Tạo mật khẩu:
- `GenerateStrongPassword(int length = 12)` - Tạo mật khẩu mạnh ngẫu nhiên:
  - Chứa chữ hoa, chữ thường, số, ký tự đặc biệt
  - Độ dài mặc định 12 ký tự
- **Mục đích:** Dùng khi admin tạo user mới, gửi mật khẩu tạm qua email

**`SlugGenerator.cs`** - Tạo slug URL-friendly:
- `GenerateSlug(string text)` - Chuyển đổi text thành slug:
  - Bỏ dấu tiếng Việt
  - Thay khoảng trắng bằng dấu gạch ngang
  - Chuyển thành chữ thường
  - Loại bỏ ký tự đặc biệt
- **Mục đích:** Tạo URL thân thiện SEO cho Product, Category, News

**`FileUploadHelper.cs`** - Upload file:
- `UploadFileAsync(IFormFile file, string folder)` - Upload file lên server
- `DeleteFile(string filePath)` - Xóa file
- **Mục đích:** Xử lý upload file thông thường (không phải ảnh)

**`FileValidationHelper.cs`** - Validate file:
- `ValidateImageFile(IFormFile file, int maxSizeMB = 5)` - Validate ảnh:
  - Kiểm tra extension (jpg, jpeg, png, gif, webp)
  - Kiểm tra size (mặc định tối đa 5MB)
  - Kiểm tra MIME type
- `ValidateFileExtension(string fileName, string[] allowedExtensions)` - Validate extension
- **Mục đích:** Đảm bảo file upload hợp lệ, an toàn

**`PaginationHelper.cs`** - Phân trang:
- `CalculateSkip(int page, int pageSize)` - Tính số bản ghi bỏ qua
- `CalculateTotalPages(int totalItems, int pageSize)` - Tính tổng số trang
- **Mục đích:** Tập trung logic phân trang

**`CloudinaryHelper.cs`** - Helper cho Cloudinary:
- Các hàm tiện ích cho thao tác với Cloudinary API

**`Filters/AdminAuthorizationAttribute.cs`** - Custom authorization filter:
- Kiểm tra user đã đăng nhập
- Kiểm tra claim `"role" == "Admin"` hoặc `IsInRole("Admin")`
- Log lại lý do từ chối nếu không đủ quyền
- Redirect đến trang Login hoặc AccessDenied
- **Mục đích:** Bảo vệ các controller chỉ dành cho Admin

**`Filters/AdminTwoFactorEnforcementFilter.cs`** - Filter bắt buộc 2FA:
- Kiểm tra Admin đã bật 2FA chưa
- Nếu chưa → redirect đến trang cấu hình 2FA
- **Mục đích:** Tăng cường bảo mật cho tài khoản Admin

**`Filters/PasswordExpirationFilter.cs`** - Filter kiểm tra mật khẩu hết hạn:
- Kiểm tra mật khẩu đã hết hạn chưa (nếu có cấu hình)
- Nếu hết hạn → yêu cầu đổi mật khẩu
- **Mục đích:** Bảo mật, yêu cầu đổi mật khẩu định kỳ

#### 5.6. Middleware - Cross-cutting Concerns

**Mục đích:** Xử lý các vấn đề chung cho toàn bộ request pipeline.

**`GlobalExceptionHandlerMiddleware.cs`** - Xử lý exception toàn cục:
- Bắt tất cả exception chưa được xử lý
- Log chi tiết exception (message, stack trace, request info)
- Trả về trang lỗi thân thiện cho user
- **Production:** Ẩn stack trace để không lộ thông tin nhạy cảm
- **Development:** Hiển thị đầy đủ thông tin để debug
- **Dependencies:** `ILogger<GlobalExceptionHandlerMiddleware>`

**`RateLimitMiddleware.cs`** - Giới hạn request:
- Đếm số lượng request theo IP và endpoint
- Giới hạn 50 request/phút cho tất cả endpoint
- Giới hạn 5 request/phút cho login/register endpoint
- Nếu vượt quá → trả về HTTP 429 (Too Many Requests)
- **Mục đích:** Chống brute-force, DDoS, abuse API
- **Dependencies:** `IConfiguration` (để đọc cấu hình rate limit)

---

### 6. Luồng nghiệp vụ

#### 6.1. Luồng khách hàng (mua hàng)
1. **Khám phá sản phẩm**
   - `Home/Index`: banner + sản phẩm nổi bật.
   - `Products/Index`: danh sách có filter/sort/pagination.
   - `ProductDetails/Index`: mô tả, ảnh, sản phẩm liên quan.
2. **Thêm vào giỏ**
   - JS gọi `CartItemsController` (AJAX). Nếu chưa đăng nhập, cart gắn với SessionId (guest cart).
   - Khi user đăng ký mới, cart guest sẽ được chuyển sang tài khoản mới.
   - Khi user đã có sẵn cart đăng nhập lại, cart guest không được cộng dồn mà sẽ được clear sau khi merge logic chạy.
3. **Chuẩn bị checkout**
   - `CheckoutController.Index` đọc `SelectedCartItemIds`, load thông tin sản phẩm + profile user, tính toán SubTotal/Discount/Total.
   - Nếu không có item được chọn → redirect về giỏ hàng.
4. **Đặt hàng (`CheckoutController.PlaceOrder`)**
   - Validate ModelState + sanitize input (`InputValidationHelper`).
   - Dùng `ExecutionStrategy` + transaction để insert `Order`, `OrderDetails`, `Payment`.
   - COD: trừ stock, xoá cart items, set Order status `Pending`, Payment `Pending`, redirect `OrderSuccess`.
   - Nếu thanh toán online (MoMo): tạo Payment `Pending`, redirect sang cổng thanh toán tương ứng.
5. **Hoàn tất**
   - `OrderSuccess` hiển thị thông tin đơn đã đặt.
   - Callback từ cổng thanh toán (MoMo) được `MomoController` xử lý, xác thực checksum, cập nhật Payment status.
6. **Hậu mãi**
   - `OrderHistoryController`: xem danh sách đơn của user (nên thêm `[Authorize]`).
   - `CouponHistoryController`: xem lịch sử coupon đã sử dụng.

#### 6.2. Luồng quản trị
1. **Dashboard**
   - Load dữ liệu cache (doanh thu, đơn mới, người dùng mới, biểu đồ).
   - `ICacheInvalidationService` đảm bảo số liệu luôn mới khi cập nhật dữ liệu gốc.
2. **Quản lý sản phẩm**
   - CRUD sản phẩm với upload ảnh Cloudinary.
   - Quản lý tồn kho, giá khuyến mãi, featured, soft delete và khôi phục (Trash).
3. **Quản lý đơn hàng**
   - Lọc, tìm kiếm, xem chi tiết, đổi trạng thái (Confirm → Processing → Shipped → Delivered → Returned/Refunded/Cancel).
   - Mỗi cập nhật trạng thái ghi `OrderStatusHistory` (ai thực hiện, ghi chú).
4. **Quản lý người dùng**
   - Chỉ Admin truy cập. Tạo user mới (PasswordGenerator + EmailService gửi mật khẩu tạm), gán role, khoá/mở khoá, soft delete.
5. **Quản lý nội dung khác**
   - `Banners`, `News`, `NewsCategory`, `Coupons`, `Payments`, `Profile`, `Trash`… giúp đội ngũ marketing/quản trị vận hành đầy đủ.

---

### 7. Bảo mật & phân quyền

| Hạng mục | Chi tiết |
|---------|----------|
| **Identity & Roles** | `User` kế thừa IdentityUser; roles chính: `Admin`, `Staff`, `Customer`. Claim `"role"` được sử dụng để authorize. |
| **Chính sách đăng nhập** | Password policy mạnh, bắt buộc xác thực email, lockout khi nhập sai nhiều lần. |
| **[Authorize] & filter custom** | Admin area dùng `[Authorize(Roles = "Admin,Staff")]`. `UsersController` có `[Authorize(Roles = "Admin")]` + `AdminAuthorizationAttribute`. Customer controllers nên bổ sung `[Authorize]` khi cần. |
| **CSRF** | `AutoValidateAntiforgeryToken` áp dụng cho toàn bộ action POST. |
| **Session** | Session cookie `HttpOnly`, `SameSite=Lax`, `SecurePolicy=Always` ở production (Development: `SameAsRequest`). |
| **Rate limiting** | `RateLimitMiddleware` + `UseRateLimiting()` giới hạn 50 request/phút chung và 5 request/phút với login/register/forgot password để chống brute-force. |
| **Exception handling** | `GlobalExceptionHandler` log đầy đủ nhưng hiển thị thông báo thân thiện, tránh lộ stack trace ở production. |

---

### 8. Hướng dẫn mở rộng & bảo trì

1. **Seed dữ liệu mặc định**
   - Tạo `RoleSeeder`/`DbInitializer` để tự động tạo roles + user admin.
   - Gọi seeder ngay sau khi app khởi động (trong `Program.cs`).
2. **Chuẩn hoá `[Authorize]`**
   - Thêm attribute cho `OrderHistoryController`, `CouponHistoryController`, `ProfileController` (nếu có) để middleware xử lý truy cập trái phép.
3. **Đơn giản hoá `AdminAuthorizationAttribute` (tuỳ chọn)**
   - Nếu không cần logic bổ sung, có thể chỉ dùng `[Authorize(Roles = "Admin")]`. Ngược lại, giữ filter để log hoặc tuỳ biến message.
4. **Tài liệu & sơ đồ**
   - Khi thêm module mới (Review, Blog nâng cao, Loyalty), cập nhật file này cùng các tài liệu trong `docs/`.
   - Khuyến khích bổ sung sơ đồ sequence UML cho các luồng phức tạp (Checkout, OrderStatusFlow, UserCreation) để onboarding nhanh.
5. **Giám sát hiệu năng**
   - Dùng `ICacheInvalidationService` đúng lúc để tránh dữ liệu cache bị cũ.
   - Theo dõi log middleware rate limit để tinh chỉnh ngưỡng phù hợp lưu lượng thực tế.

---

### 9. Kiểm thử & triển khai

- **Kiểm thử thủ công**
  - Admin: CRUD sản phẩm, cập nhật trạng thái đơn, tạo coupon, tạo user.
  - Customer: đăng ký + xác thực email, thêm giỏ hàng, checkout COD/thanh toán online, xem lịch sử đơn/coupon.
  - Bảo mật: thử truy cập trang Admin khi chưa đăng nhập/không đủ quyền, thử POST không có antiforgery token, thử vượt rate limit.

- **Kiểm thử tự động (đề xuất)**
  - Unit test cho `CartService`, `CouponService`, `OrderRepository`.
  - Integration test `CheckoutController` với InMemoryDatabase để đảm bảo transaction và validation hoạt động đúng.

- **Triển khai**
  - `dotnet publish -c Release`.
  - Cập nhật `appsettings.Production.json` với connection string, SMTP, Cloudinary, OAuth, cấu hình cổng thanh toán (MoMo).
  - Triển khai lên IIS/Nginx hoặc container; đảm bảo HTTPS và thêm security headers tương ứng nếu proxy phía trước chưa cấu hình.

---

### 10. Phụ lục số liệu (thời điểm hiện tại)

- Controllers: **21** (12 Admin + 9 Customer)  
- Views: **64** (49 Admin + 15 Customer)  
- Entities: **17**  
- ViewModels: **24** (13 Admin + 11 Customer)  
- Services: **15** (4 interface + 5 implementation + 5 caching + 1 model)  
- Repositories: **6**  
- Helpers: **9**  
- Middleware: **3**  
- Configurations: **4**  
- ViewComponents: **2**  
- Migrations: **37**  
- Documentation: **10**

> Các con số này có thể thay đổi khi dự án phát triển. Hãy cập nhật tài liệu ngay khi thêm module mới hoặc chỉnh sửa kiến trúc quan trọng để đội ngũ luôn có nguồn tham chiếu chính xác.

---

### 11. Checklist onboarding nhanh

| Bước | Hành động | Kết quả mong đợi |
|------|-----------|------------------|
| 1 | Cài .NET SDK 9, SQL Server, Node.js/Yarn | Máy dev đáp ứng yêu cầu chạy dự án |
| 2 | `git clone` và `dotnet restore` | Build thành công, không lỗi missing package |
| 3 | Cập nhật `appsettings.*.json` với chuỗi kết nối cá nhân | Ứng dụng kết nối được database |
| 4 | `dotnet ef database update` | Database khớp schema mới nhất |
| 5 | (Tuỳ chọn) `yarn install` trong `Areas/*/Assets` | Asset riêng từng Area build lại thành công |
| 6 | Chạy `dotnet run` hoặc F5 | Ứng dụng mở trên `https://localhost:xxxx` |
| 7 | Tạo tài khoản, xác thực email, thử đăng nhập | Flow Identity hoạt động đúng |
| 8 | Gán role Admin (qua DB hoặc script) để truy cập `/Admin` | Xác nhận phân quyền chuẩn |

---

### 12. Phụ lục tham khảo nhanh

**Đường dẫn hữu ích**
- `docs/DATABASE_SCHEMA.md`: mô tả chi tiết bảng, quan hệ, index.
- `docs/FEATURES*.md`: chia nhỏ theo lĩnh vực (customer experience, cart & checkout, admin content, admin orders & stats, user security).
- `docs/SECURITY_FEATURES.md`: liệt kê mọi lớp bảo vệ (rate limit, CSRF, 2FA, logging, session, cookie).

**Các lệnh thường dùng**
- Build: `dotnet build`, `dotnet publish -c Release`.
- Migration: `dotnet ef migrations add <Name>`, `dotnet ef database update`.
- Chạy test (khi bổ sung): `dotnet test`.
- Bundling asset (nếu tuỳ chỉnh): `yarn build` trong thư mục asset tương ứng (tuỳ script cấu hình).

**Gợi ý đặt câu hỏi**
- Khi không chắc nên chỉnh ở đâu: xem bảng cấu trúc thư mục (mục 3) và dò tiếp trong thư mục tương ứng.
- Khi gặp lỗi DB: kiểm tra `ConnectionStrings`, migration mới nhất, quyền truy cập SQL Server.
- Khi cần thêm dịch vụ DI: vào `Program.cs`, tìm phần đăng ký services (mục 2.1) để giữ cấu trúc đồng nhất.

---

> **Nhắc lại:** Tài liệu này nên được cập nhật đồng thời với mã nguồn. Mỗi thay đổi lớn (module mới, service mới, policy bảo mật mới, quy trình thanh toán mới) cần thêm vào đúng mục hoặc tạo mục mới nếu cần. Giữ tài liệu sống sẽ giúp đội ngũ tiết kiệm nhiều giờ tra cứu và tránh sai lệch giữa thiết kế và triển khai.





