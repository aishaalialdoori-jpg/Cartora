using System.ComponentModel.DataAnnotations;
using Cartora.Models;

namespace Cartora.ViewModels
{
    public class CategoryRow
    {
        public Category Category { get; set; } = null!;
        public int ProductCount { get; set; }
    }

    public class CategoryFormViewModel
    {
        public int Id { get; set; }

        [Required(ErrorMessage = "Please enter a name.")]
        [StringLength(100)]
        public string Name { get; set; } = string.Empty;

        [StringLength(120)]
        [RegularExpression("^[a-z0-9]+(?:-[a-z0-9]+)*$", ErrorMessage = "Use only lowercase letters, numbers and dashes.")]
        public string? Slug { get; set; }

        [Range(0, 1000, ErrorMessage = "Use a number between 0 and 1000.")]
        [Display(Name = "Display order")]
        public int DisplayOrder { get; set; }

        public bool IsActive { get; set; } = true;

        // The current picture (not typed by the admin)
        public string? ImagePath { get; set; }

        // What the admin chooses
        public IFormFile? NewImage { get; set; }
        public bool RemoveImage { get; set; }
    }
}