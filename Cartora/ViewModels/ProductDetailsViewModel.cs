using Cartora.Models;

namespace Cartora.ViewModels
{
    public class ProductDetailsViewModel
    {
        public Product Product { get; set; } = null!;
        public List<Product> Related { get; set; } = new();
        public bool ShowWholesale { get; set; }
    }
}