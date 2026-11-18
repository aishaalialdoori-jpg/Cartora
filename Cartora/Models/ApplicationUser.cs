using Microsoft.AspNetCore.Identity;

namespace Cartora.Models
{
    public class ApplicationUser : IdentityUser
    {
        public string FullName { get; set; } = string.Empty;

        // "Customer", "BusinessBuyer", "Seller", or "Admin"
        // We also use Identity Roles for permissions, but this field makes it
        // fast to check "what kind of account is this" without an extra lookup.
        // BusinessBuyer and Seller are used later (Part 15: B2B and C2C).
        public string AccountType { get; set; } = "Customer";

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    }
}