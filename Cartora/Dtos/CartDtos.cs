namespace Cartora.Dtos
{
    // What the browser sends: just product number and quantity
    public class CartLineRequest
    {
        public int Id { get; set; }
        public int Qty { get; set; }
    }

    // One row in the cart, with real data from the database
    public class CartLineDto
    {
        public int Id { get; set; }
        public string Slug { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string? Brand { get; set; }
        public string Image { get; set; } = string.Empty;
        public decimal Price { get; set; }
        public string PriceText { get; set; } = string.Empty;
        public int Stock { get; set; }
        public int Qty { get; set; }
        public decimal LineTotal { get; set; }
        public string LineTotalText { get; set; } = string.Empty;
    }

    // The whole cart
    public class CartSummaryDto
    {
        public List<CartLineDto> Lines { get; set; } = new();
        public List<int> RemovedIds { get; set; } = new();
        public List<string> Messages { get; set; } = new();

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
}