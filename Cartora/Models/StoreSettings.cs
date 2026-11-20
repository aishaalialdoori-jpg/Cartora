using System.Globalization;

namespace Cartora.Models
{
    public class StoreSettings
    {
        public string StoreName { get; set; } = "Cartora";
        public string Currency { get; set; } = "USD";
        public decimal FreeShippingThreshold { get; set; } = 200;
        public decimal ShippingFee { get; set; } = 15;

        // Shown on receipts and emails
        public string Address { get; set; } = string.Empty;
        public string ContactPhone { get; set; } = string.Empty;
        public string ContactEmail { get; set; } = string.Empty;
        public string TaxNumber { get; set; } = string.Empty;

        // Turns 89 into "USD 89.00" everywhere in the store
        public string Format(decimal amount)
        {
            return $"{Currency} {amount.ToString("N2", CultureInfo.InvariantCulture)}";
        }
    }
}