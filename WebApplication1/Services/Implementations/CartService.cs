using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using WebApplication1.Data;
using WebApplication1.Services.Interfaces;

namespace WebApplication1.Services.Implementations
{
    /// <summary>
    /// Quản lý giỏ hàng session cho guest và merge vào user account khi đăng nhập.
    /// </summary>
    public class CartService : ICartService
    {
        private const string CartSessionKey = "CART_SESSION_ID";
        private const string CartCouponSessionKey = "CART_COUPON_CODE";
        private const string CartSelectionSessionKey = "CART_SELECTED_ITEM_IDS";

        private readonly IHttpContextAccessor _httpContextAccessor;
        private readonly ApplicationDbContext _context;
        private readonly ILogger<CartService> _logger;

        public CartService(
            IHttpContextAccessor httpContextAccessor,
            ApplicationDbContext context,
            ILogger<CartService> logger)
        {
            _httpContextAccessor = httpContextAccessor;
            _context = context;
            _logger = logger;
        }

        /// <summary>
        /// Lấy hoặc tạo mới SessionID cho giỏ hàng khách.
        /// </summary>
        public string GetOrCreateCartSessionId()
        {
            var httpContext = _httpContextAccessor.HttpContext
                ?? throw new InvalidOperationException("Không thể truy cập HttpContext để tạo session giỏ hàng");

            var session = httpContext.Session;
            var sessionId = session.GetString(CartSessionKey);

            if (string.IsNullOrEmpty(sessionId))
            {
                sessionId = Guid.NewGuid().ToString("N");
                session.SetString(CartSessionKey, sessionId);
                _logger.LogInformation("Created new cart session id {SessionId}", sessionId);
            }

            return sessionId;
        }

        /// <summary>
        /// Lấy SessionID hiện tại nếu có, không tạo mới.
        /// </summary>
        public string? GetCurrentCartSessionId()
        {
            var httpContext = _httpContextAccessor.HttpContext;
            return httpContext?.Session.GetString(CartSessionKey);
        }

        /// <summary>
        /// Merge giỏ hàng từ session (guest) vào tài khoản user khi đăng nhập.
        /// </summary>
        public async Task MergeCartAsync(string userId)
        {
            if (string.IsNullOrEmpty(userId)) return;

            var sessionId = GetCurrentCartSessionId();
            if (string.IsNullOrEmpty(sessionId)) return;

            // Lấy items từ guest cart
            var sessionItems = await _context.CartItems
                .Include(ci => ci.Product)
                .Where(ci => ci.SessionId == sessionId && ci.UserId == null && !ci.IsDeleted)
                .ToListAsync();

            if (!sessionItems.Any()) return;

            // Lấy items hiện có của user
            var userItems = await _context.CartItems
                .Include(ci => ci.Product)
                .Where(ci => ci.UserId == userId && !ci.IsDeleted)
                .ToListAsync();

            // Nếu user đã có giỏ hàng, ưu tiên giữ giỏ hàng cũ và xóa giỏ guest để tránh conflict
            if (userItems.Any())
            {
                foreach (var sessionItem in sessionItems)
                {
                    _context.CartItems.Remove(sessionItem);
                }

                await _context.SaveChangesAsync();
                _logger.LogInformation("Skipped merging guest cart {SessionId} into user cart {UserId} because user already has items.", sessionId, userId);
                return;
            }

            // Merge items vào user account
            foreach (var sessionItem in sessionItems)
            {
                // Validate product
                if (sessionItem.Product == null || sessionItem.Product.IsDeleted || !sessionItem.Product.IsActive || sessionItem.Product.Stock <= 0)
                {
                    _context.CartItems.Remove(sessionItem);
                    continue;
                }

                var latestPrice = sessionItem.Product.DiscountPrice ?? sessionItem.Product.Price;
                if (latestPrice <= 0)
                {
                    _context.CartItems.Remove(sessionItem);
                    continue;
                }

                // Check trùng sản phẩm
                var existing = userItems.FirstOrDefault(ui => ui.ProductId == sessionItem.ProductId);
                
                if (existing != null)
                {
                    // Merge quantity
                    var mergedQuantity = existing.Quantity + sessionItem.Quantity;
                    var maxQuantity = Math.Max(0, Math.Min(sessionItem.Product.Stock, mergedQuantity));
                    
                    if (maxQuantity <= 0)
                    {
                        _context.CartItems.Remove(sessionItem);
                        continue;
                    }

                    existing.Quantity = maxQuantity;
                    existing.UnitPrice = latestPrice;
                    existing.UpdatedAt = DateTime.Now;
                    
                    _context.CartItems.Remove(sessionItem);
                }
                else
                {
                    // Gắn item vào user
                    sessionItem.UserId = userId;
                    sessionItem.SessionId = null;
                    sessionItem.Quantity = Math.Max(1, Math.Min(sessionItem.Quantity, sessionItem.Product.Stock));
                    sessionItem.UnitPrice = latestPrice;
                    sessionItem.UpdatedAt = DateTime.Now;
                }
            }

            await _context.SaveChangesAsync();
            _logger.LogInformation("Merged guest cart {SessionId} into user cart {UserId}", sessionId, userId);
        }

        /// <summary>
        /// Lưu coupon code đã áp dụng vào session.
        /// </summary>
        public void SetAppliedCouponCode(string code)
        {
            if (string.IsNullOrWhiteSpace(code)) return;
            var httpContext = _httpContextAccessor.HttpContext;
            httpContext?.Session.SetString(CartCouponSessionKey, code.Trim().ToUpperInvariant());
        }

        /// <summary>
        /// Lấy coupon code từ session.
        /// </summary>
        public string? GetAppliedCouponCode()
        {
            var httpContext = _httpContextAccessor.HttpContext;
            return httpContext?.Session.GetString(CartCouponSessionKey);
        }

        /// <summary>
        /// Xóa coupon code khỏi session.
        /// </summary>
        public void ClearAppliedCouponCode()
        {
            var httpContext = _httpContextAccessor.HttpContext;
            httpContext?.Session.Remove(CartCouponSessionKey);
        }

        /// <summary>
        /// Lưu danh sách ID các sản phẩm được chọn để checkout.
        /// </summary>
        public void SetSelectedCartItems(IEnumerable<int> cartItemIds)
        {
            var httpContext = _httpContextAccessor.HttpContext;
            if (httpContext == null) return;

            if (cartItemIds == null)
            {
                httpContext.Session.Remove(CartSelectionSessionKey);
                return;
            }

            var ids = cartItemIds.Where(id => id > 0).Distinct().ToArray();

            if (ids.Length == 0)
            {
                httpContext.Session.Remove(CartSelectionSessionKey);
                return;
            }

            httpContext.Session.SetString(CartSelectionSessionKey, string.Join(',', ids));
        }

        /// <summary>
        /// Lấy danh sách ID các sản phẩm được chọn từ session.
        /// </summary>
        public List<int> GetSelectedCartItems()
        {
            var httpContext = _httpContextAccessor.HttpContext;
            var payload = httpContext?.Session.GetString(CartSelectionSessionKey);
            
            if (string.IsNullOrWhiteSpace(payload)) return new List<int>();

            return payload
                .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Select(id => int.TryParse(id, out var parsed) ? parsed : 0)
                .Where(id => id > 0)
                .Distinct()
                .ToList();
        }

        /// <summary>
        /// Xóa danh sách sản phẩm được chọn khỏi session.
        /// </summary>
        public void ClearSelectedCartItems()
        {
            var httpContext = _httpContextAccessor.HttpContext;
            httpContext?.Session.Remove(CartSelectionSessionKey);
        }
    }
}
