using Cartora.Data;
using Cartora.Models;
using Cartora.ViewModels;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.EntityFrameworkCore;

namespace Cartora.Services
{
    // The product form logic, shared by the admin area and the seller area
    public class ProductEditor
    {
        public const int MaxImages = 8;

        private readonly CartoraDbContext _db;
        private readonly ImageStorage _images;

        public ProductEditor(CartoraDbContext db, ImageStorage images)
        {
            _db = db;
            _images = images;
        }

        public Task<List<Category>> CategoriesAsync() =>
            _db.Categories.AsNoTracking().OrderBy(c => c.DisplayOrder).ThenBy(c => c.Name).ToListAsync();

        // Sizes shown on a blank form (the admin can add more)
        public static List<SizeRow> BlankSizes() => new()
        {
            new SizeRow(), new SizeRow(), new SizeRow()
        };

        // ------------------------------------------------------------
        // product -> form
        // ------------------------------------------------------------
        public static ProductFormViewModel ToForm(Product p) => new()
        {
            Id = p.Id,
            Name = p.Name,
            Slug = p.Slug,
            Description = p.Description,
            Sku = p.Sku,
            Brand = p.Brand,
            Material = p.Material,
            Price = p.Price,
            OldPrice = p.OldPrice,
            WholesalePrice = p.WholesalePrice,
            WholesaleMinQty = p.WholesaleMinQty < 1 ? 1 : p.WholesaleMinQty,
            StockQuantity = p.StockQuantity,
            HasSizes = p.HasSizes,
            Sizes = p.Sizes.OrderBy(s => s.SortOrder)
                .Select(s => new SizeRow { Name = s.Name, StockQuantity = s.StockQuantity, IsAvailable = s.IsAvailable })
                .ToList(),
            IsActive = p.IsActive,
            IsFeatured = p.IsFeatured,
            IsApproved = p.IsApproved,
            CategoryId = p.CategoryId,
            ExistingImages = p.Images.OrderBy(i => i.SortOrder)
                .Select(i => new ExistingImage { Id = i.Id, Path = i.ImagePath, Alt = i.AltText }).ToList()
        };

        // ------------------------------------------------------------
        // form -> product
        // ------------------------------------------------------------
        public void Apply(Product product, ProductFormViewModel vm, bool adminFields)
        {
            product.Name = vm.Name.Trim();
            product.Description = string.IsNullOrWhiteSpace(vm.Description) ? null : vm.Description.Trim();
            product.Sku = string.IsNullOrWhiteSpace(vm.Sku) ? null : vm.Sku.Trim();
            product.Brand = string.IsNullOrWhiteSpace(vm.Brand) ? null : vm.Brand.Trim();
            product.Material = string.IsNullOrWhiteSpace(vm.Material) ? null : vm.Material.Trim();
            product.Price = vm.Price;
            product.OldPrice = vm.OldPrice;
            product.IsActive = vm.IsActive;
            product.CategoryId = vm.CategoryId;

            if (adminFields)
            {
                product.IsFeatured = vm.IsFeatured;
                product.WholesalePrice = vm.WholesalePrice;
                product.WholesaleMinQty = Math.Max(1, vm.WholesaleMinQty);
            }

            ApplySizes(product, vm);
        }

        private void ApplySizes(Product product, ProductFormViewModel vm)
        {
            var rows = vm.HasSizes ? CleanRows(vm) : new List<SizeRow>();

            if (rows.Count == 0)
            {
                product.HasSizes = false;
                foreach (var old in product.Sizes.ToList())
                {
                    product.Sizes.Remove(old);
                    if (old.Id != 0) _db.ProductSizes.Remove(old);
                }
                product.StockQuantity = vm.StockQuantity;
                return;
            }

            product.HasSizes = true;

            // remove sizes that are no longer in the form
            foreach (var old in product.Sizes.ToList())
            {
                if (!rows.Any(r => string.Equals(r.Name, old.Name, StringComparison.OrdinalIgnoreCase)))
                {
                    product.Sizes.Remove(old);
                    if (old.Id != 0) _db.ProductSizes.Remove(old);
                }
            }

            // update or add
            for (var i = 0; i < rows.Count; i++)
            {
                var row = rows[i];
                var size = product.Sizes.FirstOrDefault(s => string.Equals(s.Name, row.Name, StringComparison.OrdinalIgnoreCase));
                if (size == null)
                {
                    size = new ProductSize { Name = row.Name! };
                    product.Sizes.Add(size);
                }
                size.Name = row.Name!;
                size.StockQuantity = Math.Max(0, row.StockQuantity);
                size.IsAvailable = row.IsAvailable;
                size.SortOrder = i;
            }

            // The product's own stock = what can be bought (available sizes only)
            product.StockQuantity = rows.Where(r => r.IsAvailable).Sum(r => Math.Max(0, r.StockQuantity));
        }

        private static List<SizeRow> CleanRows(ProductFormViewModel vm) =>
            vm.Sizes.Where(r => !string.IsNullOrWhiteSpace(r.Name))
                    .Select(r => new SizeRow { Name = r.Name!.Trim(), StockQuantity = r.StockQuantity, IsAvailable = r.IsAvailable })
                    .ToList();

        // ------------------------------------------------------------
        // checks. Returns the new photos that passed (file + real type).
        // ------------------------------------------------------------
        public async Task<List<(IFormFile File, string Ext)>> ValidateAsync(
            ModelStateDictionary modelState, ProductFormViewModel vm, Product? existing, bool adminFields)
        {
            if (vm.OldPrice.HasValue && vm.OldPrice.Value <= vm.Price)
                modelState.AddModelError(nameof(vm.OldPrice), "The old price must be higher than the price, or leave it empty.");

            if (adminFields && vm.WholesalePrice.HasValue && vm.WholesalePrice.Value >= vm.Price)
                modelState.AddModelError(nameof(vm.WholesalePrice), "The wholesale price must be lower than the normal price, or leave it empty.");

            if (!await _db.Categories.AnyAsync(c => c.Id == vm.CategoryId))
                modelState.AddModelError(nameof(vm.CategoryId), "Please choose a category.");

            if (vm.HasSizes)
            {
                var rows = CleanRows(vm);
                if (rows.Count == 0)
                    modelState.AddModelError(nameof(vm.Sizes), "Add at least one size, or untick \"This product has sizes\".");
                else if (rows.Count > 30)
                    modelState.AddModelError(nameof(vm.Sizes), "A product can have up to 30 sizes.");
                else if (rows.Select(r => r.Name!.ToUpperInvariant()).Distinct().Count() != rows.Count)
                    modelState.AddModelError(nameof(vm.Sizes), "Each size can only be listed once.");
                else if (rows.Any(r => r.Name!.Length > 20))
                    modelState.AddModelError(nameof(vm.Sizes), "A size name can have up to 20 characters.");
            }
            else if (vm.StockQuantity < 0)
            {
                modelState.AddModelError(nameof(vm.StockQuantity), "Stock must be 0 or more.");
            }

            var good = new List<(IFormFile File, string Ext)>();
            var files = (vm.NewImages ?? new List<IFormFile>()).Where(f => f != null && f.Length > 0).ToList();

            var keeping = existing == null
                ? 0
                : existing.Images.Count(i => !vm.DeleteImageIds.Contains(i.Id) && i.ImagePath != DbSeeder.PlaceholderImage);

            if (keeping + files.Count > MaxImages)
            {
                modelState.AddModelError(nameof(vm.NewImages), $"A product can have up to {MaxImages} photos (you would have {keeping + files.Count}).");
            }
            else
            {
                foreach (var file in files)
                {
                    var (ext, error) = await _images.InspectAsync(file);
                    if (error != null) modelState.AddModelError(nameof(vm.NewImages), error);
                    else good.Add((file, ext!));
                }
            }
            return good;
        }

        // Deletes ticked photos, applies the drag order, adds new photos.
        // Returns the file paths to remove from disk AFTER the database is saved.
        public async Task<List<string>> ApplyImagesAsync(Product product, ProductFormViewModel vm,
                                                         List<(IFormFile File, string Ext)> uploads)
        {
            var filesToDelete = new List<string>();

            foreach (var img in product.Images.Where(i => vm.DeleteImageIds.Contains(i.Id)).ToList())
            {
                product.Images.Remove(img);
                _db.ProductImages.Remove(img);
                filesToDelete.Add(img.ImagePath);
            }

            var ordered = new List<ProductImage>();
            foreach (var id in vm.ImageIds)
            {
                var img = product.Images.FirstOrDefault(i => i.Id == id);
                if (img != null && !ordered.Contains(img)) ordered.Add(img);
            }
            foreach (var img in product.Images.OrderBy(i => i.SortOrder))
                if (!ordered.Contains(img)) ordered.Add(img);

            var n = ordered.Count;
            foreach (var (file, ext) in uploads)
            {
                var path = await _images.SaveAsync(file, ext, "products", product.Slug);
                var img = new ProductImage { ImagePath = path, AltText = $"{product.Name}, photo {++n}" };
                product.Images.Add(img);
                ordered.Add(img);
            }

            if (ordered.Any(i => i.ImagePath != DbSeeder.PlaceholderImage))
            {
                foreach (var ph in ordered.Where(i => i.ImagePath == DbSeeder.PlaceholderImage).ToList())
                {
                    ordered.Remove(ph);
                    product.Images.Remove(ph);
                    if (ph.Id != 0) _db.ProductImages.Remove(ph);
                }
            }

            for (var i = 0; i < ordered.Count; i++)
            {
                ordered[i].SortOrder = i;
                ordered[i].IsPrimary = i == 0;
            }

            return filesToDelete;
        }

        // Makes sure two products never share a web address
        public async Task<string> UniqueSlugAsync(string wanted, int? ignoreId)
        {
            var baseSlug = Slug.Make(wanted);
            var candidate = baseSlug;
            var n = 2;
            while (await _db.Products.AnyAsync(p => p.Slug == candidate && p.Id != ignoreId))
                candidate = $"{baseSlug}-{n++}";
            return candidate;
        }

        public void DeleteFile(string path) => _images.Delete(path);
    }
}
