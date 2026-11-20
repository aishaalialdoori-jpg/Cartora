using Cartora.Models;

namespace Cartora.Services
{
    public static class DiscountDisplay
    {
        // Returns the label and the pill color for a code
        public static (string Label, string Css) State(DiscountCode d)
        {
            if (!d.IsActive) return ("Off", "off");
            if (d.ExpiresAt.HasValue && d.ExpiresAt.Value <= DateTime.UtcNow) return ("Expired", "out");
            if (d.MaxUses.HasValue && d.TimesUsed >= d.MaxUses.Value) return ("Used up", "low");
            return ("Active", "ok");
        }

        public static string Describe(DiscountCode d, StoreSettings store)
        {
            return d.DiscountType == DiscountType.Percentage
                ? d.Value.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture) + "% off"
                : store.Format(d.Value) + " off";
        }
    }
}