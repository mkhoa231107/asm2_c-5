using ASM1.Models;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace ASM1.Data
{
    public class ApplicationDbContext : IdentityDbContext<ApplicationUser>
    {
        public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
            : base(options)
        {
        }

        public DbSet<Category> Categories { get; set; }
        public DbSet<Product> Products { get; set; }
        public DbSet<CartItem> CartItems { get; set; }
        public DbSet<Order> Orders { get; set; }
        public DbSet<OrderDetail> OrderDetails { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);

            // Configure relationships and constraints
            modelBuilder.Entity<Category>()
                .Property(c => c.CategoryName)
                .IsRequired()
                .HasMaxLength(100);

            modelBuilder.Entity<Product>()
                .Property(p => p.ProductName)
                .IsRequired()
                .HasMaxLength(100);

            modelBuilder.Entity<Product>()
                .Property(p => p.Price)
                .HasColumnType("decimal(18,2)");

            // Seed initial data
            modelBuilder.Entity<Category>().HasData(
                new Category { CategoryId = 1, CategoryName = "Electronics", Description = "Electronic gadgets and devices" },
                new Category { CategoryId = 2, CategoryName = "Clothing", Description = "Apparel and accessories" }
            );

            modelBuilder.Entity<Product>().HasData(
                new Product { ProductId = 1, ProductName = "Smartphone", Description = "Latest model smartphone", Price = 699.99m, Stock = 50, CategoryId = 1, ImageUrl = "/images/smartphone.jpg" },
                new Product { ProductId = 2, ProductName = "Laptop", Description = "High-performance laptop", Price = 1299.99m, Stock = 30, CategoryId = 1, ImageUrl = "/images/laptop.jpg" },
                new Product { ProductId = 3, ProductName = "T-Shirt", Description = "Cotton casual t-shirt", Price = 19.99m, Stock = 100, CategoryId = 2, ImageUrl = "/images/tshirt.jpg" }
            );
        }
    }
}