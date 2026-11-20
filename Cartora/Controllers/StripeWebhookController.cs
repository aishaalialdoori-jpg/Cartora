using Cartora.Services;
using Microsoft.AspNetCore.Mvc;
using Stripe.Checkout;

namespace Cartora.Controllers
{
    [ApiController]
    public class StripeWebhookController : ControllerBase
    {
        private readonly CheckoutService _checkout;
        private readonly IConfiguration _config;
        private readonly ILogger<StripeWebhookController> _log;

        public StripeWebhookController(CheckoutService checkout, IConfiguration config, ILogger<StripeWebhookController> log)
        {
            _checkout = checkout;
            _config = config;
            _log = log;
        }

        [HttpPost("/stripe/webhook")]
        public async Task<IActionResult> Handle()
        {
            var secret = _config["Stripe:WebhookSecret"];
            if (string.IsNullOrWhiteSpace(secret))
                return BadRequest("Webhook is not configured.");

            var json = await new StreamReader(Request.Body).ReadToEndAsync();

            Stripe.Event stripeEvent;
            try
            {
                // This line proves the message really came from Stripe (signature check)
                stripeEvent = Stripe.EventUtility.ConstructEvent(
                    json, Request.Headers["Stripe-Signature"], secret, throwOnApiVersionMismatch: false);
            }
            catch (Stripe.StripeException ex)
            {
                _log.LogWarning(ex, "Rejected a webhook with a bad signature");
                return BadRequest();
            }

            if (stripeEvent.Data.Object is Session session)
            {
                switch (stripeEvent.Type)
                {
                    case "checkout.session.completed":
                    case "checkout.session.async_payment_succeeded":
                        if (session.PaymentStatus == "paid")
                            await _checkout.MarkPaidBySessionAsync(session.Id);
                        break;

                    case "checkout.session.expired":
                        await _checkout.CancelBySessionAsync(session.Id);
                        break;
                }
            }

            return Ok();
        }
    }
}