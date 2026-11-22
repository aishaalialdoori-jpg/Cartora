using Cartora.Models;
using MailKit;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace Cartora.Data
{
    public class CartoraDbContext : IdentityDbContext<ApplicationUser>
    {
        public CartoraDbContext(DbContextOptions<CartoraDbContext> options)
            : base(options)
        {
        }

        public DbSet<Category> Categories { get; set; }
        public DbSet<Product> Products { get; set; }
        public DbSet<ProductImage> ProductImages { get; set; }
        public DbSet<ProductSize> ProductSizes { get; set; }
        public DbSet<DiscountCode> DiscountCodes { get; set; }
        public DbSet<DiscountRedemption> DiscountRedemptions { get; set; }
        public DbSet<Order> Orders { get; set; }
        public DbSet<OrderItem> OrderItems { get; set; }
        public DbSet<SiteSetting> SiteSettings { get; set; }
        public DbSet<SellRequest> SellRequests { get; set; }

        protected override void OnModelCreating(ModelBuilder builder)
        {
            base.OnModelCreating(builder);

            // A category cannot be deleted while it still has products.
            builder.Entity<Product>()
                .HasOne(p => p.Category)
                .WithMany(c => c.Products)
                .HasForeignKey(p => p.CategoryId)
                .OnDelete(DeleteBehavior.Restrict);

            // Deleting a product also deletes its pictures.
            builder.Entity<ProductImage>()
                .HasOne(i => i.Product)
                .WithMany(p => p.Images)
                .HasForeignKey(i => i.ProductId)
                .OnDelete(DeleteBehavior.Cascade);

            // Deleting a product also deletes its sizes.
            builder.Entity<ProductSize>()
                .HasOne(s => s.Product)
                .WithMany(p => p.Sizes)
                .HasForeignKey(s => s.ProductId)
                .OnDelete(DeleteBehavior.Cascade);

            // Deleting a discount code also deletes its usage records.
            builder.Entity<DiscountRedemption>()
                .HasOne(r => r.DiscountCode)
                .WithMany(d => d.Redemptions)
                .HasForeignKey(r => r.DiscountCodeId)
                .OnDelete(DeleteBehavior.Cascade);

            // Deleting an order also deletes its line items.
            builder.Entity<OrderItem>()
                .HasOne(i => i.Order)
                .WithMany(o => o.Items)
                .HasForeignKey(i => i.OrderId)
                .OnDelete(DeleteBehavior.Cascade);

            // A product that was ordered cannot be deleted (keeps history safe).
            // Deactivate it instead (IsActive = false).
            builder.Entity<OrderItem>()
                .HasOne(i => i.Product)
                .WithMany()
                .HasForeignKey(i => i.ProductId)
                .OnDelete(DeleteBehavior.Restrict);

            // Deleting a user account keeps their orders, but removes the link.
            builder.Entity<Order>()
                .HasOne(o => o.ApplicationUser)
                .WithMany()
                .HasForeignKey(o => o.ApplicationUserId)
                .OnDelete(DeleteBehavior.SetNull);

            // These values must never repeat.
            builder.Entity<Category>().HasIndex(c => c.Slug).IsUnique();
            builder.Entity<Product>().HasIndex(p => p.Slug).IsUnique();
            builder.Entity<DiscountCode>().HasIndex(d => d.Code).IsUnique();
            builder.Entity<Order>().HasIndex(o => o.OrderNumber).IsUnique();
            // A product cannot have the same size twice
            builder.Entity<ProductSize>().HasIndex(s => new { s.ProductId, s.Name }).IsUnique();
            // Speed: the admin and the store filter and sort on these
            builder.Entity<Order>().HasIndex(o => o.CreatedAt);
            builder.Entity<Order>().HasIndex(o => o.Email);
            builder.Entity<Order>().HasIndex(o => o.PaymentReference);
            builder.Entity<Product>().HasIndex(p => new { p.IsActive, p.CategoryId });
            builder.Entity<DiscountRedemption>().HasIndex(r => new { r.DiscountCodeId, r.Email });
            builder.Entity<DiscountRedemption>().HasIndex(r => new { r.DiscountCodeId, r.ApplicationUserId });
            builder.Entity<Product>().HasIndex(p => p.SellerId);
            builder.Entity<SellRequest>().HasIndex(r => r.CreatedAt);
        }
    }
}
