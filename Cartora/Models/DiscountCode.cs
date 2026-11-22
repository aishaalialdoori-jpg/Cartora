using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace Cartora.Models
{
    public enum DiscountType
    {
        Percentage,   // e.g. 10 means 10% off
        FixedAmount   // e.g. 20 means AED 20 off the order
    }

    public class DiscountCode
    {
        public int Id { get; set; }

        // What the customer types, e.g. WELCOME10 (stored in capital letters)
        [Required]
        [MaxLength(40)]
        public string Code { get; set; } = string.Empty;

        [MaxLength(200)]
        public string? Description { get; set; }

        public DiscountType DiscountType { get; set; } = DiscountType.Percentage;

        [Column(TypeName = "decimal(18,2)")]
        public decimal Value { get; set; }

        // The order subtotal must reach this amount for the code to work
        [Column(TypeName = "decimal(18,2)")]
        public decimal? MinimumOrderAmount { get; set; }

        // Null means unlimited uses in total
        public int? MaxUses { get; set; }
        public int TimesUsed { get; set; } = 0;

        // Null means unlimited. 1 means each customer can use the code once.
        public int? MaxUsesPerCustomer { get; set; }

        // Only customers with no previous order can use it (WELCOME10)
        public bool FirstOrderOnly { get; set; } = false;

        public DateTime? ExpiresAt { get; set; }

        // Shown to customers in their cart so they can apply it. Turn off for private codes.
        public bool IsPublic { get; set; } = true;

        public bool IsActive { get; set; } = true;

        // Not used any more (the old "welcome code" switch). A welcome code is now a code with
        // FirstOrderOnly turned on. The column stays so no data is lost.
        public bool IsWelcomeCode { get; set; } = false;

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

        public ICollection<DiscountRedemption> Redemptions { get; set; } = new List<DiscountRedemption>();
    }
}
