using System.Diagnostics;
using Cartora.Data;
using Cartora.Models;
using Cartora.ViewModels;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Cartora.Controllers
{
    public class HomeController : Controller
    {
        private readonly CartoraDbContext _db;

        public HomeController(CartoraDbContext db)
        {
            _db = db;
        }

        public async Task<IActionResult> Index()
        {
            var activeProducts = _db.Products
                .AsNoTracking()
                .Include(p => p.Images)
                .Where(p => p.IsActive);

            var categories = await _db.Categories
                .AsNoTracking()
                .Where(c => c.IsActive)
                .OrderBy(c => c.DisplayOrder)
                .Include(c => c.Products.Where(p => p.IsActive))
                    .ThenInclude(p => p.Images)
                .ToListAsync();

            var vm = new HomeViewModel
            {
                // Each category tile uses its own picture, or the first product's picture
                Categories = categories.Select(c => new CategoryTile
                {
                    Name = c.Name,
                    Slug = c.Slug,
                    ProductCount = c.Products.Count,
                    ImagePath = c.ImagePath ?? c.Products
                        .SelectMany(p => p.Images)
                        .OrderByDescending(i => i.IsPrimary)
                        .ThenBy(i => i.SortOrder)
                        .Select(i => i.ImagePath)
                        .FirstOrDefault()
                }).ToList(),

                Featured = await activeProducts
                    .Where(p => p.IsFeatured)
                    .OrderByDescending(p => p.CreatedAt)
                    .Take(8).ToListAsync(),

                NewArrivals = await activeProducts
                    .OrderByDescending(p => p.CreatedAt)
                    .Take(8).ToListAsync(),

                OnSale = await activeProducts
                    .Where(p => p.OldPrice != null && p.OldPrice > p.Price)
                    .Take(8).ToListAsync(),

                Brands = await _db.Products
                    .Where(p => p.IsActive && p.Brand != null)
                    .Select(p => p.Brand!)
                    .Distinct()
                    .OrderBy(b => b)
                    .ToListAsync()
            };

            return View(vm);
        }

        // Shown for 404 (page not found), 429 (too many requests) and other errors
        public IActionResult Status(int code = 404)
        {
            // Only real error codes are accepted
            if (code < 400 || code > 599) code = 404;

            Response.StatusCode = code;
            ViewData["Code"] = code;
            return View();
        }

        [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
        public IActionResult Error()
        {
            return View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
        }
    }
}