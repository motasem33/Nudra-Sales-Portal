using Nudra.Domain;

namespace Nudra.Application;

public record LoginRequest(string Email, string Password);
public record AuthResult(string Token, string Role, string Email, string DisplayName);
public record SetupStatus(bool AdminExists, bool SalesExists);
public record CreateAccountRequest(string Email, string Password, string DisplayName);

public record ProductDto(
    Guid Id, string Sku, string? Barcode, string Section, string SubGroup, string? Brand,
    string NameFull, string? NameAr, string? Size, string Unit, int? LabelsPerRoll,
    string? ImageUrl, string? StoreProductId, string? StoreCategory,
    decimal? PriceIncl, decimal? PriceExTax, decimal TaxRatePct, decimal DiscountPct,
    decimal? PriceAfterDiscountIncl, decimal? DealerPrice, decimal? MinPrice, decimal? CostPrice,
    decimal? LowestPrice, bool MinimumSet,
    int QtyCompany, int QtyWarehouse, int QtySahab, int TotalQty, long? TotalLabelsKnown,
    string Availability, bool IsActive, bool OnSale, DateTime? SaleUntil, bool IsPinned,
    string? Condition, string? Review, string? Description, string? DescriptionAr,
    string? Source, string? Notes, string? NoteForSales, string? Supplier,
    bool MissingFromStore)
{
    public static ProductDto From(Product p) => new(
        p.Id, p.Sku, p.Barcode, p.Section, p.SubGroup, p.Brand, p.NameFull, p.NameAr, p.Size,
        p.Unit, p.LabelsPerRoll, p.ImageUrl, p.StoreProductId, p.StoreCategory,
        p.PriceIncl,
        p.PriceIncl.HasValue ? PriceCalculator.ExTax(p.PriceIncl.Value, p.TaxRatePct) : null,
        p.TaxRatePct, p.DiscountPct,
        p.PriceIncl.HasValue ? PriceCalculator.DiscountedIncl(p.PriceIncl.Value, p.DiscountPct) : null,
        p.DealerPrice, p.MinPrice, p.CostPrice,
        PriceCalculator.LowestPrice(p.PriceIncl, p.DiscountPct, p.MinPrice), p.MinPrice.HasValue,
        p.Qty(StockLocations.Company), p.Qty(StockLocations.Warehouse), p.Qty(StockLocations.Sahab),
        p.TotalQty,
        p.LabelsPerRoll.HasValue && p.TotalQty > 0 ? (long)p.LabelsPerRoll.Value * p.TotalQty : null,
        p.Availability, p.IsActive, p.OnSale, p.SaleUntil, p.IsPinned, p.Condition, p.Review,
        p.Description, p.DescriptionAr, p.Source, p.Notes, p.NoteForSales, p.Supplier, p.MissingFromStore);
}

public record CatalogQuery(string? Search, string? Section, string? SubGroup, bool SaleOnly,
    string? Availability, string? Location, string? Size, string Sort = "featured");

public record SectionCount(string Section, int Count);
public record SubGroupCount(string SubGroup, int Count);
public record CatalogResult(List<ProductDto> Products, List<SectionCount> Sections,
    List<SubGroupCount> SubGroups, int SaleCount, int TotalVisible, List<string> Sizes);

public record AdminStats(int Total, int ToReview, int Hidden, int OnSale, int QtyToConfirm, int NoMinimum);
public record AdminQuery(string? Search, string? Section, string? SubGroup, string? Availability,
    string? Location, string? ExtraFilter);

public class ProductUpsert
{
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
    public decimal? PriceIncl { get; set; }
    public decimal TaxRatePct { get; set; } = 16m;
    public decimal DiscountPct { get; set; }
    public decimal? DealerPrice { get; set; }
    public decimal? MinPrice { get; set; }
    public decimal? CostPrice { get; set; }
    public int QtyCompany { get; set; }
    public int QtyWarehouse { get; set; }
    public int QtySahab { get; set; }
    public string Availability { get; set; } = "to_confirm";
    public bool IsActive { get; set; } = true;
    public bool OnSale { get; set; }
    public DateTime? SaleUntil { get; set; }
    public bool IsPinned { get; set; }
    public string? Condition { get; set; }
    public string? Review { get; set; }
    public string? Description { get; set; }
    public string? NoteForSales { get; set; }
    public string? Supplier { get; set; }
}

public record StockAdjustRequest(string Location, int Delta);
public record DeleteRequest(string ConfirmSku);

public record RecordSaleRequest(Guid ProductId, string Location, int Quantity,
    decimal? UnitPriceIncl, decimal DiscountPct, string? ConfigurationJson);

public class QuoteLineInput
{
    public Guid ProductId { get; set; }
    public int Quantity { get; set; } = 1;
    public decimal? UnitPriceIncl { get; set; }
    public decimal DiscountPct { get; set; }
    public string? ConfigurationJson { get; set; }
    public decimal? ConfigOneTime { get; set; }
    public decimal? ConfigMonthly { get; set; }
    public decimal? ConfigYearly { get; set; }
}

public class QuoteRequest
{
    public string CustomerName { get; set; } = "";
    public string? CustomerPhone { get; set; }
    public string? CustomerCompany { get; set; }
    public int ValidityDays { get; set; } = 7;
    public string? Notes { get; set; }
    public List<QuoteLineInput> Lines { get; set; } = new();
}

public record DeploymentDto(Guid Id, Guid ProductId, string NameEn, string? NameAr, string? Description,
    decimal? OneTimePrice, decimal? MonthlyPrice, decimal? YearlyPrice, decimal? SetupFee,
    decimal? MinPrice, int? IncludedUsers, int? IncludedBranches, string? IncludedStorage,
    bool IsActive, bool IsDefault, int SortOrder);
public record ModuleDto(Guid Id, Guid ProductId, string NameEn, string? NameAr, string? Description,
    string Kind, string PricingType, string PricingUnit,
    decimal? OneTimePrice, decimal? MonthlyPrice, decimal? YearlyPrice, decimal? MinPrice,
    bool IsActive, bool DefaultSelected, int SortOrder);
public record ConfiguratorDto(Guid ProductId, string Sku, string NameFull, decimal? LegacyPriceIncl,
    List<DeploymentDto> Deployments, List<ModuleDto> Modules);
public record ConfigureRequest(Guid? DeploymentId, List<ConfigureModule> Modules);
public record ConfigureModule(Guid ModuleId, int Units);
public record ConfigureResult(decimal OneTime, decimal Monthly, decimal Yearly, bool PriceToConfirm,
    string Summary, string ConfigurationJson);

public record ImportResult(int Rows, int Created, int Updated, List<string> Warnings);
public record SyncResultDto(Guid RunId, string Status, int Seen, int Created, int Updated, int Missing, string? Message);
