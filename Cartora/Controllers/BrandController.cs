using Cartora.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Cartora.Controllers
{
    public class BrandsController : Controller
    {
        private readonly CartoraDbContext _db;

        public BrandsController(CartoraDbContext db)
        {
            _db = db;
        }

        // A clear A to Z list of every brand we sell, with how many products each has
        [HttpGet("/Brands")]
        public async Task<IActionResult> Index()
        {
            var brands = await _db.Products.AsNoTracking()
                .Where(p => p.IsActive && p.IsApproved && p.Brand != null && p.Brand != "")
                .GroupBy(p => p.Brand!)
                .Select(g => new { Name = g.Key, Count = g.Count() })
                .OrderBy(b => b.Name)
                .ToListAsync();

            return View(brands.Select(b => (b.Name, b.Count)).ToList());
        }
    }
}
