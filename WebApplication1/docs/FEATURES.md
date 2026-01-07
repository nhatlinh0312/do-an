## Danh sách chức năng dự án PickleBallStore

Tài liệu này liệt kê **toàn bộ chức năng chính** của dự án, chia thành hai nhóm:

- **Chức năng Admin (khu vực quản trị – `Areas/Admin`)**
- **Chức năng Người dùng/Khách hàng (khu vực khách – `Areas/Customer`)**

Mục tiêu: giúp bạn nhìn nhanh scope hệ thống, dễ trao đổi với team BA/PM hoặc lên kế hoạch mở rộng.

---

## 1. Nhóm chức năng Admin

> Tất cả chức năng Admin đều yêu cầu đăng nhập với **role `Admin` hoặc `Staff`**  
> (riêng phần quản lý người dùng chỉ cho phép `Admin`).

### 1.1. Dashboard quản trị

- **Màn hình tổng quan (Dashboard)**
  - Thống kê:
    - Tổng doanh thu.
    - Tổng số đơn hàng thành công.
    - Tổng số khách hàng.
    - Tổng số sản phẩm.
  - Danh sách:
    - Đơn hàng gần đây.
    - Người dùng mới đăng ký.
  - Biểu đồ:
    - Doanh thu theo từng tháng trong năm hiện tại.
  - Dữ liệu được cache theo key (DashboardStats, DashboardRecentOrders, …) để tăng hiệu năng.

### 1.2. Quản lý sản phẩm (`ProductsController`)

- **Danh sách sản phẩm**
  - Hiển thị theo phân trang.
  - Hiển thị các thông tin: tên, danh mục, giá, giá giảm, tồn kho, trạng thái kích hoạt, “xu hướng”.
  - Lọc theo trạng thái xóa (mặc định bỏ qua `IsDeleted` nhờ QueryFilter).
  - Hỗ trợ **filter/sort nâng cao**:
    - Theo danh mục (`categorySlug`), theo cờ `IsFeatured`.
    - Tìm kiếm theo tên/mô tả (`search`).
    - Lọc theo khoảng giá (`minPrice`, `maxPrice`) dựa trên `(DiscountPrice ?? Price)`.
    - Lọc theo thương hiệu (`brand`).
    - Sắp xếp theo tên, giá, mới nhất.

- **Thêm sản phẩm**
  - Nhập các thông tin:
    - Tên, slug (tự nhập hoặc tự sinh).
    - Mô tả (HTML).
    - Giá gốc, giá giảm (có validate giá giảm ≤ giá gốc).
    - Tồn kho, thương hiệu, trọng lượng, kích thước grip, chất liệu.
    - Danh mục.
    - Cờ `IsActive`, `IsFeatured`.
  - Upload nhiều ảnh:
    - Upload lên Cloudinary.
    - Lưu `ImageUrl`, `DisplayOrder`, `IsPrimary`, `AltText`.
    - Validate số lượng ảnh, dung lượng, định dạng.

- **Sửa sản phẩm**
  - Cập nhật toàn bộ thông tin trên.
  - Thêm mới ảnh hoặc xóa ảnh cũ:
    - Xóa ảnh: xóa trên Cloudinary (nếu có `CloudinaryPublicId`) và xóa record.
  - Cập nhật giá, tồn kho, trạng thái kích hoạt, “xu hướng”.

- **Xóa sản phẩm**
  - Soft delete:
    - Set `IsDeleted = true`.
    - Set `IsActive = false`.
  - Không xóa khỏi DB → có thể phục hồi logic hoặc dùng cho báo cáo.

- **Đánh dấu sản phẩm xu hướng (flash sale / featured)**
  - Bật/tắt cờ `IsFeatured` qua AJAX (`ToggleFlashSale`).
  - Dùng để hiển thị ở trang Home phía Customer.

### 1.3. Quản lý danh mục (`CategoriesController`)

- Xem danh sách danh mục (phân trang).
- Thêm/sửa/xóa danh mục:
  - `Name`, `Slug`, `Description`, `IsActive`, `DisplayOrder`.
  - Xóa là soft delete (`IsDeleted`).
- Danh mục được dùng ở:
  - Admin – chọn category cho sản phẩm.
  - Customer – filter theo `/category/{slug}`.

### 1.4. Quản lý đơn hàng (`OrdersController`)

- **Danh sách đơn hàng**
  - Phân trang, filter:
    - Theo trạng thái (`Pending`, `Confirmed`, `Processing`, `Shipped`, `Delivered`, `Returned`, `Refunded`, `Cancelled`…).
    - Theo khoảng ngày đặt (`dateFrom`, `dateTo`).
    - Theo từ khóa (`OrderNumber`, tên khách, email, số điện thoại).

- **Xem chi tiết đơn**
  - Thông tin đơn:
    - Mã đơn, khách hàng, địa chỉ, tổng tiền, trạng thái.
  - Danh sách sản phẩm trong đơn (OrderDetails).
  - Thông tin thanh toán (`Payments`).

- **Các hành động cập nhật trạng thái đơn (qua AJAX)**
  - `Confirm` – xác nhận đơn (Pending → Confirmed).
  - `Processing` – chuyển sang **Đang xử lý**.
  - `Shipped` – chuyển sang **Đã giao vận**.
  - `Delivered` – chuyển sang **Đã giao hàng** + cập nhật Payment (Success nếu COD).
  - `Returned` – chuyển sang **Đã hoàn trả**.
  - `Refunded` – chuyển sang **Đã hoàn tiền** + cập nhật trạng thái Payment.
  - `Cancel` – hủy đơn (Status = Cancelled, Payment về Pending).
  - `Delete` – soft delete (IsDeleted = true).

- **Lịch sử trạng thái đơn (`History`)**
  - Xem bảng `OrderStatusHistory`:
    - OrderNumber, OldStatus, NewStatus, ChangedBy, ChangedAt, Note.
  - Filter theo từ khóa, trạng thái, khoảng ngày.
  - Resolve `ChangedBy` sang tên hiển thị user (FullName/Email).

- **Gợi ý tìm kiếm đơn (`GetSearchSuggestions`)**
  - Trả về đề xuất khi nhập term: mã đơn, tên khách, email, số điện thoại.
  - Dùng cho ô search autocomplete ở Admin.

### 1.5. Quản lý mã giảm giá (`CouponsController`)

- Danh sách mã giảm:
  - Code, Name, mô tả.
  - Kiểu giảm (Percentage/Fixed).
  - Giá trị giảm, giảm tối đa.
  - Đơn tối thiểu, ngày bắt đầu/kết thúc.
  - Số lần dùng tổng + mỗi user, trạng thái kích hoạt.

- Thêm/sửa mã giảm:
  - Tạo rule chi tiết (vd: “Giảm 10% tối đa 100k cho đơn từ 200k”, “Giảm 50k cho đơn từ 500k”…).

- Xóa mã giảm:
  - Soft delete (`IsDeleted = true`), giữ lịch sử `CouponUsage`.

### 1.6. Quản lý người dùng (`UsersController`) – **chỉ Admin**

- **Danh sách khách hàng (`Index`)**
  - Chỉ hiện user có role `Customer`, paginate và search theo Email/FullName.
  - Hiển thị thêm các thông tin bảo mật: trạng thái 2FA (nếu có record `UserTwoFactor`), số lần đăng nhập thất bại trong 24h gần nhất dựa trên `LoginAttempt`.

- **Danh sách admin/staff (`Administrators`)**
  - Chỉ hiện user có role `Admin` hoặc `Staff`.
  - Hiển thị role hiện tại, trạng thái khóa, thông tin 2FA và thống kê login gần đây tương tự `Index`.

- **Xem chi tiết user (`Details`)**
  - Thông tin cơ bản: Email, FullName, Phone, Role, IsBlocked, CreatedAt, LastLoginAt.

- **Tạo user mới (`Create`)**
  - Form nhập: FullName, Email, Phone, Role (Customer/Staff/Admin), IsBlocked.
  - Gửi POST bằng **AJAX**, trả về JSON (success/message/errors) để UI hiển thị bằng SweetAlert/toast.
  - Validate nâng cao:
    - Email format (qua `InputValidationHelper.ValidateEmail`).
    - Số điện thoại (theo chuẩn Việt Nam).
    - Tên (không chứa ký tự lạ, độ dài hợp lý).
  - Tạo `User` với:
    - `EmailConfirmed = true`.
    - `Password` random 12 ký tự an toàn (`PasswordGenerator.GenerateRandomPassword`).
    - `LockoutEnabled = true`, `MustChangePassword = true` để bắt buộc đổi mật khẩu khi lần đầu truy cập khu vực Admin.
  - Gán role tương ứng, tùy chọn khóa luôn nếu admin tick `IsBlocked`.
  - Gửi email HTML:
    - Chào mừng, thông tin đăng nhập, mật khẩu tạm (không log plaintext).
    - Nhắc người dùng **phải đổi mật khẩu ngay** sau khi đăng nhập lần đầu.

- **Sửa user (`Edit`)**
  - Cập nhật FullName, Email, Phone, Role, IsBlocked.
  - Sanitize & validate giống phần tạo.
  - Log lại thay đổi (old/new email/name).

- **Xóa user (`DeleteConfirmed`)**
  - Soft delete: `IsDeleted = true`, set `LockoutEnd` rất xa (năm 2099) và `AccessFailedCount = 5`.
  - Bảo vệ:
    - Không cho admin xóa chính mình.
  - Trả kết quả JSON cho UI (kết hợp SweetAlert2).

- **Khóa/Mở khóa user (`ToggleLockout`)**
  - isLocked = true:
    - Set `LockoutEnd` năm 2099.
    - `AccessFailedCount = 5`.
  - isLocked = false:
    - Reset `LockoutEnd` về năm 2000.
    - `AccessFailedCount = 0`.
  - Bảo vệ: không cho admin khóa chính mình.

### 1.7. Quản lý nội dung khác

- **Banners** – quản lý banner hiển thị trên Home (ảnh, link, thứ tự, active).
- **News & NewsCategory** – quản lý bài viết/tin tức:
  - Tạo/sửa/xóa bài viết (Title, Slug, Content, Category, Thumbnail, IsPublished, IsFeatured).
  - Phân loại bài viết theo category.
- **Trash** – xem & thao tác với dữ liệu soft delete (tùy code hiện tại).
- **Profile** – chỉnh sửa thông tin admin/staff (nếu đã cài).

---

## 2. Nhóm chức năng Người dùng/Khách hàng

> Người dùng (Customer) có thể truy cập nhiều trang mà không cần login,  
> nhưng các chức năng liên quan tới **mua hàng, lịch sử đơn** yêu cầu đăng nhập.

### 2.1. Trang chủ & xem sản phẩm

- **Trang chủ (`Home/Index`)**
  - Carousel banner (nhiều banner).
  - Section “Sản Phẩm Xu Hướng”:
    - Lấy sản phẩm có `IsFeatured = true`, hiển thị card đẹp với giá, giá giảm, badge phần trăm giảm.
  - Section “Mã Giảm Giá Đang Áp Dụng”:
    - Danh sách coupon đang active/public, hiển thị dạng card.
    - Nút **“Sao chép mã”**: copy code vào clipboard, thông báo bằng SweetAlert2.
  - Section “Sản Phẩm Khác”:
    - Các sản phẩm còn lại, phân trang hoặc limit.
  - Section features (miễn phí ship, đổi trả dễ dàng, bảo hành uy tín…).

- **Danh sách sản phẩm (`Products/Index`)**
  - Filter & sort:
    - Theo danh mục (qua `categorySlug`).
    - Sắp xếp: mới nhất, tên A-Z/Z-A, giá thấp-cao, cao-thấp.
  - Phân trang (sử dụng `ProductListViewModel`).
  - Card sản phẩm:
    - Ảnh, tên, giá/giá giảm, badge phần trăm giảm.
    - Nút **Mua ngay** và **Thêm vào giỏ** (AJAX).

- **Chi tiết sản phẩm (`ProductDetails/Index`)**
  - Ảnh lớn + dải thumbnail ngang bên dưới.
  - Mô tả sản phẩm (accordion “Mô tả sản phẩm”).
  - Thông tin: thương hiệu, trọng lượng, kích thước grip, chất liệu.
  - Chọn số lượng, thêm vào giỏ, mua ngay.
  - Section “Sản Phẩm Liên Quan”.

### 2.2. Quản lý giỏ hàng

- **Giỏ hàng (`CartItemsController` + View tương ứng)**
  - Thêm sản phẩm vào giỏ từ:
    - Trang Home.
    - Danh sách Products.
    - Trang ProductDetails.
  - Cập nhật số lượng + xóa item bằng AJAX, tính lại tổng tiền, số lượng, coupon đang áp dụng theo thời gian thực.
  - Hỗ trợ:
    - Giỏ cho user chưa login (theo `SessionId`, lưu trong DB).
    - Khi user đăng nhập:
      - Nếu user **chưa có** cart trong DB → `CartService.MergeCartAsync` chuyển cart theo `SessionId` sang `UserId` (kiểm tra lại tồn kho, trạng thái sản phẩm, giá mới).
      - Nếu user **đã có** cart trong DB → **không cộng dồn** sản phẩm từ giỏ guest; các item guest sẽ bị xóa để tránh làm rối/nhồi thêm sản phẩm cũ không mong muốn.

### 2.3. Checkout & thanh toán

- **Màn hình Checkout (`Checkout/Index`) – yêu cầu login**
  - Hiển thị danh sách sản phẩm đã chọn thanh toán (`SelectedCartItemIds`).
  - Form thông tin nhận hàng:
    - Họ tên, email, số điện thoại, địa chỉ.
  - Tóm tắt đơn hàng:
    - Tạm tính (SubTotal).
    - Giảm giá (nếu có coupon).
    - Tổng tiền.
  - Lựa chọn phương thức thanh toán:
    - COD (thanh toán khi nhận hàng).
    - VNPAY (thanh toán online).
  - Cho phép nhập mã giảm giá & áp dụng.

- **Nhập mã giảm giá**
  - Gửi request AJAX áp dụng mã (ở giỏ, checkout) → nhận lại mức giảm, cập nhật UI theo thời gian thực.
  - Validate: hạn sử dụng, số lần dùng, điều kiện đơn tối thiểu, user đã dùng trước đó.

- **Xử lý `PlaceOrder`**
  - Validate form + dữ liệu business (tồn kho, mã giảm, tổng tiền).
  - Tính toán:
    - `SubTotal` = sum(UnitPrice * Quantity).
    - `Discount` từ coupon (gọi `ICouponService.ValidateCouponAsync`).
    - `Total` = SubTotal + ShippingFee - Discount.
  - Tạo Order, OrderDetails, Payment.
  - Với COD:
    - Trừ tồn kho ngay.
    - Xóa CartItems liên quan.
    - Giữ Payment ở trạng thái Pending/Success tùy `OrderSuccess` (hiện code set Success luôn để test).
  - Với VNPAY:
    - Tạo Payment Pending.
    - Redirect sang `Vnpay/CreatePaymentUrl`.

- **Trang “Đặt hàng thành công” (`Checkout/OrderSuccess`)**
  - Hiển thị:
    - Số đơn, danh sách sản phẩm, tổng tiền.
    - Thông tin thanh toán.
  - Cập nhật Order/Payment nếu cần (ví dụ đánh dấu thành công COD).

### 2.4. Mã giảm giá cho khách (`CouponHistoryController` + Home)

- **Mã giảm giá đang áp dụng (trên Home)**
  - Người dùng có thể copy code, sau đó dán vào giỏ/checkout.

- **Lịch sử mã giảm giá (`CouponHistory/Index`)**
  - Hiển thị các coupon user đã dùng:
    - Code, tên, mô tả, số tiền giảm, đơn tối thiểu, thời gian sử dụng.
  - Phân trang, giao diện UI đẹp.

### 2.5. Lịch sử đơn hàng (`OrderHistory/Index`)

- Yêu cầu đăng nhập (controller tự check `UserId`).
- Hiển thị danh sách đơn của **user hiện tại**:
  - Mã đơn, ngày đặt, tổng tiền, trạng thái.
  - Link vào chi tiết (nếu có view chi tiết riêng).

### 2.6. Tin tức & nội dung

- **Danh sách tin (`Customer/News`)**
  - Hiển thị các bài viết đã publish (`IsPublished = true`).
  - Có thể filter theo `NewsCategory`.

- **Chi tiết tin (`News/Details` nếu có)**
  - Tiêu đề, nội dung HTML, ngày đăng, tác giả.
  - Tăng `ViewCount` khi xem.

### 2.7. Đăng nhập / Đăng ký / Quên mật khẩu (Identity UI)

- Sử dụng Razor Pages mặc định của **Identity**:
  - `/Identity/Account/Login`
  - `/Identity/Account/Register`
  - `/Identity/Account/ForgotPassword`
  - `/Identity/Account/Manage` (thay đổi mật khẩu, 2FA… nếu bật)
- Được cấu hình để:
  - Yêu cầu xác minh email trước khi đăng nhập.
  - Áp dụng chính sách mật khẩu mạnh.

### 2.8. Email & giao tiếp người dùng

- **Gửi email xác thực đăng ký**
  - Khi user đăng ký mới, hệ thống gửi email xác nhận với link kích hoạt.
- **Gửi email quên mật khẩu / đặt lại mật khẩu**
  - Form “Forgot Password” nhận email → gửi link reset (token) hợp lệ.
- **Gửi email đổi mật khẩu sau khi admin tạo tài khoản**
  - Khi admin tạo user mới (customer/staff/admin), hệ thống gửi email chứa mật khẩu tạm và hướng dẫn đăng nhập an toàn.
- **Thông báo đơn hàng thành công**
  - Sau khi đặt COD/VNPAY thành công, email cảm ơn + mã đơn có thể được gửi (nếu bật).


---

## 3. Tóm tắt

Tổng thể, dự án hiện có:

- Một **backend admin** đầy đủ:
  - Quản lý sản phẩm, danh mục, đơn hàng (với full life-cycle & history), mã giảm giá, người dùng, nội dung.
- Một **frontend khách hàng** hoàn chỉnh:
  - Duyệt sản phẩm, giỏ hàng, checkout COD/VNPAY, xem lịch sử đơn và lịch sử coupon, đọc tin tức.
- Hệ thống **phân quyền** rõ ràng giữa `Admin` / `Staff` / `Customer` và hỗ trợ **soft delete**, **audit log** (OrderStatusHistory, LoginAttempt).

File này nên được cập nhật mỗi khi bạn thêm module mới (ví dụ: đánh giá sản phẩm, wishlist, chat support…) để giữ cái nhìn tổng quan luôn chính xác. 


