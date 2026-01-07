using WebApplication1.Models.Entities;

namespace WebApplication1.Areas.Customer.ViewModels
{
    public class ProductListViewModel
    {
        public List<Product> Products { get; set; } = new List<Product>();
        public string CategoryName { get; set; } = "Tất Cả Sản Phẩm";
        public string? CurrentCategorySlug { get; set; }
        public string CurrentSort { get; set; } = "newest";
        public bool IsFeaturedFilter { get; set; } = false;
        public string? SearchKeyword { get; set; }
        public decimal? MinPriceFilter { get; set; }
        public decimal? MaxPriceFilter { get; set; }
        public bool HasActivePriceFilter => MinPriceFilter.HasValue || MaxPriceFilter.HasValue;
        public string? BrandFilter { get; set; }
        public List<string> AvailableBrands { get; set; } = new List<string>();
        
        public int CurrentPage { get; set; } = 1;
        public int PageSize { get; set; } = 12;
        public int TotalItems { get; set; }
        public int TotalPages => (int)Math.Ceiling((double)TotalItems / PageSize);
        public bool HasPreviousPage => CurrentPage > 1;
        public bool HasNextPage => CurrentPage < TotalPages;
    }
}

