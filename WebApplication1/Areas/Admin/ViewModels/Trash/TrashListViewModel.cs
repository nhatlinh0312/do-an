using Microsoft.AspNetCore.Mvc.Rendering;

namespace WebApplication1.Areas.Admin.ViewModels.Trash
{
    /// <summary>
    /// ViewModel gốc cho trang thùng rác.
    /// </summary>
    public class TrashListViewModel
    {
        public string SelectedEntityType { get; set; } = TrashEntityTypes.Banner;

        public List<SelectListItem> EntityTypeOptions { get; set; } = new();

        public List<TrashItemViewModel> Items { get; set; } = new();

        public bool IsEntityTypeSupported { get; set; }

        public string? UnsupportedMessage { get; set; }

        public string EntityDisplayName { get; set; } = "Dữ liệu";

        public string RestoreActionName { get; set; } = string.Empty;

        public string? DeleteActionName { get; set; }

        public bool SupportsPermanentDelete { get; set; }

        // Các tham số lọc
        public string? Search { get; set; }

        public string? DateFrom { get; set; }

        public string? DateTo { get; set; }

        public string SortBy { get; set; } = "date-desc"; // date-desc, date-asc, name-asc, name-desc

        public int TotalCount { get; set; }

        public int FilteredCount { get; set; }

        public int CurrentPage { get; set; } = 1;

        public int TotalPages { get; set; } = 1;

        public int PageSize { get; set; } = 10;
    }

    /// <summary>
    /// Định nghĩa các entity được hiển thị trong thùng rác.
    /// </summary>
    public static class TrashEntityTypes
    {
        public const string Banner = "banner";
        public const string Product = "product";
        public const string Category = "category";
        public const string News = "news";
        public const string NewsCategory = "news-category";
        public const string Coupon = "coupon";
        public const string Order = "order";
        public const string User = "user";

        public static readonly IReadOnlyList<string> All = new[]
        {
            Banner,
            Product,
            Category,
            News,
            NewsCategory,
            Coupon,
            Order,
            User
        };
    }
}

