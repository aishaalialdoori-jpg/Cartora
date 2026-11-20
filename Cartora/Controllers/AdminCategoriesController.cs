using Cartora.Data;
using Cartora.Models;
using Cartora.Services;
using Cartora.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Internal;
using static System.Collections.Specialized.BitVector32;
using static System.Net.Mime.MediaTypeNames;

namespace Cartora.Controllers
{
    [Authorize(Roles = "Admin")]
    [Route("Admin/Categories")]
    public class AdminCategoriesController : Controller
    {
        private readonly CartoraDbContext _db;
        private readonly ImageStorage _images;

        public AdminCategoriesController(CartoraDbContext db, ImageStorage images)
        {
            _db = db;
            _images = images;
        }

        [HttpGet("")]
        public async Task<IActionResult> Index()
        {
            var rows = await _db.Categories
                .AsNoTracking()
                .OrderBy(c => c.DisplayOrder).ThenBy(c => c.Name)
                .Select(c => new CategoryRow { Category = c, ProductCount = c.Products.Count })
                .ToListAsync();

            return View(rows);
        }

        // ---------------- create ----------------
        [HttpGet("Create")]
        public async Task<IActionResult> Create()
        {
            var next = (await _db.Categories.MaxAsync(c => (int?)c.DisplayOrder) ?? 0) + 1;
            return View("Form", new CategoryFormViewModel { DisplayOrder = next });
        }

        [HttpPost("Create")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(CategoryFormViewModel vm)
        {
            string? ext = null;
            if (vm.NewImage != null && vm.NewImage.Length > 0)
            {
                var (e, error) = await _images.InspectAsync(vm.NewImage);
                if (error != null) ModelState.AddModelError(nameof(vm.NewImage), error);
                ext = e;
            }
            if (!ModelState.IsValid) return View("Form", vm);

            var category = new Category
            {
                Name = vm.Name.Trim(),
                Slug = await UniqueSlugAsync(string.IsNullOrWhiteSpace(vm.Slug) ? vm.Name : vm.Slug!, null),
                DisplayOrder = vm.DisplayOrder,
                IsActive = vm.IsActive
            };

            if (ext != null)
                category.ImagePath = await _images.SaveAsync(vm.NewImage!, ext, "categories", category.Slug);

            _db.Categories.Add(category);
            await _db.SaveChangesAsync();

            TempData["Flash"] = $"Category \"{category.Name}\" was created.";
            return RedirectToAction(nameof(Index));
        }

        // ---------------- edit ----------------
        [HttpGet("Edit/{id:int}")]
        public async Task<IActionResult> Edit(int id)
        {
            var c = await _db.Categories.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id);
            if (c == null) return NotFound();

            return View("Form", new CategoryFormViewModel
            {
                Id = c.Id,
                Name = c.Name,
                Slug = c.Slug,
                DisplayOrder = c.DisplayOrder,
                IsActive = c.IsActive,
                ImagePath = c.ImagePath
            });
        }

        [HttpPost("Edit/{id:int}")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(int id, CategoryFormViewModel vm)
        {
            var category = await _db.Categories.FirstOrDefaultAsync(x => x.Id == id);
            if (category == null) return NotFound();

            string? ext = null;
            if (vm.NewImage != null && vm.NewImage.Length > 0)
            {
                var (e, error) = await _images.InspectAsync(vm.NewImage);
                if (error != null) ModelState.AddModelError(nameof(vm.NewImage), error);
                ext = e;
            }
            if (!ModelState.IsValid)
            {
                vm.Id = id;
                vm.ImagePath = category.ImagePath;
                return View("Form", vm);
            }

            category.Name = vm.Name.Trim();
            category.Slug = await UniqueSlugAsync(string.IsNullOrWhiteSpace(vm.Slug) ? vm.Name : vm.Slug!, id);
            category.DisplayOrder = vm.DisplayOrder;
            category.IsActive = vm.IsActive;

            var oldImage = category.ImagePath;
            if (ext != null)
            {
                category.ImagePath = await _images.SaveAsync(vm.NewImage!, ext, "categories", category.Slug);
            }
            else if (vm.RemoveImage)
            {
                category.ImagePath = null;
            }

            await _db.SaveChangesAsync();

            if (oldImage != category.ImagePath) _images.Delete(oldImage);

            TempData["Flash"] = $"Category \"{category.Name}\" was saved.";
            return RedirectToAction(nameof(Index));
        }

        // ---------------- delete ----------------
        [HttpPost("Delete/{id:int}")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Delete(int id)
        {
            var category = await _db.Categories.Include(c => c.Products).FirstOrDefaultAsync(c => c.Id == id);
            if (category == null) return NotFound();

            if (category.Products.Any())
            {
                TempData["FlashError"] = $"\"{category.Name}\" still has {category.Products.Count} product(s). Move or delete them first, or just switch the category off.";
                return RedirectToAction(nameof(Index));
            }

            var image = category.ImagePath;
            _db.Categories.Remove(category);
            await _db.SaveChangesAsync();
            _images.Delete(image);

            TempData["Flash"] = $"Category \"{category.Name}\" was deleted.";
            return RedirectToAction(nameof(Index));
        }

        // Makes sure two categories never share a web address
        private async Task<string> UniqueSlugAsync(string wanted, int? ignoreId)
        {
            var baseSlug = Slug.Make(wanted);
            var candidate = baseSlug;
            var n = 2;
            while (await _db.Categories.AnyAsync(c => c.Slug == candidate && c.Id != ignoreId))
                candidate = $"{baseSlug}-{n++}";
            return candidate;
        }
    }
}