using Cartora.Data;
using Cartora.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Cartora.Services
{
    // Text that the owner can edit in the admin panel (Admin > Store information).
    // If nothing was saved yet, the default below is used.
    public class SiteSettingsService
    {
        public const string OpeningHours = "OpeningHours";
        public const string VatStatement = "VatStatement";
        public const string DeliveryAreas = "DeliveryAreas";
        public const string DeliveryTime = "DeliveryTime";
        public const string ReturnDays = "ReturnDays";
        public const string NonReturnable = "NonReturnable";
        public const string DeliveryFeeRefund = "DeliveryFeeRefund";

        // key, label, help text, multi-line?
        public static readonly (string Key, string Label, string Help, bool Multiline)[] Fields =
        {
            (OpeningHours, "Opening hours", "One line per day or group of days, for example: Saturday to Thursday: 9:00 AM to 9:00 PM", true),
            (VatStatement, "VAT sentence", "Shown on the Terms page and the Shipping page. Say whether prices include VAT.", false),
            (DeliveryAreas, "Where you deliver", "Shown on the Shipping page.", true),
            (DeliveryTime, "Delivery time", "Shown on the Shipping page.", true),
            (ReturnDays, "Return period (days)", "A number, for example 14. Shown on the Returns page and on product pages.", false),
            (NonReturnable, "Items that cannot be returned", "Shown on the Returns page.", true),
            (DeliveryFeeRefund, "Delivery fee on returns", "Shown on the Returns page.", false)
        };

        private readonly CartoraDbContext _db;
        private readonly StoreSettings _store;
        private Dictionary<string, string>? _saved;

        public SiteSettingsService(CartoraDbContext db, IOptions<StoreSettings> store)
        {
            _db = db;
            _store = store.Value;
        }

        public string DefaultFor(string key) => key switch
        {
            OpeningHours => string.Join("\n", _store.OpeningHoursLines),
            VatStatement => _store.VatStatement,
            DeliveryAreas => "We deliver across the United Arab Emirates: Dubai, Sharjah, Ajman, Abu Dhabi, Ras Al Khaimah, Fujairah and Umm Al Quwain.",
            DeliveryTime => "Orders to Dubai, Sharjah and Ajman are usually delivered within 1 to 2 working days. Orders to other emirates are usually delivered within 2 to 4 working days.",
            ReturnDays => "14",
            NonReturnable => "For hygiene reasons we cannot accept returns of underwear, swimwear, pierced jewellery, opened beauty products or items made to order.",
            DeliveryFeeRefund => "The delivery fee is not refunded unless the item was faulty or incorrect.",
            _ => string.Empty
        };

        private async Task LoadAsync()
        {
            if (_saved != null) return;
            _saved = await _db.SiteSettings.AsNoTracking().ToDictionaryAsync(s => s.Key, s => s.Value);
        }

        public async Task<string> GetAsync(string key)
        {
            await LoadAsync();
            return _saved!.TryGetValue(key, out var value) && !string.IsNullOrWhiteSpace(value)
                ? value
                : DefaultFor(key);
        }

        public async Task<string[]> OpeningHoursLinesAsync()
        {
            var text = await GetAsync(OpeningHours);
            return text.Split(new[] { '\n', '\r', '|' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        }

        public async Task<int> ReturnDaysAsync()
        {
            var text = await GetAsync(ReturnDays);
            return int.TryParse(text, out var days) && days > 0 && days <= 365 ? days : 14;
        }

        public async Task SaveAsync(string key, string? value)
        {
            var text = (value ?? string.Empty).Trim();
            if (text.Length > 2000) text = text.Substring(0, 2000);

            var row = await _db.SiteSettings.FirstOrDefaultAsync(s => s.Key == key);
            if (row == null) _db.SiteSettings.Add(new SiteSetting { Key = key, Value = text });
            else row.Value = text;

            await _db.SaveChangesAsync();
            _saved = null;
        }
    }
}
