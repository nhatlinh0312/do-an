using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using WebApplication1.Data;

namespace WebApplication1.Areas.Customer.Controllers
{
    [Area("Customer")]
    [Authorize]
    public class OrderHistoryController : Controller
    {
        private readonly ApplicationDbContext _context;
        
        private readonly ILogger<OrderHistoryController> _logger;

        public OrderHistoryController(ApplicationDbContext context, ILogger<OrderHistoryController> logger)
        {
            _context = context;
            _logger = logger;
        }

        public async Task<IActionResult> Index()
        {
            var userId = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
            if (string.IsNullOrEmpty(userId))
            {
                return RedirectToPage("/Account/Login", new { area = "Identity" });
            }

            var orders = await _context.Orders
                .Include(o => o.OrderDetails)
                .Include(o => o.Payments)
                .Where(o => o.UserId == userId && !o.IsDeleted)
                .OrderByDescending(o => o.OrderDate)
                .ToListAsync();

            return View(orders);
        }

        public async Task<IActionResult> Details(int id)
        {
            var userId = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
            if (string.IsNullOrEmpty(userId))
            {
                return RedirectToPage("/Account/Login", new { area = "Identity" });
            }

            var order = await _context.Orders
                .Include(o => o.OrderDetails)
                    .ThenInclude(od => od.Product)
                .Include(o => o.Payments)
                .Include(o => o.User)
                .FirstOrDefaultAsync(o => o.Id == id && o.UserId == userId && !o.IsDeleted);

            if (order == null)
            {
                TempData["ErrorMessage"] = "Không tìm thấy đơn hàng";
                return RedirectToAction(nameof(Index));
            }

            return View(order);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CancelOrder(int id)
        {
            var userId = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
            if (string.IsNullOrEmpty(userId))
            {
                return Json(new { success = false, message = "Phiên đăng nhập hết hạn" });
            }

            var order = await _context.Orders
                .Include(o => o.OrderDetails)
                    .ThenInclude(od => od.Product)
                .FirstOrDefaultAsync(o => o.Id == id && o.UserId == userId && !o.IsDeleted);

            if (order == null)
            {
                return Json(new { success = false, message = "Không tìm thấy đơn hàng" });
            }

            if (order.Status != "Pending" && order.Status != "Success")
            {
                return Json(new { success = false, message = "Chỉ có thể hủy đơn hàng đang chờ duyệt" });
            }

            try
            {
                var payment = await _context.Payments
                    .FirstOrDefaultAsync(p => p.OrderId == order.Id);

                var orderDetails = order.OrderDetails ?? new List<Models.Entities.OrderDetail>();
                
                var shouldRestoreStock = payment != null && 
                    (payment.PaymentMethod == "COD" || payment.Status == "Success");

                order.Status = "Cancelled";
                order.UpdatedAt = DateTime.Now;

                if (shouldRestoreStock)
                {
                    foreach (var detail in orderDetails)
                    {
                        if (detail.Product != null)
                        {
                            detail.Product.Stock += detail.Quantity;
                            _context.Products.Update(detail.Product);
                        }
                    }
                    var paymentMethod = payment?.PaymentMethod ?? "N/A";
                    var paymentStatus = payment?.Status ?? "Unknown";
                    _logger.LogInformation($"Restoring stock for cancelled order {order.OrderNumber} - PaymentMethod: {paymentMethod}, PaymentStatus: {paymentStatus}");
                }
                else
                {
                    _logger.LogInformation($"Skipping stock restoration for cancelled order {order.OrderNumber} - Stock was not deducted");
                }

                if (payment != null)
                {
                    payment.Status = "Cancelled";
                    payment.UpdatedAt = DateTime.Now;
                    _context.Payments.Update(payment);
                }

                _context.Orders.Update(order);
                await _context.SaveChangesAsync();

                _logger.LogInformation($"Order {order.OrderNumber} cancelled by user {userId}");

                return Json(new { success = true, message = "Hủy đơn hàng thành công" });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, $"Error cancelling order {id}");
                return Json(new { success = false, message = "Có lỗi xảy ra khi hủy đơn hàng" });
            }
        }
    }
}
