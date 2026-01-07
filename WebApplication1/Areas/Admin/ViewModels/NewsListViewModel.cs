using Microsoft.AspNetCore.Mvc.Rendering;

namespace WebApplication1.Areas.Admin.ViewModels
{
    public class NewsListViewModel
    {
        public List<NewsListItemViewModel> Items { get; set; } = new();

        public int CurrentPage { get; set; } = 1;

        public int TotalPages { get; set; }

        public int TotalItems { get; set; }

        public string? SearchTerm { get; set; }

        public int? CategoryFilter { get; set; }

        public bool? PublishedFilter { get; set; }

        public IEnumerable<SelectListItem> CategoryOptions { get; set; } = new List<SelectListItem>();
    }

    public class NewsListItemViewModel
    {
        public int Id { get; set; }

        public string Title { get; set; } = string.Empty;

        public string? Category { get; set; }

        public string? AuthorName { get; set; }

        public DateTime? PublishedAt { get; set; }

        public int ViewCount { get; set; }

        public bool IsPublished { get; set; }

        public bool IsFeatured { get; set; }

        public string? ImageUrl { get; set; }

        public DateTime CreatedAt { get; set; }
        public DateTime? UpdatedAt { get; set; }
        public string? CreatedByName { get; set; }
        public string? UpdatedByName { get; set; }
    }
}




