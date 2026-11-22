using Cartora.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Cartora.Controllers
{
    // The wishlist lives in the visitor's browser (like the cart). The page asks the server
    // for the current details (name, price, stock) of the saved products.
    public class WishlistController : Controller
    {
        private readonly CartoraDbContext _db;

        public WishlistController(CartoraDbContext db)
        {
            _db = db;
        }

        [HttpGet("/Wishlist")]
        public IActionResult Index() => View();

        [HttpPost("/Wishlist/Items")]
        public async Task<IActionResult> Items([FromBody] List<int>? ids)
        {
            var wanted = (ids ?? new List<int>()).Where(i => i > 0).Distinct().Take(100).ToList();

            var products = await _db.Products.AsNoTracking()
                .Include(p => p.Images)
                .Where(p => wanted.Contains(p.Id) && p.IsActive && p.IsApproved)
                .ToListAsync();

            return PartialView("_WishlistCards", products);
        }
    }
}
