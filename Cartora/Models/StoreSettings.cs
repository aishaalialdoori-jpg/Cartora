using System.Globalization;

namespace Cartora.Models
{
    // Filled from the "Store" section of appsettings.json
    public class StoreSettings
    {
        public string StoreName { get; set; } = "Cartora";
        public string Currency { get; set; } = "AED";
        public decimal FreeShippingThreshold { get; set; } = 150;
        public decimal ShippingFee { get; set; } = 15;

        // Shown on receipts, emails, the Contact page and the footer
        public string Address { get; set; } = string.Empty;
        public string ContactPhone { get; set; } = string.Empty;
        public string ContactEmail { get; set; } = string.Empty;
        public string TaxNumber { get; set; } = string.Empty;

        // Shown on the Contact page. One line per day range, separated by a pipe.
        // Example: "Saturday to Thursday: 9:00 AM to 9:00 PM|Friday: 2:00 PM to 9:00 PM"
        public string OpeningHours { get; set; } = "Saturday to Thursday: 9:00 AM to 9:00 PM|Friday: 2:00 PM to 9:00 PM";

        // The sentence about VAT used on the Terms and Shipping pages
        public string VatStatement { get; set; } = "All prices are shown in AED and include 5% VAT.";

        public string[] OpeningHoursLines =>
            OpeningHours.Split('|', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        // Turns 89 into "AED 89.00" everywhere in the store
        public string Format(decimal amount)
        {
            return $"{Currency} {amount.ToString("N2", CultureInfo.InvariantCulture)}";
        }
    }
}
