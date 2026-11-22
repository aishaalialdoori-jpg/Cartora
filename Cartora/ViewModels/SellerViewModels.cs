using Cartora.Models;

namespace Cartora.ViewModels
{
    public class SellerDashboardViewModel
    {
        public int TotalProducts { get; set; }
        public int LiveProducts { get; set; }
        public int WaitingApproval { get; set; }

        // Order lines that are paid (or cash on delivery) and not shipped yet
        public int ToShip { get; set; }
        public int Shipped { get; set; }

        // Value of the items already shipped
        public decimal Earned { get; set; }

        public List<OrderItem> Recent { get; set; } = new();
    }
}