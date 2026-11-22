using System.ComponentModel.DataAnnotations;

namespace Cartora.Models
{
    // One size of one product, with its own stock, e.g. "M" with 12 in stock
    public class ProductSize
    {
        public int Id { get; set; }

        public int ProductId { get; set; }
        public Product? Product { get; set; }

        // "S", "M", "L", "XL", "42", "One size" ...
        [Required]
        [MaxLength(20)]
        public string Name { get; set; } = string.Empty;

        public int StockQuantity { get; set; }

        // The admin can switch a size off without deleting it
        public bool IsAvailable { get; set; } = true;

        // Order shown on the product page (0, 1, 2 ...)
        public int SortOrder { get; set; }
    }
}
