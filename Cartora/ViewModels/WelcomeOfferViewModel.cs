namespace Cartora.ViewModels
{
    public class WelcomeOfferViewModel
    {
        public string Code { get; set; } = string.Empty;

        // Example: "10% off" or "AED 20.00 off"
        public string DiscountText { get; set; } = string.Empty;

        // Example: "AED 150.00" (null when there is no minimum)
        public string? MinimumText { get; set; }
    }
}