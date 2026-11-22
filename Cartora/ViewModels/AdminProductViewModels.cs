using System.ComponentModel.DataAnnotations;
using Cartora.Models;

namespace Cartora.ViewModels
{
    public class AdminProductListViewModel
    {
        public List<Product> Products { get; set; } = new();
        public List<Category> Categories { get; set; } = new();
        public string? Q { get; set; }
        public int? Category { get; set; }
        public string? Status { get; set; }
        public int Page { get; set; } = 1;
        public int TotalPages { get; set; } = 1;
        public int TotalCount { get; set; }
    }

    public class ExistingImage
    {
        public int Id { get; set; }
        public string Path { get; set; } = string.Empty;
        public string? Alt { get; set; }
    }

    // One size row on the product form, e.g. M with 12 in stock
    public class SizeRow
    {
        [StringLength(20)]
        public string? Name { get; set; }

        [Range(0, 100000, ErrorMessage = "Stock must be 0 or more.")]
        public int StockQuantity { get; set; }

        public bool IsAvailable { get; set; } = true;
    }

    public class ProductFormViewModel
    {
        public int Id { get; set; }

        [Required(ErrorMessage = "Please enter a product name.")]
        [StringLength(200)]
        public string Name { get; set; } = string.Empty;

        [StringLength(220)]
        [RegularExpression("^[a-z0-9]+(?:-[a-z0-9]+)*$", ErrorMessage = "Use only lowercase letters, numbers and dashes.")]
        public string? Slug { get; set; }

        [StringLength(3000)]
        public string? Description { get; set; }

        [StringLength(60)]
        public string? Sku { get; set; }

        [StringLength(100)]
        public string? Brand { get; set; }

        [StringLength(100)]
        [Display(Name = "Material")]
        public string? Material { get; set; }

        [Range(0.01, 1000000, ErrorMessage = "Please enter a price above 0.")]
        public decimal Price { get; set; }

        [Range(0.01, 1000000, ErrorMessage = "Please enter an amount above 0, or leave it empty.")]
        [Display(Name = "Old price")]
        public decimal? OldPrice { get; set; }

        [Range(0, 100000, ErrorMessage = "Stock must be 0 or more.")]
        [Display(Name = "Stock")]
        public int StockQuantity { get; set; }

        // Wholesale price for approved business buyers (admin only)
        [Range(0.01, 1000000, ErrorMessage = "Please enter an amount above 0, or leave it empty.")]
        [Display(Name = "Wholesale price")]
        public decimal? WholesalePrice { get; set; }

        [Range(1, 100000, ErrorMessage = "Please enter 1 or more.")]
        [Display(Name = "Wholesale minimum quantity")]
        public int WholesaleMinQty { get; set; } = 1;

        // True when the product is sold in sizes. Then the stock comes from the size rows.
        public bool HasSizes { get; set; }
        public List<SizeRow> Sizes { get; set; } = new();

        public bool IsActive { get; set; } = true;
        public bool IsFeatured { get; set; }

        // Only filled when an admin looks at a seller's product
        public string? SellerName { get; set; }
        public bool IsApproved { get; set; } = true;

        [Range(1, int.MaxValue, ErrorMessage = "Please choose a category.")]
        [Display(Name = "Category")]
        public int CategoryId { get; set; }

        // ---- photos ----
        // Shown on the page (not typed by the admin)
        public List<ExistingImage> ExistingImages { get; set; } = new();
        public List<Category> Categories { get; set; } = new();

        // Sent by the form: the existing photo numbers in the order the admin arranged them,
        // the ones ticked for deletion, and any new files
        public List<int> ImageIds { get; set; } = new();
        public List<int> DeleteImageIds { get; set; } = new();
        public List<IFormFile>? NewImages { get; set; }
    }
}