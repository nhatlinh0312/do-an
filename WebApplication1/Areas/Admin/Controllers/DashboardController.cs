using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using WebApplication1.Areas.Admin.ViewModels;
using WebApplication1.Constants;
using WebApplication1.Data;
using WebApplication1.Models.Entities;

namespace WebApplication1.Areas.Admin.Controllers
{
    [Area("Admin")]
    [Authorize(Roles = "Admin,Staff")]
    public class DashboardController : Controller
    {
        private readonly ILogger<DashboardController> _logger;
        private readonly ApplicationDbContext _context;
        private readonly UserManager<User> _userManager;
        public DashboardController(
            ILogger<DashboardController> logger,
            ApplicationDbContext context,
            UserManager<User> userManager)
        {
            _logger = logger;
            _context = context;
            _userManager = userManager;
        }
        public async Task<IActionResult> Index()
        {
            try
            {
                _logger.LogInformation("Trang chủ Admin - loading live dashboard data");
                var stats = await GetDashboardStatistics();
                var recentOrders = GetRecentOrders();
                var monthlyRevenue = await GetMonthlyRevenueData();
                var recentUsers = await GetRecentUsersData();
                var dashboardViewModel = new DashboardViewModel
                {
                    TotalRevenue = stats.TotalRevenue,
                    TotalOrders = stats.TotalOrders,
                    TotalCustomers = stats.TotalCustomers,
                    TotalProducts = stats.TotalProducts,
                    RecentOrders = recentOrders,
                    MonthlyRevenue = monthlyRevenue,
                    RecentUsers = recentUsers
                };

                return View(dashboardViewModel);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error loading dashboard");
                TempData["Error"] = "Có lỗi xảy ra khi tải dashboard.";
                return View(new DashboardViewModel());
            }
        }
        [HttpGet]
        public async Task<JsonResult> GetDashboardData()
        {
            try
            {
                var stats = await GetDashboardStatistics();
                var data = new
                {
                    totalRevenue = stats.TotalRevenue,
                    totalOrders = stats.TotalOrders,
                    totalCustomers = stats.TotalCustomers,
                    totalProducts = stats.TotalProducts,
                    recentOrders = GetRecentOrders().Take(5).ToList(), 
                    chartData = await GetMonthlyRevenueData() 
                };

                return Json(new { success = true, data });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error getting dashboard data");
                return Json(new { success = false, message = "Lỗi khi lấy dữ liệu" });
            }
        }
        [HttpPost]
        public async Task<JsonResult> RefreshStatistics()
        {
            try
            {
                var statistics = await GetDashboardStatistics();
                var stats = new
                {
                    totalRevenue = statistics.TotalRevenue,
                    totalOrders = statistics.TotalOrders,
                    totalCustomers = statistics.TotalCustomers,
                    totalProducts = statistics.TotalProducts
                };

                return Json(new { success = true, stats });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error refreshing statistics");
                return Json(new { success = false, message = "Lỗi khi làm mới thống kê" });
            }
        }
        private List<RecentOrderViewModel> GetRecentOrders()
        {
            var recentOrders = _context.Orders
                .Include(o => o.OrderDetails)
                    .ThenInclude(od => od.Product) 
                .OrderByDescending(o => o.OrderDate) 
                .Take(5) 
                .AsEnumerable() 
                .Select(o =>
                {
                    var firstDetail = o.OrderDetails.FirstOrDefault();
                    var productName = firstDetail?.Product?.Name ?? firstDetail?.ProductName ?? "N/A";
                    return new RecentOrderViewModel
                    {
                        Id = o.OrderNumber, 
                        CustomerName = o.CustomerName,
                        ProductName = productName,
                        TotalAmount = o.Total,
                        Status = o.Status,
                        CreatedDate = o.OrderDate,
                        StatusBadgeClass = GetStatusBadgeClass(o.Status) 
                    };
                })
                .ToList();

            return recentOrders;
        }
        private string GetStatusBadgeClass(string status)
        {
            return status switch
            {
                "Pending" => "bg-warning", 
                "Success" => "bg-success", 
                "Cancelled" => "bg-danger", 
                _ => "bg-secondary" 
            };
        }
        private async Task<(decimal TotalRevenue, int TotalOrders, int TotalCustomers, int TotalProducts)> GetDashboardStatistics()
        {
            var completedStatuses = new[] { "Delivered", "Success" };
            var totalRevenue = await _context.Orders
                .Where(o => completedStatuses.Contains(o.Status))
                .SumAsync(o => (decimal?)o.Total) ?? 0; 
            var totalOrders = await _context.Orders
                .Where(o => completedStatuses.Contains(o.Status))
                .CountAsync();
            var customerRole = await _context.Roles.FirstOrDefaultAsync(r => r.Name == "Customer");

            int totalCustomers = 0;
            if (customerRole != null)
            {
                totalCustomers = await (
                    from ur in _context.UserRoles
                    join u in _context.Users on ur.UserId equals u.Id
                    where ur.RoleId == customerRole.Id 
                        && !u.IsDeleted 
                        && u.EmailConfirmed == true 
                        && (u.Email == null || !u.Email.Contains("@anonymized.local")) 
                    select u.Id
                ).Distinct().CountAsync(); 
            }
            var totalProducts = await _context.Products
                .Where(p => !p.IsDeleted)
                .CountAsync();

            return (totalRevenue, totalOrders, totalCustomers, totalProducts);
        }
        private async Task<List<decimal>> GetMonthlyRevenueData()
        {
            var currentYear = DateTime.Now.Year;
            var monthlyRevenue = new List<decimal>();
            var completedStatuses = new[] { "Delivered", "Success" };
            for (int month = 1; month <= 12; month++)
            {
                var revenue = await _context.Orders
                    .Where(o => completedStatuses.Contains(o.Status) &&
                                o.OrderDate.Year == currentYear &&
                                o.OrderDate.Month == month)
                    .SumAsync(o => (decimal?)o.Total) ?? 0; 
                monthlyRevenue.Add(revenue);
            }

            return monthlyRevenue; 
        }
        private async Task<List<RecentUserViewModel>> GetRecentUsersData()
        {
            var customerRole = await _context.Roles.FirstOrDefaultAsync(r => r.Name == "Customer");
            if (customerRole == null)
            {
                return new List<RecentUserViewModel>();
            }
            var recentUsers = await (
                from ur in _context.UserRoles
                join u in _context.Users on ur.UserId equals u.Id
                where ur.RoleId == customerRole.Id 
                    && !u.IsDeleted 
                    && u.EmailConfirmed == true 
                    && (u.Email == null || !u.Email.Contains("@anonymized.local")) 
                select u
            )
                .OrderByDescending(u => u.CreatedAt) 
                .Take(5) 
                .Select(u => new RecentUserViewModel
                {
                    Id = u.Id,
                    FullName = !string.IsNullOrEmpty(u.FullName) ? u.FullName : u.Email ?? "N/A",
                    Email = u.Email ?? "N/A",
                    CreatedAt = u.CreatedAt
                })
                .ToListAsync();

            return recentUsers;
        }
        [HttpGet]
        public async Task<JsonResult> GetWaitingOrders()
        {
            try
            {
                var waitingOrders = await _context.Orders
                    .Where(o => o.Status == "Pending")
                    .Include(o => o.OrderDetails)
                        .ThenInclude(od => od.Product) 
                    .OrderByDescending(o => o.OrderDate) 
                    .Select(o => new
                    {
                        id = o.Id,
                        orderNumber = o.OrderNumber,
                        customerName = o.CustomerName,
                        customerEmail = o.CustomerEmail,
                        customerPhone = o.CustomerPhone,
                        total = o.Total,
                        createdAt = o.OrderDate,
                        status = o.Status,
                        items = o.OrderDetails.Select(od => new
                        {
                            name = od.Product != null ? od.Product.Name : od.ProductName, 
                            quantity = od.Quantity,
                            unitPrice = od.UnitPrice
                        }).ToList()
                    })
                    .ToListAsync();

                return Json(new { success = true, data = waitingOrders });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error getting waiting orders");
                return Json(new { success = false, error = "Lỗi khi lấy dữ liệu" });
            }
        }
        [HttpGet]
        public async Task<JsonResult> GetRecentUsers()
        {
            try
            {
                var customerRole = await _context.Roles.FirstOrDefaultAsync(r => r.Name == "Customer");

                if (customerRole == null)
                {
                    return Json(new List<object>());
                }
                var recentUsers = await (
                    from ur in _context.UserRoles
                    join u in _context.Users on ur.UserId equals u.Id
                    where ur.RoleId == customerRole.Id 
                        && !u.IsDeleted 
                        && u.EmailConfirmed == true 
                        && (u.Email == null || !u.Email.Contains("@anonymized.local")) 
                    select u
                )
                    .OrderByDescending(u => u.CreatedAt) 
                    .Take(5) 
                    .Select(u => new
                    {
                        id = u.Id,
                        fullName = !string.IsNullOrEmpty(u.FullName) ? u.FullName : u.Email, 
                        email = u.Email,
                        createdAt = u.CreatedAt
                    })
                    .ToListAsync();
                return Json(recentUsers);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error getting recent users");
                return Json(new { error = "Lỗi khi lấy dữ liệu" });
            }
        }
        [HttpGet]
        public async Task<JsonResult> GetRevenueChartData(string month = "")
        {
            try
            {
                var monthlyRevenue = await GetMonthlyRevenueData();
                var data = new
                {
                    labels = new[] { "Tháng 1", "Tháng 2", "Tháng 3", "Tháng 4", "Tháng 5", "Tháng 6",
                                     "Tháng 7", "Tháng 8", "Tháng 9", "Tháng 10", "Tháng 11", "Tháng 12" },
                    values = monthlyRevenue,
                    months = new[] { 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12 }
                };

                return Json(data);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error getting chart data");
                return Json(new { error = "Lỗi khi lấy dữ liệu" });
            }
        }

    }
}