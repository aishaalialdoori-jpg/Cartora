using Cartora.Models;

namespace Cartora.ViewModels
{
    public class CategoryTile
    {
        public string Name { get; set; } = string.Empty;
        public string Slug { get; set; } = string.Empty;
        public int ProductCount { get; set; }
        public string? ImagePath { get; set; }
    }

    public class BrandTile
    {
        public string Name { get; set; } = string.Empty;
        public int Count { get; set; }
    }

    public class HomeViewModel
    {
        public List<CategoryTile> Categories { get; set; } = new();
        public List<Product> Featured { get; set; } = new();
        public List<Product> NewArrivals { get; set; } = new();
        public List<Product> OnSale { get; set; } = new();
        public List<BrandTile> Brands { get; set; } = new();
    }
}