using System.ComponentModel.DataAnnotations;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using Cartora.Data;
using Cartora.Dtos;
using Cartora.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Stripe.Checkout;

namespace Cartora.Services
{
    public class PricedItem
    {
        public Product Product { get; set; } = null!;
        public string? SizeName { get; set; }          // null for products without sizes
        public int Qty { get; set; }
        public int Stock { get; set; }                 // how many can be bought right now
        public decimal UnitPrice { get; set; }
        public bool IsWholesale { get; set; }
        public decimal LineTotal => UnitPrice * Qty;
    }

    public class RemovedLine
    {
        public int Id { get; set; }
        public string? Size { get; set; }
    }

    public class PricedCart
    {
        public List<PricedItem> Items { get; set; } = new();
        public List<RemovedLine> Removed { get; set; } = new();
        // Things that stop an order (strict mode, used at checkout)
        public List<string> Problems { get; set; } = new();
        // Friendly notes (cart page): "we changed X to 2 because that is all we have"
        public List<string> Notes { get; set; } = new();
        public decimal Subtotal { get; set; }
        public decimal Shipping { get; set; }
    }

    public class CodeCheck
    {
        public bool Valid { get; set; }
        public string Message { get; set; } = string.Empty;
        public DiscountCode? Code { get; set; }
        public decimal Amount { get; set; }
    }

    public class CheckoutService
    {
        // Currencies Stripe counts differently from "100 minor units per 1".
        // We keep this project to normal 2-decimal currencies (AED, USD, EUR, GBP ...).
        private static readonly HashSet<string> NonStandardCurrencies = new(StringComparer.OrdinalIgnoreCase)
        {
            "JPY","KRW","VND","CLP","ISK","UGX","XAF","XOF","XPF","BIF","DJF","GNF","KMF","MGA","PYG","RWF","VUV",
            "BHD","KWD","OMR","JOD","TND"
        };

        private readonly CartoraDbContext _db;
        private readonly StoreSettings _store;
        private readonly IConfiguration _config;
        private readonly ILogger<CheckoutService> _log;
        private readonly EmailService _email;
        private readonly BuyerContext _buyer;

        public CheckoutService(CartoraDbContext db, IOptions<StoreSettings> store,
                               IConfiguration config, ILogger<CheckoutService> log,
                               EmailService email, BuyerContext buyer)
        {
            _db = db;
            _store = store.Value;
            _config = config;
            _log = log;
            _email = email;
            _buyer = buyer;
        }

        public bool CardEnabled => !string.IsNullOrWhiteSpace(_config["Stripe:SecretKey"]);

        public string Money(decimal amount) => _store.Format(amount);

        // ================================================================
        // 1. PRICE THE CART (always from the database)
        //    strict = true  -> any problem stops the order (checkout)
        //    strict = false -> fix quantities and drop unavailable rows (cart page)
        // ================================================================
        public async Task<PricedCart> PriceAsync(IEnumerable<CartLineRequest>? lines, bool strict = true)
        {
            var result = new PricedCart();
            var wholesale = await _buyer.IsWholesaleAsync();

            static string? CleanSize(string? s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();

            var groups = (lines ?? Enumerable.Empty<CartLineRequest>())
                .Where(l => l.Id > 0 && l.Qty > 0)
                .GroupBy(l => (l.Id, Size: (CleanSize(l.Size) ?? string.Empty).ToUpperInvariant()))
                .Take(50)
                .ToList();

            var ids = groups.Select(g => g.Key.Id).Distinct().ToList();

            var products = await _db.Products
                .AsNoTracking()
                .Include(p => p.Images)
                .Include(p => p.Sizes)
                .Where(p => ids.Contains(p.Id))
                .ToListAsync();

            void Issue(string message)
            {
                if (strict) result.Problems.Add(message);
                else result.Notes.Add(message);
            }

            foreach (var g in groups)
            {
                var requestedSize = CleanSize(g.First().Size);
                var product = products.FirstOrDefault(p => p.Id == g.Key.Id);
                var wanted = Math.Min(g.Sum(x => x.Qty), 99);

                if (product == null || !product.IsActive || !product.IsApproved)
                {
                    result.Removed.Add(new RemovedLine { Id = g.Key.Id, Size = requestedSize });
                    Issue("An item in your cart is no longer available. Please review your cart.");
                    continue;
                }

                string? sizeName = null;
                int available;

                if (product.HasSizes)
                {
                    var size = requestedSize == null
                        ? null
                        : product.Sizes.FirstOrDefault(s => s.IsAvailable
                            && string.Equals(s.Name, requestedSize, StringComparison.OrdinalIgnoreCase));

                    if (size == null)
                    {
                        result.Removed.Add(new RemovedLine { Id = product.Id, Size = requestedSize });
                        Issue($"Please choose an available size for {product.Name}.");
                        continue;
                    }
                    sizeName = size.Name;
                    available = size.StockQuantity;
                }
                else
                {
                    available = product.StockQuantity;
                }

                if (available <= 0)
                {
                    result.Removed.Add(new RemovedLine { Id = product.Id, Size = sizeName });
                    Issue(sizeName == null
                        ? $"{product.Name} is sold out."
                        : $"{product.Name} in size {sizeName} is sold out.");
                    continue;
                }

                var qty = wanted;
                if (qty > available)
                {
                    if (strict)
                    {
                        result.Problems.Add($"Only {available} of {product.Name}{(sizeName == null ? "" : " (size " + sizeName + ")")} left in stock.");
                        continue;
                    }
                    qty = available;
                    result.Notes.Add($"We changed {product.Name} to {qty} because that is all we have in stock.");
                }

                var unit = product.Price;
                var isWholesale = false;
                if (wholesale && product.WholesalePrice.HasValue && product.WholesalePrice.Value > 0
                    && product.WholesalePrice.Value < product.Price
                    && qty >= Math.Max(1, product.WholesaleMinQty))
                {
                    unit = product.WholesalePrice.Value;
                    isWholesale = true;
                }

                result.Items.Add(new PricedItem
                {
                    Product = product,
                    SizeName = sizeName,
                    Qty = qty,
                    Stock = Math.Min(available, 99),
                    UnitPrice = unit,
                    IsWholesale = isWholesale
                });
            }

            result.Problems = result.Problems.Distinct().ToList();
            result.Notes = result.Notes.Distinct().ToList();
            result.Subtotal = result.Items.Sum(i => i.LineTotal);
            result.Shipping = ShippingFor(result.Subtotal);
            return result;
        }

        // Delivery is free once the subtotal (before any discount) reaches the threshold
        public decimal ShippingFor(decimal subtotal)
        {
            if (subtotal <= 0) return 0m;
            if (_store.FreeShippingThreshold > 0 && subtotal >= _store.FreeShippingThreshold) return 0m;
            return _store.ShippingFee;
        }

        // ================================================================
        // 2. DISCOUNT CODES
        // ================================================================
        private static string? CleanEmail(string? email) =>
            string.IsNullOrWhiteSpace(email) ? null : email.Trim().ToLowerInvariant();

        private Task<bool> HadOrderAsync(string? userId, string? emailLower) =>
            _db.Orders.AnyAsync(o =>
                o.Status != OrderStatus.Cancelled &&
                ((userId != null && o.ApplicationUserId == userId) ||
                 (emailLower != null && o.Email.ToLower() == emailLower)));

        private Task<int> UsesByCustomerAsync(int codeId, string? userId, string? emailLower) =>
            _db.DiscountRedemptions.CountAsync(r => r.DiscountCodeId == codeId &&
                ((userId != null && r.ApplicationUserId == userId) ||
                 (emailLower != null && r.Email == emailLower)));

        public async Task<CodeCheck> CheckCodeAsync(string? rawCode, decimal subtotal, string? email, string? userId)
        {
            static CodeCheck Bad(string message) => new() { Valid = false, Message = message };

            var text = (rawCode ?? string.Empty).Trim().ToUpperInvariant();
            if (text.Length == 0) return Bad("Please enter a code.");

            var code = await _db.DiscountCodes.AsNoTracking().FirstOrDefaultAsync(d => d.Code == text);
            if (code == null || !code.IsActive) return Bad("That code isn't valid.");

            if (code.ExpiresAt != null && code.ExpiresAt <= DateTime.UtcNow)
                return Bad("That code has expired.");

            if (code.MaxUses != null && code.TimesUsed >= code.MaxUses)
                return Bad("That code has been fully used.");

            if (code.MinimumOrderAmount != null && subtotal < code.MinimumOrderAmount)
                return Bad($"This code needs an order of at least {Money(code.MinimumOrderAmount.Value)}.");

            var emailLower = CleanEmail(email);

            if (code.FirstOrderOnly && await HadOrderAsync(userId, emailLower))
                return Bad("This code is for first orders only.");

            if (code.MaxUsesPerCustomer != null
                && await UsesByCustomerAsync(code.Id, userId, emailLower) >= code.MaxUsesPerCustomer)
                return Bad("You have already used this code.");

            decimal amount = code.DiscountType == DiscountType.Percentage
                ? Math.Round(subtotal * Math.Min(Math.Max(code.Value, 0m), 100m) / 100m, 2, MidpointRounding.AwayFromZero)
                : Math.Min(code.Value, subtotal);

            amount = Math.Min(amount, subtotal);
            if (amount <= 0) return Bad("That code doesn't apply to this order.");

            return new CodeCheck { Valid = true, Code = code, Amount = amount, Message = "Code applied." };
        }

        // The codes a customer can see and use in their cart.
        // A code disappears for a customer once they have used it as many times as allowed.
        public async Task<List<OfferDto>> AvailableOffersAsync(string? userId, string? email)
        {
            var now = DateTime.UtcNow;
            var emailLower = CleanEmail(email);

            var codes = await _db.DiscountCodes.AsNoTracking()
                .Where(d => d.IsActive && d.IsPublic
                         && (d.ExpiresAt == null || d.ExpiresAt > now)
                         && (d.MaxUses == null || d.TimesUsed < d.MaxUses))
                .OrderBy(d => d.Code)
                .ToListAsync();

            if (codes.Count == 0) return new List<OfferDto>();

            var hadOrder = codes.Any(c => c.FirstOrderOnly) && (userId != null || emailLower != null)
                && await HadOrderAsync(userId, emailLower);

            var offers = new List<OfferDto>();
            foreach (var c in codes)
            {
                if (c.FirstOrderOnly && hadOrder) continue;

                if (c.MaxUsesPerCustomer != null && (userId != null || emailLower != null)
                    && await UsesByCustomerAsync(c.Id, userId, emailLower) >= c.MaxUsesPerCustomer)
                    continue;

                offers.Add(new OfferDto
                {
                    Code = c.Code,
                    Title = c.DiscountType == DiscountType.Percentage
                        ? $"{c.Value.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture)}% off"
                        : $"{Money(c.Value)} off",
                    Note = string.IsNullOrWhiteSpace(c.Description) ? null : c.Description,
                    Minimum = c.MinimumOrderAmount,
                    MinimumText = c.MinimumOrderAmount is > 0 ? $"Orders over {Money(c.MinimumOrderAmount.Value)}" : null,
                    FirstOrderOnly = c.FirstOrderOnly
                });
            }
            return offers;
        }

        // ================================================================
        // 3. PLACE THE ORDER
        // ================================================================
        public async Task<PlaceOrderResult> PlaceOrderAsync(PlaceOrderRequest req, string? userId, string baseUrl)
        {
            // Tidy up old unpaid card orders first so their stock comes back
            await ReleaseStaleCardOrdersAsync();

            // ---- check the details the shopper typed ----
            var errors = new Dictionary<string, string>();
            var name = (req.FullName ?? string.Empty).Trim();
            var email = (req.Email ?? string.Empty).Trim();
            var phone = (req.Phone ?? string.Empty).Trim();
            var address = (req.Address ?? string.Empty).Trim();
            var city = (req.City ?? string.Empty).Trim();
            var notes = string.IsNullOrWhiteSpace(req.Notes) ? null : req.Notes.Trim();
            var method = (req.PaymentMethod ?? string.Empty).Trim().ToLowerInvariant();

            if (name.Length < 2 || name.Length > 150) errors["fullName"] = "Please enter your full name.";
            if (email.Length > 200 || !new EmailAddressAttribute().IsValid(email)) errors["email"] = "Please enter a valid email address.";
            if (!Regex.IsMatch(phone, @"^[0-9+()\-\s]{6,30}$")) errors["phone"] = "Please enter a valid phone number.";
            if (address.Length < 5 || address.Length > 300) errors["address"] = "Please enter your delivery address.";
            if (city.Length < 2 || city.Length > 100) errors["city"] = "Please enter your city.";
            if (notes != null && notes.Length > 500) errors["notes"] = "Notes can be up to 500 characters.";
            if (method != "card" && method != "cod") errors["paymentMethod"] = "Please choose how you want to pay.";

            if (errors.Count > 0)
                return PlaceOrderResult.Fail("Please check the highlighted fields.", errors);

            if (method == "card" && !CardEnabled)
                return PlaceOrderResult.Fail("Card payments are not available right now. Please choose cash on delivery.",
                    new Dictionary<string, string> { ["paymentMethod"] = "Card payments are not available right now." });

            // ---- price the cart from the database ----
            var priced = await PriceAsync(req.Lines, strict: true);
            if (priced.Problems.Count > 0)
                return PlaceOrderResult.Fail(string.Join(" ", priced.Problems) + " Please go back to your cart and update it.");
            if (priced.Items.Count == 0)
                return PlaceOrderResult.Fail("Your cart is empty.");

            // ---- discount code ----
            CodeCheck? code = null;
            if (!string.IsNullOrWhiteSpace(req.DiscountCode))
            {
                code = await CheckCodeAsync(req.DiscountCode, priced.Subtotal, email, userId);
                if (!code.Valid)
                    return PlaceOrderResult.Fail(code.Message,
                        new Dictionary<string, string> { ["discountCode"] = code.Message });
            }

            var discount = code?.Amount ?? 0m;
            var total = Math.Max(0m, priced.Subtotal - discount + priced.Shipping);

            // ---- save everything in ONE transaction: all or nothing ----
            var orderNumber = await NewOrderNumberAsync();
            Order order = null!;

            await using var tx = await _db.Database.BeginTransactionAsync();
            try
            {
                // Take the stock. The WHERE makes this safe even if two people buy the last one at once.
                foreach (var item in priced.Items)
                {
                    var productId = item.Product.Id;
                    var qty = item.Qty;
                    var sizeName = item.SizeName;

                    int affected;
                    if (sizeName != null)
                    {
                        affected = await _db.ProductSizes
                            .Where(sz => sz.ProductId == productId && sz.Name == sizeName && sz.IsAvailable && sz.StockQuantity >= qty)
                            .ExecuteUpdateAsync(s => s.SetProperty(sz => sz.StockQuantity, sz => sz.StockQuantity - qty));
                        if (affected > 0) await SyncProductStockAsync(productId);
                    }
                    else
                    {
                        affected = await _db.Products
                            .Where(p => p.Id == productId && p.StockQuantity >= qty)
                            .ExecuteUpdateAsync(s => s.SetProperty(p => p.StockQuantity, p => p.StockQuantity - qty));
                    }

                    if (affected == 0)
                    {
                        await tx.RollbackAsync();
                        return PlaceOrderResult.Fail($"Sorry, {item.Product.Name} just sold out or has less stock than you asked for. Please review your cart.");
                    }
                }

                // Count the code use (and stop at the usage limit)
                if (code != null)
                {
                    var codeId = code.Code!.Id;
                    var used = await _db.DiscountCodes
                        .Where(d => d.Id == codeId && (d.MaxUses == null || d.TimesUsed < d.MaxUses))
                        .ExecuteUpdateAsync(s => s.SetProperty(d => d.TimesUsed, d => d.TimesUsed + 1));

                    if (used == 0)
                    {
                        await tx.RollbackAsync();
                        return PlaceOrderResult.Fail("That code has just been fully used.",
                            new Dictionary<string, string> { ["discountCode"] = "That code has just been fully used." });
                    }
                }

                order = new Order
                {
                    OrderNumber = orderNumber,
                    AccessToken = Guid.NewGuid().ToString("N"),
                    ApplicationUserId = userId,
                    CustomerName = name,
                    Email = email,
                    Phone = phone,
                    ShippingAddress = address,
                    City = city,
                    Notes = notes,
                    Subtotal = priced.Subtotal,
                    DiscountAmount = discount,
                    ShippingFee = priced.Shipping,
                    Total = total,
                    DiscountCodeUsed = code?.Code!.Code,
                    PaymentMethod = method == "card" ? PaymentMethod.Card : PaymentMethod.CashOnDelivery,
                    PaymentStatus = PaymentStatus.Pending,
                    Status = OrderStatus.Pending,
                    CreatedAt = DateTime.UtcNow,
                    Items = priced.Items.Select(i => new OrderItem
                    {
                        ProductId = i.Product.Id,
                        ProductName = i.Product.Name,
                        ImagePath = i.Product.Images.OrderBy(im => im.SortOrder).Select(im => im.ImagePath).FirstOrDefault(),
                        Size = i.SizeName,
                        Material = i.Product.Material,
                        UnitPrice = i.UnitPrice,
                        Quantity = i.Qty
                    }).ToList()
                };

                _db.Orders.Add(order);
                await _db.SaveChangesAsync();

                // Remember who used the code (so a one-time code disappears for them)
                if (code != null)
                {
                    var emailLower = email.ToLowerInvariant();
                    if (code.Code!.MaxUsesPerCustomer != null)
                    {
                        var already = await UsesByCustomerAsync(code.Code.Id, userId, emailLower);
                        if (already >= code.Code.MaxUsesPerCustomer)
                        {
                            await tx.RollbackAsync();
                            return PlaceOrderResult.Fail("You have already used this code.",
                                new Dictionary<string, string> { ["discountCode"] = "You have already used this code." });
                        }
                    }

                    _db.DiscountRedemptions.Add(new DiscountRedemption
                    {
                        DiscountCodeId = code.Code.Id,
                        OrderId = order.Id,
                        ApplicationUserId = userId,
                        Email = emailLower,
                        UsedAt = DateTime.UtcNow
                    });
                    await _db.SaveChangesAsync();
                }

                await tx.CommitAsync();
            }
            catch
            {
                await tx.RollbackAsync();
                throw;
            }

            // ---- cash on delivery: finished ----
            var completeUrl = $"/Checkout/Complete?order={order.OrderNumber}&t={order.AccessToken}";
            if (order.PaymentMethod == PaymentMethod.CashOnDelivery)
            {
                _email.QueueOrderConfirmation(order);
                return PlaceOrderResult.Success(completeUrl);
            }

            // ---- card: send the shopper to Stripe's secure page ----
            try
            {
                var stripeUrl = await CreateStripeSessionAsync(order, baseUrl);
                return PlaceOrderResult.Success(stripeUrl);
            }
            catch (Exception ex)
            {
                _log.LogError(ex, "Could not start Stripe payment for order {Order}", order.OrderNumber);
                await CancelOrderAsync(order.Id);
                return PlaceOrderResult.Fail("We couldn't start the card payment. Please try again, or choose cash on delivery.");
            }
        }

        private async Task<string> NewOrderNumberAsync()
        {
            const string alphabet = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";   // no 0/O or 1/I confusion
            for (var attempt = 0; attempt < 10; attempt++)
            {
                var chars = new char[5];
                for (var i = 0; i < chars.Length; i++)
                    chars[i] = alphabet[RandomNumberGenerator.GetInt32(alphabet.Length)];

                var number = $"CAR-{DateTime.UtcNow:yyyyMMdd}-{new string(chars)}";
                if (!await _db.Orders.AnyAsync(o => o.OrderNumber == number)) return number;
            }
            throw new InvalidOperationException("Could not create an order number.");
        }

        // ================================================================
        // 4. STRIPE
        // ================================================================
        private static long ToMinorUnits(decimal amount)
            => (long)Math.Round(amount * 100m, MidpointRounding.AwayFromZero);

        private async Task<string> CreateStripeSessionAsync(Order order, string baseUrl)
        {
            var currency = (_store.Currency ?? "AED").Trim();
            if (NonStandardCurrencies.Contains(currency))
                throw new InvalidOperationException($"Currency {currency} needs special handling for card payments.");

            var itemCount = order.Items.Sum(i => i.Quantity);

            var options = new SessionCreateOptions
            {
                Mode = "payment",
                ClientReferenceId = order.OrderNumber,
                CustomerEmail = order.Email,
                ExpiresAt = DateTime.UtcNow.AddMinutes(31),   // Stripe's minimum is 30 minutes
                SuccessUrl = $"{baseUrl}/Checkout/Success?session_id={{CHECKOUT_SESSION_ID}}",
                CancelUrl = $"{baseUrl}/Checkout/Cancel?order={order.OrderNumber}&t={order.AccessToken}",
                Metadata = new Dictionary<string, string> { ["orderNumber"] = order.OrderNumber },
                LineItems = new List<SessionLineItemOptions>
                {
                    new SessionLineItemOptions
                    {
                        Quantity = 1,
                        PriceData = new SessionLineItemPriceDataOptions
                        {
                            Currency = currency.ToLowerInvariant(),
                            UnitAmount = ToMinorUnits(order.Total),
                            ProductData = new SessionLineItemPriceDataProductDataOptions
                            {
                                Name = $"{_store.StoreName} order {order.OrderNumber}",
                                Description = $"{itemCount} item{(itemCount == 1 ? "" : "s")}, delivery and discounts included"
                            }
                        }
                    }
                }
            };

            var session = await new SessionService().CreateAsync(options);

            var tracked = await _db.Orders.FirstAsync(o => o.Id == order.Id);
            tracked.PaymentReference = session.Id;
            await _db.SaveChangesAsync();

            return session.Url;
        }

        // The shopper came back from Stripe: ask Stripe directly whether it was paid
        public async Task<Order?> ConfirmStripePaymentAsync(string sessionId)
        {
            try
            {
                var session = await new SessionService().GetAsync(sessionId);
                var order = await _db.Orders.Include(o => o.Items)
                    .FirstOrDefaultAsync(o => o.PaymentReference == session.Id);
                if (order == null) return null;

                if (session.PaymentStatus == "paid") await MarkPaidAsync(order);

                return order.PaymentStatus == PaymentStatus.Paid ? order : null;
            }
            catch (Exception ex)
            {
                _log.LogError(ex, "Could not confirm Stripe session {Session}", sessionId);
                return null;
            }
        }

        public async Task MarkPaidBySessionAsync(string sessionId)
        {
            var order = await _db.Orders.Include(o => o.Items)
                .FirstOrDefaultAsync(o => o.PaymentReference == sessionId);
            if (order != null) await MarkPaidAsync(order);
        }

        public async Task CancelBySessionAsync(string sessionId)
        {
            var order = await _db.Orders.FirstOrDefaultAsync(o => o.PaymentReference == sessionId);
            if (order != null) await CancelOrderAsync(order.Id);
        }

        private async Task MarkPaidAsync(Order order)
        {
            if (order.PaymentStatus == PaymentStatus.Paid) return;   // already done (safe to call twice)

            if (order.Status == OrderStatus.Cancelled)
            {
                // Money arrived after we released the stock. Rare: needs a manual look.
                _log.LogWarning("Order {Order} was paid after it was cancelled. Check it and refund if needed.", order.OrderNumber);
            }

            order.PaymentStatus = PaymentStatus.Paid;
            if (order.Status == OrderStatus.Pending) order.Status = OrderStatus.Confirmed;
            await _db.SaveChangesAsync();

            // Make sure the items are loaded, then send the confirmation email
            if (!_db.Entry(order).Collection(o => o.Items).IsLoaded)
                await _db.Entry(order).Collection(o => o.Items).LoadAsync();
            _email.QueueOrderConfirmation(order);
        }

        // ================================================================
        // STOCK HELPERS
        // ================================================================

        // For products sold in sizes, the product's own stock is the sum of its available sizes
        private async Task SyncProductStockAsync(int productId)
        {
            var total = await _db.ProductSizes
                .Where(sz => sz.ProductId == productId && sz.IsAvailable)
                .SumAsync(sz => sz.StockQuantity);

            await _db.Products
                .Where(p => p.Id == productId && p.HasSizes)
                .ExecuteUpdateAsync(s => s.SetProperty(p => p.StockQuantity, total));
        }

        // Puts the stock back, frees the discount code use and forgets who used it.
        // Call it inside a transaction, before the order is marked as cancelled.
        public async Task ReleaseOrderAsync(Order order)
        {
            foreach (var item in order.Items)
            {
                var productId = item.ProductId;
                var qty = item.Quantity;
                var sizeName = item.Size;

                if (sizeName != null)
                {
                    await _db.ProductSizes
                        .Where(sz => sz.ProductId == productId && sz.Name == sizeName)
                        .ExecuteUpdateAsync(s => s.SetProperty(sz => sz.StockQuantity, sz => sz.StockQuantity + qty));
                    await SyncProductStockAsync(productId);
                }
                else
                {
                    await _db.Products
                        .Where(p => p.Id == productId)
                        .ExecuteUpdateAsync(s => s.SetProperty(p => p.StockQuantity, p => p.StockQuantity + qty));
                }
            }

            var orderId = order.Id;
            var removed = await _db.DiscountRedemptions.Where(r => r.OrderId == orderId).ExecuteDeleteAsync();

            if (!string.IsNullOrEmpty(order.DiscountCodeUsed))
            {
                var codeText = order.DiscountCodeUsed;
                await _db.DiscountCodes
                    .Where(d => d.Code == codeText && d.TimesUsed > 0)
                    .ExecuteUpdateAsync(s => s.SetProperty(d => d.TimesUsed, d => d.TimesUsed - 1));
            }
            _ = removed;
        }

        // ================================================================
        // 5. CANCEL / RELEASE STOCK
        // ================================================================
        public async Task<bool> CancelUnpaidCardOrderAsync(string orderNumber, string? token)
        {
            var order = await _db.Orders.FirstOrDefaultAsync(o =>
                o.OrderNumber == orderNumber && o.AccessToken == token);
            if (order == null) return false;
            return await CancelOrderAsync(order.Id);
        }

        // Puts the stock back and frees the discount code use. Only for UNPAID card orders.
        private async Task<bool> CancelOrderAsync(int orderId)
        {
            var order = await _db.Orders.Include(o => o.Items).FirstOrDefaultAsync(o => o.Id == orderId);
            if (order == null) return false;

            if (order.PaymentMethod != PaymentMethod.Card ||
                order.PaymentStatus != PaymentStatus.Pending ||
                order.Status == OrderStatus.Cancelled)
                return false;

            // Close the Stripe page too, so nobody can pay for an order we already released
            if (!string.IsNullOrEmpty(order.PaymentReference))
            {
                try { await new SessionService().ExpireAsync(order.PaymentReference); }
                catch (Exception ex) { _log.LogInformation(ex, "Stripe session for {Order} was already closed", order.OrderNumber); }
            }

            await using var tx = await _db.Database.BeginTransactionAsync();
            try
            {
                await ReleaseOrderAsync(order);

                order.Status = OrderStatus.Cancelled;
                order.PaymentStatus = PaymentStatus.Failed;
                await _db.SaveChangesAsync();
                await tx.CommitAsync();
                return true;
            }
            catch
            {
                await tx.RollbackAsync();
                throw;
            }
        }

        // Card orders still unpaid after 45 minutes: check with Stripe, then pay-confirm or release
        public async Task ReleaseStaleCardOrdersAsync()
        {
            if (!CardEnabled) return;

            var cutoff = DateTime.UtcNow.AddMinutes(-45);
            var stale = await _db.Orders
                .Where(o => o.PaymentMethod == PaymentMethod.Card
                         && o.PaymentStatus == PaymentStatus.Pending
                         && o.Status != OrderStatus.Cancelled
                         && o.CreatedAt < cutoff)
                .OrderBy(o => o.CreatedAt)
                .Take(20)
                .ToListAsync();

            foreach (var order in stale)
            {
                try
                {
                    if (!string.IsNullOrEmpty(order.PaymentReference))
                    {
                        var session = await new SessionService().GetAsync(order.PaymentReference);
                        if (session.PaymentStatus == "paid")
                        {
                            await MarkPaidAsync(order);
                            continue;
                        }
                    }
                    await CancelOrderAsync(order.Id);
                }
                catch (Exception ex)
                {
                    _log.LogWarning(ex, "Could not clean up stale order {Order}", order.OrderNumber);
                }
            }
        }
    }
}