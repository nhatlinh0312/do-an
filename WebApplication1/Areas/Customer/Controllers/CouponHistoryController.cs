using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using WebApplication1.Data;
using WebApplication1.Areas.Customer.ViewModels;

namespace WebApplication1.Areas.Customer.Controllers
{
    [Area("Customer")]
    [Authorize]
    public class CouponHistoryController : Controller
    {
        private const int PageSize = 10;
        
        private readonly ApplicationDbContext _context;
        
        private readonly ILogger<CouponHistoryController> _logger;

        public CouponHistoryController(ApplicationDbContext context, ILogger<CouponHistoryController> logger)
        {
            _context = context;
            _logger = logger;
        }

        public async Task<IActionResult> Index(int page = 1)
        {
            var userId = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
            if (string.IsNullOrEmpty(userId))
            {
                return RedirectToPage("/Account/Login", new { area = "Identity" });
            }

            if (page < 1) page = 1;

            var query = _context.CouponUsages
                .Include(u => u.Coupon)
                .Include(u => u.Order)
                .Where(u => u.UserId == userId)
                .OrderByDescending(u => u.UsedAt);

            var totalItems = await query.CountAsync();
            var totalPages = (int)Math.Ceiling(totalItems / (double)PageSize);
            if (totalPages == 0) totalPages = 1;
            if (page > totalPages) page = totalPages;

            var usages = await query
                .Skip((page - 1) * PageSize)
                .Take(PageSize)
                .Select(u => new CouponHistoryItemViewModel
                {
                    Code = u.Coupon.Code,
                    Name = u.Coupon.Name,
                    DiscountAmount = u.DiscountAmount,
                    OrderTotalBeforeDiscount = u.OrderTotalBeforeDiscount,
                    OrderTotalAfterDiscount = u.OrderTotalAfterDiscount,
                    UsedAt = u.UsedAt,
                    OrderNumber = u.Order.OrderNumber
                })
                .ToListAsync();

            var viewModel = new CouponHistoryViewModel
            {
                Items = usages,
                CurrentPage = page,
                TotalPages = totalPages,
                TotalItems = totalItems
            };

            return View(viewModel);
        }
    }
}

