## 4. Quản trị đơn hàng, mã giảm giá & thống kê

### Mục tiêu tài liệu

Tài liệu này dành cho **developer mới tham gia dự án** hoặc **người cần hiểu sâu về business logic** của module quản trị đơn hàng, mã giảm giá và dashboard. Sau khi đọc, bạn sẽ hiểu rõ:

1. **Vòng đời đơn hàng:** Admin quản lý đơn hàng từ Pending → Delivered như thế nào
2. **Luồng dữ liệu:** Request đi qua controller nào, service nào khi cập nhật trạng thái
3. **Business Logic:** Cách hệ thống xử lý mã giảm giá, thanh toán, lịch sử trạng thái
4. **Dashboard & Caching:** Cách hiển thị thống kê và cache dữ liệu để tối ưu hiệu suất

### Cấu trúc tài liệu

- **4.1 - Quản lý đơn hàng:** Danh sách, chi tiết, vòng đời trạng thái, lịch sử
- **4.2 - Quản lý mã giảm giá:** CRUD coupon, validate, theo dõi sử dụng
- **4.3 - Dashboard & Thống kê:** Hiển thị metrics, caching, API endpoints
- **4.4 - Flow tổng quan:** Sơ đồ quy trình quản lý đơn hàng
- **4.5 - Troubleshooting & Best Practices:** Các lỗi thường gặp và cách xử lý

### Khái niệm cơ bản cần biết

**1. Vòng đời đơn hàng (Order Lifecycle):**
- Đơn hàng trải qua nhiều trạng thái: Pending → Confirmed → Processing → Shipped → Delivered
- Mỗi trạng thái có ý nghĩa nghiệp vụ riêng
- Không thể "nhảy" trạng thái (ví dụ: không thể từ Pending → Delivered)

**2. Snapshot Data:**
- `OrderDetail` lưu thông tin sản phẩm tại thời điểm đặt hàng (ProductName, UnitPrice)
- **Tại sao?** Nếu sản phẩm sau này bị xóa hoặc đổi giá, đơn hàng cũ vẫn giữ nguyên thông tin

**3. OrderStatusHistory:**
- Ghi lại mọi thay đổi trạng thái đơn hàng
- **Mục đích:** Audit trail, biết ai thay đổi, khi nào, lý do

**4. Payment Status Sync:**
- Payment status phải đồng bộ với Order status
- Ví dụ: Order = Delivered → Payment = Success (nếu COD)

**5. Caching:**
- Dashboard cache dữ liệu để giảm tải database
- TTL (Time To Live) ngắn (2-5 phút) để đảm bảo dữ liệu không quá cũ

> **Gợi ý:** Mở song song file controller (`.cs`), view (`.cshtml`), và service (`.cs`) khi đọc tài liệu để dễ hình dung và theo dõi code thực tế.

---

(... nội dung giữ nguyên ...)

---

## 4.6. Các vấn đề tồn tại & mức độ ưu tiên (Audit 11/2025)

| Khu vực | Vấn đề | Mức độ | Khuyến nghị |
| --- | --- | --- | --- |
| `OrdersController` – các action cập nhật trạng thái (`Confirm`, `Processing`, `Shipped`, `Delivered`, `Returned`, `Refunded`, `Cancel`, `Delete`) | Code hiện tại vẫn để các action này là `[HttpPost]` nhưng **chưa gắn `[ValidateAntiForgeryToken]`**, nên admin/staff có thể bị tấn công CSRF (trang khác gửi POST giả) để đổi trạng thái/xóa đơn. | **Cao** | Bổ sung `[ValidateAntiForgeryToken]` cho tất cả action POST này và đảm bảo view/JS gửi token đúng chuẩn (như các form khác trong dự án). Nếu sau này tách API riêng cho mobile, hãy dùng bearer token thay vì tắt CSRF. |
| Dashboard – thẻ “Đơn hàng” & “Doanh thu” | `DashboardController.GetDashboardStatistics()` đã dùng chung `completedStatuses = { "Delivered", "Success" }` cho cả `TotalRevenue` và `TotalOrders`, nên số đơn và doanh thu **đã đồng bộ** (chỉ tính đơn hoàn thành). | **Đã xử lý** | Nếu muốn rõ hơn, có thể tách thêm chỉ số “Tổng đơn” (mọi trạng thái) và “Đơn hoàn thành” để phục vụ phân tích, nhưng không còn lỗi logic lệch số liệu như bản cũ. |
| Dashboard – API `GetRecentOrders` & `GetWaitingOrders` | `GetWaitingOrders` đã được tối ưu: dùng projection (`Select`) trực tiếp trong query và chỉ lấy trường cần thiết. `GetRecentOrders` vẫn `Include(OrderDetails.Product)` rồi `.AsEnumerable().Select(...)` nhưng luôn `Take(5)` nên chi phí chấp nhận được. | **Thấp** | Nếu volume đơn tăng mạnh hoặc cần API tổng quát hơn, có thể refactor `GetRecentOrders` theo mẫu `GetWaitingOrders` để tránh `Include` thừa và giảm dữ liệu kéo về. |

> Cập nhật này giúp team có checklist rõ ràng khi bắt tay fix. Đừng quên tick lại mục tương ứng sau khi đã vá xong.
### 4.1. Quản lý đơn hàng (`Areas/Admin/Controllers/OrdersController.cs`)

#### 4.1.0. Tổng quan

**Controller:** `Areas/Admin/Controllers/OrdersController.cs`

**Authorization:** 
- `[Authorize(Roles = "Admin,Staff")]` - Chỉ Admin và Staff mới truy cập được
- Nếu user chưa đăng nhập hoặc không có role → redirect đến `/Identity/Account/Login`

**Dependencies (được inject qua constructor):**
- `ApplicationDbContext _context` - Truy cập database
- `ILogger<OrdersController> _logger` - Ghi log

**Các action chính:**
- `Index()` - Danh sách đơn hàng với filter (GET)
- `Details(int? id)` - Chi tiết đơn hàng (GET)
- `Confirm(int id)` - Xác nhận đơn hàng (POST)
- `Processing(int id)` - Chuyển sang đang xử lý (POST)
- `Shipped(int id)` - Đã giao vận (POST)
- `Delivered(int id)` - Đã giao hàng (POST)
- `Returned(int id)` - Khách trả hàng (POST)
- `Refunded(int id)` - Đã hoàn tiền (POST)
- `Cancel(int id)` - Hủy đơn hàng (POST)
- `History()` - Lịch sử thay đổi trạng thái (GET)
- `Delete(int id)` - Xóa đơn hàng (soft delete) (POST)

#### 4.1.1. Danh sách đơn hàng (`Index`)

**Action:** `Task<IActionResult> Index(int page = 1, string status = "", string dateFrom = "", string dateTo = "", string search = "")`

**View:** `Areas/Admin/Views/Orders/Index.cshtml`

**URL:** `/admin/orders` hoặc `/admin/orders?page=2&status=Confirmed&dateFrom=2024-01-01&search=ORD2024`

##### Luồng xử lý chi tiết

**Bước 1: Admin truy cập URL với các filter**

Ví dụ: `/admin/orders?page=2&status=Confirmed&dateFrom=2024-01-01&dateTo=2024-01-31&search=ORD2024`

**Bước 2: Controller nhận các tham số**

```csharp
public async Task<IActionResult> Index(
    int page = 1,           // Trang hiện tại (mặc định = 1)
    string status = "",      // Filter theo trạng thái
    string dateFrom = "",    // Từ ngày
    string dateTo = "",      // Đến ngày
    string search = "")      // Tìm kiếm
{
    // Xử lý...
}
```

**Bước 3: Xây dựng query cơ bản**

```csharp
var query = _context.Orders
    .AsNoTracking()  // Quan trọng: không track thay đổi (chỉ đọc)
    .Where(o => !o.IsDeleted);  // Chỉ lấy đơn chưa xóa
```

**Giải thích `AsNoTracking()`:**
- Entity Framework mặc định track mọi entity để phát hiện thay đổi
- Khi chỉ đọc (không sửa), `AsNoTracking()` giúp:
  - Tăng tốc query (không cần track)
  - Giảm memory usage
  - Phù hợp cho danh sách lớn

**Bước 4: Áp dụng filter theo trạng thái**

```csharp
if (!string.IsNullOrEmpty(status))
{
    query = query.Where(o => o.Status == status);
}
```

**Các trạng thái hợp lệ:**
- `Pending` - Chờ xác nhận
- `Confirmed` - Đã xác nhận
- `Processing` - Đang xử lý
- `Shipped` - Đã giao vận
- `Delivered` - Đã giao hàng
- `Returned` - Đã trả hàng
- `Refunded` - Đã hoàn tiền
- `Cancelled` - Đã hủy

**Bước 5: Áp dụng filter theo ngày**

```csharp
// Xử lý ngày bắt đầu với validation
if (!string.IsNullOrEmpty(dateFrom))
{
    if (DateTime.TryParse(dateFrom, out var fromDate))
    {
        query = query.Where(o => o.OrderDate >= fromDate);
    }
    else
    {
        ModelState.AddModelError("dateFrom", "Ngày bắt đầu không hợp lệ. Vui lòng nhập đúng định dạng (dd/MM/yyyy hoặc yyyy-MM-dd).");
    }
}

// Xử lý ngày kết thúc với validation
if (!string.IsNullOrEmpty(dateTo))
{
    if (DateTime.TryParse(dateTo, out var toDate))
{
        // Thêm 1 ngày để bao gồm cả ngày kết thúc
        toDate = toDate.AddDays(1);
        query = query.Where(o => o.OrderDate < toDate);
    }
    else
    {
        ModelState.AddModelError("dateTo", "Ngày kết thúc không hợp lệ. Vui lòng nhập đúng định dạng (dd/MM/yyyy hoặc yyyy-MM-dd).");
    }
}
```

**Lưu ý quan trọng:**
- Dùng `DateTime.TryParse` (không fix cứng culture) để tránh exception khi user nhập sai, vẫn hỗ trợ các format phổ biến như `dd/MM/yyyy` hoặc `yyyy-MM-dd`.
- `toDate.AddDays(1)` để bao gồm cả ngày cuối cùng trong khoảng lọc (ví dụ: 31/01/2024 → lấy tới hết ngày 31/01).
- Nếu parse lỗi → thêm vào `ModelState` để hiển thị thông báo lỗi cho admin.

**Bước 6: Áp dụng search (tìm kiếm đa tiêu chí)**

```csharp
if (!string.IsNullOrEmpty(search))
{
    var searchTerm = search.Trim();
    query = query.Where(o => 
        o.OrderNumber.Contains(searchTerm) ||
        o.CustomerName.Contains(searchTerm) ||
        o.CustomerEmail.Contains(searchTerm) ||
        o.CustomerPhone.Contains(searchTerm));
}
```

**Giải thích:**
- Tìm trong 4 trường: OrderNumber, CustomerName, CustomerEmail, CustomerPhone
- Dùng `Contains()` để tìm kiếm không phân biệt hoa thường (tùy cấu hình database)
- **Lưu ý:** `Contains()` có thể chậm với dữ liệu lớn, nên cân nhắc dùng Full-Text Search

**Bước 7: Tính pagination**

```csharp
const int pageSize = AppConstants.DefaultPageSize; // Thường là 10 hoặc 20

// Đếm tổng số đơn hàng (sau khi filter)
var totalOrders = await query.CountAsync();

// Tính tổng số trang
var totalPages = (int)Math.Ceiling((double)totalOrders / pageSize);
```

**Ví dụ:**
- Tổng 47 đơn hàng, pageSize = 20
- totalPages = Ceiling(47/20) = Ceiling(2.35) = 3 trang

**Bước 8: Lấy dữ liệu với pagination**

```csharp
var orders = await query
    .OrderByDescending(o => o.OrderDate)  // Mới nhất trước
    .Skip((page - 1) * pageSize)         // Bỏ qua các đơn ở trang trước
    .Take(pageSize)                      // Lấy đúng pageSize đơn
    .ToListAsync();
```

**Giải thích:**
- `Skip((page - 1) * pageSize)`: Bỏ qua số lượng đơn ở các trang trước
  - Trang 1: Skip(0) = không bỏ qua
  - Trang 2: Skip(20) = bỏ qua 20 đơn đầu
  - Trang 3: Skip(40) = bỏ qua 40 đơn đầu
- `Take(pageSize)`: Lấy đúng số lượng đơn cho trang hiện tại

**Bước 9: Map Entity → ViewModel**

```csharp
var orderViewModels = orders.Select(o => new OrderViewModel
{
    Id = o.Id,
    OrderNumber = o.OrderNumber,
    CustomerName = o.CustomerName,
    CustomerEmail = o.CustomerEmail,
    CustomerPhone = o.CustomerPhone,
    Total = o.Total,
    Status = o.Status,
    OrderDate = o.OrderDate,
    PaymentStatus = o.Payments.FirstOrDefault()?.Status ?? "Pending",
    ItemCount = o.OrderDetails.Sum(od => od.Quantity)  // Tổng số lượng sản phẩm
}).ToList();
```

**Tại sao cần ViewModel?**
- Entity `Order` có nhiều field không cần hiển thị
- Cần tính toán thêm (ví dụ: `ItemCount`)
- Format dữ liệu (ví dụ: format giá tiền, format ngày)

**Bước 10: Gói vào OrderListViewModel**

```csharp
var viewModel = new OrderListViewModel
{
    Orders = orderViewModels,
    CurrentPage = page,
    TotalPages = totalPages,
    TotalOrders = totalOrders,
    PageSize = pageSize,
    Status = status,        // Giữ lại filter để hiển thị trong view
    DateFrom = dateFrom,
    DateTo = dateTo,
    Search = search
};
```

**Bước 11: Trả về View**

```csharp
return View(viewModel);
```

View nhận `OrderListViewModel` và render:
- Bảng danh sách đơn hàng
- Pagination controls (Trang trước, Trang sau, số trang)
- Filter controls (dropdown status, date picker, search box)

##### Chi tiết business logic

| Thành phần | Business logic chi tiết | File/Hàm |
|------------|------------------------|----------|
| **Filter theo trạng thái** | Nếu `status != ""`: `query = query.Where(o => o.Status == status)`. Các trạng thái: `Pending`, `Confirmed`, `Processing`, `Shipped`, `Delivered`, `Returned`, `Refunded`, `Cancelled`. | `OrdersController.Index()` (dòng 48-51) |
| **Filter theo ngày** | Parse `dateFrom` và `dateTo` từ string (hỗ trợ `dd/MM/yyyy` hoặc `yyyy-MM-dd`). Nếu parse thành công: `query = query.Where(o => o.OrderDate >= fromDate && o.OrderDate < toDate.AddDays(1))`. Nếu parse lỗi: thêm lỗi vào `ModelState`. | `OrdersController.Index()` (dòng 54-83) |
| **Tìm kiếm đa tiêu chí** | Nếu `search != ""`: `query = query.Where(o => o.OrderNumber.Contains(searchTerm) \|\| o.CustomerName.Contains(searchTerm) \|\| o.CustomerEmail.Contains(searchTerm) \|\| o.CustomerPhone.Contains(searchTerm))`. | `OrdersController.Index()` (dòng 86-94) |
| **Pagination** | `const int pageSize = AppConstants.DefaultPageSize;` (thường là 10 hoặc 20). Tính `totalPages = (int)Math.Ceiling((double)totalOrders / pageSize)`. View hiển thị nút "Trang trước", "Trang sau", số trang. | `OrdersController.Index()` (dòng 39, 96-97) |
| **AsNoTracking** | Dùng `.AsNoTracking()` để tối ưu hiệu suất: Entity Framework không track thay đổi của các entity này (vì chỉ đọc, không sửa). | `OrdersController.Index()` (dòng 43) |
| **Gợi ý tìm kiếm** | API endpoint `GetSearchSuggestions(string term)` trả về danh sách gợi ý từ `OrderNumber`, `CustomerName`, `CustomerEmail`, `CustomerPhone` (tối đa 10 gợi ý). | `OrdersController.GetSearchSuggestions()` (dòng 522-588) |

**Ghi chú cho người mới**:

- `AsNoTracking()` giúp tăng tốc query khi chỉ đọc dữ liệu, không cần update. Nếu sau này cần sửa entity, phải bỏ `AsNoTracking()` hoặc dùng `_context.Entry(entity).State = EntityState.Modified`.
- Filter theo ngày cần cẩn thận với timezone. Code hiện tại parse trực tiếp từ string, nên cần đảm bảo format nhất quán.

#### 4.1.2. Chi tiết đơn hàng (`Details`)

**Action**: `Task<IActionResult> Details(int? id)`

**View**: `Areas/Admin/Views/Orders/Details.cshtml`

##### Luồng xử lý

1. Admin click "Xem chi tiết" đơn hàng có `id = 5`.
2. Controller nhận `id`.
3. Load đơn hàng với related data:
   - `_context.Orders.Include(o => o.User)` - thông tin user đặt hàng.
   - `.Include(o => o.OrderDetails).ThenInclude(od => od.Product)` - chi tiết sản phẩm trong đơn.
   - `.Include(o => o.Payments)` - lịch sử thanh toán.
4. Kiểm tra đơn hàng tồn tại, nếu null → `NotFound()`.
5. Trả về view với entity `Order` (không cần ViewModel vì view render trực tiếp).

##### Chi tiết business logic

| Thành phần | Business logic chi tiết | File/Hàm |
|------------|------------------------|----------|
| **Include related data** | Dùng `.Include()` để "nạp" dữ liệu liên quan trong một lần query, tránh N+1 problem. `ThenInclude()` để nạp dữ liệu của entity con (Product trong OrderDetail). | `OrdersController.Details()` (dòng 164-169) |
| **OrderDetails** | Mỗi `OrderDetail` chứa: `ProductName`, `ProductImage`, `UnitPrice`, `Quantity`, `Total` (tại thời điểm đặt hàng). Dữ liệu này được lưu "snapshot" để không bị ảnh hưởng nếu sản phẩm sau này bị xóa hoặc đổi giá. | Entity `OrderDetail` |
| **Payments** | Một đơn hàng có thể có nhiều payment record (ví dụ: thanh toán một phần, hoàn tiền). Mỗi payment có: `PaymentMethod`, `Amount`, `Status`, `TransactionId`, `PaymentDate`. | Entity `Payment` |

#### 4.1.3. Vòng đời đơn hàng (Status Lifecycle)

##### 4.1.3.0. Tổng quan về vòng đời

Hệ thống quản lý **8 trạng thái đơn hàng**, mỗi trạng thái có ý nghĩa nghiệp vụ riêng và action riêng để chuyển đổi.

**Sơ đồ vòng đời chuẩn:**
```
Pending → Confirmed → Processing → Shipped → Delivered
   ↓                                                    ↓
Cancelled                                          Returned → Refunded
```

**Giải thích từng trạng thái:**

1. **Pending** - Chờ xác nhận
   - Đơn hàng mới được tạo (từ Customer checkout)
   - Chưa được admin xác nhận
   - Payment status = `Pending`

2. **Confirmed** - Đã xác nhận
   - Admin đã xác nhận đơn hàng
   - Bắt đầu xử lý
   - Payment status = `Success` (nếu đã thanh toán)

3. **Processing** - Đang xử lý
   - Đang chuẩn bị hàng (nhân viên kho đang lấy hàng)
   - Đóng gói sản phẩm

4. **Shipped** - Đã giao vận
   - Đã giao cho đơn vị vận chuyển
   - Có tracking number (nếu có)

5. **Delivered** - Đã giao hàng
   - Khách hàng đã nhận hàng
   - Payment status = `Success` (nếu COD)
   - Đơn hàng hoàn tất

6. **Returned** - Đã trả hàng
   - Khách hàng trả hàng (từ Delivered hoặc Shipped)
   - Hàng đang được xử lý hoàn trả

7. **Refunded** - Đã hoàn tiền
   - Đã hoàn tiền cho khách hàng
   - Payment status = `Refunded`
   - Đơn hàng kết thúc

8. **Cancelled** - Đã hủy
   - Đơn hàng bị hủy (từ bất kỳ trạng thái nào)
   - Payment status = `Pending` (hủy thanh toán)
   - Không thể tiếp tục xử lý

**Quy tắc chuyển trạng thái:**
- **Không thể "nhảy" trạng thái:** Ví dụ: không thể từ Pending → Delivered
- **Validation nghiêm ngặt:** Mỗi action kiểm tra trạng thái hiện tại có hợp lệ không
- **Ghi lại lịch sử:** Mọi thay đổi đều được ghi vào `OrderStatusHistory`

##### 4.1.3.1. Xác nhận đơn hàng (`Confirm`)

**Action:** `Task<IActionResult> Confirm(int id)`

**URL:** `/admin/orders/confirm/5` (POST)

**Mục đích:** Chuyển đơn hàng từ `Pending` → `Confirmed`, đánh dấu đơn đã được xác nhận

##### Luồng xử lý chi tiết

**Bước 1: Admin bấm nút "Xác nhận"**

- Trong danh sách đơn hàng hoặc trang chi tiết
- JavaScript gửi AJAX POST với `[ValidateAntiForgeryToken]`

**Bước 2: Controller nhận request**

```csharp
[HttpPost]
public async Task<IActionResult> Confirm(int id)
{
    // Xử lý...
}
```

**Bước 3: Load đơn hàng với related data**

```csharp
var order = await _context.Orders
    .Include(o => o.Payments)  // Load payments để cập nhật
    .FirstOrDefaultAsync(o => o.Id == id && !o.IsDeleted);

if (order == null)
{
    return Json(new { success = false, message = "Đơn hàng không tồn tại" });
}
```

**Tại sao cần Include Payments?**
- Cần cập nhật Payment status khi xác nhận đơn
- Nếu không Include → phải query riêng → thêm 1 query không cần thiết

**Bước 4: Validation trạng thái**

```csharp
var oldStatus = order.Status;

// Chỉ cho phép chuyển từ Pending hoặc Success (tương thích dữ liệu cũ)
if (oldStatus != "Pending" && oldStatus != "Success")
{
    return Json(new { 
        success = false, 
        message = $"Không thể xác nhận đơn hàng ở trạng thái {oldStatus}" 
    });
}
```

**Tại sao cần validation?**
- Tránh chuyển trạng thái không hợp lệ (ví dụ: từ Delivered → Confirmed)
- Đảm bảo luồng nghiệp vụ đúng
- Tránh lỗi logic

**Bước 5: Cập nhật trạng thái đơn hàng**

```csharp
order.Status = "Confirmed";
order.UpdatedAt = DateTime.Now;
```

**Lưu ý:** `UpdatedAt` được cập nhật để biết khi nào đơn được xác nhận

**Bước 6: Cập nhật Payment status**

```csharp
var payment = order.Payments.FirstOrDefault();

if (payment != null)
    {
        payment.Status = "Success";
        payment.PaymentDate = DateTime.Now;
    payment.UpdatedAt = DateTime.Now;
}
```

**Giải thích (hiện tại):**
- Bất kể phương thức thanh toán, khi Confirm hệ thống đang **đánh dấu payment là `Success` ngay lập tức**.  
- Đây là nơi có thể cải thiện sau này nếu muốn phân biệt rõ giữa COD (chỉ Success khi Delivered) và thanh toán online (Success khi Confirm).

**Bước 7: Ghi lịch sử thay đổi trạng thái**

```csharp
await TrackStatusHistory(
    order, 
    oldStatus, 
    "Confirmed", 
    "Đơn hàng đã được xác nhận bởi admin/staff"
);
```

**Method `TrackStatusHistory` sẽ:**
1. Tạo entity `OrderStatusHistory` mới
2. Lấy userId từ `User.FindFirst(ClaimTypes.NameIdentifier)`
3. Set timezone Việt Nam
4. Lưu vào database

**Bước 8: Lưu thay đổi**

```csharp
try
{
    await _context.SaveChangesAsync();
}
catch (DbUpdateException ex)
{
    _logger.LogError(ex, "Lỗi khi xác nhận đơn hàng {OrderId}", order.Id);
    return Json(new { success = false, message = "Lỗi khi lưu thay đổi" });
}
```

**Bước 9: Ghi log**

```csharp
_logger.LogInformation(
    "Admin {UserId} đã xác nhận đơn hàng {OrderId} ({OrderNumber}) từ {OldStatus} → Confirmed",
    User.GetUserId(),
    order.Id,
    order.OrderNumber,
    oldStatus
);
```

**Mục đích:** Audit trail, biết ai xác nhận, khi nào

**Bước 10: Trả về kết quả**

```csharp
return Json(new { 
    success = true, 
    message = "Đơn hàng đã được xác nhận thành công",
    newStatus = "Confirmed"
});
```

View nhận JSON và:
- Hiển thị thông báo thành công
- Cập nhật trạng thái trong UI (không cần reload trang)
- Refresh danh sách đơn hàng (nếu cần)

##### Chi tiết business logic

| Thành phần | Business logic chi tiết | File/Hàm |
|------------|------------------------|----------|
| **Validation trạng thái** | Chỉ cho phép chuyển từ `Pending` hoặc `Success` sang `Confirmed`. Nếu trạng thái khác → trả về lỗi. | `OrdersController.Confirm()` (dòng 204-207) |
| **Cập nhật Payment** | Khi xác nhận đơn, payment được đánh dấu `Success` (giả định đã thanh toán). Nếu là COD, payment sẽ được cập nhật khi `Delivered`. | `OrdersController.Confirm()` (dòng 216-222) |
| **TrackStatusHistory** | Gọi method `TrackStatusHistory()` để ghi lại lịch sử thay đổi trạng thái vào bảng `OrderStatusHistories`. | `OrdersController.TrackStatusHistory()` (dòng 696-716) |

##### 4.1.3.2. Các action cập nhật trạng thái khác

| Action | Trạng thái cũ cho phép | Trạng thái mới | Xử lý Payment | File/Hàm |
|--------|------------------------|----------------|---------------|----------|
| **Processing** | `Confirmed`, `Success` | `Processing` | Không đổi | `OrdersController.Processing()` (dòng 240-272) |
| **Shipped** | `Processing` | `Shipped` | Không đổi | `OrdersController.Shipped()` (dòng 276-308) |
| **Delivered** | `Shipped` | `Delivered` | Nếu payment chưa `Success` → `Success`, `PaymentDate = Now` (COD) | `OrdersController.Delivered()` (dòng 312-358) |
| **Returned** | `Delivered`, `Shipped` | `Returned` | Không đổi | `OrdersController.Returned()` (dòng 362-394) |
| **Refunded** | `Returned`, `Cancelled` | `Refunded` | `payment.Status = "Refunded"` | `OrdersController.Refunded()` (dòng 398-443) |
| **Cancel** | Bất kỳ | `Cancelled` | `payment.Status = "Pending"` (hủy thanh toán) | `OrdersController.Cancel()` (dòng 447-487) |

**Lưu ý quan trọng**:

- Mỗi action đều có **validation trạng thái**: chỉ cho phép chuyển từ trạng thái hợp lệ sang trạng thái mới. Ví dụ: không thể chuyển từ `Pending` thẳng sang `Delivered`.
- Mỗi action đều gọi `TrackStatusHistory()` để ghi lại lịch sử.
- Payment được cập nhật ở một số trạng thái quan trọng: `Confirmed` (Success), `Delivered` (Success nếu COD), `Refunded` (Refunded), `Cancel` (Pending).

#### 4.1.4. Lịch sử trạng thái đơn hàng (`History`)

**Action**: `Task<IActionResult> History(string search = "", string status = "", string dateFrom = "", string dateTo = "")`

**View**: `Areas/Admin/Views/Orders/History.cshtml`

##### Luồng xử lý

1. Admin truy cập `/admin/orders/history?status=Confirmed&dateFrom=2024-01-01`.
2. Controller nhận các tham số filter.
3. Query `OrderStatusHistories`:
   - `.Include(h => h.Order)` để lấy thông tin đơn hàng.
   - Áp dụng filter theo `search` (tìm trong `OrderNumber`, `ChangedBy`, `Note`).
   - Áp dụng filter theo `status` (trạng thái mới).
   - Áp dụng filter theo `dateFrom` và `dateTo`.
4. Sắp xếp theo `ChangedAt` giảm dần, lấy tối đa 200 bản ghi.
5. Map entity → `OrderStatusHistoryItemViewModel`.
6. **Lấy tên user**: Với mỗi `ChangedBy` (userId), query `Users` để lấy `FullName` hoặc `Email`. Nếu `ChangedBy == "System"` → hiển thị "System".
7. Trả về view hiển thị bảng lịch sử.

##### Chi tiết business logic

| Thành phần | Business logic chi tiết | File/Hàm |
|------------|------------------------|----------|
| **OrderStatusHistory entity** | Mỗi bản ghi chứa: `OrderId`, `OldStatus`, `NewStatus`, `ChangedBy` (userId hoặc "System"), `ChangedAt`, `Note`. | Entity `OrderStatusHistory` |
| **TrackStatusHistory method** | Method private trong `OrdersController` được gọi mỗi khi thay đổi trạng thái. Tạo entity `OrderStatusHistory` mới, lấy `userId` từ `User.FindFirst(ClaimTypes.NameIdentifier)`, set timezone Việt Nam. | `OrdersController.TrackStatusHistory()` (dòng 696-716) |
| **Lấy tên user** | Query `Users` với danh sách `userIds` từ `ChangedBy`, tạo dictionary `userMap` để map `userId → FullName/Email`. | `OrdersController.History()` (dòng 642-651) |

**Ví dụ cụ thể**:

```
Đơn hàng ORD20241121103000 chuyển từ Pending → Confirmed:

1. Admin "admin@example.com" (userId = "abc123") bấm "Xác nhận".
2. `Confirm(5)` được gọi.
3. `TrackStatusHistory(order, "Pending", "Confirmed", "Đơn hàng đã được xác nhận bởi admin/staff")` được gọi.
4. Tạo bản ghi mới trong `OrderStatusHistories`:
   - OrderId = 5
   - OldStatus = "Pending"
   - NewStatus = "Confirmed"
   - ChangedBy = "abc123"
   - ChangedAt = 2024-11-21 10:30:00 (VN timezone)
   - Note = "Đơn hàng đã được xác nhận bởi admin/staff"
5. Lưu vào DB.
6. Khi xem History, hiển thị: "ORD20241121103000 | Pending → Confirmed | admin@example.com | 21/11/2024 10:30".
```

#### 4.1.5. Xóa đơn hàng (`Delete`)

**Action**: `Task<IActionResult> Delete(int id)`

##### Luồng xử lý

1. Admin bấm nút "Xóa" (soft delete).
2. AJAX POST `/admin/orders/delete/5`.
3. Controller nhận `id`.
4. **Load đơn hàng**: `_context.Orders.FindAsync(id)`.
5. **Kiểm tra**: Đơn hàng tồn tại.
6. **Soft delete**:
   - `order.IsDeleted = true`.
   - `order.UpdatedAt = DateTime.Now`.
7. **Lưu**: `SaveChangesAsync()`.
8. **Log**: Ghi log thông tin xóa.
9. Trả về JSON success.

**Lưu ý**: Đơn hàng bị soft delete sẽ không hiển thị trong danh sách (nhờ `Where(o => !o.IsDeleted)`), nhưng dữ liệu vẫn còn trong DB để audit.

---

### 4.2. Quản lý mã giảm giá (`Areas/Admin/Controllers/CouponController.cs`)

- **Controller**: `Areas/Admin/Controllers/CouponController.cs`
- **Authorization**: `[Authorize(Roles = "Admin,Staff")]`
- **Dependencies**: `ApplicationDbContext`, `ILogger`

#### 4.2.1. Danh sách mã giảm giá (`Index`)

**Action**: `Task<IActionResult> Index(string? search, string? status, string? type, string? publication, int page = 1)`

**View**: `Areas/Admin/Views/Coupon/Index.cshtml`

##### Luồng xử lý

1. Admin truy cập `/admin/coupon?search=WELCOME&status=active&type=Percentage`.
2. Controller nhận các tham số filter.
3. Query `Coupons`:
   - Áp dụng filter theo `search` (tìm trong `Code`, `Name`).
   - Áp dụng filter theo `status`:
     - `active`: `IsActive = true` và trong khoảng thời gian hiệu lực.
     - `inactive`: `IsActive = false`.
     - `expired`: `EndDate < DateTime.Now`.
     - `exhausted`: `UsageLimit.HasValue && UsedCount >= UsageLimit`.
   - Áp dụng filter theo `type` (`Percentage` hoặc `FixedAmount`).
   - Áp dụng filter theo `publication` (`public` hoặc `private`).
4. Pagination: `pageSize = 10`, tính `totalPages`.
5. Sắp xếp theo `CreatedAt` giảm dần.
6. Map entity → `CouponListItemViewModel` (bao gồm `IsExpired`, `IsExhausted` tính toán).
7. Trả về view.

##### Chi tiết business logic

| Thành phần | Business logic chi tiết | File/Hàm |
|------------|------------------------|----------|
| **Filter status** | Logic phức tạp để xác định trạng thái coupon: `active` = đang hoạt động và trong thời gian hiệu lực, `expired` = đã hết hạn, `exhausted` = đã hết lượt sử dụng. | `CouponController.Index()` (dòng 38-56) |
| **UsedCount** | Trường `UsedCount` trong entity `Coupon` được tăng tự động mỗi khi có `CouponUsage` mới được tạo (trong `CouponService.ApplyCouponToOrderAsync`). | Entity `Coupon` |

#### 4.2.2. Tạo mã giảm giá mới (`Create`)

**Action GET**: `IActionResult Create()`  
**Action POST**: `Task<IActionResult> Create(CouponViewModel model)`

**View**: `Areas/Admin/Views/Coupon/Create.cshtml`

##### Luồng xử lý (POST)

1. Admin điền form:
   - `Code`: Mã giảm giá (ví dụ: "WELCOME10").
   - `Name`: Tên mã (ví dụ: "Chào mừng khách hàng mới").
   - `DiscountType`: `Percentage` hoặc `FixedAmount`.
   - `DiscountValue`: Giá trị giảm (ví dụ: 10 cho 10%, 50000 cho 50.000đ).
   - `MaximumDiscountAmount`: Giới hạn giảm tối đa (chỉ áp dụng cho Percentage).
   - `MinimumOrderAmount`: Giá trị đơn hàng tối thiểu.
   - `StartDate`, `EndDate`: Thời gian hiệu lực.
   - `UsageLimit`: Tổng số lần sử dụng tối đa (nullable).
   - `UsageLimitPerUser`: Số lần sử dụng tối đa cho mỗi user (nullable).
   - `IsActive`, `IsPublic`: Trạng thái.
2. Form submit POST `/admin/coupon/create`.
3. **Validation**: `ValidateCouponViewModel(model, isEdit: false)`:
   - `EndDate > StartDate`.
   - Nếu `DiscountType = Percentage`: `DiscountValue <= 100`.
   - Nếu `DiscountType = FixedAmount`: `MaximumDiscountAmount = null`.
   - `UsageLimitPerUser <= UsageLimit` (nếu cả hai đều có giá trị).
   - `Code` phải duy nhất (không trùng với coupon khác).
4. **Tạo entity Coupon**:
   - Map từ ViewModel → Entity.
   - `Code` được normalize: `.Trim().ToUpperInvariant()`.
   - `MaximumDiscountAmount` chỉ set nếu `DiscountType = Percentage`.
5. **Lưu**: `_context.Coupons.Add(coupon)` → `SaveChangesAsync()`.
6. Redirect về `Index` với `TempData["Success"]`.

##### Chi tiết business logic

| Thành phần | Business logic chi tiết | File/Hàm |
|------------|------------------------|----------|
| **ValidateCouponViewModel** | Method private kiểm tra các ràng buộc business logic: ngày kết thúc > ngày bắt đầu, giá trị giảm hợp lệ, code duy nhất. Nếu lỗi, thêm vào `ModelState`. | `CouponController.ValidateCouponViewModel()` (dòng 342-382) |
| **Normalize Code** | Code được chuyển sang chữ hoa và loại bỏ khoảng trắng: `model.Code.Trim().ToUpperInvariant()`. Đảm bảo "welcome10" và "WELCOME10" được coi là giống nhau. | `CouponController.Create()` (dòng 144) |
| **MaximumDiscountAmount** | Chỉ áp dụng cho `Percentage`. Ví dụ: giảm 20% nhưng tối đa 100.000đ. Nếu `DiscountType = FixedAmount`, set `MaximumDiscountAmount = null`. | `CouponController.Create()` (dòng 150-152) |

#### 4.2.3. Chỉnh sửa mã giảm giá (`Edit`)

**Action GET**: `Task<IActionResult> Edit(int id)`  
**Action POST**: `Task<IActionResult> Edit(int id, CouponViewModel model)`

**View**: `Areas/Admin/Views/Coupon/Edit.cshtml`

##### Luồng xử lý (POST)

1. Admin chỉnh sửa thông tin coupon.
2. Form submit POST `/admin/coupon/edit/5`.
3. **Validation**: `ValidateCouponViewModel(model, isEdit: true, coupon)` (tương tự Create, nhưng loại trừ coupon hiện tại khi check code trùng).
4. **Kiểm tra code có thể sửa**:
   - Nếu `coupon.UsedCount == 0`: cho phép sửa `Code`.
   - Nếu `coupon.UsedCount > 0`: không cho sửa `Code` (vì đã có người dùng, tránh nhầm lẫn).
5. **Cập nhật entity**: Gán các trường từ ViewModel → Entity, set `UpdatedAt = DateTime.Now`.
6. **Lưu**: `SaveChangesAsync()`.
7. Redirect về `Index`.

**Lưu ý**: `UsedCount` không được sửa trực tiếp, nó được tăng tự động khi có `CouponUsage` mới.

#### 4.2.4. Chi tiết mã giảm giá (`Details`)

**Action**: `Task<IActionResult> Details(int id)`

**View**: `Areas/Admin/Views/Coupon/Details.cshtml`

##### Luồng xử lý

1. Admin click "Xem chi tiết" coupon.
2. Load coupon với related data: `.Include(c => c.Usages)` (lịch sử sử dụng).
3. Map entity → `CouponViewModel`.
4. Tính `TotalDiscountAmount = coupon.Usages.Sum(u => u.DiscountAmount)` (tổng tiền đã giảm).
5. Lấy 10 `CouponUsage` gần nhất: `coupon.Usages.OrderByDescending(u => u.UsedAt).Take(10)`.
6. Trả về view hiển thị thông tin coupon + lịch sử sử dụng.

##### Chi tiết business logic

| Thành phần | Business logic chi tiết | File/Hàm |
|------------|------------------------|----------|
| **CouponUsage** | Mỗi bản ghi `CouponUsage` ghi lại: `CouponId`, `UserId`, `OrderId`, `UsedAt`, `DiscountAmountApplied`. Giúp admin theo dõi ai đã dùng coupon, đơn nào, giảm bao nhiêu. | Entity `CouponUsage` |
| **TotalDiscountAmount** | Tính tổng tiền đã giảm từ tất cả các lần sử dụng: `coupon.Usages.Sum(u => u.DiscountAmount)`. Giúp admin đánh giá hiệu quả của coupon. | `CouponController.Details()` (dòng 285) |

#### 4.2.5. Xóa mã giảm giá (`Delete`)

**Action**: `Task<IActionResult> Delete(int id)`

##### Luồng xử lý

1. Admin bấm nút "Xóa".
2. POST `/admin/coupon/delete/5`.
3. Load coupon: `_context.Coupons.FindAsync(id)`.
4. **Soft delete**:
   - `coupon.IsDeleted = true`.
   - `coupon.IsActive = false`.
5. **Lưu**: `SaveChangesAsync()`.
6. Redirect về `Index`.

**Lưu ý**: Coupon bị soft delete sẽ không hiển thị cho khách hàng, nhưng lịch sử sử dụng (`CouponUsage`) vẫn còn để audit.

#### 4.2.6. Toggle Active (`ToggleActive`)

**Action**: `Task<IActionResult> ToggleActive(int id)`

##### Luồng xử lý

1. Admin bấm nút toggle "Bật/Tắt" trong danh sách.
2. AJAX POST `/admin/coupon/toggleactive/5`.
3. Load coupon.
4. **Toggle**: `coupon.IsActive = !coupon.IsActive`.
5. **Lưu**: `SaveChangesAsync()`.
6. Trả về JSON `{ success: true, isActive: coupon.IsActive }`.

**Mục đích**: Cho phép admin bật/tắt coupon nhanh mà không cần vào form edit.

#### 4.2.7. Generate Code (`GenerateCode`)

**Action**: `IActionResult GenerateCode()`

##### Luồng xử lý

1. Admin bấm nút "Tạo mã tự động" trong form Create/Edit.
2. AJAX POST `/admin/coupon/generatecode`.
3. Controller tạo code ngẫu nhiên:
   - Format: `CPN{MMddHHmm}{4 ký tự ngẫu nhiên}`.
   - Ví dụ: `CPN11211030A1B2`.
4. Trả về JSON `{ success: true, code: "CPN11211030A1B2" }`.

**Mục đích**: Giúp admin tạo code coupon tự động, tránh trùng lặp.

---

### 4.3. Dashboard & Thống kê (`Areas/Admin/Controllers/DashboardController.cs`)

- **Controller**: `Areas/Admin/Controllers/DashboardController.cs`
- **Authorization**: `[Authorize(Roles = "Admin,Staff")]`
- **Dependencies**: `ApplicationDbContext`, `UserManager<User>`, `ICacheService`, `ILogger`

#### 4.3.1. Trang Dashboard (`Index`)

**Action**: `Task<IActionResult> Index()`

**View**: `Areas/Admin/Views/Dashboard/Index.cshtml`

##### Luồng xử lý

1. Admin truy cập `/admin/dashboard`.
2. Controller load dữ liệu thống kê với **caching**:
   - **Dashboard Stats**: `_cache.GetOrCreate(CacheKeys.DashboardStats, ...)` với TTL 5 phút.
   - **Recent Orders**: `_cache.GetOrCreate(CacheKeys.DashboardRecentOrders, ...)` với TTL 2 phút.
   - **Monthly Revenue**: `_cache.GetOrCreate("Dashboard_MonthlyRevenue_{year}", ...)` với TTL 1 giờ.
   - **Recent Users**: `_cache.GetOrCreate("Dashboard_RecentUsers", ...)` với TTL 5 phút.
3. Nếu cache không có, gọi method tương ứng để query DB:
   - `GetDashboardStatistics()`: Tính tổng doanh thu, số đơn, số khách, số sản phẩm.
   - `GetRecentOrders()`: Lấy 5 đơn hàng mới nhất.
   - `GetMonthlyRevenueData()`: Tính doanh thu 12 tháng trong năm hiện tại.
   - `GetRecentUsersData()`: Lấy 5 user Customer mới nhất.
4. Gói vào `DashboardViewModel`.
5. Trả về view hiển thị cards thống kê + biểu đồ + bảng.

##### Chi tiết business logic

| Thành phần | Business logic chi tiết | File/Hàm |
|------------|------------------------|----------|
| **Caching** | Sử dụng `ICacheService.GetOrCreate()` để cache dữ liệu. Nếu cache có, trả về ngay. Nếu không, gọi function để query DB, lưu vào cache với TTL. | `DashboardController.Index()` (dòng 41-59) |
| **Total Revenue** | Tính tổng doanh thu từ các đơn hàng có `Status = "Success"` và `!IsDeleted`: `_context.Orders.Where(o => o.Status == "Success" && !o.IsDeleted).SumAsync(o => o.Total)`. | `DashboardController.GetDashboardStatistics()` (dòng 170-172) |
| **Total Orders** | Đếm số đơn hàng có `Status = "Success"` và `!IsDeleted`. | `DashboardController.GetDashboardStatistics()` (dòng 174-176) |
| **Total Customers** | Đếm số user có role `Customer` và `!IsDeleted`: Query `UserRoles` join `Users` với `RoleId = customerRole.Id`. | `DashboardController.GetDashboardStatistics()` (dòng 193-204) |
| **Total Products** | Đếm số sản phẩm `!IsDeleted`. | `DashboardController.GetDashboardStatistics()` (dòng 208-210) |
| **Monthly Revenue** | Với mỗi tháng (1-12) trong năm hiện tại, tính tổng doanh thu: `_context.Orders.Where(o => o.Status == "Success" && !o.IsDeleted && o.OrderDate.Year == currentYear && o.OrderDate.Month == month).SumAsync(o => o.Total)`. | `DashboardController.GetMonthlyRevenueData()` (dòng 215-234) |
| **Recent Orders** | Lấy 5 đơn hàng mới nhất: `.OrderByDescending(o => o.OrderDate).Take(5)`. Include `OrderDetails` và `Product` để hiển thị tên sản phẩm. | `DashboardController.GetRecentOrders()` (dòng 134-155) |
| **Recent Users** | Lấy 5 user Customer mới nhất: Query `UserRoles` join `Users` với `RoleId = customerRole.Id`, sắp xếp theo `CreatedAt` giảm dần, lấy 5. | `DashboardController.GetRecentUsersData()` (dòng 236-264) |

**Ghi chú cho người mới**:

- **Caching** giúp giảm tải database khi nhiều admin cùng xem dashboard. TTL (Time To Live) ngắn (2-5 phút) để đảm bảo dữ liệu không quá cũ.
- **Monthly Revenue** cache lâu hơn (1 giờ) vì dữ liệu ít thay đổi (chỉ thay đổi khi có đơn hàng mới trong tháng hiện tại).

#### 4.3.2. API Endpoints cho AJAX

Dashboard có các API endpoint để refresh dữ liệu mà không cần reload trang:

| Endpoint | Method | Mục đích | File/Hàm |
|----------|--------|----------|----------|
| `/admin/dashboard/getdashboarddata` | GET | Lấy toàn bộ dữ liệu dashboard (stats + recent orders + chart data) | `DashboardController.GetDashboardData()` (dòng 84-107) |
| `/admin/dashboard/refreshstatistics` | POST | Refresh chỉ phần statistics (tổng doanh thu, số đơn, số khách, số sản phẩm) | `DashboardController.RefreshStatistics()` (dòng 111-132) |
| `/admin/dashboard/getwaitingorders` | GET | Lấy danh sách đơn hàng đang chờ (`Status = "Pending"`) | `DashboardController.GetWaitingOrders()` (dòng 268-303) |
| `/admin/dashboard/getrecentusers` | GET | Lấy danh sách user Customer mới nhất | `DashboardController.GetRecentUsers()` (dòng 307-343) |
| `/admin/dashboard/getrevenuechartdata` | GET | Lấy dữ liệu biểu đồ doanh thu theo tháng | `DashboardController.GetRevenueChartData()` (dòng 347-368) |

**Mục đích**: Cho phép view JavaScript gọi AJAX để cập nhật dữ liệu real-time mà không cần reload trang.

---

### 4.4. Flow tổng quan khi admin quản lý đơn hàng

1. **Admin đăng nhập** → truy cập `/admin/orders`.
2. **Xem danh sách** → `OrdersController.Index()` query DB với filter, render bảng.
3. **Xem chi tiết**:
   - Click "Xem chi tiết" → `Details(id)` → hiển thị thông tin đơn + OrderDetails + Payments.
4. **Cập nhật trạng thái**:
   - Click nút "Xác nhận" → `Confirm(id)` → cập nhật `Status = "Confirmed"`, `Payment.Status = "Success"`, ghi `OrderStatusHistory`.
   - Click nút "Đang xử lý" → `Processing(id)` → cập nhật `Status = "Processing"`, ghi `OrderStatusHistory`.
   - Click nút "Đã giao vận" → `Shipped(id)` → cập nhật `Status = "Shipped"`, ghi `OrderStatusHistory`.
   - Click nút "Đã giao hàng" → `Delivered(id)` → cập nhật `Status = "Delivered"`, `Payment.Status = "Success"` (nếu COD), ghi `OrderStatusHistory`.
   - Click nút "Hoàn trả" → `Returned(id)` → cập nhật `Status = "Returned"`, ghi `OrderStatusHistory`.
   - Click nút "Hoàn tiền" → `Refunded(id)` → cập nhật `Status = "Refunded"`, `Payment.Status = "Refunded"`, ghi `OrderStatusHistory`.
   - Click nút "Hủy" → `Cancel(id)` → cập nhật `Status = "Cancelled"`, `Payment.Status = "Pending"`, ghi `OrderStatusHistory`.
5. **Xem lịch sử**:
   - Truy cập `/admin/orders/history` → `History()` → hiển thị bảng `OrderStatusHistories` với filter.
6. **Xóa đơn** (soft delete):
   - Click "Xóa" → `Delete(id)` → `order.IsDeleted = true`.

---

### 4.5. Gợi ý trình bày khi nói về business logic

- **Liên kết Controller → Service → View**: Luôn nêu rõ action nào xử lý request, service nào thực hiện nghiệp vụ (validate coupon, tính discount), view nào render UI.
- **Giải thích vòng đời đơn hàng**: Tại sao cần validation trạng thái? (tránh chuyển trạng thái không hợp lệ, đảm bảo luồng nghiệp vụ đúng).
- **Giải thích OrderStatusHistory**: Tại sao cần ghi lại lịch sử? (audit, theo dõi ai thay đổi, khi nào thay đổi, phục vụ giải quyết tranh chấp).
- **Giải thích Payment sync**: Tại sao cần cập nhật Payment khi thay đổi trạng thái đơn? (đảm bảo đồng bộ, tránh lệch dữ liệu).
- **Giải thích Caching**: Tại sao cache dashboard? (giảm tải DB, tăng tốc độ phản hồi). TTL ngắn để đảm bảo dữ liệu không quá cũ.
- **Reference code**:

```
Areas/Admin/Controllers/OrdersController.cs
Areas/Admin/Controllers/CouponController.cs
Areas/Admin/Controllers/DashboardController.cs
Areas/Admin/Views/Orders/Index.cshtml
Areas/Admin/Views/Orders/Details.cshtml
Areas/Admin/Views/Orders/History.cshtml
Areas/Admin/Views/Coupon/Index.cshtml
Areas/Admin/Views/Coupon/Create.cshtml
Areas/Admin/Views/Coupon/Edit.cshtml
Areas/Admin/Views/Dashboard/Index.cshtml
Services/Implementations/CouponService.cs
Services/Interfaces/ICouponService.cs
Services/Caching/ICacheService.cs
Models/Entities/Order.cs
Models/Entities/OrderDetail.cs
Models/Entities/Payment.cs
Models/Entities/OrderStatusHistory.cs
Models/Entities/Coupon.cs
Models/Entities/CouponUsage.cs
```

- **Service/Helper liên quan**:
  - `ICouponService`: Validate và áp dụng mã giảm giá, tính discount.
  - `ICacheService`: Cache dữ liệu dashboard để tối ưu hiệu suất.
  - `ApplicationDbContext`: Query database với Entity Framework Core.

Nhờ vậy người nghe sẽ hiểu được không chỉ giao diện mà còn biết chính xác nguồn dữ liệu, service xử lý, và hàm xử lý đằng sau mỗi chức năng quản trị đơn hàng, mã giảm giá và thống kê.

---

### 4.6. Troubleshooting & Best Practices

#### 4.6.1. Các lỗi thường gặp và cách xử lý

**Lỗi 1: "Không thể chuyển trạng thái đơn hàng"**

**Nguyên nhân:**
- Trạng thái hiện tại không hợp lệ để chuyển sang trạng thái mới
- Ví dụ: Cố gắng chuyển từ `Delivered` → `Confirmed`

**Cách xử lý:**
1. Kiểm tra validation trong action:
```csharp
if (oldStatus != "Pending" && oldStatus != "Success")
{
    return Json(new { success = false, message = "..." });
}
```
2. Xem lịch sử đơn hàng để biết trạng thái hiện tại
3. Chuyển đúng theo luồng: Pending → Confirmed → Processing → Shipped → Delivered

**Lỗi 2: "Payment status không đồng bộ với Order status"**

**Nguyên nhân:**
- Quên cập nhật Payment khi thay đổi Order status
- Logic cập nhật Payment không đúng

**Cách xử lý:**
1. Đảm bảo mỗi action cập nhật Order status cũng cập nhật Payment:
```csharp
// Khi Delivered (COD)
if (payment.PaymentMethod == "COD" && payment.Status == "Pending")
{
    payment.Status = "Success";
    payment.PaymentDate = DateTime.Now;
}
```
2. Kiểm tra đồng bộ bằng query:
```sql
SELECT o.Id, o.Status, p.Status as PaymentStatus
FROM Orders o
LEFT JOIN Payments p ON o.Id = p.OrderId
WHERE o.Status = 'Delivered' AND p.Status != 'Success'
```

**Lỗi 3: "Cache dashboard không được invalidate"**

**Nguyên nhân:**
- Quên gọi `_cacheInvalidation.InvalidateDashboardCache()` sau khi thay đổi dữ liệu
- Cache key không đúng

**Cách xử lý:**
1. Đảm bảo invalidate cache sau mỗi thay đổi quan trọng:
```csharp
await _context.SaveChangesAsync();
_cacheInvalidation.InvalidateDashboardCache();  // Không được quên!
```
2. Kiểm tra cache key trong `CacheKeys.cs`
3. Clear toàn bộ cache nếu cần: `_cacheService.Clear()`

**Lỗi 4: "OrderStatusHistory không được ghi"**

**Nguyên nhân:**
- Quên gọi `TrackStatusHistory()` sau khi thay đổi trạng thái
- Lỗi khi lưu (exception không được catch)

**Cách xử lý:**
1. Đảm bảo luôn gọi `TrackStatusHistory()`:
```csharp
await TrackStatusHistory(order, oldStatus, newStatus, note);
await _context.SaveChangesAsync();
```
2. Kiểm tra log để xem có exception không
3. Verify trong database: `SELECT * FROM OrderStatusHistories WHERE OrderId = {id}`

#### 4.6.2. Best Practices

**1. Luôn validate trạng thái trước khi chuyển**

❌ **Sai:**
```csharp
order.Status = "Confirmed";  // Không kiểm tra trạng thái hiện tại!
await _context.SaveChangesAsync();
```

✅ **Đúng:**
```csharp
if (order.Status != "Pending" && order.Status != "Success")
{
    return Json(new { success = false, message = "..." });
}
order.Status = "Confirmed";
await _context.SaveChangesAsync();
```

**2. Luôn ghi OrderStatusHistory**

❌ **Sai:**
```csharp
order.Status = "Confirmed";
await _context.SaveChangesAsync();
// Quên ghi lịch sử!
```

✅ **Đúng:**
```csharp
var oldStatus = order.Status;
order.Status = "Confirmed";
await TrackStatusHistory(order, oldStatus, "Confirmed", "Đơn hàng đã được xác nhận");
await _context.SaveChangesAsync();
```

**3. Đồng bộ Payment status với Order status**

❌ **Sai:**
```csharp
order.Status = "Delivered";
await _context.SaveChangesAsync();
// Quên cập nhật Payment!
```

✅ **Đúng:**
```csharp
order.Status = "Delivered";
if (payment.PaymentMethod == "COD" && payment.Status == "Pending")
{
    payment.Status = "Success";
    payment.PaymentDate = DateTime.Now;
}
await _context.SaveChangesAsync();
```

**4. Dùng AsNoTracking() cho danh sách**

❌ **Sai:**
```csharp
var orders = await _context.Orders
    .Where(o => !o.IsDeleted)
    .ToListAsync();  // Track tất cả entities (chậm!)
```

✅ **Đúng:**
```csharp
var orders = await _context.Orders
    .AsNoTracking()  // Không track (nhanh hơn)
    .Where(o => !o.IsDeleted)
    .ToListAsync();
```

**5. Cache dữ liệu dashboard với TTL hợp lý**

❌ **Sai:**
```csharp
// Cache quá lâu (1 ngày) → dữ liệu cũ
var stats = _cache.GetOrCreate("dashboard_stats", () => GetStats(), TimeSpan.FromDays(1));
```

✅ **Đúng:**
```csharp
// Cache ngắn (5 phút) → dữ liệu tương đối mới
var stats = _cache.GetOrCreate(CacheKeys.DashboardStats, () => GetStats(), TimeSpan.FromMinutes(5));
```

**6. Validate coupon trước khi áp dụng**

❌ **Sai:**
```csharp
var coupon = await _context.Coupons.FirstOrDefaultAsync(c => c.Code == code);
// Không validate thời hạn, usage limit!
order.DiscountAmount = coupon.DiscountValue;
```

✅ **Đúng:**
```csharp
var validationResult = await _couponService.ValidateCouponAsync(code, userId, orderTotal);
if (!validationResult.IsValid)
{
    return Json(new { success = false, message = validationResult.ErrorMessage });
}
var discount = _couponService.ApplyCouponToOrder(coupon, orderTotal);
```

#### 4.6.3. Performance Tips

**1. Sử dụng Include() để tránh N+1 Problem**

❌ **Sai:**
```csharp
var orders = await _context.Orders.ToListAsync();
foreach (var order in orders)
{
    var user = await _context.Users.FindAsync(order.UserId);  // Query riêng!
}
// 100 đơn hàng = 101 queries (1 + 100)
```

✅ **Đúng:**
```csharp
var orders = await _context.Orders
    .Include(o => o.User)  // Load trong 1 query
    .ToListAsync();
// Chỉ 1 query với JOIN
```

**2. Index database cho các cột thường query**

Đảm bảo có index cho:
- `Orders.Status`
- `Orders.OrderDate`
- `Orders.OrderNumber`
- `Orders.CustomerEmail`
- `Coupons.Code`
- `Coupons.IsActive`

**3. Pagination cho danh sách lớn**

Luôn dùng pagination, không load tất cả records:
```csharp
var orders = await query
    .Skip((page - 1) * pageSize)
    .Take(pageSize)
    .ToListAsync();
```

**4. Cache dữ liệu ít thay đổi**

- Dashboard stats (5 phút)
- Monthly revenue (1 giờ)
- Recent orders (2 phút)

#### 4.6.4. Security Best Practices

**1. Luôn validate CSRF token**

```csharp
[HttpPost]
[ValidateAntiForgeryToken]  // Không được quên!
public async Task<IActionResult> Confirm(int id)
```

**2. Kiểm tra quyền truy cập**

```csharp
[Authorize(Roles = "Admin,Staff")]  // Ở controller level
```

**3. Validate input từ user**

```csharp
if (id <= 0)
{
    return Json(new { success = false, message = "ID không hợp lệ" });
}
```

**4. Log các thao tác quan trọng**

```csharp
_logger.LogInformation("Admin {UserId} đã xác nhận đơn hàng {OrderId}", 
    User.GetUserId(), order.Id);
```

---

### 4.7. Tóm tắt nhanh

**Các controller chính:**
- `OrdersController` - Quản lý đơn hàng, vòng đời trạng thái
- `CouponController` - Quản lý mã giảm giá
- `DashboardController` - Thống kê và metrics

**Các service quan trọng:**
- `ICouponService` - Validate và áp dụng mã giảm giá
- `ICacheService` - Cache dữ liệu dashboard
- `ApplicationDbContext` - Truy cập database

**Các khái niệm cần nhớ:**
- **Vòng đời đơn hàng:** Pending → Confirmed → Processing → Shipped → Delivered
- **Snapshot Data:** OrderDetail lưu thông tin sản phẩm tại thời điểm đặt hàng
- **OrderStatusHistory:** Ghi lại mọi thay đổi trạng thái
- **Payment Sync:** Payment status phải đồng bộ với Order status
- **Caching:** Cache dashboard với TTL ngắn (2-5 phút)

**Luồng chung khi cập nhật trạng thái:**
1. Load đơn hàng với related data
2. Validate trạng thái hiện tại
3. Cập nhật Order status
4. Cập nhật Payment status (nếu cần)
5. Ghi OrderStatusHistory
6. SaveChangesAsync()
7. Log
8. Trả về kết quả
