using System.ComponentModel.DataAnnotations;

namespace Cartora.ViewModels
{
    public class RegisterViewModel
    {
        [Required(ErrorMessage = "Please enter your full name.")]
        [StringLength(100, MinimumLength = 2, ErrorMessage = "Your name must be between 2 and 100 characters.")]
        [Display(Name = "Full name")]
        public string FullName { get; set; } = string.Empty;

        [Required(ErrorMessage = "Please enter your email.")]
        [EmailAddress(ErrorMessage = "That doesn't look like a valid email address.")]
        public string Email { get; set; } = string.Empty;

        [Phone(ErrorMessage = "That doesn't look like a valid phone number.")]
        [StringLength(30)]
        [Display(Name = "Phone (optional)")]
        public string? Phone { get; set; }

        [Required(ErrorMessage = "Please choose a password.")]
        [StringLength(100, MinimumLength = 6, ErrorMessage = "Your password must be at least 6 characters.")]
        [DataType(DataType.Password)]
        public string Password { get; set; } = string.Empty;

        [Required(ErrorMessage = "Please type your password again.")]
        [DataType(DataType.Password)]
        [Display(Name = "Confirm password")]
        [Compare("Password", ErrorMessage = "The two passwords do not match.")]
        public string ConfirmPassword { get; set; } = string.Empty;

        // "Customer", "BusinessBuyer" or "Seller"
        [Display(Name = "Account type")]
        public string AccountType { get; set; } = "Customer";

        [StringLength(150)]
        [Display(Name = "Business name")]
        public string? BusinessName { get; set; }

        [StringLength(50)]
        [Display(Name = "Tax registration number (TRN)")]
        public string? TaxRegistrationNumber { get; set; }

        public string? ReturnUrl { get; set; }
    }

    public class LoginViewModel
    {
        [Required(ErrorMessage = "Please enter your email.")]
        [EmailAddress(ErrorMessage = "That doesn't look like a valid email address.")]
        public string Email { get; set; } = string.Empty;

        [Required(ErrorMessage = "Please enter your password.")]
        [DataType(DataType.Password)]
        public string Password { get; set; } = string.Empty;

        [Display(Name = "Remember me")]
        public bool RememberMe { get; set; }

        public string? ReturnUrl { get; set; }
    }

    public class ProfileViewModel
    {
        [Required(ErrorMessage = "Please enter your full name.")]
        [StringLength(100, MinimumLength = 2, ErrorMessage = "Your name must be between 2 and 100 characters.")]
        [Display(Name = "Full name")]
        public string FullName { get; set; } = string.Empty;

        [Phone(ErrorMessage = "That doesn't look like a valid phone number.")]
        [StringLength(30)]
        public string? Phone { get; set; }

        // Shown but not editable
        public string Email { get; set; } = string.Empty;
        public string AccountType { get; set; } = string.Empty;
        public DateTime MemberSince { get; set; }

        // The items this person offered through "Sell to us" (filled in by the controller)
        public List<Cartora.Models.SellRequest> SellRequests { get; set; } = new();
    }

    public class ChangePasswordViewModel
    {
        [Required(ErrorMessage = "Please enter your current password.")]
        [DataType(DataType.Password)]
        [Display(Name = "Current password")]
        public string CurrentPassword { get; set; } = string.Empty;

        [Required(ErrorMessage = "Please choose a new password.")]
        [StringLength(100, MinimumLength = 6, ErrorMessage = "Your password must be at least 6 characters.")]
        [DataType(DataType.Password)]
        [Display(Name = "New password")]
        public string NewPassword { get; set; } = string.Empty;

        [Required(ErrorMessage = "Please type the new password again.")]
        [DataType(DataType.Password)]
        [Display(Name = "Confirm new password")]
        [Compare("NewPassword", ErrorMessage = "The two passwords do not match.")]
        public string ConfirmNewPassword { get; set; } = string.Empty;
    }
}