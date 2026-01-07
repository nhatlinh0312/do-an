## 2. Giỏ hàng & Checkout

### Mục tiêu tài liệu

Tài liệu này dành cho **developer mới tham gia dự án** hoặc **người cần hiểu sâu về business logic** của module giỏ hàng và checkout. Sau khi đọc, bạn sẽ hiểu rõ:

1. **Giỏ hàng:** Cách hoạt động với khách vãng lai (session) và người dùng đăng nhập (user)
2. **Mã giảm giá:** Cách validate và áp dụng coupon trong giỏ hàng và checkout
3. **Checkout:** Quy trình từ form checkout → đặt hàng → thanh toán COD/VNPAY → Order Success
4. **Code cụ thể:** Controller/service/hàm nào xử lý từng bước

### Cấu trúc tài liệu

- **2.1 - Giỏ hàng:** Quản lý cart items, session, merge cart
- **2.2 - Áp mã giảm giá:** Validate và áp dụng coupon
- **2.3 - Checkout:** Form thanh toán, tính toán giá
- **2.4 - Đặt hàng:** PlaceOrder với transaction, tạo Order/OrderDetails/Payment
- **2.5 - Thanh toán VNPAY:** Tạo URL, callback, IPN
- **2.6 - Order Success:** Trang xác nhận đơn hàng
- **2.7 - Flow tổng quan:** Sơ đồ quy trình hoàn chỉnh
- **2.8 - Troubleshooting & Best Practices:** Các lỗi thường gặp và cách xử lý

### Khái niệm cơ bản cần biết

**1. Session vs User Cart:**
- **Session Cart:** Khách chưa đăng nhập → lưu trong database với `SessionId` (từ session cookie, quản lý qua `CartService.GetOrCreateCartSessionId()`).
- **User Cart:** Người đã đăng nhập → lưu với `UserId`.
- **Merge Cart:** Khi user đăng nhập, `CartService.MergeCartAsync(userId)` sẽ:
  - Nếu user **chưa có** cart nào trong DB → chuyển cart theo `SessionId` sang `UserId` (có kiểm tra lại tồn kho, trạng thái sản phẩm, giá mới nhất).
  - Nếu user **đã có** cart trong DB → **KHÔNG gộp thêm** sản phẩm từ session guest; toàn bộ cart guest sẽ bị xóa để tránh làm rối/nhồi thêm sản phẩm cũ không mong muốn.

**2. Snapshot Data:**
- `CartItem.UnitPrice` lưu giá tại thời điểm thêm vào giỏ
- `OrderDetail` lưu thông tin sản phẩm tại thời điểm đặt hàng
- **Tại sao?** Nếu sản phẩm đổi giá sau đó, giỏ hàng và đơn hàng cũ vẫn giữ nguyên giá

**3. Concurrency Control:**
- Dùng `SemaphoreSlim` để lock theo product khi cập nhật cart
- **Mục đích:** Tránh race condition khi nhiều request cùng lúc cập nhật cart item

**4. Transaction:**
- `PlaceOrder` dùng transaction để đảm bảo atomicity
- Nếu bất kỳ bước nào lỗi → rollback, không tạo order dở dang

**5. COD vs VNPAY:**
- **COD:** Trừ stock và xóa cart ngay khi đặt hàng
- **VNPAY:** Chỉ trừ stock và xóa cart sau khi thanh toán thành công

> **Gợi ý:** Mở song song `CartItemsController`, `CheckoutController`, `VnpayController`, và các view tương ứng khi đọc tài liệu để dễ hình dung và theo dõi code thực tế.

---

### 2.1. Giỏ hàng (`Areas/Customer/Controllers/CartItemsController.cs`)

#### 2.1.0. Tổng quan

**Controller:** `Areas/Customer/Controllers/CartItemsController.cs`

**Dependencies (được inject qua constructor):**
- `ApplicationDbContext _context` - Truy cập database
- `ICartService _cartService` - Quản lý session, merge cart, selected items
- `ICouponService _couponService` - Validate và áp dụng coupon
- `ILogger<CartItemsController> _logger` - Ghi log

**View chính:** `Areas/Customer/Views/CartItems/Index.cshtml`

**URL:** `/customer/cartitems` hoặc `/cartitems` (tùy routing)

#### 2.1.1. Luồng xử lý khi mở trang giỏ hàng (`Index`) - Chi tiết

**Bước 1: Người dùng truy cập trang giỏ hàng**

- User có thể đã đăng nhập hoặc chưa đăng nhập (khách vãng lai)
- URL: `/customer/cartitems`

**Bước 2: Lấy userId và sessionId**

```csharp
public async Task<IActionResult> Index()
{
    var userId = User?.FindFirst(ClaimTypes.NameIdentifier)?.Value;  // null nếu chưa đăng nhập
    var sessionId = _cartService.GetOrCreateCartSessionId();  // Luôn có sessionId (từ cookie hoặc tạo mới)
    
    // ...
}
```

**Giải thích `GetOrCreateCartSessionId()`:**
- Kiểm tra cookie `CartSessionId` trong session
- Nếu có → trả về sessionId đó
- Nếu không → tạo GUID mới, lưu vào cookie, trả về

**Bước 3: Merge cart nếu user đã đăng nhập**

```csharp
if (!string.IsNullOrEmpty(userId))
{
    await _cartService.MergeCartAsync(userId);
}
```

**Giải thích `MergeCartAsync()` – bản hiện tại trong `CartService`:**

- Lấy `sessionId` hiện tại từ session (nếu không có thì bỏ qua).
- Lấy toàn bộ cart item guest: `SessionId = sessionId`, `UserId = null`, `!IsDeleted`.
- Lấy toàn bộ cart item của user: `UserId = userId`, `!IsDeleted`.
- Nếu user **đã có cart**:
  - Không cộng dồn số lượng nữa.
  - Xóa toàn bộ cart item theo `SessionId` (guest cart) và **giữ nguyên** cart hiện tại của user.
- Nếu user **chưa có cart**:
  - Với mỗi session item:
    - Bỏ những sản phẩm hết hàng, inactive, đã xóa, hoặc có `latestPrice <= 0`.
    - Nếu user cart đã có cùng `ProductId` (trường hợp hiếm do race): cộng số lượng, giới hạn theo `Stock`, snapshot lại `UnitPrice` theo `DiscountPrice ?? Price`.
    - Nếu chưa có: gán `UserId = userId`, `SessionId = null`, clamp `Quantity` trong khoảng `[1, Stock]`, cập nhật `UnitPrice` mới nhất.
  - `SaveChangesAsync()` và log `"Merged guest cart {SessionId} into user cart {UserId}"`.

**Bước 4: Query cart items**

```csharp
IQueryable<CartItem> cartItemsQuery;

if (!string.IsNullOrEmpty(userId))
{
    // User đã đăng nhập → lấy cart của user
    cartItemsQuery = _context.CartItems
        .Where(c => c.UserId == userId && !c.IsDeleted);
}
else
{
    // Chưa đăng nhập → lấy cart từ session
    cartItemsQuery = _context.CartItems
        .Where(c => c.SessionId == sessionId && !c.IsDeleted);
}

var cartItems = await cartItemsQuery
    .Include(c => c.Product)
        .ThenInclude(p => p.Images.Where(img => !img.IsDeleted && img.IsPrimary))
    .OrderBy(c => c.AddedAt)
    .ToListAsync();
```

**Tại sao cần Include Product và Images?**
- Cần hiển thị tên sản phẩm, ảnh, slug trong view
- Nếu không Include → N+1 problem (query riêng cho mỗi cart item)

**Bước 5: Validate và điều chỉnh cart items**

```csharp
var alerts = new List<string>();
var itemStatuses = new Dictionary<int, CartItemStatus>();
var itemsChanged = false;

foreach (var cartItem in cartItems.ToList())
{
    var product = cartItem.Product;
    var status = new CartItemStatus();

    // 1. Sản phẩm không còn kinh doanh → xoá khỏi giỏ
    if (product == null || product.IsDeleted || !product.IsActive)
    {
        _context.CartItems.Remove(cartItem);
        cartItems.Remove(cartItem);
        alerts.Add($"Sản phẩm \"{product?.Name ?? $"#{cartItem.ProductId}"}\" không còn kinh doanh nên đã bị gỡ khỏi giỏ hàng.");
        itemsChanged = true;
        continue;
    }

    // 2. Hết hàng → xoá khỏi giỏ
    if (product.Stock <= 0)
    {
        _context.CartItems.Remove(cartItem);
        cartItems.Remove(cartItem);
        alerts.Add($"\"{product.Name}\" đã hết hàng và được xoá khỏi giỏ hàng của bạn.");
        itemsChanged = true;
        continue;
    }

    // 3. Giá thay đổi → cập nhật UnitPrice và đánh dấu PriceAdjusted cho ViewModel
    var latestUnitPrice = product.DiscountPrice ?? product.Price;
    if (latestUnitPrice > 0 && cartItem.UnitPrice != latestUnitPrice)
    {
        status.PriceAdjusted = true;
        status.OriginalUnitPrice = cartItem.UnitPrice;
        status.WarningMessage = "Giá sản phẩm đã thay đổi, hệ thống đã tự cập nhật.";
        cartItem.UnitPrice = latestUnitPrice;
        cartItem.UpdatedAt = DateTime.Now;
        itemsChanged = true;
    }

    // 4. Số lượng > tồn kho → giảm về Stock và đánh dấu StockAdjusted cho ViewModel
    if (cartItem.Quantity > product.Stock)
    {
        status.StockAdjusted = true;
        status.WarningMessage = $"Số lượng đã được điều chỉnh xuống {product.Stock} do tồn kho thay đổi.";
        cartItem.Quantity = product.Stock;
        cartItem.UpdatedAt = DateTime.Now;
        itemsChanged = true;
    }

    if (status.PriceAdjusted || status.StockAdjusted)
    {
        itemStatuses[cartItem.Id] = status;
    }
}

if (itemsChanged)
{
    await _context.SaveChangesAsync();
}
```

**Bước 6: Tính tổng tiền**

```csharp
var totalQuantity = cartItems.Sum(c => c.Quantity);
var subTotal = CartCalculationHelper.CalculateTotalPrice(cartItems);
```

**Bước 7: Validate coupon (nếu đã áp dụng)**

```csharp
var appliedCouponCode = _cartService.GetAppliedCouponCode();
CouponViewModel appliedCoupon = null;
decimal discountAmount = 0;

if (!string.IsNullOrEmpty(appliedCouponCode))
{
    // Validate lại coupon (có thể đã hết hạn hoặc không đủ điều kiện)
    var validationResult = await _couponService.ValidateCouponAsync(
        appliedCouponCode, 
        userId, 
        subTotal
    );
    
    if (validationResult.IsValid)
    {
        appliedCoupon = new CouponViewModel
        {
            Code = validationResult.Coupon.Code,
            Name = validationResult.Coupon.Name,
            DiscountAmount = validationResult.DiscountAmount
        };
        discountAmount = validationResult.DiscountAmount;
    }
    else
    {
        // Coupon không hợp lệ → xóa khỏi session
        _cartService.ClearAppliedCouponCode();
        warnings.Add(validationResult.ErrorMessage);
    }
}
```

**Bước 8: Tính tổng cuối cùng**

```csharp
var grandTotal = CartCalculationHelper.CalculateOrderTotal(
    subTotal, 
    shippingFee: 0,  // Hiện tại chưa có phí vận chuyển
    discountAmount
);
```

**Bước 9: Tạo ViewModel và trả về View**

```csharp
var viewModel = new CartViewModel
{
    Items = cartItems.Select(c => new CartItemViewModel
    {
        Id = c.Id,
        ProductId = c.ProductId,
        ProductName = c.Product.Name,
        ProductSlug = c.Product.Slug,
        ProductImageUrl = c.Product.Images.FirstOrDefault()?.ImageUrl,
        Quantity = c.Quantity,
        UnitPrice = c.UnitPrice,
        SubTotal = c.Quantity * c.UnitPrice,
        PriceAdjusted = c.PriceAdjusted,
        StockAdjusted = c.StockAdjusted
    }).ToList(),
    TotalQuantity = totalQuantity,
    SubTotal = subTotal,
    DiscountAmount = discountAmount,
    GrandTotal = grandTotal,
    AppliedCoupon = appliedCoupon
};

if (warnings.Any())
{
    ViewBag.Warnings = warnings;  // Hiển thị warnings trong view
}

return View(viewModel);
```

#### 2.1.2. Cấu trúc dữ liệu & service

| Thành phần | Business logic | File/Hàm |
|------------|----------------|----------|
| `CartItem` entity | Lưu `UserId`, `SessionId`, `ProductId`, `Quantity`, `UnitPrice`, `AddedAt`, `IsDeleted`. | `Models/Entities/CartItem.cs` |
| `CartViewModel` | `Items` (list `CartItemViewModel`), `TotalQuantity`, `TotalPrice`, `DiscountAmount`, `AppliedCoupon`. | `ViewModels/CartViewModel.cs` |
| `ICartService` | Quản lý session giỏ hàng (`GetOrCreateCartSessionId`, `SetSelectedCartItems`, `GetSelectedCartItems`, `MergeCartAsync`). | `Services/Interfaces/ICartService.cs` |
| `ICouponService` | Validate coupon, tính discount, ghi nhận usage (khi Order thành công). | `Services/Implementations/CouponService.cs` |
| `CartCalculationHelper` | Hàm tiện ích: `CalculateTotalPrice`, `CalculateTotalQuantity`, `CalculateItemSubTotal`, `CalculateOrderTotal`. | `Helpers/CartCalculationHelper.cs` |

#### 2.1.3. Các thao tác AJAX chính

##### 2.1.3.1. Thêm sản phẩm vào giỏ (`AddToCart`)

**Action:** `Task<IActionResult> AddToCart(int productId, int quantity)`

**Route:** POST `/customer/cartitems/addtocart`

**Mục đích:** Thêm sản phẩm vào giỏ hàng (hoặc tăng số lượng nếu đã có)

**Luồng xử lý chi tiết:**

**Bước 1: Lấy thông tin user và session**

```csharp
var userId = User?.FindFirst(ClaimTypes.NameIdentifier)?.Value;
var sessionId = _cartService.GetOrCreateCartSessionId();
```

**Bước 2: Load sản phẩm và kiểm tra tồn kho**

```csharp
var product = await _context.Products
    .FirstOrDefaultAsync(p => p.Id == productId && !p.IsDeleted && p.IsActive);

if (product == null)
{
    return Json(new { success = false, message = "Sản phẩm không tồn tại hoặc đã ngừng bán" });
}

if (product.Stock <= 0)
{
    return Json(new { success = false, message = "Sản phẩm đã hết hàng" });
}

if (quantity > product.Stock)
{
    return Json(new { 
        success = false, 
        message = $"Số lượng vượt quá tồn kho. Hiện còn {product.Stock} sản phẩm" 
    });
}
```

**Bước 3: Concurrency Control - Lock theo product**

```csharp
// Lấy hoặc tạo lock cho product này
var productLock = _productLocks.GetOrAdd(productId, _ => new SemaphoreSlim(1, 1));

await productLock.WaitAsync();  // Chờ đến khi có thể vào critical section

try
{
    // Critical section: Chỉ 1 request được xử lý cùng lúc cho product này
    // ...
}
finally
{
    productLock.Release();  // Giải phóng lock
}
```

**Tại sao cần lock?**
- Nhiều user cùng thêm sản phẩm vào giỏ → có thể race condition
- Ví dụ: Stock = 5, User A thêm 3, User B thêm 3 → cả 2 đều thành công nhưng tổng = 6 > 5
- Lock đảm bảo chỉ 1 request xử lý tại một thời điểm

**Bước 4: Kiểm tra cart item đã tồn tại chưa**

```csharp
CartItem existingItem = null;

if (!string.IsNullOrEmpty(userId))
{
    existingItem = await _context.CartItems
        .FirstOrDefaultAsync(c => 
            c.UserId == userId && 
            c.ProductId == productId && 
            !c.IsDeleted);
}
else
{
    existingItem = await _context.CartItems
        .FirstOrDefaultAsync(c => 
            c.SessionId == sessionId && 
            c.ProductId == productId && 
            !c.IsDeleted);
}
```

**Bước 5: Cập nhật hoặc tạo mới cart item**

```csharp
if (existingItem != null)
{
    // Đã có trong giỏ → tăng số lượng
    var newQuantity = existingItem.Quantity + quantity;
    
    // Kiểm tra lại tồn kho (có thể đã thay đổi)
    if (newQuantity > product.Stock)
    {
        existingItem.Quantity = product.Stock;  // Giới hạn bằng tồn kho
        await _context.SaveChangesAsync();
        return Json(new { 
            success = true, 
            message = $"Đã cập nhật số lượng. Tối đa {product.Stock} sản phẩm",
            warning = true
        });
    }
    
    existingItem.Quantity = newQuantity;
    existingItem.UpdatedAt = DateTime.Now;
}
else
{
    // Chưa có trong giỏ → tạo mới
    var unitPrice = product.DiscountPrice > 0 ? product.DiscountPrice : product.Price;
    
    var newItem = new CartItem
    {
        UserId = string.IsNullOrEmpty(userId) ? null : userId,
        SessionId = string.IsNullOrEmpty(userId) ? sessionId : null,
        ProductId = productId,
        Quantity = quantity,
        UnitPrice = unitPrice,  // Snapshot giá tại thời điểm thêm
        AddedAt = DateTime.Now
    };
    
    _context.CartItems.Add(newItem);
}

await _context.SaveChangesAsync();
```

**Bước 6: Tính lại tổng tiền và trả về JSON**

```csharp
var cartItems = await GetCartItemsAsync(userId, sessionId);
var totals = await CalculateCartTotalsAsync(cartItems, userId);

return Json(new { 
    success = true, 
    message = existingItem != null ? "Đã cập nhật số lượng" : "Đã thêm vào giỏ hàng",
    cartCount = totals.TotalQuantity,
    subTotal = totals.SubTotal,
    grandTotal = totals.GrandTotal,
    appliedCoupon = totals.AppliedCoupon
});
```

##### 2.1.3.2. Cập nhật số lượng (`UpdateQuantity`)

**Action:** `Task<IActionResult> UpdateQuantity(int cartItemId, int quantity)`

**Route:** POST `/customer/cartitems/updatequantity`

**Luồng xử lý:**

1. Load cart item và product
2. Lock theo product (concurrency control)
3. Validate số lượng (>= 1, <= stock)
4. Cập nhật `cartItem.Quantity`
5. Tính lại totals
6. Trả về JSON với totals mới

**Lưu ý:** Tự động điều chỉnh nếu `quantity > stock` (giảm về stock)

##### 2.1.3.3. Xóa item (`RemoveItem`)

**Action:** `Task<IActionResult> RemoveItem(int cartItemId)`

**Route:** POST `/customer/cartitems/removeitem`

**Luồng xử lý:**

```csharp
var cartItem = await _context.CartItems
    .FirstOrDefaultAsync(c => c.Id == cartItemId && !c.IsDeleted);

if (cartItem == null)
{
    return Json(new { success = false, message = "Item không tồn tại" });
}

// Xoá hẳn cart item khỏi DB
_context.CartItems.Remove(cartItem);
await _context.SaveChangesAsync();

// Tính lại totals sau khi xoá
var totals = await CalculateCartTotalsAsync(userId, sessionId);

return Json(new { 
    success = true,
    message = "Đã xóa sản phẩm khỏi giỏ hàng", 
    totalQuantity = totals.TotalQuantity,
    totalPrice = totals.TotalPrice,
    discountAmount = totals.DiscountAmount,
    grandTotal = totals.GrandTotal
});
```

##### 2.1.3.4. Lưu lựa chọn để checkout (`SaveSelection`)

**Action:** `Task<IActionResult> SaveSelection(List<int> ids)`

**Route:** POST `/customer/cartitems/saveselection`

**Mục đích:** Lưu danh sách cart item IDs được chọn để thanh toán

**Luồng xử lý:**

```csharp
// Lưu vào session
_cartService.SetSelectedCartItems(ids);

return Json(new { 
    success = true, 
    redirectUrl = "/customer/checkout" 
});
```

**Giải thích:**
- User có thể chọn một số sản phẩm trong giỏ để thanh toán
- Selected IDs được lưu trong session
- Khi vào checkout, chỉ hiển thị các sản phẩm đã chọn

#### 2.1.4. Các điểm kỹ thuật cần chú ý

- **Lock theo product**: `_productLocks` (ConcurrentDictionary<ProductId, SemaphoreSlim>) để tránh race condition khi nhiều request cập nhật cùng product -> đảm bảo lượng tồn kho và giá đồng bộ.
- **Session vs User**: Khách chưa login dùng `SessionId` (cookie). Khi login, `MergeCartAsync` gộp session cart vào user cart, tránh mất item.
- **Warnings**: Khi giá/số lượng bị điều chỉnh, server gửi `WarningMessage` để UI hiển thị alert cho người dùng.
- **Coupon per session**: Mã giảm giá được lưu trong `_cartService` (session cookie) để áp dụng xuyên suốt giữa giỏ và checkout.

---

### 2.2. Áp mã giảm giá (Giỏ hàng & Checkout)

#### 2.2.1. Luồng áp mã trong giỏ hàng

1. Người dùng nhập code vào input → JS gọi AJAX POST `/customer/cartitems/applycoupon` (kèm `__RequestVerificationToken`).
2. Controller:
   - Lấy `userId`, `sessionId`.
   - Lấy cart items hiện tại, tính `totalPrice`.
   - Gọi `_couponService.ValidateCouponAsync(code, userId, totalPrice)`.
   - Nếu valid:
     - `_cartService.SetAppliedCouponCode(couponCode)`.
     - Gọi `CalculateCartTotalsAsync` để tính `DiscountAmount`, `GrandTotal`.
     - Trả về JSON success + totals.
   - Nếu invalid:
     - Trả về JSON lỗi + totals hiện tại.
3. UI cập nhật summary (total, discount) và hiển thị tên coupon.

#### 2.2.2. Luồng áp mã trong Checkout

1. Trên trang checkout, input code → AJAX POST `/customer/checkout/applycoupon`.
2. Controller `CheckoutController.ApplyCoupon`:
   - Yêu cầu user đăng nhập (`[Authorize]`).
   - Lấy cart items (chỉ của user).
   - Tính `subTotal`.
   - Validate coupon như trên.
   - Nếu valid: `_cartService.SetAppliedCouponCode`, dùng `BuildCheckoutSummaryAsync` để tính `subTotal`, `discount`, `total`, `AppliedCoupon`.
   - Nếu invalid: clear coupon, trả JSON lỗi.

#### 2.2.3. `CouponService.ValidateCouponAsync`

| Điều kiện kiểm tra | Mô tả |
|--------------------|-------|
| `Code` tồn tại & `IsActive` | Truy vấn `Coupons` với `Code` normalize. |
| Thời gian hiệu lực | `StartDate <= now <= EndDate`. |
| `MinimumOrderAmount` | Nếu set, đơn hàng phải >= giá trị này. |
| `UsageLimit` | Nếu set, `UsedCount < UsageLimit`. |
| `UsageLimitPerUser` | Nếu set, số lần user đã dùng < limit. |
| Tính discount | `FixedAmount`: trừ trực tiếp. `Percentage`: `orderTotal * DiscountValue%`, giới hạn bởi `MaximumDiscountAmount`. |

Trả về `CouponValidationResult` (Success + DiscountAmount) hoặc Invalid (ErrorMessage).

---

### 2.3. Checkout (`Areas/Customer/Controllers/CheckoutController.cs`)

- **Controller**: `CheckoutController`
- **Authorization**: `[Authorize]` – bắt buộc đăng nhập.
- **Dependencies**: `ApplicationDbContext`, `ICartService`, `ICouponService`, `ICacheService`, `ILogger`
- **View**: `Areas/Customer/Views/Checkout/Index.cshtml`

#### 2.3.1. Hiển thị trang Checkout (`Index`)

1. Kiểm tra user đăng nhập; nếu không, redirect tới `/Identity/Account/Login`.
2. `await _cartService.MergeCartAsync(userId);`.
3. Lấy cart items của user + include `Product.Images`.
4. Lấy danh sách `SelectedCartItemIds` từ `_cartService.GetSelectedCartItems()` (được set ở bước giỏ hàng).
5. Nếu chưa chọn item nào → redirect về giỏ với thông báo.
6. Chỉ giữ lại các cart item có ID nằm trong lựa chọn.
7. Tạo `CheckoutViewModel`:
   - `CustomerName/Email/Phone` lấy từ user info.
   - `CartItems` map từ `CartItem`.
   - `SubTotal = CartCalculationHelper.CalculateTotalPriceFromViewModels`.
8. Nếu đã áp coupon → validate lại để set `Discount` + hiển thị `ViewBag.AppliedCouponName`.
9. `Total = CartCalculationHelper.CalculateOrderTotal(SubTotal, ShippingFee, Discount)`.
10. Render view.

#### 2.3.2. Áp mã & xóa mã trong checkout

| Action | Route | Mục đích |
|--------|-------|----------|
| `ApplyCoupon(string code)` | POST `/customer/checkout/applycoupon` | Áp mã khi đang ở trang checkout. |
| `RemoveCoupon()` | POST `/customer/checkout/removecoupon` | Xóa mã, tính lại summary. |

Kết quả trả về JSON (sử dụng `BuildCheckoutSummaryAsync` để đồng bộ UI).

---

### 2.4. Đặt hàng (`CheckoutController.PlaceOrder`)

#### 2.4.0. Tổng quan

**Action:** `Task<IActionResult> PlaceOrder(CheckoutViewModel model)`

**Route:** POST `/customer/checkout/placeorder`

**Authorization:** `[Authorize]` - Bắt buộc đăng nhập

**Mục đích:** Xử lý đặt hàng, tạo Order, OrderDetails, Payment với transaction để đảm bảo tính toàn vẹn dữ liệu

#### 2.4.1. Luồng xử lý chi tiết

##### Bước 1: Validate Model và CSRF Token

```csharp
[HttpPost]
[ValidateAntiForgeryToken]
public async Task<IActionResult> PlaceOrder(CheckoutViewModel model)
{
    if (!ModelState.IsValid)
    {
        // Reload view với lỗi validation
        return View("Index", model);
    }
}
```

**Các validation rule:**
- `[Required]` - Bắt buộc nhập
- `[StringLength]` - Độ dài tối đa
- `[Phone]` - Định dạng số điện thoại
- `[EmailAddress]` - Định dạng email

##### Bước 2: Validate input bằng InputValidationHelper

```csharp
// Validate số điện thoại Việt Nam
var (isValidPhone, phoneError) = InputValidationHelper.ValidateVietnamesePhoneNumber(model.CustomerPhone);
if (!isValidPhone)
{
    ModelState.AddModelError(nameof(model.CustomerPhone), phoneError);
    return View("Index", model);
}

// Validate email
var (isValidEmail, emailError) = InputValidationHelper.ValidateEmail(model.CustomerEmail);
if (!isValidEmail)
{
    ModelState.AddModelError(nameof(model.CustomerEmail), emailError);
    return View("Index", model);
}

// Sanitize input để chống XSS
model.CustomerName = InputValidationHelper.SanitizeString(model.CustomerName);
model.AddressDetail = InputValidationHelper.SanitizeString(model.AddressDetail);
```

##### Bước 3: Lấy cart items và selected IDs

```csharp
var userId = User.FindFirst(ClaimTypes.NameIdentifier).Value;
var selectedCartItemIds = _cartService.GetSelectedCartItems();

if (selectedCartItemIds == null || !selectedCartItemIds.Any())
{
    TempData["Error"] = "Vui lòng chọn sản phẩm để thanh toán";
    return RedirectToAction("Index", "CartItems");
}

var cartItems = await _context.CartItems
    .Include(c => c.Product)
        .ThenInclude(p => p.Images)
    .Where(c => c.UserId == userId && 
                selectedCartItemIds.Contains(c.Id) && 
                !c.IsDeleted)
    .ToListAsync();

if (!cartItems.Any())
{
    TempData["Error"] = "Giỏ hàng trống hoặc sản phẩm đã bị xóa";
    return RedirectToAction("Index", "CartItems");
}
```

##### Bước 4: Kiểm tra tồn kho

```csharp
var stockErrors = new List<string>();

foreach (var item in cartItems)
{
    if (item.Product == null || item.Product.IsDeleted || !item.Product.IsActive)
    {
        stockErrors.Add($"Sản phẩm {item.Product?.Name ?? "N/A"} không còn bán");
        continue;
    }
    
    if (item.Product.Stock < item.Quantity)
    {
        stockErrors.Add($"Sản phẩm {item.Product.Name} chỉ còn {item.Product.Stock} sản phẩm");
    }
}

if (stockErrors.Any())
{
    TempData["Error"] = string.Join("<br/>", stockErrors);
    return RedirectToAction("Index", "CartItems");
}
```

##### Bước 5: Tính toán giá và validate coupon

```csharp
var subTotal = CartCalculationHelper.CalculateTotalPrice(cartItems);
var shippingFee = 0m;  // Hiện tại chưa có phí vận chuyển
var discountAmount = 0m;
Coupon appliedCoupon = null;

var appliedCouponCode = _cartService.GetAppliedCouponCode();
if (!string.IsNullOrEmpty(appliedCouponCode))
{
    // Validate lại coupon (có thể đã hết hạn)
    var validationResult = await _couponService.ValidateCouponAsync(
        appliedCouponCode, 
        userId, 
        subTotal
    );
    
    if (validationResult.IsValid)
    {
        appliedCoupon = validationResult.Coupon;
        discountAmount = validationResult.DiscountAmount;
    }
    else
    {
        // Coupon không hợp lệ → clear và tiếp tục không có discount
        _cartService.ClearAppliedCouponCode();
    }
}

var total = CartCalculationHelper.CalculateOrderTotal(subTotal, shippingFee, discountAmount);
```

##### Bước 6: Bắt đầu Transaction

```csharp
var strategy = _context.Database.CreateExecutionStrategy();

await strategy.ExecuteAsync(async () =>
{
    using var transaction = await _context.Database.BeginTransactionAsync();
    
    try
    {
        // Tất cả các thao tác database trong transaction này
        // ...
        
        await transaction.CommitAsync();
    }
    catch (Exception ex)
    {
        await transaction.RollbackAsync();
        _logger.LogError(ex, "Lỗi khi đặt hàng cho user {UserId}", userId);
        throw;
    }
});
```

**Tại sao cần transaction?**
- Đảm bảo atomicity: Tất cả hoặc không có gì
- Nếu bất kỳ bước nào lỗi → rollback, không tạo order dở dang
- Ví dụ: Tạo Order thành công nhưng tạo OrderDetails lỗi → rollback, không có Order nào được tạo

##### Bước 7: Tạo Order

```csharp
var orderNumber = $"ORD{DateTime.Now:yyyyMMddHHmmss}";  // Ví dụ: ORD20241121153000

var order = new Order
{
    OrderNumber = orderNumber,
    UserId = userId,
    Status = "Pending",
    
    // Snapshot thông tin khách hàng (để không bị ảnh hưởng nếu user sửa profile sau)
    CustomerName = model.CustomerName,
    CustomerEmail = model.CustomerEmail,
    CustomerPhone = model.CustomerPhone,
    ShippingAddress = $"{model.AddressDetail}, {model.Ward}, {model.District}, {model.Province}",
    Note = model.Note,
    
    // Tính toán giá
    SubTotal = subTotal,
    ShippingFee = shippingFee,
    DiscountAmount = discountAmount,
    Total = total,
    
    CouponId = appliedCoupon?.Id,
    
    OrderDate = DateTime.Now,
    CreatedAt = DateTime.Now
};

_context.Orders.Add(order);
await _context.SaveChangesAsync();  // Lưu để có order.Id
```

**Lưu ý quan trọng:** Phải `SaveChangesAsync()` trước để có `order.Id` (cần cho OrderDetails và Payment)

##### Bước 8: Tạo OrderDetails (Snapshot sản phẩm)

```csharp
var orderDetails = new List<OrderDetail>();

foreach (var cartItem in cartItems)
{
    orderDetails.Add(new OrderDetail
    {
        OrderId = order.Id,
        ProductId = cartItem.ProductId,
        
        // Snapshot thông tin sản phẩm tại thời điểm đặt hàng
        ProductName = cartItem.Product.Name,
        ProductImage = cartItem.Product.Images.FirstOrDefault()?.ImageUrl,
        UnitPrice = cartItem.UnitPrice,  // Giá tại thời điểm thêm vào giỏ
        Quantity = cartItem.Quantity,
        Discount = 0m,  // Có thể tính discount cho từng sản phẩm nếu cần
        Total = cartItem.Quantity * cartItem.UnitPrice
    });
}

_context.OrderDetails.AddRange(orderDetails);
```

**Tại sao cần snapshot?**
- Nếu sản phẩm sau này bị xóa hoặc đổi giá, đơn hàng cũ vẫn giữ nguyên thông tin
- Đảm bảo tính nhất quán dữ liệu

##### Bước 9: Trừ stock (CHỈ khi COD)

```csharp
if (model.PaymentMethod == "COD")
{
    // COD: Trừ stock ngay vì đã xác nhận đặt hàng
    foreach (var cartItem in cartItems)
    {
        cartItem.Product.Stock -= cartItem.Quantity;
        
        if (cartItem.Product.Stock < 0)
        {
            // Không nên xảy ra vì đã check ở bước 4, nhưng để an toàn
            throw new InvalidOperationException($"Sản phẩm {cartItem.Product.Name} không đủ tồn kho");
        }
    }
    
    _context.Products.UpdateRange(cartItems.Select(c => c.Product));
}
// VNPAY: KHÔNG trừ stock ở đây, sẽ trừ sau khi thanh toán thành công
```

##### Bước 10: Tạo Payment

```csharp
var payment = new Payment
{
    OrderId = order.Id,
    PaymentMethod = model.PaymentMethod,  // "COD" hoặc "VNPAY"
    Amount = total,
    Status = "Pending",  // Sẽ update sau khi thanh toán thành công
    CreatedAt = DateTime.Now
};

_context.Payments.Add(payment);
```

##### Bước 11: Xóa giỏ hàng (CHỈ khi COD)

```csharp
if (model.PaymentMethod == "COD")
{
    // COD: Xóa cart items ngay
    foreach (var cartItem in cartItems)
    {
        cartItem.IsDeleted = true;
    }
    
    _context.CartItems.UpdateRange(cartItems);
}
// VNPAY: KHÔNG xóa cart ở đây, sẽ xóa sau khi thanh toán thành công
```

##### Bước 12: Áp dụng coupon và ghi nhận usage

```csharp
if (appliedCoupon != null)
{
    // Ghi nhận coupon đã được sử dụng
    await _couponService.ApplyCouponToOrderAsync(appliedCoupon, order, discountAmount);
    
    // Clear coupon khỏi session
    _cartService.ClearAppliedCouponCode();
}
```

##### Bước 13: Commit transaction và invalidate cache

```csharp
await _context.SaveChangesAsync();  // Lưu tất cả thay đổi
await transaction.CommitAsync();    // Commit transaction

// Invalidate cache dashboard (có đơn hàng mới)
_cache.RemoveByPrefix("Dashboard_");
```

##### Bước 14: Redirect theo phương thức thanh toán

```csharp
if (model.PaymentMethod == "COD")
{
    // COD: Redirect đến trang OrderSuccess
    return RedirectToAction("OrderSuccess", new { orderId = order.Id });
}
else
{
    // VNPAY: Redirect đến trang tạo URL thanh toán
    return RedirectToAction("CreatePaymentUrl", "Vnpay", new { orderId = order.Id });
}
```

#### 2.4.2. Validation chi tiết

- `InputValidationHelper` kiểm tra:
  - `CustomerPhone` (định dạng số Việt Nam).
  - `CustomerEmail` (định dạng email).
  - `AddressDetail` (đủ dài, ký tự hợp lệ).
  - `CustomerName` (không chứa ký tự đặc biệt).
- Coupon được validate lại ngay trước khi tạo order để đảm bảo discount chính xác với giá trị hiện tại.
- Sử dụng transaction để đảm bảo atomicity: nếu bất kỳ bước nào lỗi → rollback, không tạo order dở dang.

---

### 2.5. Thanh toán VNPAY (`Areas/Customer/Controllers/VnpayController.cs`)

#### 2.5.1. Tạo URL thanh toán (`CreatePaymentUrl`)

1. Sau khi `PlaceOrder` với phương thức VNPAY, controller redirect tới `/customer/vnpay/createpaymenturl?orderId=...`.
2. Controller:
   - Load order + verify `UserId`.
   - Lấy IP client.
   - Tạo return URL động (nếu đang chạy localhost).
   - `IVnpay.Initialize(tmnCode, hashSecret, baseUrl, returnUrl)`.
   - Tạo `PaymentRequest`: `PaymentId = orderId`, `Money = order.Total`, `Description = "Thanh toan..."`.
   - `var paymentUrl = _vnpay.GetPaymentUrl(request);` → `Redirect(paymentUrl)`.

#### 2.5.2. Callback & IPN

| Endpoint | Vai trò | Luồng xử lý |
|----------|---------|-------------|
| `/customer/vnpay/callback` | VNPAY redirect user sau khi thanh toán | - Lấy `paymentResult = _vnpay.GetPaymentResult(Request.Query)`.<br>- Load order + payments + order details.<br>- Tìm `Payment` record (Pending).<br>- Nếu `paymentResult.IsSuccess`: set `payment.Status = Success`, `PaymentDate = Now`, `order.Status = Success`, trừ stock, xóa cart.<br>- Nếu thất bại: `payment.Status = Failed`, `order.Status = Cancelled`.<br>- Save changes, hiển thị view `PaymentSuccess` hoặc `PaymentFailed`. |
| `/customer/vnpay/ipnaction` | VNPAY server gọi (Instant Payment Notification) | Logic giống callback nhưng không hiển thị view; dùng để đảm bảo cập nhật ngay cả khi user không quay lại trang. |

#### 2.5.3. Đồng bộ với giỏ hàng/tồn kho

- Chỉ khi VNPAY báo thành công (`IsSuccess`):
  - Trừ stock sản phẩm trong `OrderDetails`.
  - Xóa toàn bộ `CartItems` của user (nếu còn).
- Nếu thanh toán thất bại:
  - Giữ nguyên stock, set order `Cancelled`.
  - Không xóa giỏ hàng (user có thể thử lại).

---

### 2.6. Trang Order Success (`CheckoutController.OrderSuccess`)

- **Action**: `Task<IActionResult> OrderSuccess(int orderId)`
- **View**: `Areas/Customer/Views/Checkout/OrderSuccess.cshtml`

#### Luồng xử lý

1. Sau khi đặt COD thành công (hoặc redirect từ VNPAY khi test COD), controller load `Order` + `OrderDetails` + `Payments`.
2. Nếu không tìm thấy order (không đúng user) → `NotFound`.
3. Nếu chưa có payment record COD → tạo mới (Pending).
4. Để thuận tiện demo, controller set `order.Status = Success`, `payment.Status = Success`.
5. `ViewBag.Order = order` → view dùng để hiển thị thông tin:
   - Mã đơn, ngày đặt, tổng tiền, trạng thái.
   - Danh sách sản phẩm (ảnh, tên, số lượng, đơn giá).
   - Phương thức thanh toán.
6. View hiển thị giao diện chúc mừng với animation, CTA quay lại trang chủ hoặc xem lịch sử đơn hàng.

---

### 2.7. Flow tổng quan: Giỏ hàng → Checkout → Thanh toán

| Bước | Controller/Action | Ghi chú |
|------|-------------------|---------|
| 1. Thêm sản phẩm | `CartItemsController.AddToCart` | AJAX trên Home/Products/Details. |
| 2. Quản lý giỏ | `CartItemsController.Index` | Merge session/user, validate stock/price, áp coupon. |
| 3. Chọn sản phẩm để thanh toán | `CartItemsController.SaveSelection` | Lưu `SelectedCartItemIds` trong session. |
| 4. Checkout | `CheckoutController.Index` | Hiển thị form thông tin + tóm tắt đơn. |
| 5. Áp/xóa mã | `CartItemsController.ApplyCoupon` (giỏ) / `CheckoutController.ApplyCoupon` (checkout) | Cùng dùng `_cartService` lưu coupon code. |
| 6. Đặt hàng | `CheckoutController.PlaceOrder` | Transaction, tạo Order/OrderDetails/Payment, xử lý COD/VNPAY. |
| 7. Thanh toán VNPAY | `VnpayController.CreatePaymentUrl` → `Callback`/IPN | Đồng bộ order status, trừ stock, xóa giỏ. |
| 8. Order Success | `CheckoutController.OrderSuccess` | Hiển thị thông tin đơn cho COD/VNPAY (sau khi thanh toán). |

---

### 2.8. Các điểm kỹ thuật quan trọng cần nhấn mạnh

- **CSRF token**: Tất cả form/actions POST đều có `[ValidateAntiForgeryToken]`.
- **SweetAlert2 / Snackbar**: UI dùng toast để thông báo kết quả add-to-cart, cập nhật số lượng, áp mã.
- **Error handling rõ ràng**: Trả JSON message cụ thể (stock thiếu, giá không hợp lệ, coupon hết hạn).
- **Session tracking**: `_cartService` quản lý session ID, selected IDs, coupon code – đảm bảo trải nghiệm liền mạch giữa giỏ và checkout.
- **Concurrency control**: Dùng `SemaphoreSlim` per product để tránh race condition khi nhiều request thay đổi cùng cart item.
- **Retry/transaction**: `CheckoutController.PlaceOrder` dùng ExecutionStrategy + transaction để xử lý lỗi DB, đảm bảo order không bị tạo dở.

---

### 2.9. Gợi ý trình bày khi nói về business logic

1. **Nêu rõ Controller → Action → Service**: Ví dụ, “Thay đổi số lượng” → `CartItemsController.UpdateQuantity` → `CalculateCartTotalsAsync`.
2. **Mô tả luồng dữ liệu** từ giỏ hàng đến order: session merge, selected items, validate coupon, create order.
3. **Giải thích lý do kỹ thuật**:
   - Tại sao merge giỏ (tránh mất item khi login).
   - Tại sao lock product khi update (chống race condition).
   - Tại sao COD trừ stock ngay, VNPAY trừ sau khi thành công.
4. **Reference code**:

```
Areas/Customer/Controllers/CartItemsController.cs
Areas/Customer/Controllers/CheckoutController.cs
Areas/Customer/Controllers/VnpayController.cs
Areas/Customer/Views/CartItems/Index.cshtml
Areas/Customer/Views/Checkout/Index.cshtml
Areas/Customer/Views/Checkout/OrderSuccess.cshtml
Areas/Customer/Views/Vnpay/PaymentSuccess.cshtml
Helpers/CartCalculationHelper.cs
Services/Interfaces/ICartService.cs
Services/Implementations/CouponService.cs
```

5. **Service/Helper liên quan**:
   - `ICartService`: session, merge, selected items.
   - `ICouponService`: validate & áp coupon.
   - `CartCalculationHelper`: tính toán tiền.
   - `InputValidationHelper`: validate thông tin checkout.

Nhờ cấu trúc trên, người mới có thể dễ dàng theo dõi từng bước, mở đúng file code và hiểu rõ cách hệ thống giỏ hàng + checkout + thanh toán vận hành.

---

### 2.8. Troubleshooting & Best Practices

#### 2.8.1. Các lỗi thường gặp và cách xử lý

**Lỗi 1: "Cart items bị mất sau khi đăng nhập"**

**Nguyên nhân:**
- Quên gọi `MergeCartAsync()` sau khi user đăng nhập
- Session cart không được merge vào user cart

**Cách xử lý:**
1. Đảm bảo luôn gọi `MergeCartAsync()` trong `CartItemsController.Index()`:
```csharp
if (!string.IsNullOrEmpty(userId))
{
    await _cartService.MergeCartAsync(userId);  // Không được quên!
}
```
2. Kiểm tra trong `Identity/Account/Login` có gọi merge cart không

**Lỗi 2: "Race condition khi nhiều user cùng thêm sản phẩm vào giỏ"**

**Nguyên nhân:**
- Không có lock khi cập nhật cart
- Nhiều request cùng lúc → stock không chính xác

**Cách xử lý:**
1. Dùng `SemaphoreSlim` để lock theo product:
```csharp
var productLock = _productLocks.GetOrAdd(productId, _ => new SemaphoreSlim(1, 1));
await productLock.WaitAsync();
try
{
    // Critical section
}
finally
{
    productLock.Release();
}
```

**Lỗi 3: "Order được tạo nhưng thiếu OrderDetails hoặc Payment"**

**Nguyên nhân:**
- Không dùng transaction
- Lỗi xảy ra giữa chừng → dữ liệu không nhất quán

**Cách xử lý:**
1. Luôn dùng transaction trong `PlaceOrder`:
```csharp
using var transaction = await _context.Database.BeginTransactionAsync();
try
{
    // Tất cả thao tác database
    await transaction.CommitAsync();
}
catch
{
    await transaction.RollbackAsync();
    throw;
}
```

**Lỗi 4: "VNPAY trừ stock trước khi thanh toán thành công"**

**Nguyên nhân:**
- Logic sai: Trừ stock trong `PlaceOrder` cho cả VNPAY
- Nếu thanh toán thất bại → stock đã bị trừ nhưng không có đơn hàng

**Cách xử lý:**
1. Chỉ trừ stock khi COD hoặc VNPAY thành công:
```csharp
// Trong PlaceOrder
if (model.PaymentMethod == "COD")
{
    // Trừ stock ngay
}

// Trong VnpayController.Callback (khi IsSuccess)
if (paymentResult.IsSuccess)
{
    // Trừ stock sau khi thanh toán thành công
}
```

#### 2.8.2. Best Practices

**1. Luôn validate tồn kho trước khi thêm vào giỏ**

❌ **Sai:**
```csharp
var cartItem = new CartItem { ProductId = productId, Quantity = quantity };
_context.CartItems.Add(cartItem);
// Không kiểm tra stock!
```

✅ **Đúng:**
```csharp
if (product.Stock < quantity)
{
    return Json(new { success = false, message = "Không đủ tồn kho" });
}
var cartItem = new CartItem { ... };
```

**2. Luôn dùng transaction cho PlaceOrder**

❌ **Sai:**
```csharp
_context.Orders.Add(order);
await _context.SaveChangesAsync();

_context.OrderDetails.AddRange(orderDetails);
await _context.SaveChangesAsync();
// Nếu lỗi ở bước 2, Order đã được tạo nhưng không có OrderDetails!
```

✅ **Đúng:**
```csharp
using var transaction = await _context.Database.BeginTransactionAsync();
try
{
    _context.Orders.Add(order);
    await _context.SaveChangesAsync();
    
    _context.OrderDetails.AddRange(orderDetails);
    await _context.SaveChangesAsync();
    
    await transaction.CommitAsync();
}
catch
{
    await transaction.RollbackAsync();
    throw;
}
```

**3. Snapshot giá và thông tin sản phẩm**

❌ **Sai:**
```csharp
var orderDetail = new OrderDetail
{
    ProductName = product.Name,  // Lấy từ Product hiện tại
    UnitPrice = product.Price     // Có thể đã thay đổi!
};
```

✅ **Đúng:**
```csharp
var orderDetail = new OrderDetail
{
    ProductName = cartItem.Product.Name,  // Snapshot từ cart item
    UnitPrice = cartItem.UnitPrice         // Giá tại thời điểm thêm vào giỏ
};
```

**4. Merge cart khi user đăng nhập**

❌ **Sai:**
```csharp
// Không merge → session cart bị mất
var cartItems = await _context.CartItems
    .Where(c => c.UserId == userId)
    .ToListAsync();
```

✅ **Đúng:**
```csharp
if (!string.IsNullOrEmpty(userId))
{
    await _cartService.MergeCartAsync(userId);  // Merge trước
}
var cartItems = await _context.CartItems
    .Where(c => c.UserId == userId)
    .ToListAsync();
```

**5. Validate coupon lại trước khi đặt hàng**

❌ **Sai:**
```csharp
// Dùng coupon đã validate từ trước (có thể đã hết hạn)
order.DiscountAmount = previousDiscountAmount;
```

✅ **Đúng:**
```csharp
// Validate lại coupon ngay trước khi đặt hàng
var validationResult = await _couponService.ValidateCouponAsync(
    appliedCouponCode, 
    userId, 
    subTotal
);
if (validationResult.IsValid)
{
    order.DiscountAmount = validationResult.DiscountAmount;
}
```

**6. Concurrency control cho cart operations**

❌ **Sai:**
```csharp
// Không có lock → race condition
var cartItem = await _context.CartItems.FindAsync(cartItemId);
cartItem.Quantity += quantity;
await _context.SaveChangesAsync();
```

✅ **Đúng:**
```csharp
var productLock = _productLocks.GetOrAdd(productId, _ => new SemaphoreSlim(1, 1));
await productLock.WaitAsync();
try
{
    var cartItem = await _context.CartItems.FindAsync(cartItemId);
    cartItem.Quantity += quantity;
    await _context.SaveChangesAsync();
}
finally
{
    productLock.Release();
}
```

#### 2.8.3. Performance Tips

**1. Dùng Include() để tránh N+1 Problem**

❌ **Sai:**
```csharp
var cartItems = await _context.CartItems.ToListAsync();
foreach (var item in cartItems)
{
    var product = await _context.Products.FindAsync(item.ProductId);  // Query riêng!
}
```

✅ **Đúng:**
```csharp
var cartItems = await _context.CartItems
    .Include(c => c.Product)
        .ThenInclude(p => p.Images)
    .ToListAsync();
```

**2. Cache cart count cho header**

```csharp
// Không query mỗi lần load page
var cartCount = _cache.GetOrCreate($"CartCount_{userId}", () =>
{
    return _context.CartItems
        .Where(c => c.UserId == userId && !c.IsDeleted)
        .Sum(c => c.Quantity);
}, TimeSpan.FromMinutes(5));
```

**3. AsNoTracking() cho read-only queries**

```csharp
var cartItems = await _context.CartItems
    .AsNoTracking()  // Không track (nhanh hơn)
    .Include(c => c.Product)
    .ToListAsync();
```

#### 2.8.4. Security Best Practices

**1. Luôn validate CSRF token**

```csharp
[HttpPost]
[ValidateAntiForgeryToken]  // Không được quên!
public async Task<IActionResult> AddToCart(int productId, int quantity)
```

**2. Kiểm tra ownership của cart item**

```csharp
var cartItem = await _context.CartItems
    .FirstOrDefaultAsync(c => 
        c.Id == cartItemId && 
        c.UserId == userId &&  // Chỉ user sở hữu mới được sửa
        !c.IsDeleted);
```

**3. Sanitize input để chống XSS**

```csharp
model.CustomerName = InputValidationHelper.SanitizeString(model.CustomerName);
model.AddressDetail = InputValidationHelper.SanitizeString(model.AddressDetail);
```

**4. Validate số điện thoại và email**

```csharp
var (isValid, error) = InputValidationHelper.ValidateVietnamesePhoneNumber(phone);
if (!isValid)
{
    ModelState.AddModelError("Phone", error);
}
```

---

### 2.9. Tóm tắt nhanh

**Các controller chính:**
- `CartItemsController` - Quản lý giỏ hàng, AJAX operations
- `CheckoutController` - Form checkout, đặt hàng
- `VnpayController` - Thanh toán VNPAY, callback

**Các service quan trọng:**
- `ICartService` - Quản lý session, merge cart, selected items
- `ICouponService` - Validate và áp dụng coupon
- `CartCalculationHelper` - Tính toán giá

**Các khái niệm cần nhớ:**
- **Session vs User Cart:** Khách dùng SessionId, user dùng UserId
- **Merge Cart:** Gộp session cart vào user cart khi đăng nhập
- **Snapshot Data:** Lưu giá và thông tin sản phẩm tại thời điểm thêm vào giỏ/đặt hàng
- **Concurrency Control:** Dùng SemaphoreSlim để lock theo product
- **Transaction:** Đảm bảo atomicity khi đặt hàng
- **COD vs VNPAY:** COD trừ stock ngay, VNPAY trừ sau khi thanh toán thành công

**Luồng chung khi đặt hàng:**
1. Validate input
2. Lấy cart items và selected IDs
3. Kiểm tra tồn kho
4. Tính giá và validate coupon
5. Bắt đầu transaction
6. Tạo Order
7. Tạo OrderDetails (snapshot)
8. Trừ stock (nếu COD)
9. Tạo Payment
10. Xóa cart (nếu COD)
11. Áp dụng coupon
12. Commit transaction
13. Redirect theo phương thức thanh toán



