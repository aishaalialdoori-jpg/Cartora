using Cartora.Models;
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
        public DbSet<DiscountCode> DiscountCodes { get; set; }
        public DbSet<Order> Orders { get; set; }
        public DbSet<OrderItem> OrderItems { get; set; }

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
            // Speed: the admin and the store filter and sort on these
            builder.Entity<Order>().HasIndex(o => o.CreatedAt);
            builder.Entity<Order>().HasIndex(o => o.Email);
            builder.Entity<Order>().HasIndex(o => o.PaymentReference);
            builder.Entity<Product>().HasIndex(p => new { p.IsActive, p.CategoryId });
        }
    }
}