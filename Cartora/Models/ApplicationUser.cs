using Microsoft.AspNetCore.Identity;

namespace Cartora.Models
{
    public class ApplicationUser : IdentityUser
    {
        public string FullName { get; set; } = string.Empty;

        // What kind of account the person asked for: "Customer", "BusinessBuyer", "Seller" or "Admin".
        // Business buyer and seller accounts only get their special role once the store approves them
        // (the role is what actually gives access; this field records what was requested).
        public string AccountType { get; set; } = "Customer";

        // For business buyers and sellers
        public string? BusinessName { get; set; }
        public string? TaxRegistrationNumber { get; set; }

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    }
}
