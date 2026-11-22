using Cartora.Data;
using Cartora.Models;
using Cartora.Services;
using Cartora.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Cartora.Controllers
{
    // Admin side of "sell to us": review requests, make an offer, answer the customer
    [Authorize(Roles = "Admin")]
    [Route("Admin/SellRequests")]
    public class AdminSellRequestsController : Controller
    {
        private readonly CartoraDbContext _db;
        private readonly EmailService _email;
        private readonly Microsoft.Extensions.Options.IOptions<StoreSettings> _store;

        public AdminSellRequestsController(CartoraDbContext db, EmailService email,
                                           Microsoft.Extensions.Options.IOptions<StoreSettings> store)
        {
            _db = db;
            _email = email;
            _store = store;
        }

        [HttpGet("")]
        public async Task<IActionResult> Index(string? status)
        {
            var query = _db.SellRequests.AsNoTracking().AsQueryable();
            if (Enum.TryParse<SellRequestStatus>(status, true, out var st) && Enum.IsDefined(st))
                query = query.Where(r => r.Status == st);

            ViewData["Status"] = status;
            return View(await query.OrderByDescending(r => r.CreatedAt).Take(200).ToListAsync());
        }

        [HttpGet("Details/{id:int}")]
        public async Task<IActionResult> Details(int id)
        {
            var r = await _db.SellRequests.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id);
            if (r == null) return NotFound();

            return View(new AdminSellRequestViewModel
            {
                Request = r,
                OfferedPrice = r.OfferedPrice,
                AdminNote = r.AdminNote,
                Status = r.Status.ToString()
            });
        }

        [HttpPost("Details/{id:int}")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Save(int id, decimal? offeredPrice, string? adminNote, string? status, bool emailCustomer = false)
        {
            var r = await _db.SellRequests.FirstOrDefaultAsync(x => x.Id == id);
            if (r == null) return NotFound();

            if (!Enum.TryParse<SellRequestStatus>(status, true, out var next) || !Enum.IsDefined(next))
            {
                TempData["FlashError"] = "Please choose a status from the list.";
                return RedirectToAction(nameof(Details), new { id });
            }
            if (offeredPrice is <= 0)
            {
                TempData["FlashError"] = "The offer must be more than 0, or leave it empty.";
                return RedirectToAction(nameof(Details), new { id });
            }

            r.OfferedPrice = offeredPrice;
            r.AdminNote = string.IsNullOrWhiteSpace(adminNote) ? null : adminNote.Trim();
            if (r.AdminNote != null && r.AdminNote.Length > 1000) r.AdminNote = r.AdminNote.Substring(0, 1000);
            r.Status = next;
            await _db.SaveChangesAsync();

            if (emailCustomer)
            {
                var offerLine = r.OfferedPrice.HasValue ? $"Our offer: {_store.Value.Format(r.OfferedPrice.Value)}.\n" : "";
                var noteLine = string.IsNullOrWhiteSpace(r.AdminNote) ? "" : r.AdminNote + "\n";
                _email.QueueMessage(r.Email, r.FullName, $"About your item: {r.ItemName}",
                    next switch
                    {
                        SellRequestStatus.Offered => "We have an offer for your item",
                        SellRequestStatus.Accepted => "Your item was accepted",
                        SellRequestStatus.Declined => "About your item",
                        _ => "An update on your item"
                    },
                    $"Hi {r.FullName.Split(' ')[0]},\n{offerLine}{noteLine}Reply to this email or call us if you have questions.");
            }

            TempData["Flash"] = "Saved." + (emailCustomer && _email.Enabled ? " The customer was emailed." : "");
            return RedirectToAction(nameof(Details), new { id });
        }
    }
}
