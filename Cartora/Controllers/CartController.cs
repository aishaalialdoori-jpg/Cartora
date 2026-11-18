using Cartora.Data;
using Cartora.Dtos;
using Cartora.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Cartora.Controllers
{
    public class CartController : Controller
    {
        private readonly CartoraDbContext _db;
        private readonly StoreSettings _store;

        public CartController(CartoraDbContext db, IOptions<StoreSettings> store)
        {
            _db = db;
            _store = store.Value;
        }

        // The cart page itself (the rows are drawn by JavaScript)
        public IActionResult Index()
        {
            return View();
        }

        // The browser sends [{id, qty}, ...]. We answer with real prices, stock and totals.
        [HttpPost]
        public async Task<IActionResult> Lines([FromBody] List<CartLineRequest>? request)
        {
            request ??= new List<CartLineRequest>();

            // Combine duplicates and ignore nonsense; never accept more than 50 different products
            var groups = request
                .Where(r => r.Id > 0 && r.Qty > 0)
                .GroupBy(r => r.Id)
                .Take(50)
                .ToList();

            var ids = groups.Select(g => g.Key).ToList();
            var wanted = groups.ToDictionary(g => g.Key, g => g.Sum(x => x.Qty));

            var products = await _db.Products
                .AsNoTracking()
                .Include(p => p.Images)
                .Where(p => ids.Contains(p.Id))
                .ToListAsync();

            var summary = new CartSummaryDto();

            foreach (var id in ids)
            {
                var p = products.FirstOrDefault(x => x.Id == id);

                if (p == null || !p.IsActive)
                {
                    summary.RemovedIds.Add(id);
                    summary.Messages.Add("An item in your cart is no longer available and was removed.");
                    continue;
                }

                if (p.StockQuantity <= 0)
                {
                    summary.RemovedIds.Add(id);
                    summary.Messages.Add($"{p.Name} is sold out and was removed from your cart.");
                    continue;
                }

                var qty = Math.Min(wanted[id], Math.Min(p.StockQuantity, 99));
                if (qty < wanted[id])
                {
                    summary.Messages.Add($"We changed {p.Name} to {qty} because that is all we have in stock.");
                }

                var lineTotal = p.Price * qty;

                summary.Lines.Add(new CartLineDto
                {
                    Id = p.Id,
                    Slug = p.Slug,
                    Name = p.Name,
                    Brand = p.Brand,
                    Image = p.Images.OrderBy(i => i.SortOrder).Select(i => i.ImagePath).FirstOrDefault()
                            ?? "/images/placeholder.svg",
                    Price = p.Price,
                    PriceText = _store.Format(p.Price),
                    Stock = Math.Min(p.StockQuantity, 99),
                    Qty = qty,
                    LineTotal = lineTotal,
                    LineTotalText = _store.Format(lineTotal)
                });
            }

            summary.Messages = summary.Messages.Distinct().ToList();
            summary.ItemCount = summary.Lines.Sum(l => l.Qty);
            summary.Subtotal = summary.Lines.Sum(l => l.LineTotal);
            summary.SubtotalText = _store.Format(summary.Subtotal);

            // Delivery: free once the subtotal reaches the threshold
            var threshold = _store.FreeShippingThreshold;
            var freeShipping = threshold > 0 && summary.Subtotal >= threshold;
            summary.Shipping = (summary.Subtotal == 0 || freeShipping) ? 0m : _store.ShippingFee;
            summary.ShippingText = summary.Shipping == 0 ? "Free" : _store.Format(summary.Shipping);

            summary.Total = summary.Subtotal + summary.Shipping;
            summary.TotalText = _store.Format(summary.Total);

            summary.FreeShippingThreshold = threshold;
            summary.RemainingForFree = threshold > 0 ? Math.Max(0m, threshold - summary.Subtotal) : 0m;
            summary.RemainingText = _store.Format(summary.RemainingForFree);
            summary.ProgressPercent = threshold <= 0
                ? 100
                : (int)Math.Min(100m, Math.Floor(summary.Subtotal / threshold * 100m));

            return Json(summary);
        }
    }
}