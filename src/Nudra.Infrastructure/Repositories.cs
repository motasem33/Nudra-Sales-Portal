using Microsoft.EntityFrameworkCore;
using Nudra.Application;
using Nudra.Domain;

namespace Nudra.Infrastructure;

/// <summary>One EF implementation behind the segregated Application interfaces.</summary>
public class EfRepository(AppDbContext db) : IProductRepository, IUserRepository, ILogRepository,
    IQuoteRepository, IConfiguratorRepository, ISyncRepository, ISettingsRepository
{
    // Products
    public Task<List<Product>> GetAllAsync(bool includeHidden)
        // Tracked on purpose: sync/import mutate these rows then SaveAsync commits.
        => db.Products.Include(p => p.StockLevels)
            .OrderBy(p => p.Section).ThenBy(p => p.Sku).ToListAsync();
    public Task<Product?> GetByIdAsync(Guid id)
        => db.Products.Include(p => p.StockLevels).FirstOrDefaultAsync(p => p.Id == id);
    public Task<Product?> GetBySkuAsync(string sku)
        => db.Products.Include(p => p.StockLevels).FirstOrDefaultAsync(p => p.Sku == sku);
    public async Task AddAsync(Product product) => await db.Products.AddAsync(product);
    public void Remove(Product product) => db.Products.Remove(product);

    // Users
    public Task<UserAccount?> GetByEmailAsync(string email)
        => db.Users.FirstOrDefaultAsync(u => u.Email == email);
    public Task<UserAccount?> GetByRoleAsync(string role)
        => db.Users.FirstOrDefaultAsync(u => u.Role == role);
    public async Task AddAsync(UserAccount user) => await db.Users.AddAsync(user);

    // Logs
    public async Task AddSalesAsync(SalesLog log) => await db.SalesLogs.AddAsync(log);
    public Task<List<SalesLog>> GetSalesAsync(int take = 500)
        => db.SalesLogs.AsNoTracking().OrderByDescending(s => s.CreatedAt).Take(take).ToListAsync();
    public async Task AddAuditAsync(AuditLog log) => await db.AuditLogs.AddAsync(log);
    public Task<List<AuditLog>> GetAuditAsync(int take = 500)
        => db.AuditLogs.AsNoTracking().OrderByDescending(a => a.CreatedAt).Take(take).ToListAsync();

    // Quotes
    public async Task AddAsync(PriceQuote quote) => await db.PriceQuotes.AddAsync(quote);
    public Task<List<PriceQuote>> GetAllAsync()
        => db.PriceQuotes.Include(q => q.Items).AsNoTracking()
            .OrderByDescending(q => q.CreatedAt).Take(200).ToListAsync();
    Task<PriceQuote?> IQuoteRepository.GetByIdAsync(Guid id)
        => db.PriceQuotes.Include(q => q.Items).AsNoTracking().FirstOrDefaultAsync(q => q.Id == id);
    public Task<int> CountAsync() => db.PriceQuotes.CountAsync();

    // Configurator
    public Task<List<SoftwareDeploymentOption>> GetDeploymentsAsync(Guid productId, bool activeOnly)
        => db.DeploymentOptions.Where(d => d.ProductId == productId && (!activeOnly || d.IsActive))
            .OrderBy(d => d.SortOrder).ToListAsync();
    public Task<List<SoftwareFeatureModule>> GetModulesAsync(Guid productId, bool activeOnly)
        => db.FeatureModules.Where(m => m.ProductId == productId && (!activeOnly || m.IsActive))
            .OrderBy(m => m.SortOrder).ToListAsync();
    public async Task AddDeploymentAsync(SoftwareDeploymentOption o) => await db.DeploymentOptions.AddAsync(o);
    public async Task AddModuleAsync(SoftwareFeatureModule m) => await db.FeatureModules.AddAsync(m);
    public Task<SoftwareDeploymentOption?> GetDeploymentAsync(Guid id)
        => db.DeploymentOptions.FirstOrDefaultAsync(d => d.Id == id);
    public Task<SoftwareFeatureModule?> GetModuleAsync(Guid id)
        => db.FeatureModules.FirstOrDefaultAsync(m => m.Id == id);
    public void RemoveDeployment(SoftwareDeploymentOption o) => db.DeploymentOptions.Remove(o);
    public void RemoveModule(SoftwareFeatureModule m) => db.FeatureModules.Remove(m);

    // Sync
    public async Task AddRunAsync(SyncRun run) => await db.SyncRuns.AddAsync(run);
    public Task<List<SyncRun>> GetRunsAsync(int take = 20)
        => db.SyncRuns.Include(r => r.Changes).AsNoTracking()
            .OrderByDescending(r => r.StartedAt).Take(take).ToListAsync();

    // Settings
    public async Task<string?> GetAsync(string key)
        => (await db.Settings.AsNoTracking().FirstOrDefaultAsync(s => s.Key == key))?.Value;
    public async Task SetAsync(string key, string value)
    {
        var row = await db.Settings.FirstOrDefaultAsync(s => s.Key == key);
        if (row == null) await db.Settings.AddAsync(new Setting { Key = key, Value = value });
        else row.Value = value;
    }

    public Task SaveAsync() => db.SaveChangesAsync();
}
