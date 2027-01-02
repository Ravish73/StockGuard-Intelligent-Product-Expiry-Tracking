
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Stockgaurd.Models;
using Stockguard.Models;

namespace Stockgaurd.Data
{

    public class MyAppDbContext : IdentityDbContext<ApplicationUser>
    {
        public MyAppDbContext(
            DbContextOptions<MyAppDbContext> options)
            : base(options)
        { }
        public DbSet<Product> Products { get; set; }
        public DbSet<Category> Categories { get; set; }
        public DbSet<ProductBatch> ProductBatches { get; set; }
        public DbSet<Sale> Sales { get; set; }
        public DbSet<Notification> Notifications { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);

            modelBuilder.Entity<Sale>()
                .HasOne(s => s.Product)
                .WithMany()
                .HasForeignKey(s => s.ProductId)
                .OnDelete(DeleteBehavior.NoAction);

            modelBuilder.Entity<Sale>()
                .HasOne(s => s.ProductBatch)
                .WithMany()
                .HasForeignKey(s => s.ProductBatchId)
                .OnDelete(DeleteBehavior.SetNull);

            modelBuilder.Entity<Notification>()
                .HasOne(n => n.ProductBatch)
                .WithMany()
                .HasForeignKey(n => n.ProductBatchId)
                .OnDelete(DeleteBehavior.SetNull);

            modelBuilder.Entity<ProductBatch>()
                .Property(b => b.CostPrice)
                .HasPrecision(18, 2);

            modelBuilder.Entity<Product>()
                .Property(p => p.Price)
                .HasPrecision(18, 2);
        }
    }
    
}
