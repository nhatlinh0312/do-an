using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;
using WebApplication1.Areas.Admin.ViewModels;
using WebApplication1.Constants;
using WebApplication1.Data;
using WebApplication1.Models.Entities;

namespace WebApplication1.Areas.Admin.Controllers
{
    [Area("Admin")]
    [Authorize(Roles = "Admin,Staff")]
    public class OrdersController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly ILogger<OrdersController> _logger;
        public OrdersController(ApplicationDbContext context, ILogger<OrdersController> logger)
        {
            _context = context;
            _logger = logger;
        }
        public async Task<IActionResult> Index(int page = 1, string status = "", string dateFrom = "", string dateTo = "", string search = "")
        {
            try
            {
                var pageSize = AppConstants.DefaultPageSize;
                var query = _context.Orders
                    .AsNoTracking() 
                    .Where(o => !o.IsDeleted) 
                    .AsQueryable();
                if (!string.IsNullOrEmpty(status))
                {
                    query = query.Where(o => o.Status == status);
                }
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
                if (!string.IsNullOrEmpty(dateTo))
                {
                    if (DateTime.TryParse(dateTo, out var toDate))
                    {
                        toDate = toDate.AddDays(1);
                        query = query.Where(o => o.OrderDate < toDate);
                    }
                    else
                    {
                        ModelState.AddModelError("dateTo", "Ngày kết thúc không hợp lệ. Vui lòng nhập đúng định dạng (dd/MM/yyyy hoặc yyyy-MM-dd).");
                    }
                }
                if (!string.IsNullOrWhiteSpace(search))
                {
                    var searchTerm = search.Trim();
                    query = query.Where(o => 
                        o.OrderNumber.Contains(searchTerm) || 
                        o.CustomerName.Contains(searchTerm) || 
                        o.CustomerEmail.Contains(searchTerm) || 
                        o.CustomerPhone.Contains(searchTerm)); 
                }
                var totalOrders = await query.CountAsync();
                var totalPages = (int)Math.Ceiling((double)totalOrders / pageSize);
                var orders = await query
                    .OrderByDescending(o => o.OrderDate) 
                    .Skip((page - 1) * pageSize)
                    .Take(pageSize)
                    .ToListAsync();
                var orderViewModels = orders.Select(o => new OrderViewModel
                {
                    Id = o.Id,
                    OrderNumber = o.OrderNumber,
                    UserId = o.UserId,
                    SubTotal = o.SubTotal,
                    ShippingFee = o.ShippingFee,
                    Total = o.Total,
                    Status = o.Status,
                    CustomerName = o.CustomerName,
                    CustomerEmail = o.CustomerEmail,
                    CustomerPhone = o.CustomerPhone,
                    ShippingAddress = o.ShippingAddress,
                    Note = o.Note,
                    OrderDate = o.OrderDate
                }).ToList();

            var viewModel = new OrderListViewModel
            {
                Orders = orderViewModels,
                CurrentPage = page,
                TotalPages = totalPages,
                TotalCount = totalOrders,
                PageSize = pageSize
            };

            return View(viewModel);
            }
            catch (Exception ex)
            {
                const int pageSize = 10; 
                _logger.LogError(ex, "Lỗi khi tải danh sách đơn hàng với page {Page}, status {Status}, dateFrom {DateFrom}, dateTo {DateTo}, search {Search}", 
                    page, status, dateFrom, dateTo, search);
                TempData["ErrorMessage"] = "Đã xảy ra lỗi khi tải danh sách đơn hàng. Vui lòng thử lại sau.";
                var emptyViewModel = new OrderListViewModel
                {
                    Orders = new List<OrderViewModel>(),
                    CurrentPage = 1,
                    TotalPages = 0,
                    TotalCount = 0,
                    PageSize = pageSize
                };
                return View(emptyViewModel);
            }
        }
        public async Task<IActionResult> Details(int? id)
        {
            try
            {
                if (id == null)
                {
                    _logger.LogWarning("Details action called with null id");
                    return NotFound();
                }

                var order = await _context.Orders
                    .Where(o => !o.IsDeleted) 
                    .Include(o => o.User)
                    .Include(o => o.OrderDetails)
                        .ThenInclude(od => od.Product)
                    .Include(o => o.Payments)
                    .FirstOrDefaultAsync(m => m.Id == id);

                if (order == null)
                {
                    _logger.LogWarning("Order with id {OrderId} not found or has been deleted", id);
                    TempData["ErrorMessage"] = "Không tìm thấy đơn hàng hoặc đơn hàng đã bị xóa.";
                    return RedirectToAction(nameof(Index));
                }

                return View(order);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Lỗi khi lấy thông tin đơn hàng với id {OrderId}", id);
                TempData["ErrorMessage"] = "Đã xảy ra lỗi khi tải thông tin đơn hàng. Vui lòng thử lại sau.";
                return RedirectToAction(nameof(Index));
            }
        }
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Confirm(int id)
        {
            try
            {
                var order = await _context.Orders
                    .Where(o => !o.IsDeleted) 
                    .Include(o => o.Payments)
                    .FirstOrDefaultAsync(o => o.Id == id);

                if (order == null)
                {
                    _logger.LogWarning("Attempted to confirm non-existent or deleted order with id {OrderId}", id);
                    return Json(new { success = false, message = "Không tìm thấy đơn hàng hoặc đơn hàng đã bị xóa" });
                }
                if (order.Status != "Pending" && order.Status != "Success") 
                {
                    return Json(new { success = false, message = "Chỉ có thể xác nhận đơn hàng đang ở trạng thái Chờ Duyệt" });
                }

                var oldStatus = order.Status;
                order.Status = "Confirmed";
                order.UpdatedAt = DateTime.Now;
                var payment = order.Payments.FirstOrDefault();
                if (payment != null)
                {
                    payment.Status = "Success";
                    payment.PaymentDate = DateTime.Now;
                    payment.UpdatedAt = DateTime.Now;
                }
                TrackStatusHistory(order, oldStatus, order.Status, "Đơn hàng đã được xác nhận bởi admin/staff");

                await _context.SaveChangesAsync();

                _logger.LogInformation("Order {OrderId} confirmed successfully", id);
                return Json(new { success = true, message = "Xác nhận đơn hàng thành công" });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Lỗi khi xác nhận đơn hàng với id {OrderId}", id);
                return Json(new { success = false, message = "Đã xảy ra lỗi khi xác nhận đơn hàng. Vui lòng thử lại sau." });
            }
        }
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Processing(int id)
        {
            try
            {
                var order = await _context.Orders
                    .Where(o => !o.IsDeleted) 
                    .FirstOrDefaultAsync(o => o.Id == id);

                if (order == null)
                {
                    _logger.LogWarning("Attempted to set processing status for non-existent or deleted order with id {OrderId}", id);
                    return Json(new { success = false, message = "Không tìm thấy đơn hàng hoặc đơn hàng đã bị xóa" });
                }

                var oldStatus = order.Status;
                if (order.Status != "Confirmed" && order.Status != "Success")
                {
                    return Json(new { success = false, message = "Chỉ có thể chuyển đơn hàng đã xác nhận sang trạng thái Đang Xử Lý" });
                }

                order.Status = "Processing";
                order.UpdatedAt = DateTime.Now;
                TrackStatusHistory(order, oldStatus, order.Status, "Đơn hàng đã được chuyển sang trạng thái Đang Xử Lý");
                await _context.SaveChangesAsync();

                _logger.LogInformation("Order {OrderId} set to Processing status", id);
                return Json(new { success = true, message = "Cập nhật trạng thái đơn hàng thành Đang Xử Lý" });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Lỗi khi cập nhật trạng thái đơn hàng {OrderId} sang Processing", id);
                return Json(new { success = false, message = "Đã xảy ra lỗi khi cập nhật trạng thái đơn hàng. Vui lòng thử lại sau." });
            }
        }
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Shipped(int id)
        {
            try
            {
                var order = await _context.Orders
                    .Where(o => !o.IsDeleted) 
                    .FirstOrDefaultAsync(o => o.Id == id);

                if (order == null)
                {
                    _logger.LogWarning("Attempted to set shipped status for non-existent or deleted order with id {OrderId}", id);
                    return Json(new { success = false, message = "Không tìm thấy đơn hàng hoặc đơn hàng đã bị xóa" });
                }

                var oldStatus = order.Status;
                if (order.Status != "Processing")
                {
                    return Json(new { success = false, message = "Chỉ có thể chuyển đơn hàng đang xử lý sang trạng thái Đã Giao Vận" });
                }

                order.Status = "Shipped";
                order.UpdatedAt = DateTime.Now;
                TrackStatusHistory(order, oldStatus, order.Status, "Đơn hàng đã được bàn giao cho đơn vị vận chuyển");
                await _context.SaveChangesAsync();

                _logger.LogInformation("Order {OrderId} set to Shipped status", id);
                return Json(new { success = true, message = "Cập nhật trạng thái đơn hàng thành Đã Giao Vận" });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Lỗi khi cập nhật trạng thái đơn hàng {OrderId} sang Shipped", id);
                return Json(new { success = false, message = "Đã xảy ra lỗi khi cập nhật trạng thái đơn hàng. Vui lòng thử lại sau." });
            }
        }
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Delivered(int id)
        {
            try
            {
                var order = await _context.Orders
                    .Where(o => !o.IsDeleted) 
                    .Include(o => o.Payments)
                    .FirstOrDefaultAsync(o => o.Id == id);

                if (order == null)
                {
                    _logger.LogWarning("Attempted to set delivered status for non-existent or deleted order with id {OrderId}", id);
                    return Json(new { success = false, message = "Không tìm thấy đơn hàng hoặc đơn hàng đã bị xóa" });
                }

                var oldStatus = order.Status;
                if (order.Status != "Shipped")
                {
                    return Json(new { success = false, message = "Chỉ có thể chuyển đơn hàng đã giao vận sang trạng thái Đã Giao Hàng" });
                }
                order.Status = "Delivered";
                order.UpdatedAt = DateTime.Now;
                var payment = order.Payments.FirstOrDefault();
                if (payment != null && payment.Status != "Success")
                {
                    payment.Status = "Success";
                    payment.PaymentDate = DateTime.Now;
                    payment.UpdatedAt = DateTime.Now;
                }
                TrackStatusHistory(order, oldStatus, order.Status, "Đơn hàng đã được giao thành công cho khách");

                await _context.SaveChangesAsync();

                _logger.LogInformation("Order {OrderId} set to Delivered status", id);
                return Json(new { success = true, message = "Cập nhật trạng thái đơn hàng thành Đã Giao Hàng" });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Lỗi khi cập nhật trạng thái đơn hàng {OrderId} sang Delivered", id);
                return Json(new { success = false, message = "Đã xảy ra lỗi khi cập nhật trạng thái đơn hàng. Vui lòng thử lại sau." });
            }
        }
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Returned(int id)
        {
            try
            {
                var order = await _context.Orders
                    .Where(o => !o.IsDeleted) 
                    .Include(o => o.Payments)
                    .Include(o => o.OrderDetails)
                        .ThenInclude(od => od.Product)
                    .FirstOrDefaultAsync(o => o.Id == id);

                if (order == null)
                {
                    _logger.LogWarning("Attempted to set returned status for non-existent or deleted order with id {OrderId}", id);
                    return Json(new { success = false, message = "Không tìm thấy đơn hàng hoặc đơn hàng đã bị xóa" });
                }

                var oldStatus = order.Status;
                if (order.Status != "Delivered" && order.Status != "Shipped")
                {
                    return Json(new { success = false, message = "Chỉ có thể hoàn trả đơn hàng đã giao vận hoặc đã giao hàng" });
                }
                order.Status = "Returned";
                order.UpdatedAt = DateTime.Now;
                TrackStatusHistory(order, oldStatus, order.Status, "Đơn hàng đã được hoàn trả");
                var payment = order.Payments.FirstOrDefault();
                RestoreStockIfNeeded(order, payment);
                await _context.SaveChangesAsync();

                _logger.LogInformation("Order {OrderId} set to Returned status", id);
                return Json(new { success = true, message = "Cập nhật trạng thái đơn hàng thành Đã Hoàn Trả" });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Lỗi khi cập nhật trạng thái đơn hàng {OrderId} sang Returned", id);
                return Json(new { success = false, message = "Đã xảy ra lỗi khi cập nhật trạng thái đơn hàng. Vui lòng thử lại sau." });
            }
        }
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Refunded(int id)
        {
            try
            {
                var order = await _context.Orders
                    .Where(o => !o.IsDeleted) 
                    .Include(o => o.Payments)
                    .Include(o => o.OrderDetails)
                        .ThenInclude(od => od.Product)
                    .FirstOrDefaultAsync(o => o.Id == id);

                if (order == null)
                {
                    _logger.LogWarning("Attempted to set refunded status for non-existent or deleted order with id {OrderId}", id);
                    return Json(new { success = false, message = "Không tìm thấy đơn hàng hoặc đơn hàng đã bị xóa" });
                }

                var oldStatus = order.Status;
                if (order.Status != "Returned" && order.Status != "Cancelled")
                {
                    return Json(new { success = false, message = "Chỉ có thể hoàn tiền cho đơn hàng đã hoàn trả hoặc đã hủy" });
                }
                order.Status = "Refunded";
                order.UpdatedAt = DateTime.Now;
                var payment = order.Payments.FirstOrDefault();
                if (payment != null)
                {
                    payment.Status = "Refunded";
                    payment.UpdatedAt = DateTime.Now;
                }
                RestoreStockIfNeeded(order, payment);
                TrackStatusHistory(order, oldStatus, order.Status, "Đơn hàng đã được hoàn tiền");

                await _context.SaveChangesAsync();

                _logger.LogInformation("Order {OrderId} set to Refunded status", id);
                return Json(new { success = true, message = "Cập nhật trạng thái đơn hàng thành Đã Hoàn Tiền" });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Lỗi khi cập nhật trạng thái đơn hàng {OrderId} sang Refunded", id);
                return Json(new { success = false, message = "Đã xảy ra lỗi khi cập nhật trạng thái đơn hàng. Vui lòng thử lại sau." });
            }
        }
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Cancel(int id)
        {
            try
            {
                var order = await _context.Orders
                    .Where(o => !o.IsDeleted) 
                    .Include(o => o.Payments)
                    .Include(o => o.OrderDetails)
                        .ThenInclude(od => od.Product)
                    .FirstOrDefaultAsync(o => o.Id == id);

                if (order == null)
                {
                    _logger.LogWarning("Attempted to cancel non-existent or deleted order with id {OrderId}", id);
                    return Json(new { success = false, message = "Không tìm thấy đơn hàng hoặc đơn hàng đã bị xóa" });
                }

                var oldStatus = order.Status;
                order.Status = "Cancelled";
                order.UpdatedAt = DateTime.Now;
                var payment = order.Payments.FirstOrDefault();
                if (payment != null)
                {
                    payment.Status = "Pending";
                    payment.UpdatedAt = DateTime.Now;
                }
                RestoreStockIfNeeded(order, payment);
                TrackStatusHistory(order, oldStatus, order.Status, "Đơn hàng đã bị hủy bởi admin/staff");

                await _context.SaveChangesAsync();

                _logger.LogInformation("Order {OrderId} cancelled successfully", id);
                return Json(new { success = true, message = "Hủy đơn hàng thành công" });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Lỗi khi hủy đơn hàng với id {OrderId}", id);
                return Json(new { success = false, message = "Đã xảy ra lỗi khi hủy đơn hàng. Vui lòng thử lại sau." });
            }
        }
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Delete(int id)
        {
            try
            {
                var order = await _context.Orders
                    .Where(o => !o.IsDeleted) 
                    .FirstOrDefaultAsync(o => o.Id == id);

                if (order == null)
                {
                    _logger.LogWarning("Attempted to delete non-existent or already deleted order with id {OrderId}", id);
                    return Json(new { success = false, message = "Không tìm thấy đơn hàng hoặc đơn hàng đã bị xóa" });
                }

                order.IsDeleted = true;
                order.UpdatedAt = DateTime.Now;
                await _context.SaveChangesAsync();

                _logger.LogInformation("Order {OrderId} soft deleted successfully", id);
                return Json(new { success = true, message = "Xóa đơn hàng thành công" });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Lỗi khi xóa đơn hàng với id {OrderId}", id);
                return Json(new { success = false, message = "Đã xảy ra lỗi khi xóa đơn hàng. Vui lòng thử lại sau." });
            }
        }
        [HttpGet]
        public async Task<IActionResult> GetSearchSuggestions(string term)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(term) || term.Length < 2)
                {
                    return Json(new List<string>());
                }

                var searchTerm = term.Trim().ToLower();
                var suggestions = new List<string>();
                var orderNumbers = await _context.Orders
                    .Where(o => !o.IsDeleted && o.OrderNumber.ToLower().Contains(searchTerm))
                    .Select(o => o.OrderNumber)
                    .Distinct()
                    .Take(5)
                    .ToListAsync();

                suggestions.AddRange(orderNumbers);
                var customerNames = await _context.Orders
                    .Where(o => !o.IsDeleted && o.CustomerName.ToLower().Contains(searchTerm))
                    .Select(o => o.CustomerName)
                    .Distinct()
                    .Take(5)
                    .ToListAsync();

                suggestions.AddRange(customerNames);
                var emails = await _context.Orders
                    .Where(o => !o.IsDeleted && o.CustomerEmail.ToLower().Contains(searchTerm))
                    .Select(o => o.CustomerEmail)
                    .Distinct()
                    .Take(5)
                    .ToListAsync();

                suggestions.AddRange(emails);
                var phones = await _context.Orders
                    .Where(o => !o.IsDeleted && o.CustomerPhone.Contains(searchTerm))
                    .Select(o => o.CustomerPhone)
                    .Distinct()
                    .Take(5)
                    .ToListAsync();

                suggestions.AddRange(phones);
                var uniqueSuggestions = suggestions
                    .Distinct()
                    .Where(s => !string.IsNullOrWhiteSpace(s))
                    .Take(10)
                    .ToList();

                return Json(uniqueSuggestions);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Lỗi khi lấy gợi ý tìm kiếm với term {Term}", term);
                return Json(new List<string>());
            }
        }
        [HttpGet]
        public async Task<IActionResult> History(string search = "", string status = "", string dateFrom = "", string dateTo = "")
        {
            try
            {
                var query = _context.OrderStatusHistories
                    .AsNoTracking()
                    .Include(h => h.Order)
                    .Where(h => !h.Order.IsDeleted) 
                    .OrderByDescending(h => h.ChangedAt)
                    .AsQueryable();

                if (!string.IsNullOrWhiteSpace(search))
                {
                    var keyword = search.Trim().ToLower();
                    query = query.Where(h =>
                        h.Order.OrderNumber.ToLower().Contains(keyword) ||
                        h.ChangedBy.ToLower().Contains(keyword) ||
                        (!string.IsNullOrEmpty(h.Note) && h.Note.ToLower().Contains(keyword)));
                }

                if (!string.IsNullOrWhiteSpace(status))
                {
                    query = query.Where(h => h.NewStatus == status);
                }

                if (!string.IsNullOrEmpty(dateFrom) && DateTime.TryParse(dateFrom, out var fromDate))
                {
                    query = query.Where(h => h.ChangedAt >= fromDate);
                }

                if (!string.IsNullOrEmpty(dateTo) && DateTime.TryParse(dateTo, out var toDate))
                {
                    toDate = toDate.AddDays(1);
                    query = query.Where(h => h.ChangedAt < toDate);
                }

                var histories = await query
                    .Take(200)
                    .Select(h => new OrderStatusHistoryItemViewModel
                    {
                        Id = h.Id,
                        OrderId = h.OrderId,
                        OrderNumber = h.Order.OrderNumber,
                        OldStatus = h.OldStatus,
                        NewStatus = h.NewStatus,
                        ChangedBy = h.ChangedBy,
                        ChangedAt = h.ChangedAt,
                        Note = h.Note
                    })
                    .ToListAsync();

                var userIds = histories
                    .Select(h => h.ChangedBy)
                    .Where(id => !string.IsNullOrWhiteSpace(id) && id != "System")
                    .Distinct()
                    .ToList();

                var userMap = await _context.Users
                    .Where(u => userIds.Contains(u.Id))
                    .Select(u => new { u.Id, Name = string.IsNullOrWhiteSpace(u.FullName) ? u.Email : u.FullName })
                    .ToDictionaryAsync(x => x.Id, x => x.Name ?? string.Empty);

                foreach (var history in histories)
                {
                    if (history.ChangedBy == "System")
                    {
                        history.ChangedByDisplay = "System";
                    }
                    else if (!string.IsNullOrWhiteSpace(history.ChangedBy) && userMap.TryGetValue(history.ChangedBy, out var name))
                    {
                        history.ChangedByDisplay = name;
                    }
                    else
                    {
                        history.ChangedByDisplay = history.ChangedBy;
                    }
                }

                var viewModel = new OrderStatusHistoryListViewModel
                {
                    Histories = histories,
                    Search = search,
                    Status = status,
                    DateFrom = dateFrom,
                    DateTo = dateTo
                };

                ViewBag.StatusOptions = await _context.OrderStatusHistories
                    .AsNoTracking()
                    .Select(h => h.NewStatus)
                    .Distinct()
                    .OrderBy(s => s)
                    .ToListAsync();

                return View(viewModel);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Lỗi khi tải lịch sử trạng thái đơn hàng.");
                TempData["ErrorMessage"] = "Không thể tải lịch sử trạng thái. Vui lòng thử lại sau.";
                ViewBag.StatusOptions = Array.Empty<string>();
                return View(new OrderStatusHistoryListViewModel());
            }
        }
        private void RestoreStockIfNeeded(Order order, Payment? payment)
        {
            if (order?.OrderDetails == null || !order.OrderDetails.Any())
            {
                return;
            }

            var shouldRestoreStock = payment != null &&
                                     (payment.PaymentMethod == AppConstants.PaymentMethod.COD ||
                                      payment.Status == AppConstants.PaymentStatus.Success);

            if (!shouldRestoreStock)
            {
                _logger.LogInformation("Skip stock restore for order {OrderNumber} - payment not deducted", order?.OrderNumber);
                return;
            }

            foreach (var detail in order.OrderDetails)
            {
                if (detail?.Product == null) continue;

                detail.Product.Stock += detail.Quantity;
                _context.Products.Update(detail.Product);
            }

            _logger.LogInformation("Restored stock for order {OrderNumber}", order.OrderNumber);
        }
        private void TrackStatusHistory(Order order, string oldStatus, string newStatus, string note)
        {
            if (string.Equals(oldStatus, newStatus, StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            var vietnamTimeZone = TimeZoneInfo.FindSystemTimeZoneById("SE Asia Standard Time");
            var changedAt = TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, vietnamTimeZone);
            var userId = User?.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? "System";

            _context.OrderStatusHistories.Add(new OrderStatusHistory
            {
                OrderId = order.Id,
                OldStatus = oldStatus,
                NewStatus = newStatus,
                ChangedBy = userId,
                ChangedAt = changedAt,
                Note = note
            });
        }
        private bool OrderExists(int id)
        {
            return _context.Orders.Any(e => e.Id == id);
        }
    }
}
