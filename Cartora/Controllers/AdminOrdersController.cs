using Cartora.Data;
using Cartora.Models;
using Cartora.Services;
using Cartora.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Stripe.Checkout;

namespace Cartora.Controllers
{
    [Authorize(Roles = "Admin")]
    [Route("Admin/Orders")]
    public class AdminOrdersController : Controller
    {
        private const int PageSize = 20;

        private readonly CartoraDbContext _db;
        private readonly EmailService _email;
        private readonly IConfiguration _config;
        private readonly ILogger<AdminOrdersController> _log;

        public AdminOrdersController(CartoraDbContext db, EmailService email,
                                     IConfiguration config, ILogger<AdminOrdersController> log)
        {
            _db = db;
            _email = email;
            _config = config;
            _log = log;
        }

        // ---------------------------------------------------------------
        // LIST
        // ---------------------------------------------------------------
        [HttpGet("")]
        public async Task<IActionResult> Index(string? q, string? status, string? payment, int page = 1)
        {
            var query = _db.Orders.AsNoTracking().Include(o => o.Items).AsQueryable();

            if (!string.IsNullOrWhiteSpace(q))
            {
                var term = q.Trim();
                query = query.Where(o => o.OrderNumber.Contains(term)
                    || o.CustomerName.Contains(term)
                    || o.Email.Contains(term)
                    || o.Phone.Contains(term));
            }

            if (Enum.TryParse<OrderStatus>(status, true, out var st) && Enum.IsDefined(st))
                query = query.Where(o => o.Status == st);

            query = payment switch
            {
                "cod" => query.Where(o => o.PaymentMethod == PaymentMethod.CashOnDelivery),
                "card" => query.Where(o => o.PaymentMethod == PaymentMethod.Card),
                "unpaid" => query.Where(o => o.PaymentStatus == PaymentStatus.Pending && o.Status != OrderStatus.Cancelled),
                "paid" => query.Where(o => o.PaymentStatus == PaymentStatus.Paid),
                _ => query
            };

            var total = await query.CountAsync();
            var pages = Math.Max(1, (int)Math.Ceiling(total / (double)PageSize));
            page = Math.Min(Math.Max(1, page), pages);

            var orders = await query
                .OrderByDescending(o => o.CreatedAt)
                .Skip((page - 1) * PageSize)
                .Take(PageSize)
                .ToListAsync();

            var counts = await _db.Orders
                .GroupBy(o => o.Status)
                .Select(g => new { Status = g.Key, N = g.Count() })
                .ToDictionaryAsync(x => x.Status, x => x.N);

            return View(new AdminOrderListViewModel
            {
                Orders = orders,
                Counts = counts,
                Q = q,
                Status = status,
                Payment = payment,
                Page = page,
                TotalPages = pages,
                TotalCount = total
            });
        }

        // ---------------------------------------------------------------
        // ONE ORDER
        // ---------------------------------------------------------------
        [HttpGet("Details/{number}")]
        public async Task<IActionResult> Details(string number)
        {
            var order = await _db.Orders.AsNoTracking()
                .Include(o => o.Items)
                .FirstOrDefaultAsync(o => o.OrderNumber == number);
            if (order == null) return NotFound();

            return View(order);
        }

        // ---------------------------------------------------------------
        // CHANGE STATUS (Placed, Confirmed, Shipped, Delivered)
        // ---------------------------------------------------------------
        [HttpPost("Status/{number}")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> UpdateStatus(string number, string? status)
        {
            var order = await LoadAsync(number);
            if (order == null) return NotFound();

            if (!Enum.TryParse<OrderStatus>(status, true, out var next) || !Enum.IsDefined(next) || next == OrderStatus.Cancelled)
            {
                TempData["FlashError"] = "Please choose a status from the list. To cancel an order, use the Cancel button.";
                return Back(number);
            }
            if (order.Status == OrderStatus.Cancelled)
            {
                TempData["FlashError"] = "A cancelled order can't change status.";
                return Back(number);
            }
            if (next == order.Status)
            {
                TempData["Flash"] = "The order already has that status.";
                return Back(number);
            }
            if (order.PaymentMethod == PaymentMethod.Card && order.PaymentStatus != PaymentStatus.Paid && next != OrderStatus.Pending)
            {
                TempData["FlashError"] = "This card order hasn't been paid yet. Wait for the payment before confirming or shipping it.";
                return Back(number);
            }

            order.Status = next;

            // Cash is collected when the courier delivers
            var cashCollected = false;
            if (next == OrderStatus.Delivered
                && order.PaymentMethod == PaymentMethod.CashOnDelivery
                && order.PaymentStatus == PaymentStatus.Pending)
            {
                order.PaymentStatus = PaymentStatus.Paid;
                cashCollected = true;
            }

            await _db.SaveChangesAsync();

            if (next == OrderStatus.Shipped || next == OrderStatus.Delivered)
                _email.QueueStatusUpdate(order);

            TempData["Flash"] = $"Order {order.OrderNumber} is now \"{OrderDisplay.StatusLabel(next)}\"."
                + (cashCollected ? " Cash payment marked as received." : "")
                + (_email.Enabled && (next == OrderStatus.Shipped || next == OrderStatus.Delivered) ? " The customer was emailed." : "");
            return Back(number);
        }

        // ---------------------------------------------------------------
        // CASH RECEIVED (cash on delivery)
        // ---------------------------------------------------------------
        [HttpPost("CashReceived/{number}")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CashReceived(string number)
        {
            var order = await LoadAsync(number);
            if (order == null) return NotFound();

            if (order.PaymentMethod != PaymentMethod.CashOnDelivery
                || order.PaymentStatus != PaymentStatus.Pending
                || order.Status == OrderStatus.Cancelled)
            {
                TempData["FlashError"] = "Nothing to mark here.";
                return Back(number);
            }

            order.PaymentStatus = PaymentStatus.Paid;
            await _db.SaveChangesAsync();

            TempData["Flash"] = "Cash payment marked as received.";
            return Back(number);
        }

        // ---------------------------------------------------------------
        // CARD REFUND DONE (you refunded it in the Stripe dashboard)
        // ---------------------------------------------------------------
        [HttpPost("Refunded/{number}")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Refunded(string number)
        {
            var order = await LoadAsync(number);
            if (order == null) return NotFound();

            if (order.PaymentMethod != PaymentMethod.Card || order.PaymentStatus != PaymentStatus.Paid)
            {
                TempData["FlashError"] = "Only paid card orders can be marked as refunded.";
                return Back(number);
            }

            order.PaymentStatus = PaymentStatus.Refunded;
            await _db.SaveChangesAsync();

            TempData["Flash"] = "Marked as refunded.";
            return Back(number);
        }

        // ---------------------------------------------------------------
        // CANCEL (stock goes back, discount code use goes back)
        // ---------------------------------------------------------------
        [HttpPost("Cancel/{number}")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Cancel(string number)
        {
            var order = await LoadAsync(number);
            if (order == null) return NotFound();

            if (order.Status == OrderStatus.Cancelled)
            {
                TempData["FlashError"] = "This order is already cancelled.";
                return Back(number);
            }
            if (order.Status == OrderStatus.Delivered)
            {
                TempData["FlashError"] = "A delivered order can't be cancelled here. Handle returns by hand.";
                return Back(number);
            }

            var unpaidCard = order.PaymentMethod == PaymentMethod.Card && order.PaymentStatus == PaymentStatus.Pending;
            var paidCard = order.PaymentMethod == PaymentMethod.Card && order.PaymentStatus == PaymentStatus.Paid;

            // Close the Stripe payment page so nobody can pay for a cancelled order
            if (unpaidCard && !string.IsNullOrEmpty(order.PaymentReference)
                && !string.IsNullOrWhiteSpace(_config["Stripe:SecretKey"]))
            {
                try { await new SessionService().ExpireAsync(order.PaymentReference); }
                catch (Exception ex) { _log.LogInformation(ex, "Stripe session for {Order} was already closed", order.OrderNumber); }
            }

            await using var tx = await _db.Database.BeginTransactionAsync();
            try
            {
                foreach (var item in order.Items)
                {
                    var productId = item.ProductId;
                    var qty = item.Quantity;
                    await _db.Products
                        .Where(p => p.Id == productId)
                        .ExecuteUpdateAsync(s => s.SetProperty(p => p.StockQuantity, p => p.StockQuantity + qty));
                }

                if (!string.IsNullOrEmpty(order.DiscountCodeUsed))
                {
                    var codeText = order.DiscountCodeUsed;
                    await _db.DiscountCodes
                        .Where(d => d.Code == codeText && d.TimesUsed > 0)
                        .ExecuteUpdateAsync(s => s.SetProperty(d => d.TimesUsed, d => d.TimesUsed - 1));
                }

                order.Status = OrderStatus.Cancelled;
                if (unpaidCard) order.PaymentStatus = PaymentStatus.Failed;

                await _db.SaveChangesAsync();
                await tx.CommitAsync();
            }
            catch
            {
                await tx.RollbackAsync();
                throw;
            }

            _email.QueueStatusUpdate(order);

            TempData["Flash"] = $"Order {order.OrderNumber} was cancelled and its items went back into stock."
                + (paidCard ? " This order was paid by card: refund it in your Stripe dashboard, then click \"Mark as refunded\"." : "");
            return Back(number);
        }

        // ---------------------------------------------------------------
        private Task<Order?> LoadAsync(string number) =>
            _db.Orders.Include(o => o.Items).FirstOrDefaultAsync(o => o.OrderNumber == number);

        private IActionResult Back(string number) =>
            RedirectToAction(nameof(Details), new { number });
    }
}