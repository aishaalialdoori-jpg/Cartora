using System.Net;
using System.Text;
using Cartora.Models;
using MailKit;
using MailKit.Net.Smtp;
using MailKit.Security;
using Microsoft.Extensions.Options;
using MimeKit;

namespace Cartora.Services
{
    public class EmailService
    {
        private readonly IConfiguration _config;
        private readonly ILogger<EmailService> _log;
        private readonly IHttpContextAccessor _http;
        private readonly StoreSettings _store;

        public EmailService(IConfiguration config, ILogger<EmailService> log,
                            IHttpContextAccessor http, IOptions<StoreSettings> store)
        {
            _config = config;
            _log = log;
            _http = http;
            _store = store.Value;
        }

        // Emails only go out when the Email settings exist
        public bool Enabled =>
            !string.IsNullOrWhiteSpace(_config["Email:Host"]) &&
            !string.IsNullOrWhiteSpace(_config["Email:FromAddress"]);

        // Builds the email now, sends it in the background so checkout stays fast
        public void QueueOrderConfirmation(Order order)
        {
            if (!Enabled) return;

            try
            {
                var baseUrl = GetBaseUrl();
                var receiptUrl = baseUrl == null
                    ? null
                    : $"{baseUrl}/Orders/Receipt/{order.OrderNumber}?t={order.AccessToken}";

                var isCard = order.PaymentMethod == PaymentMethod.Card;
                var subject = isCard
                    ? $"Payment received: your {_store.StoreName} order {order.OrderNumber}"
                    : $"We got your {_store.StoreName} order {order.OrderNumber}";

                var html = BuildHtml(order, receiptUrl);
                var text = BuildText(order, receiptUrl);
                var to = order.Email;
                var name = order.CustomerName;

                _ = Task.Run(() => SendAsync(to, name, subject, html, text));
            }
            catch (Exception ex)
            {
                _log.LogWarning(ex, "Could not prepare the confirmation email for {Order}", order.OrderNumber);
            }
        }

        // "Your order has shipped / was delivered / was cancelled"
        public void QueueStatusUpdate(Order order)
        {
            if (!Enabled) return;

            var headline = order.Status switch
            {
                OrderStatus.Shipped => "Your order is on its way",
                OrderStatus.Delivered => "Your order was delivered",
                OrderStatus.Cancelled => "Your order was cancelled",
                _ => null
            };
            if (headline == null) return;

            try
            {
                var baseUrl = GetBaseUrl();
                var receiptUrl = baseUrl == null
                    ? null
                    : $"{baseUrl}/Orders/Receipt/{order.OrderNumber}?t={order.AccessToken}";

                var subject = $"{headline}: order {order.OrderNumber}";

                var extra = order.Status switch
                {
                    OrderStatus.Shipped => "It is on its way to you now.",
                    OrderStatus.Delivered => order.PaymentMethod == PaymentMethod.CashOnDelivery
                        ? $"Thank you! We have received your cash payment of {_store.Format(order.Total)}."
                        : "We hope you enjoy it!",
                    _ => order.PaymentMethod == PaymentMethod.Card && order.PaymentStatus == PaymentStatus.Paid
                        ? "You paid by card, so we will refund you. If you have any questions, just reply to this email."
                        : "If you did not ask for this, please contact us."
                };

                var sb = new StringBuilder();
                sb.Append("<div style=\"font-family:Arial,Helvetica,sans-serif;max-width:560px;margin:0 auto;color:#453F3C;\">");
                sb.Append($"<div style=\"background:#453F3C;color:#fff;padding:18px 22px;border-radius:4px 4px 0 0;font-size:22px;font-weight:bold;\">{E(_store.StoreName)}</div>");
                sb.Append("<div style=\"border:1px solid #CBCDD1;border-top:0;padding:22px;border-radius:0 0 4px 4px;\">");
                sb.Append($"<h2 style=\"margin:0 0 8px;color:#453F3C;\">{E(headline)}</h2>");
                sb.Append($"<p>Hi {E(order.CustomerName.Split(' ')[0])}, your order <strong>{E(order.OrderNumber)}</strong> is now <strong>{E(OrderDisplay.StatusLabel(order.Status).ToLowerInvariant())}</strong>.</p>");
                sb.Append($"<p>{E(extra)}</p>");
                if (receiptUrl != null)
                    sb.Append($"<p style=\"margin:20px 0 0;\"><a href=\"{E(receiptUrl)}\" style=\"background:#453F3C;color:#ffffff;padding:12px 22px;border-radius:4px;text-decoration:none;font-weight:bold;display:inline-block;\">View your order</a></p>");
                sb.Append("</div></div>");

                var text = $"Hi {order.CustomerName}, your order {order.OrderNumber} is now {OrderDisplay.StatusLabel(order.Status).ToLowerInvariant()}. {extra}"
                         + (receiptUrl != null ? $"\n\nYour order: {receiptUrl}" : string.Empty);

                var to = order.Email;
                var name = order.CustomerName;
                var html = sb.ToString();

                _ = Task.Run(() => SendAsync(to, name, subject, html, text));
            }
            catch (Exception ex)
            {
                _log.LogWarning(ex, "Could not prepare the status email for {Order}", order.OrderNumber);
            }
        }

        // A short plain message (used for "sell to us" notices)
        public void QueueMessage(string to, string toName, string subject, string heading, string body)
        {
            if (!Enabled || string.IsNullOrWhiteSpace(to)) return;

            try
            {
                var html = new StringBuilder();
                html.Append("<div style=\"font-family:Arial,Helvetica,sans-serif;max-width:560px;margin:0 auto;color:#453F3C;\">");
                html.Append($"<div style=\"background:#453F3C;color:#fff;padding:18px 22px;border-radius:4px 4px 0 0;font-size:22px;font-weight:bold;\">{E(_store.StoreName)}</div>");
                html.Append("<div style=\"border:1px solid #CBCDD1;border-top:0;padding:22px;border-radius:0 0 4px 4px;\">");
                html.Append($"<h2 style=\"margin:0 0 8px;color:#453F3C;\">{E(heading)}</h2>");
                foreach (var line in body.Split('\n'))
                    html.Append($"<p style=\"margin:0 0 10px;\">{E(line)}</p>");
                html.Append("</div></div>");

                var htmlText = html.ToString();
                _ = Task.Run(() => SendAsync(to, toName, subject, htmlText, heading + "\n\n" + body));
            }
            catch (Exception ex)
            {
                _log.LogWarning(ex, "Could not prepare an email to {To}", to);
            }
        }

        private string? GetBaseUrl()
        {
            var req = _http.HttpContext?.Request;
            if (req != null) return $"{req.Scheme}://{req.Host}";

            var configured = _config["Store:PublicUrl"];
            return string.IsNullOrWhiteSpace(configured) ? null : configured.TrimEnd('/');
        }

        private async Task SendAsync(string to, string toName, string subject, string html, string text)
        {
            try
            {
                var message = new MimeMessage();
                message.From.Add(new MailboxAddress(_config["Email:FromName"] ?? _store.StoreName, _config["Email:FromAddress"]));
                message.To.Add(new MailboxAddress(toName, to));
                message.Subject = subject;
                message.Body = new BodyBuilder { HtmlBody = html, TextBody = text }.ToMessageBody();

                using var client = new SmtpClient();
                var port = _config.GetValue<int?>("Email:Port") ?? 587;
                await client.ConnectAsync(_config["Email:Host"], port, SecureSocketOptions.Auto);

                var user = _config["Email:User"];
                if (!string.IsNullOrWhiteSpace(user))
                    await client.AuthenticateAsync(user, _config["Email:Password"]);

                await client.SendAsync(message);
                await client.DisconnectAsync(true);
            }
            catch (Exception ex)
            {
                // A failed email must never break an order
                _log.LogError(ex, "Could not send an email to {To}", to);
            }
        }

        // ---------------------------------------------------------------
        // Email content (everything a customer typed is HTML-encoded)
        // ---------------------------------------------------------------
        private static string E(string? s) => WebUtility.HtmlEncode(s ?? string.Empty);

        private string BuildHtml(Order o, string? receiptUrl)
        {
            var sb = new StringBuilder();
            var isCard = o.PaymentMethod == PaymentMethod.Card;

            sb.Append("<div style=\"font-family:Arial,Helvetica,sans-serif;max-width:560px;margin:0 auto;color:#453F3C;\">");
            sb.Append($"<div style=\"background:#453F3C;color:#fff;padding:18px 22px;border-radius:4px 4px 0 0;font-size:22px;font-weight:bold;\">{E(_store.StoreName)}</div>");
            sb.Append("<div style=\"border:1px solid #CBCDD1;border-top:0;padding:22px;border-radius:0 0 4px 4px;\">");
            sb.Append($"<h2 style=\"margin:0 0 8px;color:#453F3C;\">Thank you, {E(o.CustomerName.Split(' ')[0])}</h2>");
            sb.Append($"<p style=\"margin:0 0 14px;\">Your order <strong>{E(o.OrderNumber)}</strong> is in.");
            sb.Append(isCard
                ? " Your card payment was received.</p>"
                : $" Please have <strong>{E(_store.Format(o.Total))}</strong> ready in cash when it arrives.</p>");

            sb.Append("<table style=\"width:100%;border-collapse:collapse;font-size:14px;\">");
            foreach (var item in o.Items)
            {
                sb.Append("<tr>");
                sb.Append($"<td style=\"padding:8px 0;border-bottom:1px solid #CBCDD1;\">{E(item.ProductName)}{(string.IsNullOrEmpty(item.Size) ? "" : " (size " + E(item.Size) + ")")} <span style=\"color:#6B625C;\">x {item.Quantity}</span></td>");
                sb.Append($"<td style=\"padding:8px 0;border-bottom:1px solid #CBCDD1;text-align:right;\">{E(_store.Format(item.UnitPrice * item.Quantity))}</td>");
                sb.Append("</tr>");
            }
            sb.Append("</table>");

            sb.Append("<table style=\"width:100%;font-size:14px;margin-top:10px;\">");
            sb.Append($"<tr><td>Subtotal</td><td style=\"text-align:right;\">{E(_store.Format(o.Subtotal))}</td></tr>");
            if (o.DiscountAmount > 0)
                sb.Append($"<tr><td>Discount ({E(o.DiscountCodeUsed)})</td><td style=\"text-align:right;\">-{E(_store.Format(o.DiscountAmount))}</td></tr>");
            sb.Append($"<tr><td>Delivery</td><td style=\"text-align:right;\">{(o.ShippingFee == 0 ? "Free" : E(_store.Format(o.ShippingFee)))}</td></tr>");
            sb.Append($"<tr><td style=\"padding-top:8px;font-weight:bold;font-size:16px;\">Total</td><td style=\"padding-top:8px;text-align:right;font-weight:bold;font-size:16px;\">{E(_store.Format(o.Total))}</td></tr>");
            sb.Append("</table>");

            sb.Append($"<p style=\"margin:16px 0 4px;\"><strong>Delivering to</strong><br>{E(o.CustomerName)}<br>{E(o.ShippingAddress)}<br>{E(o.City)}</p>");

            if (receiptUrl != null)
            {
                sb.Append($"<p style=\"margin:20px 0 0;\"><a href=\"{E(receiptUrl)}\" style=\"background:#453F3C;color:#ffffff;padding:12px 22px;border-radius:4px;text-decoration:none;font-weight:bold;display:inline-block;\">View and print your receipt</a></p>");
            }

            sb.Append("<p style=\"color:#6B625C;font-size:12px;margin-top:22px;\">Keep this email as proof of purchase.</p>");
            sb.Append("</div></div>");
            return sb.ToString();
        }

        private string BuildText(Order o, string? receiptUrl)
        {
            var sb = new StringBuilder();
            sb.AppendLine($"Thank you, {o.CustomerName}.");
            sb.AppendLine($"Your order {o.OrderNumber} is in.");
            sb.AppendLine();
            foreach (var item in o.Items)
                sb.AppendLine($"{item.ProductName}{(string.IsNullOrEmpty(item.Size) ? "" : " (size " + item.Size + ")")} x {item.Quantity}: {_store.Format(item.UnitPrice * item.Quantity)}");
            sb.AppendLine();
            sb.AppendLine($"Subtotal: {_store.Format(o.Subtotal)}");
            if (o.DiscountAmount > 0) sb.AppendLine($"Discount ({o.DiscountCodeUsed}): -{_store.Format(o.DiscountAmount)}");
            sb.AppendLine($"Delivery: {(o.ShippingFee == 0 ? "Free" : _store.Format(o.ShippingFee))}");
            sb.AppendLine($"Total: {_store.Format(o.Total)}");
            sb.AppendLine();
            sb.AppendLine($"Delivering to: {o.CustomerName}, {o.ShippingAddress}, {o.City}");
            if (receiptUrl != null) { sb.AppendLine(); sb.AppendLine($"Your receipt: {receiptUrl}"); }
            return sb.ToString();
        }
    }
}