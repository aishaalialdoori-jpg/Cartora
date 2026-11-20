namespace Cartora.Dtos
{
    // "Apply code" button
    public class ApplyCodeRequest
    {
        public string? Code { get; set; }
        public string? Email { get; set; }
        public List<CartLineRequest>? Lines { get; set; }
    }

    public class ApplyCodeResponse
    {
        public bool Valid { get; set; }
        public string Message { get; set; } = string.Empty;
        public string? Code { get; set; }

        public decimal Discount { get; set; }
        public string DiscountText { get; set; } = string.Empty;
        public string SubtotalText { get; set; } = string.Empty;
        public string ShippingText { get; set; } = string.Empty;
        public string TotalText { get; set; } = string.Empty;
    }

    // "Place order" button: only what the shopper typed, never prices
    public class PlaceOrderRequest
    {
        public string? FullName { get; set; }
        public string? Email { get; set; }
        public string? Phone { get; set; }
        public string? Address { get; set; }
        public string? City { get; set; }
        public string? Notes { get; set; }
        public string? PaymentMethod { get; set; }     // "card" or "cod"
        public string? DiscountCode { get; set; }
        public List<CartLineRequest>? Lines { get; set; }
    }

    public class PlaceOrderResult
    {
        public bool Ok { get; set; }
        public string? Message { get; set; }
        public Dictionary<string, string>? Errors { get; set; }
        public string? RedirectUrl { get; set; }

        public static PlaceOrderResult Fail(string message, Dictionary<string, string>? errors = null)
            => new() { Ok = false, Message = message, Errors = errors };

        public static PlaceOrderResult Success(string redirectUrl)
            => new() { Ok = true, RedirectUrl = redirectUrl };
    }
}