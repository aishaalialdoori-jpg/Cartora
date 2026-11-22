namespace Cartora.Models
{
    // One row each time a code is used on an order. Lets us hide a code from a customer
    // who already used it, and count uses per customer.
    public class DiscountRedemption
    {
        public int Id { get; set; }

        public int DiscountCodeId { get; set; }
        public DiscountCode? DiscountCode { get; set; }

        public int OrderId { get; set; }

        // Null for guests. Guests are matched by email instead.
        public string? ApplicationUserId { get; set; }

        public string Email { get; set; } = string.Empty;

        public DateTime UsedAt { get; set; } = DateTime.UtcNow;
    }
}
