
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Ordella_deliverable2.Models;

namespace Ordella_deliverable2.Data;

public class ApplicationDbContext : IdentityDbContext
{
    public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options) : base(options) { }

    public DbSet<Shop> Shops => Set<Shop>();
    public DbSet<ShopSection> ShopSections => Set<ShopSection>();
    public DbSet<Product> Products => Set<Product>();
    public DbSet<CustomerOrder> Orders => Set<CustomerOrder>();
    public DbSet<OrderItem> OrderItems => Set<OrderItem>();
    public DbSet<OrderStatusEvent> OrderStatusEvents => Set<OrderStatusEvent>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        builder.Entity<Shop>(e =>
        {
            e.HasIndex(x => x.Slug).IsUnique();
            e.HasIndex(x => x.OwnerId);
            e.Property(x => x.BusinessCategory).HasConversion<string>().HasMaxLength(30);
            e.Property(x => x.Theme).HasConversion<string>().HasMaxLength(30);
            // Never let a shop delete cascade into order history.
            e.HasMany<CustomerOrder>().WithOne(o => o.Shop!).HasForeignKey(o => o.ShopId).OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<ShopSection>(e =>
        {
            e.HasOne(s => s.Shop).WithMany(s => s.Sections).HasForeignKey(s => s.ShopId).OnDelete(DeleteBehavior.Cascade);
            e.HasIndex(s => new { s.ShopId, s.Name }).IsUnique();
            e.HasIndex(s => new { s.ShopId, s.SortOrder });
        });

        builder.Entity<Product>(e =>
        {
            e.Property(x => x.Price).HasPrecision(18, 2);
            // Deleting a section never deletes products (NO ACTION in SQL; the app clears SectionId first).
            e.HasOne(p => p.Section).WithMany(s => s.Products).HasForeignKey(p => p.SectionId).OnDelete(DeleteBehavior.ClientSetNull);
        });

        builder.Entity<CustomerOrder>(e =>
        {
            e.Property(x => x.Total).HasPrecision(18, 2);
            e.HasIndex(x => x.GuestAccessTokenHash).IsUnique().HasFilter("[GuestAccessTokenHash] IS NOT NULL");
            e.HasIndex(x => new { x.ShopId, x.CreatedAt });
        });

        builder.Entity<OrderItem>(e =>
        {
            e.Property(x => x.UnitPrice).HasPrecision(18, 2);
            // Order items keep their own ProductName/UnitPrice copy; products with orders cannot be hard-deleted.
            e.HasOne(i => i.Product).WithMany().HasForeignKey(i => i.ProductId).OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<OrderStatusEvent>(e =>
        {
            e.HasOne(x => x.Order).WithMany(o => o.StatusEvents).HasForeignKey(x => x.OrderId).OnDelete(DeleteBehavior.Cascade);
            e.HasIndex(x => new { x.OrderId, x.ChangedAt });
        });
    }
}
