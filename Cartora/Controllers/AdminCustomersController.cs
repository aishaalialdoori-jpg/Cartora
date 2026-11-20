using Cartora.Data;
using Cartora.Models;
using Cartora.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Cartora.Controllers
{
    [Authorize(Roles = "Admin")]
    [Route("Admin/Customers")]
    public class AdminCustomersController : Controller
    {
        private const int PageSize = 20;

        private readonly CartoraDbContext _db;
        private readonly UserManager<ApplicationUser> _users;

        public AdminCustomersController(CartoraDbContext db, UserManager<ApplicationUser> users)
        {
            _db = db;
            _users = users;
        }

        // ---------------------------------------------------------------
        // LIST
        // ---------------------------------------------------------------
        [HttpGet("")]
        public async Task<IActionResult> Index(string? q, int page = 1)
        {
            var query = _db.Users.AsNoTracking().Where(u => u.AccountType != "Admin");

            if (!string.IsNullOrWhiteSpace(q))
            {
                var term = q.Trim();
                query = query.Where(u => u.FullName.Contains(term)
                    || (u.Email != null && u.Email.Contains(term))
                    || (u.PhoneNumber != null && u.PhoneNumber.Contains(term)));
            }

            var total = await query.CountAsync();
            var pages = Math.Max(1, (int)Math.Ceiling(total / (double)PageSize));
            page = Math.Min(Math.Max(1, page), pages);

            var users = await query
                .OrderByDescending(u => u.CreatedAt)
                .Skip((page - 1) * PageSize)
                .Take(PageSize)
                .ToListAsync();

            // Orders and spending for just the customers on this page
            var ids = users.Select(u => u.Id).ToList();
            var stats = await _db.Orders
                .AsNoTracking()
                .Where(o => o.ApplicationUserId != null && ids.Contains(o.ApplicationUserId) && o.Status != OrderStatus.Cancelled)
                .GroupBy(o => o.ApplicationUserId!)
                .Select(g => new { Id = g.Key, Count = g.Count(), Total = g.Sum(x => x.Total) })
                .ToListAsync();

            var rows = users.Select(u =>
            {
                var st = stats.FirstOrDefault(x => x.Id == u.Id);
                return new CustomerRow
                {
                    User = u,
                    OrderCount = st?.Count ?? 0,
                    Spent = st?.Total ?? 0m,
                    Locked = u.LockoutEnd.HasValue && u.LockoutEnd.Value > DateTimeOffset.UtcNow
                };
            }).ToList();

            return View(new AdminCustomerListViewModel
            {
                Customers = rows,
                Q = q,
                Page = page,
                TotalPages = pages,
                TotalCount = total
            });
        }

        // ---------------------------------------------------------------
        // ONE CUSTOMER
        // ---------------------------------------------------------------
        [HttpGet("Details/{id}")]
        public async Task<IActionResult> Details(string id)
        {
            var user = await _users.FindByIdAsync(id);
            if (user == null || user.AccountType == "Admin") return NotFound();

            var orders = await _db.Orders
                .AsNoTracking()
                .Include(o => o.Items)
                .Where(o => o.ApplicationUserId == id)
                .OrderByDescending(o => o.CreatedAt)
                .ToListAsync();

            return View(new AdminCustomerDetailsViewModel
            {
                User = user,
                Orders = orders,
                Spent = orders.Where(o => o.Status != OrderStatus.Cancelled).Sum(o => o.Total),
                Locked = user.LockoutEnd.HasValue && user.LockoutEnd.Value > DateTimeOffset.UtcNow
            });
        }

        // ---------------------------------------------------------------
        // LOCK / UNLOCK
        // ---------------------------------------------------------------
        [HttpPost("Lock/{id}")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Lock(string id)
        {
            var user = await _users.FindByIdAsync(id);
            if (user == null || user.AccountType == "Admin" || await _users.IsInRoleAsync(user, "Admin"))
                return NotFound();

            await _users.SetLockoutEnabledAsync(user, true);
            await _users.SetLockoutEndDateAsync(user, DateTimeOffset.UtcNow.AddYears(100));
            await _users.UpdateSecurityStampAsync(user);   // signs them out of existing logins soon

            TempData["Flash"] = $"{user.FullName}'s account is locked. They can't log in until you unlock it.";
            return RedirectToAction(nameof(Details), new { id });
        }

        [HttpPost("Unlock/{id}")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Unlock(string id)
        {
            var user = await _users.FindByIdAsync(id);
            if (user == null || user.AccountType == "Admin") return NotFound();

            await _users.SetLockoutEndDateAsync(user, null);
            await _users.ResetAccessFailedCountAsync(user);

            TempData["Flash"] = $"{user.FullName}'s account is unlocked.";
            return RedirectToAction(nameof(Details), new { id });
        }
    }
}