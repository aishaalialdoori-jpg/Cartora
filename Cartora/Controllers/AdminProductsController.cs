using Cartora.Data;
using Cartora.Models;
using Cartora.Services;
using Cartora.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Cartora.Controllers
{
    [Authorize(Roles = "Admin")]
    [Route("Admin/Products")]
    public class AdminProductsController : Controller
    {
        private const int PageSize = 15;
        private const long UploadLimit = 40_000_000;   // 8 photos of up to 3 MB, with room to spare

        private readonly CartoraDbContext _db;
        private readonly ProductEditor _editor;

        public AdminProductsController(CartoraDbContext db, ProductEditor editor)
        {
            _db = db;
            _editor = editor;
        }

        // ---------------------------------------------------------------
        // LIST
        // ---------------------------------------------------------------
        [HttpGet("")]
        public async Task<IActionResult> Index(string? q, int? category, string? status, int page = 1)
        {
            var query = _db.Products
                .AsNoTracking()
                .Include(p => p.Images)
                .Include(p => p.Category)
                .AsQueryable();

            if (!string.IsNullOrWhiteSpace(q))
            {
                var term = q.Trim();
                query = query.Where(p => p.Name.Contains(term)
                    || (p.Sku != null && p.Sku.Contains(term))
                    || (p.Brand != null && p.Brand.Contains(term)));
            }

            if (category.HasValue) query = query.Where(p => p.CategoryId == category.Value);

            query = status switch
            {
                "active" => query.Where(p => p.IsActive),
                "hidden" => query.Where(p => !p.IsActive),
                "low" => query.Where(p => p.StockQuantity > 0 && p.StockQuantity <= 5),
                "pending" => query.Where(p => !p.IsApproved),
                "out" => query.Where(p => p.StockQuantity <= 0),
                _ => query
            };

            var total = await query.CountAsync();
            var pages = Math.Max(1, (int)Math.Ceiling(total / (double)PageSize));
            page = Math.Min(Math.Max(1, page), pages);

            var products = await query
                .OrderByDescending(p => p.Id)
                .Skip((page - 1) * PageSize)
                .Take(PageSize)
                .ToListAsync();

            return View(new AdminProductListViewModel
            {
                Products = products,
                Categories = await _db.Categories.AsNoTracking().OrderBy(c => c.DisplayOrder).ToListAsync(),
                Q = q,
                Category = category,
                Status = status,
                Page = page,
                TotalPages = pages,
                TotalCount = total
            });
        }

        // ---------------------------------------------------------------
        // CREATE
        // ---------------------------------------------------------------
        [HttpGet("Create")]
        public async Task<IActionResult> Create()
        {
            var categories = await _editor.CategoriesAsync();
            if (categories.Count == 0)
            {
                TempData["FlashError"] = "Create a category first, then you can add products to it.";
                return RedirectToAction("Index", "AdminCategories");
            }

            return View("Form", new ProductFormViewModel { Categories = categories, Sizes = ProductEditor.BlankSizes() });
        }

        [HttpPost("Create")]
        [ValidateAntiForgeryToken]
        [RequestSizeLimit(UploadLimit)]
        [RequestFormLimits(MultipartBodyLengthLimit = UploadLimit)]
        public async Task<IActionResult> Create(ProductFormViewModel vm)
        {
            var uploads = await _editor.ValidateAsync(ModelState, vm, null, adminFields: true);
            if (!ModelState.IsValid)
            {
                vm.Categories = await _editor.CategoriesAsync();
                return View("Form", vm);
            }

            var product = new Product { CreatedAt = DateTime.UtcNow };
            _editor.Apply(product, vm, adminFields: true);
            product.Slug = await _editor.UniqueSlugAsync(string.IsNullOrWhiteSpace(vm.Slug) ? vm.Name : vm.Slug!, null);

            _db.Products.Add(product);
            await _editor.ApplyImagesAsync(product, vm, uploads);
            await _db.SaveChangesAsync();

            TempData["Flash"] = $"\"{product.Name}\" was created. You can drag its photos into order below.";
            return RedirectToAction(nameof(Edit), new { id = product.Id });
        }

        // ---------------------------------------------------------------
        // EDIT
        // ---------------------------------------------------------------
        [HttpGet("Edit/{id:int}")]
        public async Task<IActionResult> Edit(int id)
        {
            var product = await _db.Products.AsNoTracking()
                .Include(p => p.Images)
                .Include(p => p.Sizes)
                .FirstOrDefaultAsync(p => p.Id == id);
            if (product == null) return NotFound();

            var vm = ProductEditor.ToForm(product);
            if (vm.Sizes.Count == 0) vm.Sizes = ProductEditor.BlankSizes();
            vm.Categories = await _editor.CategoriesAsync();
            return View("Form", vm);
        }

        [HttpPost("Edit/{id:int}")]
        [ValidateAntiForgeryToken]
        [RequestSizeLimit(UploadLimit)]
        [RequestFormLimits(MultipartBodyLengthLimit = UploadLimit)]
        public async Task<IActionResult> Edit(int id, ProductFormViewModel vm)
        {
            var product = await _db.Products.Include(p => p.Images).Include(p => p.Sizes).FirstOrDefaultAsync(p => p.Id == id);
            if (product == null) return NotFound();

            var uploads = await _editor.ValidateAsync(ModelState, vm, product, adminFields: true);
            if (!ModelState.IsValid)
            {
                vm.Id = id;
                vm.Categories = await _editor.CategoriesAsync();
                var fresh = ProductEditor.ToForm(product);
                vm.ExistingImages = fresh.ExistingImages;
                return View("Form", vm);
            }

            _editor.Apply(product, vm, adminFields: true);
            product.Slug = await _editor.UniqueSlugAsync(string.IsNullOrWhiteSpace(vm.Slug) ? vm.Name : vm.Slug!, id);

            var filesToDelete = await _editor.ApplyImagesAsync(product, vm, uploads);
            await _db.SaveChangesAsync();

            // Only now (the database is saved) is it safe to remove the old files
            foreach (var path in filesToDelete) _editor.DeleteFile(path);

            TempData["Flash"] = $"\"{product.Name}\" was saved.";
            return RedirectToAction(nameof(Edit), new { id });
        }

        // ---------------------------------------------------------------
        // SHOW / HIDE in the store
        // ---------------------------------------------------------------
        [HttpPost("Toggle/{id:int}")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Toggle(int id)
        {
            var product = await _db.Products.FirstOrDefaultAsync(p => p.Id == id);
            if (product == null) return NotFound();

            product.IsActive = !product.IsActive;
            await _db.SaveChangesAsync();

            TempData["Flash"] = product.IsActive
                ? $"\"{product.Name}\" is now shown in the store."
                : $"\"{product.Name}\" is now hidden from the store.";
            return RedirectToAction(nameof(Index));
        }

        // ---------------------------------------------------------------
        // APPROVE a seller's product (it then appears in the shop)
        // ---------------------------------------------------------------
        [HttpPost("Approve/{id:int}")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Approve(int id)
        {
            var product = await _db.Products.FirstOrDefaultAsync(p => p.Id == id);
            if (product == null) return NotFound();

            product.IsApproved = true;
            await _db.SaveChangesAsync();

            TempData["Flash"] = $"\"{product.Name}\" is approved and now shown in the store.";
            return RedirectToAction(nameof(Index));
        }

        // ---------------------------------------------------------------
        // DELETE
        // ---------------------------------------------------------------
        [HttpPost("Delete/{id:int}")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Delete(int id)
        {
            var product = await _db.Products.Include(p => p.Images).FirstOrDefaultAsync(p => p.Id == id);
            if (product == null) return NotFound();

            // A product that was ordered must stay in the database, or old orders would break
            if (await _db.OrderItems.AnyAsync(i => i.ProductId == id))
            {
                product.IsActive = false;
                await _db.SaveChangesAsync();
                TempData["Flash"] = $"\"{product.Name}\" has been ordered before, so it can't be deleted (that would damage order history). It was hidden from the store instead.";
                return RedirectToAction(nameof(Index));
            }

            var paths = product.Images.Select(i => i.ImagePath).ToList();
            _db.Products.Remove(product);
            await _db.SaveChangesAsync();
            foreach (var path in paths) _editor.DeleteFile(path);

            TempData["Flash"] = $"\"{product.Name}\" was deleted.";
            return RedirectToAction(nameof(Index));
        }
    }
}
