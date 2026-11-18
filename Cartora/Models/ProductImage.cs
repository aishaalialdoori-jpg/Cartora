using System.ComponentModel.DataAnnotations;

namespace Cartora.Models
{
    public class ProductImage
    {
        public int Id { get; set; }

        public int ProductId { get; set; }
        public Product? Product { get; set; }

        // Example: /uploads/products/red-sneakers-1.jpg
        [Required]
        [MaxLength(300)]
        public string ImagePath { get; set; } = string.Empty;

        // Short description for screen readers and SEO
        [MaxLength(200)]
        public string? AltText { get; set; }

        // The first picture shown on cards and at the top of the gallery
        public bool IsPrimary { get; set; } = false;

        // Order inside the gallery (0, 1, 2 ...)
        public int SortOrder { get; set; }
    }
}