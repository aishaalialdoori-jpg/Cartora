using Cartora.Data;
using Cartora.Models;
using Cartora.Services;
using Cartora.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Cartora.Controllers
{
    // Part 15 (C2C): approved sellers list and manage their own products.
    // A seller can only ever see and change products with their own SellerId.
    [Authorize(Roles = "Seller")]
    [Route("Seller/Products")]
    public class SellerProductsController : Controller
    {
        private const long UploadLimit = 40_000_000;

        private readonly CartoraDbContext _db;
        private readonly ProductEditor _editor;
        private readonly UserManager<ApplicationUser> _users;

        public SellerProductsController(CartoraDbContext db, ProductEditor editor, UserManager<ApplicationUser> users)
        {
            _db = db;
            _editor = editor;
            _users = users;
        }

        private string UserId => _users.GetUserId(User)!;

        // ---------------------------------------------------------------
        // The seller's home page: numbers and what to do next
        // ---------------------------------------------------------------
        [HttpGet("~/Seller")]
        public async Task<IActionResult> Dashboard()
        {
            var id = UserId;
            var products = _db.Products.AsNoTracking().Where(p => p.SellerId == id);
            var lines = _db.OrderItems.AsNoTracking()
                .Where(i => i.Product!.SellerId == id && i.Order!.Status != OrderStatus.Cancelled);

            var vm = new SellerDashboardViewModel
            {
                TotalProducts = await products.CountAsync(),
                LiveProducts = await products.CountAsync(p => p.IsApproved && p.IsActive),
                WaitingApproval = await products.CountAsync(p => !p.IsApproved),
                ToShip = await lines.CountAsync(i => i.ShippedAt == null
                    && (i.Order!.PaymentMethod == PaymentMethod.CashOnDelivery || i.Order.PaymentStatus == PaymentStatus.Paid)),
                Shipped = await lines.CountAsync(i => i.ShippedAt != null),
                Earned = await lines.Where(i => i.ShippedAt != null).SumAsync(i => (decimal?)(i.UnitPrice * i.Quantity)) ?? 0m,
                Recent = await _db.OrderItems.AsNoTracking()
                    .Include(i => i.Order)
                    .Where(i => i.Product!.SellerId == id && i.Order!.Status != OrderStatus.Cancelled)
                    .OrderByDescending(i => i.Order!.CreatedAt)
                    .Take(5)
                    .ToListAsync()
            };
            return View(vm);
        }

        // ---------------------------------------------------------------
        [HttpGet("")]
        public async Task<IActionResult> Index()
        {
            var id = UserId;
            var products = await _db.Products.AsNoTracking()
                .Include(p => p.Images)
                .Where(p => p.SellerId == id)
                .OrderByDescending(p => p.Id)
                .ToListAsync();
            return View(products);
        }

        // ---------------------------------------------------------------
        [HttpGet("Create")]
        public async Task<IActionResult> Create()
        {
            return View("Form", new ProductFormViewModel
            {
                Categories = await _editor.CategoriesAsync(),
                Sizes = ProductEditor.BlankSizes()
            });
        }

        [HttpPost("Create")]
        [ValidateAntiForgeryToken]
        [RequestSizeLimit(UploadLimit)]
        [RequestFormLimits(MultipartBodyLengthLimit = UploadLimit)]
        public async Task<IActionResult> Create(ProductFormViewModel vm)
        {
            var uploads = await _editor.ValidateAsync(ModelState, vm, null, adminFields: false);
            if (!ModelState.IsValid)
            {
                vm.Categories = await _editor.CategoriesAsync();
                return View("Form", vm);
            }

            var product = new Product
            {
                CreatedAt = DateTime.UtcNow,
                SellerId = UserId,
                IsApproved = false          // the store checks it before it appears
            };
            _editor.Apply(product, vm, adminFields: false);
            product.Slug = await _editor.UniqueSlugAsync(vm.Name, null);

            _db.Products.Add(product);
            await _editor.ApplyImagesAsync(product, vm, uploads);
            await _db.SaveChangesAsync();

            TempData["Saved"] = $"\"{product.Name}\" was sent to the store for approval. It appears in the shop once it is approved.";
            return RedirectToAction(nameof(Index));
        }

        // ---------------------------------------------------------------
        [HttpGet("Edit/{id:int}")]
        public async Task<IActionResult> Edit(int id)
        {
            var uid = UserId;
            var product = await _db.Products.AsNoTracking()
                .Include(p => p.Images).Include(p => p.Sizes)
                .FirstOrDefaultAsync(p => p.Id == id && p.SellerId == uid);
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
            var uid = UserId;
            var product = await _db.Products.Include(p => p.Images).Include(p => p.Sizes)
                .FirstOrDefaultAsync(p => p.Id == id && p.SellerId == uid);
            if (product == null) return NotFound();

            var uploads = await _editor.ValidateAsync(ModelState, vm, product, adminFields: false);
            if (!ModelState.IsValid)
            {
                vm.Id = id;
                vm.Categories = await _editor.CategoriesAsync();
                vm.ExistingImages = ProductEditor.ToForm(product).ExistingImages;
                return View("Form", vm);
            }

            _editor.Apply(product, vm, adminFields: false);
            product.Slug = await _editor.UniqueSlugAsync(string.IsNullOrWhiteSpace(vm.Slug) ? vm.Name : vm.Slug!, id);

            var filesToDelete = await _editor.ApplyImagesAsync(product, vm, uploads);
            await _db.SaveChangesAsync();
            foreach (var path in filesToDelete) _editor.DeleteFile(path);

            TempData["Saved"] = $"\"{product.Name}\" was saved.";
            return RedirectToAction(nameof(Index));
        }

        // ---------------------------------------------------------------
        // Hide / show one of my own products
        // ---------------------------------------------------------------
        [HttpPost("Toggle/{id:int}")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Toggle(int id)
        {
            var uid = UserId;
            var product = await _db.Products.FirstOrDefaultAsync(p => p.Id == id && p.SellerId == uid);
            if (product == null) return NotFound();

            product.IsActive = !product.IsActive;
            await _db.SaveChangesAsync();
            return RedirectToAction(nameof(Index));
        }

        // ---------------------------------------------------------------
        // Orders that contain my products (what I need to ship)
        // ---------------------------------------------------------------
        [HttpGet("Orders")]
        public async Task<IActionResult> Orders()
        {
            var uid = UserId;
            var lines = await _db.OrderItems.AsNoTracking()
                .Include(i => i.Order)
                .Where(i => i.Product!.SellerId == uid && i.Order!.Status != OrderStatus.Cancelled)
                .OrderBy(i => i.ShippedAt != null)
                .ThenByDescending(i => i.Order!.CreatedAt)
                .Take(200)
                .ToListAsync();
            return View(lines);
        }

        // ---------------------------------------------------------------
        // Mark one of my items as shipped
        // ---------------------------------------------------------------
        [HttpPost("Ship/{id:int}")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Ship(int id)
        {
            var uid = UserId;
            var line = await _db.OrderItems.Include(i => i.Order)
                .FirstOrDefaultAsync(i => i.Id == id && i.Product!.SellerId == uid);
            if (line == null) return NotFound();

            if (line.Order!.Status == OrderStatus.Cancelled)
            {
                TempData["FlashError"] = "This order was cancelled, so there is nothing to ship.";
                return RedirectToAction(nameof(Orders));
            }

            var ready = line.Order.PaymentMethod == PaymentMethod.CashOnDelivery
                     || line.Order.PaymentStatus == PaymentStatus.Paid;
            if (!ready)
            {
                TempData["FlashError"] = "The customer has not paid yet. Ship this item after the payment is confirmed.";
                return RedirectToAction(nameof(Orders));
            }

            if (line.ShippedAt == null)
            {
                line.ShippedAt = DateTime.UtcNow;
                await _db.SaveChangesAsync();
            }

            TempData["Flash"] = $"\"{line.ProductName}\" is marked as shipped.";
            return RedirectToAction(nameof(Orders));
        }
    }
}