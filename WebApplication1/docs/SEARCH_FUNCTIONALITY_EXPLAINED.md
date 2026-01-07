# Giải Thích Chức Năng Tìm Kiếm Bên Người Dùng - Cho Người Mới Bắt Đầu

## Câu hỏi

**Chức năng tìm kiếm bên người dùng hoạt động như thế nào? Tại sao cần cache? Cách tìm kiếm sản phẩm theo tên, mô tả, giá, thương hiệu?**

## Trả lời ngắn gọn

**Chức năng tìm kiếm có 2 loại:**
1. **Tìm kiếm nhanh (Search API):** Trả về JSON cho autocomplete, tìm theo tên và mô tả
2. **Tìm kiếm chi tiết (Products Page):** Tìm kiếm với filter (danh mục, giá, thương hiệu, sắp xếp) và phân trang

**Tại sao cần cache?**
- Giảm tải database (không query mỗi lần request)
- Tăng tốc độ phản hồi (lấy từ cache nhanh hơn)
- Giảm chi phí server (ít query hơn)

---

## 📚 Khái Niệm Cơ Bản (Cho Người Mới)

### 1. Tìm kiếm nhanh (Search API) là gì?

**Tìm kiếm nhanh** là API endpoint trả về kết quả tìm kiếm dưới dạng JSON:
- Tìm theo tên sản phẩm (`Name.Contains(query)`)
- Tìm theo mô tả (`Description.Contains(query)`)
- Trả về tối đa 8 sản phẩm (sắp xếp theo lượt xem)
- Có cache 5 phút

**Ví dụ thực tế:**
```
Giống như Google Search:
- User gõ "vợt pickleball"
- Hệ thống trả về danh sách sản phẩm liên quan
- Hiển thị nhanh (autocomplete)
```

### 2. Tìm kiếm chi tiết (Products Page) là gì?

**Tìm kiếm chi tiết** là trang sản phẩm với nhiều filter:
- Tìm theo từ khóa (tên, mô tả)
- Lọc theo danh mục (category)
- Lọc theo giá (minPrice, maxPrice)
- Lọc theo thương hiệu (brand)
- Sắp xếp (mới nhất, tên A-Z, giá thấp-cao)
- Phân trang (12 sản phẩm/trang)

**Ví dụ thực tế:**
```
Giống như Amazon:
- User tìm "vợt pickleball"
- Lọc theo giá: 500,000đ - 2,000,000đ
- Lọc theo thương hiệu: "Wilson"
- Sắp xếp theo giá thấp-cao
- Xem trang 1, 2, 3...
```

### 3. Cache là gì?

**Cache** là lưu trữ tạm thời kết quả tìm kiếm:
- Lần đầu: Query database → Lưu vào cache
- Lần sau: Lấy từ cache (nhanh hơn)
- Hết hạn: Xóa cache → Query lại database

**Ví dụ thực tế:**
```
Giống như bookmark:
- Lần đầu: Tìm "vợt pickleball" → Query database (2 giây)
- Lần sau: Tìm "vợt pickleball" → Lấy từ cache (0.1 giây)
- Sau 5 phút: Cache hết hạn → Query lại database
```

### 4. Filter là gì?

**Filter** là bộ lọc để thu hẹp kết quả tìm kiếm:
- **Danh mục:** Chỉ hiển thị sản phẩm trong danh mục đó
- **Giá:** Chỉ hiển thị sản phẩm trong khoảng giá
- **Thương hiệu:** Chỉ hiển thị sản phẩm của thương hiệu đó
- **Sắp xếp:** Sắp xếp theo tiêu chí (mới nhất, tên, giá)

**Ví dụ thực tế:**
```
Giống như lọc trên Shopee:
- Tìm "vợt pickleball"
- Lọc theo giá: 500,000đ - 2,000,000đ
- Lọc theo thương hiệu: "Wilson"
- Sắp xếp theo giá thấp-cao
- Kết quả: Chỉ hiển thị vợt Wilson trong khoảng giá đó
```

---

## 🔍 Giải Thích Từng Bước Chi Tiết

### Chức năng 1: Tìm Kiếm Nhanh (Search API)

**Ví dụ thực tế:**
User gõ "vợt pickleball" → Hệ thống trả về danh sách sản phẩm liên quan.

**File:** `Areas/Customer/Controllers/HomeController.cs`

```csharp
// Dòng 75-108: Tìm kiếm nhanh (Search API)
[HttpGet]
public async Task<IActionResult> Search(string query)
{
    // Kiểm tra query có rỗng không
    if (string.IsNullOrWhiteSpace(query))
    {
        return Json(new List<object>());
    }

    // Lấy kết quả từ cache hoặc query database
    var products = _cache.GetOrCreate(CacheKeys.SearchResults(query), () =>
    {
        return _context.Products
            .Include(p => p.Images)
            .Where(p => p.IsActive && !p.IsDeleted &&
                   (p.Name.Contains(query) || p.Description.Contains(query)))
            .OrderByDescending(p => p.ViewCount)
            .Take(AppConstants.MaxFeaturedProducts)  // Tối đa 8 sản phẩm
            .Select(p => new
            {
                id = p.Id,
                name = p.Name,
                slug = p.Slug,
                price = p.Price,
                discountPrice = p.DiscountPrice,
                imageUrl = p.Images
                    .OrderBy(i => i.DisplayOrder)
                    .Select(i => i.ImageUrl)
                    .FirstOrDefault() ?? "/img/product/default.jpg"
            })
            .ToList();
    }, TimeSpan.FromMinutes(5));  // Cache 5 phút

    return Json(products);
}
```

**Giải thích chi tiết:**

1. **Kiểm tra query có rỗng không:**
   ```csharp
   if (string.IsNullOrWhiteSpace(query))
   {
       return Json(new List<object>());  // Trả về danh sách rỗng
   }
   ```
   - Nếu query rỗng → Trả về danh sách rỗng
   - Tránh query database không cần thiết

2. **Lấy kết quả từ cache hoặc query database:**
   ```csharp
   var products = _cache.GetOrCreate(CacheKeys.SearchResults(query), () =>
   {
       // Query database nếu chưa có trong cache
   }, TimeSpan.FromMinutes(5));
   ```
   - `CacheKeys.SearchResults(query)` → Tạo cache key: `"Search:vợt pickleball"`
   - Nếu có trong cache → Lấy từ cache
   - Nếu chưa có → Query database → Lưu vào cache (5 phút)

3. **Query database:**
   ```csharp
   _context.Products
       .Include(p => p.Images)  // Load ảnh sản phẩm
       .Where(p => p.IsActive && !p.IsDeleted &&
              (p.Name.Contains(query) || p.Description.Contains(query)))
       .OrderByDescending(p => p.ViewCount)  // Sắp xếp theo lượt xem
       .Take(AppConstants.MaxFeaturedProducts)  // Tối đa 8 sản phẩm
   ```
   - `IsActive && !p.IsDeleted` → Chỉ lấy sản phẩm đang hoạt động và chưa bị xóa
   - `p.Name.Contains(query)` → Tìm trong tên sản phẩm
   - `p.Description.Contains(query)` → Tìm trong mô tả
   - `OrderByDescending(p => p.ViewCount)` → Sắp xếp theo lượt xem (sản phẩm phổ biến trước)

4. **Trả về JSON:**
   ```csharp
   return Json(products);
   ```
   - Trả về danh sách sản phẩm dưới dạng JSON
   - Frontend có thể dùng để hiển thị autocomplete

**Database trông như thế nào?**

```
TRƯỚC khi tìm kiếm:
Bảng Products:
┌────┬──────────────────────┬─────────────────────────────┬──────────┐
│ Id │ Name               │ Description                 │ ViewCount│
├────┼──────────────────────┼─────────────────────────────┼──────────┤
│ 1  │ Vợt Pickleball Pro  │ Vợt pickleball chuyên nghiệp│ 100      │
│ 2  │ Vợt Pickleball Basic│ Vợt pickleball cơ bản       │ 50       │
│ 3  │ Bóng Pickleball     │ Bóng pickleball chính hãng  │ 30       │
└────┴──────────────────────┴─────────────────────────────┴──────────┘

User tìm "vợt pickleball":
Query: WHERE (Name.Contains("vợt pickleball") OR Description.Contains("vợt pickleball"))
       AND IsActive = true AND IsDeleted = false
       ORDER BY ViewCount DESC
       LIMIT 8

Kết quả:
┌────┬──────────────────────┬──────────┐
│ Id │ Name               │ ViewCount│
├────┼──────────────────────┼──────────┤
│ 1  │ Vợt Pickleball Pro  │ 100      │
│ 2  │ Vợt Pickleball Basic│ 50       │
└────┴──────────────────────┴──────────┘

JSON Response:
[
  {
    "id": 1,
    "name": "Vợt Pickleball Pro",
    "slug": "vot-pickleball-pro",
    "price": 1500000,
    "discountPrice": 1200000,
    "imageUrl": "/img/product/vot-pro.jpg"
  },
  {
    "id": 2,
    "name": "Vợt Pickleball Basic",
    "slug": "vot-pickleball-basic",
    "price": 800000,
    "discountPrice": null,
    "imageUrl": "/img/product/vot-basic.jpg"
  }
]
```

**Tại sao cache 5 phút?**
- Cân bằng giữa tốc độ và dữ liệu mới nhất
- 5 phút đủ để giảm tải database
- Dữ liệu sản phẩm không thay đổi thường xuyên

### Chức năng 2: Tìm Kiếm Chi Tiết (Products Page)

**Ví dụ thực tế:**
User tìm "vợt pickleball" với filter: giá 500,000đ - 2,000,000đ, thương hiệu "Wilson", sắp xếp theo giá thấp-cao.

**File:** `Areas/Customer/Controllers/ProductsController.cs`

```csharp
// Dòng 21-171: Tìm kiếm chi tiết với filter
public async Task<IActionResult> Index(
    string? categorySlug, 
    string? sort, 
    bool? featured, 
    string? search, 
    decimal? minPrice, 
    decimal? maxPrice, 
    string? brand, 
    int page = 1)
{
    string categoryName = "Tất Cả Sản Phẩm";
    int? categoryId = null;

    // Filter by category if specified
    if (!string.IsNullOrEmpty(categorySlug))
    {
        var category = _cache.GetOrCreate(CacheKeys.CategoryBySlug(categorySlug), () =>
        {
            return _context.Categories
                .Where(c => c.Slug == categorySlug && c.IsActive)
                .Select(c => new { c.Id, c.Name })
                .FirstOrDefault();
        }, TimeSpan.FromHours(1));

        if (category != null)
        {
            categoryId = category.Id;
            categoryName = category.Name;
        }
    }

    // Update category name if searching
    if (!string.IsNullOrWhiteSpace(search))
    {
        categoryName = $"Kết quả tìm kiếm: \"{search}\"";
    }

    // Chuẩn hóa giá trị lọc giá
    var normalizedMinPrice = (minPrice.HasValue && minPrice.Value >= 0) ? minPrice : null;
    var normalizedMaxPrice = (maxPrice.HasValue && maxPrice.Value >= 0) ? maxPrice : null;
    if (normalizedMinPrice.HasValue && normalizedMaxPrice.HasValue && normalizedMinPrice > normalizedMaxPrice)
    {
        (normalizedMinPrice, normalizedMaxPrice) = (normalizedMaxPrice, normalizedMinPrice);
    }

    // Cache key based on all filters
    var sortKey = sort ?? "newest";
    var isFeatured = featured ?? false;
    var brandFilter = !string.IsNullOrWhiteSpace(brand) ? brand : string.Empty;

    // Lấy sản phẩm từ cache hoặc query database
    var products = _cache.GetOrCreate(
        CacheKeys.ProductsList(categorySlug, sortKey, isFeatured, search ?? string.Empty, normalizedMinPrice, normalizedMaxPrice, brandFilter), 
        () =>
        {
            var query = _context.Products
                .Include(p => p.Category)
                .Include(p => p.Images)
                .Where(p => p.IsActive)
                .AsQueryable();

            // Filter by category
            if (categoryId.HasValue)
            {
                query = query.Where(p => p.CategoryId == categoryId.Value);
            }

            // Filter by featured products
            if (isFeatured)
            {
                query = query.Where(p => p.IsFeatured);
            }

            // Filter by price range
            if (normalizedMinPrice.HasValue)
            {
                query = query.Where(p => (p.DiscountPrice ?? p.Price) >= normalizedMinPrice.Value);
            }

            if (normalizedMaxPrice.HasValue)
            {
                query = query.Where(p => (p.DiscountPrice ?? p.Price) <= normalizedMaxPrice.Value);
            }

            // Filter by search keyword
            if (!string.IsNullOrWhiteSpace(search))
            {
                query = query.Where(p => p.Name.Contains(search) || p.Description.Contains(search));
            }

            // Filter by brand
            if (!string.IsNullOrWhiteSpace(brand))
            {
                query = query.Where(p => p.Brand == brand);
            }

            // Apply sorting
            query = sortKey switch
            {
                "nameAsc" => query.OrderBy(p => p.Name),
                "nameDesc" => query.OrderByDescending(p => p.Name),
                "priceAsc" => query.OrderBy(p => p.DiscountPrice ?? p.Price),
                "priceDesc" => query.OrderByDescending(p => p.DiscountPrice ?? p.Price),
                "newest" => query.OrderByDescending(p => p.CreatedAt),
                _ => query.OrderByDescending(p => p.CreatedAt)
            };

            return query.ToList();
        }, TimeSpan.FromMinutes(10));

    // Pagination: 12 sản phẩm/trang
    const int pageSize = 12;
    var totalItems = products.Count;
    var totalPages = (int)Math.Ceiling((double)totalItems / pageSize);
    
    // Validate page number
    if (page < 1) page = 1;
    if (page > totalPages && totalPages > 0) page = totalPages;
    
    // Get products for current page
    var pagedProducts = products
        .Skip((page - 1) * pageSize)
        .Take(pageSize)
        .ToList();

    // Lấy danh sách các thương hiệu có sẵn
    var availableBrands = _cache.GetOrCreate($"AvailableBrands_{categoryId?.ToString() ?? "all"}", () =>
    {
        var brandQuery = _context.Products
            .Where(p => p.IsActive && !string.IsNullOrEmpty(p.Brand))
            .AsQueryable();

        if (categoryId.HasValue)
        {
            brandQuery = brandQuery.Where(p => p.CategoryId == categoryId.Value);
        }

        return brandQuery
            .Select(p => p.Brand)
            .Distinct()
            .OrderBy(b => b)
            .ToList();
    }, TimeSpan.FromHours(1));

    var viewModel = new ProductListViewModel
    {
        Products = pagedProducts,
        CategoryName = categoryName,
        CurrentCategorySlug = categorySlug,
        CurrentSort = sortKey,
        IsFeaturedFilter = isFeatured,
        SearchKeyword = search,
        MinPriceFilter = normalizedMinPrice,
        MaxPriceFilter = normalizedMaxPrice,
        BrandFilter = brand,
        AvailableBrands = availableBrands,
        CurrentPage = page,
        PageSize = pageSize,
        TotalItems = totalItems
    };

    return View(viewModel);
}
```

**Giải thích chi tiết:**

1. **Lấy thông tin danh mục (nếu có):**
   ```csharp
   if (!string.IsNullOrEmpty(categorySlug))
   {
       var category = _cache.GetOrCreate(CacheKeys.CategoryBySlug(categorySlug), () =>
       {
           return _context.Categories
               .Where(c => c.Slug == categorySlug && c.IsActive)
               .Select(c => new { c.Id, c.Name })
               .FirstOrDefault();
       }, TimeSpan.FromHours(1));
   }
   ```
   - Nếu có `categorySlug` → Lấy thông tin danh mục từ cache hoặc database
   - Cache 1 giờ (danh mục ít thay đổi)

2. **Cập nhật tên danh mục nếu đang tìm kiếm:**
   ```csharp
   if (!string.IsNullOrWhiteSpace(search))
   {
       categoryName = $"Kết quả tìm kiếm: \"{search}\"";
   }
   ```
   - Nếu có từ khóa tìm kiếm → Đổi tên danh mục thành "Kết quả tìm kiếm: ..."

3. **Chuẩn hóa giá trị lọc giá:**
   ```csharp
   var normalizedMinPrice = (minPrice.HasValue && minPrice.Value >= 0) ? minPrice : null;
   var normalizedMaxPrice = (maxPrice.HasValue && maxPrice.Value >= 0) ? maxPrice : null;
   if (normalizedMinPrice.HasValue && normalizedMaxPrice.HasValue && normalizedMinPrice > normalizedMaxPrice)
   {
       (normalizedMinPrice, normalizedMaxPrice) = (normalizedMaxPrice, normalizedMinPrice);
   }
   ```
   - Kiểm tra giá âm → Đặt thành `null`
   - Nếu `minPrice > maxPrice` → Đổi chỗ (user nhập sai)

4. **Tạo cache key dựa trên tất cả filter:**
   ```csharp
   CacheKeys.ProductsList(categorySlug, sortKey, isFeatured, search ?? string.Empty, normalizedMinPrice, normalizedMaxPrice, brandFilter)
   ```
   - Cache key bao gồm tất cả filter → Mỗi bộ filter có cache riêng
   - Ví dụ: `"Products:List:Category_vot-pickleball_Sort_priceAsc_Featured_false_Search_vợt_Min_500000_Max_2000000_Brand_wilson"`

5. **Query database với các filter:**
   ```csharp
   var query = _context.Products
       .Include(p => p.Category)
       .Include(p => p.Images)
       .Where(p => p.IsActive)
       .AsQueryable();

   // Filter by category
   if (categoryId.HasValue)
   {
       query = query.Where(p => p.CategoryId == categoryId.Value);
   }

   // Filter by featured products
   if (isFeatured)
   {
       query = query.Where(p => p.IsFeatured);
   }

   // Filter by price range
   if (normalizedMinPrice.HasValue)
   {
       query = query.Where(p => (p.DiscountPrice ?? p.Price) >= normalizedMinPrice.Value);
   }

   if (normalizedMaxPrice.HasValue)
   {
       query = query.Where(p => (p.DiscountPrice ?? p.Price) <= normalizedMaxPrice.Value);
   }

   // Filter by search keyword
   if (!string.IsNullOrWhiteSpace(search))
   {
       query = query.Where(p => p.Name.Contains(search) || p.Description.Contains(search));
   }

   // Filter by brand
   if (!string.IsNullOrWhiteSpace(brand))
   {
       query = query.Where(p => p.Brand == brand);
   }
   ```
   - Bắt đầu với tất cả sản phẩm đang hoạt động
   - Áp dụng từng filter một (category, featured, price, search, brand)
   - `(p.DiscountPrice ?? p.Price)` → Dùng giá giảm nếu có, không thì dùng giá gốc

6. **Sắp xếp:**
   ```csharp
   query = sortKey switch
   {
       "nameAsc" => query.OrderBy(p => p.Name),
       "nameDesc" => query.OrderByDescending(p => p.Name),
       "priceAsc" => query.OrderBy(p => p.DiscountPrice ?? p.Price),
       "priceDesc" => query.OrderByDescending(p => p.DiscountPrice ?? p.Price),
       "newest" => query.OrderByDescending(p => p.CreatedAt),
       _ => query.OrderByDescending(p => p.CreatedAt)
   };
   ```
   - `nameAsc` → Tên A-Z
   - `nameDesc` → Tên Z-A
   - `priceAsc` → Giá thấp-cao
   - `priceDesc` → Giá cao-thấp
   - `newest` → Mới nhất (mặc định)

7. **Phân trang:**
   ```csharp
   const int pageSize = 12;
   var totalItems = products.Count;
   var totalPages = (int)Math.Ceiling((double)totalItems / pageSize);
   
   if (page < 1) page = 1;
   if (page > totalPages && totalPages > 0) page = totalPages;
   
   var pagedProducts = products
       .Skip((page - 1) * pageSize)
       .Take(pageSize)
       .ToList();
   ```
   - 12 sản phẩm/trang
   - Tính tổng số trang
   - Validate số trang (không âm, không vượt quá tổng số trang)
   - Skip và Take để lấy sản phẩm của trang hiện tại

**Database trông như thế nào?**

```
TRƯỚC khi tìm kiếm:
Bảng Products:
┌────┬──────────────────────┬──────────┬──────────┬──────────┬──────────┐
│ Id │ Name               │ Price    │ Discount │ Brand    │ CategoryId│
├────┼──────────────────────┼──────────┼──────────┼──────────┼──────────┤
│ 1  │ Vợt Pickleball Pro  │ 1500000  │ 1200000  │ Wilson   │ 1         │
│ 2  │ Vợt Pickleball Basic│ 800000   │ null     │ Head     │ 1         │
│ 3  │ Vợt Pickleball Elite│ 2000000  │ 1800000  │ Wilson   │ 1         │
│ 4  │ Bóng Pickleball     │ 50000    │ null     │ Onix     │ 2         │
└────┴──────────────────────┴──────────┴──────────┴──────────┴──────────┘

User tìm "vợt pickleball" với filter:
- categorySlug: "vot-pickleball" (CategoryId = 1)
- search: "vợt pickleball"
- minPrice: 500000
- maxPrice: 2000000
- brand: "Wilson"
- sort: "priceAsc"

Query:
WHERE CategoryId = 1
  AND (Name.Contains("vợt pickleball") OR Description.Contains("vợt pickleball"))
  AND (DiscountPrice ?? Price) >= 500000
  AND (DiscountPrice ?? Price) <= 2000000
  AND Brand = "Wilson"
  AND IsActive = true
ORDER BY (DiscountPrice ?? Price) ASC

Kết quả:
┌────┬──────────────────────┬──────────┬──────────┐
│ Id │ Name               │ Price    │ Discount │
├────┼──────────────────────┼──────────┼──────────┤
│ 1  │ Vợt Pickleball Pro  │ 1500000  │ 1200000  │
│ 3  │ Vợt Pickleball Elite│ 2000000  │ 1800000  │
└────┴──────────────────────┴──────────┴──────────┘

Phân trang (12 sản phẩm/trang):
- TotalItems: 2
- TotalPages: 1
- CurrentPage: 1
- PagedProducts: [Product 1, Product 3]
```

**Tại sao cache 10 phút?**
- Cân bằng giữa tốc độ và dữ liệu mới nhất
- 10 phút đủ để giảm tải database
- Dữ liệu sản phẩm không thay đổi thường xuyên

---

## 🔄 So Sánh: Tìm Kiếm Nhanh vs Tìm Kiếm Chi Tiết

### Giống nhau:

| Điểm | Tìm Kiếm Nhanh | Tìm Kiếm Chi Tiết |
|------|----------------|-------------------|
| Tìm theo tên và mô tả | ✅ | ✅ |
| Có cache | ✅ | ✅ |
| Chỉ lấy sản phẩm đang hoạt động | ✅ | ✅ |

### Khác nhau:

| Điểm | Tìm Kiếm Nhanh | Tìm Kiếm Chi Tiết |
|------|----------------|-------------------|
| **Mục đích** | Autocomplete (JSON) | Trang sản phẩm (HTML) |
| **Số lượng kết quả** | Tối đa 8 sản phẩm | Không giới hạn (phân trang) |
| **Sắp xếp** | Theo lượt xem | Nhiều tùy chọn (tên, giá, mới nhất) |
| **Filter** | Không có | Có (danh mục, giá, thương hiệu) |
| **Cache** | 5 phút | 10 phút |
| **Phân trang** | Không | Có (12 sản phẩm/trang) |

### Ví dụ minh họa:

**Tìm kiếm nhanh:**
```
User gõ "vợt pickleball"
→ API trả về JSON (8 sản phẩm)
→ Hiển thị autocomplete
→ User click vào sản phẩm → Chuyển đến trang chi tiết
```

**Tìm kiếm chi tiết:**
```
User tìm "vợt pickleball"
→ Lọc theo giá: 500,000đ - 2,000,000đ
→ Lọc theo thương hiệu: "Wilson"
→ Sắp xếp theo giá thấp-cao
→ Hiển thị trang 1 (12 sản phẩm)
→ User có thể chuyển trang 2, 3...
```

---

## 📊 Sơ Đồ Luồng Hoàn Chỉnh

### Sơ đồ tìm kiếm nhanh:

```
┌─────────────────────────────────────────────────────────────┐
│ 1. User gõ từ khóa "vợt pickleball"                         │
│    Frontend gọi API: GET /Customer/Home/Search?query=vợt   │
└────────────────────┬────────────────────────────────────────┘
                     │
                     ▼
┌─────────────────────────────────────────────────────────────┐
│ 2. Kiểm tra query có rỗng không                             │
│    ├─ Rỗng → ❌ Trả về danh sách rỗng                       │
│    └─ Không rỗng → Tiếp tục                                 │
└────────────────────┬────────────────────────────────────────┘
                     │
                     ▼
┌─────────────────────────────────────────────────────────────┐
│ 3. Kiểm tra cache                                           │
│    Cache key: "Search:vợt pickleball"                       │
│    ├─ Có trong cache → Lấy từ cache                         │
│    └─ Chưa có → Query database                               │
└────────────────────┬────────────────────────────────────────┘
                     │
                     ▼
┌─────────────────────────────────────────────────────────────┐
│ 4. Query database (nếu chưa có trong cache)                  │
│    WHERE (Name.Contains("vợt pickleball") OR               │
│           Description.Contains("vợt pickleball"))           │
│      AND IsActive = true AND IsDeleted = false              │
│    ORDER BY ViewCount DESC                                  │
│    LIMIT 8                                                  │
└────────────────────┬────────────────────────────────────────┘
                     │
                     ▼
┌─────────────────────────────────────────────────────────────┐
│ 5. Lưu vào cache (5 phút)                                   │
│    Cache key: "Search:vợt pickleball"                       │
│    Value: [Product 1, Product 2, ...]                      │
└────────────────────┬────────────────────────────────────────┘
                     │
                     ▼
┌─────────────────────────────────────────────────────────────┐
│ 6. Trả về JSON                                              │
│    [
│      {
│        "id": 1,
│        "name": "Vợt Pickleball Pro",
│        "slug": "vot-pickleball-pro",
│        "price": 1500000,
│        "discountPrice": 1200000,
│        "imageUrl": "/img/product/vot-pro.jpg"
│      },
│      ...
│    ]
└─────────────────────────────────────────────────────────────┘
```

### Sơ đồ tìm kiếm chi tiết:

```
┌─────────────────────────────────────────────────────────────┐
│ 1. User tìm kiếm với filter                                 │
│    URL: /Customer/Products?search=vợt&minPrice=500000&      │
│         maxPrice=2000000&brand=Wilson&sort=priceAsc&page=1  │
└────────────────────┬────────────────────────────────────────┘
                     │
                     ▼
┌─────────────────────────────────────────────────────────────┐
│ 2. Lấy thông tin danh mục (nếu có)                          │
│    categorySlug: "vot-pickleball"                            │
│    → Lấy từ cache hoặc database                              │
└────────────────────┬────────────────────────────────────────┘
                     │
                     ▼
┌─────────────────────────────────────────────────────────────┐
│ 3. Chuẩn hóa giá trị filter                                 │
│    - minPrice: 500000 (validate >= 0)                       │
│    - maxPrice: 2000000 (validate >= 0)                      │
│    - Nếu minPrice > maxPrice → Đổi chỗ                      │
└────────────────────┬────────────────────────────────────────┘
                     │
                     ▼
┌─────────────────────────────────────────────────────────────┐
│ 4. Tạo cache key dựa trên tất cả filter                     │
│    Cache key: "Products:List:Category_vot-pickleball_        │
│                Sort_priceAsc_Featured_false_                 │
│                Search_vợt_Min_500000_Max_2000000_           │
│                Brand_wilson"                                 │
└────────────────────┬────────────────────────────────────────┘
                     │
                     ▼
┌─────────────────────────────────────────────────────────────┐
│ 5. Kiểm tra cache                                           │
│    ├─ Có trong cache → Lấy từ cache                         │
│    └─ Chưa có → Query database                               │
└────────────────────┬────────────────────────────────────────┘
                     │
                     ▼
┌─────────────────────────────────────────────────────────────┐
│ 6. Query database (nếu chưa có trong cache)                  │
│    WHERE CategoryId = 1                                      │
│      AND (Name.Contains("vợt") OR Description.Contains("vợt"))│
│      AND (DiscountPrice ?? Price) >= 500000                 │
│      AND (DiscountPrice ?? Price) <= 2000000                │
│      AND Brand = "Wilson"                                    │
│      AND IsActive = true                                     │
│    ORDER BY (DiscountPrice ?? Price) ASC                    │
└────────────────────┬────────────────────────────────────────┘
                     │
                     ▼
┌─────────────────────────────────────────────────────────────┐
│ 7. Lưu vào cache (10 phút)                                   │
│    Cache key: "Products:List:..."                           │
│    Value: [Product 1, Product 2, ...]                       │
└────────────────────┬────────────────────────────────────────┘
                     │
                     ▼
┌─────────────────────────────────────────────────────────────┐
│ 8. Phân trang                                                │
│    - TotalItems: 15                                         │
│    - TotalPages: 2 (12 sản phẩm/trang)                      │
│    - CurrentPage: 1                                         │
│    - PagedProducts: [Product 1-12]                          │
└────────────────────┬────────────────────────────────────────┘
                     │
                     ▼
┌─────────────────────────────────────────────────────────────┐
│ 9. Lấy danh sách thương hiệu có sẵn                         │
│    Cache key: "AvailableBrands_1"                           │
│    → Lấy từ cache hoặc database                              │
└────────────────────┬────────────────────────────────────────┘
                     │
                     ▼
┌─────────────────────────────────────────────────────────────┐
│ 10. Trả về View với ViewModel                               │
│     - Products: [Product 1-12]                              │
│     - CategoryName: "Kết quả tìm kiếm: \"vợt\""            │
│     - CurrentSort: "priceAsc"                               │
│     - SearchKeyword: "vợt"                                  │
│     - MinPriceFilter: 500000                                 │
│     - MaxPriceFilter: 2000000                                │
│     - BrandFilter: "Wilson"                                  │
│     - CurrentPage: 1                                        │
│     - TotalPages: 2                                         │
└─────────────────────────────────────────────────────────────┘
```

---

## 🔐 Bảo Mật và Lưu Ý Quan Trọng

### 1. Validate input để tránh SQL Injection

**Tại sao?**
- `Contains()` trong LINQ → Tự động parameterized query
- Không cần lo lắng về SQL injection
- Nhưng vẫn nên validate input

**Code:**
```csharp
// HomeController.cs (dòng 79-82)
if (string.IsNullOrWhiteSpace(query))
{
    return Json(new List<object>());
}
```

**Ví dụ:**
```
✅ An toàn:
- User gõ "vợt pickleball"
- LINQ tự động parameterized: WHERE Name LIKE @p0
- Không có SQL injection

❌ Không an toàn (nếu dùng raw SQL):
- User gõ "'; DROP TABLE Products; --"
- SQL: WHERE Name LIKE ''; DROP TABLE Products; --'
- Mất dữ liệu!
```

### 2. Cache key phải unique cho mỗi bộ filter

**Tại sao?**
- Mỗi bộ filter có kết quả khác nhau
- Cache key phải bao gồm tất cả filter
- Nếu không → Kết quả sai

**Code:**
```csharp
// CacheKeys.cs (dòng 28-36)
public static string ProductsList(string? categorySlug, string sort, bool isFeatured, string search, decimal? minPrice, decimal? maxPrice, string brand = "")
{
    var category = categorySlug ?? "all";
    var searchKey = string.IsNullOrWhiteSpace(search) ? "none" : search.ToLower().Trim();
    var minKey = minPrice.HasValue ? minPrice.Value.ToString("0.##", CultureInfo.InvariantCulture) : "none";
    var maxKey = maxPrice.HasValue ? maxPrice.Value.ToString("0.##", CultureInfo.InvariantCulture) : "none";
    var brandKey = string.IsNullOrWhiteSpace(brand) ? "none" : brand.ToLower().Trim();
    return $"Products:List:Category_{category}_Sort_{sort}_Featured_{isFeatured}_Search_{searchKey}_Min_{minKey}_Max_{maxKey}_Brand_{brandKey}";
}
```

**Ví dụ:**
```
✅ Đúng:
- Filter 1: category="vot", search="vợt", minPrice=500000
  → Cache key: "Products:List:Category_vot_Sort_newest_..._Search_vợt_Min_500000_..."
- Filter 2: category="vot", search="vợt", minPrice=1000000
  → Cache key: "Products:List:Category_vot_Sort_newest_..._Search_vợt_Min_1000000_..."
- Mỗi filter có cache riêng → Kết quả đúng

❌ Sai:
- Filter 1 và Filter 2 dùng chung cache key
- Filter 1: minPrice=500000 → Cache kết quả
- Filter 2: minPrice=1000000 → Lấy cache của Filter 1 → Kết quả sai!
```

### 3. Chuẩn hóa giá trị filter để tránh lỗi

**Tại sao?**
- User có thể nhập giá âm hoặc minPrice > maxPrice
- Cần validate và chuẩn hóa

**Code:**
```csharp
// ProductsController.cs (dòng 51-56)
var normalizedMinPrice = (minPrice.HasValue && minPrice.Value >= 0) ? minPrice : null;
var normalizedMaxPrice = (maxPrice.HasValue && maxPrice.Value >= 0) ? maxPrice : null;
if (normalizedMinPrice.HasValue && normalizedMaxPrice.HasValue && normalizedMinPrice > normalizedMaxPrice)
{
    (normalizedMinPrice, normalizedMaxPrice) = (normalizedMaxPrice, normalizedMinPrice);
}
```

**Ví dụ:**
```
✅ Đúng:
- User nhập: minPrice=500000, maxPrice=2000000
- Hệ thống: minPrice=500000, maxPrice=2000000 → OK

❌ Sai (nếu không validate):
- User nhập: minPrice=-1000 → Lỗi (giá âm)
- User nhập: minPrice=2000000, maxPrice=500000 → Lỗi (min > max)
```

### 4. Phân trang phải validate số trang

**Tại sao?**
- User có thể truy cập trang không tồn tại (page=999)
- Cần validate và điều chỉnh

**Code:**
```csharp
// ProductsController.cs (dòng 124-126)
if (page < 1) page = 1;
if (page > totalPages && totalPages > 0) page = totalPages;
```

**Ví dụ:**
```
✅ Đúng:
- TotalPages: 5
- User truy cập: page=3 → OK
- User truy cập: page=0 → Điều chỉnh thành page=1
- User truy cập: page=999 → Điều chỉnh thành page=5

❌ Sai (nếu không validate):
- User truy cập: page=999 → Lỗi (không có sản phẩm)
- User truy cập: page=-1 → Lỗi (số trang âm)
```

### 5. Cache time phải hợp lý

**Tại sao?**
- Cache quá ngắn → Không hiệu quả (vẫn query database nhiều)
- Cache quá dài → Dữ liệu cũ (sản phẩm mới không hiển thị)

**Code:**
```csharp
// HomeController.cs (dòng 105)
}, TimeSpan.FromMinutes(5));  // Search API: 5 phút

// ProductsController.cs (dòng 117)
}, TimeSpan.FromMinutes(10));  // Products Page: 10 phút
```

**Ví dụ:**
```
✅ Hợp lý:
- Search API: 5 phút (tìm kiếm nhanh, dữ liệu thay đổi ít)
- Products Page: 10 phút (tìm kiếm chi tiết, dữ liệu thay đổi ít)
- Category: 1 giờ (danh mục ít thay đổi)

❌ Không hợp lý:
- Cache 1 giây → Không hiệu quả (vẫn query database nhiều)
- Cache 1 ngày → Dữ liệu cũ (sản phẩm mới không hiển thị)
```

---

## ❓ Câu Hỏi Thường Gặp (FAQ)

### Q1: Tại sao cần 2 chức năng tìm kiếm (nhanh và chi tiết)?

**A:** Vì mục đích khác nhau:
- **Tìm kiếm nhanh:** Autocomplete (JSON) → Hiển thị nhanh, ít kết quả
- **Tìm kiếm chi tiết:** Trang sản phẩm (HTML) → Nhiều filter, phân trang

**Ví dụ:**
```
Tìm kiếm nhanh:
- User gõ "vợt pickleball"
- Hiển thị 8 sản phẩm đầu tiên
- User click vào sản phẩm → Chuyển đến trang chi tiết

Tìm kiếm chi tiết:
- User tìm "vợt pickleball"
- Lọc theo giá, thương hiệu
- Xem trang 1, 2, 3...
```

### Q2: Tại sao cache lại quan trọng?

**A:** Vì giảm tải database và tăng tốc độ:
- **Không có cache:** Mỗi lần request → Query database (chậm, tốn tài nguyên)
- **Có cache:** Lần đầu query database → Lần sau lấy từ cache (nhanh, tiết kiệm)

**Ví dụ:**
```
Không có cache:
- Request 1: Query database (2 giây)
- Request 2: Query database (2 giây)
- Request 3: Query database (2 giây)
- Tổng: 6 giây, 3 query

Có cache (5 phút):
- Request 1: Query database (2 giây) → Lưu vào cache
- Request 2: Lấy từ cache (0.1 giây)
- Request 3: Lấy từ cache (0.1 giây)
- Tổng: 2.2 giây, 1 query
```

### Q3: Tại sao cache key phải bao gồm tất cả filter?

**A:** Vì mỗi bộ filter có kết quả khác nhau:
- Filter 1: `search="vợt", minPrice=500000` → Kết quả A
- Filter 2: `search="vợt", minPrice=1000000` → Kết quả B
- Nếu dùng chung cache key → Kết quả sai

**Ví dụ:**
```
✅ Đúng:
- Cache key: "Products:List:..._Search_vợt_Min_500000_..."
- Filter 1: minPrice=500000 → Cache key khớp → Lấy từ cache
- Filter 2: minPrice=1000000 → Cache key khác → Query database

❌ Sai:
- Cache key: "Products:List:..._Search_vợt_..." (không có minPrice)
- Filter 1: minPrice=500000 → Cache kết quả
- Filter 2: minPrice=1000000 → Cache key khớp → Lấy cache của Filter 1 → Kết quả sai!
```

### Q4: Tại sao phân trang 12 sản phẩm/trang?

**A:** Vì cân bằng giữa tốc độ và trải nghiệm:
- **Quá ít (6 sản phẩm/trang):** User phải chuyển trang nhiều
- **Quá nhiều (50 sản phẩm/trang):** Trang load chậm
- **12 sản phẩm/trang:** Vừa phải (4 sản phẩm/hàng x 3 hàng)

**Ví dụ:**
```
6 sản phẩm/trang:
- 100 sản phẩm → 17 trang (quá nhiều trang)

50 sản phẩm/trang:
- 100 sản phẩm → 2 trang (nhưng trang load chậm)

12 sản phẩm/trang:
- 100 sản phẩm → 9 trang (vừa phải)
```

### Q5: Tại sao dùng `(DiscountPrice ?? Price)` thay vì chỉ `Price`?

**A:** Vì hiển thị giá thực tế người dùng phải trả:
- Nếu có `DiscountPrice` → Dùng `DiscountPrice` (giá giảm)
- Nếu không có → Dùng `Price` (giá gốc)
- User lọc theo giá → Phải lọc theo giá thực tế

**Ví dụ:**
```
Sản phẩm:
- Price: 1,500,000đ
- DiscountPrice: 1,200,000đ

User lọc: minPrice=1,000,000, maxPrice=1,500,000

Nếu dùng Price:
- 1,500,000đ >= 1,000,000 → ✅ Hiển thị
- Nhưng user phải trả 1,200,000đ (không đúng với filter)

Nếu dùng (DiscountPrice ?? Price):
- 1,200,000đ >= 1,000,000 → ✅ Hiển thị
- User phải trả 1,200,000đ (đúng với filter)
```

---

## 🎯 Tóm Tắt Cho Người Mới Bắt Đầu

### Chức năng tìm kiếm là gì?

**Tìm kiếm nhanh = API trả về JSON cho autocomplete:**
- Tìm theo tên và mô tả
- Trả về tối đa 8 sản phẩm
- Cache 5 phút

**Tìm kiếm chi tiết = Trang sản phẩm với nhiều filter:**
- Tìm theo từ khóa, danh mục, giá, thương hiệu
- Sắp xếp và phân trang
- Cache 10 phút

### Cách hoạt động:

```
Tìm kiếm nhanh:
1. User gõ từ khóa
2. Frontend gọi API
3. Kiểm tra cache
4. Query database (nếu chưa có cache)
5. Lưu vào cache (5 phút)
6. Trả về JSON

Tìm kiếm chi tiết:
1. User tìm kiếm với filter
2. Chuẩn hóa giá trị filter
3. Tạo cache key
4. Kiểm tra cache
5. Query database (nếu chưa có cache)
6. Lưu vào cache (10 phút)
7. Phân trang
8. Trả về View
```

### Ví dụ thực tế:

**Giống như Google Search:**
- Tìm kiếm nhanh = Autocomplete (gợi ý khi gõ)
- Tìm kiếm chi tiết = Trang kết quả (với filter và phân trang)

**Trong website:**
- Tìm kiếm nhanh = API trả về JSON (autocomplete)
- Tìm kiếm chi tiết = Trang sản phẩm (với filter và phân trang)

---

## Kết luận

**Chức năng tìm kiếm hoạt động như thế nào?**
- **Tìm kiếm nhanh:** API trả về JSON (autocomplete), cache 5 phút
- **Tìm kiếm chi tiết:** Trang sản phẩm với filter và phân trang, cache 10 phút

**Tại sao cần cache?**
- Giảm tải database (không query mỗi lần request)
- Tăng tốc độ phản hồi (lấy từ cache nhanh hơn)
- Giảm chi phí server (ít query hơn)

**Lưu ý quan trọng:**
- Validate input để tránh SQL injection
- Cache key phải unique cho mỗi bộ filter
- Chuẩn hóa giá trị filter để tránh lỗi
- Phân trang phải validate số trang
- Cache time phải hợp lý (5-10 phút)

