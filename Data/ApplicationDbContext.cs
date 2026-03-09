using Microsoft.AspNetCore.Identity.EntityFrameworkCore; // IdentityDbContext
using Microsoft.EntityFrameworkCore;                     // DbContext
using map2.Models;                                        // Entity modeller

namespace map2.Data
{
    // IdentityDbContext<ApplicationUser>:
    // Identity tabloları (AspNetUsers, AspNetRoles...) + kendi tablolarını birlikte yönetir
    public class ApplicationDbContext : IdentityDbContext<ApplicationUser>
    {
        // DI ile options gelir
        public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
            : base(options) { }

        // Locations tablosu
        public DbSet<Location> Locations { get; set; } = default!;

        // Areas tablosu
        public DbSet<Area> Areas { get; set; } = default!;

        // Model oluşturulurken (migration üretirken) mapping ayarları buraya yazılır
        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            // Identity mappinglerini kurar
            base.OnModelCreating(modelBuilder);

            // Area.Geometry kolon tipi: PostGIS geometry(Polygon,4326)
            modelBuilder.Entity<Area>()
                .Property(a => a.Geometry)
                .HasColumnType("geometry(Polygon, 4326)");
        }
    }
}
