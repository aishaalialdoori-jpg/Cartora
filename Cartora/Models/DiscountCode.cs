using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace Cartora.Models
{
    public enum DiscountType
    {
        Percentage,   // e.g. 10 means 10% off
        FixedAmount   // e.g. 15 means 15 off the order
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

        // Null means unlimited uses
        public int? MaxUses { get; set; }
        public int TimesUsed { get; set; } = 0;

        public DateTime? ExpiresAt { get; set; }

        public bool IsActive { get; set; } = true;

        // The one code shown in the first-visit pop-up and header banner
        public bool IsWelcomeCode { get; set; } = false;

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    }
}