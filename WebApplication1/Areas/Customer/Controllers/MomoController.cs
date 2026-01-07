using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Collections.Concurrent;
using System.Net.Http;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Threading;
using WebApplication1.Data;
using WebApplication1.Models.Entities;

namespace WebApplication1.Areas.Customer.Controllers
{
    [Area("Customer")]
    public class MomoController : Controller
    {
        private readonly IConfiguration _configuration;
        
        private readonly ApplicationDbContext _context;
        
        private readonly IHttpClientFactory _httpClientFactory;
        
        private readonly ILogger<MomoController> _logger;

        private static readonly ConcurrentDictionary<int, SemaphoreSlim> _orderLocks = new();
        
        private static readonly ConcurrentDictionary<int, SemaphoreSlim> _productLocks = new();

        public MomoController(
            IConfiguration configuration,
            ApplicationDbContext context,
            IHttpClientFactory httpClientFactory,
            ILogger<MomoController> logger)
        {
            _configuration = configuration;
            _context = context;
            _httpClientFactory = httpClientFactory;
            _logger = logger;
        }

        [HttpGet]
        public async Task<IActionResult> CreatePaymentUrl(int orderId)
        {
            try
            {
                var order = await _context.Orders
                    .Include(o => o.User)
                    .FirstOrDefaultAsync(o => o.Id == orderId && !o.IsDeleted);

                if (order == null)
                {
                    _logger.LogWarning("Order not found - OrderId: {OrderId}", orderId);
                    return NotFound("Không tìm thấy đơn hàng");
                }

                var userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
                if (string.IsNullOrEmpty(userId) || order.UserId != userId)
                {
                    _logger.LogWarning("Unauthorized access attempt - OrderId: {OrderId}, UserId: {UserId}, OrderUserId: {OrderUserId}", 
                        orderId, userId, order.UserId);
                    return Forbid();
                }

                if (order.Total <= 0)
                {
                    _logger.LogWarning("Invalid order total - OrderId: {OrderId}, Total: {Total}", orderId, order.Total);
                    TempData["ErrorMessage"] = "Tổng tiền đơn hàng không hợp lệ để thanh toán MOMO.";
                    return RedirectToAction("Index", "OrderHistory");
                }

                var partnerCode = _configuration["PaymentSettings:Momo:PartnerCode"] ?? string.Empty;
                var accessKey = _configuration["PaymentSettings:Momo:AccessKey"] ?? string.Empty;
                var secretKey = _configuration["PaymentSettings:Momo:SecretKey"] ?? string.Empty;
                var endpoint = _configuration["PaymentSettings:Momo:Endpoint"] ?? string.Empty;
                var returnUrl = _configuration["PaymentSettings:Momo:ReturnUrl"] ?? string.Empty;
                var ipnUrl = _configuration["PaymentSettings:Momo:IpnUrl"] ?? string.Empty;

                if (string.IsNullOrWhiteSpace(partnerCode) ||
                    string.IsNullOrWhiteSpace(accessKey) ||
                    string.IsNullOrWhiteSpace(secretKey) ||
                    string.IsNullOrWhiteSpace(endpoint))
                {
                    _logger.LogError("MOMO configuration is missing - PartnerCode: {PartnerCode}, AccessKey: {AccessKey}, SecretKey: {SecretKey}, Endpoint: {Endpoint}", 
                        string.IsNullOrEmpty(partnerCode) ? "EMPTY" : "SET", 
                        string.IsNullOrEmpty(accessKey) ? "EMPTY" : "SET", 
                        string.IsNullOrEmpty(secretKey) ? "EMPTY" : "SET", 
                        string.IsNullOrEmpty(endpoint) ? "EMPTY" : "SET");
                    TempData["ErrorMessage"] = "Cấu hình thanh toán MOMO chưa đầy đủ. Vui lòng liên hệ quản trị viên.";
                    return RedirectToAction("Index", "OrderHistory");
                }

                var scheme = Request.Scheme;
                var host = Request.Host.Value;

                if (string.IsNullOrWhiteSpace(returnUrl) || returnUrl.Contains("localhost"))
                {
                    returnUrl = $"{scheme}://{host}/Customer/Momo/Callback";
                    _logger.LogInformation("Using dynamic ReturnUrl for localhost: {ReturnUrl}", returnUrl);
                }

                if (string.IsNullOrWhiteSpace(ipnUrl) || ipnUrl.Contains("localhost"))
                {
                    ipnUrl = $"{scheme}://{host}/Customer/Momo/Ipn";
                    _logger.LogInformation("Using dynamic IpnUrl for localhost: {IpnUrl}", ipnUrl);
                }

                var orderIdStr = order.OrderNumber;
                var requestId = Guid.NewGuid().ToString("N");
                var amount = ((long)order.Total);
                var orderInfo = $"Thanh toán đơn hàng {order.OrderNumber} tại Pickleball Store";
                var extraData = order.Id.ToString();

                var rawSignature =
                    $"accessKey={accessKey}" +
                    $"&amount={amount}" +
                    $"&extraData={extraData}" +
                    $"&ipnUrl={ipnUrl}" +
                    $"&orderId={orderIdStr}" +
                    $"&orderInfo={orderInfo}" +
                    $"&partnerCode={partnerCode}" +
                    $"&redirectUrl={returnUrl}" +
                    $"&requestId={requestId}" +
                    $"&requestType=captureWallet";

                using var hmac = new HMACSHA256(Encoding.UTF8.GetBytes(secretKey));
                var signatureBytes = hmac.ComputeHash(Encoding.UTF8.GetBytes(rawSignature));
                var signature = BitConverter.ToString(signatureBytes).Replace("-", string.Empty).ToLowerInvariant();

                var requestBody = new
                {
                    partnerCode,
                    partnerName = "Pickleball Store",
                    storeId = "PickleballStore",
                    requestId,
                    amount = amount.ToString(),
                    orderId = orderIdStr,
                    orderInfo,
                    redirectUrl = returnUrl,
                    ipnUrl,
                    lang = "vi",
                    extraData,
                    requestType = "captureWallet",
                    signature
                };

                var client = _httpClientFactory.CreateClient();
                var json = JsonSerializer.Serialize(requestBody);
                var httpContent = new StringContent(json, Encoding.UTF8, "application/json");

                var httpResponse = await client.PostAsync(endpoint, httpContent);
                var responseContent = await httpResponse.Content.ReadAsStringAsync();

                if (!httpResponse.IsSuccessStatusCode)
                {
                    _logger.LogError("Momo CreatePaymentUrl HTTP error: {StatusCode} - {Reason} - Body: {Body}",
                        httpResponse.StatusCode, httpResponse.ReasonPhrase, responseContent);
                    TempData["ErrorMessage"] = "Không thể kết nối tới MOMO (HTTP lỗi). Vui lòng thử lại sau.";
                    return RedirectToAction("Index", "OrderHistory");
                }

                using var doc = JsonDocument.Parse(responseContent);
                var root = doc.RootElement;

                var resultCode = root.GetProperty("resultCode").GetInt32();
                var message = root.TryGetProperty("message", out var msgEl) ? msgEl.GetString() : null;
                var payUrl = root.TryGetProperty("payUrl", out var payUrlEl) ? payUrlEl.GetString() : null;

                _logger.LogInformation("Momo CreatePaymentUrl response - OrderId: {OrderId}, OrderNumber: {OrderNumber}, ResultCode: {ResultCode}, Message: {Message}, ReturnUrl: {ReturnUrl}", 
                    orderId, order.OrderNumber, resultCode, message, returnUrl);

                if (resultCode != 0 || string.IsNullOrWhiteSpace(payUrl))
                {
                    _logger.LogError("Momo CreatePaymentUrl failed - OrderId: {OrderId}, OrderNumber: {OrderNumber}, ResultCode: {ResultCode}, Message: {Message}", 
                        orderId, order.OrderNumber, resultCode, message);
                    TempData["ErrorMessage"] = $"Tạo yêu cầu thanh toán MOMO thất bại: {(message ?? "Không rõ nguyên nhân")}";
                    return RedirectToAction("Index", "OrderHistory");
                }

                var existingPayment = await _context.Payments
                    .FirstOrDefaultAsync(p => p.OrderId == order.Id && p.PaymentMethod == "MOMO");

                if (existingPayment == null)
                {
                    var payment = new Payment
                    {
                        OrderId = order.Id,
                        PaymentMethod = "MOMO",
                        TransactionId = string.Empty,
                        Amount = order.Total,
                        Status = "Pending",
                        GatewayResponse = responseContent,
                        FailureReason = string.Empty,
                        CreatedAt = DateTime.Now
                    };
                    _context.Payments.Add(payment);
                    await _context.SaveChangesAsync();
                }

                return Redirect(payUrl);
            }
            catch (Exception ex)
            {
                var userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? "Unknown";
                _logger.LogError(ex, "Error creating Momo payment URL - OrderId: {OrderId}, UserId: {UserId}, Exception: {ExceptionMessage}", 
                    orderId, userId, ex.Message);
                TempData["ErrorMessage"] = "Có lỗi xảy ra khi tạo liên kết thanh toán MOMO. Vui lòng thử lại hoặc liên hệ hỗ trợ.";
                return RedirectToAction("Index", "OrderHistory");
            }
        }

        [HttpGet]
        public async Task<IActionResult> Callback()
        {
            if (!Request.QueryString.HasValue)
            {
                TempData["ErrorMessage"] = "Không tìm thấy thông tin thanh toán từ MOMO.";
                return RedirectToAction("Index", "OrderHistory");
            }

            try
            {
                var query = Request.Query;
                
                if (!query.ContainsKey("orderId") || !query.ContainsKey("resultCode") || !query.ContainsKey("transId"))
                {
                    _logger.LogWarning("[Callback] Missing required parameters - QueryString: {QueryString}", Request.QueryString);
                    TempData["ErrorMessage"] = "Thông tin thanh toán từ MOMO không đầy đủ.";
                    return RedirectToAction("Index", "OrderHistory");
                }

                var orderIdString = query["orderId"].ToString();
                var extraData = query.ContainsKey("extraData") ? query["extraData"].ToString() : null;
                var resultCodeStr = query["resultCode"].ToString();
                if (string.IsNullOrEmpty(resultCodeStr) || !int.TryParse(resultCodeStr, out var resultCode))
                {
                    _logger.LogWarning("[Callback] Invalid resultCode - QueryString: {QueryString}", Request.QueryString);
                    TempData["ErrorMessage"] = "Thông tin thanh toán từ MOMO không hợp lệ.";
                    return RedirectToAction("Index", "OrderHistory");
                }
                var message = query.ContainsKey("message") ? query["message"].ToString() : null;
                var transId = query["transId"].ToString();

                var userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? "Unknown";

                _logger.LogInformation("[Callback] User returned from MOMO - OrderId: {OrderId}, ExtraData: {ExtraData}, ResultCode: {ResultCode}, TransId: {TransId}, UserId: {UserId}, QueryString: {QueryString}", 
                    orderIdString, extraData, resultCode, transId, userId, Request.QueryString);

                Order? order = null;
                try
                {
                    var gatewayResponse = JsonSerializer.Serialize(query.ToDictionary(k => k.Key, v => v.Value.ToString()));
                    order = await ProcessMomoPaymentAsync(orderIdString, extraData, resultCode, message, transId, "Callback", gatewayResponse);
                }
                catch (Exception processEx)
                {
                    _logger.LogError(processEx, "[Callback] Error in ProcessMomoPaymentAsync - OrderId: {OrderId}, ExtraData: {ExtraData}, UserId: {UserId}, Exception: {ExceptionMessage}", 
                        orderIdString, extraData, userId, processEx.Message);
                    if (int.TryParse(extraData, out var internalOrderId))
                    {
                        order = await _context.Orders
                            .FirstOrDefaultAsync(o => o.Id == internalOrderId && !o.IsDeleted);
                    }
                    else if (!string.IsNullOrWhiteSpace(orderIdString))
                    {
                        order = await _context.Orders
                            .FirstOrDefaultAsync(o => o.OrderNumber == orderIdString && !o.IsDeleted);
                    }
                }

                if (order == null)
                {
                    _logger.LogWarning("[Callback] Order not found after processing - OrderId: {OrderId}, ExtraData: {ExtraData}, UserId: {UserId}", 
                        orderIdString, extraData, userId);
                    TempData["ErrorMessage"] = "Không tìm thấy đơn hàng. Vui lòng kiểm tra lại hoặc liên hệ hỗ trợ.";
                    return RedirectToAction("Index", "OrderHistory");
                }

                ViewBag.OrderNumber = order.OrderNumber;
                ViewBag.OrderId = order.Id;
                ViewBag.TotalAmount = order.Total;
                ViewBag.PaymentMethod = "MOMO";
                ViewBag.ResultCode = resultCode;
                ViewBag.Message = message;
                ViewBag.TransId = transId;

                if (resultCode == 0)
                {
                    ViewBag.Message = "Thanh toán thành công! Đơn hàng của bạn đã được thanh toán.";
                    ViewBag.Status = "success";
                    return View("PaymentSuccess");
                }
                else
                {
                    ViewBag.Message = $"Thanh toán thất bại. {message ?? "Không xác định"}";
                    ViewBag.Status = "failed";
                    ViewBag.FailureReason = message;
                    
                    _logger.LogWarning("[Callback] Payment failed - OrderId: {OrderId}, OrderNumber: {OrderNumber}, ResultCode: {ResultCode}, Message: {Message}", 
                        order.Id, order.OrderNumber, resultCode, message);
                    
                    return View("PaymentFailed");
                }
            }
            catch (Exception ex)
            {
                var userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? "Unknown";
                _logger.LogError(ex, "[Callback] Error processing MOMO callback - UserId: {UserId}, QueryString: {QueryString}, Exception: {ExceptionMessage}, StackTrace: {StackTrace}", 
                    userId, Request.QueryString, ex.Message, ex.StackTrace);
                TempData["ErrorMessage"] = "Có lỗi xảy ra khi xử lý kết quả thanh toán. Vui lòng kiểm tra lại đơn hàng hoặc liên hệ hỗ trợ.";
                return RedirectToAction("Index", "OrderHistory");
            }
        }

        [HttpPost]
        public async Task<IActionResult> Ipn()
        {
            try
            {
                using var reader = new StreamReader(Request.Body, Encoding.UTF8);
                var body = await reader.ReadToEndAsync();

                if (string.IsNullOrWhiteSpace(body))
                {
                    _logger.LogWarning("[IPN] Empty body received");
                    return BadRequest("Empty body");
                }

                using var doc = JsonDocument.Parse(body);
                var root = doc.RootElement;

                if (!root.TryGetProperty("orderId", out var orderIdEl) ||
                    !root.TryGetProperty("resultCode", out var resultCodeEl) ||
                    !root.TryGetProperty("transId", out var transIdEl))
                {
                    _logger.LogWarning("[IPN] Missing required properties - Body: {Body}", body);
                    return BadRequest("Missing required properties");
                }

                var orderIdString = orderIdEl.GetString() ?? string.Empty;
                var extraData = root.TryGetProperty("extraData", out var extraDataEl) ? extraDataEl.GetString() : null;
                var resultCode = resultCodeEl.GetInt32();
                var message = root.TryGetProperty("message", out var msgEl) ? msgEl.GetString() : null;
                var transId = transIdEl.GetString() ?? string.Empty;

                _logger.LogInformation("[IPN] Received notification - OrderId: {OrderId}, ExtraData: {ExtraData}, IsSuccess: {IsSuccess}, TransactionId: {TransactionId}, Body: {Body}", 
                    orderIdString, extraData, resultCode == 0, transId, body);

                var order = await ProcessMomoPaymentAsync(orderIdString, extraData, resultCode, message, transId, "IPN", body);

                if (order == null)
                {
                    _logger.LogWarning("[IPN] Order not found - OrderId: {OrderId}, ExtraData: {ExtraData}", orderIdString, extraData);
                    return NotFound("Không tìm thấy đơn hàng");
                }

                _logger.LogInformation("[IPN] Payment processed successfully - OrderId: {OrderId}, OrderNumber: {OrderNumber}", 
                    order.Id, order.OrderNumber);
                return Ok(new { result = "success" });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "[IPN] Error processing MOMO IPN - Exception: {ExceptionMessage}, StackTrace: {StackTrace}", 
                    ex.Message, ex.StackTrace);
                return StatusCode(500, new { result = "error", message = ex.Message });
            }
        }

        private async Task<Order?> ProcessMomoPaymentAsync(string orderIdString, string? extraData, int resultCode, string? message, string transId, string source, string gatewayResponse)
        {
            int? internalOrderId = null;
            if (!string.IsNullOrWhiteSpace(extraData) && int.TryParse(extraData, out var parsedId))
            {
                internalOrderId = parsedId;
            }

            var orderId = internalOrderId ?? 0;
            if (orderId == 0 && !string.IsNullOrWhiteSpace(orderIdString))
            {
                var tempOrder = await _context.Orders
                    .FirstOrDefaultAsync(o => o.OrderNumber == orderIdString && !o.IsDeleted);
                if (tempOrder != null)
                {
                    orderId = tempOrder.Id;
                }
            }

            if (orderId == 0)
            {
                _logger.LogWarning("[{Source}] Cannot determine order ID - OrderIdString: {OrderIdString}, ExtraData: {ExtraData}", 
                    source, orderIdString, extraData);
                return null;
            }

            var orderLock = _orderLocks.GetOrAdd(orderId, _ => new SemaphoreSlim(1, 1));

            await orderLock.WaitAsync();
            try
            {
                var strategy = _context.Database.CreateExecutionStrategy();
                return await strategy.ExecuteAsync(async () =>
                {
                    using var transaction = await _context.Database.BeginTransactionAsync();
                    try
                    {
                        Order? order = null;
                        if (internalOrderId.HasValue)
                        {
                            order = await _context.Orders
                                .Include(o => o.OrderDetails)
                                    .ThenInclude(od => od.Product)
                                .Include(o => o.Payments)
                                .FirstOrDefaultAsync(o => o.Id == internalOrderId.Value && !o.IsDeleted);
                        }
                        else if (!string.IsNullOrWhiteSpace(orderIdString))
                        {
                            order = await _context.Orders
                                .Include(o => o.OrderDetails)
                                    .ThenInclude(od => od.Product)
                                .Include(o => o.Payments)
                                .FirstOrDefaultAsync(o => o.OrderNumber == orderIdString && !o.IsDeleted);
                        }

                        if (order == null)
                        {
                            _logger.LogWarning("[{Source}] Order not found - OrderIdString: {OrderIdString}, ExtraData: {ExtraData}, InternalOrderId: {InternalOrderId}", 
                                source, orderIdString, extraData, internalOrderId);
                            await transaction.RollbackAsync();
                            return null;
                        }

                        var payment = order.Payments.FirstOrDefault(p =>
                            p.PaymentMethod == "MOMO" &&
                            (p.Status == "Pending" || string.IsNullOrEmpty(p.TransactionId)));

                        if (payment == null)
                        {
                            payment = new Payment
                            {
                                OrderId = order.Id,
                                PaymentMethod = "MOMO",
                                Amount = order.Total,
                                Status = "Pending",
                                CreatedAt = DateTime.Now
                            };
                            _context.Payments.Add(payment);
                        }

                        if (!string.IsNullOrEmpty(payment.TransactionId))
                        {
                            _logger.LogInformation("[{Source}] Payment already processed - OrderId: {OrderId}, OrderNumber: {OrderNumber}, TransactionId: {TransactionId}",
                                source, order.Id, order.OrderNumber, payment.TransactionId);
                            await transaction.RollbackAsync();
                            return order;
                        }

                        payment.TransactionId = transId ?? string.Empty;
                        payment.GatewayResponse = gatewayResponse ?? string.Empty;
                        payment.UpdatedAt = DateTime.Now;

                        if (resultCode == 0)
                        {
                            payment.Status = "Success";
                            payment.PaymentDate = DateTime.Now;
                            payment.FailureReason = string.Empty;

                            foreach (var orderDetail in order.OrderDetails)
                            {
                                if (orderDetail.Product != null)
                                {
                                    var productId = orderDetail.Product.Id;
                                    var productLock = _productLocks.GetOrAdd(productId, _ => new SemaphoreSlim(1, 1));

                                    await productLock.WaitAsync();
                                    try
                                    {
                                        var product = await _context.Products.FindAsync(productId);
                                        if (product == null)
                                        {
                                            _logger.LogWarning("[{Source}] Product not found - ProductId: {ProductId}, OrderId: {OrderId}",
                                                source, productId, order.Id);
                                            continue;
                                        }

                                        if (product.Stock < orderDetail.Quantity)
                                        {
                                            _logger.LogWarning("[{Source}] Insufficient stock - ProductId: {ProductId}, AvailableStock: {AvailableStock}, RequiredQuantity: {RequiredQuantity}, OrderId: {OrderId}",
                                                source, productId, product.Stock, orderDetail.Quantity, order.Id);
                                        }

                                        product.Stock -= orderDetail.Quantity;
                                        _context.Products.Update(product);
                                    }
                                    finally
                                    {
                                        productLock.Release();
                                    }
                                }
                            }

                            order.Status = "Success";
                            order.UpdatedAt = DateTime.Now;

                            var cartItems = await _context.CartItems
                                .Where(c => c.UserId == order.UserId && !c.IsDeleted)
                                .ToListAsync();

                            if (cartItems.Count > 0)
                            {
                                _context.CartItems.RemoveRange(cartItems);
                                _logger.LogInformation(
                                    "[{Source}] Removed cart items - OrderId: {OrderId}, CartItemCount: {CartItemCount}, UserId: {UserId}",
                                    source, order.Id, cartItems.Count, order.UserId);
                            }

                            _logger.LogInformation(
                                "[{Source}] Payment successful - OrderId: {OrderId}, OrderNumber: {OrderNumber}, Amount: {Amount}, TransactionId: {TransactionId}",
                                source, order.Id, order.OrderNumber, order.Total, transId);
                        }
                        else
                        {
                            payment.Status = "Failed";
                            payment.FailureReason = message ?? "Thanh toán thất bại hoặc bị hủy trên MOMO";
                            order.Status = "Cancelled";
                            order.UpdatedAt = DateTime.Now;

                            _logger.LogWarning("[{Source}] Payment failed - OrderId: {OrderId}, OrderNumber: {OrderNumber}, ResultCode: {ResultCode}, FailureReason: {FailureReason}",
                                source, order.Id, order.OrderNumber, resultCode, payment.FailureReason);
                        }

                        await _context.SaveChangesAsync();
                        await transaction.CommitAsync();

                        _logger.LogInformation("[{Source}] Database updated - OrderId: {OrderId}, OrderNumber: {OrderNumber}",
                            source, order.Id, order.OrderNumber);

                        return order;
                    }
                    catch (Exception ex)
                    {
                        await transaction.RollbackAsync();
                        _logger.LogError(ex, "[{Source}] Error processing payment - OrderIdString: {OrderIdString}, ExtraData: {ExtraData}, Exception: {ExceptionMessage}, StackTrace: {StackTrace}",
                            source, orderIdString, extraData, ex.Message, ex.StackTrace);
                        throw;
                    }
                });
            }
            finally
            {
                orderLock.Release();
                if (orderLock.CurrentCount == 1)
                {
                    _orderLocks.TryRemove(orderId, out _);
                }
            }
        }
    }
}
