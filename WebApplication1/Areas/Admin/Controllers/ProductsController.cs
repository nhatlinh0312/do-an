using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using WebApplication1.Areas.Admin.ViewModels;
using WebApplication1.Constants;
using WebApplication1.Data;
using WebApplication1.Helpers;
using WebApplication1.Models.Entities;
using WebApplication1.Services.Caching;
using WebApplication1.Services.Interfaces;

namespace WebApplication1.Areas.Admin.Controllers
{
    [Area("Admin")]
    [Authorize(Roles = "Admin,Staff")]
    public class ProductsController : Controller
    {
        private readonly ICloudinaryService _cloudinaryService;
        private readonly ApplicationDbContext _context;
        private readonly ICacheInvalidationService _cacheInvalidation;
        private readonly ILogger<ProductsController> _logger;
        private readonly UserManager<User> _userManager;
        public ProductsController(
            ApplicationDbContext context, 
            ICloudinaryService cloudinaryService, 
            ICacheInvalidationService cacheInvalidation,
            ILogger<ProductsController> logger,
            UserManager<User> userManager)
        {
            _context = context;
            _cloudinaryService = cloudinaryService;
            _cacheInvalidation = cacheInvalidation;
            _logger = logger;
            _userManager = userManager;
        }
        public async Task<IActionResult> Index(int page = 1)
        {
            var pageSize = AppConstants.DefaultPageSize;
            var totalProducts = await _context.Products.CountAsync(p => !p.IsDeleted);
            var totalPages = (int)Math.Ceiling((double)totalProducts / pageSize);
            var products = await _context.Products
                .Where(p => !p.IsDeleted) 
                .Include(p => p.Category) 
                .Include(p => p.Images.Where(i => !i.IsDeleted)) 
                .OrderByDescending(p => p.CreatedAt) 
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .ToListAsync();
            var userIds = products
                .Where(p => !string.IsNullOrEmpty(p.CreatedBy) || !string.IsNullOrEmpty(p.UpdatedBy) || !string.IsNullOrEmpty(p.DeletedBy))
                .SelectMany(p => new[] { p.CreatedBy, p.UpdatedBy, p.DeletedBy })
                .Where(id => !string.IsNullOrEmpty(id))
                .Distinct()
                .ToList();
            var users = await _userManager.Users
                .Where(u => userIds.Contains(u.Id))
                .Select(u => new { u.Id, u.UserName, u.Email, u.FullName })
                .ToListAsync();
            var userLookup = users.ToDictionary(u => u.Id, u => u);
            var isAdmin = User.IsInRole("Admin");
            var productViewModels = products.Select(p =>
            {
                var vm = new ProductViewModel
                {
                    Id = p.Id,
                    Name = p.Name,
                    Slug = p.Slug,
                    Description = p.Description,
                    Price = p.Price,
                    DiscountPrice = p.DiscountPrice,
                    Stock = p.Stock,
                    Brand = p.Brand,
                    Weight = p.Weight,
                    GripSize = p.GripSize,
                    Material = p.Material,
                    Colors = p.Colors,
                    CategoryId = p.CategoryId,
                    CategoryName = p.Category?.Name ?? string.Empty, 
                    IsActive = p.IsActive,
                    IsFeatured = p.IsFeatured,
                    ViewCount = p.ViewCount,
                    CreatedAt = p.CreatedAt,
                    UpdatedAt = p.UpdatedAt,
                    MainImageUrl = p.Images?.Where(i => !i.IsDeleted).OrderBy(i => i.DisplayOrder).FirstOrDefault()?.ImageUrl
                };
                if (isAdmin)
                {
                    vm.CreatedBy = p.CreatedBy;
                    vm.UpdatedBy = p.UpdatedBy;
                    vm.DeletedBy = p.DeletedBy;
                    if (!string.IsNullOrEmpty(p.CreatedBy) && userLookup.TryGetValue(p.CreatedBy, out var createdUser))
                    {
                        vm.CreatedByName = !string.IsNullOrEmpty(createdUser.FullName) ? createdUser.FullName : (createdUser.UserName ?? createdUser.Email ?? "N/A");
                    }
                    if (!string.IsNullOrEmpty(p.UpdatedBy) && userLookup.TryGetValue(p.UpdatedBy, out var updatedUser))
                    {
                        vm.UpdatedByName = !string.IsNullOrEmpty(updatedUser.FullName) ? updatedUser.FullName : (updatedUser.UserName ?? updatedUser.Email ?? "N/A");
                    }
                    if (!string.IsNullOrEmpty(p.DeletedBy) && userLookup.TryGetValue(p.DeletedBy, out var deletedUser))
                    {
                        vm.DeletedByName = !string.IsNullOrEmpty(deletedUser.FullName) ? deletedUser.FullName : (deletedUser.UserName ?? deletedUser.Email ?? "N/A");
                    }
                }

                return vm;
            }).ToList();

            var viewModel = new ProductListViewModel
            {
                Products = productViewModels,
                CurrentPage = page,
                TotalPages = totalPages,
                TotalCount = totalProducts,
                PageSize = pageSize
            };

            return View(viewModel);
        }
        public async Task<IActionResult> Details(int? id)
        {
            if (id == null)
            {
                return NotFound();
            }
            var product = await _context.Products
                .Include(p => p.Category) 
                .Include(p => p.Images.Where(i => !i.IsDeleted)) 
                .FirstOrDefaultAsync(m => m.Id == id);
            if (product == null || product.IsDeleted)
            {
                return NotFound();
            }
            var isAdmin = User.IsInRole("Admin");
            var viewModel = new ProductViewModel
            {
                Id = product.Id,
                Name = product.Name,
                Slug = product.Slug,
                Description = product.Description,
                Price = product.Price,
                DiscountPrice = product.DiscountPrice,
                Stock = product.Stock,
                Brand = product.Brand,
                Weight = product.Weight,
                GripSize = product.GripSize,
                Material = product.Material,
                Colors = product.Colors,
                CategoryId = product.CategoryId,
                CategoryName = product.Category?.Name ?? string.Empty, 
                IsActive = product.IsActive,
                IsFeatured = product.IsFeatured,
                ViewCount = product.ViewCount,
                CreatedAt = product.CreatedAt,
                UpdatedAt = product.UpdatedAt,
                MainImageUrl = product.Images?.FirstOrDefault()?.ImageUrl 
            };
            if (isAdmin)
            {
                viewModel.CreatedBy = product.CreatedBy;
                viewModel.UpdatedBy = product.UpdatedBy;
                viewModel.DeletedBy = product.DeletedBy;
                if (!string.IsNullOrEmpty(product.CreatedBy))
                {
                    var createdUser = await _userManager.FindByIdAsync(product.CreatedBy);
                    if (createdUser != null)
                    {
                        viewModel.CreatedByName = !string.IsNullOrEmpty(createdUser.FullName) ? createdUser.FullName : (createdUser.UserName ?? createdUser.Email ?? "N/A");
                    }
                }
                if (!string.IsNullOrEmpty(product.UpdatedBy))
                {
                    var updatedUser = await _userManager.FindByIdAsync(product.UpdatedBy);
                    if (updatedUser != null)
                    {
                        viewModel.UpdatedByName = !string.IsNullOrEmpty(updatedUser.FullName) ? updatedUser.FullName : (updatedUser.UserName ?? updatedUser.Email ?? "N/A");
                    }
                }
                if (!string.IsNullOrEmpty(product.DeletedBy))
                {
                    var deletedUser = await _userManager.FindByIdAsync(product.DeletedBy);
                    if (deletedUser != null)
                    {
                        viewModel.DeletedByName = !string.IsNullOrEmpty(deletedUser.FullName) ? deletedUser.FullName : (deletedUser.UserName ?? deletedUser.Email ?? "N/A");
                    }
                }
            }

            return View(viewModel);
        }
        public IActionResult Create()
        {
            var viewModel = new ProductViewModel();
            ViewData["CategoryId"] = new SelectList(
                _context.Categories.Where(c => c.IsActive && !c.IsDeleted), 
                "Id", 
                "Name");
            return View(viewModel);
        }
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(ProductViewModel productViewModel)
        {
            try
            {
                ModelState.Remove("Price");
                ModelState.Remove("DiscountPrice");
                ModelState.Remove("Stock");
                if (ModelState.ContainsKey("Price"))
                {
                    ModelState["Price"]!.AttemptedValue = string.Empty;
                }
                if (ModelState.ContainsKey("DiscountPrice"))
                {
                    ModelState["DiscountPrice"]!.AttemptedValue = string.Empty;
                }
                if (ModelState.ContainsKey("Stock"))
                {
                    ModelState["Stock"]!.AttemptedValue = string.Empty;
                }
                decimal price = 0;
                if (Request.Form.ContainsKey("Price"))
                {
                    var priceString = Request.Form["Price"].ToString()?.Trim();
                    if (!string.IsNullOrWhiteSpace(priceString))
                    {
                        var cleanPriceString = priceString.Replace(".", "").Replace(",", "").Trim();
                        if (decimal.TryParse(cleanPriceString, System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out var parsedPrice))
                        {
                            price = parsedPrice;
                            productViewModel.Price = price;
                        }
                    }
                }
                else if (productViewModel.Price > 0)
                {
                    price = productViewModel.Price;
                }
                decimal? discountPrice = null;
                if (Request.Form.ContainsKey("DiscountPrice"))
                {
                    var discountPriceString = Request.Form["DiscountPrice"].ToString()?.Trim();
                    if (!string.IsNullOrWhiteSpace(discountPriceString))
                    {
                        var cleanDiscountPriceString = discountPriceString.Replace(".", "").Replace(",", "").Trim();
                        if (decimal.TryParse(cleanDiscountPriceString, System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out var parsedDiscountPrice))
                        {
                            discountPrice = parsedDiscountPrice;
                            productViewModel.DiscountPrice = discountPrice;
                        }
                    }
                }
                else if (productViewModel.DiscountPrice.HasValue)
                {
                    discountPrice = productViewModel.DiscountPrice;
                }
                int stock = 0;
                if (Request.Form.ContainsKey("Stock"))
                {
                    var stockString = Request.Form["Stock"].ToString()?.Trim();
                    if (!string.IsNullOrWhiteSpace(stockString))
                    {
                        var cleanStockString = stockString.Replace(".", "").Replace(",", "").Trim();
                        if (int.TryParse(cleanStockString, System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out var parsedStock))
                        {
                            stock = parsedStock;
                            productViewModel.Stock = stock;
                        }
                    }
                }
                else if (productViewModel.Stock > 0)
                {
                    stock = productViewModel.Stock;
                }
                if (!ModelState.IsValid)
                {
                    var modelErrors = ModelState
                        .Where(ms => ms.Value != null && ms.Value.Errors.Count > 0)
                        .SelectMany(ms => 
                        {
                            var fieldName = ms.Key;
                            return ms.Value!.Errors.Select(e => 
                            {
                                var errorMsg = e.ErrorMessage;
                                if (string.IsNullOrWhiteSpace(errorMsg))
                                {
                                    errorMsg = e.Exception?.Message ?? $"Giá trị không hợp lệ cho trường '{fieldName}'";
                                }
                                return $"{fieldName}: {errorMsg}";
                            });
                        })
                        .ToList();

                    if (modelErrors.Any())
                    {
                        return Json(new { success = false, message = "Dữ liệu không hợp lệ", errors = modelErrors });
                    }
                }
                if (productViewModel.NewImages != null && productViewModel.NewImages.Any())
                {
                    var (isValid, errorMessage) = FileValidationHelper.ValidateImageFiles(
                        productViewModel.NewImages, 
                        maxSizeInMB: 5, 
                        maxFiles: 10);

                    if (!isValid)
                    {
                        return Json(new { success = false, message = errorMessage });
                    }
                }
                if (string.IsNullOrWhiteSpace(productViewModel.Name))
                {
                    return Json(new { success = false, message = "Tên sản phẩm không được để trống" });
                }
                var sanitizedName = (productViewModel.Name ?? string.Empty).Trim();
                var sanitizedSlug = (productViewModel.Slug ?? string.Empty).Trim();
                if (string.IsNullOrWhiteSpace(sanitizedSlug))
                {
                    sanitizedSlug = sanitizedName.ToLower()
                        .Replace(" ", "-")
                        .Replace("đ", "d")
                        .Replace("Đ", "d");
                }
                if (productViewModel.CategoryId <= 0)
                {
                    return Json(new { success = false, message = "Vui lòng chọn danh mục" });
                }
                var category = await _context.Categories
                    .FirstOrDefaultAsync(c => c.Id == productViewModel.CategoryId && !c.IsDeleted);
                if (category == null)
                {
                    return Json(new { success = false, message = "Danh mục không hợp lệ hoặc đã bị xóa" });
                }
                if (price <= 0)
                {
                    return Json(new { success = false, message = "Giá sản phẩm phải lớn hơn 0" });
                }
                if (discountPrice.HasValue && discountPrice.Value < 0)
                {
                    return Json(new { success = false, message = "Giá giảm không được âm" });
                }
                if (discountPrice.HasValue && discountPrice.Value > price)
                {
                    return Json(new { success = false, message = "Giá giảm không được lớn hơn giá gốc" });
                }
                if (stock < 0)
                {
                    return Json(new { success = false, message = "Số lượng tồn kho không được âm" });
                }
                var currentUserId = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
                var product = new Product
                {
                    Name = sanitizedName,
                    Slug = sanitizedSlug, 
                    Description = productViewModel.Description,
                    Price = price, 
                    DiscountPrice = discountPrice, 
                    Stock = stock, 
                    Brand = productViewModel.Brand,
                    Weight = productViewModel.Weight,
                    GripSize = productViewModel.GripSize,
                    Material = productViewModel.Material,
                    Colors = productViewModel.Colors,
                    CategoryId = productViewModel.CategoryId,
                    IsActive = productViewModel.IsActive,
                    IsFeatured = productViewModel.IsFeatured,
                    CreatedAt = DateTime.Now,
                    CreatedBy = currentUserId 
                };
                _context.Products.Add(product);
                try
                {
                    await _context.SaveChangesAsync();
                }
                catch (DbUpdateException dbEx)
                {
                    _logger.LogError(dbEx, "Database error when creating product");
                    var errorMessage = "Lỗi khi lưu sản phẩm vào database.";
                    if (dbEx.InnerException != null)
                    {
                        errorMessage += $" Chi tiết: {dbEx.InnerException.Message}";
                        if (dbEx.InnerException.Message.Contains("FOREIGN KEY"))
                        {
                            errorMessage = "Lỗi: Danh mục không hợp lệ hoặc đã bị xóa. Vui lòng chọn danh mục khác.";
                        }
                        else if (dbEx.InnerException.Message.Contains("UNIQUE") || dbEx.InnerException.Message.Contains("duplicate"))
                        {
                            errorMessage = "Lỗi: Slug hoặc tên sản phẩm đã tồn tại. Vui lòng thử tên khác.";
                        }
                        else if (dbEx.InnerException.Message.Contains("NOT NULL") || dbEx.InnerException.Message.Contains("required"))
                        {
                            errorMessage = "Lỗi: Thiếu thông tin bắt buộc. Vui lòng kiểm tra lại các trường bắt buộc.";
                        }
                    }

                    return Json(new { success = false, message = errorMessage });
                }
                if (productViewModel.NewImages != null && productViewModel.NewImages.Any())
                {
                    try
                    {
                        var imageUrls = await _cloudinaryService.UploadImagesAsync(productViewModel.NewImages, "products");
                        for (int i = 0; i < imageUrls.Count; i++)
                        {
                            var productImage = new ProductImage
                            {
                                ProductId = product.Id,
                                ImageUrl = imageUrls[i], 
                                DisplayOrder = i, 
                                IsPrimary = i == 0, 
                                AltText = product.Name, 
                                CreatedAt = DateTime.Now
                            };
                            _context.ProductImages.Add(productImage);
                        }
                        await _context.SaveChangesAsync();

                        _logger.LogInformation("Uploaded {ImageCount} images for product {ProductId} - {ProductName}", 
                            imageUrls.Count, product.Id, product.Name);
                    }
                    catch (Exception ex)
                    {
                        _logger.LogError(ex, "Error uploading images for product {ProductId} - {ProductName}", 
                            product.Id, product.Name);
                        return Json(new { success = false, message = $"Lỗi khi upload ảnh: {ex.Message}" });
                    }
                }
                var userId = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value ?? "Unknown";
                var userName = User.Identity?.Name ?? "Unknown";
                _cacheInvalidation.InvalidateProduct(product);

                _logger.LogInformation("Product created successfully - ProductId: {ProductId}, Name: {ProductName}, Price: {Price}, Stock: {Stock}, CreatedBy: {UserId} ({UserName})", 
                    product.Id, product.Name, product.Price, product.Stock, userId, userName);

                return Json(new { success = true, message = "Sản phẩm đã được tạo thành công!" });
            }
            catch (DbUpdateException dbEx)
            {
                var userId = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value ?? "Unknown";
                _logger.LogError(dbEx, "Database error when creating product - CreatedBy: {UserId}", userId);

                var errorMessage = "Lỗi khi lưu sản phẩm vào database.";
                if (dbEx.InnerException != null)
                {
                    errorMessage += $" Chi tiết: {dbEx.InnerException.Message}";
                    if (dbEx.InnerException.Message.Contains("FOREIGN KEY"))
                    {
                        errorMessage = "Lỗi: Danh mục không hợp lệ hoặc đã bị xóa. Vui lòng chọn danh mục khác.";
                    }
                    else if (dbEx.InnerException.Message.Contains("UNIQUE") || dbEx.InnerException.Message.Contains("duplicate"))
                    {
                        errorMessage = "Lỗi: Slug hoặc tên sản phẩm đã tồn tại. Vui lòng thử tên khác.";
                    }
                    else if (dbEx.InnerException.Message.Contains("NOT NULL") || dbEx.InnerException.Message.Contains("required"))
                    {
                        errorMessage = "Lỗi: Thiếu thông tin bắt buộc. Vui lòng kiểm tra lại các trường bắt buộc.";
                    }
                }

                return Json(new { success = false, message = errorMessage });
            }
            catch (Exception ex)
            {
                var userId = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value ?? "Unknown";
                _logger.LogError(ex, "Error creating product - CreatedBy: {UserId}", userId);
                var errorMessage = "Đã có lỗi xảy ra khi tạo sản phẩm.";
                if (ex.InnerException != null)
                {
                    errorMessage += $" Chi tiết: {ex.InnerException.Message}";
                }
                else
                {
                    errorMessage += $" Chi tiết: {ex.Message}";
                }

                return Json(new { success = false, message = errorMessage });
            }
        }
        public async Task<IActionResult> Edit(int? id)
        {
            if (id == null)
            {
                return NotFound();
            }

            var product = await _context.Products
                .Include(p => p.Images.Where(i => !i.IsDeleted))
                .FirstOrDefaultAsync(p => p.Id == id);

            if (product == null || product.IsDeleted)
            {
                return NotFound();
            }

            var viewModel = new ProductViewModel
            {
                Id = product.Id,
                Name = product.Name,
                Slug = product.Slug,
                Description = product.Description,
                Price = product.Price,
                DiscountPrice = product.DiscountPrice,
                Stock = product.Stock,
                Brand = product.Brand,
                Weight = product.Weight,
                GripSize = product.GripSize,
                Material = product.Material,
                CategoryId = product.CategoryId,
                IsActive = product.IsActive,
                IsFeatured = product.IsFeatured,
                ViewCount = product.ViewCount,
                CreatedAt = product.CreatedAt,
                UpdatedAt = product.UpdatedAt,
                ProductImages = product.Images
                    .OrderBy(i => i.DisplayOrder)
                    .Select(i => new ProductImageViewModel
                    {
                        Id = i.Id,
                        ImageUrl = i.ImageUrl,
                        DisplayOrder = i.DisplayOrder,
                        IsPrimary = i.IsPrimary,
                        AltText = i.AltText,
                        IsDeleted = i.IsDeleted
                    }).ToList()
            };

            ViewData["CategoryId"] = new SelectList(
                _context.Categories.Where(c => c.IsActive && !c.IsDeleted), 
                "Id", 
                "Name", 
                product.CategoryId);
            return View(viewModel);
        }
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(int id, ProductViewModel productViewModel)
        {
            try
            {
                if (id != productViewModel.Id)
                {
                    return Json(new { success = false, message = "ID không hợp lệ" });
                }
                ModelState.Remove("Price");
                ModelState.Remove("DiscountPrice");
                ModelState.Remove("Stock");
                ModelState.Remove("ImagesToDelete");
                decimal price = 0;
                if (Request.Form.ContainsKey("Price"))
                {
                    var priceString = Request.Form["Price"].ToString()?.Trim();
                    if (!string.IsNullOrWhiteSpace(priceString))
                    {
                        var cleanPriceString = priceString.Replace(".", "").Replace(",", "").Trim();
                        if (decimal.TryParse(cleanPriceString, System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out var parsedPrice))
                        {
                            price = parsedPrice;
                            productViewModel.Price = price;
                        }
                    }
                }
                else if (productViewModel.Price > 0)
                {
                    price = productViewModel.Price;
                }
                decimal? discountPrice = null;
                if (Request.Form.ContainsKey("DiscountPrice"))
                {
                    var discountPriceString = Request.Form["DiscountPrice"].ToString()?.Trim();
                    if (!string.IsNullOrWhiteSpace(discountPriceString))
                    {
                        var cleanDiscountPriceString = discountPriceString.Replace(".", "").Replace(",", "").Trim();
                        if (decimal.TryParse(cleanDiscountPriceString, System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out var parsedDiscountPrice))
                        {
                            discountPrice = parsedDiscountPrice;
                            productViewModel.DiscountPrice = discountPrice;
                        }
                    }
                }
                else if (productViewModel.DiscountPrice.HasValue)
                {
                    discountPrice = productViewModel.DiscountPrice;
                }
                int stock = 0;
                if (Request.Form.ContainsKey("Stock"))
                {
                    var stockString = Request.Form["Stock"].ToString()?.Trim();
                    if (!string.IsNullOrWhiteSpace(stockString))
                    {
                        var cleanStockString = stockString.Replace(".", "").Replace(",", "").Trim();
                        if (int.TryParse(cleanStockString, System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out var parsedStock))
                        {
                            stock = parsedStock;
                            productViewModel.Stock = stock;
                        }
                    }
                }
                else if (productViewModel.Stock > 0)
                {
                    stock = productViewModel.Stock;
                }
                if (!ModelState.IsValid)
                {
                    var modelErrors = ModelState
                        .Where(ms => ms.Value != null && ms.Value.Errors.Count > 0)
                        .SelectMany(ms => 
                        {
                            var fieldName = ms.Key;
                            return ms.Value!.Errors.Select(e => 
                            {
                                var errorMsg = e.ErrorMessage;
                                if (string.IsNullOrWhiteSpace(errorMsg))
                                {
                                    errorMsg = e.Exception?.Message ?? $"Giá trị không hợp lệ cho trường '{fieldName}'";
                                }
                                return $"{fieldName}: {errorMsg}";
                            });
                        })
                        .ToList();

                    if (modelErrors.Any())
                    {
                        return Json(new { success = false, message = "Dữ liệu không hợp lệ", errors = modelErrors });
                    }
                }
                var product = await _context.Products
                    .Include(p => p.Images) 
                    .FirstOrDefaultAsync(p => p.Id == id);

                if (product == null)
                {
                    return Json(new { success = false, message = "Không tìm thấy sản phẩm" });
                }

                if (product.IsDeleted)
                {
                    return Json(new { success = false, message = "Sản phẩm đã bị xóa, không thể chỉnh sửa" });
                }
                if (string.IsNullOrWhiteSpace(productViewModel.Name))
                {
                    return Json(new { success = false, message = "Tên sản phẩm không được để trống" });
                }
                if (string.IsNullOrWhiteSpace(productViewModel.Slug))
                {
                    productViewModel.Slug = productViewModel.Name.Trim().ToLower()
                        .Replace(" ", "-")
                        .Replace("đ", "d")
                        .Replace("Đ", "d");
                }
                if (productViewModel.CategoryId <= 0)
                {
                    return Json(new { success = false, message = "Vui lòng chọn danh mục" });
                }
                var category = await _context.Categories
                    .FirstOrDefaultAsync(c => c.Id == productViewModel.CategoryId && !c.IsDeleted);
                if (category == null)
                {
                    return Json(new { success = false, message = "Danh mục không hợp lệ hoặc đã bị xóa" });
                }
                if (price <= 0)
                {
                    return Json(new { success = false, message = "Giá sản phẩm phải lớn hơn 0" });
                }
                if (discountPrice.HasValue && discountPrice.Value < 0)
                {
                    return Json(new { success = false, message = "Giá giảm không được âm" });
                }
                if (discountPrice.HasValue && discountPrice.Value > price)
                {
                    return Json(new { success = false, message = "Giá giảm không được lớn hơn giá gốc" });
                }
                if (stock < 0)
                {
                    return Json(new { success = false, message = "Số lượng tồn kho không được âm" });
                }
                var sanitizedName = (productViewModel.Name ?? string.Empty).Trim();
                var sanitizedSlug = (productViewModel.Slug ?? string.Empty).Trim();
                if (string.IsNullOrWhiteSpace(sanitizedSlug))
                {
                    sanitizedSlug = sanitizedName.ToLower()
                        .Replace(" ", "-")
                        .Replace("đ", "d")
                        .Replace("Đ", "d");
                }
                var currentUserId = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
                product.Name = sanitizedName;
                product.Slug = sanitizedSlug; // Sử dụng Slug đã được normalize
                product.Description = productViewModel.Description?.Trim() ?? string.Empty;
                product.Price = price; // Sử dụng giá đã được parse
                product.DiscountPrice = discountPrice; // Sử dụng giá giảm đã được parse
                product.Stock = stock; // Sử dụng tồn kho đã được parse
                product.Brand = (productViewModel.Brand ?? string.Empty).Trim();
                product.Weight = (productViewModel.Weight ?? string.Empty).Trim();
                product.GripSize = (productViewModel.GripSize ?? string.Empty).Trim();
                product.Material = (productViewModel.Material ?? string.Empty).Trim();
                product.Colors = (productViewModel.Colors ?? string.Empty).Trim();
                product.CategoryId = productViewModel.CategoryId;
                product.IsActive = productViewModel.IsActive;
                product.IsFeatured = productViewModel.IsFeatured;
                product.UpdatedAt = DateTime.Now;
                product.UpdatedBy = currentUserId; // Lưu ID của user cập nhật sản phẩm (audit tracking)
                var imagesToDeleteIds = new List<int>();
                if (Request.Form.ContainsKey("ImagesToDelete"))
                {
                    var imagesToDeleteString = Request.Form["ImagesToDelete"].ToString()?.Trim();
                    if (!string.IsNullOrWhiteSpace(imagesToDeleteString))
                    {
                        imagesToDeleteIds = imagesToDeleteString
                            .Split(',', StringSplitOptions.RemoveEmptyEntries)
                            .Select(id => int.TryParse(id.Trim(), out var parsedId) ? parsedId : 0)
                            .Where(id => id > 0)
                            .Distinct()
                            .ToList();
                    }
                }
                else if (productViewModel.ImagesToDelete != null && productViewModel.ImagesToDelete.Any())
                {
                    imagesToDeleteIds = productViewModel.ImagesToDelete.Where(id => id > 0).Distinct().ToList();
                }
                if (imagesToDeleteIds.Any())
                {
                    var imagesToDelete = await _context.ProductImages
                        .IgnoreQueryFilters()
                        .Where(i => i.ProductId == product.Id && imagesToDeleteIds.Contains(i.Id))
                        .ToListAsync();

                    foreach (var image in imagesToDelete)
                    {
                        if (!string.IsNullOrEmpty(image.CloudinaryPublicId))
                        {
                            try
                            {
                                await _cloudinaryService.DeleteImageAsync(image.CloudinaryPublicId);
                                _logger.LogInformation("Deleted image from Cloudinary - ProductImageId: {ImageId}, PublicId: {PublicId}", 
                                    image.Id, image.CloudinaryPublicId);
                            }
                            catch (Exception cloudEx)
                            {
                                _logger.LogWarning(cloudEx, 
                                    "Failed to delete image from Cloudinary - ProductImageId: {ImageId}, PublicId: {PublicId}", 
                                    image.Id, image.CloudinaryPublicId);
                            }
                        }
                        _context.ProductImages.Remove(image);
                    }

                    _logger.LogInformation("Permanently deleted {Count} images for product {ProductId}", 
                        imagesToDelete.Count, product.Id);
                }
                if (productViewModel.NewImages != null && productViewModel.NewImages.Any())
                {
                    var (isValid, errorMessage) = FileValidationHelper.ValidateImageFiles(
                        productViewModel.NewImages, 
                        maxSizeInMB: 5, 
                        maxFiles: 10);

                    if (!isValid)
                    {
                        return Json(new { success = false, message = errorMessage });
                    }
                }
                if (productViewModel.NewImages != null && productViewModel.NewImages.Any())
                {
                    try
                    {
                        var imageUrls = await _cloudinaryService.UploadImagesAsync(productViewModel.NewImages, "products");
                        var maxDisplayOrder = product.Images.Where(i => !i.IsDeleted).Any()
                            ? product.Images.Where(i => !i.IsDeleted).Max(i => i.DisplayOrder)
                            : -1;
                        for (int i = 0; i < imageUrls.Count; i++)
                        {
                            var productImage = new ProductImage
                            {
                                ProductId = product.Id,
                                ImageUrl = imageUrls[i], 
                                DisplayOrder = maxDisplayOrder + i + 1, 
                                IsPrimary = false, 
                                AltText = product.Name, 
                                CreatedAt = DateTime.Now
                            };
                            _context.ProductImages.Add(productImage);
                        }
                    }
                    catch (Exception ex)
                    {
                        return Json(new { success = false, message = $"Lỗi khi upload ảnh: {ex.Message}" });
                    }
                }
                var oldPrice = product.Price;
                var oldStock = product.Stock;
                var oldName = product.Name;
                _context.Update(product);
                try
                {
                    await _context.SaveChangesAsync();
                }
                catch (DbUpdateException dbEx)
                {
                    _logger.LogError(dbEx, "Database error when updating product {ProductId}", id);
                    var errorMessage = "Lỗi khi lưu sản phẩm vào database.";
                    if (dbEx.InnerException != null)
                    {
                        errorMessage += $" Chi tiết: {dbEx.InnerException.Message}";
                        if (dbEx.InnerException.Message.Contains("FOREIGN KEY"))
                        {
                            errorMessage = "Lỗi: Danh mục không hợp lệ hoặc đã bị xóa. Vui lòng chọn danh mục khác.";
                        }
                        else if (dbEx.InnerException.Message.Contains("UNIQUE") || dbEx.InnerException.Message.Contains("duplicate"))
                        {
                            errorMessage = "Lỗi: Slug hoặc tên sản phẩm đã tồn tại. Vui lòng thử tên khác.";
                        }
                        else if (dbEx.InnerException.Message.Contains("NOT NULL") || dbEx.InnerException.Message.Contains("required"))
                        {
                            errorMessage = "Lỗi: Thiếu thông tin bắt buộc. Vui lòng kiểm tra lại các trường bắt buộc.";
                        }
                    }

                    return Json(new { success = false, message = errorMessage });
                }
                var userId = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value ?? "Unknown";
                var userName = User.Identity?.Name ?? "Unknown";
                _cacheInvalidation.InvalidateProduct(product);

                _logger.LogInformation("Product updated successfully - ProductId: {ProductId}, Name: {ProductName} (was: {OldName}), Price: {Price} (was: {OldPrice}), Stock: {Stock} (was: {OldStock}), UpdatedBy: {UserId} ({UserName})", 
                    product.Id, product.Name, oldName, product.Price, oldPrice, product.Stock, oldStock, userId, userName);

                return Json(new { success = true, message = "Sản phẩm đã được cập nhật thành công!" });
            }
            catch (DbUpdateConcurrencyException ex)
            {
                _logger.LogWarning(ex, "Concurrency exception when updating product {ProductId}", id);
                if (!ProductExists(productViewModel.Id))
                {
                    return Json(new { success = false, message = "Không tìm thấy sản phẩm. Có thể sản phẩm đã bị xóa." });
                }
                else
                {
                    return Json(new { success = false, message = "Lỗi cập nhật dữ liệu. Có thể sản phẩm đã bị thay đổi bởi người khác. Vui lòng tải lại trang và thử lại." });
                }
            }
            catch (DbUpdateException dbEx)
            {
                var userId = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value ?? "Unknown";
                _logger.LogError(dbEx, "Database error when updating product {ProductId} - UpdatedBy: {UserId}", id, userId);

                var errorMessage = "Lỗi khi lưu sản phẩm vào database.";
                if (dbEx.InnerException != null)
                {
                    errorMessage += $" Chi tiết: {dbEx.InnerException.Message}";
                    if (dbEx.InnerException.Message.Contains("FOREIGN KEY"))
                    {
                        errorMessage = "Lỗi: Danh mục không hợp lệ hoặc đã bị xóa. Vui lòng chọn danh mục khác.";
                    }
                    else if (dbEx.InnerException.Message.Contains("UNIQUE") || dbEx.InnerException.Message.Contains("duplicate"))
                    {
                        errorMessage = "Lỗi: Slug hoặc tên sản phẩm đã tồn tại. Vui lòng thử tên khác.";
                    }
                    else if (dbEx.InnerException.Message.Contains("NOT NULL") || dbEx.InnerException.Message.Contains("required"))
                    {
                        errorMessage = "Lỗi: Thiếu thông tin bắt buộc. Vui lòng kiểm tra lại các trường bắt buộc.";
                    }
                }

                return Json(new { success = false, message = errorMessage });
            }
            catch (Exception ex)
            {
                var userId = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value ?? "Unknown";
                _logger.LogError(ex, "Unexpected error when updating product {ProductId} - UpdatedBy: {UserId}", id, userId);
                var errorMessage = "Đã có lỗi xảy ra khi cập nhật sản phẩm.";
                if (ex.InnerException != null)
                {
                    errorMessage += $" Chi tiết: {ex.InnerException.Message}";
                }
                else
                {
                    errorMessage += $" Chi tiết: {ex.Message}";
                }

                return Json(new { success = false, message = errorMessage });
            }
        }
        [HttpPost, ActionName("Delete")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteConfirmed(int id)
        {
            try
            {
                var product = await _context.Products.FindAsync(id);
                if (product == null)
                {
                    _logger.LogWarning("Attempted to delete non-existent product with id {ProductId}", id);
                    return Json(new { success = false, message = "Không tìm thấy sản phẩm" });
                }
                if (product.IsDeleted)
                {
                    _logger.LogWarning("Attempted to delete already deleted product with id {ProductId}", id);
                    return Json(new { success = false, message = "Sản phẩm này đã bị xóa trước đó" });
                }
                var userId = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value ?? "Unknown";
                var userName = User.Identity?.Name ?? "Unknown";
                var currentUserId = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
                product.IsDeleted = true;
                product.IsActive = false;
                product.UpdatedAt = DateTime.Now;
                product.DeletedBy = currentUserId; 

                await _context.SaveChangesAsync();
                _cacheInvalidation.InvalidateProduct(product);

                _logger.LogWarning("Product soft deleted - ProductId: {ProductId}, Name: {ProductName}, Price: {Price}, Stock: {Stock}, DeletedBy: {UserId} ({UserName})", 
                    product.Id, product.Name, product.Price, product.Stock, userId, userName);

                return Json(new { success = true, message = "Đã xóa sản phẩm thành công" });
            }
            catch (DbUpdateException ex)
            {
                _logger.LogError(ex, "Database error when deleting product {ProductId}", id);
                return Json(new { success = false, message = "Không thể xóa sản phẩm. Có thể sản phẩm này đang được sử dụng trong hệ thống (đơn hàng, giỏ hàng, v.v.)" });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Unexpected error when deleting product {ProductId}", id);
                return Json(new { success = false, message = "Đã có lỗi xảy ra khi xóa sản phẩm. Vui lòng thử lại sau." });
            }
        }
        [HttpPost]
        [IgnoreAntiforgeryToken]
        public async Task<IActionResult> ToggleFlashSale(int id, bool isFlashSale)
        {
            try
            {
                var product = await _context.Products.FindAsync(id);
                if (product == null)
                {
                    return Json(new { success = false, message = "Không tìm thấy sản phẩm" });
                }

                product.IsFeatured = isFlashSale;
                product.UpdatedAt = DateTime.Now;
                await _context.SaveChangesAsync();
                _cacheInvalidation.InvalidateProduct(product);

                return Json(new { success = true, message = "Cập nhật trạng thái xu hướng thành công" });
            }
            catch (Exception)
            {
                return Json(new { success = false, message = "Có lỗi xảy ra" });
            }
        }
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> UploadImage(IFormFile file)
        {
            try
            {
                if (file == null || file.Length == 0)
                {
                    return Json(new { success = false, message = "Không có file được chọn." });
                }

                var (isValid, errorMessage) = FileValidationHelper.ValidateImageFile(file, maxSizeInMB: 5);
                if (!isValid)
                {
                    return Json(new { success = false, message = errorMessage });
                }

                var imageUrl = await _cloudinaryService.UploadImageAsync(file, "products/content");
                if (string.IsNullOrEmpty(imageUrl))
                {
                    return Json(new { success = false, message = "Không thể upload ảnh." });
                }

                return Json(new { success = true, url = imageUrl });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error uploading image for product description");
                return Json(new { success = false, message = "Lỗi khi upload ảnh." });
            }
        }
        private bool ProductExists(int id)
        {
            return _context.Products.Any(e => e.Id == id);
        }
    }
}

