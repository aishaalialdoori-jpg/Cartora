using System.Security.Cryptography;
using System.Text;
using Cartora.Data;
using Cartora.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Cartora.Controllers
{
    public class OrdersController : Controller
    {
        private readonly CartoraDbContext _db;
        private readonly UserManager<ApplicationUser> _users;

        public OrdersController(CartoraDbContext db, UserManager<ApplicationUser> users)
        {
            _db = db;
            _users = users;
        }

        // ---------------------------------------------------------------
        // /Orders : my order history (logged in)
        // ---------------------------------------------------------------
        [Authorize]
        public async Task<IActionResult> Index()
        {
            var userId = _users.GetUserId(User);

            var orders = await _db.Orders
                .AsNoTracking()
                .Include(o => o.Items)
                .Where(o => o.ApplicationUserId == userId)
                .OrderByDescending(o => o.CreatedAt)
                .Take(50)
                .ToListAsync();

            return View(orders);
        }

        // ---------------------------------------------------------------
        // /Orders/Details/CAR-20261114-K7X2M : one order (owner or admin)
        // ---------------------------------------------------------------
        [Authorize]
        public async Task<IActionResult> Details(string id)
        {
            var order = await LoadAsync(id);
            if (order == null || !CanSee(order, null)) return NotFound();

            return View(order);
        }

        // ---------------------------------------------------------------
        // /Orders/Receipt/CAR-20261114-K7X2M?t=... : printable receipt
        // Works for guests with the secret link, and for the owner or an admin.
        // ---------------------------------------------------------------
        [AllowAnonymous]
        public async Task<IActionResult> Receipt(string id, string? t, bool print = false)
        {
            var order = await LoadAsync(id);
            if (order == null || !CanSee(order, t)) return NotFound();

            ViewBag.AutoPrint = print;

            // Keep receipts out of search engines and out of the browser's shared cache
            Response.Headers["X-Robots-Tag"] = "noindex, nofollow";
            Response.Headers["Cache-Control"] = "private, no-store";

            return View(order);
        }

        // ---------------------------------------------------------------
        // helpers
        // ---------------------------------------------------------------
        private Task<Order?> LoadAsync(string? number)
        {
            if (string.IsNullOrWhiteSpace(number)) return Task.FromResult<Order?>(null);

            return _db.Orders
                .AsNoTracking()
                .Include(o => o.Items)
                .FirstOrDefaultAsync(o => o.OrderNumber == number);
        }

        private bool CanSee(Order order, string? token)
        {
            if (User.IsInRole("Admin")) return true;

            var userId = _users.GetUserId(User);
            if (userId != null && order.ApplicationUserId == userId) return true;

            if (string.IsNullOrEmpty(token) || string.IsNullOrEmpty(order.AccessToken)) return false;

            // Compares in constant time so the secret can't be guessed by timing
            return CryptographicOperations.FixedTimeEquals(
                Encoding.UTF8.GetBytes(token),
                Encoding.UTF8.GetBytes(order.AccessToken));
        }
    }
}