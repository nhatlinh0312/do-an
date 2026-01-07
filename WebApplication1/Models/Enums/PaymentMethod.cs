namespace WebApplication1.Models.Enums
{
    /// <summary>
    /// Phương thức thanh toán
    /// </summary>
    public enum PaymentMethod
    {
        /// <summary>
        /// Thanh toán khi nhận hàng (COD - Cash on Delivery)
        /// </summary>
        CashOnDelivery = 0,
        
        /// <summary>
        /// Chuyển khoản ngân hàng
        /// </summary>
        BankTransfer = 1,
        
        /// <summary>
        /// Thẻ tín dụng
        /// </summary>
        CreditCard = 2,
        
        /// <summary>
        /// Ví điện tử
        /// </summary>
        EWallet = 3,
        
        /// <summary>
        /// Thanh toán online qua cổng thanh toán
        /// </summary>
        OnlinePayment = 4
    }
}