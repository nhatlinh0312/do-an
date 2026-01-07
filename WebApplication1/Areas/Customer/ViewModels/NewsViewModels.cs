using System.ComponentModel.DataAnnotations;

namespace WebApplication1.Areas.Customer.ViewModels
{
    public class CustomerNewsListViewModel
    {
        public List<CustomerNewsItemViewModel> FeaturedNews { get; set; } = new();
        public List<CustomerNewsItemViewModel> News { get; set; } = new();
        public int CurrentPage { get; set; } = 1;
        public int TotalPages { get; set; }
        public string? SearchTerm { get; set; }
        public int? CategoryFilter { get; set; }
        public List<CustomerNewsCategoryViewModel> Categories { get; set; } = new();
    }

    public class CustomerNewsItemViewModel
    {
        public int Id { get; set; }
        public string Title { get; set; } = string.Empty;
        public string Slug { get; set; } = string.Empty;
        public string? Summary { get; set; }
        public string? ImageUrl { get; set; }
        public string? Category { get; set; }
        public string? AuthorName { get; set; }
        public DateTime? PublishedAt { get; set; }
        public int ViewCount { get; set; }
        public bool IsFeatured { get; set; }
        public string? Tags { get; set; }
    }

    public class CustomerNewsDetailsViewModel
    {
        public CustomerNewsItemViewModel News { get; set; } = new();
        public List<CustomerNewsItemViewModel> RelatedNews { get; set; } = new();
    }

    public class CustomerNewsCategoryViewModel
    {
        public int Id { get; set; }
        public string Name { get; set; } = string.Empty;
    }
}

