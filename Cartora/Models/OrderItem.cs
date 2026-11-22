using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace Cartora.Models
{
    public class OrderItem
    {
        public int Id { get; set; }

        public int OrderId { get; set; }
        public Order? Order { get; set; }

        public int ProductId { get; set; }
        public Product? Product { get; set; }

        // Snapshots: copied at purchase time so the receipt never changes,
        // even if the product is renamed or its price changes later.
        [Required]
        [MaxLength(200)]
        public string ProductName { get; set; } = string.Empty;

        [MaxLength(300)]
        public string? ImagePath { get; set; }

        // The size the customer chose (null for products without sizes)
        [MaxLength(20)]
        public string? Size { get; set; }

        // Material at the time of purchase
        [MaxLength(100)]
        public string? Material { get; set; }

        [Column(TypeName = "decimal(18,2)")]
        public decimal UnitPrice { get; set; }

        public int Quantity { get; set; }

        // When the seller marked this item as shipped (null = not shipped yet)
        public DateTime? ShippedAt { get; set; }

        [NotMapped]
        public decimal LineTotal => UnitPrice * Quantity;
    }
}