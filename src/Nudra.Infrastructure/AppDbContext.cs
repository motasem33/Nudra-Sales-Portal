using Microsoft.EntityFrameworkCore;
using Nudra.Domain;

namespace Nudra.Infrastructure;

public class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<Product> Products => Set<Product>();
    public DbSet<StockLevel> StockLevels => Set<StockLevel>();
    public DbSet<UserAccount> Users => Set<UserAccount>();
    public DbSet<SalesLog> SalesLogs => Set<SalesLog>();
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();
    public DbSet<PriceQuote> PriceQuotes => Set<PriceQuote>();
    public DbSet<QuoteItem> QuoteItems => Set<QuoteItem>();
    public DbSet<SoftwareDeploymentOption> DeploymentOptions => Set<SoftwareDeploymentOption>();
    public DbSet<SoftwareFeatureModule> FeatureModules => Set<SoftwareFeatureModule>();
    public DbSet<SyncRun> SyncRuns => Set<SyncRun>();
    public DbSet<SyncChange> SyncChanges => Set<SyncChange>();
    public DbSet<Setting> Settings => Set<Setting>();

    protected override void OnModelCreating(ModelBuilder b)
    {
        b.Entity<Product>(e =>
        {
            e.HasIndex(p => p.Sku).IsUnique();
            e.HasIndex(p => p.StoreProductId);
            e.Property(p => p.PriceIncl).HasColumnType("decimal(18,2)");
            e.Property(p => p.MinPrice).HasColumnType("decimal(18,2)");
            e.Property(p => p.DealerPrice).HasColumnType("decimal(18,2)");
            e.Property(p => p.CostPrice).HasColumnType("decimal(18,2)");
            e.Property(p => p.TaxRatePct).HasColumnType("decimal(5,2)");
            e.Property(p => p.DiscountPct).HasColumnType("decimal(5,2)");
            e.HasMany(p => p.StockLevels).WithOne(s => s.Product)
                .HasForeignKey(s => s.ProductId).OnDelete(DeleteBehavior.Cascade);
            e.HasMany(p => p.DeploymentOptions).WithOne()
                .HasForeignKey(d => d.ProductId).OnDelete(DeleteBehavior.Cascade);
            e.HasMany(p => p.FeatureModules).WithOne()
                .HasForeignKey(m => m.ProductId).OnDelete(DeleteBehavior.Cascade);
        });
        b.Entity<StockLevel>(e => e.HasIndex(s => new { s.ProductId, s.Location }).IsUnique());
        b.Entity<UserAccount>(e => e.HasIndex(u => u.Email).IsUnique());
        // Sales/quote history must survive product deletion: FK is nullable, no cascade.
        b.Entity<SalesLog>(e =>
        {
            e.HasOne<Product>().WithMany().HasForeignKey(s => s.ProductId)
                .OnDelete(DeleteBehavior.SetNull);
            e.Property(s => s.UnitPriceIncl).HasColumnType("decimal(18,2)");
            e.Property(s => s.TotalIncl).HasColumnType("decimal(18,2)");
            e.Property(s => s.TotalExTax).HasColumnType("decimal(18,2)");
        });
        b.Entity<PriceQuote>(e =>
        {
            e.HasIndex(q => q.QuoteNumber).IsUnique();
            e.HasMany(q => q.Items).WithOne().HasForeignKey(i => i.QuoteId)
                .OnDelete(DeleteBehavior.Cascade);
            foreach (var p in new[] { nameof(PriceQuote.SubtotalExTax), nameof(PriceQuote.TaxTotal),
                nameof(PriceQuote.TotalIncl), nameof(PriceQuote.OneTimeTotal),
                nameof(PriceQuote.MonthlyTotal), nameof(PriceQuote.YearlyTotal) })
                e.Property(p).HasColumnType("decimal(18,2)");
        });
        b.Entity<QuoteItem>(e =>
        {
            e.HasOne<Product>().WithMany().HasForeignKey(i => i.ProductId)
                .OnDelete(DeleteBehavior.SetNull);
            e.Property(i => i.UnitPriceIncl).HasColumnType("decimal(18,2)");
            e.Property(i => i.LineTotalIncl).HasColumnType("decimal(18,2)");
        });
        b.Entity<SoftwareDeploymentOption>(e =>
        {
            foreach (var p in new[] { nameof(SoftwareDeploymentOption.OneTimePrice),
                nameof(SoftwareDeploymentOption.MonthlyPrice), nameof(SoftwareDeploymentOption.YearlyPrice),
                nameof(SoftwareDeploymentOption.SetupFee), nameof(SoftwareDeploymentOption.MinPrice) })
                e.Property(p).HasColumnType("decimal(18,2)");
        });
        b.Entity<SoftwareFeatureModule>(e =>
        {
            foreach (var p in new[] { nameof(SoftwareFeatureModule.OneTimePrice),
                nameof(SoftwareFeatureModule.MonthlyPrice), nameof(SoftwareFeatureModule.YearlyPrice),
                nameof(SoftwareFeatureModule.MinPrice) })
                e.Property(p).HasColumnType("decimal(18,2)");
        });
        b.Entity<SyncRun>(e => e.HasMany(r => r.Changes).WithOne()
            .HasForeignKey(c => c.SyncRunId).OnDelete(DeleteBehavior.Cascade));
        b.Entity<Setting>(e => e.HasKey(s => s.Key));
    }
}
