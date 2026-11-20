using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace Cartora.Models
{
    public enum PaymentMethod
    {
        Card,
        CashOnDelivery
    }

    public enum PaymentStatus
    {
        Pending,   // cash on delivery, or card not yet confirmed
        Paid,
        Failed,
        Refunded
    }

    public enum OrderStatus
    {
        Pending,
        Confirmed,
        Shipped,
        Delivered,
        Cancelled
    }

    public class Order
    {
        public int Id { get; set; }

        // Friendly number shown on the receipt, e.g. CAR-20261113-0001
        [Required]
        [MaxLength(40)]
        public string OrderNumber { get; set; } = string.Empty;

        // Null means the customer checked out as a guest
        public string? ApplicationUserId { get; set; }
        public ApplicationUser? ApplicationUser { get; set; }

        [Required]
        [MaxLength(150)]
        public string CustomerName { get; set; } = string.Empty;

        [Required]
        [MaxLength(200)]
        public string Email { get; set; } = string.Empty;

        [Required]
        [MaxLength(30)]
        public string Phone { get; set; } = string.Empty;

        [Required]
        [MaxLength(300)]
        public string ShippingAddress { get; set; } = string.Empty;

        [Required]
        [MaxLength(100)]
        public string City { get; set; } = string.Empty;

        [MaxLength(500)]
        public string? Notes { get; set; }

        [Column(TypeName = "decimal(18,2)")]
        public decimal Subtotal { get; set; }

        [Column(TypeName = "decimal(18,2)")]
        public decimal DiscountAmount { get; set; }

        [Column(TypeName = "decimal(18,2)")]
        public decimal ShippingFee { get; set; }

        [Column(TypeName = "decimal(18,2)")]
        public decimal Total { get; set; }

        // We keep the code text so the receipt still shows it even if
        // the admin later edits or deletes the discount code.
        [MaxLength(40)]
        public string? DiscountCodeUsed { get; set; }

        public PaymentMethod PaymentMethod { get; set; }
        public PaymentStatus PaymentStatus { get; set; } = PaymentStatus.Pending;
        public OrderStatus Status { get; set; } = OrderStatus.Pending;

        [MaxLength(100)]
        public string? PaymentReference { get; set; }

        // A long random value in the order links, so guests can see only their own order
        [MaxLength(40)]
        public string AccessToken { get; set; } = string.Empty;

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

        public ICollection<OrderItem> Items { get; set; } = new List<OrderItem>();
    }
}