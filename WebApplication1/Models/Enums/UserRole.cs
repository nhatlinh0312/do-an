namespace WebApplication1.Models.Enums
{
    /// <summary>
    /// Vai trò của người dùng trong hệ thống
    /// </summary>
    public enum UserRole
    {
        /// <summary>
        /// Khách hàng - người dùng thông thường
        /// </summary>
        Customer = 0,
        
        /// <summary>
        /// Nhân viên - có quyền quản lý một số chức năng
        /// </summary>
        Staff = 1,
        
        /// <summary>
        /// Quản trị viên - có quyền cao nhất
        /// </summary>
        Admin = 2
    }
}