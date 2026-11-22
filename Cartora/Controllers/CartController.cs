using Cartora.Dtos;
using Cartora.Services;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using Cartora.Models;

namespace Cartora.Controllers
{
    public class CartController : Controller
    {
        private readonly CheckoutService _checkout;
        private readonly StoreSettings _store;
        private readonly UserManager<ApplicationUser> _users;

        public CartController(CheckoutService checkout, IOptions<StoreSettings> store, UserManager<ApplicationUser> users)
        {
            _checkout = checkout;
            _store = store.Value;
            _users = users;
        }

        // The cart page itself (the rows are drawn by JavaScript)
        public IActionResult Index()
        {
            return View();
        }

        // The browser sends [{id, qty, size}, ...]. We answer with real prices, stock and totals.
        [HttpPost]
        public async Task<IActionResult> Lines([FromBody] List<CartLineRequest>? request)
        {
            var priced = await _checkout.PriceAsync(request, strict: false);
            var summary = new CartSummaryDto { Messages = priced.Notes };

            foreach (var r in priced.Removed)
                summary.Removed.Add(new CartKeyDto { Id = r.Id, Size = r.Size });

            foreach (var item in priced.Items)
            {
                var p = item.Product;
                summary.Lines.Add(new CartLineDto
                {
                    Id = p.Id,
                    Slug = p.Slug,
                    Name = p.Name,
                    Brand = p.Brand,
                    Size = item.SizeName,
                    Material = p.Material,
                    Image = p.Images.OrderBy(i => i.SortOrder).Select(i => i.ImagePath).FirstOrDefault()
                            ?? "/images/placeholder.svg",
                    Price = item.UnitPrice,
                    PriceText = _store.Format(item.UnitPrice),
                    IsWholesale = item.IsWholesale,
                    Stock = item.Stock,
                    Qty = item.Qty,
                    LineTotal = item.LineTotal,
                    LineTotalText = _store.Format(item.LineTotal)
                });
            }

            summary.ItemCount = summary.Lines.Sum(l => l.Qty);
            summary.Subtotal = priced.Subtotal;
            summary.SubtotalText = _store.Format(summary.Subtotal);

            summary.Shipping = priced.Shipping;
            summary.ShippingText = summary.Shipping == 0 ? "Free" : _store.Format(summary.Shipping);

            summary.Total = summary.Subtotal + summary.Shipping;
            summary.TotalText = _store.Format(summary.Total);

            var threshold = _store.FreeShippingThreshold;
            summary.FreeShippingThreshold = threshold;
            summary.RemainingForFree = threshold > 0 ? Math.Max(0m, threshold - summary.Subtotal) : 0m;
            summary.RemainingText = _store.Format(summary.RemainingForFree);
            summary.ProgressPercent = threshold <= 0
                ? 100
                : (int)Math.Min(100m, Math.Floor(summary.Subtotal / threshold * 100m));

            return Json(summary);
        }

        // Discount codes this customer can use. Shown in the cart and at checkout.
        [HttpGet]
        public async Task<IActionResult> Offers(string? email)
        {
            string? userId = null;
            if (User.Identity?.IsAuthenticated == true)
            {
                var user = await _users.GetUserAsync(User);
                userId = user?.Id;
                email ??= user?.Email;
            }

            var offers = await _checkout.AvailableOffersAsync(userId, email);
            return Json(offers);
        }
    }
}
