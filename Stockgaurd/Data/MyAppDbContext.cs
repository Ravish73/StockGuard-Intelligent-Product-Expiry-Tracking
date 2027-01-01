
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
    }
    
}
