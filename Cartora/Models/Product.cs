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

        [Column(TypeName = "decimal(18,2)")]
        public decimal Price { get; set; }

        // If set and higher than Price, the product is shown as "on sale"
        [Column(TypeName = "decimal(18,2)")]
        public decimal? OldPrice { get; set; }

        public int StockQuantity { get; set; }

        public bool IsActive { get; set; } = true;
        public bool IsFeatured { get; set; } = false;

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

        public int CategoryId { get; set; }
        public Category? Category { get; set; }

        // Only used for the marketplace extension later (C2C, Part 15).
        // Null means the product is sold by the store itself.
        public string? SellerId { get; set; }

        // A product can have many pictures
        public ICollection<ProductImage> Images { get; set; } = new List<ProductImage>();
    }
}