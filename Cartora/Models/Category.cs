using System.ComponentModel.DataAnnotations;

namespace Cartora.Models
{
    public class Category
    {
        public int Id { get; set; }

        [Required]
        [MaxLength(100)]
        public string Name { get; set; } = string.Empty;

        // Used in web addresses, e.g. /Products?category=women-fashion
        [Required]
        [MaxLength(120)]
        public string Slug { get; set; } = string.Empty;

        [MaxLength(300)]
        public string? ImagePath { get; set; }

        // Lower numbers appear first in menus
        public int DisplayOrder { get; set; }

        public bool IsActive { get; set; } = true;

        public ICollection<Product> Products { get; set; } = new List<Product>();
    }
}