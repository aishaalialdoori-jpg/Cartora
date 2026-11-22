using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace Cartora.Models
{
    public class Product
    {
        public int Id { get; set; }

        [Required]
        [MaxLength(200)]
        public string Name { get; set; } = string.Empty;

        [Required]
        [MaxLength(220)]
        public string Slug { get; set; } = string.Empty;

        [MaxLength(3000)]
        public string? Description { get; set; }

        [MaxLength(60)]
        public string? Sku { get; set; }

        [MaxLength(100)]
        public string? Brand { get; set; }

        // What the product is made of, e.g. "100% cotton" (shown on the product page and used as a filter)
        [MaxLength(100)]
        public string? Material { get; set; }

        [Column(TypeName = "decimal(18,2)")]
        public decimal Price { get; set; }

        // If set and higher than Price, the product is shown as "on sale"
        [Column(TypeName = "decimal(18,2)")]
        public decimal? OldPrice { get; set; }

        // Wholesale price for approved business buyers (null = no wholesale price)
        [Column(TypeName = "decimal(18,2)")]
        public decimal? WholesalePrice { get; set; }

        // How many items a business buyer must order to get the wholesale price
        public int WholesaleMinQty { get; set; } = 1;

        // Always the number that can be bought right now.
        // For products with sizes it is kept equal to the stock of the available sizes.
        public int StockQuantity { get; set; }

        // True when the product is sold in sizes (the sizes are in the ProductSizes table)
        public bool HasSizes { get; set; }

        public bool IsActive { get; set; } = true;
        public bool IsFeatured { get; set; } = false;

        // Products listed by a seller stay hidden until the store approves them
        public bool IsApproved { get; set; } = true;

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

        public int CategoryId { get; set; }
        public Category? Category { get; set; }

        // Null means the product is sold by the store itself.
        // Otherwise it is the id of the seller's account (Part 15).
        public string? SellerId { get; set; }

        // A product can have many pictures
        public ICollection<ProductImage> Images { get; set; } = new List<ProductImage>();

        // Sizes with their own stock, e.g. S, M, L or 40, 41, 42
        public ICollection<ProductSize> Sizes { get; set; } = new List<ProductSize>();
    }
}
