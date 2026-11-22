using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace Cartora.Models
{
    public enum SellRequestStatus
    {
        New,
        Reviewing,
        Offered,
        Accepted,
        Declined
    }

    // "Sell to us": a person offers an item to the store (consumer to business)
    public class SellRequest
    {
        public int Id { get; set; }

        public string? ApplicationUserId { get; set; }

        [Required, MaxLength(150)]
        public string FullName { get; set; } = string.Empty;

        [Required, MaxLength(200)]
        public string Email { get; set; } = string.Empty;

        [Required, MaxLength(30)]
        public string Phone { get; set; } = string.Empty;

        [Required, MaxLength(200)]
        public string ItemName { get; set; } = string.Empty;

        [MaxLength(100)]
        public string? Brand { get; set; }

        [MaxLength(40)]
        public string Condition { get; set; } = "Good";

        [MaxLength(2000)]
        public string? Description { get; set; }

        [Column(TypeName = "decimal(18,2)")]
        public decimal? AskingPrice { get; set; }

        // What the store offers (filled in by the admin)
        [Column(TypeName = "decimal(18,2)")]
        public decimal? OfferedPrice { get; set; }

        // Web paths of the photos, separated by semicolons
        [MaxLength(1000)]
        public string? PhotoPaths { get; set; }

        public SellRequestStatus Status { get; set; } = SellRequestStatus.New;

        [MaxLength(1000)]
        public string? AdminNote { get; set; }

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

        [NotMapped]
        public string[] Photos => string.IsNullOrWhiteSpace(PhotoPaths)
            ? Array.Empty<string>()
            : PhotoPaths.Split(';', StringSplitOptions.RemoveEmptyEntries);
    }
}
