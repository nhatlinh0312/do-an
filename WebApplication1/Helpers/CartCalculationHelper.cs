using WebApplication1.Models.Entities;
using WebApplication1.Areas.Customer.ViewModels;

namespace WebApplication1.Helpers
{
    // Helper class chứa các phương thức tính toán liên quan đến giỏ hàng
    public static class CartCalculationHelper
    {
        // Tính tổng số lượng sản phẩm trong giỏ hàng
        public static int CalculateTotalQuantity(IEnumerable<CartItem> cartItems)
        {
            if (cartItems == null || !cartItems.Any())
            {
                return 0;
            }

            return cartItems
                .Where(c => !c.IsDeleted)
                .Sum(c => c.Quantity);
        }

        // Tính tổng giá trị giỏ hàng (UnitPrice * Quantity cho mỗi item)
        public static decimal CalculateTotalPrice(IEnumerable<CartItem> cartItems)
        {
            if (cartItems == null || !cartItems.Any())
            {
                return 0;
            }

            return cartItems
                .Where(c => !c.IsDeleted)
                .Sum(c => c.UnitPrice * c.Quantity);
        }

        // Tính tổng giá trị giỏ hàng từ ViewModel
        public static decimal CalculateTotalPriceFromViewModels(IEnumerable<CartItemViewModel> cartItemViewModels)
        {
            if (cartItemViewModels == null || !cartItemViewModels.Any())
            {
                return 0;
            }

            return cartItemViewModels.Sum(i => i.SubTotal);
        }

        // Tính tổng số lượng từ ViewModel
        public static int CalculateTotalQuantityFromViewModels(IEnumerable<CartItemViewModel> cartItemViewModels)
        {
            if (cartItemViewModels == null || !cartItemViewModels.Any())
            {
                return 0;
            }

            return cartItemViewModels.Sum(i => i.Quantity);
        }

        // Tính SubTotal cho một cart item (UnitPrice * Quantity)
        public static decimal CalculateItemSubTotal(decimal unitPrice, int quantity)
        {
            return unitPrice * quantity;
        }

        // Tính tổng giá trị đơn hàng (SubTotal + ShippingFee - Discount)
        public static decimal CalculateOrderTotal(decimal subTotal, decimal shippingFee = 0, decimal discount = 0)
        {
            return subTotal + shippingFee - discount;
        }
    }
}

