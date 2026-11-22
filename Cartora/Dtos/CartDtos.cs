namespace Cartora.Dtos
{
    // What the browser sends: product number, quantity and (for products with sizes) the size
    public class CartLineRequest
    {
        public int Id { get; set; }
        public int Qty { get; set; }
        public string? Size { get; set; }
    }

    // One row in the cart, with real data from the database
    public class CartLineDto
    {
        public int Id { get; set; }
        public string Slug { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string? Brand { get; set; }
        public string? Size { get; set; }
        public string? Material { get; set; }
        public string Image { get; set; } = string.Empty;
        public decimal Price { get; set; }
        public string PriceText { get; set; } = string.Empty;
        public bool IsWholesale { get; set; }
        public int Stock { get; set; }
        public int Qty { get; set; }
        public decimal LineTotal { get; set; }
        public string LineTotalText { get; set; } = string.Empty;
    }

    // A cart row that was taken out (no longer sold, size gone, sold out)
    public class CartKeyDto
    {
        public int Id { get; set; }
        public string? Size { get; set; }
    }

    // The whole cart
    public class CartSummaryDto
    {
        public List<CartLineDto> Lines { get; set; } = new();
        public List<string> Messages { get; set; } = new();
        public List<CartKeyDto> Removed { get; set; } = new();

        public int ItemCount { get; set; }

        public decimal Subtotal { get; set; }
        public string SubtotalText { get; set; } = string.Empty;

        public decimal Shipping { get; set; }
        public string ShippingText { get; set; } = string.Empty;

        public decimal Total { get; set; }
        public string TotalText { get; set; } = string.Empty;

        public decimal FreeShippingThreshold { get; set; }
        public decimal RemainingForFree { get; set; }
        public string RemainingText { get; set; } = string.Empty;
        public int ProgressPercent { get; set; }
    }

    // A discount code a customer can use, shown in the cart and at checkout
    public class OfferDto
    {
        public string Code { get; set; } = string.Empty;
        public string Title { get; set; } = string.Empty;          // "10% off"
        public string? Note { get; set; }                          // the admin's description
        public string? MinimumText { get; set; }                   // "Orders over AED 150.00"
        public decimal? Minimum { get; set; }
        public bool FirstOrderOnly { get; set; }
    }
}
