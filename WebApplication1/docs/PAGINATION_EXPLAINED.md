# Giải Thích Chức Năng Phân Trang - Cho Người Mới Bắt Đầu

## Câu hỏi

**Phân trang (Pagination) là gì? Tại sao cần phân trang? Cách tính toán số trang và hiển thị như thế nào?**

## Trả lời ngắn gọn

**Phân trang là chia dữ liệu thành nhiều trang:**
- Thay vì hiển thị tất cả → Chia thành nhiều trang (ví dụ: 12 sản phẩm/trang)
- User có thể chuyển trang để xem thêm dữ liệu
- Giảm tải server và tăng tốc độ load trang

**Cách tính toán:**
- `TotalPages = Math.Ceiling(TotalItems / PageSize)`
- `Skip((page - 1) * PageSize).Take(PageSize)` → Lấy dữ liệu của trang hiện tại

---

## 📚 Khái Niệm Cơ Bản (Cho Người Mới)

### 1. Phân trang (Pagination) là gì?

**Phân trang** là chia dữ liệu thành nhiều trang nhỏ:
- Thay vì hiển thị tất cả 100 sản phẩm → Chia thành 9 trang (12 sản phẩm/trang)
- User xem trang 1, 2, 3... để xem thêm sản phẩm
- Giảm tải server và tăng tốc độ load trang

**Ví dụ thực tế:**
```
Giống như sách:
- Thay vì in tất cả 1000 trang trong 1 trang → Chia thành nhiều trang
- Trang 1: Trang 1-12
- Trang 2: Trang 13-24
- ...
- User lật trang để đọc tiếp
```

### 2. Tại sao cần phân trang?

**Lý do chính:**
1. **Giảm tải server:** Không phải load tất cả dữ liệu cùng lúc
2. **Tăng tốc độ:** Load 12 sản phẩm nhanh hơn 1000 sản phẩm
3. **Trải nghiệm tốt:** User dễ dàng tìm kiếm và xem dữ liệu
4. **Tiết kiệm băng thông:** Chỉ tải dữ liệu cần thiết

**Ví dụ thực tế:**
```
Không có phân trang:
- 1000 sản phẩm → Load tất cả (chậm, tốn tài nguyên)
- User phải scroll rất dài

Có phân trang:
- 1000 sản phẩm → Chia thành 84 trang (12 sản phẩm/trang)
- User xem trang 1 (nhanh) → Click "Trang sau" → Xem trang 2
```

### 3. Các thuật ngữ quan trọng

**PageSize (Kích thước trang):**
- Số lượng item hiển thị trên mỗi trang
- Ví dụ: `PageSize = 12` → 12 sản phẩm/trang

**CurrentPage (Trang hiện tại):**
- Trang user đang xem
- Ví dụ: `CurrentPage = 3` → User đang xem trang 3

**TotalItems (Tổng số item):**
- Tổng số item trong database
- Ví dụ: `TotalItems = 100` → Có 100 sản phẩm

**TotalPages (Tổng số trang):**
- Số trang cần thiết để hiển thị tất cả item
- Công thức: `TotalPages = Math.Ceiling(TotalItems / PageSize)`
- Ví dụ: `TotalPages = Math.Ceiling(100 / 12) = 9` → 9 trang

**Skip và Take:**
- `Skip(n)` → Bỏ qua n item đầu tiên
- `Take(n)` → Lấy n item tiếp theo
- Ví dụ: `Skip(24).Take(12)` → Bỏ qua 24 item đầu, lấy 12 item tiếp theo (trang 3)

---

## 🔍 Giải Thích Từng Bước Chi Tiết

### Bước 1: Tính Tổng Số Trang

**Ví dụ thực tế:**
Có 100 sản phẩm, mỗi trang hiển thị 12 sản phẩm → Cần bao nhiêu trang?

**File:** `ViewModels/ProductListViewModel.cs`

```csharp
// Dòng 19-25: Thuộc tính phân trang
public int CurrentPage { get; set; } = 1;
public int PageSize { get; set; } = 12; // 4 sản phẩm/hàng x 3 hàng = 12
public int TotalItems { get; set; }
public int TotalPages => (int)Math.Ceiling((double)TotalItems / PageSize);
public bool HasPreviousPage => CurrentPage > 1;
public bool HasNextPage => CurrentPage < TotalPages;
```

**Giải thích chi tiết:**

1. **TotalPages (Tổng số trang):**
   ```csharp
   public int TotalPages => (int)Math.Ceiling((double)TotalItems / PageSize);
   ```
   - `TotalItems / PageSize` → Chia tổng số item cho kích thước trang
   - `Math.Ceiling()` → Làm tròn lên (vì không thể có trang lẻ)
   - `(int)` → Chuyển thành số nguyên

2. **Ví dụ tính toán:**
   ```
   TotalItems = 100
   PageSize = 12
   
   TotalPages = Math.Ceiling(100 / 12)
              = Math.Ceiling(8.333...)
              = 9
   
   → Cần 9 trang để hiển thị 100 sản phẩm
   ```

3. **Tại sao dùng Math.Ceiling?**
   ```
   Nếu dùng Math.Floor (làm tròn xuống):
   - TotalItems = 100, PageSize = 12
   - TotalPages = Math.Floor(100 / 12) = 8
   - Trang 8: 8 * 12 = 96 sản phẩm
   - Còn 4 sản phẩm (97-100) → Không hiển thị! ❌
   
   Nếu dùng Math.Ceiling (làm tròn lên):
   - TotalPages = Math.Ceiling(100 / 12) = 9
   - Trang 9: 4 sản phẩm (97-100) → Hiển thị đủ! ✅
   ```

### Bước 2: Validate Số Trang

**Ví dụ thực tế:**
User truy cập `page=999` hoặc `page=-1` → Cần validate và điều chỉnh.

**File:** `Areas/Customer/Controllers/ProductsController.cs`

```csharp
// Dòng 119-132: Phân trang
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
```

**Giải thích chi tiết:**

1. **Validate page < 1:**
   ```csharp
   if (page < 1) page = 1;
   ```
   - Nếu user truy cập `page=0` hoặc `page=-1` → Điều chỉnh thành `page=1`
   - Tránh lỗi khi Skip/Take với số âm

2. **Validate page > totalPages:**
   ```csharp
   if (page > totalPages && totalPages > 0) page = totalPages;
   ```
   - Nếu user truy cập `page=999` (trong khi chỉ có 9 trang) → Điều chỉnh thành `page=9`
   - `totalPages > 0` → Chỉ validate nếu có dữ liệu (tránh chia cho 0)

3. **Ví dụ:**
   ```
   TotalPages = 9
   
   User truy cập page=0:
   - page < 1 → page = 1 ✅
   
   User truy cập page=999:
   - page > 9 → page = 9 ✅
   
   User truy cập page=5:
   - 1 <= 5 <= 9 → page = 5 ✅
   ```

### Bước 3: Lấy Dữ Liệu Của Trang Hiện Tại

**Ví dụ thực tế:**
User đang xem trang 3 (12 sản phẩm/trang) → Lấy sản phẩm 25-36.

**File:** `Areas/Customer/Controllers/ProductsController.cs`

```csharp
// Dòng 129-132: Lấy dữ liệu của trang hiện tại
var pagedProducts = products
    .Skip((page - 1) * pageSize)
    .Take(pageSize)
    .ToList();
```

**Giải thích chi tiết:**

1. **Skip((page - 1) * pageSize):**
   ```
   Trang 1: Skip((1 - 1) * 12) = Skip(0) → Bỏ qua 0 item
   Trang 2: Skip((2 - 1) * 12) = Skip(12) → Bỏ qua 12 item đầu
   Trang 3: Skip((3 - 1) * 12) = Skip(24) → Bỏ qua 24 item đầu
   ```

2. **Take(pageSize):**
   ```
   Take(12) → Lấy 12 item tiếp theo
   ```

3. **Ví dụ minh họa:**
   ```
   TotalItems = 100
   PageSize = 12
   CurrentPage = 3
   
   Skip((3 - 1) * 12) = Skip(24)
   → Bỏ qua 24 item đầu (item 1-24)
   
   Take(12)
   → Lấy 12 item tiếp theo (item 25-36)
   
   Kết quả: Hiển thị item 25-36 (trang 3)
   ```

4. **Database trông như thế nào?**

```
TRƯỚC khi phân trang:
Danh sách sản phẩm (100 sản phẩm):
┌────┬──────────────────────┐
│ Id │ Name               │
├────┼──────────────────────┤
│ 1  │ Sản phẩm 1         │
│ 2  │ Sản phẩm 2         │
│ ...│ ...                 │
│ 24 │ Sản phẩm 24        │
│ 25 │ Sản phẩm 25        │ ← Bắt đầu trang 3
│ 26 │ Sản phẩm 26        │
│ ...│ ...                 │
│ 36 │ Sản phẩm 36        │ ← Kết thúc trang 3
│ 37 │ Sản phẩm 37        │
│ ...│ ...                 │
│ 100│ Sản phẩm 100       │
└────┴──────────────────────┘

SAU khi phân trang (trang 3):
Skip(24).Take(12)
→ Lấy sản phẩm 25-36

Kết quả hiển thị:
┌────┬──────────────────────┐
│ Id │ Name               │
├────┼──────────────────────┤
│ 25 │ Sản phẩm 25        │
│ 26 │ Sản phẩm 26        │
│ ...│ ...                 │
│ 36 │ Sản phẩm 36        │
└────┴──────────────────────┘
```

### Bước 4: Hiển Thị Phân Trang Trong View

**Ví dụ thực tế:**
Hiển thị nút "Trang trước", số trang (1, 2, 3...), nút "Trang sau".

**File:** `Areas/Customer/Views/Products/Index.cshtml`

```csharp
// Dòng 1188-1324: Hiển thị phân trang
@if (Model.TotalItems > 0)
{
    <nav aria-label="Phân trang sản phẩm" class="mt-5">
        @if (Model.TotalPages > 1)
        {
            <ul class="pagination pagination-danger justify-content-center">
                @{
                    // Tính toán các trang để hiển thị
                    int startPage = Math.Max(1, Model.CurrentPage - 2);
                    int endPage = Math.Min(Model.TotalPages, Model.CurrentPage + 2);
                    
                    // Helper function để tạo URL với page number
                    Func<int, string> getPageUrl = (pageNum) =>
                    {
                        return Url.Action("Index", "Products", new 
                        { 
                            area = "Customer", 
                            categorySlug = Model.CurrentCategorySlug, 
                            sort = Model.CurrentSort, 
                            featured = Model.IsFeaturedFilter ? true : (bool?)null,
                            search = Model.SearchKeyword,
                            minPrice = Model.MinPriceFilter,
                            maxPrice = Model.MaxPriceFilter,
                            brand = Model.BrandFilter,
                            page = pageNum
                        });
                    };
                }

                @* Previous button *@
                @if (Model.HasPreviousPage)
                {
                    <li class="page-item">
                        <a class="page-link" href="@getPageUrl(Model.CurrentPage - 1)" aria-label="Trang trước">
                            <svg>...</svg>
                        </a>
                    </li>
                }
                else
                {
                    <li class="page-item disabled">
                        <span class="page-link" aria-label="Trang trước">
                            <svg>...</svg>
                        </span>
                    </li>
                }

                @* First page *@
                @if (startPage > 1)
                {
                    <li class="page-item">
                        <a class="page-link" href="@getPageUrl(1)">1</a>
                    </li>
                    @if (startPage > 2)
                    {
                        <li class="page-item disabled">
                            <span class="page-link">...</span>
                        </li>
                    }
                }

                @* Page numbers *@
                @for (int i = startPage; i <= endPage; i++)
                {
                    if (i == Model.CurrentPage)
                    {
                        <li class="page-item active" aria-current="page">
                            <span class="page-link">@i</span>
                        </li>
                    }
                    else
                    {
                        <li class="page-item">
                            <a class="page-link" href="@getPageUrl(i)">@i</a>
                        </li>
                    }
                }

                @* Last page *@
                @if (endPage < Model.TotalPages)
                {
                    @if (endPage < Model.TotalPages - 1)
                    {
                        <li class="page-item disabled">
                            <span class="page-link">...</span>
                        </li>
                    }
                    <li class="page-item">
                        <a class="page-link" href="@getPageUrl(Model.TotalPages)">@Model.TotalPages</a>
                    </li>
                }

                @* Next button *@
                @if (Model.HasNextPage)
                {
                    <li class="page-item">
                        <a class="page-link" href="@getPageUrl(Model.CurrentPage + 1)" aria-label="Trang sau">
                            <svg>...</svg>
                        </a>
                    </li>
                }
                else
                {
                    <li class="page-item disabled">
                        <span class="page-link" aria-label="Trang sau">
                            <svg>...</svg>
                        </span>
                    </li>
                }
            </ul>
        }
        
        @* Pagination info *@
        <div class="text-center mt-3">
            <div class="pagination-info">
                <small class="text-muted fw-semibold">
                    Hiển thị <strong>@((Model.CurrentPage - 1) * Model.PageSize + 1)</strong> - 
                    <strong>@(Math.Min(Model.CurrentPage * Model.PageSize, Model.TotalItems))</strong> 
                    trong tổng số <strong>@Model.TotalItems</strong> sản phẩm
                </small>
            </div>
        </div>
    </nav>
}
```

**Giải thích chi tiết:**

1. **Tính toán các trang để hiển thị:**
   ```csharp
   int startPage = Math.Max(1, Model.CurrentPage - 2);
   int endPage = Math.Min(Model.TotalPages, Model.CurrentPage + 2);
   ```
   - Hiển thị 5 trang xung quanh trang hiện tại (trang hiện tại ± 2)
   - Ví dụ: `CurrentPage = 5` → Hiển thị trang 3, 4, 5, 6, 7

2. **Nút "Trang trước" (Previous):**
   ```csharp
   @if (Model.HasPreviousPage)
   {
       <a href="@getPageUrl(Model.CurrentPage - 1)">←</a>
   }
   else
   {
       <span class="disabled">←</span>
   }
   ```
   - Nếu có trang trước → Hiển thị link
   - Nếu không có (trang 1) → Disable

3. **Trang đầu tiên:**
   ```csharp
   @if (startPage > 1)
   {
       <a href="@getPageUrl(1)">1</a>
       @if (startPage > 2)
       {
           <span>...</span>  // Dấu "..."
       }
   }
   ```
   - Nếu không hiển thị trang 1 → Hiển thị "1" và "..." nếu cần

4. **Số trang:**
   ```csharp
   @for (int i = startPage; i <= endPage; i++)
   {
       if (i == Model.CurrentPage)
       {
           <span class="active">@i</span>  // Trang hiện tại (active)
       }
       else
       {
           <a href="@getPageUrl(i)">@i</a>  // Trang khác (link)
       }
   }
   ```
   - Hiển thị các trang từ `startPage` đến `endPage`
   - Trang hiện tại → Active (không phải link)
   - Trang khác → Link

5. **Trang cuối cùng:**
   ```csharp
   @if (endPage < Model.TotalPages)
   {
       @if (endPage < Model.TotalPages - 1)
       {
           <span>...</span>  // Dấu "..."
       }
       <a href="@getPageUrl(Model.TotalPages)">@Model.TotalPages</a>
   }
   ```
   - Nếu không hiển thị trang cuối → Hiển thị "..." và số trang cuối

6. **Nút "Trang sau" (Next):**
   ```csharp
   @if (Model.HasNextPage)
   {
       <a href="@getPageUrl(Model.CurrentPage + 1)">→</a>
   }
   else
   {
       <span class="disabled">→</span>
   }
   ```
   - Nếu có trang sau → Hiển thị link
   - Nếu không có (trang cuối) → Disable

7. **Thông tin phân trang:**
   ```csharp
   Hiển thị @((Model.CurrentPage - 1) * Model.PageSize + 1) - 
   @(Math.Min(Model.CurrentPage * Model.PageSize, Model.TotalItems)) 
   trong tổng số @Model.TotalItems sản phẩm
   ```
   - Hiển thị: "Hiển thị 25 - 36 trong tổng số 100 sản phẩm"

**Ví dụ minh họa:**

```
TotalPages = 9
CurrentPage = 5

Tính toán:
- startPage = Math.Max(1, 5 - 2) = 3
- endPage = Math.Min(9, 5 + 2) = 7

Hiển thị:
[←] [1] [...] [3] [4] [5] [6] [7] [...] [9] [→]
     ↑                    ↑              ↑
   Trang đầu          Trang hiện tại   Trang cuối
                      (active)

Thông tin:
"Hiển thị 49 - 60 trong tổng số 100 sản phẩm"
```

---

## 🔄 So Sánh: Các Cách Hiển Thị Phân Trang

### Cách 1: Hiển thị tất cả trang (Không khuyến nghị)

```
[←] [1] [2] [3] [4] [5] [6] [7] [8] [9] [→]
```

**Ưu điểm:**
- User thấy tất cả trang

**Nhược điểm:**
- Nếu có 100 trang → Hiển thị 100 nút (quá dài)
- Khó sử dụng trên mobile

### Cách 2: Hiển thị 5 trang xung quanh (Đang dùng)

```
[←] [1] [...] [3] [4] [5] [6] [7] [...] [9] [→]
```

**Ưu điểm:**
- Luôn hiển thị 5 trang (dễ nhìn)
- Có "..." để biết còn nhiều trang
- Hiển thị trang đầu và trang cuối

**Nhược điểm:**
- Không thấy tất cả trang (nhưng không cần thiết)

### Cách 3: Hiển thị 3 trang xung quanh

```
[←] [1] [...] [4] [5] [6] [...] [9] [→]
```

**Ưu điểm:**
- Ít nút hơn (phù hợp mobile)

**Nhược điểm:**
- Ít trang hiển thị (user phải click nhiều hơn)

---

## 📊 Sơ Đồ Luồng Hoàn Chỉnh

### Sơ đồ phân trang:

```
┌─────────────────────────────────────────────────────────────┐
│ 1. User truy cập trang                                      │
│    URL: /Customer/Products?page=3                          │
└────────────────────┬────────────────────────────────────────┘
                     │
                     ▼
┌─────────────────────────────────────────────────────────────┐
│ 2. Controller nhận request                                  │
│    - page = 3                                               │
│    - Lấy tất cả sản phẩm (sau khi filter)                   │
└────────────────────┬────────────────────────────────────────┘
                     │
                     ▼
┌─────────────────────────────────────────────────────────────┐
│ 3. Tính toán phân trang                                     │
│    - TotalItems = 100                                       │
│    - PageSize = 12                                          │
│    - TotalPages = Math.Ceiling(100 / 12) = 9               │
└────────────────────┬────────────────────────────────────────┘
                     │
                     ▼
┌─────────────────────────────────────────────────────────────┐
│ 4. Validate số trang                                        │
│    - page = 3                                                │
│    - 1 <= 3 <= 9 → ✅ OK                                     │
│    - Nếu page < 1 → page = 1                                │
│    - Nếu page > 9 → page = 9                                │
└────────────────────┬────────────────────────────────────────┘
                     │
                     ▼
┌─────────────────────────────────────────────────────────────┐
│ 5. Lấy dữ liệu của trang hiện tại                           │
│    - Skip((3 - 1) * 12) = Skip(24)                         │
│    - Take(12)                                               │
│    - Kết quả: Sản phẩm 25-36                                │
└────────────────────┬────────────────────────────────────────┘
                     │
                     ▼
┌─────────────────────────────────────────────────────────────┐
│ 6. Tạo ViewModel                                            │
│    - Products: [Sản phẩm 25-36]                             │
│    - CurrentPage: 3                                         │
│    - TotalPages: 9                                          │
│    - HasPreviousPage: true                                  │
│    - HasNextPage: true                                      │
└────────────────────┬────────────────────────────────────────┘
                     │
                     ▼
┌─────────────────────────────────────────────────────────────┐
│ 7. Hiển thị phân trang trong View                           │
│    - Tính toán: startPage = 1, endPage = 5                  │
│    - Hiển thị: [←] [1] [2] [3] [4] [5] [...] [9] [→]       │
│    - Trang 3: Active                                        │
│    - Thông tin: "Hiển thị 25 - 36 trong tổng số 100"       │
└─────────────────────────────────────────────────────────────┘
```

---

## 🔐 Bảo Mật và Lưu Ý Quan Trọng

### 1. Validate số trang để tránh lỗi

**Tại sao?**
- User có thể truy cập `page=999` hoặc `page=-1`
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
- TotalPages = 9
- User truy cập page=0 → Điều chỉnh thành page=1
- User truy cập page=999 → Điều chỉnh thành page=9

❌ Sai (nếu không validate):
- User truy cập page=999 → Skip(11988) → Lỗi (không có dữ liệu)
- User truy cập page=-1 → Skip(-12) → Lỗi (số âm)
```

### 2. Giữ nguyên filter khi chuyển trang

**Tại sao?**
- User đang lọc theo giá, thương hiệu...
- Khi chuyển trang → Phải giữ nguyên filter

**Code:**
```csharp
// Products/Index.cshtml (dòng 1201-1215)
Func<int, string> getPageUrl = (pageNum) =>
{
    return Url.Action("Index", "Products", new 
    { 
        area = "Customer", 
        categorySlug = Model.CurrentCategorySlug,  // Giữ nguyên
        sort = Model.CurrentSort,                   // Giữ nguyên
        featured = Model.IsFeaturedFilter ? true : (bool?)null,  // Giữ nguyên
        search = Model.SearchKeyword,               // Giữ nguyên
        minPrice = Model.MinPriceFilter,           // Giữ nguyên
        maxPrice = Model.MaxPriceFilter,           // Giữ nguyên
        brand = Model.BrandFilter,                 // Giữ nguyên
        page = pageNum                             // Chỉ thay đổi số trang
    });
};
```

**Ví dụ:**
```
✅ Đúng:
- User lọc: search="vợt", minPrice=500000, page=1
- Click "Trang 2" → URL: ?search=vợt&minPrice=500000&page=2
- Filter được giữ nguyên

❌ Sai (nếu không giữ filter):
- User lọc: search="vợt", minPrice=500000, page=1
- Click "Trang 2" → URL: ?page=2
- Filter bị mất → Hiển thị tất cả sản phẩm
```

### 3. Tính toán TotalPages phải chính xác

**Tại sao?**
- Nếu tính sai → Thiếu hoặc thừa trang
- Phải dùng `Math.Ceiling()` để làm tròn lên

**Code:**
```csharp
// ProductListViewModel.cs (dòng 23)
public int TotalPages => (int)Math.Ceiling((double)TotalItems / PageSize);
```

**Ví dụ:**
```
✅ Đúng:
- TotalItems = 100, PageSize = 12
- TotalPages = Math.Ceiling(100 / 12) = 9
- Trang 9: 4 sản phẩm (97-100) → Hiển thị đủ

❌ Sai (nếu dùng Math.Floor):
- TotalPages = Math.Floor(100 / 12) = 8
- Trang 8: 8 * 12 = 96 sản phẩm
- Còn 4 sản phẩm (97-100) → Không hiển thị!
```

### 4. Hiển thị thông tin phân trang

**Tại sao?**
- User cần biết đang xem item nào trong tổng số
- Tăng trải nghiệm người dùng

**Code:**
```csharp
// Products/Index.cshtml (dòng 1317-1320)
Hiển thị <strong>@((Model.CurrentPage - 1) * Model.PageSize + 1)</strong> - 
<strong>@(Math.Min(Model.CurrentPage * Model.PageSize, Model.TotalItems))</strong> 
trong tổng số <strong>@Model.TotalItems</strong> sản phẩm
```

**Ví dụ:**
```
Trang 1: "Hiển thị 1 - 12 trong tổng số 100 sản phẩm"
Trang 3: "Hiển thị 25 - 36 trong tổng số 100 sản phẩm"
Trang 9: "Hiển thị 97 - 100 trong tổng số 100 sản phẩm"
```

### 5. Chỉ hiển thị phân trang nếu có nhiều hơn 1 trang

**Tại sao?**
- Nếu chỉ có 1 trang → Không cần hiển thị phân trang
- Tránh giao diện rối

**Code:**
```csharp
// Products/Index.cshtml (dòng 1192)
@if (Model.TotalPages > 1)
{
    // Hiển thị phân trang
}
```

**Ví dụ:**
```
✅ Đúng:
- TotalPages = 1 → Không hiển thị phân trang
- TotalPages = 9 → Hiển thị phân trang

❌ Sai (nếu luôn hiển thị):
- TotalPages = 1 → Hiển thị [1] (không cần thiết)
```

---

## ❓ Câu Hỏi Thường Gặp (FAQ)

### Q1: Tại sao dùng Math.Ceiling thay vì Math.Floor?

**A:** Vì cần làm tròn lên để không bỏ sót item:
- `Math.Ceiling()` → Làm tròn lên (8.33 → 9)
- `Math.Floor()` → Làm tròn xuống (8.33 → 8)

**Ví dụ:**
```
TotalItems = 100, PageSize = 12

Math.Ceiling(100 / 12) = 9
→ Trang 9: 4 sản phẩm (97-100) → Hiển thị đủ ✅

Math.Floor(100 / 12) = 8
→ Trang 8: 8 * 12 = 96 sản phẩm
→ Còn 4 sản phẩm (97-100) → Không hiển thị! ❌
```

### Q2: Tại sao Skip((page - 1) * pageSize) thay vì Skip(page * pageSize)?

**A:** Vì trang bắt đầu từ 1, không phải 0:
- Trang 1: Skip(0) → Bỏ qua 0 item (lấy item 1-12)
- Trang 2: Skip(12) → Bỏ qua 12 item (lấy item 13-24)
- Trang 3: Skip(24) → Bỏ qua 24 item (lấy item 25-36)

**Ví dụ:**
```
✅ Đúng:
- Trang 1: Skip((1 - 1) * 12) = Skip(0) → Item 1-12
- Trang 2: Skip((2 - 1) * 12) = Skip(12) → Item 13-24

❌ Sai (nếu dùng page * pageSize):
- Trang 1: Skip(1 * 12) = Skip(12) → Item 13-24 (sai!)
- Trang 2: Skip(2 * 12) = Skip(24) → Item 25-36 (sai!)
```

### Q3: Tại sao PageSize = 12?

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

### Q4: Tại sao cần validate số trang?

**A:** Vì user có thể truy cập trang không tồn tại:
- User truy cập `page=999` (trong khi chỉ có 9 trang)
- User truy cập `page=-1` (số âm)
- Cần validate và điều chỉnh

**Ví dụ:**
```
✅ Đúng:
- TotalPages = 9
- User truy cập page=0 → Điều chỉnh thành page=1
- User truy cập page=999 → Điều chỉnh thành page=9

❌ Sai (nếu không validate):
- User truy cập page=999 → Skip(11988) → Lỗi
- User truy cập page=-1 → Skip(-12) → Lỗi
```

### Q5: Tại sao cần giữ nguyên filter khi chuyển trang?

**A:** Vì user đang lọc dữ liệu:
- User lọc: search="vợt", minPrice=500000
- Khi chuyển trang → Phải giữ nguyên filter
- Nếu không → Filter bị mất → Hiển thị tất cả sản phẩm

**Ví dụ:**
```
✅ Đúng:
- User lọc: search="vợt", minPrice=500000, page=1
- Click "Trang 2" → URL: ?search=vợt&minPrice=500000&page=2
- Filter được giữ nguyên

❌ Sai (nếu không giữ filter):
- User lọc: search="vợt", minPrice=500000, page=1
- Click "Trang 2" → URL: ?page=2
- Filter bị mất → Hiển thị tất cả sản phẩm
```

---

## 🎯 Tóm Tắt Cho Người Mới Bắt Đầu

### Phân trang là gì?

**Phân trang = Chia dữ liệu thành nhiều trang:**
- Thay vì hiển thị tất cả → Chia thành nhiều trang (ví dụ: 12 sản phẩm/trang)
- User có thể chuyển trang để xem thêm dữ liệu
- Giảm tải server và tăng tốc độ load trang

### Cách hoạt động:

```
1. Tính tổng số trang:
   TotalPages = Math.Ceiling(TotalItems / PageSize)

2. Validate số trang:
   - Nếu page < 1 → page = 1
   - Nếu page > TotalPages → page = TotalPages

3. Lấy dữ liệu của trang hiện tại:
   Skip((page - 1) * PageSize).Take(PageSize)

4. Hiển thị phân trang:
   - Nút "Trang trước" (nếu có)
   - Số trang (5 trang xung quanh trang hiện tại)
   - Nút "Trang sau" (nếu có)
   - Thông tin: "Hiển thị X - Y trong tổng số Z"
```

### Ví dụ thực tế:

**Giống như sách:**
- Thay vì in tất cả 1000 trang trong 1 trang → Chia thành nhiều trang
- Trang 1: Trang 1-12
- Trang 2: Trang 13-24
- User lật trang để đọc tiếp

**Trong website:**
- 100 sản phẩm → Chia thành 9 trang (12 sản phẩm/trang)
- Trang 1: Sản phẩm 1-12
- Trang 2: Sản phẩm 13-24
- User click "Trang sau" để xem thêm

---

## Kết luận

**Phân trang hoạt động như thế nào?**
- **Tính tổng số trang:** `TotalPages = Math.Ceiling(TotalItems / PageSize)`
- **Validate số trang:** Điều chỉnh nếu page < 1 hoặc page > TotalPages
- **Lấy dữ liệu:** `Skip((page - 1) * PageSize).Take(PageSize)`
- **Hiển thị:** Nút "Trang trước", số trang, nút "Trang sau", thông tin

**Tại sao cần phân trang?**
- Giảm tải server (không load tất cả dữ liệu cùng lúc)
- Tăng tốc độ (load 12 sản phẩm nhanh hơn 1000 sản phẩm)
- Trải nghiệm tốt (user dễ dàng tìm kiếm và xem dữ liệu)

**Lưu ý quan trọng:**
- Validate số trang để tránh lỗi
- Giữ nguyên filter khi chuyển trang
- Tính toán TotalPages phải chính xác (dùng Math.Ceiling)
- Hiển thị thông tin phân trang
- Chỉ hiển thị phân trang nếu có nhiều hơn 1 trang

