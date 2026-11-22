using System.ComponentModel.DataAnnotations;
using Cartora.Models;

namespace Cartora.ViewModels
{
    // ------------------------- ORDERS -------------------------
    public class AdminOrderListViewModel
    {
        public List<Order> Orders { get; set; } = new();
        public Dictionary<OrderStatus, int> Counts { get; set; } = new();
        public string? Q { get; set; }
        public string? Status { get; set; }
        public string? Payment { get; set; }
        public int Page { get; set; } = 1;
        public int TotalPages { get; set; } = 1;
        public int TotalCount { get; set; }
        public int AllCount => Counts.Values.Sum();
    }

    // ------------------------- CUSTOMERS -------------------------
    public class CustomerRow
    {
        public ApplicationUser User { get; set; } = null!;
        public int OrderCount { get; set; }
        public decimal Spent { get; set; }
        public bool Locked { get; set; }
    }

    public class AdminCustomerListViewModel
    {
        public List<CustomerRow> Customers { get; set; } = new();
        public string? Q { get; set; }
        public int Page { get; set; } = 1;
        public int TotalPages { get; set; } = 1;
        public int TotalCount { get; set; }
    }

    public class AdminCustomerDetailsViewModel
    {
        public ApplicationUser User { get; set; } = null!;
        public List<Order> Orders { get; set; } = new();
        public decimal Spent { get; set; }
        public bool Locked { get; set; }
        public bool Approved { get; set; }
    }

    // ------------------------- DISCOUNT CODES -------------------------
    public class DiscountFormViewModel
    {
        public int Id { get; set; }

        [Required(ErrorMessage = "Please enter a code.")]
        [StringLength(40, MinimumLength = 3, ErrorMessage = "A code needs 3 to 40 characters.")]
        public string Code { get; set; } = string.Empty;

        [StringLength(200)]
        public string? Description { get; set; }

        [Display(Name = "Type")]
        public DiscountType DiscountType { get; set; } = DiscountType.Percentage;

        [Range(0.01, 1000000, ErrorMessage = "Please enter an amount above 0.")]
        public decimal Value { get; set; }

        [Range(0.01, 1000000, ErrorMessage = "Please enter an amount above 0, or leave it empty.")]
        [Display(Name = "Minimum order")]
        public decimal? MinimumOrderAmount { get; set; }

        [Range(1, 10000000, ErrorMessage = "Please enter 1 or more, or leave it empty for unlimited.")]
        [Display(Name = "Maximum uses")]
        public int? MaxUses { get; set; }

        [DataType(DataType.Date)]
        [Display(Name = "Last day it works")]
        public DateTime? ExpiresOn { get; set; }

        public bool IsActive { get; set; } = true;
        [Display(Name = "One use per customer")]
        public bool OncePerCustomer { get; set; }

        [Display(Name = "First order only")]
        public bool FirstOrderOnly { get; set; }

        // Shown to customers in their cart
        public bool IsPublic { get; set; } = true;

        // Shown on the edit page (not typed by the admin)
        public int TimesUsed { get; set; }
        public decimal TotalDiscountGiven { get; set; }
        public List<Order> RecentOrders { get; set; } = new();
    }

    // ------------------------- SELL TO US -------------------------
    public class SellRequestFormViewModel
    {
        [Required(ErrorMessage = "Please enter your name.")]
        [StringLength(150, MinimumLength = 2)]
        [Display(Name = "Your name")]
        public string FullName { get; set; } = string.Empty;

        [Required(ErrorMessage = "Please enter your email.")]
        [EmailAddress(ErrorMessage = "That does not look like a valid email address.")]
        [StringLength(200)]
        public string Email { get; set; } = string.Empty;

        [Required(ErrorMessage = "Please enter your phone number.")]
        [StringLength(30)]
        public string Phone { get; set; } = string.Empty;

        [Required(ErrorMessage = "Please tell us what you want to sell.")]
        [StringLength(200)]
        [Display(Name = "What are you selling?")]
        public string ItemName { get; set; } = string.Empty;

        [StringLength(100)]
        public string? Brand { get; set; }

        [Required]
        [StringLength(40)]
        public string Condition { get; set; } = "Good";

        [StringLength(2000)]
        [Display(Name = "Description")]
        public string? Description { get; set; }

        [Range(0.01, 10000000, ErrorMessage = "Please enter an amount above 0, or leave it empty.")]
        [Display(Name = "Your asking price")]
        public decimal? AskingPrice { get; set; }

        public List<IFormFile>? Photos { get; set; }
    }

    public class AdminSellRequestViewModel
    {
        public SellRequest Request { get; set; } = null!;
        public decimal? OfferedPrice { get; set; }
        public string? AdminNote { get; set; }
        public string? Status { get; set; }
    }
}
