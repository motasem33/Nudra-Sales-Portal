using Nudra.Domain;

namespace Nudra.Application;

// Small, segregated interfaces (SOLID-I). Application depends only on these
// abstractions; Infrastructure implements them (SOLID-D).

public interface IProductRepository
{
    Task<List<Product>> GetAllAsync(bool includeHidden);
    Task<Product?> GetByIdAsync(Guid id);
    Task<Product?> GetBySkuAsync(string sku);
    Task AddAsync(Product product);
    void Remove(Product product);
    Task SaveAsync();
}

public interface IUserRepository
{
    Task<UserAccount?> GetByEmailAsync(string email);
    Task<UserAccount?> GetByRoleAsync(string role);
    Task AddAsync(UserAccount user);
    Task SaveAsync();
}

public interface ILogRepository
{
    Task AddSalesAsync(SalesLog log);
    Task<List<SalesLog>> GetSalesAsync(int take = 500);
    Task AddAuditAsync(AuditLog log);
    Task<List<AuditLog>> GetAuditAsync(int take = 500);
    Task SaveAsync();
}

public interface IQuoteRepository
{
    Task AddAsync(PriceQuote quote);
    Task<List<PriceQuote>> GetAllAsync();
    Task<PriceQuote?> GetByIdAsync(Guid id);
    Task<int> CountAsync();
    Task SaveAsync();
}

public interface IConfiguratorRepository
{
    Task<List<SoftwareDeploymentOption>> GetDeploymentsAsync(Guid productId, bool activeOnly);
    Task<List<SoftwareFeatureModule>> GetModulesAsync(Guid productId, bool activeOnly);
    Task AddDeploymentAsync(SoftwareDeploymentOption option);
    Task AddModuleAsync(SoftwareFeatureModule module);
    Task<SoftwareDeploymentOption?> GetDeploymentAsync(Guid id);
    Task<SoftwareFeatureModule?> GetModuleAsync(Guid id);
    void RemoveDeployment(SoftwareDeploymentOption option);
    void RemoveModule(SoftwareFeatureModule module);
    Task SaveAsync();
}

public interface ISyncRepository
{
    Task AddRunAsync(SyncRun run);
    Task<List<SyncRun>> GetRunsAsync(int take = 20);
    Task SaveAsync();
}

public interface ISettingsRepository
{
    Task<string?> GetAsync(string key);
    Task SetAsync(string key, string value);
    Task SaveAsync();
}

public interface IPasswordHasher
{
    string Hash(string password);
    bool Verify(string password, string hash);
}

public interface ITokenService
{
    string CreateToken(UserAccount user);
}

/// <summary>One product as read from the Nudra store API (read-only).</summary>
public record StoreProduct(string Id, string Name, string? Brand, string? ImageUrl,
    decimal? PriceIncl, bool IsOutOfStock, string? Description, string? Category);

/// <summary>Sync source abstraction (SOLID-L/O): store today, ERP/POS later.</summary>
public interface IStoreSyncSource
{
    Task<List<StoreProduct>> FetchAllAsync(CancellationToken ct = default);
}

/// <summary>Excel import/export of the exact 41-column admin export format.</summary>
public interface IExcelService
{
    List<Product> ReadProducts(Stream stream, List<string> warnings);
    byte[] WriteProducts(IReadOnlyList<Product> products);
}
