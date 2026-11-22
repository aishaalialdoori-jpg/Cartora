using System.ComponentModel.DataAnnotations;

namespace Cartora.Models
{
    // Text the owner can change in the admin panel (opening hours, VAT sentence, delivery areas ...)
    public class SiteSetting
    {
        [Key]
        [MaxLength(60)]
        public string Key { get; set; } = string.Empty;

        [MaxLength(2000)]
        public string Value { get; set; } = string.Empty;
    }
}
