using System.ComponentModel.DataAnnotations;

namespace WebApplication1.Areas.Admin.ViewModels
{
    /// <summary>
    /// ViewModel cho thông tin người dùng, được sử dụng để hiển thị và chỉnh sửa thông tin user trong Admin area.
    /// ViewModel này chứa các thuộc tính cơ bản của user, thông tin bảo mật, và các computed properties
    /// để hiển thị dữ liệu đã được format (ngày tháng, trạng thái, vai trò).
    /// </summary>
    public class UserViewModel
    {
        /// <summary>
        /// ID duy nhất của người dùng (GUID string).
        /// </summary>
        public string? Id { get; set; }

        /// <summary>
        /// Họ và tên đầy đủ của người dùng.
        /// </summary>
        [Required(ErrorMessage = "Vui lòng nhập họ và tên")]
        public string FullName { get; set; } = string.Empty;

        /// <summary>
        /// Địa chỉ email của người dùng (cũng được dùng làm username).
        /// </summary>
        [Required(ErrorMessage = "Vui lòng nhập email")]
        [EmailAddress(ErrorMessage = "Email không hợp lệ")]
        public string Email { get; set; } = string.Empty;

        /// <summary>
        /// Số điện thoại của người dùng (tùy chọn).
        /// </summary>
        public string? PhoneNumber { get; set; }

        /// <summary>
        /// Vai trò của người dùng trong hệ thống (Admin, Staff, hoặc Customer).
        /// </summary>
        [Required(ErrorMessage = "Vui lòng chọn vai trò")]
        public string Role { get; set; } = "Customer";

        /// <summary>
        /// Cờ cho biết tài khoản có bị khóa (lockout) hay không.
        /// True nếu tài khoản bị khóa, False nếu tài khoản hoạt động bình thường.
        /// </summary>
        public bool IsBlocked { get; set; }

        /// <summary>
        /// Thời điểm tài khoản được tạo.
        /// </summary>
        public DateTime CreatedAt { get; set; }

        /// <summary>
        /// Thời điểm đăng nhập cuối cùng của người dùng (null nếu chưa từng đăng nhập).
        /// </summary>
        public DateTime? LastLoginAt { get; set; }

        /// <summary>
        /// Ngày tạo đã được format theo định dạng dd/MM/yyyy (ví dụ: "25/12/2024").
        /// </summary>
        public string CreatedAtFormatted => CreatedAt.ToString("dd/MM/yyyy");

        /// <summary>
        /// Thời điểm đăng nhập cuối cùng đã được format theo định dạng dd/MM/yyyy HH:mm,
        /// hoặc "Chưa đăng nhập" nếu chưa từng đăng nhập.
        /// </summary>
        public string LastLoginFormatted => LastLoginAt?.ToString("dd/MM/yyyy HH:mm") ?? "Chưa đăng nhập";

        /// <summary>
        /// Trạng thái tài khoản dạng text: "Bị khóa" hoặc "Hoạt động".
        /// </summary>
        public string Status => IsBlocked ? "Bị khóa" : "Hoạt động";

        // ========== Thông tin bảo mật ==========

        /// <summary>
        /// Cờ cho biết xác thực 2 yếu tố (2FA) có được bật cho tài khoản này hay không.
        /// </summary>
        public bool TwoFactorEnabled { get; set; }

        /// <summary>
        /// Phương thức 2FA được sử dụng (ví dụ: "TOTP", "SMS", "Email").
        /// Mặc định là "Chưa bật" nếu 2FA chưa được kích hoạt.
        /// </summary>
        public string TwoFactorMethod { get; set; } = string.Empty;

        /// <summary>
        /// Thời điểm đổi mật khẩu cuối cùng (null nếu chưa từng đổi mật khẩu).
        /// Được sử dụng để kiểm tra password expiration policy (ví dụ: yêu cầu đổi mật khẩu sau 6 tháng).
        /// </summary>
        public DateTime? LastPasswordChangedAt { get; set; }

        /// <summary>
        /// Thời điểm đổi mật khẩu cuối cùng đã được format theo định dạng dd/MM/yyyy HH:mm,
        /// hoặc "Chưa đổi mật khẩu" nếu chưa từng đổi mật khẩu.
        /// </summary>
        public string LastPasswordChangedDisplay =>
            LastPasswordChangedAt?.ToString("dd/MM/yyyy HH:mm") ?? "Chưa đổi mật khẩu";

        /// <summary>
        /// Số lần đăng nhập thất bại trong 24 giờ gần nhất.
        /// Thuộc tính này giúp admin dễ dàng nhận diện các tài khoản đang bị tấn công brute-force
        /// hoặc có hoạt động đăng nhập bất thường.
        /// </summary>
        public int FailedLoginCountLast24h { get; set; }

        // ========== Display Properties (Computed) ==========

        /// <summary>
        /// Tên hiển thị của vai trò bằng tiếng Việt.
        /// - "Admin" -> "Quản Trị Viên"
        /// - "Staff" -> "Nhân Viên"
        /// - "Customer" -> "Khách Hàng"
        /// - Mặc định: "Khách Hàng"
        /// </summary>
        public string RoleDisplay => Role switch
        {
            "Admin" => "Quản Trị Viên",
            "Staff" => "Nhân Viên",
            "Customer" => "Khách Hàng",
            _ => "Khách Hàng"
        };

        /// <summary>
        /// CSS class cho badge hiển thị vai trò (Bootstrap 5).
        /// - "Admin" -> "text-bg-danger" (màu đỏ)
        /// - "Staff" -> "text-bg-warning" (màu vàng)
        /// - "Customer" -> "text-bg-secondary" (màu xám)
        /// - Mặc định: "text-bg-secondary"
        /// </summary>
        public string RoleBadgeClass => Role switch
        {
            "Admin" => "text-bg-danger",
            "Staff" => "text-bg-warning",
            "Customer" => "text-bg-secondary",
            _ => "text-bg-secondary"
        };
    }

    /// <summary>
    /// ViewModel cho danh sách người dùng với phân trang và tìm kiếm.
    /// ViewModel này được sử dụng trong các trang Index và Administrators để hiển thị
    /// danh sách users kèm theo thông tin phân trang.
    /// </summary>
    public class UserListViewModel
    {
        /// <summary>
        /// Danh sách các UserViewModel để hiển thị trên trang hiện tại.
        /// </summary>
        public List<UserViewModel> Users { get; set; } = new();

        /// <summary>
        /// Số trang hiện tại (bắt đầu từ 1).
        /// </summary>
        public int CurrentPage { get; set; }

        /// <summary>
        /// Tổng số trang (được tính dựa trên TotalCount và PageSize).
        /// </summary>
        public int TotalPages { get; set; }

        /// <summary>
        /// Tổng số lượng users thỏa mãn điều kiện tìm kiếm (nếu có).
        /// </summary>
        public int TotalCount { get; set; }

        /// <summary>
        /// Số lượng users hiển thị trên mỗi trang (mặc định: 10).
        /// </summary>
        public int PageSize { get; set; } = 10;

        /// <summary>
        /// Từ khóa tìm kiếm (nếu có) để lọc users theo tên hoặc email.
        /// </summary>
        public string? SearchTerm { get; set; }
    }
}