## 1. Trang khách & trải nghiệm mua sắm

### Mục tiêu tài liệu

Tài liệu này dành cho **developer mới tham gia dự án** hoặc **người cần hiểu sâu về business logic** của module trải nghiệm khách hàng. Sau khi đọc, bạn sẽ hiểu rõ:

1. **Giao diện khách hàng:** Khách hàng nhìn thấy gì trên website, cách tương tác
2. **Luồng dữ liệu:** Request đi qua controller nào, view nào, service nào
3. **JavaScript interactions:** Các hàm JS xử lý thao tác (copy mã, thêm giỏ, mua ngay)
4. **Routing & URL:** Cách URL được map đến controller/action

### Cấu trúc tài liệu

- **1.1 - Trang chủ:** Banner, sản phẩm xu hướng, mã giảm giá
- **1.2 - Danh sách sản phẩm:** Filter, sort, pagination
- **1.3 - Chi tiết sản phẩm:** Gallery ảnh, thông tin kỹ thuật, sản phẩm liên quan
- **1.4 - Flow người dùng:** Sơ đồ quy trình từ trang chủ đến checkout
- **1.5 - Troubleshooting & Best Practices:** Các lỗi thường gặp và cách xử lý

### Khái niệm cơ bản cần biết

**1. MVC Pattern:**
- **Model:** Entity classes (Product, Category, Coupon)
- **View:** Razor views (`.cshtml`) render HTML
- **Controller:** Xử lý request, trả về view hoặc JSON

**2. Routing:**
- URL `/` → `HomeController.Index()`
- URL `/product/{slug}` → `ProductDetailsController.Index(string slug)`
- URL `/customer/products?categorySlug=vot` → `ProductsController.Index(string? categorySlug)`

**3. ViewModel:**
- DTO để truyền dữ liệu từ Controller → View
- Khác với Entity (chỉ chứa dữ liệu cần hiển thị)

**4. AJAX:**
- JavaScript gửi request không reload trang
- Response là JSON, JavaScript cập nhật UI động

**5. CSRF Protection:**
- Mọi POST request cần token `__RequestVerificationToken`
- Bảo vệ chống tấn công CSRF

> **Gợi ý:** Mở song song file controller (`.cs`) và view (`.cshtml`) khi đọc tài liệu để dễ hình dung và theo dõi code thực tế.

---

### 1.1. Trang chủ

#### 1.1.0. Tổng quan

**Controller:** `Areas/Customer/Controllers/HomeController.cs`

**Action:** `Task<IActionResult> Index()`

**View:** `Areas/Customer/Views/Home/Index.cshtml`

**URL:** `/` hoặc `/home` (tùy routing)

**Dependencies (được inject qua constructor):**
- `ApplicationDbContext _context` - Truy cập database
- `ICacheService _cache` - Cache dữ liệu để tối ưu
- `ICouponService _couponService` - Lấy danh sách coupon đang còn hiệu lực

#### 1.1.1. Luồng xử lý chi tiết

**Bước 1: User truy cập trang chủ**

- User mở trình duyệt, nhập URL hoặc click vào logo.
- Browser gửi GET request đến `/`.

**Bước 2: Routing**

```csharp
// Trong Program.cs
app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}",
    defaults: new { area = "Customer" }
);
```

- Router điều hướng request đến `Areas/Customer/Controllers/HomeController.Index()`.

**Bước 3: Controller dùng cache để lấy dữ liệu hiển thị**

```csharp
public async Task<IActionResult> Index()
{
    // Banners
    var banners = _cache.GetOrCreate(CacheKeys.HomepageBanners, () =>
{
        return _context.Banners
        .Where(b => b.IsActive && !b.IsDeleted)
        .OrderBy(b => b.DisplayOrder)
            .ThenByDescending(b => b.CreatedAt)
            .ToList();
    }, TimeSpan.FromMinutes(15));

    // Sản phẩm nổi bật (featured)
    var featuredProducts = _cache.GetOrCreate(CacheKeys.HomepageFeaturedProducts, () =>
{
        return _context.Products
            .Include(p => p.Images)
        .Include(p => p.Category)
            .Where(p => p.IsActive && !p.IsDeleted && p.IsFeatured)
        .OrderByDescending(p => p.CreatedAt)
            .Take(AppConstants.MaxFeaturedProducts)
            .ToList();
    }, TimeSpan.FromMinutes(15));

    // Các sản phẩm khác (non-featured)
    var otherProducts = _cache.GetOrCreate(CacheKeys.HomepageOtherProducts, () =>
{
        return _context.Products
            .Include(p => p.Images)
            .Include(p => p.Category)
            .Where(p => p.IsActive && !p.IsDeleted && !p.IsFeatured)
            .OrderByDescending(p => p.CreatedAt)
            .Take(12)
            .ToList();
    }, TimeSpan.FromMinutes(15));

    // Coupon đang còn hiệu lực (qua service)
    var availableCoupons = await _couponService.GetAvailableCouponsAsync();

    ViewBag.Banners = banners;
    ViewBag.FeaturedProducts = featuredProducts;
    ViewBag.OtherProducts = otherProducts;
    ViewBag.AvailableCoupons = availableCoupons
        .Where(c => c.IsPublic)
        .OrderBy(c => c.EndDate)
        .Take(6)
        .ToList();

    return View();
}
```

**Tại sao cần cache & service?**
- Trang chủ được truy cập nhiều nhất; banners/sản phẩm nổi bật/“sản phẩm khác” thay đổi không quá thường xuyên → dùng `ICacheService` để giảm tải DB.
- Cache key chuẩn hoá trong `CacheKeys` (`HomepageBanners`, `HomepageFeaturedProducts`, `HomepageOtherProducts`, `SearchResults(query)`...), dễ invalidate từ phía Admin.
- Coupon không query trực tiếp từ `DbContext` mà đi qua `ICouponService.GetAvailableCouponsAsync()` để gom chung toàn bộ rule về ngày hiệu lực, trạng thái, limit... ở một nơi.

#### 1.1.2. Thành phần UI và business logic chi tiết

##### 1.1.2.1. Banner/Carousel

**Mục đích:** Hiển thị banner quảng cáo dạng carousel (slider) trên đầu trang chủ

**Business Logic:**

```csharp
var banners = await _context.Banners
    .Where(b => b.IsActive && !b.IsDeleted)  // Chỉ lấy banner đang hoạt động
    .OrderBy(b => b.DisplayOrder)           // Sắp xếp theo thứ tự
    .ToListAsync();
```

**Entity `Banner`:**
- `ImageUrl` - URL ảnh banner (từ Cloudinary)
- `LinkUrl` - Link khi click vào banner (có thể là URL sản phẩm, trang khuyến mãi)
- `Title`, `Description` - Tiêu đề và mô tả
- `DisplayOrder` - Thứ tự hiển thị (số nhỏ hơn = hiển thị trước)
- `IsActive` - Bật/tắt hiển thị

**View Rendering:**

```html
<!-- Home/Index.cshtml -->
<div id="bannerCarousel" class="carousel slide" data-bs-ride="carousel">
    <div class="carousel-inner">
        @foreach (var banner in Model.Banners)
        {
            <div class="carousel-item @(banner == Model.Banners.First() ? "active" : "")">
                <a href="@banner.LinkUrl">
                    <img src="@banner.ImageUrl" class="d-block w-100" alt="@banner.Title">
                </a>
            </div>
        }
    </div>
    <!-- Navigation buttons -->
    <button class="carousel-control-prev" type="button" data-bs-target="#bannerCarousel" data-bs-slide="prev">
        <span class="carousel-control-prev-icon"></span>
    </button>
    <button class="carousel-control-next" type="button" data-bs-target="#bannerCarousel" data-bs-slide="next">
        <span class="carousel-control-next-icon"></span>
    </button>
</div>
```

**Lưu ý:** Sử dụng Bootstrap Carousel component, banner đầu tiên có class `active`

##### 1.1.2.2. Sản phẩm xu hướng (Featured Products)

**Mục đích:** Hiển thị các sản phẩm nổi bật, thu hút khách hàng

**Business Logic:**

```csharp
var featuredProducts = await _context.Products
    .Where(p => p.IsFeatured &&      // Đánh dấu featured
                p.IsActive &&         // Đang bán
                !p.IsDeleted)         // Chưa bị xóa
    .Include(p => p.Images.Where(img => !img.IsDeleted && img.IsPrimary))  // Load ảnh chính
    .Include(p => p.Category)         // Load danh mục
    .OrderByDescending(p => p.CreatedAt)  // Mới nhất trước
    .Take(8)                          // Tối đa 8 sản phẩm
    .ToListAsync();
```

**Tính giá hiển thị:**

```csharp
foreach (var product in featuredProducts)
{
    var finalPrice = product.DiscountPrice > 0 ? product.DiscountPrice : product.Price;
    var discountPercent = product.DiscountPrice > 0 
        ? (int)Math.Round((1 - (double)product.DiscountPrice / product.Price) * 100)
        : 0;
    
    // Thêm vào ViewModel
}
```

**View Rendering - Product Card:**

```html
<div class="product-card">
    <div class="product-image">
        <img src="@product.MainImageUrl" alt="@product.Name">
        @if (product.DiscountPercent > 0)
        {
            <span class="badge discount-badge">-@product.DiscountPercent%</span>
        }
    </div>
    <div class="product-info">
        <h5>@product.Name</h5>
        <div class="price">
            @if (product.DiscountPrice > 0)
            {
                <span class="old-price">@product.Price.ToString("N0")đ</span>
                <span class="new-price">@product.DiscountPrice.ToString("N0")đ</span>
            }
            else
            {
                <span class="price">@product.Price.ToString("N0")đ</span>
            }
        </div>
        <button class="btn-add-cart" onclick="addToCart(@product.Id)">Thêm vào giỏ</button>
    </div>
</div>
```

##### 1.1.2.3. Mã giảm giá đang áp dụng

**Mục đích:** Hiển thị các mã giảm giá công khai để khách hàng copy và sử dụng

**Business Logic:**

```csharp
var now = DateTime.Now;
var activeCoupons = await _context.Coupons
    .Where(c => c.IsActive &&                    // Đang hoạt động
                c.IsPublic &&                    // Công khai (không phải private)
                !c.IsDeleted &&                  // Chưa bị xóa
                c.StartDate <= now &&            // Đã bắt đầu
                c.EndDate >= now &&              // Chưa kết thúc
                (!c.UsageLimit.HasValue ||       // Chưa hết lượt sử dụng
                 c.UsedCount < c.UsageLimit))
    .OrderByDescending(c => c.DiscountValue)    // Giảm nhiều nhất trước
    .Take(5)                                     // Tối đa 5 coupon
    .ToListAsync();
```

**View Rendering:**

```html
<div class="coupon-section">
    <h3>Mã ưu đãi đang áp dụng</h3>
    <div class="coupon-list">
        @foreach (var coupon in Model.ActiveCoupons)
        {
            <div class="coupon-card">
                <div class="coupon-info">
                    <h5>@coupon.Name</h5>
                    <p>@coupon.Description</p>
                    @if (coupon.DiscountType == "Percentage")
                    {
                        <span class="discount-label">Giảm @coupon.DiscountValue%</span>
                    }
                    else
                    {
                        <span class="discount-label">Giảm @coupon.DiscountValue.ToString("N0")đ</span>
                    }
                </div>
                <div class="coupon-code">
                    <input type="text" value="@coupon.Code" readonly id="coupon-@coupon.Id">
                    <button onclick="copyCouponCode('@coupon.Code', this)">Sao chép</button>
                </div>
            </div>
        }
    </div>
</div>
```

##### 1.1.2.4. Lợi ích dịch vụ

**Mục đích:** Hiển thị các ưu đãi, chính sách của cửa hàng (nội dung tĩnh)

**View Rendering:**

```html
<div class="service-benefits">
    <div class="benefit-card">
        <i class="icon-shipping"></i>
        <h4>Miễn phí vận chuyển</h4>
        <p>Cho đơn hàng từ 500.000đ</p>
    </div>
    <div class="benefit-card">
        <i class="icon-return"></i>
        <h4>Đổi trả dễ dàng</h4>
        <p>Trong vòng 7 ngày</p>
    </div>
    <div class="benefit-card">
        <i class="icon-warranty"></i>
        <h4>Bảo hành chính hãng</h4>
        <p>1 năm từ nhà sản xuất</p>
    </div>
</div>
```

**Lưu ý:** Nội dung này là tĩnh, viết trực tiếp trong view, không cần load từ database

#### 1.1.3. JavaScript interactions chi tiết

##### 1.1.3.1. Copy mã giảm giá (`copyCouponCode`)

**Mục đích:** Cho phép user copy mã coupon vào clipboard với một click

**Code JavaScript:**

```javascript
function copyCouponCode(code, buttonElement) {
    // Thử dùng Clipboard API (modern browsers)
    if (navigator.clipboard && navigator.clipboard.writeText) {
        navigator.clipboard.writeText(code)
            .then(() => {
                // Thành công
                showCopySuccess(code, buttonElement);
            })
            .catch(err => {
                // Fallback nếu Clipboard API fail
                fallbackCopyTextToClipboard(code, buttonElement);
            });
    } else {
        // Fallback cho browser cũ
        fallbackCopyTextToClipboard(code, buttonElement);
    }
}

function fallbackCopyTextToClipboard(text, buttonElement) {
    // Tạo textarea tạm
    var textArea = document.createElement("textarea");
    textArea.value = text;
    textArea.style.position = "fixed";
    textArea.style.left = "-999999px";
    document.body.appendChild(textArea);
    textArea.focus();
    textArea.select();
    
    try {
        // Dùng document.execCommand (deprecated nhưng vẫn hoạt động)
        var successful = document.execCommand('copy');
        if (successful) {
            showCopySuccess(text, buttonElement);
        } else {
            alert('Không thể sao chép mã. Vui lòng copy thủ công: ' + text);
        }
    } catch (err) {
        alert('Lỗi khi sao chép: ' + err);
    }
    
    document.body.removeChild(textArea);
}

function showCopySuccess(code, buttonElement) {
    // Đổi text button
    var originalText = buttonElement.textContent;
    buttonElement.textContent = 'Đã sao chép!';
    buttonElement.classList.add('copied');
    
    // Hiển thị SweetAlert2 notification
    Swal.fire({
        icon: 'success',
        title: 'Đã sao chép!',
        text: 'Mã giảm giá: ' + code,
        timer: 2000,
        showConfirmButton: false
    });
    
    // Khôi phục text sau 2 giây
    setTimeout(() => {
        buttonElement.textContent = originalText;
        buttonElement.classList.remove('copied');
    }, 2000);
}
```

**Cách sử dụng trong View:**

```html
<button onclick="copyCouponCode('@coupon.Code', this)">Sao chép</button>
```

##### 1.1.3.2. Thêm vào giỏ hàng (`addToCart`)

**Mục đích:** Thêm sản phẩm vào giỏ hàng qua AJAX, không reload trang

**Code JavaScript:**

```javascript
function addToCart(productId) {
    // Lấy CSRF token
    var token = $('input[name="__RequestVerificationToken"]').val();
    
    // Hiển thị loading
    Swal.fire({
        title: 'Đang xử lý...',
        allowOutsideClick: false,
        didOpen: () => {
            Swal.showLoading();
        }
    });
    
    // Gửi AJAX request
    $.ajax({
        url: '/customer/cartitems/addtocart',
        type: 'POST',
        data: {
            productId: productId,
            quantity: 1,
            __RequestVerificationToken: token
        },
        success: function(response) {
            if (response.success) {
                // Cập nhật số lượng trong icon giỏ hàng
                updateCartCount(response.cartCount);
                
                // Hiển thị thông báo thành công
                Swal.fire({
                    icon: 'success',
                    title: 'Thành công!',
                    text: response.message,
                    timer: 2000,
                    showConfirmButton: false
                });
            } else {
                // Hiển thị lỗi
                Swal.fire({
                    icon: 'error',
                    title: 'Lỗi',
                    text: response.message
                });
            }
        },
        error: function(xhr, status, error) {
            Swal.fire({
                icon: 'error',
                title: 'Lỗi',
                text: 'Không thể thêm vào giỏ hàng. Vui lòng thử lại.'
            });
        }
    });
}

function updateCartCount(count) {
    // Cập nhật số lượng trong icon giỏ hàng (header)
    $('#cart-count').text(count);
    $('#cart-count').fadeIn();
}
```

**Cách sử dụng trong View:**

```html
<button class="btn-add-cart" onclick="addToCart(@product.Id)">Thêm vào giỏ</button>
```

##### 1.1.3.3. Mua ngay (`buyNow`)

**Mục đích:** Thêm sản phẩm vào giỏ và redirect đến trang checkout ngay lập tức

**Code JavaScript:**

```javascript
function buyNow(productId) {
    // Lấy CSRF token
    var token = $('input[name="__RequestVerificationToken"]').val();
    
    // Hiển thị loading
    Swal.fire({
        title: 'Đang xử lý...',
        allowOutsideClick: false,
        didOpen: () => {
            Swal.showLoading();
        }
    });
    
    // Gửi AJAX request thêm vào giỏ
    $.ajax({
        url: '/customer/cartitems/addtocart',
        type: 'POST',
        data: {
            productId: productId,
            quantity: 1,
            __RequestVerificationToken: token
        },
        success: function(response) {
            if (response.success) {
                // Lấy cartItemId từ response (nếu có)
                var cartItemId = response.cartItemId;
                
                // Lưu selected cart item vào session
                $.ajax({
                    url: '/customer/cartitems/saveselection',
                    type: 'POST',
                    data: {
                        ids: [cartItemId],
                        __RequestVerificationToken: token
                    },
                    success: function() {
                        // Redirect đến checkout
                        window.location.href = '/customer/checkout';
                    }
                });
            } else {
                Swal.fire({
                    icon: 'error',
                    title: 'Lỗi',
                    text: response.message
                });
            }
        },
        error: function() {
            Swal.fire({
                icon: 'error',
                title: 'Lỗi',
                text: 'Không thể thêm vào giỏ hàng. Vui lòng thử lại.'
            });
        }
    });
}
```

**Cách sử dụng trong View:**

```html
<button class="btn-buy-now" onclick="buyNow(@product.Id)">Mua ngay</button>
```

**Lưu ý:** Nếu user chưa đăng nhập, middleware sẽ redirect đến `/Identity/Account/Login` (vì checkout yêu cầu `[Authorize]`)

> Người mới có thể đặt breakpoint trong `HomeController.Index()` và mở Developer Tools (F12) để xem các request `fetch`/`XHR` khi bấm nút.

### 1.2. Danh sách sản phẩm (`Products/Index`)

#### 1.2.0. Tổng quan

**Controller:** `Areas/Customer/Controllers/ProductsController.cs`

**Action:** `Task<IActionResult> Index(string? categorySlug, string? sort, int page = 1)`

**View:** `Areas/Customer/Views/Products/Index.cshtml`

**URL:** `/customer/products` hoặc `/customer/products?categorySlug=vot&sort=price_desc&page=2`

#### 1.2.1. Luồng xử lý chi tiết

**Bước 1: User truy cập URL với filter**

Ví dụ: `/customer/products?categorySlug=vot&sort=price_desc&page=2`

**Bước 2: Controller nhận các tham số**

```csharp
public async Task<IActionResult> Index(
    string? categorySlug,  // Slug danh mục (ví dụ: "vot")
    string? sort,          // Cách sắp xếp (ví dụ: "price_desc")
    int page = 1)          // Trang hiện tại (mặc định = 1)
{
    // Xử lý...
}
```

**Bước 3: Xây dựng query cơ bản**

```csharp
var query = _context.Products
    .AsNoTracking()  // Chỉ đọc, không track thay đổi
    .Where(p => p.IsActive && !p.IsDeleted)  // Chỉ lấy sản phẩm đang bán
    .Include(p => p.Images.Where(img => !img.IsDeleted && img.IsPrimary))  // Load ảnh chính
    .Include(p => p.Category);  // Load danh mục
```

**Bước 4: Áp dụng filter theo danh mục**

```csharp
Category selectedCategory = null;

if (!string.IsNullOrEmpty(categorySlug))
{
    selectedCategory = await _context.Categories
        .FirstOrDefaultAsync(c => c.Slug == categorySlug && !c.IsDeleted);
    
    if (selectedCategory != null)
    {
        query = query.Where(p => p.CategoryId == selectedCategory.Id);
    }
    else
    {
        // Slug không tồn tại → có thể hiển thị cảnh báo hoặc bỏ qua filter
        ViewBag.Warning = "Danh mục không tồn tại";
    }
}
```

**Bước 5: Áp dụng sắp xếp**

```csharp
switch (sort?.ToLower())
{
    case "price_asc":
        query = query.OrderBy(p => p.DiscountPrice > 0 ? p.DiscountPrice : p.Price);
        break;
    case "price_desc":
        query = query.OrderByDescending(p => p.DiscountPrice > 0 ? p.DiscountPrice : p.Price);
        break;
    case "name_asc":
        query = query.OrderBy(p => p.Name);
        break;
    case "name_desc":
        query = query.OrderByDescending(p => p.Name);
        break;
    case "newest":
        query = query.OrderByDescending(p => p.CreatedAt);
        break;
    case "popular":
        query = query.OrderByDescending(p => p.ViewCount);
        break;
    default:
        query = query.OrderByDescending(p => p.CreatedAt);  // Mặc định: mới nhất
        break;
}
```

**Bước 6: Tính pagination**

```csharp
const int pageSize = 12;  // 12 sản phẩm/trang

var totalItems = await query.CountAsync();
var totalPages = (int)Math.Ceiling(totalItems / (double)pageSize);
```

**Bước 7: Lấy dữ liệu với pagination**

```csharp
var products = await query
    .Skip((page - 1) * pageSize)
    .Take(pageSize)
    .ToListAsync();
```

**Bước 8: Map Entity → ViewModel**

```csharp
var productViewModels = products.Select(p => new ProductViewModel
{
    Id = p.Id,
    Name = p.Name,
    Slug = p.Slug,
    Price = p.Price,
    DiscountPrice = p.DiscountPrice,
    FinalPrice = p.DiscountPrice > 0 ? p.DiscountPrice : p.Price,
    DiscountPercent = p.DiscountPrice > 0 
        ? (int)Math.Round((1 - (double)p.DiscountPrice / p.Price) * 100) 
        : 0,
    MainImageUrl = p.Images.FirstOrDefault()?.ImageUrl,
    CategoryName = p.Category?.Name,
    Stock = p.Stock
}).ToList();
```

**Bước 9: Tạo ViewModel và trả về View**

```csharp
var viewModel = new ProductListViewModel
{
    Products = productViewModels,
    CurrentPage = page,
    TotalPages = totalPages,
    TotalItems = totalItems,
    PageSize = pageSize,
    CategorySlug = categorySlug,
    SelectedCategory = selectedCategory,
    Sort = sort
};

return View(viewModel);
```

#### 1.2.2. Chi tiết business logic

| Thành phần | Giải thích dành cho người mới | File/Hàm |
|------------|--------------------------------|----------|
| Filter danh mục | Nếu `categorySlug` != null: tìm `Category` tương ứng (`_context.Categories.FirstOrDefaultAsync`). Nếu có → `query = query.Where(p => p.CategoryId == category.Id)`. Nếu slug sai → trả về tất cả sản phẩm (có thể hiển thị cảnh báo). | `ProductsController.Index` |
| Sort | `switch (sort)`:<br>`price_asc`, `price_desc`, `name_asc`, `name_desc`, `created_desc`, ... Sử dụng `OrderBy`/`OrderByDescending`. Giá hiển thị dùng `product.DiscountPrice ?? product.Price`. | Cùng action (có thể tách `ApplySorting`). |
| Pagination | `const int pageSize = 12;`<br>`var totalItems = await query.CountAsync();`<br>`var products = await query.Skip((page - 1) * pageSize).Take(pageSize).ToListAsync();`<br>Tính `TotalPages = (int)Math.Ceiling(totalItems / (double)pageSize);`. | Controller + `ProductListViewModel`. |
| Card sản phẩm | View sử dụng Razor để hiển thị ảnh đầu tiên (`product.ProductImages?.FirstOrDefault()`), tên, giá hiện tại, giá gốc (nếu có discount), badge phần trăm giảm `Math.Round((1 - finalPrice / product.Price) * 100)`. | View `Products/Index.cshtml`. |
| Add To Cart / Buy Now | Section `@section Scripts` chứa lại hàm `addToCart` và `buyNow`. Xác thực CSRF: đặt `@Html.AntiForgeryToken()` ở đầu view rồi trong JS đọc `$('input[name="__RequestVerificationToken"]').val()`. | View. |

#### 1.2.3. Ghi chú thêm

- Sử dụng CSS custom (đặt ở đầu file trong thẻ `<style>` hoặc `wwwroot/css/site.css`) để tạo grid responsive, hover effect.
- Nếu có nhiều danh mục, có thể tạo component `CategoryMenu` tái sử dụng.
- Người mới nên kiểm tra file `Areas/Customer/Assets/css/animation.css` để hiểu theme chung.

### 1.3. Chi tiết sản phẩm (`ProductDetails/Index`)

#### 1.3.0. Tổng quan

**Controller:** `Areas/Customer/Controllers/ProductDetailsController.cs`

**Action:** `Task<IActionResult> Index(string slug)`

**View:** `Areas/Customer/Views/ProductDetails/Index.cshtml`

**URL:** `/product/{slug}` (ví dụ: `/product/vot-pickleball-selkirk`)

**Routing:** Custom route trong `Program.cs`:
```csharp
app.MapControllerRoute(
    name: "product-details",
    pattern: "product/{slug}",
    defaults: new { controller = "ProductDetails", action = "Index", area = "Customer" }
);
```

#### 1.3.1. Luồng xử lý chi tiết

**Bước 1: User click vào sản phẩm**

- Từ trang chủ, danh sách sản phẩm, hoặc search
- URL: `/product/vot-pickleball-selkirk`

**Bước 2: Controller load sản phẩm**

```csharp
public async Task<IActionResult> Index(string slug)
{
    if (string.IsNullOrEmpty(slug))
    {
        return NotFound();
    }
    
    var product = await _context.Products
        .Include(p => p.Images.Where(img => !img.IsDeleted))
            .OrderBy(img => img.DisplayOrder)  // Sắp xếp theo thứ tự
        .Include(p => p.Category)
        .FirstOrDefaultAsync(p => 
            p.Slug == slug && 
            p.IsActive && 
            !p.IsDeleted);
    
    if (product == null)
    {
        return NotFound();  // Trả về 404
    }
    
    // Tăng ViewCount (để thống kê)
    product.ViewCount++;
    await _context.SaveChangesAsync();
    
    // Map Entity → ViewModel
    var viewModel = new ProductDetailViewModel
    {
        Id = product.Id,
        Name = product.Name,
        Slug = product.Slug,
        Description = product.Description,
        Price = product.Price,
        DiscountPrice = product.DiscountPrice,
        FinalPrice = product.DiscountPrice > 0 ? product.DiscountPrice : product.Price,
        Stock = product.Stock,
        Brand = product.Brand,
        Weight = product.Weight,
        GripSize = product.GripSize,
        Material = product.Material,
        ViewCount = product.ViewCount,
        Images = product.Images.Select(img => new ProductImageViewModel
        {
            ImageUrl = img.ImageUrl,
            AltText = img.AltText ?? product.Name
        }).ToList(),
        CategoryName = product.Category?.Name,
        CategoryId = product.CategoryId
    };
    
    return View(viewModel);
}
```

**Bước 3: Load sản phẩm liên quan**

```csharp
if (product.CategoryId.HasValue)
{
    viewModel.RelatedProducts = await _context.Products
        .Where(p => p.CategoryId == product.CategoryId &&
                    p.Id != product.Id &&  // Không lấy chính sản phẩm này
                    p.IsActive &&
                    !p.IsDeleted)
        .Include(p => p.Images.Where(img => !img.IsDeleted && img.IsPrimary))
        .OrderByDescending(p => p.CreatedAt)
        .Take(4)  // Tối đa 4 sản phẩm
        .Select(p => new ProductViewModel
        {
            Id = p.Id,
            Name = p.Name,
            Slug = p.Slug,
            Price = p.Price,
            DiscountPrice = p.DiscountPrice,
            MainImageUrl = p.Images.FirstOrDefault().ImageUrl
        })
        .ToListAsync();
}
```

#### 1.3.2. Các thành phần UI chi tiết

##### 1.3.2.1. Gallery ảnh

**Mục đích:** Hiển thị ảnh chính và thumbnails, cho phép user click để xem ảnh lớn

**View HTML:**

```html
<div class="product-gallery">
    <!-- Ảnh chính -->
    <div class="main-image">
        <img id="img-larger" src="@Model.Images.FirstOrDefault()?.ImageUrl" 
             alt="@Model.Name" class="img-fluid">
    </div>
    
    <!-- Thumbnails (ngang, có scrollbar) -->
    <div class="img-small">
        @foreach (var image in Model.Images)
        {
            <img src="@image.ImageUrl" 
                 alt="@image.AltText"
                 onclick="changeMainImage('@image.ImageUrl')"
                 class="thumbnail @(image == Model.Images.First() ? "active" : "")">
        }
    </div>
</div>
```

**JavaScript:**

```javascript
function changeMainImage(imageUrl) {
    // Đổi ảnh chính
    $('#img-larger').attr('src', imageUrl);
    
    // Highlight thumbnail được chọn
    $('.thumbnail').removeClass('active');
    $(event.target).addClass('active');
}
```

**CSS:**

```css
.img-small {
    display: flex;
    flex-direction: row;
    overflow-x: auto;
    gap: 10px;
    margin-top: 10px;
}

.img-small img {
    width: 80px;
    height: 80px;
    object-fit: cover;
    cursor: pointer;
    border: 2px solid transparent;
    transition: border-color 0.3s;
}

.img-small img.active {
    border-color: #007bff;
}

.img-small img:hover {
    border-color: #0056b3;
}
```

##### 1.3.2.2. Thông tin kỹ thuật

**View HTML:**

```html
<div class="product-specs">
    <h4>Thông số kỹ thuật</h4>
    <ul class="spec-list">
        <li>
            <span class="spec-label">Thương hiệu:</span>
            <span class="spec-value">@(Model.Brand ?? "Đang cập nhật")</span>
        </li>
        <li>
            <span class="spec-label">Trọng lượng:</span>
            <span class="spec-value">@(Model.Weight ?? "Đang cập nhật")</span>
        </li>
        <li>
            <span class="spec-label">Kích thước tay cầm:</span>
            <span class="spec-value">@(Model.GripSize ?? "Đang cập nhật")</span>
        </li>
        <li>
            <span class="spec-label">Chất liệu:</span>
            <span class="spec-value">@(Model.Material ?? "Đang cập nhật")</span>
        </li>
        <li>
            <span class="spec-label">Tồn kho:</span>
            <span class="spec-value">@Model.Stock sản phẩm</span>
        </li>
    </ul>
</div>
```

##### 1.3.2.3. Mô tả sản phẩm (Accordion)

**View HTML:**

```html
<div class="accordion" id="descriptionAccordion">
    <div class="accordion-item">
        <h2 class="accordion-header">
            <button class="accordion-button" type="button" data-bs-toggle="collapse" 
                    data-bs-target="#descriptionCollapse">
                Mô tả sản phẩm
            </button>
        </h2>
        <div id="descriptionCollapse" class="accordion-collapse collapse show">
            <div class="accordion-body">
                @Html.Raw(Model.Description)  <!-- HTML từ WYSIWYG editor -->
            </div>
        </div>
    </div>
</div>
```

**Lưu ý bảo mật:**
- `@Html.Raw()` render HTML trực tiếp → có nguy cơ XSS
- **Giải pháp:** Sanitize HTML khi lưu vào database (dùng thư viện như HtmlSanitizer)

##### 1.3.2.4. Add to Cart / Mua ngay

**View HTML:**

```html
<div class="product-actions">
    <div class="quantity-selector">
        <label>Số lượng:</label>
        <input type="number" id="Quantity" 
               min="1" 
               max="@Model.Stock" 
               value="1">
    </div>
    
    <button class="btn-add-cart" 
            onclick="addToCartFromDetails(@Model.Id)">
        Thêm vào giỏ
    </button>
    
    <button class="btn-buy-now" 
            onclick="buyNow(@Model.Id)">
        Mua ngay
    </button>
</div>
```

**JavaScript:**

```javascript
function addToCartFromDetails(productId) {
    var quantity = parseInt($('#Quantity').val());
    var maxStock = parseInt($('#Quantity').attr('max'));
    
    // Validate số lượng
    if (quantity < 1) {
        Swal.fire('Lỗi', 'Số lượng phải >= 1', 'error');
        return;
    }
    
    if (quantity > maxStock) {
        Swal.fire('Lỗi', 'Số lượng vượt quá tồn kho', 'error');
        return;
    }
    
    // Gửi AJAX (tương tự addToCart nhưng có quantity)
    var token = $('input[name="__RequestVerificationToken"]').val();
    
    $.ajax({
        url: '/customer/cartitems/addtocart',
        type: 'POST',
        data: {
            productId: productId,
            quantity: quantity,
            __RequestVerificationToken: token
        },
        success: function(response) {
            if (response.success) {
                updateCartCount(response.cartCount);
                Swal.fire('Thành công!', response.message, 'success');
            } else {
                Swal.fire('Lỗi', response.message, 'error');
            }
        }
    });
}
```

### 1.4. Flow người dùng (minh họa từng bước)

| Bước | Khách hàng trải nghiệm | Code thực thi | Lưu ý cho người mới |
|------|------------------------|---------------|---------------------|
| 1. Mở trang chủ | Thấy banner, sản phẩm xu hướng, coupon | `HomeController.Index` + `Home/Index.cshtml` | Đảm bảo DB có dữ liệu mẫu để UI không trống. |
| 2. Chọn danh mục | Chuyển sang `/customer/products?categorySlug=...` | `ProductsController.Index` | Nếu slug không tồn tại, quyết định hiển thị thông báo hay trả về tất cả. |
| 3. Sắp xếp & phân trang | Bấm “Giá cao → thấp” hoặc trang 2 | `ProductsController.Index` (logic sort & pagination) | Log tham số `sort`, `page` khi debug. |
| 4. Xem chi tiết | Xem ảnh lớn, thumbnail ngang, mô tả | `ProductDetailsController.Index` + JS `changeMainImage` | Kiểm tra slug sai → 404. |
| 5. Thêm vào giỏ | SweetAlert báo thành công, icon giỏ tăng | `CartItemsController.Add` (AJAX) + hàm `addToCart` hoặc `addToCartFromDetails` | Luôn gửi `__RequestVerificationToken`. |
| 6. Mua ngay | Tới Checkout (hoặc login nếu chưa đăng nhập) | JS `buyNow` → `CheckoutController.Index` (có `[Authorize]`) | Nếu chưa login, middleware chuyển hướng tới `/Identity/Account/Login`. |

Khi trình bày, hãy chọn một sản phẩm cụ thể (vd: “Vợt Selkirk Vanguard Power Air”) rồi mô tả từng thao tác và file code tương ứng để người nghe dễ hình dung.

---

### 1.5. Mẹo diễn giải cho người mới

1. **Luôn nêu rõ chuỗi MVC**  
   - Ví dụ: “Sản phẩm xu hướng” → `HomeController.Index` (C#) → `Home/Index.cshtml` (Razor) → `copyCouponCode/addToCart` (JS).

2. **Nhắc tới điều kiện kinh doanh**  
   - Chỉ hiển thị tối đa 8 sản phẩm xu hướng.  
   - Coupon phải còn hiệu lực mới cho phép copy.  
   - Không cho phép mua nếu `Stock <= 0`.

3. **Đường dẫn file cần mở**  

```
Areas/Customer/Controllers/HomeController.cs
Areas/Customer/Controllers/ProductsController.cs
Areas/Customer/Controllers/ProductDetailsController.cs
Areas/Customer/Controllers/CartItemsController.cs
Areas/Customer/Views/Home/Index.cshtml
Areas/Customer/Views/Products/Index.cshtml
Areas/Customer/Views/ProductDetails/Index.cshtml
wwwroot/js/site.js (nếu chứa JS dùng chung)
```

4. **Service/Helper liên quan**  
   - `IProductService`, `ICouponService`, `CartService` cung cấp dữ liệu nghiệp vụ.  
   - `CartCalculationHelper` tính giá hiển thị (áp dụng giá giảm).

5. **Tips thực hành**  
   - Đặt breakpoint trong controller và dùng `dotnet watch run` để xem dữ liệu.  
   - Dùng Chrome DevTools → tab Network kiểm tra request khi bấm “Add to cart”.  
   - Đọc `ApplicationDbContext` để hiểu quan hệ `Product` ↔ `ProductImage`, `Coupon`.

Làm rõ các ý trên giúp người mới hiểu được cả phần giao diện lẫn logic phía sau mỗi chức năng.

---

### 1.6. Troubleshooting & Best Practices

#### 1.6.1. Các lỗi thường gặp và cách xử lý

**Lỗi 1: "404 Not Found khi truy cập product/{slug}"**

**Nguyên nhân:**
- Slug không tồn tại trong database
- Sản phẩm bị xóa hoặc inactive
- Route không được cấu hình đúng

**Cách xử lý:**
1. Kiểm tra slug trong database:
```sql
SELECT * FROM Products WHERE Slug = 'vot-pickleball-selkirk';
```
2. Kiểm tra route trong `Program.cs`:
```csharp
app.MapControllerRoute(
    name: "product-details",
    pattern: "product/{slug}",
    defaults: new { controller = "ProductDetails", action = "Index", area = "Customer" }
);
```
3. Kiểm tra sản phẩm có `IsActive = true` và `IsDeleted = false`

**Lỗi 2: "Ảnh sản phẩm không hiển thị"**

**Nguyên nhân:**
- `ImageUrl` null hoặc rỗng
- Ảnh bị xóa trên Cloudinary
- URL không hợp lệ

**Cách xử lý:**
1. Kiểm tra trong database:
```sql
SELECT ImageUrl FROM ProductImages WHERE ProductId = {id};
```
2. Kiểm tra ảnh có tồn tại trên Cloudinary không
3. Thêm ảnh mặc định nếu không có:
```html
<img src="@(product.MainImageUrl ?? "/images/no-image.jpg")" alt="@product.Name">
```

**Lỗi 3: "AJAX add to cart không hoạt động"**

**Nguyên nhân:**
- Thiếu CSRF token
- URL không đúng
- JavaScript error

**Cách xử lý:**
1. Kiểm tra CSRF token trong view:
```html
@Html.AntiForgeryToken()
```
2. Kiểm tra JavaScript console (F12) để xem lỗi
3. Kiểm tra Network tab để xem request có được gửi không
4. Verify URL trong AJAX call:
```javascript
url: '/customer/cartitems/addtocart',  // Đúng URL?
```

**Lỗi 4: "Cache không được invalidate, dữ liệu cũ"**

**Nguyên nhân:**
- Quên invalidate cache sau khi thay đổi dữ liệu
- Cache key không đúng

**Cách xử lý:**
1. Đảm bảo invalidate cache khi admin thay đổi:
```csharp
_cache.Remove("home_banners");
_cache.Remove("home_featured_products");
_cache.Remove("home_active_coupons");
```
2. Kiểm tra cache key có đúng không
3. Clear toàn bộ cache nếu cần: `_cache.Clear()`

#### 1.6.2. Best Practices

**1. Luôn dùng Include() để tránh N+1 Problem**

❌ **Sai:**
```csharp
var products = await _context.Products.ToListAsync();
foreach (var product in products)
{
    var category = await _context.Categories.FindAsync(product.CategoryId);  // Query riêng!
}
// 100 sản phẩm = 101 queries
```

✅ **Đúng:**
```csharp
var products = await _context.Products
    .Include(p => p.Category)  // Load trong 1 query
    .Include(p => p.Images)
    .ToListAsync();
// Chỉ 1 query với JOIN
```

**2. Cache dữ liệu ít thay đổi**

❌ **Sai:**
```csharp
// Query mỗi lần load trang chủ
var banners = await _context.Banners
    .Where(b => b.IsActive && !b.IsDeleted)
    .ToListAsync();
```

✅ **Đúng:**
```csharp
// Cache 1 giờ
var banners = await _cache.GetOrCreate("home_banners", async () =>
{
    return await _context.Banners
        .Where(b => b.IsActive && !b.IsDeleted)
        .ToListAsync();
}, TimeSpan.FromHours(1));
```

**3. Validate input từ user**

❌ **Sai:**
```javascript
function addToCart(productId) {
    var quantity = $('#Quantity').val();  // Không validate!
    // Gửi AJAX...
}
```

✅ **Đúng:**
```javascript
function addToCart(productId) {
    var quantity = parseInt($('#Quantity').val());
    var maxStock = parseInt($('#Quantity').attr('max'));
    
    if (quantity < 1 || quantity > maxStock) {
        Swal.fire('Lỗi', 'Số lượng không hợp lệ', 'error');
        return;
    }
    // Gửi AJAX...
}
```

**4. Sanitize HTML khi render**

❌ **Sai:**
```html
@Html.Raw(Model.Description)  <!-- Nguy cơ XSS! -->
```

✅ **Đúng:**
```csharp
// Trong Controller, sanitize khi lưu
product.Description = HtmlSanitizer.Sanitize(htmlInput);

// Hoặc trong View, encode
@Html.Raw(HtmlSanitizer.Sanitize(Model.Description))
```

**5. Error handling cho AJAX**

❌ **Sai:**
```javascript
$.ajax({
    url: '/customer/cartitems/addtocart',
    success: function(response) {
        // Chỉ xử lý success
    }
    // Không có error handler!
});
```

✅ **Đúng:**
```javascript
$.ajax({
    url: '/customer/cartitems/addtocart',
    success: function(response) {
        if (response.success) {
            // Xử lý thành công
        } else {
            Swal.fire('Lỗi', response.message, 'error');
        }
    },
    error: function(xhr, status, error) {
        Swal.fire('Lỗi', 'Không thể kết nối đến server', 'error');
        console.error(error);
    }
});
```

**6. AsNoTracking() cho read-only queries**

❌ **Sai:**
```csharp
var products = await _context.Products
    .Where(p => p.IsActive)
    .ToListAsync();  // Track tất cả entities (chậm!)
```

✅ **Đúng:**
```csharp
var products = await _context.Products
    .AsNoTracking()  // Không track (nhanh hơn)
    .Where(p => p.IsActive)
    .ToListAsync();
```

#### 1.6.3. Performance Tips

**1. Pagination cho danh sách lớn**

Luôn dùng pagination, không load tất cả records:
```csharp
var products = await query
    .Skip((page - 1) * pageSize)
    .Take(pageSize)
    .ToListAsync();
```

**2. Lazy load images**

Sử dụng `loading="lazy"` cho ảnh:
```html
<img src="@product.MainImageUrl" alt="@product.Name" loading="lazy">
```

**3. Minify và bundle CSS/JS**

Sử dụng WebOptimizer để bundle và minify:
```csharp
services.AddWebOptimizer(pipeline =>
{
    pipeline.AddCssBundle("/css/bundle.css", "wwwroot/css/*.css");
    pipeline.AddJavaScriptBundle("/js/bundle.js", "wwwroot/js/*.js");
});
```

**4. CDN cho static assets**

Sử dụng CDN cho ảnh (Cloudinary đã có CDN tự động)

#### 1.6.4. Security Best Practices

**1. Luôn validate CSRF token**

```csharp
[HttpPost]
[ValidateAntiForgeryToken]  // Không được quên!
public async Task<IActionResult> AddToCart(int productId)
```

**2. Sanitize user input**

```csharp
// Trong Controller
var searchTerm = InputValidationHelper.SanitizeString(model.SearchTerm);
```

**3. Kiểm tra quyền truy cập**

```csharp
// Checkout yêu cầu đăng nhập
[Authorize]
public async Task<IActionResult> Index()
```

**4. Validate slug để tránh SQL injection**

```csharp
// Slug chỉ chứa chữ, số, dấu gạch ngang
if (!Regex.IsMatch(slug, @"^[a-z0-9-]+$"))
{
    return NotFound();
}
```

---

### 1.7. Tóm tắt nhanh

**Các controller chính:**
- `HomeController` - Trang chủ, banner, featured products, coupons
- `ProductsController` - Danh sách sản phẩm, filter, sort, pagination
- `ProductDetailsController` - Chi tiết sản phẩm, gallery, related products

**Các view chính:**
- `Home/Index.cshtml` - Trang chủ
- `Products/Index.cshtml` - Danh sách sản phẩm
- `ProductDetails/Index.cshtml` - Chi tiết sản phẩm

**Các hàm JavaScript quan trọng:**
- `copyCouponCode()` - Copy mã giảm giá
- `addToCart()` - Thêm vào giỏ hàng
- `buyNow()` - Mua ngay
- `changeMainImage()` - Đổi ảnh chính trong gallery

**Các khái niệm cần nhớ:**
- **Routing:** URL được map đến controller/action
- **ViewModel:** DTO để truyền dữ liệu từ Controller → View
- **AJAX:** JavaScript gửi request không reload trang
- **CSRF Protection:** Token bảo vệ chống tấn công CSRF
- **Caching:** Cache dữ liệu ít thay đổi để tối ưu performance

**Luồng chung khi user xem sản phẩm:**
1. User truy cập trang chủ → `HomeController.Index()`
2. Click vào sản phẩm → `ProductDetailsController.Index(slug)`
3. Click "Thêm vào giỏ" → AJAX → `CartItemsController.AddToCart()`
4. Click "Mua ngay" → AJAX + Redirect → `CheckoutController.Index()`


---

### 1.8. Cập nhật hành vi mới (11/2025)

#### 1.8.1. Trang chủ (`HomeController.Index`) – cache & coupon service

- **Cache dữ liệu trang chủ:**  
  - Banners, featured products và “other products” đều được cache thông qua `ICacheService` với các key trong `CacheKeys` (ví dụ `CacheKeys.HomepageBanners`, `CacheKeys.HomepageFeaturedProducts`).  
  - Banner: chỉ lấy banner `IsActive && !IsDeleted`, sắp xếp theo `DisplayOrder` rồi `CreatedAt`, cache khoảng 15 phút.  
  - Featured products: `IsActive && !IsDeleted && IsFeatured`, `Include(Images, Category)`, `OrderByDescending(CreatedAt)`, `Take(AppConstants.MaxFeaturedProducts)`, cache 15 phút.  
  - Other products: các sản phẩm còn lại (không featured), `Take(12)`, cache 15 phút.

- **Coupon sử dụng `ICouponService`:**  
  - `HomeController` không query coupon trực tiếp từ `DbContext` mà gọi `GetAvailableCouponsAsync()` từ `ICouponService`.  
  - Sau đó chỉ giữ lại coupon **public** (`IsPublic = true`), sắp xếp theo `EndDate` gần hết hạn trước, `Take(6)` để hiển thị.  
  - View đọc dữ liệu qua `ViewBag.Banners`, `ViewBag.FeaturedProducts`, `ViewBag.OtherProducts`, `ViewBag.AvailableCoupons` (không dùng `HomeViewModel` strongly-typed như ví dụ cũ).

#### 1.8.2. Danh sách sản phẩm (`ProductsController.Index`) – filter nâng cao & cache

- **Tham số filter hiện tại:**  
  - `string? categorySlug` – lọc theo danh mục (qua cache `CacheKeys.CategoryBySlug`).  
  - `string? sort` – sắp xếp: `nameAsc`, `nameDesc`, `priceAsc`, `priceDesc`, `newest` (mặc định).  
  - `bool? featured` – nếu `true` chỉ lấy sản phẩm `IsFeatured`.  
  - `string? search` – tìm theo `Name` hoặc `Description`.  
  - `decimal? minPrice`, `decimal? maxPrice` – lọc theo khoảng giá dựa trên `(DiscountPrice ?? Price)` với logic chuẩn hóa để tránh nhập ngược/âm.  
  - `string? brand` – lọc theo thương hiệu.

- **Chiến lược cache:**  
  - Kết quả danh sách sản phẩm **trước khi phân trang** được cache theo tổ hợp các tham số: `categorySlug`, `sortKey`, `isFeatured`, `search`, `normalizedMinPrice`, `normalizedMaxPrice`, `brandFilter`.  
  - Sau khi lấy list đã cache, controller mới tính toán `totalItems`, `totalPages` và **phân trang trong memory** (`Skip/Take`).  
  - Danh sách thương hiệu (`AvailableBrands`) cũng được cache theo `categoryId` để phục vụ filter brand nhanh hơn.

#### 1.8.3. Hành vi giỏ hàng & session khi đăng nhập/đăng ký (`CartService`)

- **Giỏ hàng khách vãng lai:**  
  - Khi chưa đăng nhập, giỏ hàng gắn với **SessionId**, lưu trong DB thông qua `CartService` (chứ không chỉ ở memory trình duyệt).  
  - Mọi thao tác `addToCart`, `buyNow` từ phía Customer đều làm việc qua service này, đảm bảo đồng nhất giữa session và DB.

- **Khi user đăng ký tài khoản mới:**  
  - Nếu trước đó user đã thêm sản phẩm khi chưa đăng nhập, các cart item gắn với `SessionId` sẽ được **chuyển sang tài khoản mới** sau khi đăng ký thành công.  
  - Điều này giúp user không bị mất giỏ hàng khi từ khách vãng lai chuyển sang có tài khoản.

- **Khi user đã có tài khoản đăng nhập lại:**  
  - Nếu tài khoản đã **có sẵn giỏ hàng trong DB**, các item trong guest cart (SessionId hiện tại) **không được cộng dồn** vào, mà được **xóa/clear** sau khi merge logic chạy.  
  - Mục tiêu: tránh việc user bị “nhồi” thêm các sản phẩm cũ không mong muốn mỗi lần đăng nhập lại trên cùng máy.  
  - Checkout vẫn chỉ dựa vào các `CartItem` gắn với `UserId`, còn `buyNow` dùng thêm bước `saveselection` để đánh dấu **chỉ những item được chọn** cho bước thanh toán.

Nhìn chung, phần code Customer hiện tại tập trung vào: **cache mạnh để tối ưu tốc độ**, **filter/sort linh hoạt cho trải nghiệm tìm sản phẩm**, và **giỏ hàng thông minh** (phân biệt rõ giữa khách vãng lai và user đăng nhập, tránh merge nhầm dữ liệu).

