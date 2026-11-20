using Cartora.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace Cartora.Data
{
    public static class DbSeeder
    {
        public const string PlaceholderImage = "/images/placeholder.svg";

        public static async Task SeedAsync(IServiceProvider services)
        {
            using var scope = services.CreateScope();
            var sp = scope.ServiceProvider;

            var db = sp.GetRequiredService<CartoraDbContext>();
            var env = sp.GetRequiredService<IWebHostEnvironment>();
            var config = sp.GetRequiredService<IConfiguration>();
            var roleManager = sp.GetRequiredService<RoleManager<IdentityRole>>();
            var userManager = sp.GetRequiredService<UserManager<ApplicationUser>>();

            // Makes sure the database exists and is up to date
            await db.Database.MigrateAsync();

            await SeedRolesAndAdminAsync(roleManager, userManager, config);

            // Sample shop data is for development. On the live site set Seed:SampleData to false.
            if (config.GetValue<bool?>("Seed:SampleData") ?? true)
            {
                await SeedCategoriesAndProductsAsync(db);
                await SeedDiscountCodesAsync(db);
            }

            await SyncProductImagesAsync(db, env);
        }

        // ---------------------------------------------------------------
        // Roles + admin account
        // ---------------------------------------------------------------
        private static async Task SeedRolesAndAdminAsync(
            RoleManager<IdentityRole> roleManager,
            UserManager<ApplicationUser> userManager,
            IConfiguration config)
        {
            string[] roles = { "Admin", "Customer", "BusinessBuyer", "Seller" };
            foreach (var role in roles)
            {
                if (!await roleManager.RoleExistsAsync(role))
                    await roleManager.CreateAsync(new IdentityRole(role));
            }

            var email = config["Seed:AdminEmail"];
            var password = config["Seed:AdminPassword"];

            if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(password))
            {
                Console.WriteLine("SEED: No admin email/password found in User Secrets. Admin not created.");
                return;
            }

            var admin = await userManager.FindByEmailAsync(email);
            if (admin == null)
            {
                admin = new ApplicationUser
                {
                    UserName = email,
                    Email = email,
                    EmailConfirmed = true,
                    FullName = "Cartora Admin",
                    AccountType = "Admin"
                };

                var result = await userManager.CreateAsync(admin, password);
                if (!result.Succeeded)
                {
                    foreach (var e in result.Errors)
                        Console.WriteLine("SEED ERROR (admin): " + e.Description);
                    return;
                }
            }

            if (!await userManager.IsInRoleAsync(admin, "Admin"))
                await userManager.AddToRoleAsync(admin, "Admin");
        }

        // ---------------------------------------------------------------
        // Categories + products (only runs when there are no categories yet)
        // ---------------------------------------------------------------
        private static async Task SeedCategoriesAndProductsAsync(CartoraDbContext db)
        {
            if (await db.Categories.AnyAsync()) return;

            var categories = new List<Category>
            {
                new() { Name = "Women's Fashion", Slug = "womens-fashion", DisplayOrder = 1 },
                new() { Name = "Men's Fashion",   Slug = "mens-fashion",   DisplayOrder = 2 },
                new() { Name = "Electronics",     Slug = "electronics",    DisplayOrder = 3 },
                new() { Name = "Home & Living",   Slug = "home-living",    DisplayOrder = 4 }
            };
            db.Categories.AddRange(categories);
            await db.SaveChangesAsync();

            int Cat(string slug) => categories.First(c => c.Slug == slug).Id;

            var products = new List<Product>
            {
                // ----- Women's Fashion -----
                new() { Name = "Floral Summer Dress", Slug = "floral-summer-dress", Sku = "WF-001", Brand = "Cartora Studio",
                        Description = "A light, breathable dress with a bright floral print. Easy to dress up or down.",
                        Price = 89m, OldPrice = 120m, StockQuantity = 25, IsFeatured = true, CategoryId = Cat("womens-fashion") },
                new() { Name = "Classic Denim Jacket", Slug = "classic-denim-jacket", Sku = "WF-002", Brand = "Blue Harbor",
                        Description = "A timeless denim jacket with a soft wash and a relaxed fit.",
                        Price = 149m, StockQuantity = 18, CategoryId = Cat("womens-fashion") },
                new() { Name = "Leather Crossbody Bag", Slug = "leather-crossbody-bag", Sku = "WF-003", Brand = "Maison Vale",
                        Description = "A compact crossbody bag with an adjustable strap and zip pocket.",
                        Price = 129m, OldPrice = 169m, StockQuantity = 12, IsFeatured = true, CategoryId = Cat("womens-fashion") },

                // ----- Men's Fashion -----
                new() { Name = "Slim Fit Oxford Shirt", Slug = "slim-fit-oxford-shirt", Sku = "MF-001", Brand = "Northline",
                        Description = "A crisp cotton Oxford shirt with a slim, modern cut.",
                        Price = 79m, StockQuantity = 40, CategoryId = Cat("mens-fashion") },
                new() { Name = "Urban Running Sneakers", Slug = "urban-running-sneakers", Sku = "MF-002", Brand = "Stride",
                        Description = "Cushioned everyday sneakers with a breathable mesh upper.",
                        Price = 159m, OldPrice = 199m, StockQuantity = 30, IsFeatured = true, CategoryId = Cat("mens-fashion") },
                new() { Name = "Minimalist Analog Watch", Slug = "minimalist-analog-watch", Sku = "MF-003", Brand = "Tempo",
                        Description = "A slim analog watch with a clean dial and a stainless steel mesh strap.",
                        Price = 219m, StockQuantity = 9, CategoryId = Cat("mens-fashion") },

                // ----- Electronics -----
                new() { Name = "Wireless Noise-Cancelling Headphones", Slug = "wireless-noise-cancelling-headphones", Sku = "EL-001", Brand = "SoundPeak",
                        Description = "Over-ear Bluetooth headphones with active noise cancelling and 30 hours of battery.",
                        Price = 249m, OldPrice = 329m, StockQuantity = 15, IsFeatured = true, CategoryId = Cat("electronics") },
                new() { Name = "Smart Fitness Band", Slug = "smart-fitness-band", Sku = "EL-002", Brand = "PulseFit",
                        Description = "Tracks steps, heart rate and sleep, with a bright color screen.",
                        Price = 99m, StockQuantity = 50, CategoryId = Cat("electronics") },
                new() { Name = "Portable Bluetooth Speaker", Slug = "portable-bluetooth-speaker", Sku = "EL-003", Brand = "SoundPeak",
                        Description = "Water-resistant speaker with deep bass and 12 hours of playtime.",
                        Price = 119m, StockQuantity = 3, CategoryId = Cat("electronics") },

                // ----- Home & Living -----
                new() { Name = "Ceramic Coffee Mug Set", Slug = "ceramic-coffee-mug-set", Sku = "HL-001", Brand = "Hearth & Co",
                        Description = "A set of four hand-glazed ceramic mugs in warm colors.",
                        Price = 45m, StockQuantity = 60, CategoryId = Cat("home-living") },
                new() { Name = "Scented Soy Candle", Slug = "scented-soy-candle", Sku = "HL-002", Brand = "Hearth & Co",
                        Description = "A hand-poured soy candle with a calming vanilla and amber scent.",
                        Price = 39m, StockQuantity = 80, CategoryId = Cat("home-living") },
                new() { Name = "Cozy Knit Throw Blanket", Slug = "cozy-knit-throw-blanket", Sku = "HL-003", Brand = "Nest",
                        Description = "A chunky knit throw that is soft, warm and easy to wash.",
                        Price = 69m, OldPrice = 89m, StockQuantity = 22, IsFeatured = true, CategoryId = Cat("home-living") }
            };

            db.Products.AddRange(products);
            await db.SaveChangesAsync();
        }

        // ---------------------------------------------------------------
        // Discount codes
        // ---------------------------------------------------------------
        private static async Task SeedDiscountCodesAsync(CartoraDbContext db)
        {
            if (await db.DiscountCodes.AnyAsync()) return;

            db.DiscountCodes.AddRange(
                new DiscountCode
                {
                    Code = "WELCOME10",
                    Description = "10% off your first order",
                    DiscountType = DiscountType.Percentage,
                    Value = 10m,
                    IsWelcomeCode = true,
                    IsActive = true
                },
                new DiscountCode
                {
                    Code = "SAVE20",
                    Description = "20 off orders over 150",
                    DiscountType = DiscountType.FixedAmount,
                    Value = 20m,
                    MinimumOrderAmount = 150m,
                    IsActive = true
                });

            await db.SaveChangesAsync();
        }

        // ---------------------------------------------------------------
        // Product pictures
        // Looks in wwwroot/uploads/products for files named
        //    <product-slug>-1.jpg, <product-slug>-2.jpg ... up to -5
        // and attaches whatever it finds. Products with no photos yet get
        // the placeholder. Runs on every start, so you can add photos any time.
        // ---------------------------------------------------------------
        private static async Task SyncProductImagesAsync(CartoraDbContext db, IWebHostEnvironment env)
        {
            var folder = Path.Combine(env.WebRootPath, "uploads", "products");
            Directory.CreateDirectory(folder);

            string[] extensions = { ".jpg", ".jpeg", ".png", ".webp" };

            var products = await db.Products.Include(p => p.Images).ToListAsync();

            foreach (var product in products)
            {
                // Leave products alone once they have real pictures
                bool hasRealImages = product.Images.Any(i => i.ImagePath != PlaceholderImage);
                if (hasRealImages) continue;

                var found = new List<string>();
                for (int n = 1; n <= 5; n++)
                {
                    foreach (var ext in extensions)
                    {
                        var fileName = $"{product.Slug}-{n}{ext}";
                        if (File.Exists(Path.Combine(folder, fileName)))
                        {
                            found.Add($"/uploads/products/{fileName}");
                            break;
                        }
                    }
                }

                if (found.Count > 0)
                {
                    db.ProductImages.RemoveRange(product.Images);
                    for (int i = 0; i < found.Count; i++)
                    {
                        db.ProductImages.Add(new ProductImage
                        {
                            ProductId = product.Id,
                            ImagePath = found[i],
                            AltText = $"{product.Name}, photo {i + 1}",
                            IsPrimary = i == 0,
                            SortOrder = i
                        });
                    }
                }
                else if (!product.Images.Any())
                {
                    db.ProductImages.Add(new ProductImage
                    {
                        ProductId = product.Id,
                        ImagePath = PlaceholderImage,
                        AltText = $"{product.Name} (photo coming soon)",
                        IsPrimary = true,
                        SortOrder = 0
                    });
                }
            }

            await db.SaveChangesAsync();
        }
    }
}