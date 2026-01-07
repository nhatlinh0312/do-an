## Sơ đồ & giải thích database PickleBallStore

Tài liệu này mô tả chi tiết **các bảng trong database** (theo Entity Framework Core trong `ApplicationDbContext`) và **mối quan hệ** giữa chúng. Mục tiêu là giúp developer và DBA hiểu rõ cấu trúc dữ liệu để dễ dàng bảo trì và mở rộng hệ thống.

> **Lưu ý quan trọng:** 
> - Tên "bảng" trong tài liệu này tương ứng với **entity** trong `Models/Entities` và `Identity` (User, Role…). 
> - EF Core sẽ tự động sinh ra tên bảng mặc định (thường trùng tên entity, ví dụ: `Product` → bảng `Products`).
> - Các bảng Identity có prefix `AspNet` (ví dụ: `AspNetUsers`, `AspNetRoles`, `AspNetUserRoles`).

---

## 1. Cấu trúc tổng quát & các nhóm bảng

### 1.1. Các DbSet chính trong `ApplicationDbContext`

```csharp
public DbSet<Product> Products { get; set; }
public DbSet<Category> Categories { get; set; }
public DbSet<ProductImage> ProductImages { get; set; }
public DbSet<Order> Orders { get; set; }
public DbSet<OrderDetail> OrderDetails { get; set; }
public DbSet<Payment> Payments { get; set; }
public DbSet<CartItem> CartItems { get; set; }
public DbSet<UserTwoFactor> UserTwoFactors { get; set; }
public DbSet<LoginAttempt> LoginAttempts { get; set; }
public DbSet<Banner> Banners { get; set; }
public DbSet<OrderStatusHistory> OrderStatusHistories { get; set; }
public DbSet<News> News { get; set; }
public DbSet<NewsCategory> NewsCategories { get; set; }
public DbSet<Coupon> Coupons { get; set; }
public DbSet<CouponUsage> CouponUsages { get; set; }
// Cùng với các bảng Identity (User, Role, UserRoles, UserClaims, ...)
```

### 1.2. Các nhóm bảng logic

- **Nhóm sản phẩm:** `Products`, `Categories`, `ProductImages`.
- **Nhóm giỏ hàng & mua sắm:** `CartItems`, `Orders`, `OrderDetails`, `Payments`, `OrderStatusHistory`.
- **Nhóm khuyến mãi:** `Coupons`, `CouponUsages`.
- **Nhóm người dùng & bảo mật:** `AspNetUsers (User)`, `AspNetRoles`, `AspNetUserRoles`, `UserTwoFactors`, `LoginAttempts`.
- **Nhóm nội dung & marketing:** `Banners`, `News`, `NewsCategories`.

Trong phần dưới, mỗi entity sẽ được giải thích: mục đích bảng, các cột quan trọng, và relationships.

---

## 2. Nhóm sản phẩm

### 2.1. Bảng `Categories`

**Mục đích:** Lưu trữ danh mục sản phẩm để phân loại và tổ chức sản phẩm trong cửa hàng.

**Ví dụ thực tế:** 
- "Vợt cho người mới bắt đầu"
- "Vợt trung cấp" 
- "Vợt chuyên nghiệp"
- "Bóng pickleball"
- "Phụ kiện"

**Các cột chính:**
- `Id` *(int, Primary Key)* – Mã định danh duy nhất của danh mục (tự động tăng).
- `Name` *(string, required)* – Tên danh mục hiển thị trên website.
- `Slug` *(string, unique index)* – Tên URL-friendly, không dấu, không khoảng trắng. Ví dụ: "vo-t-cho-nguoi-moi-bat-dau". Dùng trong route `/category/{slug}`.
- `Description` *(string, nullable)* – Mô tả chi tiết về danh mục (có thể chứa HTML).
- `IsActive` *(bool, default: true)* – Trạng thái bật/tắt. Nếu `false`, danh mục sẽ không hiển thị trên giao diện khách hàng.
- `DisplayOrder` *(int, default: 0)* – Thứ tự sắp xếp khi hiển thị danh sách danh mục (số nhỏ hơn hiển thị trước).
- `IsDeleted` *(bool, default: false)* – Cờ đánh dấu xóa mềm (soft delete). Khi `true`, bản ghi sẽ bị ẩn khỏi các truy vấn mặc định nhờ QueryFilter.
- `CreatedAt` *(datetime)* – Thời điểm tạo bản ghi (tự động set khi tạo).
- `UpdatedAt` *(datetime)* – Thời điểm cập nhật lần cuối (tự động cập nhật khi sửa).

**Mối quan hệ:**
- **1 Category có nhiều Products (1-N):**  
  Một danh mục có thể chứa nhiều sản phẩm. Quan hệ được thiết lập qua `Product.CategoryId` (Foreign Key).  
  **Lưu ý:** Khi xóa Category, hệ thống sẽ **không cho phép** nếu còn sản phẩm thuộc danh mục đó (`DeleteBehavior.Restrict`) để đảm bảo tính toàn vẹn dữ liệu.

### 2.2. Bảng `Products`

**Mục đích:** Lưu trữ toàn bộ thông tin về sản phẩm pickleball trong cửa hàng, bao gồm giá cả, tồn kho, mô tả và các thuộc tính kỹ thuật.

**Các cột chính:**
- `Id` *(int, Primary Key)* – Mã định danh duy nhất của sản phẩm.
- `Name` *(string, required)* – Tên sản phẩm hiển thị trên website.
- `Slug` *(string, unique index)* – Tên URL-friendly, dùng trong route `/product/{slug}` để tạo URL thân thiện SEO.
- `Description` *(string, required)* – Mô tả chi tiết sản phẩm (có thể chứa HTML để format đẹp).
- `Price` *(decimal, required)* – Giá gốc của sản phẩm (đơn vị: VNĐ).
- `DiscountPrice` *(decimal, nullable)* – Giá khuyến mãi (nếu có). Nếu `null` thì sản phẩm không giảm giá.
- `Stock` *(int, required)* – Số lượng tồn kho hiện tại. Hệ thống sẽ kiểm tra tồn kho trước khi cho phép đặt hàng.
- `Brand` *(string, nullable)* – Thương hiệu sản phẩm (ví dụ: "Selkirk", "Onix", "Paddletek").
- `Weight` *(string, nullable)* – Trọng lượng sản phẩm (ví dụ: "7.5 oz").
- `GripSize` *(string, nullable)* – Kích thước tay cầm (ví dụ: "4 1/4 inch").
- `Material` *(string, nullable)* – Chất liệu sản phẩm (ví dụ: "Graphite", "Composite").
- `CategoryId` *(int, required, Foreign Key)* – Mã danh mục mà sản phẩm thuộc về, tham chiếu tới `Categories.Id`.
- `IsActive` *(bool, default: true)* – Trạng thái hoạt động. Nếu `false`, sản phẩm sẽ không hiển thị và không thể mua.
- `IsFeatured` *(bool, default: false)* – Đánh dấu sản phẩm nổi bật. Nếu `true`, sản phẩm sẽ xuất hiện ở trang chủ trong phần "Sản phẩm xu hướng".
- `ViewCount` *(int, default: 0)* – Số lượt xem chi tiết sản phẩm, dùng để thống kê và sắp xếp sản phẩm phổ biến.
- `IsDeleted` *(bool, default: false)* – Cờ xóa mềm.
- `CreatedAt` *(datetime)* – Thời điểm tạo sản phẩm.
- `UpdatedAt` *(datetime)* – Thời điểm cập nhật lần cuối.

**Mối quan hệ:**
- **Nhiều Products thuộc về 1 Category (N-1):**  
  Mỗi sản phẩm phải thuộc một danh mục. Quan hệ qua `CategoryId`.
  
- **1 Product có nhiều ProductImages (1-N):**  
  Một sản phẩm có thể có nhiều ảnh (ảnh chính + ảnh phụ). Khi xóa sản phẩm, tất cả ảnh sẽ tự động bị xóa (Cascade delete).
  
- **1 Product có nhiều OrderDetails (1-N):**  
  Một sản phẩm có thể xuất hiện trong nhiều đơn hàng khác nhau. **Lưu ý:** Không cho phép xóa sản phẩm nếu còn tham chiếu trong đơn hàng (`DeleteBehavior.Restrict`) để đảm bảo lịch sử đơn hàng không bị mất.
  
- **1 Product có nhiều CartItems (1-N):**  
  Một sản phẩm có thể được thêm vào nhiều giỏ hàng của nhiều khách hàng. Khi xóa sản phẩm, các mục trong giỏ hàng liên quan sẽ bị xóa (Cascade delete).

### 2.3. Bảng `ProductImages`

**Mục đích:** Lưu nhiều ảnh cho mỗi sản phẩm.

**Cột chính:**
- `Id` *(int, PK)*.
- `ProductId` *(int)* – FK sang `Products`.
- `ImageUrl` *(string)* – URL ảnh (thường từ Cloudinary).
- `DisplayOrder` *(int)* – thứ tự hiển thị.
- `IsPrimary` *(bool)* – ảnh chính hay không.
- `AltText` *(string?)* – text mô tả (SEO & accessibility).
- `CloudinaryPublicId` *(string?)* – id để xóa ảnh trên Cloudinary.
- `IsDeleted`, `CreatedAt`, `UpdatedAt`.

**Quan hệ:**
- **N ProductImage – 1 Product**  
  Cascade delete: khi xóa Product → xóa toàn bộ images.

---

## 3. Nhóm giỏ hàng & thanh toán

### 3.1. Bảng `CartItems`

**Mục đích:** Lưu trữ các sản phẩm trong giỏ hàng của khách hàng. Hệ thống hỗ trợ cả khách hàng đã đăng nhập (lưu theo `UserId`) và khách hàng ẩn danh (lưu theo `SessionId`).

**Cơ chế hoạt động:**
- Khi khách hàng **chưa đăng nhập**: Giỏ hàng được lưu theo `SessionId` (ID phiên làm việc).
- Khi khách hàng **đã đăng nhập**: Giỏ hàng được lưu theo `UserId`. Khi đăng nhập, hệ thống sẽ tự động merge giỏ hàng từ session vào giỏ hàng của user.

**Các cột chính:**
- `Id` *(int, Primary Key)* – Mã định danh duy nhất của mục trong giỏ hàng.
- `UserId` *(string, nullable, Foreign Key)* – Mã người dùng (tham chiếu `AspNetUsers.Id`). Nếu `null`, nghĩa là khách hàng chưa đăng nhập và đang dùng `SessionId`.
- `SessionId` *(string, nullable, indexed)* – ID phiên làm việc cho khách hàng ẩn danh. Được tạo tự động khi khách truy cập website lần đầu.
- `ProductId` *(int, required, Foreign Key)* – Mã sản phẩm được thêm vào giỏ, tham chiếu `Products.Id`.
- `Quantity` *(int, required)* – Số lượng sản phẩm trong giỏ hàng (phải > 0).
- `UnitPrice` *(decimal, required)* – **Giá tại thời điểm thêm vào giỏ** (snapshot). Điều này đảm bảo nếu giá sản phẩm thay đổi sau đó, giá trong giỏ hàng vẫn giữ nguyên như lúc khách thêm vào.
- `IsDeleted` *(bool, default: false)* – Cờ xóa mềm. Khi khách xóa sản phẩm khỏi giỏ, thay vì xóa hẳn, hệ thống set `IsDeleted = true`.
- `CreatedAt` *(datetime)* – Thời điểm thêm sản phẩm vào giỏ.
- `UpdatedAt` *(datetime)* – Thời điểm cập nhật lần cuối (ví dụ: thay đổi số lượng).

**Mối quan hệ:**
- **Nhiều CartItems thuộc về 1 User (N-1):**  
  Một người dùng có thể có nhiều mục trong giỏ hàng. Khi xóa user, tất cả giỏ hàng của họ sẽ bị xóa (Cascade delete).
  
- **Nhiều CartItems thuộc về 1 Product (N-1):**  
  Một sản phẩm có thể được thêm vào nhiều giỏ hàng khác nhau. Khi xóa sản phẩm, tất cả mục trong giỏ hàng liên quan sẽ bị xóa (Cascade delete).

### 3.2. Bảng `Orders`

**Mục đích:** Lưu trữ thông tin đơn hàng của khách hàng, bao gồm thông tin khách hàng, tổng tiền, trạng thái đơn và các thông tin liên quan đến thanh toán.

**Các cột chính:**
- `Id` *(int, Primary Key)* – Mã định danh duy nhất của đơn hàng.
- `OrderNumber` *(string, unique index)* – Mã đơn hàng duy nhất, dùng để tra cứu. Format thường là: `ORD20251121153000` (ORD + Năm + Tháng + Ngày + Giờ + Phút + Giây).
- `UserId` *(string, required, Foreign Key)* – Mã người dùng đặt hàng, tham chiếu `AspNetUsers.Id`. Đơn hàng phải gắn với một tài khoản đã đăng nhập.
- `SubTotal` *(decimal, required)* – Tổng giá trị hàng hóa trước khi áp dụng giảm giá và phí vận chuyển.
- `ShippingFee` *(decimal, required)* – Phí vận chuyển (hiện tại có thể = 0 nếu miễn phí ship).
- `Total` *(decimal, required)* – Tổng tiền cuối cùng khách phải thanh toán = `SubTotal - DiscountAmount + ShippingFee`.
- `DiscountAmount` *(decimal, required)* – Tổng tiền được giảm từ coupon (nếu có). Nếu không dùng coupon thì = 0.
- `CouponId` *(int, nullable, Foreign Key)* – Mã coupon được áp dụng cho đơn hàng này (nếu có), tham chiếu `Coupons.Id`.
- `Status` *(string, required)* – Trạng thái đơn hàng. Các giá trị có thể:
  - `Pending` – Đang chờ xử lý
  - `Confirmed` – Đã xác nhận
  - `Processing` – Đang xử lý
  - `Shipped` – Đã giao hàng
  - `Delivered` – Đã nhận hàng
  - `Returned` – Đã trả hàng
  - `Refunded` – Đã hoàn tiền
  - `Cancelled` – Đã hủy
  - `Success` – Hoàn thành thành công
  
  (Sử dụng các hằng số trong `AppConstants.OrderStatus` để đảm bảo nhất quán).

- **Thông tin khách hàng (snapshot):** Các thông tin này được lưu tại thời điểm đặt hàng để đảm bảo dữ liệu không thay đổi dù khách hàng cập nhật profile sau đó:
  - `CustomerName` *(string, required)* – Họ tên người nhận hàng.
  - `CustomerEmail` *(string, required)* – Email liên hệ.
  - `CustomerPhone` *(string, required)* – Số điện thoại.
  - `ShippingAddress` *(string, required)* – Địa chỉ giao hàng đầy đủ.
  - `Note` *(string, nullable)* – Ghi chú của khách hàng (ví dụ: "Giao hàng vào buổi sáng").

- `OrderDate` *(datetime, required)* – Thời điểm khách hàng đặt hàng (thường = `CreatedAt`).
- `IsDeleted` *(bool, default: false)* – Cờ xóa mềm. Đơn hàng đã xóa vẫn được lưu để audit.
- `CreatedAt` *(datetime)* – Thời điểm tạo đơn hàng.
- `UpdatedAt` *(datetime)* – Thời điểm cập nhật lần cuối (ví dụ: khi đổi trạng thái).

**Mối quan hệ:**
- **Nhiều Orders thuộc về 1 User (N-1):**  
  Một người dùng có thể có nhiều đơn hàng. **Lưu ý:** Không cho phép xóa user nếu còn đơn hàng (`DeleteBehavior.Restrict`) để đảm bảo lịch sử giao dịch.
  
- **1 Order có nhiều OrderDetails (1-N):**  
  Một đơn hàng chứa nhiều dòng sản phẩm. Khi xóa đơn hàng, tất cả chi tiết sẽ bị xóa (Cascade delete).
  
- **1 Order có nhiều Payments (1-N):**  
  Một đơn hàng có thể có nhiều lần thanh toán (ví dụ: thanh toán một phần, hoặc retry khi thanh toán thất bại). Khi xóa đơn hàng, tất cả payment sẽ bị xóa (Cascade delete).
  
- **1 Order có nhiều OrderStatusHistories (1-N):**  
  Mỗi lần thay đổi trạng thái đơn hàng đều được ghi lại trong bảng này để audit. Khi xóa đơn hàng, lịch sử sẽ bị xóa (Cascade delete).
  
- **1 Order có nhiều CouponUsages (1-N):**  
  Mỗi đơn hàng có thể ghi lại việc sử dụng coupon (mặc dù thường chỉ 1 lần). Khi xóa đơn hàng, usage log sẽ bị xóa (Cascade delete).
  
- **Nhiều Orders có thể dùng 1 Coupon (N-1, optional):**  
  Một coupon có thể được áp dụng cho nhiều đơn hàng. Nếu xóa coupon, `CouponId` trên các đơn hàng sẽ được set thành `null` (`SetNull`) để không làm mất dữ liệu đơn hàng.

### 3.3. Bảng `OrderDetails`

**Mục đích:** Lưu trữ chi tiết từng sản phẩm trong đơn hàng. Mỗi dòng trong đơn hàng là một bản ghi trong bảng này.

**Tại sao cần snapshot?**  
Các thông tin như `ProductName`, `ProductImage`, `UnitPrice` được lưu dưới dạng snapshot (ảnh chụp tại thời điểm đặt hàng) để đảm bảo:
- Nếu sản phẩm bị xóa hoặc đổi tên sau này, thông tin trong đơn hàng vẫn giữ nguyên.
- Nếu giá sản phẩm thay đổi, giá trong đơn hàng vẫn là giá lúc khách đặt.
- Đảm bảo tính toàn vẹn dữ liệu cho hóa đơn và lịch sử giao dịch.

**Các cột chính:**
- `Id` *(int, Primary Key)* – Mã định danh duy nhất của dòng chi tiết.
- `OrderId` *(int, required, Foreign Key)* – Mã đơn hàng, tham chiếu `Orders.Id`.
- `ProductId` *(int, required, Foreign Key)* – Mã sản phẩm, tham chiếu `Products.Id` (dùng để tham chiếu, nhưng thông tin hiển thị lấy từ snapshot).
- `ProductName` *(string, required)* – **Snapshot** tên sản phẩm tại thời điểm đặt hàng.
- `ProductImage` *(string, required)* – **Snapshot** URL ảnh sản phẩm tại thời điểm đặt hàng (dùng để hiển thị trong lịch sử đơn).
- `UnitPrice` *(decimal, required)* – **Snapshot** giá bán mỗi đơn vị tại thời điểm đặt hàng.
- `Quantity` *(int, required)* – Số lượng sản phẩm trong dòng này (phải > 0).
- `Discount` *(decimal, required)* – Giảm giá áp dụng cho dòng này (hiện tại thường = 0, vì giảm giá đang được xử lý ở cấp Order thông qua coupon).
- `Total` *(decimal, required)* – Tổng tiền của dòng này = `(UnitPrice * Quantity) - Discount`.

**Mối quan hệ:**
- **Nhiều OrderDetails thuộc về 1 Order (N-1):**  
  Một đơn hàng có thể chứa nhiều dòng sản phẩm. Khi xóa đơn hàng, tất cả chi tiết sẽ bị xóa (Cascade delete).
  
- **Nhiều OrderDetails tham chiếu 1 Product (N-1):**  
  Một sản phẩm có thể xuất hiện trong nhiều đơn hàng khác nhau. **Lưu ý:** Không cho phép xóa sản phẩm nếu còn tham chiếu trong đơn hàng (`DeleteBehavior.Restrict`) để đảm bảo tính toàn vẹn dữ liệu.

### 3.4. Bảng `Payments`

**Mục đích:** Lưu trữ thông tin thanh toán cho mỗi đơn hàng. Một đơn hàng có thể có nhiều bản ghi payment (ví dụ: thanh toán một phần, hoặc retry khi thanh toán thất bại).

**Các cột chính:**
- `Id` *(int, Primary Key)* – Mã định danh duy nhất của giao dịch thanh toán.
- `OrderId` *(int, required, Foreign Key)* – Mã đơn hàng, tham chiếu `Orders.Id`.
- `PaymentMethod` *(string, required)* – Phương thức thanh toán. Các giá trị:
  - `COD` – Thanh toán khi nhận hàng (Cash On Delivery)
  - `MOMO` – Thanh toán qua ví MoMo
  
  (Sử dụng `AppConstants.PaymentMethod` để đảm bảo nhất quán).

- `Amount` *(decimal, required)* – Số tiền thanh toán (đơn vị: VNĐ). Có thể bằng `Total` của đơn hàng hoặc nhỏ hơn nếu thanh toán một phần.
- `Status` *(string, required)* – Trạng thái thanh toán. Các giá trị:
  - `Pending` – Đang chờ thanh toán
  - `Success` – Thanh toán thành công
  - `Failed` – Thanh toán thất bại
  - `Refunded` – Đã hoàn tiền
  - `Cancelled` – Đã hủy
  
  (Sử dụng `AppConstants.PaymentStatus` để đảm bảo nhất quán).

- `TransactionId` *(string, required)* – Mã giao dịch từ cổng thanh toán (MoMo) hoặc bên thứ ba. Dùng để tra cứu và đối soát.
- `GatewayResponse` *(string, required)* – Phản hồi đầy đủ từ cổng thanh toán dưới dạng JSON hoặc XML. Lưu lại để debug và audit.
- `FailureReason` *(string, required)* – Mô tả lý do thất bại nếu thanh toán không thành công (ví dụ: "Thẻ không đủ số dư", "Hết hạn thẻ"). Có thể để trống khi thanh toán thành công.
- `PaymentDate` *(datetime, nullable)* – Thời gian thanh toán thành công (thường được set khi gateway trả về trạng thái Success).
- `IsDeleted` *(bool, default: false)* – Cờ xóa mềm.
- `CreatedAt` *(datetime)* – Thời điểm tạo bản ghi payment (thường là lúc khách chọn phương thức thanh toán).
- `UpdatedAt` *(datetime)* – Thời điểm cập nhật lần cuối (ví dụ: khi nhận callback từ MoMo).

**Mối quan hệ:**
- **Nhiều Payments thuộc về 1 Order (N-1):**  
  Một đơn hàng có thể có nhiều lần thanh toán (ví dụ: thanh toán một phần, hoặc retry khi thanh toán thất bại). Khi xóa đơn hàng, tất cả payment sẽ bị xóa (Cascade delete).

### 3.5. Bảng `OrderStatusHistories`

**Mục đích:** Log toàn bộ thay đổi trạng thái đơn phục vụ audit.

**Cột chính:**
- `Id` *(int, PK)*.
- `OrderId` *(int)* – FK sang `Orders`.
- `OldStatus` *(string)* – trạng thái trước đó.
- `NewStatus` *(string)* – trạng thái sau.
- `ChangedBy` *(string)* – Id user hoặc `"System"`.
- `ChangedAt` *(datetime)* – thời điểm đổi trạng thái (dùng timezone VN).
- `Note` *(string?)* – ghi chú.

**Quan hệ:**
- **N Histories – 1 Order** (Cascade).

---

## 4. Nhóm khuyến mãi (Coupon)

### 4.1. Bảng `Coupons`

**Mục đích:** Lưu cấu hình mã giảm giá.

**Cột chính:**
- `Id` *(int, PK)*.
- `Code` *(string, unique)* – mã nhập trên UI (`WELCOME10`, `FREESHIP50K`…).
- `Name` *(string)* – tên hiển thị.
- `Description` *(string?)* – mô tả chi tiết.
- `DiscountType` *(string)* – `"Percentage"` hoặc `"FixedAmount"`.
- `DiscountValue` *(decimal)*:
  - Nếu Percentage → phần trăm (10, 20…).
  - Nếu FixedAmount → số tiền (50.000, 100.000…).
- `MaximumDiscountAmount` *(decimal?)* – limit giảm tối đa cho Percentage.
- `MinimumOrderAmount` *(decimal?)* – đơn tối thiểu.
- `StartDate`, `EndDate` *(datetime)* – khoảng thời gian áp dụng.
- `UsageLimit` *(int?)* – tổng số lần dùng toàn hệ thống.
- `UsageLimitPerUser` *(int?)* – số lần 1 user được dùng.
- `IsActive` *(bool)* – bật/tắt coupon.
- `IsPublic` *(bool)* – public cho mọi user hay coupon riêng.
- `IsDeleted`, `CreatedAt`, `UpdatedAt`.

**Quan hệ:**
- **1 Coupon – N CouponUsage.**
- **1 Coupon – N Orders (qua `CouponId`)**.

### 4.2. Bảng `CouponUsages`

**Mục đích:** Log mỗi lần user dùng coupon (phục vụ check số lần sử dụng, báo cáo).

**Cột chính:**
- `Id` *(int, PK)*.
- `CouponId` *(int)* – FK sang `Coupons`.
- `UserId` *(string?)* – FK sang `User` (SetNull khi xóa User).
- `OrderId` *(int?)* – FK sang `Orders`.
- `DiscountAmount` *(decimal)* – số tiền giảm cho lần dùng này.
- `UsedAt` *(datetime)*.
- `IsDeleted`, `CreatedAt`, `UpdatedAt`.

**Quan hệ:**
- **N CouponUsages – 1 Coupon** (Cascade).  
  Xóa coupon → xóa luôn log usage.
- **N CouponUsages – 1 User** (SetNull)  
  Xóa user → usage vẫn tồn tại, chỉ UserId = null.
- **N CouponUsages – 1 Order** (Cascade).

---

## 5. Nhóm người dùng & bảo mật

### 5.1. Bảng `AspNetUsers` (entity `User`)

**Mục đích:** Lưu tài khoản người dùng (customer/admin/staff).

Ngoài các cột chuẩn của Identity (`Id`, `UserName`, `Email`, `PasswordHash`, `SecurityStamp`, `LockoutEnd`…), entity `User` còn có:

- `FullName` *(string?)* – họ tên hiển thị.
- `Address` *(string?)* – địa chỉ (nếu có).
- `IsDeleted` *(bool)* – soft delete user.
- `CreatedAt`, `UpdatedAt` *(datetime)* – từ `BaseEntity`.
- `LastLoginAt` *(datetime?)* – lần đăng nhập gần nhất.
- `LastPasswordChangedAt` *(datetime?)* – Thời điểm thay đổi mật khẩu gần nhất (dùng để kiểm tra yêu cầu đổi mật khẩu định kỳ).
- `MustChangePassword` *(bool, default: false)* – Cờ bắt buộc đổi mật khẩu (thường dùng cho Admin/Staff khi mật khẩu tạm được cấp).

**Quan hệ:**
- **1 User – N Orders.**
- **1 User – N CartItems.**
- **1 User – N LoginAttempts.**
- **1 User – 1 UserTwoFactor.**
- **1 User – N News (Author).**
- Quan hệ roles/claims… nằm ở các bảng Identity chuẩn: `AspNetRoles`, `AspNetUserRoles`, `AspNetUserClaims`, `AspNetUserLogins`, `AspNetUserTokens`.

### 5.2. Bảng `UserTwoFactors`

**Mục đích:** Lưu cấu hình & secret 2FA cho user (nếu dùng).

**Cột chính:**
- `Id` *(int, PK)*.
- `UserId` *(string, unique index)* – FK sang `User`.
- `SecretKey` *(string)* – secret cho OTP.
- `Method` *(string)* – SMS/Email/App, v.v.
- `BackupCodes` *(string)* – danh sách backup code (serialised).

**Quan hệ:**
- **1 UserTwoFactor – 1 User** (One-to-One, Cascade).

### 5.3. Bảng `LoginAttempts`

**Mục đích:** Log các lần đăng nhập (thành công/thất bại), phục vụ bảo mật & phân tích.

**Cột chính:**
- `Id` *(int, PK)*.
- `UserId` *(string?)* – FK sang `User` (SetNull).
- `Username` *(string)* – tên nhập khi login.
- `IpAddress` *(string)* – IP.
- `UserAgent` *(string)* – trình duyệt/thiết bị.
- `IsSuccessful` *(bool)* – đăng nhập thành công không.
- `AttemptAt` *(datetime)* – thời điểm.

**Quan hệ:**
- **N LoginAttempts – 1 User** (SetNull khi xóa user).

---

## 6. Nhóm nội dung & marketing

### 6.1. Bảng `Banners`

**Mục đích:** Lưu banner trên trang chủ hoặc các vị trí quảng cáo.

**Cột chính:**
- `Id` *(int, PK)*.
- `Title` *(string?)* – tiêu đề (nếu có).
- `ImageUrl` *(string)* – link ảnh.
- `LinkUrl` *(string?)* – link khi click.
- `DisplayOrder` *(int, default 0)* – thứ tự hiển thị.
- `IsActive` *(bool, default true)*.
- `IsDeleted`, `CreatedAt`, `UpdatedAt`.

### 6.2. Bảng `NewsCategories` & `News`

**NewsCategory:**
- `Id`, `Name`, `Slug` *(unique)*, `Description?`, `DisplayOrder`, `IsActive`, `IsDeleted`, `CreatedAt`, `UpdatedAt`.
- **1 Category – N News.**

**News:**
- `Id`, `Title`, `Slug` *(unique)*, `Content`, `ThumbnailUrl?`.
- `CategoryId` *(int?)* – FK sang `NewsCategories` (SetNull).
- `AuthorId` *(string?)* – FK sang `User` (SetNull).
- `IsPublished` *(bool, default false)*.
- `IsFeatured` *(bool, default false)*.
- `ViewCount` *(int, default 0)*.
- `IsDeleted`, `CreatedAt`, `UpdatedAt`.

**Quan hệ:**
- N News – 1 NewsCategory (SetNull).
- N News – 1 User (Author, SetNull).

---

## 7. Soft Delete & Query Filters

### 7.1. Khái niệm Soft Delete

**Soft Delete (Xóa mềm)** là kỹ thuật không xóa thực sự dữ liệu khỏi database, mà chỉ đánh dấu là đã xóa bằng cách set cờ `IsDeleted = true`. Điều này giúp:
- **Bảo toàn dữ liệu**: Dữ liệu không bị mất vĩnh viễn, có thể phục hồi nếu cần.
- **Audit trail**: Giữ lại lịch sử để kiểm tra và phân tích.
- **Tính toàn vẹn dữ liệu**: Tránh phá vỡ các mối quan hệ với bảng khác.

### 7.2. Query Filters trong EF Core

Trong `ApplicationDbContext.OnModelCreating`, hệ thống khai báo QueryFilter cho nhiều entity:

```csharp
builder.Entity<Product>().HasQueryFilter(e => !e.IsDeleted);
builder.Entity<Category>().HasQueryFilter(e => !e.IsDeleted);
builder.Entity<CartItem>().HasQueryFilter(e => !e.IsDeleted);
builder.Entity<Order>().HasQueryFilter(e => !e.IsDeleted);
builder.Entity<Coupon>().HasQueryFilter(e => !e.IsDeleted);
builder.Entity<CouponUsage>().HasQueryFilter(e => !e.IsDeleted);
builder.Entity<User>().HasQueryFilter(e => !e.IsDeleted);
// ... và nhiều entity khác
```

### 7.3. Cách hoạt động

**Tự động ẩn bản ghi đã xóa:**
- Bất kỳ truy vấn nào (`db.Products.ToList()`, `db.Users.FirstOrDefault()`, `db.Orders.Where(...)`, …) **mặc định tự động loại bỏ** các bản ghi có `IsDeleted = true`.
- Điều này xảy ra ở cấp EF Core, không cần viết điều kiện `Where(x => !x.IsDeleted)` mỗi lần truy vấn.

**Ví dụ:**
```csharp
// Chỉ trả về các sản phẩm chưa bị xóa
var products = db.Products.ToList();

// Tương đương với:
var products = db.Products.Where(p => !p.IsDeleted).ToList();
```

**Truy xuất cả bản ghi đã xóa:**
- Nếu cần truy xuất cả bản ghi đã xóa (ví dụ: trong trang Admin "Thùng rác"), phải dùng `IgnoreQueryFilters()`:

```csharp
// Lấy cả sản phẩm đã xóa
var allProducts = db.Products.IgnoreQueryFilters().ToList();

// Lấy chỉ sản phẩm đã xóa
var deletedProducts = db.Products.IgnoreQueryFilters()
    .Where(p => p.IsDeleted).ToList();
```

### 7.4. Quy trình xóa trong hệ thống

1. **Khi admin "xóa" sản phẩm/user/coupon:**
   - Code sẽ set `IsDeleted = true` thay vì gọi `Remove()` hoặc `Delete()`.
   - Dữ liệu vẫn tồn tại trong database nhưng không hiển thị trên giao diện thông thường.

2. **Phục hồi dữ liệu:**
   - Admin có thể vào trang "Thùng rác" (Trash) để xem và khôi phục các bản ghi đã xóa.
   - Chỉ cần set lại `IsDeleted = false`.

3. **Xóa vĩnh viễn:**
   - Chỉ khi thực sự cần thiết, admin mới có thể xóa vĩnh viễn bằng cách gọi `Remove()` và `SaveChanges()`.

---

## 8. Tóm tắt mối quan hệ quan trọng

Dưới đây là sơ đồ text mô tả các mối quan hệ chính trong database. Ký hiệu:
- `1` = một bản ghi
- `N` hoặc `*` = nhiều bản ghi
- `1..*` = một hoặc nhiều
- `0..*` = không hoặc nhiều (optional)

```text
User (AspNetUsers)
 ├─ 1..* Orders                    (Một user có nhiều đơn hàng)
 │     ├─ 1..* OrderDetails        (Một đơn có nhiều dòng sản phẩm)
 │     │     └─ 1 Product         (Mỗi dòng thuộc về 1 sản phẩm)
 │     ├─ 1..* Payments           (Một đơn có thể có nhiều lần thanh toán)
 │     └─ 1..* OrderStatusHistories (Một đơn có nhiều lần thay đổi trạng thái)
 ├─ 1..* CartItems                (Một user có nhiều mục trong giỏ hàng)
 │     └─ 1 Product               (Mỗi mục thuộc về 1 sản phẩm)
 ├─ 1   UserTwoFactor             (Một user có 1 cấu hình 2FA - one-to-one)
 ├─ 1..* LoginAttempts            (Một user có nhiều lần đăng nhập)
 └─ 1..* News (Author)            (Một user có thể viết nhiều bài viết)

Category
 └─ 1..* Products                 (Một danh mục có nhiều sản phẩm)
       └─ 1..* ProductImages      (Một sản phẩm có nhiều ảnh)

Coupon
 ├─ 1..* CouponUsages              (Một coupon được dùng nhiều lần)
 │     ├─ 1 User                  (Mỗi lần dùng thuộc về 1 user)
 │     └─ 1 Order                 (Mỗi lần dùng gắn với 1 đơn hàng)
 └─ 0..* Orders (CouponId)        (Một coupon có thể được áp dụng cho nhiều đơn - optional)

NewsCategory
 └─ 1..* News                      (Một danh mục tin có nhiều bài viết)
       └─ 1 User (Author)          (Mỗi bài viết có 1 tác giả)
```

### 8.1. Các mối quan hệ quan trọng cần nhớ

1. **User → Orders → OrderDetails → Product**:  
   Luồng từ người dùng đến sản phẩm trong đơn hàng. Mỗi đơn hàng chứa nhiều dòng sản phẩm, mỗi dòng tham chiếu đến một sản phẩm.

2. **Category → Products → ProductImages**:  
   Cấu trúc phân cấp: Danh mục chứa sản phẩm, sản phẩm có nhiều ảnh.

3. **Coupon → CouponUsages → Order**:  
   Một coupon có thể được sử dụng nhiều lần (mỗi lần ghi lại trong CouponUsages), và mỗi lần sử dụng gắn với một đơn hàng.

4. **User → CartItems → Product**:  
   Giỏ hàng của người dùng chứa nhiều mục, mỗi mục tham chiếu đến một sản phẩm.

---

Nếu bạn cần, có thể tiếp tục tạo **sơ đồ ER (Entity-Relationship)** bằng công cụ ngoài (SQL Server Diagram, draw.io, PlantUML…) dựa trên mô tả này; hoặc tôi có thể sinh ra mã PlantUML để bạn copy vào bất kỳ tool UML nào. 

---

## 9. Sơ đồ ER (Entity-Relationship) bằng PlantUML

### 9.1. Hướng dẫn sử dụng

Đoạn mã dưới đây sử dụng cú pháp **PlantUML** để mô tả các bảng và mối quan hệ chính trong database. 

**Cách sử dụng:**
1. Copy toàn bộ block code `plantuml` bên dưới (từ `@startuml` đến `@enduml`).
2. Dán vào một trong các công cụ sau:
   - **Online**: [PlantUML Online Server](http://www.plantuml.com/plantuml) - paste code và xem sơ đồ
   - **VS Code**: Cài extension "PlantUML" và preview trực tiếp trong editor
   - **Draw.io**: Import PlantUML code (File → Import → PlantUML)
   - **IntelliJ IDEA / Rider**: Cài plugin PlantUML integration
3. Sơ đồ sẽ tự động render thành hình ảnh ER diagram với các bảng và mối quan hệ.

**Lưu ý:** Sơ đồ này chỉ hiển thị các bảng và quan hệ chính. Để xem chi tiết đầy đủ, tham khảo các phần mô tả ở trên.

```plantuml
@startuml
!theme plain

' ==== ENTITY KHAI BÁO ====
entity "User (AspNetUsers)" as User {
  * Id : string <<PK>>
  --
  UserName : string
  Email : string
  FullName : string
  Address : string
  PhoneNumber : string
  IsDeleted : bool
}

entity "Category" as Category {
  * Id : int <<PK>>
  --
  Name : string
  Slug : string
  IsActive : bool
  IsDeleted : bool
}

entity "Product" as Product {
  * Id : int <<PK>>
  --
  Name : string
  Slug : string
  Price : decimal
  DiscountPrice : decimal?
  Stock : int
  CategoryId : int <<FK>>
  IsActive : bool
  IsFeatured : bool
  IsDeleted : bool
}

entity "ProductImage" as ProductImage {
  * Id : int <<PK>>
  --
  ProductId : int <<FK>>
  ImageUrl : string
  DisplayOrder : int
  IsPrimary : bool
  IsDeleted : bool
}

entity "CartItem" as CartItem {
  * Id : int <<PK>>
  --
  UserId : string <<FK>>
  ProductId : int <<FK>>
  SessionId : string
  Quantity : int
  UnitPrice : decimal
  IsDeleted : bool
}

entity "Order" as [Order] {
  * Id : int <<PK>>
  --
  OrderNumber : string
  UserId : string <<FK>>
  CouponId : int? <<FK>>
  SubTotal : decimal
  ShippingFee : decimal
  Total : decimal
  DiscountAmount : decimal
  Status : string
  IsDeleted : bool
}

entity "OrderDetail" as OrderDetail {
  * Id : int <<PK>>
  --
  OrderId : int <<FK>>
  ProductId : int <<FK>>
  ProductName : string
  UnitPrice : decimal
  Quantity : int
  Total : decimal
}

entity "Payment" as Payment {
  * Id : int <<PK>>
  --
  OrderId : int <<FK>>
  PaymentMethod : string
  Amount : decimal
  Status : string
  TransactionId : string
  IsDeleted : bool
}

entity "OrderStatusHistory" as OrderStatusHistory {
  * Id : int <<PK>>
  --
  OrderId : int <<FK>>
  OldStatus : string
  NewStatus : string
  ChangedBy : string
  ChangedAt : datetime
}

entity "Coupon" as Coupon {
  * Id : int <<PK>>
  --
  Code : string
  DiscountType : string
  DiscountValue : decimal
  MinimumOrderAmount : decimal?
  IsActive : bool
  IsDeleted : bool
}

entity "CouponUsage" as CouponUsage {
  * Id : int <<PK>>
  --
  CouponId : int <<FK>>
  UserId : string <<FK>>
  OrderId : int <<FK>>
  DiscountAmount : decimal
  IsDeleted : bool
}

entity "Banner" as Banner {
  * Id : int <<PK>>
  --
  ImageUrl : string
  LinkUrl : string
  DisplayOrder : int
  IsActive : bool
  IsDeleted : bool
}

entity "NewsCategory" as NewsCategory {
  * Id : int <<PK>>
  --
  Name : string
  Slug : string
  IsActive : bool
  IsDeleted : bool
}

entity "News" as News {
  * Id : int <<PK>>
  --
  Title : string
  Slug : string
  CategoryId : int <<FK>>
  AuthorId : string <<FK>>
  IsPublished : bool
  IsFeatured : bool
  IsDeleted : bool
}

entity "UserTwoFactor" as UserTwoFactor {
  * Id : int <<PK>>
  --
  UserId : string <<FK>>
  SecretKey : string
  Method : string
}

entity "LoginAttempt" as LoginAttempt {
  * Id : int <<PK>>
  --
  UserId : string <<FK>>
  Username : string
  IpAddress : string
  IsSuccessful : bool
  AttemptAt : datetime
}

' ==== RELATIONSHIPS ====

Category ||--o{ Product : "1 Category\nN Products"
Product ||--o{ ProductImage : "1 Product\nN Images"

User ||--o{ CartItem : "1 User\nN CartItems"
Product ||--o{ CartItem : "1 Product\nN CartItems"

User ||--o{ [Order] : "1 User\nN Orders"
[Order] ||--o{ OrderDetail : "1 Order\nN OrderDetails"
Product ||--o{ OrderDetail : "1 Product\nN OrderDetails"

[Order] ||--o{ Payment : "1 Order\nN Payments"
[Order] ||--o{ OrderStatusHistory : "1 Order\nN StatusHistories"

Coupon ||--o{ CouponUsage : "1 Coupon\nN CouponUsages"
User ||--o{ CouponUsage : "1 User\nN CouponUsages"
[Order] ||--o{ CouponUsage : "1 Order\nN CouponUsages"

Coupon ||--o{ [Order] : "1 Coupon\nN Orders (optional)"

User ||--o{ News : "1 User\nN News (Author)"
NewsCategory ||--o{ News : "1 Category\nN News"

User ||--|| UserTwoFactor : "1 User\n1 TwoFactor"
User ||--o{ LoginAttempt : "1 User\nN LoginAttempts"

@enduml
```

---

## 10. Tóm tắt và lưu ý quan trọng

### 10.1. Các điểm cần nhớ khi làm việc với database

1. **Soft Delete là mặc định:**
   - Hầu hết các bảng đều có cột `IsDeleted` và QueryFilter tự động ẩn bản ghi đã xóa.
   - Khi "xóa" trong code, chỉ set `IsDeleted = true`, không dùng `Remove()`.

2. **Snapshot data trong Orders:**
   - Thông tin khách hàng và sản phẩm trong `Orders` và `OrderDetails` là snapshot tại thời điểm đặt hàng.
   - Không nên cập nhật thông tin này sau khi đơn hàng đã được tạo.

3. **Quan hệ Restrict vs Cascade:**
   - **Restrict**: Không cho phép xóa nếu còn tham chiếu (ví dụ: Product → OrderDetails).
   - **Cascade**: Tự động xóa các bản ghi con khi xóa bản ghi cha (ví dụ: Order → OrderDetails).

4. **Foreign Key nullable:**
   - Một số FK có thể `null` (ví dụ: `CouponId` trong `Orders`, `UserId` trong `CartItems`).
   - Luôn kiểm tra `null` trước khi truy cập navigation property.

### 10.2. Các bảng Identity (ASP.NET Core Identity)

Ngoài các bảng đã mô tả, hệ thống còn sử dụng các bảng Identity chuẩn của ASP.NET Core:
- `AspNetUsers` - Bảng người dùng (entity `User` đã được mở rộng)
- `AspNetRoles` - Bảng vai trò (Admin, Staff, Customer)
- `AspNetUserRoles` - Bảng liên kết User-Role (many-to-many)
- `AspNetUserClaims` - Claims của user
- `AspNetUserLogins` - Thông tin đăng nhập bên ngoài (OAuth)
- `AspNetUserTokens` - Tokens cho 2FA và recovery

Các bảng này được quản lý tự động bởi ASP.NET Core Identity và không cần can thiệp trực tiếp.

### 10.3. Cập nhật tài liệu

Khi có thay đổi về schema (thêm bảng, thêm cột, thay đổi quan hệ), hãy cập nhật:
1. File migration trong `Data/Migrations`
2. Entity class trong `Models/Entities`
3. Cấu hình Fluent API trong `ApplicationDbContext.OnModelCreating`
4. **File tài liệu này** (`DATABASE_SCHEMA.md`)

---

> **Tài liệu này được cập nhật lần cuối:** Dựa trên cấu trúc hiện tại của dự án PickleBallStore.  
> **Phiên bản:** 1.0  
> **Người duy trì:** Development Team

