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
        private const int MaxImages = 8;
        private const long UploadLimit = 40_000_000;   // 8 photos of up to 3 MB, with room to spare

        private readonly CartoraDbContext _db;
        private readonly ImageStorage _images;

        public AdminProductsController(CartoraDbContext db, ImageStorage images)
        {
            _db = db;
            _images = images;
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
            var categories = await CategoriesAsync();
            if (categories.Count == 0)
            {
                TempData["FlashError"] = "Create a category first, then you can add products to it.";
                return RedirectToAction("Index", "AdminCategories");
            }

            return View("Form", new ProductFormViewModel { Categories = categories });
        }

        [HttpPost("Create")]
        [ValidateAntiForgeryToken]
        [RequestSizeLimit(UploadLimit)]
        [RequestFormLimits(MultipartBodyLengthLimit = UploadLimit)]
        public async Task<IActionResult> Create(ProductFormViewModel vm)
        {
            var uploads = await ValidateAsync(vm, null);
            if (!ModelState.IsValid)
            {
                vm.Categories = await CategoriesAsync();
                return View("Form", vm);
            }

            var product = new Product { CreatedAt = DateTime.UtcNow };
            Apply(product, vm);
            product.Slug = await UniqueSlugAsync(string.IsNullOrWhiteSpace(vm.Slug) ? vm.Name : vm.Slug!, null);

            _db.Products.Add(product);
            await ApplyImagesAsync(product, vm, uploads);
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
                .FirstOrDefaultAsync(p => p.Id == id);
            if (product == null) return NotFound();

            var vm = ToForm(product);
            vm.Categories = await CategoriesAsync();
            return View("Form", vm);
        }

        [HttpPost("Edit/{id:int}")]
        [ValidateAntiForgeryToken]
        [RequestSizeLimit(UploadLimit)]
        [RequestFormLimits(MultipartBodyLengthLimit = UploadLimit)]
        public async Task<IActionResult> Edit(int id, ProductFormViewModel vm)
        {
            var product = await _db.Products.Include(p => p.Images).FirstOrDefaultAsync(p => p.Id == id);
            if (product == null) return NotFound();

            var uploads = await ValidateAsync(vm, product);
            if (!ModelState.IsValid)
            {
                vm.Id = id;
                vm.Categories = await CategoriesAsync();
                vm.ExistingImages = ToForm(product).ExistingImages;
                return View("Form", vm);
            }

            Apply(product, vm);
            product.Slug = await UniqueSlugAsync(string.IsNullOrWhiteSpace(vm.Slug) ? vm.Name : vm.Slug!, id);

            var filesToDelete = await ApplyImagesAsync(product, vm, uploads);
            await _db.SaveChangesAsync();

            // Only now (the database is saved) is it safe to remove the old files
            foreach (var path in filesToDelete) _images.Delete(path);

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
            foreach (var path in paths) _images.Delete(path);

            TempData["Flash"] = $"\"{product.Name}\" was deleted.";
            return RedirectToAction(nameof(Index));
        }

        // ===============================================================
        // helpers
        // ===============================================================
        private Task<List<Category>> CategoriesAsync() =>
            _db.Categories.AsNoTracking().OrderBy(c => c.DisplayOrder).ThenBy(c => c.Name).ToListAsync();

        private static void Apply(Product product, ProductFormViewModel vm)
        {
            product.Name = vm.Name.Trim();
            product.Description = string.IsNullOrWhiteSpace(vm.Description) ? null : vm.Description.Trim();
            product.Sku = string.IsNullOrWhiteSpace(vm.Sku) ? null : vm.Sku.Trim();
            product.Brand = string.IsNullOrWhiteSpace(vm.Brand) ? null : vm.Brand.Trim();
            product.Price = vm.Price;
            product.OldPrice = vm.OldPrice;
            product.StockQuantity = vm.StockQuantity;
            product.IsActive = vm.IsActive;
            product.IsFeatured = vm.IsFeatured;
            product.CategoryId = vm.CategoryId;
        }

        private static ProductFormViewModel ToForm(Product p) => new()
        {
            Id = p.Id,
            Name = p.Name,
            Slug = p.Slug,
            Description = p.Description,
            Sku = p.Sku,
            Brand = p.Brand,
            Price = p.Price,
            OldPrice = p.OldPrice,
            StockQuantity = p.StockQuantity,
            IsActive = p.IsActive,
            IsFeatured = p.IsFeatured,
            CategoryId = p.CategoryId,
            ExistingImages = p.Images.OrderBy(i => i.SortOrder)
                .Select(i => new ExistingImage { Id = i.Id, Path = i.ImagePath, Alt = i.AltText }).ToList()
        };

        // Checks the form. Returns the new photos that passed (file + the real type found inside).
        private async Task<List<(IFormFile File, string Ext)>> ValidateAsync(ProductFormViewModel vm, Product? existing)
        {
            if (vm.OldPrice.HasValue && vm.OldPrice.Value <= vm.Price)
                ModelState.AddModelError(nameof(vm.OldPrice), "The old price must be higher than the price, or leave it empty.");

            if (!await _db.Categories.AnyAsync(c => c.Id == vm.CategoryId))
                ModelState.AddModelError(nameof(vm.CategoryId), "Please choose a category.");

            var good = new List<(IFormFile File, string Ext)>();
            var files = (vm.NewImages ?? new List<IFormFile>()).Where(f => f != null && f.Length > 0).ToList();

            var keeping = existing == null
                ? 0
                : existing.Images.Count(i => !vm.DeleteImageIds.Contains(i.Id) && i.ImagePath != DbSeeder.PlaceholderImage);

            if (keeping + files.Count > MaxImages)
            {
                ModelState.AddModelError(nameof(vm.NewImages), $"A product can have up to {MaxImages} photos (you would have {keeping + files.Count}).");
            }
            else
            {
                foreach (var file in files)
                {
                    var (ext, error) = await _images.InspectAsync(file);
                    if (error != null) ModelState.AddModelError(nameof(vm.NewImages), error);
                    else good.Add((file, ext!));
                }
            }
            return good;
        }

        // Deletes ticked photos, applies the drag order, adds new photos.
        // Returns the file paths to remove from disk AFTER the database is saved.
        private async Task<List<string>> ApplyImagesAsync(Product product, ProductFormViewModel vm,
                                                          List<(IFormFile File, string Ext)> uploads)
        {
            var filesToDelete = new List<string>();

            // 1. photos the admin ticked "Delete" on
            foreach (var img in product.Images.Where(i => vm.DeleteImageIds.Contains(i.Id)).ToList())
            {
                product.Images.Remove(img);
                _db.ProductImages.Remove(img);
                filesToDelete.Add(img.ImagePath);
            }

            // 2. the order the admin arranged (anything missing from the list goes last)
            var ordered = new List<ProductImage>();
            foreach (var id in vm.ImageIds)
            {
                var img = product.Images.FirstOrDefault(i => i.Id == id);
                if (img != null && !ordered.Contains(img)) ordered.Add(img);
            }
            foreach (var img in product.Images.OrderBy(i => i.SortOrder))
                if (!ordered.Contains(img)) ordered.Add(img);

            // 3. new photos go at the end
            var n = ordered.Count;
            foreach (var (file, ext) in uploads)
            {
                var path = await _images.SaveAsync(file, ext, "products", product.Slug);
                var img = new ProductImage { ImagePath = path, AltText = $"{product.Name}, photo {++n}" };
                product.Images.Add(img);
                ordered.Add(img);
            }

            // 4. once there is a real photo, the "photo coming soon" placeholder goes away
            if (ordered.Any(i => i.ImagePath != DbSeeder.PlaceholderImage))
            {
                foreach (var ph in ordered.Where(i => i.ImagePath == DbSeeder.PlaceholderImage).ToList())
                {
                    ordered.Remove(ph);
                    product.Images.Remove(ph);
                    if (ph.Id != 0) _db.ProductImages.Remove(ph);
                }
            }

            // 5. final numbering: the first photo is the main one
            for (var i = 0; i < ordered.Count; i++)
            {
                ordered[i].SortOrder = i;
                ordered[i].IsPrimary = i == 0;
            }

            return filesToDelete;
        }

        // Makes sure two products never share a web address
        private async Task<string> UniqueSlugAsync(string wanted, int? ignoreId)
        {
            var baseSlug = Slug.Make(wanted);
            var candidate = baseSlug;
            var n = 2;
            while (await _db.Products.AnyAsync(p => p.Slug == candidate && p.Id != ignoreId))
                candidate = $"{baseSlug}-{n++}";
            return candidate;
        }
    }
}