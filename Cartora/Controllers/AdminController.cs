using Cartora.Data;
using Cartora.Models;
using Cartora.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Cartora.Controllers
{
    // Only users in the "Admin" role can open anything in this controller.
    [Authorize(Roles = "Admin")]
    public class AdminController : Controller
    {
        private readonly CartoraDbContext _db;

        public AdminController(CartoraDbContext db)
        {
            _db = db;
        }

        public async Task<IActionResult> Index()
        {
            // "Sales" counts every order that is not cancelled (cash on delivery orders included).
            // Days are in UTC.
            var today = DateTime.UtcNow.Date;
            var from30 = today.AddDays(-29);
            var from7 = today.AddDays(-6);

            var live = _db.Orders.AsNoTracking().Where(o => o.Status != OrderStatus.Cancelled);

            var vm = new AdminDashboardViewModel
            {
                SalesToday = await live.Where(o => o.CreatedAt >= today).SumAsync(o => (decimal?)o.Total) ?? 0m,
                OrdersToday = await live.CountAsync(o => o.CreatedAt >= today),
                Sales30 = await live.Where(o => o.CreatedAt >= from30).SumAsync(o => (decimal?)o.Total) ?? 0m,
                Orders30 = await live.CountAsync(o => o.CreatedAt >= from30),

                // Needs your attention: new cash on delivery orders, and card orders that were paid
                ToProcess = await _db.Orders.CountAsync(o =>
                    (o.Status == OrderStatus.Pending && o.PaymentMethod == PaymentMethod.CashOnDelivery) ||
                    o.Status == OrderStatus.Confirmed),

                Customers = await _db.Users.CountAsync(u => u.AccountType != "Admin"),
                ActiveProducts = await _db.Products.CountAsync(p => p.IsActive)
            };

            // Last 7 days, one bar per day (days with no sales show a tiny bar)
            var raw = await live
                .Where(o => o.CreatedAt >= from7)
                .Select(o => new { o.CreatedAt, o.Total })
                .ToListAsync();

            vm.Last7 = Enumerable.Range(0, 7).Select(i =>
            {
                var day = from7.AddDays(i);
                var rows = raw.Where(r => r.CreatedAt.Date == day).ToList();
                return new DayTotal { Day = day, Total = rows.Sum(r => r.Total), Orders = rows.Count };
            }).ToList();

            vm.LowStock = await _db.Products
                .AsNoTracking()
                .Where(p => p.IsActive && p.StockQuantity <= 5)
                .OrderBy(p => p.StockQuantity)
                .Take(8)
                .ToListAsync();

            vm.RecentOrders = await _db.Orders
                .AsNoTracking()
                .OrderByDescending(o => o.CreatedAt)
                .Take(8)
                .ToListAsync();

            vm.TopProducts = await _db.OrderItems
                .AsNoTracking()
                .Where(i => i.Order!.Status != OrderStatus.Cancelled && i.Order.CreatedAt >= from30)
                .GroupBy(i => i.ProductName)
                .Select(g => new TopProduct
                {
                    Name = g.Key,
                    Qty = g.Sum(x => x.Quantity),
                    Revenue = g.Sum(x => x.UnitPrice * x.Quantity)
                })
                .OrderByDescending(t => t.Qty)
                .Take(5)
                .ToListAsync();

            return View(vm);
        }
    }
}