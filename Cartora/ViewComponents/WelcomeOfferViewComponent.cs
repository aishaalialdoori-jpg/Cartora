using System.Globalization;
using System.Security.Claims;
using Cartora.Data;
using Cartora.Models;
using Cartora.ViewModels;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Cartora.ViewComponents
{
    public class WelcomeOfferViewComponent : ViewComponent
    {
        private readonly CartoraDbContext _db;
        private readonly StoreSettings _store;

        public WelcomeOfferViewComponent(CartoraDbContext db, IOptions<StoreSettings> store)
        {
            _db = db;
            _store = store.Value;
        }

        public async Task<IViewComponentResult> InvokeAsync()
        {
            // A logged-in customer who already placed an order doesn't need a "first order" offer
            var userId = UserClaimsPrincipal?.FindFirstValue(ClaimTypes.NameIdentifier);
            if (userId != null && await _db.Orders.AnyAsync(o => o.ApplicationUserId == userId))
            {
                return Content(string.Empty);
            }

            var now = DateTime.UtcNow;

            // The newest active first-order code that hasn't expired or run out of uses
            var code = await _db.DiscountCodes
                .AsNoTracking()
                .Where(d => d.FirstOrderOnly && d.IsPublic
                         && d.IsActive
                         && (d.ExpiresAt == null || d.ExpiresAt > now)
                         && (d.MaxUses == null || d.TimesUsed < d.MaxUses))
                .OrderByDescending(d => d.CreatedAt)
                .FirstOrDefaultAsync();

            if (code == null)
            {
                return Content(string.Empty);   // draws nothing at all
            }

            var discountText = code.DiscountType == DiscountType.Percentage
                ? $"{code.Value.ToString("0.##", CultureInfo.InvariantCulture)}% off"
                : $"{_store.Format(code.Value)} off";

            var vm = new WelcomeOfferViewModel
            {
                Code = code.Code,
                DiscountText = discountText,
                MinimumText = code.MinimumOrderAmount.HasValue && code.MinimumOrderAmount.Value > 0
                    ? _store.Format(code.MinimumOrderAmount.Value)
                    : null
            };

            return View(vm);
        }
    }
}