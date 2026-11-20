namespace Cartora.ViewModels
{
    public class CheckoutPageViewModel
    {
        public string FullName { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;
        public string? Phone { get; set; }
        public bool IsLoggedIn { get; set; }
        public bool CardEnabled { get; set; }
    }
}