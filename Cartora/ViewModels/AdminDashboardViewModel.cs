using Cartora.Models;

namespace Cartora.ViewModels
{
    public class DayTotal
    {
        public DateTime Day { get; set; }
        public decimal Total { get; set; }
        public int Orders { get; set; }
    }

    public class TopProduct
    {
        public string Name { get; set; } = string.Empty;
        public int Qty { get; set; }
        public decimal Revenue { get; set; }
    }

    public class AdminDashboardViewModel
    {
        public decimal SalesToday { get; set; }
        public int OrdersToday { get; set; }
        public decimal Sales30 { get; set; }
        public int Orders30 { get; set; }
        public int ToProcess { get; set; }
        public int Customers { get; set; }
        public int ActiveProducts { get; set; }

        public List<DayTotal> Last7 { get; set; } = new();
        public List<Product> LowStock { get; set; } = new();
        public List<Order> RecentOrders { get; set; } = new();
        public List<TopProduct> TopProducts { get; set; } = new();
    }
}