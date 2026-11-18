using Cartora.Models;

namespace Cartora.ViewModels
{
    public class ProductListViewModel
    {
        public List<Product> Products { get; set; } = new();
        public List<Category> Categories { get; set; } = new();

        // What the visitor chose
        public string? Query { get; set; }
        public string? Category { get; set; }
        public string Sort { get; set; } = "featured";
        public decimal? MinPrice { get; set; }
        public decimal? MaxPrice { get; set; }
        public bool OnSale { get; set; }

        // Paging
        public int Page { get; set; } = 1;
        public int TotalPages { get; set; } = 1;
        public int TotalCount { get; set; }

        public string? CategoryName { get; set; }
    }
}
