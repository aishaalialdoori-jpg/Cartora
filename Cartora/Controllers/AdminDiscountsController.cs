using System.Text.RegularExpressions;
using Cartora.Data;
using Cartora.Models;
using Cartora.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Cartora.Controllers
{
    [Authorize(Roles = "Admin")]
    [Route("Admin/Discounts")]
    public class AdminDiscountsController : Controller
    {
        private readonly CartoraDbContext _db;

        public AdminDiscountsController(CartoraDbContext db)
        {
            _db = db;
        }

        // ---------------------------------------------------------------
        // LIST
        // ---------------------------------------------------------------
        [HttpGet("")]
        public async Task<IActionResult> Index()
        {
            var codes = await _db.DiscountCodes
                .AsNoTracking()
                .OrderByDescending(d => d.IsWelcomeCode)
                .ThenByDescending(d => d.CreatedAt)
                .ToListAsync();

            return View(codes);
        }

        // ---------------------------------------------------------------
        // CREATE
        // ---------------------------------------------------------------
        [HttpGet("Create")]
        public IActionResult Create()
        {
            return View("Form", new DiscountFormViewModel { Value = 10 });
        }

        [HttpPost("Create")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(DiscountFormViewModel vm)
        {
            var code = NormalizeCode(vm.Code);
            await ValidateAsync(vm, code, null);
            if (!ModelState.IsValid) return View("Form", vm);

            var entity = new DiscountCode { CreatedAt = DateTime.UtcNow };
            Apply(entity, vm, code);

            if (vm.IsWelcomeCode) await ClearOtherWelcomeCodesAsync(null);

            _db.DiscountCodes.Add(entity);
            await _db.SaveChangesAsync();

            TempData["Flash"] = $"Code {entity.Code} was created. Shoppers can use it at checkout right now.";
            return RedirectToAction(nameof(Index));
        }

        // ---------------------------------------------------------------
        // EDIT
        // ---------------------------------------------------------------
        [HttpGet("Edit/{id:int}")]
        public async Task<IActionResult> Edit(int id)
        {
            var d = await _db.DiscountCodes.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id);
            if (d == null) return NotFound();

            return View("Form", await ToFormAsync(d));
        }

        [HttpPost("Edit/{id:int}")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(int id, DiscountFormViewModel vm)
        {
            var entity = await _db.DiscountCodes.FirstOrDefaultAsync(x => x.Id == id);
            if (entity == null) return NotFound();

            var code = NormalizeCode(vm.Code);
            await ValidateAsync(vm, code, id);
            if (!ModelState.IsValid)
            {
                vm.Id = id;
                var fresh = await ToFormAsync(entity);
                vm.TimesUsed = fresh.TimesUsed;
                vm.TotalDiscountGiven = fresh.TotalDiscountGiven;
                vm.RecentOrders = fresh.RecentOrders;
                return View("Form", vm);
            }

            var oldCode = entity.Code;
            Apply(entity, vm, code);

            if (vm.IsWelcomeCode) await ClearOtherWelcomeCodesAsync(id);

            // Orders remember the code text, so keep their history pointing at the new name
            if (!string.Equals(oldCode, code, StringComparison.Ordinal))
            {
                await _db.Orders
                    .Where(o => o.DiscountCodeUsed == oldCode)
                    .ExecuteUpdateAsync(s => s.SetProperty(o => o.DiscountCodeUsed, code));
            }

            await _db.SaveChangesAsync();

            TempData["Flash"] = $"Code {entity.Code} was saved.";
            return RedirectToAction(nameof(Index));
        }

        // ---------------------------------------------------------------
        // SWITCH ON / OFF
        // ---------------------------------------------------------------
        [HttpPost("Toggle/{id:int}")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Toggle(int id)
        {
            var d = await _db.DiscountCodes.FirstOrDefaultAsync(x => x.Id == id);
            if (d == null) return NotFound();

            d.IsActive = !d.IsActive;
            await _db.SaveChangesAsync();

            TempData["Flash"] = d.IsActive ? $"Code {d.Code} is switched on." : $"Code {d.Code} is switched off.";
            return RedirectToAction(nameof(Index));
        }

        // ---------------------------------------------------------------
        // CHOOSE THE WELCOME CODE (first-visit pop-up and top bar)
        // ---------------------------------------------------------------
        [HttpPost("Welcome/{id:int}")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Welcome(int id)
        {
            var d = await _db.DiscountCodes.FirstOrDefaultAsync(x => x.Id == id);
            if (d == null) return NotFound();

            await ClearOtherWelcomeCodesAsync(id);
            d.IsWelcomeCode = true;
            d.IsActive = true;
            await _db.SaveChangesAsync();

            TempData["Flash"] = $"{d.Code} is now the welcome code shown in the first-visit pop-up and the top bar.";
            return RedirectToAction(nameof(Index));
        }

        [HttpPost("NoWelcome/{id:int}")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> NoWelcome(int id)
        {
            var d = await _db.DiscountCodes.FirstOrDefaultAsync(x => x.Id == id);
            if (d == null) return NotFound();

            d.IsWelcomeCode = false;
            await _db.SaveChangesAsync();

            TempData["Flash"] = $"{d.Code} is no longer the welcome code. The pop-up and top bar are hidden until you choose another one.";
            return RedirectToAction(nameof(Index));
        }

        // ---------------------------------------------------------------
        // DELETE
        // ---------------------------------------------------------------
        [HttpPost("Delete/{id:int}")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Delete(int id)
        {
            var d = await _db.DiscountCodes.FirstOrDefaultAsync(x => x.Id == id);
            if (d == null) return NotFound();

            _db.DiscountCodes.Remove(d);
            await _db.SaveChangesAsync();

            TempData["Flash"] = $"Code {d.Code} was deleted. Past orders keep showing the code they used.";
            return RedirectToAction(nameof(Index));
        }

        // ===============================================================
        // helpers
        // ===============================================================
        private static string NormalizeCode(string? raw) => (raw ?? string.Empty).Trim().ToUpperInvariant();

        private async Task ValidateAsync(DiscountFormViewModel vm, string code, int? ignoreId)
        {
            if (!Regex.IsMatch(code, "^[A-Z0-9_-]{3,40}$"))
                ModelState.AddModelError(nameof(vm.Code), "Use 3 to 40 letters, numbers, dashes or underscores (no spaces).");
            else if (await _db.DiscountCodes.AnyAsync(d => d.Code == code && d.Id != ignoreId))
                ModelState.AddModelError(nameof(vm.Code), "Another code already uses this name.");

            if (vm.DiscountType == DiscountType.Percentage && vm.Value > 100)
                ModelState.AddModelError(nameof(vm.Value), "A percentage can't be more than 100.");

            if (vm.ExpiresOn.HasValue && vm.ExpiresOn.Value.Date < DateTime.UtcNow.Date && (ignoreId == null))
                ModelState.AddModelError(nameof(vm.ExpiresOn), "Please choose today or a day in the future.");
        }

        private static void Apply(DiscountCode d, DiscountFormViewModel vm, string code)
        {
            d.Code = code;
            d.Description = string.IsNullOrWhiteSpace(vm.Description) ? null : vm.Description.Trim();
            d.DiscountType = vm.DiscountType;
            d.Value = vm.Value;
            d.MinimumOrderAmount = vm.MinimumOrderAmount;
            d.MaxUses = vm.MaxUses;
            // The code works until the end of the chosen day (UTC)
            d.ExpiresAt = vm.ExpiresOn.HasValue ? vm.ExpiresOn.Value.Date.AddDays(1).AddSeconds(-1) : null;
            d.IsActive = vm.IsActive;
            d.IsWelcomeCode = vm.IsWelcomeCode;
        }

        // Only one code at a time is "the welcome code"
        private async Task ClearOtherWelcomeCodesAsync(int? keepId)
        {
            var others = await _db.DiscountCodes
                .Where(d => d.IsWelcomeCode && d.Id != keepId)
                .ToListAsync();
            foreach (var o in others) o.IsWelcomeCode = false;
        }

        private async Task<DiscountFormViewModel> ToFormAsync(DiscountCode d)
        {
            var orders = _db.Orders.AsNoTracking()
                .Where(o => o.DiscountCodeUsed == d.Code && o.Status != OrderStatus.Cancelled);

            return new DiscountFormViewModel
            {
                Id = d.Id,
                Code = d.Code,
                Description = d.Description,
                DiscountType = d.DiscountType,
                Value = d.Value,
                MinimumOrderAmount = d.MinimumOrderAmount,
                MaxUses = d.MaxUses,
                ExpiresOn = d.ExpiresAt?.Date,
                IsActive = d.IsActive,
                IsWelcomeCode = d.IsWelcomeCode,
                TimesUsed = d.TimesUsed,
                TotalDiscountGiven = await orders.SumAsync(o => (decimal?)o.DiscountAmount) ?? 0m,
                RecentOrders = await orders.OrderByDescending(o => o.CreatedAt).Take(8).ToListAsync()
            };
        }
    }
}