using Cartora.Models;

namespace Cartora.Services
{
    public static class OrderDisplay
    {
        public static string StatusLabel(OrderStatus s) => s switch
        {
            OrderStatus.Pending => "Placed",
            OrderStatus.Confirmed => "Confirmed",
            OrderStatus.Shipped => "Shipped",
            OrderStatus.Delivered => "Delivered",
            OrderStatus.Cancelled => "Cancelled",
            _ => s.ToString()
        };

        public static string StatusClass(OrderStatus s) => s switch
        {
            OrderStatus.Pending => "st-pending",
            OrderStatus.Confirmed => "st-confirmed",
            OrderStatus.Shipped => "st-shipped",
            OrderStatus.Delivered => "st-delivered",
            OrderStatus.Cancelled => "st-cancelled",
            _ => ""
        };

        // Position on the progress tracker (-1 = cancelled, not on the tracker)
        public static int StepIndex(OrderStatus s) => s switch
        {
            OrderStatus.Pending => 0,
            OrderStatus.Confirmed => 1,
            OrderStatus.Shipped => 2,
            OrderStatus.Delivered => 3,
            _ => -1
        };

        public static string PaymentMethodLabel(PaymentMethod m)
            => m == PaymentMethod.Card ? "Credit / debit card" : "Cash on delivery";

        public static string PaymentLabel(Order o)
        {
            if (o.Status == OrderStatus.Cancelled) return "Cancelled";

            if (o.PaymentMethod == PaymentMethod.Card)
            {
                return o.PaymentStatus switch
                {
                    Models.PaymentStatus.Paid => "Paid",
                    Models.PaymentStatus.Failed => "Payment failed",
                    Models.PaymentStatus.Refunded => "Refunded",
                    _ => "Awaiting payment"
                };
            }

            return o.PaymentStatus == Models.PaymentStatus.Paid ? "Paid (cash received)" : "Pay on delivery";
        }

        // The big word printed on the receipt
        public static string Stamp(Order o)
        {
            if (o.Status == OrderStatus.Cancelled) return "CANCELLED";
            if (o.PaymentStatus == Models.PaymentStatus.Refunded) return "REFUNDED";
            if (o.PaymentStatus == Models.PaymentStatus.Paid) return "PAID";
            return o.PaymentMethod == PaymentMethod.Card ? "AWAITING PAYMENT" : "PAY ON DELIVERY";
        }

        public static string StampClass(Order o)
        {
            if (o.Status == OrderStatus.Cancelled || o.PaymentStatus == Models.PaymentStatus.Refunded) return "bad";
            if (o.PaymentStatus == Models.PaymentStatus.Paid) return "ok";
            return "due";
        }

        // Dates are saved in UTC. These two let the browser show the visitor's local time.
        public static string Iso(DateTime utc)
            => DateTime.SpecifyKind(utc, DateTimeKind.Utc).ToString("o");

        public static string UtcText(DateTime utc)
            => DateTime.SpecifyKind(utc, DateTimeKind.Utc).ToString("d MMM yyyy, HH:mm") + " UTC";
    }
}