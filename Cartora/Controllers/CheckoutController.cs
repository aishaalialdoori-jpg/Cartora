using Cartora.Data;
using Cartora.Dtos;
using Cartora.Models;
using Cartora.Services;
using Cartora.ViewModels;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.RateLimiting;

namespace Cartora.Controllers
{
    public class CheckoutController : Controller
    {
        private readonly CheckoutService _checkout;
        private readonly UserManager<ApplicationUser> _users;
        private readonly CartoraDbContext _db;

        public CheckoutController(CheckoutService checkout, UserManager<ApplicationUser> users, CartoraDbContext db)
        {
            _checkout = checkout;
            _users = users;
            _db = db;
        }

        // ---------------------------------------------------------------
        // The checkout page
        // ---------------------------------------------------------------
        [HttpGet]
        public async Task<IActionResult> Index()
        {
            await _checkout.ReleaseStaleCardOrdersAsync();

            var vm = new CheckoutPageViewModel { CardEnabled = _checkout.CardEnabled };

            if (User.Identity?.IsAuthenticated == true)
            {
                var user = await _users.GetUserAsync(User);
                if (user != null)
                {
                    vm.IsLoggedIn = true;
                    vm.FullName = user.FullName;
                    vm.Email = user.Email ?? string.Empty;
                    vm.Phone = user.PhoneNumber;
                }
            }

            return View(vm);
        }

        // ---------------------------------------------------------------
        // "Apply" button next to the discount code box
        // ---------------------------------------------------------------
        [HttpPost]
        [ValidateAntiForgeryToken]
        [EnableRateLimiting("checkout")]
        public async Task<IActionResult> ApplyCode([FromBody] ApplyCodeRequest req)
        {
            var priced = await _checkout.PriceAsync(req.Lines, strict: false);
            var userEmail = req.Email;
            if (string.IsNullOrWhiteSpace(userEmail) && User.Identity?.IsAuthenticated == true)
                userEmail = (await _users.GetUserAsync(User))?.Email;
            var check = await _checkout.CheckCodeAsync(req.Code, priced.Subtotal, userEmail, _users.GetUserId(User));

            var discount = check.Valid ? check.Amount : 0m;
            var total = Math.Max(0m, priced.Subtotal - discount + priced.Shipping);

            return Json(new ApplyCodeResponse
            {
                Valid = check.Valid,
                Message = check.Message,
                Code = check.Valid ? check.Code!.Code : null,
                Discount = discount,
                DiscountText = "-" + _checkout.Money(discount),
                SubtotalText = _checkout.Money(priced.Subtotal),
                ShippingText = priced.Shipping == 0 ? "Free" : _checkout.Money(priced.Shipping),
                TotalText = _checkout.Money(total)
            });
        }

        // ---------------------------------------------------------------
        // "Place order" button
        // ---------------------------------------------------------------
        [HttpPost]
        [ValidateAntiForgeryToken]
        [EnableRateLimiting("checkout")]
        public async Task<IActionResult> PlaceOrder([FromBody] PlaceOrderRequest req)
        {
            var baseUrl = $"{Request.Scheme}://{Request.Host}";
            var result = await _checkout.PlaceOrderAsync(req, _users.GetUserId(User), baseUrl);
            return Json(result);
        }

        // ---------------------------------------------------------------
        // The shopper returns from Stripe after paying
        // ---------------------------------------------------------------
        [HttpGet]
        public async Task<IActionResult> Success(string? session_id)
        {
            if (string.IsNullOrWhiteSpace(session_id))
                return RedirectToAction(nameof(Index));

            var order = await _checkout.ConfirmStripePaymentAsync(session_id);
            if (order == null)
                return View("PaymentPending");

            return RedirectToAction(nameof(Complete), new { order = order.OrderNumber, t = order.AccessToken });
        }

        // The shopper pressed "back" on Stripe's page
        [HttpGet]
        public async Task<IActionResult> Cancel(string? order, string? t)
        {
            if (!string.IsNullOrWhiteSpace(order))
                await _checkout.CancelUnpaidCardOrderAsync(order, t);

            TempData["CheckoutMessage"] = "Your payment was cancelled and you haven't been charged. Your cart is still here.";
            return RedirectToAction(nameof(Index));
        }

        // ---------------------------------------------------------------
        // Thank-you page (cash on delivery and paid card orders)
        // ---------------------------------------------------------------
        [HttpGet]
        public async Task<IActionResult> Complete(string? order, string? t)
        {
            if (string.IsNullOrWhiteSpace(order) || string.IsNullOrWhiteSpace(t))
                return NotFound();

            var found = await _db.Orders
                .AsNoTracking()
                .Include(o => o.Items)
                .FirstOrDefaultAsync(o => o.OrderNumber == order && o.AccessToken == t);

            if (found == null) return NotFound();

            // A card order that was never actually paid is not "complete"
            if (found.PaymentMethod == PaymentMethod.Card && found.PaymentStatus != PaymentStatus.Paid)
                return View("PaymentPending");

            return View(found);
        }
    }
}