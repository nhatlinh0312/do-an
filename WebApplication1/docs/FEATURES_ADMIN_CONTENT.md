## 3. Quản trị sản phẩm & nội dung

### Mục tiêu tài liệu

Tài liệu này dành cho **developer mới tham gia dự án** hoặc **người cần hiểu sâu về business logic** của module quản trị nội dung. Sau khi đọc, bạn sẽ hiểu rõ:

1. **Giao diện Admin:** Admin nhìn thấy gì, thao tác như thế nào trên giao diện quản trị
2. **Luồng dữ liệu:** Request đi qua controller nào, service nào, database như thế nào
3. **Business Logic:** Cách hệ thống xử lý validation, upload ảnh, soft delete, cache
4. **File code cụ thể:** Biết chính xác file nào, hàm nào xử lý từng chức năng

### Cấu trúc tài liệu

- **3.1 - Quản lý sản phẩm:** CRUD sản phẩm, upload ảnh, quản lý tồn kho
- **3.2 - Quản lý danh mục:** Phân loại sản phẩm, sắp xếp thứ tự
- **3.3 - Quản lý Banner:** Banner quảng cáo trên trang chủ
- **3.4 - Quản lý Tin tức:** Blog, bài viết, danh mục tin tức
- **3.5 - Tính năng phụ trợ:** Slug tự động, Soft Delete, Cache Invalidation
- **3.6 - Flow tổng quan:** Sơ đồ quy trình quản lý sản phẩm
- **3.7 - Best Practices:** Gợi ý khi làm việc với code

### Khái niệm cơ bản cần biết

Trước khi đọc chi tiết, bạn cần hiểu các khái niệm sau:

**1. Entity (Model):**
- Là class C# đại diện cho một bảng trong database
- Ví dụ: `Product` entity = bảng `Products` trong database
- Chứa các property tương ứng với cột trong bảng

**2. ViewModel:**
- Là class C# dùng để truyền dữ liệu từ Controller sang View
- **Tại sao cần?** 
  - Tránh bind trực tiếp Entity (bảo mật, không lộ thông tin nhạy cảm)
  - Tùy biến format hiển thị (ví dụ: format giá tiền, format ngày)
  - Thêm các field phục vụ UI (ví dụ: `SelectedCartItemIds`, `PageNumber`)

**3. Model Binding:**
- ASP.NET Core tự động chuyển đổi dữ liệu từ form POST thành object ViewModel
- Ví dụ: Form có `<input name="Name" value="Vợt Pro">` → `ProductViewModel.Name = "Vợt Pro"`

**4. Dependency Injection (DI):**
- Controller nhận các service qua constructor
- Ví dụ: `ProductsController(ICloudinaryService cloudinaryService)` → ASP.NET Core tự động inject `CloudinaryService`

**5. Soft Delete vs Hard Delete:**
- **Soft Delete:** Chỉ đánh dấu `IsDeleted = true`, dữ liệu vẫn còn trong DB
- **Hard Delete:** Xóa vĩnh viễn khỏi DB bằng `Remove()` + `SaveChanges()`

> **Gợi ý:** Mở song song file controller (`.cs`), view (`.cshtml`), và service (`.cs`) khi đọc tài liệu để dễ hình dung và theo dõi code thực tế.

---

### 3.1. Quản lý sản phẩm (`Areas/Admin/Controllers/ProductsController.cs`)

#### 3.1.0. Tổng quan

**Controller:** `Areas/Admin/Controllers/ProductsController.cs`

**Authorization:** 
- `[Authorize(Roles = "Admin,Staff")]` - Chỉ Admin và Staff mới truy cập được
- Nếu user chưa đăng nhập hoặc không có role → redirect đến `/Identity/Account/Login`

**Dependencies (được inject qua constructor):**
- `ApplicationDbContext _context` - Truy cập database
- `ICloudinaryService _cloudinaryService` - Upload/xóa ảnh trên Cloudinary
- `ICacheInvalidationService _cacheInvalidation` - Xóa cache khi dữ liệu thay đổi
- `ILogger<ProductsController> _logger` - Ghi log

**Các action chính:**
- `Index(int page)` - Danh sách sản phẩm với phân trang (GET, trả `ProductListViewModel`)
- `Details(int id)` - Xem chi tiết + audit sản phẩm (GET)
- `Create()` - Tạo sản phẩm mới (GET: hiển thị form, POST: submit qua AJAX, trả JSON)
- `Edit(int id)` - Chỉnh sửa sản phẩm (GET + POST AJAX, trả JSON)
- `DeleteConfirmed(int id)` - Xóa mềm sản phẩm (POST AJAX, trả JSON)
- `ToggleFlashSale(int id, bool isFlashSale)` - Bật/tắt sản phẩm xu hướng (POST AJAX)

#### 3.1.1. Danh sách sản phẩm (`Index`)

**Action:** `Task<IActionResult> Index(int page = 1)`

**View:** `Areas/Admin/Views/Products/Index.cshtml`

**URL:** `/admin/products` hoặc `/admin/products?page=2`

##### Luồng xử lý chi tiết

**Bước 1: Admin truy cập URL**
- Admin click vào menu "Sản phẩm" hoặc truy cập trực tiếp `/admin/products`
- Nếu có tham số `?page=2` → hiển thị trang 2

**Bước 2: Controller nhận request**
```csharp
public async Task<IActionResult> Index(int page = 1)
{
    // page mặc định = 1 nếu không có tham số
}
```

**Bước 3: Query database - Đếm tổng số sản phẩm**
```csharp
var totalProducts = await _context.Products
    .CountAsync(p => !p.IsDeleted);
```
- **Giải thích:** Đếm tất cả sản phẩm chưa bị xóa (soft delete)
- **Tại sao cần:** Để tính tổng số trang cho pagination

**Bước 4: Tính toán pagination**
```csharp
const int pageSize = AppConstants.DefaultPageSize; // Thường là 10 hoặc 20
var totalPages = (int)Math.Ceiling((double)totalProducts / pageSize);
```
- **Ví dụ:** 
  - Tổng 47 sản phẩm, pageSize = 20
  - totalPages = Ceiling(47/20) = Ceiling(2.35) = 3 trang
- **Lưu ý:** Trang cuối có thể ít hơn pageSize

**Bước 5: Query sản phẩm với pagination**
```csharp
var products = await _context.Products
    .Where(p => !p.IsDeleted)
    .Include(p => p.Category)  // Load Category để lấy tên danh mục
    .Include(p => p.Images.Where(i => !i.IsDeleted))  // Load ảnh chưa xóa
    .OrderByDescending(p => p.CreatedAt)  // Mới nhất trước
    .Skip((page - 1) * pageSize)  // Bỏ qua các sản phẩm ở trang trước
    .Take(pageSize)  // Lấy đúng pageSize sản phẩm
    .ToListAsync();
```

**Giải thích từng phần:**

- **`.Where(p => !p.IsDeleted)`**: Lọc bỏ sản phẩm đã xóa (soft delete)
  - **Lưu ý:** Có thể bỏ dòng này vì `HasQueryFilter` đã tự động filter, nhưng giữ lại để code rõ ràng

- **`.Include(p => p.Category)`**: **Quan trọng!** Load dữ liệu liên quan (Category) trong cùng 1 query
  - **Nếu không có Include:** EF Core sẽ query riêng cho mỗi sản phẩm → N+1 problem (47 sản phẩm = 48 queries)
  - **Có Include:** Chỉ 1 query với JOIN → hiệu quả hơn nhiều

- **`.Include(p => p.Images.Where(i => !i.IsDeleted))`**: Load ảnh, nhưng chỉ lấy ảnh chưa xóa
  - **Lưu ý:** Có thể filter trong Include (EF Core 5.0+)

- **`.Skip((page - 1) * pageSize)`**: Bỏ qua số lượng sản phẩm ở các trang trước
  - **Ví dụ:** Trang 2, pageSize = 20 → Skip(20) (bỏ qua 20 sản phẩm đầu)

- **`.Take(pageSize)`**: Lấy đúng số lượng sản phẩm cho trang hiện tại

**Bước 6: Map Entity → ViewModel**
```csharp
var productViewModels = products.Select(p => new ProductViewModel
{
    Id = p.Id,
    Name = p.Name,
    Slug = p.Slug,
    Price = p.Price,
    DiscountPrice = p.DiscountPrice,
    Stock = p.Stock,
    CategoryName = p.Category?.Name ?? "N/A",  // Lấy tên danh mục
    IsActive = p.IsActive,
    IsFeatured = p.IsFeatured,
    MainImageUrl = p.Images
        .Where(i => !i.IsDeleted)
        .OrderBy(i => i.DisplayOrder)
        .FirstOrDefault()?.ImageUrl  // Ảnh đầu tiên làm ảnh chính
}).ToList();
```

**Tại sao cần ViewModel?**
- Entity `Product` có nhiều field không cần hiển thị (ví dụ: `CreatedAt`, `UpdatedAt`)
- Cần format dữ liệu (ví dụ: `CategoryName` thay vì `CategoryId`)
- Thêm field phục vụ UI (ví dụ: `MainImageUrl`)

**Bước 7: Gói vào ProductListViewModel**
```csharp
var viewModel = new ProductListViewModel
{
    Products = productViewModels,
    CurrentPage = page,
    TotalPages = totalPages,
    TotalProducts = totalProducts,
    PageSize = pageSize
};
```

**Bước 8: Trả về View**
```csharp
return View(viewModel);
```
- View nhận `ProductListViewModel` và render bảng HTML với pagination controls

##### Chi tiết business logic

| Thành phần | Business logic chi tiết | File/Hàm |
|------------|------------------------|----------|
| **Pagination** | `const int pageSize = AppConstants.DefaultPageSize;` (thường là 10 hoặc 20). Tính `totalPages = (int)Math.Ceiling((double)totalProducts / pageSize)`. View hiển thị nút "Trang trước", "Trang sau", số trang. | `ProductsController.Index()` + `ProductListViewModel` |
| **Filter soft delete** | Query tự động loại bỏ sản phẩm đã xóa nhờ `HasQueryFilter` trong `ApplicationDbContext`: `builder.Entity<Product>().HasQueryFilter(e => !e.IsDeleted)`. Tuy nhiên, trong controller vẫn dùng `.Where(p => !p.IsDeleted)` để rõ ràng. | `ApplicationDbContext.OnModelCreating()` |
| **Include related data** | `.Include(p => p.Category)` để lấy tên danh mục. `.Include(p => p.Images.Where(i => !i.IsDeleted))` để lấy ảnh chưa xóa. | `ProductsController.Index()` |
| **Map to ViewModel** | `ProductViewModel` chứa các trường cần hiển thị: `Id`, `Name`, `Slug`, `Price`, `DiscountPrice`, `Stock`, `CategoryName`, `IsActive`, `IsFeatured`, `MainImageUrl` (ảnh đầu tiên). | `ProductsController.Index()` (dòng 57-78) |
| **Toggle Flash Sale** | Nút "Xu hướng" trong view gọi AJAX POST `/admin/products/toggleflashsale?id=5&isFlashSale=true`. Action `ToggleFlashSale(int id, bool isFlashSale)` cập nhật `product.IsFeatured = isFlashSale`, sau đó invalidate cache. | `ProductsController.ToggleFlashSale()` (dòng 769-795) |

**Ghi chú cho người mới**:

- `Include()` là phương thức của Entity Framework Core để "nạp" dữ liệu liên quan (related entities) trong một lần query, tránh phải query nhiều lần (N+1 problem).
- ViewModel là lớp C# dùng để truyền dữ liệu từ Controller sang View, không phải entity trực tiếp. Lý do: tránh lộ thông tin nhạy cảm, tùy biến format hiển thị.

#### 3.1.2. Tạo sản phẩm mới (`Create`)

**Action GET:** `IActionResult Create()` - Hiển thị form trống  
**Action POST:** `Task<IActionResult> Create(ProductViewModel productViewModel)` - Xử lý submit form

**View:** `Areas/Admin/Views/Products/Create.cshtml`

**URL:** 
- GET: `/admin/products/create`
- POST: `/admin/products/create` (với `[HttpPost]` và `[ValidateAntiForgeryToken]`)

##### Luồng xử lý GET (Hiển thị form)

1. Admin click nút "Thêm mới" → truy cập `/admin/products/create`
2. Controller action `Create()` (GET) load danh sách categories để hiển thị dropdown
3. Trả về view với form trống, dropdown categories đã được điền sẵn

##### Luồng xử lý POST (Submit form) - Chi tiết từng bước

**Bước 1: Admin điền form và submit**

Form HTML có các field:
- `<input name="Name">` - Tên sản phẩm
- `<input name="Price">` - Giá gốc
- `<input name="DiscountPrice">` - Giá giảm
- `<input name="Stock">` - Tồn kho
- `<select name="CategoryId">` - Danh mục
- `<textarea name="Description">` - Mô tả
- `<input type="file" name="NewImages" multiple>` - Upload nhiều ảnh
- `<input type="hidden" name="__RequestVerificationToken">` - CSRF token

**Bước 2: Model Binding**

ASP.NET Core tự động bind dữ liệu từ form vào `ProductViewModel`:
```csharp
[HttpPost]
[ValidateAntiForgeryToken]
public async Task<IActionResult> Create(ProductViewModel productViewModel)
{
    // productViewModel.Name = "Vợt Pickleball Pro"
    // productViewModel.Price = null (vì form gửi string "1.500.000")
    // productViewModel.NewImages = List<IFormFile> (các file đã upload)
}
```

**Bước 3: Validation - Kiểm tra ModelState**

```csharp
if (!ModelState.IsValid)
{
    // Trả về JSON với danh sách lỗi
    return Json(new { success = false, errors = ModelState.Values.SelectMany(v => v.Errors) });
}
```

**Các validation rule (từ `ProductViewModel`):**
- `[Required]` - Bắt buộc nhập
- `[StringLength(200)]` - Độ dài tối đa
- `[Range(0, 999999999)]` - Giá trị trong khoảng

**Bước 4: Validate file ảnh**

```csharp
if (productViewModel.NewImages != null && productViewModel.NewImages.Count > 0)
{
    // Kiểm tra số lượng file
    if (productViewModel.NewImages.Count > 10)
    {
        return Json(new { success = false, message = "Tối đa 10 ảnh" });
    }
    
    // Kiểm tra từng file
    foreach (var file in productViewModel.NewImages)
    {
        // Kiểm tra size (max 5MB)
        if (file.Length > 5 * 1024 * 1024)
        {
            return Json(new { success = false, message = $"Ảnh {file.FileName} vượt quá 5MB" });
        }
        
        // Kiểm tra extension
        var allowedExtensions = new[] { ".jpg", ".jpeg", ".png", ".webp" };
        var extension = Path.GetExtension(file.FileName).ToLower();
        if (!allowedExtensions.Contains(extension))
        {
            return Json(new { success = false, message = $"Định dạng {extension} không được phép" });
        }
    }
}
```

**Bước 5: Sanitize input**

```csharp
productViewModel.Name = productViewModel.Name?.Trim();
productViewModel.Slug = productViewModel.Slug?.Trim();
productViewModel.Description = productViewModel.Description?.Trim();
```

**Tại sao cần Trim?** Loại bỏ khoảng trắng thừa ở đầu/cuối, tránh lỗi hiển thị

**Bước 6: Parse giá từ form**

**Vấn đề:** Form gửi giá dạng string "1.500.000" hoặc "1,500,000" (có dấu phân cách hàng nghìn)

```csharp
// Lấy giá từ Request.Form (vì Model Binding không parse được format này)
var priceString = Request.Form["Price"].ToString();
var discountPriceString = Request.Form["DiscountPrice"].ToString();

// Loại bỏ dấu phân cách
priceString = priceString.Replace(".", "").Replace(",", "").Trim();

// Parse sang decimal
if (!decimal.TryParse(priceString, out decimal price))
{
    return Json(new { success = false, message = "Giá không hợp lệ" });
}

// Tương tự cho discountPrice
```

**Bước 7: Validate giá**

```csharp
if (price < 0)
{
    return Json(new { success = false, message = "Giá phải >= 0" });
}

if (discountPrice < 0)
{
    return Json(new { success = false, message = "Giá giảm phải >= 0" });
}

if (discountPrice > price)
{
    return Json(new { success = false, message = "Giá giảm không được lớn hơn giá gốc" });
}
```

**Bước 8: Kiểm tra Category tồn tại**

```csharp
var category = await _context.Categories
    .FirstOrDefaultAsync(c => c.Id == productViewModel.CategoryId && !c.IsDeleted);

if (category == null)
{
    return Json(new { success = false, message = "Danh mục không tồn tại" });
}
```

**Bước 9: Tạo Entity Product**

```csharp
var product = new Product
{
    Name = productViewModel.Name,
    Slug = productViewModel.Slug ?? SlugGenerator.GenerateSlug(productViewModel.Name),
    Description = productViewModel.Description,
    Price = price,
    DiscountPrice = discountPrice,
    Stock = productViewModel.Stock,
    CategoryId = productViewModel.CategoryId,
    IsActive = productViewModel.IsActive,
    IsFeatured = productViewModel.IsFeatured,
    CreatedAt = DateTime.Now,
    UpdatedAt = DateTime.Now,
    IsDeleted = false
};

_context.Products.Add(product);
await _context.SaveChangesAsync();  // Lưu vào DB, nhận product.Id
```

**Lưu ý quan trọng:** Phải `SaveChangesAsync()` trước khi upload ảnh để có `product.Id` (cần ID để tạo `ProductImage`)

**Bước 10: Upload ảnh lên Cloudinary**

```csharp
if (productViewModel.NewImages != null && productViewModel.NewImages.Count > 0)
{
    // Upload tất cả ảnh lên Cloudinary
    var imageUrls = await _cloudinaryService.UploadImagesAsync(
        productViewModel.NewImages, 
        "products"  // Folder trên Cloudinary
    );
    
    // imageUrls = ["https://res.cloudinary.com/.../image1.jpg", "...", ...]
    
    // Tạo ProductImage cho mỗi URL
    var productImages = new List<ProductImage>();
    for (int i = 0; i < imageUrls.Count; i++)
    {
        productImages.Add(new ProductImage
        {
            ProductId = product.Id,  // FK đến Product
            ImageUrl = imageUrls[i],
            CloudinaryPublicId = ExtractPublicId(imageUrls[i]),  // Lưu để xóa sau này
            DisplayOrder = i,  // Ảnh đầu tiên = 0
            IsPrimary = (i == 0),  // Ảnh đầu tiên là ảnh chính
            AltText = product.Name,
            CreatedAt = DateTime.Now
        });
    }
    
    _context.ProductImages.AddRange(productImages);
    await _context.SaveChangesAsync();
}
```

**Giải thích Cloudinary Service:**

`ICloudinaryService.UploadImagesAsync()` thực hiện:
1. Với mỗi file `IFormFile`:
   - Đọc stream từ file
   - Upload lên Cloudinary API
   - Cloudinary tự động resize/compress theo cấu hình
   - Trả về URL công khai (public URL)
2. Trả về danh sách URL

**Tại sao dùng Cloudinary?**
- Tiết kiệm dung lượng server (ảnh lưu trên cloud)
- CDN tự động (ảnh load nhanh từ server gần nhất)
- Tự động resize/optimize ảnh
- Có thể xóa ảnh qua API

**Bước 11: Invalidate Cache**

```csharp
_cacheInvalidation.InvalidateProduct(product);
```

**Tại sao cần?** 
- Trang Home có cache danh sách sản phẩm featured
- Nếu không invalidate → khách hàng vẫn thấy dữ liệu cũ
- Sau khi invalidate → lần truy cập tiếp theo sẽ query lại từ DB

**Bước 12: Ghi Log**

```csharp
_logger.LogInformation("Admin {UserId} đã tạo sản phẩm {ProductId}: {ProductName}", 
    User.GetUserId(), product.Id, product.Name);
```

**Mục đích:** Audit trail, biết ai tạo, khi nào tạo

**Bước 13: Trả về kết quả**

```csharp
return Json(new { 
    success = true, 
    message = "Tạo sản phẩm thành công",
    productId = product.Id 
});
```

View nhận JSON và hiển thị thông báo thành công, có thể redirect đến trang edit hoặc danh sách

##### Chi tiết business logic

| Thành phần | Business logic chi tiết | File/Hàm |
|------------|------------------------|----------|
| **Model Validation** | `ModelState.IsValid` kiểm tra các attribute validation trong `ProductViewModel` (ví dụ: `[Required]`, `[Range]`). Nếu không hợp lệ, trả về JSON với danh sách lỗi. | `ProductsController.Create()` (dòng 153-157) |
| **File Validation** | `FileValidationHelper.ValidateImageFiles()` kiểm tra: số lượng file <= 10, mỗi file <= 5MB, định dạng là `.jpg`, `.jpeg`, `.png`, `.webp`. Nếu không hợp lệ, trả về lỗi. | `Helpers/FileValidationHelper.cs` (nếu có) hoặc inline trong controller |
| **Parse giá từ form** | Form có thể gửi giá dạng "1.500.000" hoặc "1,500,000". Code xử lý: `priceString.Replace(".", "").Replace(",", "").Trim()` rồi `decimal.TryParse()`. | `ProductsController.Create()` (dòng 186-198) |
| **Validate giá** | Kiểm tra: `price >= 0`, `discountPrice >= 0`, `discountPrice <= price`. Nếu vi phạm, trả về JSON lỗi. | `ProductsController.Create()` (dòng 219-232) |
| **Upload Cloudinary** | `ICloudinaryService.UploadImagesAsync()` nhận `List<IFormFile>`, upload từng file lên Cloudinary, trả về `List<string>` (danh sách URL). Service tự động resize/compress theo cấu hình Cloudinary. | `Services/Implementations/CloudinaryService.cs` (dòng 54-79) |
| **Lưu ProductImage** | Sau khi upload, tạo entity `ProductImage` cho mỗi URL. `DisplayOrder` bắt đầu từ 0, tăng dần. `IsPrimary = true` cho ảnh đầu tiên. | `ProductsController.Create()` (dòng 262-274) |
| **Cache Invalidation** | `_cacheInvalidation.InvalidateProduct(product)` xóa cache liên quan đến sản phẩm này (ví dụ: cache trang Home có danh sách sản phẩm xu hướng). | `Services/Caching/ICacheInvalidationService` |

**Ví dụ cụ thể**:

```
Admin tạo sản phẩm "Vợt Pickleball Pro" với giá 1.500.000đ, giá giảm 1.200.000đ, upload 3 ảnh.

1. Form submit → `Create(ProductViewModel)`.
2. Validation: giá hợp lệ (1.500.000 > 1.200.000), file ảnh hợp lệ (3 file < 5MB).
3. Tạo `Product` entity → `SaveChangesAsync()` → nhận `product.Id = 100`.
4. Upload 3 ảnh lên Cloudinary → nhận 3 URL: `["https://res.cloudinary.com/.../image1.jpg", "...", "..."]`.
5. Tạo 3 `ProductImage`:
   - Image 1: `DisplayOrder=0`, `IsPrimary=true`, `ImageUrl="...image1.jpg"`.
   - Image 2: `DisplayOrder=1`, `IsPrimary=false`, `ImageUrl="...image2.jpg"`.
   - Image 3: `DisplayOrder=2`, `IsPrimary=false`, `ImageUrl="...image3.jpg"`.
6. `SaveChangesAsync()` → lưu 3 ảnh vào DB.
7. Invalidate cache → xóa cache trang Home.
8. Trả về JSON `{ success: true }` → view hiển thị thông báo "Tạo thành công".
```

#### 3.1.3. Chỉnh sửa sản phẩm (`Edit`)

**Action GET:** `Task<IActionResult> Edit(int? id)` - Hiển thị form với dữ liệu sẵn  
**Action POST:** `Task<IActionResult> Edit(int id, ProductViewModel productViewModel)` - Xử lý submit

**View:** `Areas/Admin/Views/Products/Edit.cshtml`

**URL:**
- GET: `/admin/products/edit/5`
- POST: `/admin/products/edit/5`

##### Luồng xử lý GET (Hiển thị form)

1. Admin click nút "Sửa" → truy cập `/admin/products/edit/5`
2. Controller load sản phẩm từ DB:
```csharp
var product = await _context.Products
    .Include(p => p.Category)
    .Include(p => p.Images.Where(i => !i.IsDeleted))
    .FirstOrDefaultAsync(p => p.Id == id && !p.IsDeleted);
```
3. Map Entity → ViewModel (điền sẵn dữ liệu vào form)
4. Trả về view với form đã có dữ liệu

##### Luồng xử lý POST (Submit form) - Chi tiết

**Bước 1: Admin chỉnh sửa và submit**

Admin có thể:
- Thay đổi thông tin: tên, giá, mô tả, tồn kho
- **Xóa ảnh cũ:** Checkbox "Xóa" bên cạnh mỗi ảnh → gửi `ImagesToDelete = "1,2,3"` (comma-separated IDs)
- **Thêm ảnh mới:** Input file `NewImages` → upload thêm ảnh

**Bước 2: Clear ModelState cho các field parse thủ công**

```csharp
// Clear ModelState cho các field sẽ parse thủ công
ModelState.Remove(nameof(ProductViewModel.Price));
ModelState.Remove(nameof(ProductViewModel.DiscountPrice));
ModelState.Remove(nameof(ProductViewModel.Stock));
ModelState.Remove(nameof(ProductViewModel.ImagesToDelete));

// Sau đó validate lại
if (!ModelState.IsValid)
{
    return Json(new { success = false, errors = ... });
}
```

**Tại sao cần Clear?** Vì Model Binding có thể fail khi parse giá (format "1.500.000"), nhưng ta sẽ parse thủ công sau

**Bước 3: Parse giá và ImagesToDelete**

```csharp
// Parse giá (tương tự Create)
var priceString = Request.Form["Price"].ToString();
priceString = priceString.Replace(".", "").Replace(",", "").Trim();
decimal.TryParse(priceString, out decimal price);

// Parse ImagesToDelete
var imagesToDeleteString = Request.Form["ImagesToDelete"].ToString();
var imagesToDeleteIds = new List<int>();
if (!string.IsNullOrEmpty(imagesToDeleteString))
{
    imagesToDeleteIds = imagesToDeleteString
        .Split(',')
        .Select(id => int.Parse(id.Trim()))
        .ToList();
}
// imagesToDeleteIds = [1, 2, 3]
```

**Bước 4: Load sản phẩm từ DB**

```csharp
var product = await _context.Products
    .Include(p => p.Images.Where(i => !i.IsDeleted))
    .FirstOrDefaultAsync(p => p.Id == id && !p.IsDeleted);

if (product == null)
{
    return Json(new { success = false, message = "Sản phẩm không tồn tại" });
}
```

**Bước 5: Cập nhật thông tin sản phẩm**

```csharp
product.Name = productViewModel.Name;
product.Slug = productViewModel.Slug ?? SlugGenerator.GenerateSlug(productViewModel.Name);
product.Description = productViewModel.Description;
product.Price = price;
product.DiscountPrice = discountPrice;
product.Stock = productViewModel.Stock;
product.CategoryId = productViewModel.CategoryId;
product.IsActive = productViewModel.IsActive;
product.IsFeatured = productViewModel.IsFeatured;
product.UpdatedAt = DateTime.Now;  // Quan trọng: cập nhật thời gian
```

**Bước 6: Xử lý xóa ảnh cũ**

```csharp
if (imagesToDeleteIds.Any())
{
    foreach (var imageId in imagesToDeleteIds)
    {
        var image = await _context.ProductImages
            .FirstOrDefaultAsync(i => i.Id == imageId && i.ProductId == product.Id);
        
        if (image != null)
        {
            // Xóa ảnh trên Cloudinary
            try
            {
                if (!string.IsNullOrEmpty(image.CloudinaryPublicId))
                {
                    await _cloudinaryService.DeleteImageAsync(image.CloudinaryPublicId);
                }
            }
            catch (Exception ex)
            {
                // Log warning nhưng vẫn tiếp tục xóa bản ghi trong DB
                _logger.LogWarning(ex, "Không thể xóa ảnh trên Cloudinary: {PublicId}", 
                    image.CloudinaryPublicId);
            }
            
            // Xóa vĩnh viễn bản ghi trong DB (hard delete)
            _context.ProductImages.Remove(image);
        }
    }
}
```

**Tại sao hard delete ProductImage?**
- Ảnh đã xóa trên Cloudinary → không cần giữ bản ghi
- Khác với Product (soft delete) vì cần giữ lịch sử đơn hàng

**Bước 7: Upload ảnh mới (nếu có)**

```csharp
if (productViewModel.NewImages != null && productViewModel.NewImages.Count > 0)
{
    // Tính DisplayOrder cho ảnh mới
    var maxDisplayOrder = product.Images
        .Where(i => !i.IsDeleted)
        .Select(i => i.DisplayOrder)
        .DefaultIfEmpty(-1)
        .Max();
    
    // Upload ảnh lên Cloudinary
    var imageUrls = await _cloudinaryService.UploadImagesAsync(
        productViewModel.NewImages, 
        "products"
    );
    
    // Tạo ProductImage cho mỗi ảnh mới
    var newProductImages = new List<ProductImage>();
    for (int i = 0; i < imageUrls.Count; i++)
    {
        newProductImages.Add(new ProductImage
        {
            ProductId = product.Id,
            ImageUrl = imageUrls[i],
            CloudinaryPublicId = ExtractPublicId(imageUrls[i]),
            DisplayOrder = maxDisplayOrder + i + 1,  // Tiếp tục từ ảnh cuối cùng
            IsPrimary = false,  // Không đổi ảnh chính khi thêm mới
            AltText = product.Name,
            CreatedAt = DateTime.Now
        });
    }
    
    _context.ProductImages.AddRange(newProductImages);
}
```

**Bước 8: Lưu thay đổi với Concurrency Handling**

```csharp
try
{
    _context.Update(product);
    await _context.SaveChangesAsync();
}
catch (DbUpdateConcurrencyException ex)
{
    // Sản phẩm đã bị thay đổi bởi người khác
    _logger.LogWarning(ex, "Concurrency conflict khi sửa sản phẩm {ProductId}", product.Id);
    return Json(new { 
        success = false, 
        message = "Sản phẩm đã bị thay đổi bởi người khác. Vui lòng tải lại trang." 
    });
}
```

**Giải thích Concurrency Exception:**
- Admin A mở form edit sản phẩm
- Admin B sửa sản phẩm cùng lúc → lưu trước
- Admin A submit form → EF Core phát hiện `UpdatedAt` đã thay đổi → throw `DbUpdateConcurrencyException`
- Trả về thông báo yêu cầu tải lại trang

**Bước 9: Invalidate Cache + Log**

```csharp
_cacheInvalidation.InvalidateProduct(product);
_logger.LogInformation("Admin {UserId} đã sửa sản phẩm {ProductId}: {ProductName}", 
    User.GetUserId(), product.Id, product.Name);
```

**Bước 10: Trả về kết quả**

```csharp
return Json(new { 
    success = true, 
    message = "Cập nhật sản phẩm thành công" 
});
```

##### Chi tiết business logic

| Thành phần | Business logic chi tiết | File/Hàm |
|------------|------------------------|----------|
| **Parse ImagesToDelete** | View gửi danh sách ID ảnh cần xóa dạng string "1,2,3". Controller parse: `imagesToDeleteString.Split(',').Select(int.Parse).ToList()`. | `ProductsController.Edit()` (dòng 574-591) |
| **Xóa ảnh trên Cloudinary** | Với mỗi ảnh cần xóa, lấy `CloudinaryPublicId` từ entity `ProductImage`, gọi `_cloudinaryService.DeleteImageAsync(publicId)`. Nếu lỗi, log warning nhưng vẫn tiếp tục xóa bản ghi trong DB. | `ProductsController.Edit()` (dòng 604-620) |
| **Hard delete ProductImage** | `_context.ProductImages.Remove(image)` → `SaveChangesAsync()`. Khác với soft delete của Product, ảnh bị xóa vĩnh viễn. | `ProductsController.Edit()` (dòng 622-624) |
| **Thêm ảnh mới** | Tính `maxDisplayOrder = product.Images.Where(i => !i.IsDeleted).Max(i => i.DisplayOrder)`. Ảnh mới có `DisplayOrder = maxDisplayOrder + i + 1`. | `ProductsController.Edit()` (dòng 651-667) |
| **Concurrency handling** | Bắt `DbUpdateConcurrencyException` nếu sản phẩm đã bị thay đổi bởi người khác. Trả về thông báo yêu cầu tải lại trang. | `ProductsController.Edit()` (dòng 694-704) |

**Ghi chú cho người mới**:

- **Soft delete** (Product): Chỉ đánh dấu `IsDeleted = true`, dữ liệu vẫn còn trong DB. Lý do: giữ lịch sử đơn hàng, có thể khôi phục.
- **Hard delete** (ProductImage): Xóa vĩnh viễn khỏi DB. Lý do: ảnh đã xóa trên Cloudinary, không cần giữ bản ghi.

#### 3.1.4. Xóa sản phẩm (`Delete`)

**Action POST**: `Task<IActionResult> DeleteConfirmed(int id)`

##### Luồng xử lý

1. Admin bấm nút "Xóa" trong danh sách.
2. JavaScript gửi AJAX POST `/admin/products/delete/5` với `[ValidateAntiForgeryToken]`.
3. Controller nhận `id`.
4. **Load sản phẩm**: `_context.Products.FindAsync(id)`.
5. **Kiểm tra**:
   - Sản phẩm tồn tại.
   - Sản phẩm chưa bị xóa (`!product.IsDeleted`).
6. **Soft delete**:
   - `product.IsDeleted = true`.
   - `product.IsActive = false`.
   - `product.UpdatedAt = DateTime.Now`.
7. **Lưu**: `SaveChangesAsync()`.
8. **Invalidate cache** + **Log**.
9. Trả về JSON `{ success: true }`.

##### Chi tiết business logic

| Thành phần | Business logic chi tiết | File/Hàm |
|------------|------------------------|----------|
| **Soft delete** | Không xóa vĩnh viễn, chỉ đánh dấu `IsDeleted = true`. Sản phẩm vẫn còn trong DB, nhưng query mặc định sẽ không lấy ra (nhờ `HasQueryFilter`). | `ProductsController.DeleteConfirmed()` (dòng 744-746) |
| **Tại sao soft delete?** | - Giữ lịch sử: đơn hàng cũ vẫn thấy tên sản phẩm đã mua.<br>- Audit: biết ai xóa, khi nào xóa.<br>- Khôi phục: có thể khôi phục nếu xóa nhầm. | `ProductsController.DeleteConfirmed()` |

**Lưu ý**: Ảnh sản phẩm (`ProductImage`) **không bị xóa** khi xóa sản phẩm. Nếu muốn xóa ảnh, cần thêm logic xóa ảnh trong action `DeleteConfirmed`.

---

### 3.2. Quản lý danh mục (`Areas/Admin/Controllers/CategoriesController.cs`)

- **Controller**: `Areas/Admin/Controllers/CategoriesController.cs`
- **Authorization**: `[Authorize(Roles = "Admin,Staff")]`
- **Dependencies**: `ApplicationDbContext`, `ICacheInvalidationService`, `ILogger`

#### 3.2.1. Danh sách danh mục (`Index`)

**Action**: `Task<IActionResult> Index()`

**View**: `Areas/Admin/Views/Categories/Index.cshtml`

##### Luồng xử lý

1. Admin truy cập `/admin/categories`.
2. Controller load **tất cả** categories (không phân trang, vì thường ít).
3. Sắp xếp theo `DisplayOrder` tăng dần, sau đó theo `Name`.
4. Map entity → `CategoryViewModel`, tính `ProductCount` (số sản phẩm thuộc danh mục).
5. Trả về view hiển thị bảng hoặc danh sách có thể drag & drop để sắp xếp.

##### Chi tiết business logic

| Thành phần | Business logic chi tiết | File/Hàm |
|------------|------------------------|----------|
| **DisplayOrder** | Mỗi category có `DisplayOrder` (int) để sắp xếp thứ tự hiển thị trên menu. Giá trị nhỏ hơn = hiển thị trước. | `CategoriesController.Index()` (dòng 37-39) |
| **ProductCount** | Tính số sản phẩm thuộc danh mục: `_context.Products.Count(p => p.CategoryId == c.Id)`. Hiển thị trong view để admin biết danh mục nào đang có sản phẩm. | `CategoriesController.Index()` (dòng 51) |
| **Drag & Drop reorder** | View có thể có JavaScript để drag & drop sắp xếp lại thứ tự. Khi thả, gọi AJAX POST `/admin/categories/reorder` với danh sách ID mới. | `CategoriesController.Reorder()` (dòng 416-453) |

#### 3.2.2. Tạo danh mục mới (`Create`)

**Action GET**: `IActionResult Create()`  
**Action POST**: `Task<IActionResult> Create(CategoryViewModel categoryViewModel)`

##### Luồng xử lý (POST)

1. Admin điền form (tên, slug, mô tả, `DisplayOrder`, `IsActive`).
2. Form submit POST `/admin/categories/create`.
3. **Validation**: `ModelState.IsValid`.
4. **Xử lý DisplayOrder**:
   - Nếu `DisplayOrder <= 0`: tự động tính `maxOrder + 1`.
   - Nếu `DisplayOrder` trùng với danh mục khác: tăng thứ tự của các danh mục >= `DisplayOrder` lên 1.
5. **Tạo entity Category**:
   - Map từ ViewModel → Entity.
   - Set `CreatedAt = DateTime.Now`.
   - `_context.Categories.Add(category)` → `SaveChangesAsync()`.
6. **Invalidate cache** + **Log**.
7. Redirect về `Index`.

##### Chi tiết business logic

| Thành phần | Business logic chi tiết | File/Hàm |
|------------|------------------------|----------|
| **Auto DisplayOrder** | Nếu không nhập `DisplayOrder` hoặc <= 0, tự động tính: `maxOrder = _context.Categories.Where(c => !c.IsDeleted).Max(c => c.DisplayOrder) ?? 0; displayOrder = maxOrder + 1;`. | `CategoriesController.Create()` (dòng 117-124) |
| **Xử lý trùng DisplayOrder** | Nếu `DisplayOrder = 5` nhưng đã có danh mục khác có `DisplayOrder = 5`, thì tăng tất cả danh mục có `DisplayOrder >= 5` lên 1. | `CategoriesController.Create()` (dòng 128-147) |

#### 3.2.3. Chỉnh sửa danh mục (`Edit`)

**Action GET**: `Task<IActionResult> Edit(int? id)`  
**Action POST**: `Task<IActionResult> Edit(int id, CategoryViewModel categoryViewModel)`

##### Luồng xử lý (POST)

1. Admin chỉnh sửa thông tin danh mục, có thể thay đổi `DisplayOrder`.
2. Form submit POST `/admin/categories/edit/5`.
3. **Validation**: `ModelState.IsValid`.
4. **Xử lý thay đổi DisplayOrder**:
   - Nếu `newDisplayOrder > oldDisplayOrder` (di chuyển xuống): giảm thứ tự của các danh mục từ `oldDisplayOrder+1` đến `newDisplayOrder` xuống 1.
   - Nếu `newDisplayOrder < oldDisplayOrder` (di chuyển lên): tăng thứ tự của các danh mục từ `newDisplayOrder` đến `oldDisplayOrder-1` lên 1.
5. **Cập nhật entity**: Gán các trường từ ViewModel → Entity, set `UpdatedAt = DateTime.Now`.
6. **Lưu**: `SaveChangesAsync()`.
7. **Invalidate cache** + **Log**.
8. Redirect về `Index`.

##### Chi tiết business logic

| Thành phần | Business logic chi tiết | File/Hàm |
|------------|------------------------|----------|
| **Di chuyển DisplayOrder** | Khi thay đổi `DisplayOrder` từ 3 → 7:<br>- Tìm các danh mục có `DisplayOrder` từ 4 đến 7.<br>- Giảm `DisplayOrder` của chúng xuống 1.<br>- Set `DisplayOrder = 7` cho danh mục hiện tại. | `CategoriesController.Edit()` (dòng 238-287) |

#### 3.2.4. Xóa danh mục (`Delete`)

**Action POST**: `Task<IActionResult> DeleteConfirmed(int id)`

##### Luồng xử lý

1. Admin bấm nút "Xóa".
2. AJAX POST `/admin/categories/delete/5`.
3. **Load category**: `_context.Categories.FindAsync(id)`.
4. **Kiểm tra**:
   - Category tồn tại.
   - Category chưa bị xóa.
   - **Quan trọng**: Kiểm tra category có sản phẩm không: `_context.Products.CountAsync(p => p.CategoryId == category.Id && !p.IsDeleted) > 0`.
   - Nếu có sản phẩm → trả về lỗi: "Không thể xóa danh mục này vì đang có X sản phẩm".
5. **Soft delete**:
   - `category.IsDeleted = true`.
   - `category.IsActive = false`.
   - `category.UpdatedAt = DateTime.Now`.
6. **Lưu**: `SaveChangesAsync()`.
7. **Invalidate cache** + **Log**.
8. Trả về JSON success.

##### Chi tiết business logic

| Thành phần | Business logic chi tiết | File/Hàm |
|------------|------------------------|----------|
| **Kiểm tra sản phẩm** | Trước khi xóa, phải kiểm tra category có sản phẩm không. Nếu có, không cho xóa (vì sản phẩm cần category). Admin phải xóa hoặc chuyển sản phẩm sang danh mục khác trước. | `CategoriesController.DeleteConfirmed()` (dòng 375-381) |
| **Tại sao không cho xóa?** | Quan hệ `Product` → `Category` là `Many-to-One` với `DeleteBehavior.Restrict`. Nếu xóa category mà vẫn có sản phẩm, sẽ vi phạm foreign key constraint. | `ApplicationDbContext.OnModelCreating()` |

---

### 3.3. Quản lý Banner (`Areas/Admin/Controllers/BannersController.cs`)

#### 3.3.0. Tổng quan

**Controller:** `Areas/Admin/Controllers/BannersController.cs`

**Authorization:** `[Authorize(Roles = "Admin,Staff")]`

**Mục đích:** Quản lý các banner quảng cáo hiển thị trên trang chủ (carousel/slider)

**Entity `Banner`** (kế thừa `BaseEntity`):
- `Id` - Primary key
- `ImageUrl` - URL ảnh banner (từ Cloudinary)
- `CloudinaryPublicId` - PublicId trên Cloudinary (dùng để xóa ảnh)
- `DisplayOrder` - Thứ tự hiển thị (số nhỏ hơn = hiển thị trước)
- `IsActive` - Bật/tắt hiển thị
- Các trường kế thừa từ `BaseEntity`: `CreatedAt`, `UpdatedAt`, `IsDeleted`, `CreatedBy`, `UpdatedBy`, `DeletedBy`

#### 3.3.1. Danh sách Banner (`Index`)

**Action:** `Task<IActionResult> Index(int page = 1)`

**View:** `Areas/Admin/Views/Banners/Index.cshtml`

**Luồng xử lý:**
1. Admin truy cập `/admin/banners?page=1`.
2. Controller tạo query `_context.Banners.OrderBy(b => b.DisplayOrder).ThenByDescending(b => b.CreatedAt)` và tính `totalItems`, `totalPages` theo `AppConstants.DefaultPageSize`.
3. Áp dụng **pagination** bằng `.Skip((page - 1) * pageSize).Take(pageSize)`.
4. Map Entity → `BannerViewModel` (Id, ImageUrl, DisplayOrder, IsActive, CreatedAt, UpdatedAt, CloudinaryPublicId).
5. Nếu user hiện tại là **Admin**, controller nạp thêm thông tin user (CreatedBy/UpdatedBy/DeletedBy) và đổ vào các field `CreatedByName`, `UpdatedByName`, `DeletedByName` trong ViewModel.
6. Gói vào `BannerListViewModel` (Banners, CurrentPage, TotalPages, TotalItems, PageSize) và trả về View.

**Ý nghĩa:**  
- Đảm bảo danh sách banner **có phân trang**, không load toàn bộ để tránh chậm khi số lượng banner lớn.  
- Audit (ai tạo/sửa/xóa) chỉ hiển thị cho **Admin**, Staff vẫn xem được danh sách nhưng không thấy chi tiết audit.

#### 3.3.2. Tạo Banner mới (`Create`)

**Action GET:** `Task<IActionResult> Create()`  
**Action POST:** `Task<IActionResult> Create(BannerViewModel viewModel)` (trả JSON cho AJAX)

**Luồng xử lý (POST) tóm tắt:**

1. **Admin điền form:**
   - Chọn **ảnh banner** (bắt buộc, 1 file).
   - Nhập `DisplayOrder` (tùy chọn, nếu để 0 sẽ tự gợi ý tiếp theo).
   - Chọn trạng thái `IsActive`.

2. **Validation:**
   - Kiểm tra `ModelState.IsValid`.
   - Bắt buộc có `NewImage`.
   - Kiểm tra `DisplayOrder` trong khoảng **0–999**.
   - Validate file ảnh: dung lượng tối đa 5MB, định dạng hợp lệ (`.jpg`, `.jpeg`, `.png`, `.webp`) bằng `FileValidationHelper.ValidateImageFile(...)`.

3. **Tính toán DisplayOrder:**
   - Nếu `DisplayOrder == 0`: lấy `maxDisplayOrder` trong các banner chưa xóa, gán `finalDisplayOrder = maxDisplayOrder + 1`.
   - Nếu `DisplayOrder > 0`: dùng nguyên giá trị người dùng nhập.

4. **Upload ảnh lên Cloudinary:**
```csharp
var imageUrls = await _cloudinaryService.UploadImagesAsync(
    new List<IFormFile> { viewModel.NewImage },
    "banners"
);
var imageUrl = imageUrls.FirstOrDefault() ?? string.Empty;
```

5. **Tạo entity `Banner` kèm audit:**
```csharp
var currentUserId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;

var banner = new Banner
{
    ImageUrl = imageUrl,
    DisplayOrder = finalDisplayOrder,
    IsActive = viewModel.IsActive,
    CreatedAt = DateTime.Now,
    CloudinaryPublicId = CloudinaryHelper.ExtractPublicId(imageUrl),
    CreatedBy = currentUserId
};

_context.Banners.Add(banner);
await _context.SaveChangesAsync();
```

6. **Invalidate cache + Log:**
   - Xóa cache theo prefix: `_cache.RemoveByPrefix(CacheKeys.BannerPrefix);`
   - Xóa cache danh sách banner trang chủ: `_cache.Remove(CacheKeys.HomepageBanners);`
   - Ghi log: `Banner created successfully ...`.

7. **Trả về JSON** cho AJAX: `{ success = true, message = "Banner đã được tạo thành công!" }`.

#### 3.3.3. Hiển thị trên trang chủ

**Controller:** `Areas/Customer/Controllers/HomeController.cs`

**Action:** `Index()`

**Code:**
```csharp
var banners = await _context.Banners
    .Where(b => b.IsActive && !b.IsDeleted)
    .OrderBy(b => b.DisplayOrder)
    .ToListAsync();

viewModel.Banners = banners;
```

**View:** `Areas/Customer/Views/Home/Index.cshtml`

**Render carousel Bootstrap:**
```html
<div id="bannerCarousel" class="carousel slide">
    @foreach (var banner in Model.Banners)
    {
        <div class="carousel-item">
            <a href="@banner.LinkUrl">
                <img src="@banner.ImageUrl" alt="@banner.Title">
            </a>
        </div>
    }
</div>
```

**Lưu ý:** Banner chỉ hiển thị khi `IsActive = true` và `IsDeleted = false`

---

### 3.4. Quản lý Tin tức (`Areas/Admin/Controllers/NewsController.cs`)

#### 3.4.0. Tổng quan

**Controller:** `Areas/Admin/Controllers/NewsController.cs`

**Authorization:** `[Authorize(Roles = "Admin,Staff")]`

**Mục đích:** Quản lý các bài viết blog/tin tức cho website

**Entity `News`:**
- `Id` - Primary key
- `Title` - Tiêu đề bài viết
- `Slug` - URL-friendly (ví dụ: "huong-dan-choi-pickleball")
- `Content` - Nội dung HTML (có thể dùng rich text editor như TinyMCE, CKEditor)
- `ThumbnailUrl` - Ảnh đại diện (từ Cloudinary)
- `AuthorId` - FK đến User (người viết bài)
- `CategoryId` - FK đến NewsCategory
- `IsPublished` - Đã publish chưa (chỉ bài đã publish mới hiển thị cho khách)
- `IsFeatured` - Bài viết nổi bật (hiển thị ở trang chủ)
- `PublishedAt` - Thời điểm publish (null nếu chưa publish)
- `ViewCount` - Số lượt xem
- `IsDeleted` - Soft delete flag
- `CreatedAt`, `UpdatedAt` - Timestamp

#### 3.4.1. Tạo bài viết mới (`Create`)

**Luồng xử lý:**

1. **Admin điền form:**
   - Title, Content (HTML)
   - Upload ảnh đại diện
   - Chọn Category
   - Chọn Author (mặc định = user hiện tại)
   - Checkbox "Publish ngay" hoặc "Lưu nháp"

2. **Validation:**
   - Title, Content bắt buộc
   - Slug tự động generate từ Title (nếu không nhập)
   - Ảnh đại diện: max 5MB

3. **Tạo entity:**
```csharp
var news = new News
{
    Title = newsViewModel.Title,
    Slug = newsViewModel.Slug ?? SlugGenerator.GenerateSlug(newsViewModel.Title),
    Content = newsViewModel.Content,
    ThumbnailUrl = thumbnailUrl,  // Từ Cloudinary
    AuthorId = newsViewModel.AuthorId ?? User.GetUserId(),
    CategoryId = newsViewModel.CategoryId,
    IsPublished = newsViewModel.PublishNow,  // Nếu check "Publish ngay"
    IsFeatured = newsViewModel.IsFeatured,
    PublishedAt = newsViewModel.PublishNow ? DateTime.Now : null,
    ViewCount = 0,
    CreatedAt = DateTime.Now
};

_context.News.Add(news);
await _context.SaveChangesAsync();
```

#### 3.4.2. Publish/Unpublish

**Action:** `Task<IActionResult> TogglePublish(int id)`

**Luồng:**
1. Load bài viết từ DB
2. Toggle `IsPublished`:
   - Nếu `IsPublished = false` → set `true`, `PublishedAt = DateTime.Now`
   - Nếu `IsPublished = true` → set `false`, `PublishedAt = null`
3. `SaveChangesAsync()`
4. Invalidate cache

**Lưu ý:** Chỉ bài viết đã publish (`IsPublished = true`) mới hiển thị cho khách hàng

#### 3.4.3. Hiển thị cho khách hàng

**Controller:** `Areas/Customer/Controllers/NewsController.cs`

**Action `Details(string slug)`:**
```csharp
public async Task<IActionResult> Details(string slug)
{
    var news = await _context.News
        .Include(n => n.Author)
        .Include(n => n.Category)
        .FirstOrDefaultAsync(n => n.Slug == slug 
            && n.IsPublished 
            && !n.IsDeleted);
    
    if (news == null)
    {
        return NotFound();
    }
    
    // Tăng ViewCount
    news.ViewCount++;
    await _context.SaveChangesAsync();
    
    return View(news);
}
```

**URL:** `/news/huong-dan-choi-pickleball` (dùng slug thay vì ID)

#### 3.4.4. Quản lý Danh mục Tin tức (`NewsCategoryController.cs`)

**Controller:** `Areas/Admin/Controllers/NewsCategoryController.cs`

**Mục đích:** Phân loại bài viết (ví dụ: "Tin tức", "Hướng dẫn", "Khuyến mãi")

**Entity `NewsCategory`:**
- Tương tự `Category` (sản phẩm)
- `Name`, `Slug`, `Description`
- `DisplayOrder`, `IsActive`, `IsDeleted`

**CRUD:** Tương tự Categories, nhưng dành cho News

**Lưu ý:** Trước khi xóa category, phải kiểm tra có bài viết nào thuộc category đó không

---

### 3.5. Tính năng phụ trợ

#### 3.5.1. Slug tự động

**File**: `wwwroot/js/admin-slug.js`

**Mục đích**: Tự động tạo slug từ tên sản phẩm/danh mục khi admin nhập tên.

**Cách hoạt động**:

1. Admin nhập tên vào input `#Name`.
2. JavaScript lắng nghe sự kiện `input` hoặc `blur`.
3. Tự động điền slug vào input `#Slug`:
   - Chuyển sang chữ thường.
   - Thay khoảng trắng bằng dấu gạch ngang `-`.
   - Loại bỏ ký tự đặc biệt.
   - Thay "đ" → "d", "Đ" → "d".

**Code mẫu** (trong `admin-slug.js`):

```javascript
document.getElementById('Name').addEventListener('input', function() {
    var slug = this.value
        .toLowerCase()
        .replace(/ /g, '-')
        .replace(/[^a-z0-9-]/g, '')
        .replace(/đ/g, 'd')
        .replace(/Đ/g, 'd');
    document.getElementById('Slug').value = slug;
});
```

#### 3.5.2. Soft Delete & Query Filter

**Cơ chế**: Nhiều bảng (`Product`, `Category`, `News`, `Banner`, `NewsCategory`) sử dụng cột `IsDeleted` (bool) để đánh dấu xóa mềm.

**Cách hoạt động**:

1. Khi xóa: Set `IsDeleted = true`, `IsActive = false`, `UpdatedAt = DateTime.Now`.
2. Query Filter: Trong `ApplicationDbContext.OnModelCreating()`:
   ```csharp
   builder.Entity<Product>().HasQueryFilter(e => !e.IsDeleted);
   ```
3. Kết quả: Mọi query mặc định (`_context.Products.ToListAsync()`) tự động loại bỏ bản ghi đã xóa.
4. Để lấy bản ghi đã xóa: Dùng `_context.Products.IgnoreQueryFilters().Where(e => e.IsDeleted).ToListAsync()`.

**Lợi ích**:

- Giữ lịch sử: Đơn hàng cũ vẫn thấy tên sản phẩm đã mua.
- Audit: Biết ai xóa, khi nào xóa (qua log).
- Khôi phục: Có thể khôi phục nếu xóa nhầm (set `IsDeleted = false`).

#### 3.5.3. Cache Invalidation

**Service**: `ICacheInvalidationService`

**Mục đích**: Khi admin thay đổi sản phẩm/danh mục, cần xóa cache liên quan để khách hàng thấy dữ liệu mới.

**Cách hoạt động**:

1. Admin tạo/sửa/xóa sản phẩm.
2. Controller gọi `_cacheInvalidation.InvalidateProduct(product)`.
3. Service xóa các cache key liên quan (ví dụ: `"home_featured_products"`, `"product_{id}"`).
4. Lần truy cập tiếp theo, hệ thống query lại từ DB và cache lại.

**File**: `Services/Caching/ICacheInvalidationService.cs` và implementation.

---

### 3.6. Flow tổng quan khi admin quản lý sản phẩm

1. **Admin đăng nhập** → truy cập `/admin/products`.
2. **Xem danh sách** → `ProductsController.Index()` query DB, render bảng.
3. **Tạo mới**:
   - Click "Thêm mới" → `Create()` (GET) → hiển thị form.
   - Điền form, upload ảnh → `Create()` (POST) → validate → upload Cloudinary → lưu DB → invalidate cache.
4. **Chỉnh sửa**:
   - Click "Sửa" → `Edit(id)` (GET) → hiển thị form với dữ liệu.
   - Sửa thông tin, xóa/thêm ảnh → `Edit(id, viewModel)` (POST) → validate → xóa ảnh cũ (nếu có) → upload ảnh mới (nếu có) → lưu DB → invalidate cache.
5. **Xóa**:
   - Click "Xóa" → `DeleteConfirmed(id)` (POST) → soft delete → invalidate cache.
6. **Toggle Flash Sale**:
   - Click nút "Xu hướng" → `ToggleFlashSale(id, isFlashSale)` (POST) → cập nhật `IsFeatured` → invalidate cache.

---

### 3.7. Gợi ý trình bày khi nói về business logic

- **Liên kết Controller → Service → View**: Luôn nêu rõ action nào xử lý request, service nào thực hiện nghiệp vụ (upload ảnh, invalidate cache), view nào render UI.
- **Giải thích Soft Delete**: Tại sao dùng soft delete thay vì hard delete? (giữ lịch sử, audit, khôi phục).
- **Giải thích Cloudinary**: Tại sao upload lên cloud thay vì lưu local? (tiết kiệm server, CDN, tự động resize).
- **Reference code**:

```
Areas/Admin/Controllers/ProductsController.cs
Areas/Admin/Controllers/CategoriesController.cs
Areas/Admin/Controllers/BannersController.cs
Areas/Admin/Controllers/NewsController.cs
Areas/Admin/Controllers/NewsCategoryController.cs
Areas/Admin/Views/Products/Index.cshtml
Areas/Admin/Views/Products/Create.cshtml
Areas/Admin/Views/Products/Edit.cshtml
Services/Implementations/CloudinaryService.cs
Services/Interfaces/ICloudinaryService.cs
Services/Caching/ICacheInvalidationService.cs
wwwroot/js/admin-slug.js
```

- **Service/Helper liên quan**:
  - `ICloudinaryService`: Upload/xóa ảnh trên Cloudinary.
  - `ICacheInvalidationService`: Xóa cache khi dữ liệu thay đổi.
  - `FileValidationHelper`: Validate file ảnh (size, format).
  - `ApplicationDbContext`: Query database với Entity Framework Core.

Nhờ vậy người nghe sẽ hiểu được không chỉ giao diện mà còn biết chính xác nguồn dữ liệu, service xử lý, và hàm xử lý đằng sau mỗi chức năng quản trị.

---

### 3.8. Troubleshooting & Best Practices

#### 3.8.1. Các lỗi thường gặp và cách xử lý

**Lỗi 1: "Ảnh không upload được lên Cloudinary"**

**Nguyên nhân:**
- Chưa cấu hình Cloudinary credentials trong `appsettings.json`
- File quá lớn (> 5MB)
- Định dạng không được phép

**Cách xử lý:**
1. Kiểm tra `appsettings.json`:
```json
{
  "Cloudinary": {
    "CloudName": "your-cloud-name",
    "ApiKey": "your-api-key",
    "ApiSecret": "your-api-secret"
  }
}
```
2. Kiểm tra log để xem lỗi cụ thể:
```csharp
_logger.LogError(ex, "Lỗi upload ảnh lên Cloudinary");
```
3. Test upload thủ công bằng Cloudinary dashboard

**Lỗi 2: "Cache không được invalidate, khách hàng vẫn thấy dữ liệu cũ"**

**Nguyên nhân:**
- Quên gọi `_cacheInvalidation.InvalidateProduct()` sau khi sửa/xóa
- Cache key không đúng
- Cache đã expire nhưng chưa được refresh

**Cách xử lý:**
1. Đảm bảo luôn gọi invalidate sau mỗi thay đổi:
```csharp
await _context.SaveChangesAsync();
_cacheInvalidation.InvalidateProduct(product);  // Không được quên!
```
2. Kiểm tra cache key trong `CacheKeys.cs` có đúng không
3. Clear toàn bộ cache nếu cần: `_cacheService.Clear()`

**Lỗi 3: "Concurrency Exception khi sửa sản phẩm"**

**Nguyên nhân:**
- 2 admin cùng sửa 1 sản phẩm
- `UpdatedAt` đã thay đổi bởi người khác

**Cách xử lý:**
- Đã có xử lý trong code (catch `DbUpdateConcurrencyException`)
- Thông báo user tải lại trang
- Có thể implement optimistic concurrency với `[Timestamp]` attribute

**Lỗi 4: "Không xóa được category vì có sản phẩm"**

**Nguyên nhân:**
- Foreign key constraint: Product → Category (DeleteBehavior.Restrict)

**Cách xử lý:**
1. Chuyển sản phẩm sang category khác trước
2. Hoặc xóa sản phẩm trước (soft delete)
3. Không thể hard delete category nếu còn sản phẩm

#### 3.8.2. Best Practices

**1. Luôn dùng Include() để tránh N+1 Problem**

❌ **Sai:**
```csharp
var products = await _context.Products.ToListAsync();
foreach (var product in products)
{
    var category = await _context.Categories.FindAsync(product.CategoryId);  // Query riêng!
}
// 47 sản phẩm = 48 queries (1 + 47)
```

✅ **Đúng:**
```csharp
var products = await _context.Products
    .Include(p => p.Category)  // Load trong 1 query
    .ToListAsync();
// Chỉ 1 query với JOIN
```

**2. Luôn validate input từ user**

❌ **Sai:**
```csharp
var product = new Product { Name = productViewModel.Name };  // Không validate!
```

✅ **Đúng:**
```csharp
if (string.IsNullOrWhiteSpace(productViewModel.Name))
{
    return Json(new { success = false, message = "Tên sản phẩm không được để trống" });
}
product.Name = productViewModel.Name.Trim();  // Sanitize
```

**3. Luôn invalidate cache sau khi thay đổi dữ liệu**

❌ **Sai:**
```csharp
await _context.SaveChangesAsync();
// Quên invalidate cache!
```

✅ **Đúng:**
```csharp
await _context.SaveChangesAsync();
_cacheInvalidation.InvalidateProduct(product);  // Luôn nhớ!
```

**4. Dùng transaction cho các thao tác liên quan**

❌ **Sai:**
```csharp
_context.Products.Add(product);
await _context.SaveChangesAsync();  // Lưu Product

_context.ProductImages.AddRange(images);
await _context.SaveChangesAsync();  // Lưu Images riêng
// Nếu lỗi ở bước 2, Product đã được lưu nhưng không có ảnh
```

✅ **Đúng:**
```csharp
using var transaction = await _context.Database.BeginTransactionAsync();
try
{
    _context.Products.Add(product);
    await _context.SaveChangesAsync();
    
    _context.ProductImages.AddRange(images);
    await _context.SaveChangesAsync();
    
    await transaction.CommitAsync();  // Commit cả 2 thay đổi
}
catch
{
    await transaction.RollbackAsync();  // Rollback nếu lỗi
    throw;
}
```

**5. Log đầy đủ cho audit trail**

✅ **Đúng:**
```csharp
_logger.LogInformation("Admin {UserId} đã tạo sản phẩm {ProductId}: {ProductName}", 
    User.GetUserId(), product.Id, product.Name);
```

**6. Xử lý exception đúng cách**

❌ **Sai:**
```csharp
try
{
    await _cloudinaryService.DeleteImageAsync(publicId);
}
catch
{
    // Bỏ qua lỗi - không tốt!
}
```

✅ **Đúng:**
```csharp
try
{
    await _cloudinaryService.DeleteImageAsync(publicId);
}
catch (Exception ex)
{
    // Log warning nhưng vẫn tiếp tục xóa bản ghi trong DB
    _logger.LogWarning(ex, "Không thể xóa ảnh trên Cloudinary: {PublicId}", publicId);
    // Vẫn tiếp tục xóa bản ghi trong DB
}
```

#### 3.8.3. Performance Tips

**1. Pagination cho danh sách lớn**
- Luôn dùng pagination, không load tất cả records
- Mặc định: 10-20 items/trang

**2. Index database**
- Đảm bảo có index cho các cột thường query:
  - `Products.CategoryId`
  - `Products.IsDeleted`
  - `Products.IsActive`
  - `Products.CreatedAt` (nếu sort theo ngày)

**3. Cache dữ liệu ít thay đổi**
- Featured products
- Categories
- Banners
- Dashboard stats

**4. Lazy loading vs Eager loading**
- **Eager loading (Include):** Dùng khi cần dữ liệu liên quan
- **Lazy loading:** Tắt trong production (có thể gây N+1)

#### 3.8.4. Security Best Practices

**1. Luôn validate CSRF token**
```csharp
[HttpPost]
[ValidateAntiForgeryToken]  // Không được quên!
public async Task<IActionResult> Create(...)
```

**2. Kiểm tra quyền truy cập**
```csharp
[Authorize(Roles = "Admin,Staff")]  // Ở controller level
```

**3. Sanitize input để chống XSS**
```csharp
product.Name = HtmlEncoder.Default.Encode(productViewModel.Name);
```

**4. Validate file upload**
- Kiểm tra extension, size, MIME type
- Không cho upload file executable (.exe, .bat, .sh)

---

### 3.9. Đánh giá tình trạng hiện tại (Health Check Admin)

#### 3.9.1. Mức độ hoạt động các module

**Tình trạng tổng quan (12/2025):**
- **Ổn định**: Hầu hết các chức năng quản trị (sản phẩm, danh mục, banner, tin tức, mã giảm giá, người dùng, đơn hàng, thùng rác) đều đã được kiểm tra ở mức UI + code và **không phát sinh lỗi runtime đã biết** trong quá trình refactor gần nhất.
- **Pagination**: Đã áp dụng phân trang chuẩn cho tất cả danh sách lớn (Products, Categories, News, NewsCategory, Banners, Coupons, Orders, Users, Trash). `PaginationHelper` giữ nguyên toàn bộ query string (search, filter, type, sort...) khi chuyển trang → UX ổn định.
- **Bảo mật cơ bản**: Các action POST quan trọng đều có `[ValidateAntiForgeryToken]`, Admin/Staff được bảo vệ bằng `[Authorize]` hoặc filter riêng (`AdminAuthorization`). Các thao tác nguy hiểm (xóa, toggle trạng thái) đều dùng SweetAlert xác nhận + gửi kèm CSRF token.

**Trạng thái theo module chính:**
- **Sản phẩm (`ProductsController` + view Admin/Products)**:  
  - Pagination, CRUD, upload/xóa ảnh Cloudinary, soft delete và toggle “Xu hướng” hoạt động đúng.  
  - Validation giá/stock đã xử lý format VNĐ (dấu chấm/phẩy), log & cache invalidation được gọi sau khi thay đổi → **Đánh giá: Tốt**.
- **Danh mục sản phẩm (`CategoriesController` + Admin/Categories/Index)**:  
  - Đã chuyển sang phân trang thuần (không còn kéo‑thả toàn bộ danh sách), nút “Chuẩn hóa thứ tự” vẫn hoạt động để đánh lại `DisplayOrder`.  
  - Xóa danh mục kiểm tra ràng buộc sản phẩm, soft delete, log đầy đủ → **Đánh giá: Ổn định, hiệu năng tốt hơn khi nhiều danh mục**.
- **Banner (`BannersController` + Admin/Banners/Index)**:  
  - Tạo/sửa/xóa mềm banner với upload Cloudinary, validate kích thước file, `DisplayOrder` có auto‑suggest + range 0–999, trạng thái active toggle qua AJAX.  
  - Pagination danh sách banner OK, cache homepage được invalidate đúng prefix → **Đánh giá: Tốt, đã tối ưu UX & thứ tự hiển thị**.
- **Tin tức & Danh mục tin tức (`NewsController`, `NewsCategoryController`)**:  
  - CRUD tin và danh mục, slug tự động, soft delete + thùng rác, toggle active, kiểm tra slug trùng.  
  - Phân trang cho danh sách tin và danh mục tin, form lọc theo từ khóa, sắp xếp trong Trash hoạt động đúng → **Đánh giá: Tốt, logic rõ ràng**.
- **Mã giảm giá (`CouponController` + Admin/Coupon)**:  
  - Form Create/Edit có validation mạnh (regex mã, range %, UsageLimit, UsageLimitPerUser, ngày bắt đầu/kết thúc).  
  - UI đã thêm sanitize realtime cho `Code` (tự uppercase, loại bỏ ký tự không hợp lệ), phân trang danh sách mã, soft delete + thùng rác → **Đánh giá: Ổn định, hạn chế lỗi nhập liệu**.
- **Người dùng (`UsersController` + Admin/Users)**:  
  - Danh sách Customer và Administrators đều có phân trang + tìm kiếm theo tên/email, toggle khóa/mở khóa tài khoản bằng AJAX.  
  - Tạo user mới với mật khẩu tạm, gửi email, chống xóa/chặn chính mình, soft delete → **Đánh giá: Tốt về bảo mật cơ bản và quản trị**.
- **Đơn hàng (`OrdersController` + Admin/Orders)**:  
  - Danh sách + chi tiết đơn, lịch sử trạng thái, phân trang, filter theo nhiều tiêu chí, soft delete vào thùng rác.  
  - Business rule khi xóa/migrate dữ liệu đã xem xét quan hệ Order–Product/Coupon → **Đánh giá: Đáp ứng nghiệp vụ, cần test thêm khi có nhiều dữ liệu thật**.
- **Thùng rác (`TrashController` + Admin/Trash)**:  
  - Hỗ trợ nhiều entity (Banner, Product, Category, News, NewsCategory, Coupon, User) với filter, sort, *phân trang mới bổ sung*.  
  - Khôi phục/xóa vĩnh viễn có kiểm tra ràng buộc (đơn hàng tồn tại, slug trùng, Cloudinary delete...), có log chi tiết → **Đánh giá: Mạnh, nhưng cần review kỹ trước khi bật hard‑delete ở môi trường production**.

#### 3.9.2. Các điểm cần lưu ý/đề xuất cải thiện

- **Build/Deploy**: Khi chạy `dotnet build`, đôi lúc gặp lỗi copy `WebApplication1.exe` do file đang được chạy. Cần đảm bảo tắt app trước khi build lại (CI/CD nên kill process trước step build).
- **Warnings nullable**: Một số entity (User, Product, Order...) còn cảnh báo nullable (CS8618). Chưa ảnh hưởng runtime, nhưng nên dần dọn dẹp để code rõ ràng hơn.
- **Kiểm thử thực tế**:  
  - Nên có bộ test manual checklist cho Admin (tạo/sửa/xóa từng loại dữ liệu, thử pagination + filter, thử thùng rác khôi phục/xóa vĩnh viễn).  
  - Khi thay đổi cấu hình Cloudinary/CSP, nên test lại nhanh các màn có upload/hiển thị ảnh (Products, News, Banners).

> **Kết luận:** Ở thời điểm hiện tại, các chức năng Admin chính đã ở trạng thái **sẵn sàng production**, với pagination, validation, soft delete, thùng rác và bảo mật cơ bản được triển khai đầy đủ. Những việc còn lại chủ yếu là tối ưu dần về nullable warning, logging chi tiết hơn và bổ sung thêm test tự động.

---

### 3.10. Tóm tắt nhanh
### 3.10. Tóm tắt nhanh

**Các controller chính:**
- `ProductsController` - CRUD sản phẩm, upload ảnh, quản lý tồn kho
- `CategoriesController` - Phân loại sản phẩm, sắp xếp thứ tự
- `BannersController` - Banner quảng cáo trang chủ
- `NewsController` - Bài viết blog/tin tức
- `NewsCategoryController` - Danh mục tin tức

**Các service quan trọng:**
- `ICloudinaryService` - Upload/xóa ảnh
- `ICacheInvalidationService` - Xóa cache
- `ApplicationDbContext` - Truy cập database

**Các khái niệm cần nhớ:**
- **Soft Delete:** Chỉ đánh dấu `IsDeleted = true`
- **Hard Delete:** Xóa vĩnh viễn bằng `Remove()`
- **Include():** Load dữ liệu liên quan trong 1 query
- **ViewModel:** DTO để truyền dữ liệu từ Controller → View
- **Cache Invalidation:** Xóa cache sau khi thay đổi dữ liệu

**Luồng chung khi tạo/sửa:**
1. Validate input
2. Parse/sanitize dữ liệu
3. Tạo/cập nhật entity
4. Upload ảnh (nếu có)
5. SaveChangesAsync()
6. Invalidate cache
7. Log
8. Trả về kết quả
