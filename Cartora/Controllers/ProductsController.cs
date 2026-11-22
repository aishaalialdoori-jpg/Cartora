using Cartora.Data;
using Cartora.Services;
using Cartora.ViewModels;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Cartora.Controllers
{
    public class ProductsController : Controller
    {
        private const int PageSize = 8;   // products per page (change later if you like)
        private readonly CartoraDbContext _db;
        private readonly BuyerContext _buyer;

        public ProductsController(CartoraDbContext db, BuyerContext buyer)
        {
            _db = db;
            _buyer = buyer;
        }

        // /Products?q=shirt&category=mens-fashion&min=50&max=200&sale=true&sort=price-asc&page=2
        public async Task<IActionResult> Index(
            string? q, string? category, string? sort,
            decimal? min, decimal? max, string? brand = null, string? size = null, string? material = null,
            bool sale = false, int page = 1)
        {
            var query = _db.Products
                .AsNoTracking()
                .Include(p => p.Images)
                .Include(p => p.Category)
                .Where(p => p.IsActive && p.IsApproved);

            // Search in name, brand and description
            if (!string.IsNullOrWhiteSpace(q))
            {
                var term = q.Trim();
                query = query.Where(p =>
                    p.Name.Contains(term) ||
                    (p.Brand != null && p.Brand.Contains(term)) ||
                    (p.Description != null && p.Description.Contains(term)));
            }

            string? categoryName = null;
            if (!string.IsNullOrWhiteSpace(category))
            {
                query = query.Where(p => p.Category!.Slug == category);
                categoryName = await _db.Categories
                    .Where(c => c.Slug == category)
                    .Select(c => c.Name)
                    .FirstOrDefaultAsync();
            }

            if (sale)
                query = query.Where(p => p.OldPrice != null && p.OldPrice > p.Price);

            if (!string.IsNullOrWhiteSpace(brand))
                query = query.Where(p => p.Brand == brand);

            if (!string.IsNullOrWhiteSpace(material))
                query = query.Where(p => p.Material == material);

            if (!string.IsNullOrWhiteSpace(size))
                query = query.Where(p => p.Sizes.Any(s => s.Name == size && s.IsAvailable && s.StockQuantity > 0));

            if (min.HasValue) query = query.Where(p => p.Price >= min.Value);
            if (max.HasValue) query = query.Where(p => p.Price <= max.Value);

            sort = string.IsNullOrWhiteSpace(sort) ? "featured" : sort;
            query = sort switch
            {
                "price-asc" => query.OrderBy(p => p.Price),
                "price-desc" => query.OrderByDescending(p => p.Price),
                "newest" => query.OrderByDescending(p => p.CreatedAt),
                "name" => query.OrderBy(p => p.Name),
                _ => query.OrderByDescending(p => p.IsFeatured).ThenByDescending(p => p.CreatedAt)
            };

            var totalCount = await query.CountAsync();
            var totalPages = Math.Max(1, (int)Math.Ceiling(totalCount / (double)PageSize));
            page = Math.Min(Math.Max(1, page), totalPages);

            var products = await query
                .Skip((page - 1) * PageSize)
                .Take(PageSize)
                .ToListAsync();

            var vm = new ProductListViewModel
            {
                Products = products,
                Categories = await _db.Categories
                    .AsNoTracking()
                    .Where(c => c.IsActive)
                    .OrderBy(c => c.DisplayOrder)
                    .ToListAsync(),
                Query = q,
                Category = category,
                CategoryName = categoryName,
                Sort = sort,
                MinPrice = min,
                MaxPrice = max,
                OnSale = sale,
                Brand = brand,
                Size = size,
                Material = material,
                Brands = await _db.Products.AsNoTracking()
                    .Where(p => p.IsActive && p.IsApproved && p.Brand != null)
                    .Select(p => p.Brand!).Distinct().OrderBy(b => b).ToListAsync(),
                Materials = await _db.Products.AsNoTracking()
                    .Where(p => p.IsActive && p.IsApproved && p.Material != null)
                    .Select(p => p.Material!).Distinct().OrderBy(m => m).ToListAsync(),
                SizeOptions = await _db.ProductSizes.AsNoTracking()
                    .Where(s => s.IsAvailable && s.StockQuantity > 0 && s.Product!.IsActive && s.Product.IsApproved)
                    .Select(s => s.Name).Distinct().OrderBy(n => n).ToListAsync(),
                Page = page,
                TotalPages = totalPages,
                TotalCount = totalCount
            };

            return View(vm);
        }
        // /Products/Details/floral-summer-dress
        public async Task<IActionResult> Details(string id)
        {
            var product = await _db.Products
                .AsNoTracking()
                .Include(p => p.Images)
                .Include(p => p.Category)
                .Include(p => p.Sizes)
                .FirstOrDefaultAsync(p => p.Slug == id && p.IsActive && p.IsApproved);

            if (product == null)
                return NotFound();

            // "You may also like": same category first, then fill up with featured items
            var related = await _db.Products
                .AsNoTracking()
                .Include(p => p.Images)
                .Where(p => p.IsActive && p.IsApproved && p.Id != product.Id && p.CategoryId == product.CategoryId)
                .OrderByDescending(p => p.IsFeatured)
                .Take(4)
                .ToListAsync();

            if (related.Count < 4)
            {
                var skipIds = related.Select(r => r.Id).Append(product.Id).ToList();
                var extra = await _db.Products
                    .AsNoTracking()
                    .Include(p => p.Images)
                    .Where(p => p.IsActive && p.IsApproved && !skipIds.Contains(p.Id))
                    .OrderByDescending(p => p.IsFeatured)
                    .Take(4 - related.Count)
                    .ToListAsync();
                related.AddRange(extra);
            }

            return View(new ProductDetailsViewModel
            {
                Product = product,
                Related = related,
                ShowWholesale = await _buyer.IsWholesaleAsync() && product.WholesalePrice.HasValue
            });
        }
    }
}