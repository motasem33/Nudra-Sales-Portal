namespace Nudra.Domain;

public static class Sections
{
    public const string Labels = "Labels & Ribbons";
    public const string Printers = "Printers & Scanners";
    public const string Pos = "POS & Cash Drawers";
    public const string Iot = "IoT, Cloud & SaaS Solutions, International Partners";
    public static readonly string[] All = { Labels, Printers, Pos, Iot };
}

public static class StockLocations
{
    public const string Company = "Company";
    public const string Warehouse = "Warehouse";
    public const string Sahab = "Sahab";
    public static readonly string[] All = { Company, Warehouse, Sahab };
}

public class Product
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Sku { get; set; } = "";
    public string? Barcode { get; set; }
    public string Section { get; set; } = Sections.Labels;
    public string SubGroup { get; set; } = "";
    public string? Brand { get; set; }
    public string NameFull { get; set; } = "";
    public string? NameAr { get; set; }
    public string? Size { get; set; }
    public string Unit { get; set; } = "piece";
    public int? LabelsPerRoll { get; set; }
    public string? ImageUrl { get; set; }
    public string? StoreProductId { get; set; }
    public string? StoreCategory { get; set; }
    public decimal? PriceIncl { get; set; }
    public decimal TaxRatePct { get; set; } = 16m;
    public decimal DiscountPct { get; set; }
    public decimal? DealerPrice { get; set; }
    public decimal? MinPrice { get; set; }
    public decimal? CostPrice { get; set; }
    /// <summary>available | to_confirm | out_of_stock (as in the old admin export)</summary>
    public string Availability { get; set; } = "to_confirm";
    /// <summary>false = hidden from sales, still in admin.</summary>
    public bool IsActive { get; set; } = true;
    public bool OnSale { get; set; }
    public DateTime? SaleUntil { get; set; }
    public bool IsPinned { get; set; }
    public string? Condition { get; set; }
    public string? Review { get; set; }
    public string? Description { get; set; }
    public string? DescriptionAr { get; set; }
    public string? Source { get; set; }
    public string? Notes { get; set; }
    public string? NoteForSales { get; set; }
    public string? Supplier { get; set; }
    public string? AtOffice { get; set; }
    public string? AvailableAtSource { get; set; }
    public bool MissingFromStore { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    public List<StockLevel> StockLevels { get; set; } = new();
    public List<SoftwareDeploymentOption> DeploymentOptions { get; set; } = new();
    public List<SoftwareFeatureModule> FeatureModules { get; set; } = new();
    public int Qty(string location) => StockLevels.FirstOrDefault(s => s.Location == location)?.Quantity ?? 0;
    public int TotalQty => StockLevels.Sum(s => s.Quantity);
}

public class StockLevel
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid ProductId { get; set; }
    public Product? Product { get; set; }
    public string Location { get; set; } = StockLocations.Company;
    public int Quantity { get; set; }
}

public class UserAccount
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Email { get; set; } = "";
    public string PasswordHash { get; set; } = "";
    /// <summary>Admin | Sales (exactly one shared Sales row)</summary>
    public string Role { get; set; } = "Sales";
    public string DisplayName { get; set; } = "";
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

public class SalesLog
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid? ProductId { get; set; }
    public string SkuSnapshot { get; set; } = "";
    public string NameSnapshot { get; set; } = "";
    public string Location { get; set; } = StockLocations.Company;
    public int Quantity { get; set; }
    public decimal UnitPriceIncl { get; set; }
    public decimal DiscountPct { get; set; }
    public decimal TaxRatePct { get; set; }
    public decimal TotalIncl { get; set; }
    public decimal TotalExTax { get; set; }
    public string? ConfigurationJson { get; set; }
    public string CreatedBy { get; set; } = "";
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

public class AuditLog
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Actor { get; set; } = "";
    public string Action { get; set; } = "";
    public string Entity { get; set; } = "";
    public string EntityKey { get; set; } = "";
    public string Details { get; set; } = "";
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

public class PriceQuote
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string QuoteNumber { get; set; } = "";
    public string CustomerName { get; set; } = "";
    public string? CustomerPhone { get; set; }
    public string? CustomerCompany { get; set; }
    public int ValidityDays { get; set; } = 7;
    public string? Notes { get; set; }
    public decimal SubtotalExTax { get; set; }
    public decimal TaxTotal { get; set; }
    public decimal TotalIncl { get; set; }
    public decimal OneTimeTotal { get; set; }
    public decimal MonthlyTotal { get; set; }
    public decimal YearlyTotal { get; set; }
    public string CreatedBy { get; set; } = "";
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public List<QuoteItem> Items { get; set; } = new();
}

public class QuoteItem
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid QuoteId { get; set; }
    public Guid? ProductId { get; set; }
    public string SkuSnapshot { get; set; } = "";
    public string NameSnapshot { get; set; } = "";
    public int Quantity { get; set; }
    public decimal UnitPriceIncl { get; set; }
    public decimal DiscountPct { get; set; }
    public decimal TaxRatePct { get; set; }
    public decimal LineTotalIncl { get; set; }
    public string? ConfigurationJson { get; set; }
}

/// <summary>Localhost vs cloud etc. Prices are alternative bases; null = price to confirm.</summary>
public class SoftwareDeploymentOption
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid ProductId { get; set; }
    public string NameEn { get; set; } = "";
    public string? NameAr { get; set; }
    public string? Description { get; set; }
    public decimal? OneTimePrice { get; set; }
    public decimal? MonthlyPrice { get; set; }
    public decimal? YearlyPrice { get; set; }
    public decimal? SetupFee { get; set; }
    public decimal? MinPrice { get; set; }
    public int? IncludedUsers { get; set; }
    public int? IncludedBranches { get; set; }
    public string? IncludedStorage { get; set; }
    public bool IsActive { get; set; }
    public bool IsDefault { get; set; }
    public int SortOrder { get; set; }
}

public class SoftwareFeatureModule
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid ProductId { get; set; }
    public string NameEn { get; set; } = "";
    public string? NameAr { get; set; }
    public string? Description { get; set; }
    /// <summary>module | addon</summary>
    public string Kind { get; set; } = "module";
    /// <summary>included | optional | required</summary>
    public string PricingType { get; set; } = "optional";
    /// <summary>flat | per_user | per_branch | per_device</summary>
    public string PricingUnit { get; set; } = "flat";
    public decimal? OneTimePrice { get; set; }
    public decimal? MonthlyPrice { get; set; }
    public decimal? YearlyPrice { get; set; }
    public decimal? MinPrice { get; set; }
    public bool IsActive { get; set; }
    public bool DefaultSelected { get; set; }
    public int SortOrder { get; set; }
}

public class SyncRun
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public DateTime StartedAt { get; set; } = DateTime.UtcNow;
    public DateTime? FinishedAt { get; set; }
    public string Status { get; set; } = "running";
    public int ProductsSeen { get; set; }
    public int Created { get; set; }
    public int Updated { get; set; }
    public int Missing { get; set; }
    public string? Message { get; set; }
    public List<SyncChange> Changes { get; set; } = new();
}

public class SyncChange
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid SyncRunId { get; set; }
    public string? Sku { get; set; }
    public string? StoreProductId { get; set; }
    public string ChangeType { get; set; } = "";
    public string Details { get; set; } = "";
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

public class Setting
{
    public string Key { get; set; } = "";
    public string Value { get; set; } = "";
}
