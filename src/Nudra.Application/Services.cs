using System.Text.Json;
using Nudra.Domain;

namespace Nudra.Application;

public class AppException(string message) : Exception(message);

public class AuthService(IUserRepository users, IPasswordHasher hasher, ITokenService tokens)
{
    public async Task<SetupStatus> StatusAsync()
        => new(await users.GetByRoleAsync("Admin") != null, await users.GetByRoleAsync("Sales") != null);

    /// <summary>First-run admin setup: closes permanently once an admin exists.</summary>
    public async Task<AuthResult> CreateAdminAsync(CreateAccountRequest r)
    {
        if (await users.GetByRoleAsync("Admin") != null)
            throw new AppException("Admin setup is already closed.");
        return await CreateAsync(r, "Admin");
    }

    /// <summary>Admin creates/replaces the ONE shared sales login.</summary>
    public async Task SetSalesLoginAsync(CreateAccountRequest r)
    {
        var existing = await users.GetByRoleAsync("Sales");
        if (existing == null) { await CreateAsync(r, "Sales"); return; }
        existing.Email = r.Email.Trim().ToLowerInvariant();
        existing.PasswordHash = hasher.Hash(r.Password);
        existing.DisplayName = string.IsNullOrWhiteSpace(r.DisplayName) ? "Sales" : r.DisplayName;
        await users.SaveAsync();
    }

    private async Task<AuthResult> CreateAsync(CreateAccountRequest r, string role)
    {
        if (string.IsNullOrWhiteSpace(r.Email) || r.Password.Length < 8)
            throw new AppException("Email is required and password must be at least 8 characters.");
        var user = new UserAccount
        {
            Email = r.Email.Trim().ToLowerInvariant(),
            PasswordHash = hasher.Hash(r.Password),
            Role = role,
            DisplayName = string.IsNullOrWhiteSpace(r.DisplayName) ? role : r.DisplayName
        };
        await users.AddAsync(user);
        await users.SaveAsync();
        return new AuthResult(tokens.CreateToken(user), user.Role, user.Email, user.DisplayName);
    }

    public async Task<AuthResult> LoginAsync(LoginRequest r)
    {
        var user = await users.GetByEmailAsync(r.Email.Trim().ToLowerInvariant());
        if (user == null || !hasher.Verify(r.Password, user.PasswordHash))
            throw new AppException("Invalid email or password.");
        return new AuthResult(tokens.CreateToken(user), user.Role, user.Email, user.DisplayName);
    }
}

public class CatalogService(IProductRepository products)
{
    public async Task<CatalogResult> GetAsync(CatalogQuery q)
    {
        var visible = (await products.GetAllAsync(includeHidden: false)).Where(p => p.IsActive).ToList();
        var sections = Sections.All.Select(s => new SectionCount(s, visible.Count(p => p.Section == s))).ToList();
        var saleCount = visible.Count(p => p.OnSale);

        IEnumerable<Product> list = visible;
        if (q.SaleOnly) list = list.Where(p => p.OnSale);
        if (!string.IsNullOrWhiteSpace(q.Section)) list = list.Where(p => p.Section == q.Section);
        var inSection = list.ToList();
        var subGroups = inSection.GroupBy(p => p.SubGroup)
            .Select(g => new SubGroupCount(g.Key, g.Count()))
            .OrderByDescending(g => g.Count).ThenBy(g => g.SubGroup).ToList();
        var sizes = inSection.Where(p => !string.IsNullOrWhiteSpace(p.Size))
            .Select(p => p.Size!).Distinct().OrderBy(s => s).ToList();

        // Search and every filter combine with AND (the old V2 bug must not return).
        if (!string.IsNullOrWhiteSpace(q.SubGroup)) list = list.Where(p => p.SubGroup == q.SubGroup);
        if (!string.IsNullOrWhiteSpace(q.Search))
        {
            var s = q.Search.Trim().ToLowerInvariant();
            list = list.Where(p => p.NameFull.ToLowerInvariant().Contains(s)
                || p.Sku.ToLowerInvariant().Contains(s)
                || (p.Barcode ?? "").ToLowerInvariant().Contains(s)
                || (p.Brand ?? "").ToLowerInvariant().Contains(s));
        }
        if (!string.IsNullOrWhiteSpace(q.Availability)) list = list.Where(p => p.Availability == q.Availability);
        if (!string.IsNullOrWhiteSpace(q.Location)) list = list.Where(p => p.Qty(q.Location) > 0);
        if (!string.IsNullOrWhiteSpace(q.Size)) list = list.Where(p => p.Size == q.Size);

        list = q.Sort switch
        {
            "name" => list.OrderBy(p => p.NameFull),
            "price_asc" => list.OrderBy(p => p.PriceIncl ?? decimal.MaxValue),
            "price_desc" => list.OrderByDescending(p => p.PriceIncl ?? -1),
            "qty_desc" => list.OrderByDescending(p => p.TotalQty),
            _ => list.OrderByDescending(p => p.IsPinned).ThenBy(p => Array.IndexOf(Sections.All, p.Section)).ThenBy(p => p.SubGroup).ThenBy(p => p.Sku)
        };
        return new CatalogResult(list.Select(ProductDto.From).ToList(), sections, subGroups,
            saleCount, visible.Count, sizes);
    }

    public async Task<ProductDto> GetVisibleAsync(Guid id)
    {
        var p = await products.GetByIdAsync(id);
        if (p == null || !p.IsActive) throw new AppException("Product not found.");
        return ProductDto.From(p);
    }
}

public class AdminProductService(IProductRepository products, ILogRepository logs)
{
    public async Task<AdminStats> StatsAsync()
    {
        var all = await products.GetAllAsync(includeHidden: true);
        return new AdminStats(all.Count,
            all.Count(p => !string.IsNullOrWhiteSpace(p.Review)),
            all.Count(p => !p.IsActive),
            all.Count(p => p.OnSale),
            all.Count(p => p.Availability == "to_confirm"),
            all.Count(p => p.MinPrice == null));
    }

    public async Task<List<ProductDto>> ListAsync(AdminQuery q)
    {
        IEnumerable<Product> list = await products.GetAllAsync(includeHidden: true);
        if (!string.IsNullOrWhiteSpace(q.Section)) list = list.Where(p => p.Section == q.Section);
        if (!string.IsNullOrWhiteSpace(q.SubGroup)) list = list.Where(p => p.SubGroup == q.SubGroup);
        if (!string.IsNullOrWhiteSpace(q.Availability)) list = list.Where(p => p.Availability == q.Availability);
        if (!string.IsNullOrWhiteSpace(q.Location)) list = list.Where(p => p.Qty(q.Location) > 0);
        if (!string.IsNullOrWhiteSpace(q.Search))
        {
            var s = q.Search.Trim().ToLowerInvariant();
            list = list.Where(p => p.NameFull.ToLowerInvariant().Contains(s)
                || p.Sku.ToLowerInvariant().Contains(s)
                || (p.Barcode ?? "").ToLowerInvariant().Contains(s)
                || (p.Brand ?? "").ToLowerInvariant().Contains(s));
        }
        list = q.ExtraFilter switch
        {
            "hidden" => list.Where(p => !p.IsActive),
            "review" => list.Where(p => !string.IsNullOrWhiteSpace(p.Review)),
            "sale" => list.Where(p => p.OnSale),
            "pinned" => list.Where(p => p.IsPinned),
            "no_minimum" => list.Where(p => p.MinPrice == null),
            "no_image" => list.Where(p => string.IsNullOrWhiteSpace(p.ImageUrl)),
            "no_price" => list.Where(p => p.PriceIncl == null),
            "missing_from_store" => list.Where(p => p.MissingFromStore),
            _ => list
        };
        return list.OrderBy(p => Array.IndexOf(Sections.All, p.Section)).ThenBy(p => p.Sku).Select(ProductDto.From).ToList();
    }

    private static void Apply(Product p, ProductUpsert u)
    {
        p.Sku = u.Sku.Trim(); p.Barcode = u.Barcode; p.Section = u.Section; p.SubGroup = u.SubGroup;
        p.Brand = u.Brand; p.NameFull = u.NameFull; p.NameAr = u.NameAr; p.Size = u.Size;
        p.Unit = u.Unit; p.LabelsPerRoll = u.LabelsPerRoll; p.ImageUrl = u.ImageUrl;
        p.PriceIncl = u.PriceIncl; p.TaxRatePct = u.TaxRatePct; p.DiscountPct = u.DiscountPct;
        p.DealerPrice = u.DealerPrice; p.MinPrice = u.MinPrice; p.CostPrice = u.CostPrice;
        p.Availability = u.Availability; p.IsActive = u.IsActive; p.OnSale = u.OnSale;
        p.SaleUntil = u.SaleUntil; p.IsPinned = u.IsPinned; p.Condition = u.Condition;
        p.Review = u.Review; p.Description = u.Description; p.NoteForSales = u.NoteForSales;
        p.Supplier = u.Supplier; p.UpdatedAt = DateTime.UtcNow;
        SetQty(p, StockLocations.Company, u.QtyCompany);
        SetQty(p, StockLocations.Warehouse, u.QtyWarehouse);
        SetQty(p, StockLocations.Sahab, u.QtySahab);
    }

    private static void SetQty(Product p, string location, int qty)
    {
        var row = p.StockLevels.FirstOrDefault(s => s.Location == location);
        if (row == null) p.StockLevels.Add(new StockLevel { ProductId = p.Id, Location = location, Quantity = qty });
        else row.Quantity = qty;
    }

    private async Task Audit(string actor, string action, string sku, string details)
        => await logs.AddAuditAsync(new AuditLog { Actor = actor, Action = action, Entity = "Product", EntityKey = sku, Details = details });

    public async Task<ProductDto> CreateAsync(ProductUpsert u, string actor)
    {
        if (string.IsNullOrWhiteSpace(u.Sku) || string.IsNullOrWhiteSpace(u.NameFull))
            throw new AppException("SKU and name are required.");
        if (await products.GetBySkuAsync(u.Sku.Trim()) != null)
            throw new AppException($"SKU {u.Sku} already exists. SKUs are never reused.");
        var p = new Product { Source = "admin" };
        Apply(p, u);
        await products.AddAsync(p);
        await Audit(actor, "create", p.Sku, p.NameFull);
        await products.SaveAsync();
        return ProductDto.From(p);
    }

    public async Task<ProductDto> UpdateAsync(Guid id, ProductUpsert u, string actor)
    {
        var p = await products.GetByIdAsync(id) ?? throw new AppException("Product not found.");
        var clash = await products.GetBySkuAsync(u.Sku.Trim());
        if (clash != null && clash.Id != id) throw new AppException($"SKU {u.Sku} already exists.");
        Apply(p, u);
        await Audit(actor, "update", p.Sku, p.NameFull);
        await products.SaveAsync();
        return ProductDto.From(p);
    }

    public async Task<ProductDto> AdjustStockAsync(Guid id, StockAdjustRequest r, string actor)
    {
        if (!StockLocations.All.Contains(r.Location)) throw new AppException("Unknown location.");
        var p = await products.GetByIdAsync(id) ?? throw new AppException("Product not found.");
        var next = p.Qty(r.Location) + r.Delta;
        if (next < 0) throw new AppException("Stock cannot go below zero.");
        SetQty(p, r.Location, next);
        if (p.TotalQty > 0 && p.Availability == "to_confirm") p.Availability = "available";
        p.UpdatedAt = DateTime.UtcNow;
        await Audit(actor, "stock_adjust", p.Sku, $"{r.Location} {(r.Delta >= 0 ? "+" : "")}{r.Delta} → {next}");
        await products.SaveAsync();
        return ProductDto.From(p);
    }

    public async Task<ProductDto> ToggleAsync(Guid id, string flag, string actor)
    {
        var p = await products.GetByIdAsync(id) ?? throw new AppException("Product not found.");
        switch (flag)
        {
            case "hidden": p.IsActive = !p.IsActive; break;
            case "pinned": p.IsPinned = !p.IsPinned; break;
            case "sale": p.OnSale = !p.OnSale; break;
            default: throw new AppException("Unknown flag.");
        }
        p.UpdatedAt = DateTime.UtcNow;
        await Audit(actor, $"toggle_{flag}", p.Sku, p.NameFull);
        await products.SaveAsync();
        return ProductDto.From(p);
    }

    /// <summary>Full delete. Sales/quote history keeps its SKU+name snapshot (FK set null).</summary>
    public async Task DeleteAsync(Guid id, DeleteRequest r, string actor)
    {
        var p = await products.GetByIdAsync(id) ?? throw new AppException("Product not found.");
        if (!string.Equals(r.ConfirmSku.Trim(), p.Sku, StringComparison.Ordinal))
            throw new AppException("Type the exact SKU to confirm deletion.");
        await Audit(actor, "delete", p.Sku, p.NameFull);
        products.Remove(p);
        await products.SaveAsync();
    }
}

public class SalesOpsService(IProductRepository products, ILogRepository logs, IQuoteRepository quotes)
{
    /// <summary>Record a sale: deducts ONE location, enforces the minimum-price floor.</summary>
    public async Task<SalesLog> RecordSaleAsync(RecordSaleRequest r, string actor)
    {
        var p = await products.GetByIdAsync(r.ProductId) ?? throw new AppException("Product not found.");
        if (!p.IsActive) throw new AppException("This product is hidden from sales.");
        if (r.Quantity <= 0) throw new AppException("Quantity must be positive.");
        if (!StockLocations.All.Contains(r.Location)) throw new AppException("Unknown location.");
        var unit = r.UnitPriceIncl ?? (p.PriceIncl.HasValue
            ? PriceCalculator.DiscountedIncl(p.PriceIncl.Value, r.DiscountPct)
            : throw new AppException("This product has no price yet — set the unit price."));
        var error = PriceCalculator.ValidateUnitPrice(unit, r.DiscountPct, p.MinPrice, p.PriceIncl);
        if (error != null) throw new AppException(error);
        var row = p.StockLevels.FirstOrDefault(s => s.Location == r.Location);
        var available = row?.Quantity ?? 0;
        var isSoftware = p.Section == Sections.Iot;
        if (!isSoftware && available < r.Quantity)
            throw new AppException($"Only {available} in {r.Location}.");
        if (!isSoftware && row != null) row.Quantity -= r.Quantity;
        var totalIncl = PriceCalculator.Round(unit * r.Quantity);
        var log = new SalesLog
        {
            ProductId = p.Id, SkuSnapshot = p.Sku, NameSnapshot = p.NameFull, Location = r.Location,
            Quantity = r.Quantity, UnitPriceIncl = PriceCalculator.Round(unit), DiscountPct = r.DiscountPct,
            TaxRatePct = p.TaxRatePct, TotalIncl = totalIncl,
            TotalExTax = PriceCalculator.ExTax(totalIncl, p.TaxRatePct),
            ConfigurationJson = r.ConfigurationJson, CreatedBy = actor
        };
        await logs.AddSalesAsync(log);
        await logs.AddAuditAsync(new AuditLog
        { Actor = actor, Action = "record_sale", Entity = "Product", EntityKey = p.Sku, Details = $"{r.Quantity} from {r.Location} @ {unit:0.00}" });
        await products.SaveAsync(); // stock + logs commit together (one DbContext)
        return log;
    }

    /// <summary>Price quote with full snapshot; never deducts stock.</summary>
    public async Task<PriceQuote> CreateQuoteAsync(QuoteRequest r, string actor)
    {
        if (string.IsNullOrWhiteSpace(r.CustomerName)) throw new AppException("Customer name is required.");
        if (r.Lines.Count == 0) throw new AppException("Add at least one item.");
        var quote = new PriceQuote
        {
            QuoteNumber = $"Q-{DateTime.UtcNow:yyyyMMdd}-{(await quotes.CountAsync()) + 1:000}",
            CustomerName = r.CustomerName, CustomerPhone = r.CustomerPhone,
            CustomerCompany = r.CustomerCompany, ValidityDays = r.ValidityDays,
            Notes = r.Notes, CreatedBy = actor
        };
        foreach (var line in r.Lines)
        {
            var p = await products.GetByIdAsync(line.ProductId) ?? throw new AppException("A quote item was not found.");
            var unit = line.UnitPriceIncl ?? (p.PriceIncl.HasValue
                ? PriceCalculator.DiscountedIncl(p.PriceIncl.Value, line.DiscountPct)
                : throw new AppException($"{p.Sku} has no price yet — set the unit price."));
            var error = PriceCalculator.ValidateUnitPrice(unit, line.DiscountPct, p.MinPrice, p.PriceIncl);
            if (error != null) throw new AppException($"{p.Sku}: {error}");
            var lineTotal = PriceCalculator.Round(unit * line.Quantity);
            quote.Items.Add(new QuoteItem
            {
                ProductId = p.Id, SkuSnapshot = p.Sku, NameSnapshot = p.NameFull,
                Quantity = line.Quantity, UnitPriceIncl = PriceCalculator.Round(unit),
                DiscountPct = line.DiscountPct, TaxRatePct = p.TaxRatePct,
                LineTotalIncl = lineTotal, ConfigurationJson = line.ConfigurationJson
            });
            quote.TotalIncl += lineTotal;
            quote.SubtotalExTax += PriceCalculator.ExTax(lineTotal, p.TaxRatePct);
            quote.OneTimeTotal += line.ConfigOneTime ?? lineTotal;
            quote.MonthlyTotal += line.ConfigMonthly ?? 0;
            quote.YearlyTotal += line.ConfigYearly ?? 0;
        }
        quote.TaxTotal = PriceCalculator.Round(quote.TotalIncl - quote.SubtotalExTax);
        quote.TotalIncl = PriceCalculator.Round(quote.TotalIncl);
        quote.SubtotalExTax = PriceCalculator.Round(quote.SubtotalExTax);
        await quotes.AddAsync(quote);
        await logs.AddAuditAsync(new AuditLog
        { Actor = actor, Action = "create_quote", Entity = "PriceQuote", EntityKey = quote.QuoteNumber, Details = r.CustomerName });
        await quotes.SaveAsync();
        return quote;
    }
}

public class ConfiguratorService(IProductRepository products, IConfiguratorRepository config)
{
    public async Task<ConfiguratorDto> GetAsync(Guid productId, bool admin)
    {
        var p = await products.GetByIdAsync(productId) ?? throw new AppException("Product not found.");
        var deps = await config.GetDeploymentsAsync(productId, activeOnly: !admin);
        var mods = await config.GetModulesAsync(productId, activeOnly: !admin);
        return new ConfiguratorDto(p.Id, p.Sku, p.NameFull, p.PriceIncl,
            deps.Select(d => new DeploymentDto(d.Id, d.ProductId, d.NameEn, d.NameAr, d.Description,
                d.OneTimePrice, d.MonthlyPrice, d.YearlyPrice, d.SetupFee, d.MinPrice,
                d.IncludedUsers, d.IncludedBranches, d.IncludedStorage, d.IsActive, d.IsDefault, d.SortOrder)).ToList(),
            mods.Select(m => new ModuleDto(m.Id, m.ProductId, m.NameEn, m.NameAr, m.Description, m.Kind,
                m.PricingType, m.PricingUnit, m.OneTimePrice, m.MonthlyPrice, m.YearlyPrice, m.MinPrice,
                m.IsActive, m.DefaultSelected, m.SortOrder)).ToList());
    }

    public async Task<ConfigureResult> ConfigureAsync(Guid productId, ConfigureRequest r)
    {
        var p = await products.GetByIdAsync(productId) ?? throw new AppException("Product not found.");
        SoftwareDeploymentOption? dep = null;
        if (r.DeploymentId.HasValue)
        {
            dep = await config.GetDeploymentAsync(r.DeploymentId.Value);
            if (dep == null || dep.ProductId != productId || !dep.IsActive)
                throw new AppException("Deployment option not available.");
        }
        var allMods = await config.GetModulesAsync(productId, activeOnly: true);
        var selected = new List<(SoftwareFeatureModule, int)>();
        foreach (var m in allMods.Where(m => m.PricingType is "included" or "required"))
            selected.Add((m, 1));
        foreach (var sel in r.Modules)
        {
            var m = allMods.FirstOrDefault(x => x.Id == sel.ModuleId)
                ?? throw new AppException("A selected module is not available.");
            if (selected.All(x => x.Item1.Id != m.Id)) selected.Add((m, Math.Max(1, sel.Units)));
        }
        var totals = PriceCalculator.ConfiguratorTotals(dep, selected);
        var snapshot = new
        {
            product = p.Sku,
            deployment = dep == null ? null : new { dep.NameEn, dep.OneTimePrice, dep.MonthlyPrice, dep.YearlyPrice, dep.SetupFee },
            modules = selected.Select(x => new { x.Item1.NameEn, x.Item1.Kind, x.Item1.PricingType, x.Item1.PricingUnit, Units = x.Item2, x.Item1.OneTimePrice, x.Item1.MonthlyPrice, x.Item1.YearlyPrice }),
            totals.OneTime, totals.Monthly, totals.Yearly, totals.PriceToConfirm
        };
        var summary = $"{p.NameFull}" + (dep != null ? $" — {dep.NameEn}" : "")
            + (selected.Count > 0 ? " + " + string.Join(", ", selected.Select(x => x.Item1.NameEn)) : "");
        return new ConfigureResult(totals.OneTime, totals.Monthly, totals.Yearly, totals.PriceToConfirm,
            summary, JsonSerializer.Serialize(snapshot));
    }
}


/// <summary>
/// Owner rules for a product with no image, in order:
/// 1. Copy the image of a sibling with the same name differing only in
///    pack quantity (e.g. 500 vs 1000 labels/roll), in either direction.
///    A copy happens only when exactly one distinct sibling image matches
///    (same section/sub-group preferred); ambiguous matches stay empty.
/// 2. Otherwise copy from the same label TYPE (name prefix before the
///    size, e.g. "Semi Gloss Label") with the closest dimensions:
///    aspect-ratio difference first, then area difference, so exact
///    swapped dimensions (5x7.5 vs 7.5x5) win. Types never merge:
///    "Thermal Transfer PP Label" != "Thermal Transfer PP matt Label".
///    Products with no dimensions in the name (Silver void has no
///    same-type candidate; ribbons/used POS/computers/touch screen have
///    no size) stay imageless.
/// Data fix, idempotent: only empty imageUrl values are filled, existing
/// images are never overwritten. Runs at startup (backfills the live DB)
/// and after every Excel import.
/// </summary>
public class ImageBackfillService(IProductRepository products, ILogRepository logs)
{
    public record Result(List<(string Sku, string FromSku)> Copied, List<string> Ambiguous);

    public async Task<Result> RunAsync(string actor)
    {
        var all = await products.GetAllAsync(includeHidden: true);
        // Snapshot sources first so copies never chain within one run.
        var withImage = all.Where(p => !string.IsNullOrWhiteSpace(p.ImageUrl)).ToList();
        var copied = new List<(string, string)>();
        var ambiguous = new List<string>();

        foreach (var p in all.Where(p => string.IsNullOrWhiteSpace(p.ImageUrl)))
        {
            var key = NormalizeName(p.NameFull);
            if (key.Length == 0) continue;
            var siblings = withImage.Where(s => s.Id != p.Id && NormalizeName(s.NameFull) == key).ToList();
            if (siblings.Count == 0) continue;
            var sameGroup = siblings.Where(s => s.Section == p.Section && s.SubGroup == p.SubGroup).ToList();
            var pool = sameGroup.Count > 0 ? sameGroup : siblings;
            var images = pool.Select(s => s.ImageUrl!).Distinct().ToList();
            if (images.Count != 1) { ambiguous.Add(p.Sku); continue; }
            var from = pool.First(s => s.ImageUrl == images[0]);
            p.ImageUrl = images[0];
            copied.Add((p.Sku, from.Sku));
            await logs.AddAuditAsync(new AuditLog
            {
                Actor = actor, Action = "image_backfill", Entity = "Product", EntityKey = p.Sku,
                Details = $"Copied image from sibling {from.Sku} (same name, pack quantity differs)"
            });
        }

        // Pass 2: same label type, closest dimensions. Sources are still
        // the original snapshot, so copies never chain within one run.
        foreach (var p in all.Where(p => string.IsNullOrWhiteSpace(p.ImageUrl)))
        {
            var type = TypeKey(p.NameFull);
            var dims = ParseDimensions(p.NameFull);
            if (type.Length == 0 || dims == null) continue;
            var best = withImage
                .Where(s => s.Id != p.Id && s.Section == p.Section && TypeKey(s.NameFull) == type)
                .Select(s => (Product: s, Dims: ParseDimensions(s.NameFull)))
                .Where(x => x.Dims != null)
                .OrderBy(x => AspectDiff(dims.Value, x.Dims!.Value))
                .ThenBy(x => AreaDiff(dims.Value, x.Dims!.Value))
                .ThenBy(x => x.Product.Sku, StringComparer.Ordinal)
                .FirstOrDefault();
            if (best.Product == null) continue;
            ambiguous.Remove(p.Sku);
            p.ImageUrl = best.Product.ImageUrl;
            copied.Add((p.Sku, best.Product.Sku));
            await logs.AddAuditAsync(new AuditLog
            {
                Actor = actor, Action = "image_backfill", Entity = "Product", EntityKey = p.Sku,
                Details = $"Copied image from {best.Product.Sku} (same type '{type}', closest size " +
                          $"{dims.Value.W:0.##}x{dims.Value.H:0.##}cm <- {best.Dims!.Value.W:0.##}x{best.Dims.Value.H:0.##}cm)"
            });
        }
        if (copied.Count > 0) await products.SaveAsync();
        return new Result(copied, ambiguous);
    }

    // Aspect ratio is orientation-free (max/min), so swapped dimensions
    // (5x7.5 vs 7.5x5) score a perfect 0 on both measures and win.
    private static double AspectDiff((double W, double H) a, (double W, double H) b)
        => Math.Abs(Math.Log(Ratio(a) / Ratio(b)));
    private static double AreaDiff((double W, double H) a, (double W, double H) b)
        => Math.Abs(Math.Log((a.W * a.H) / (b.W * b.H)));
    private static double Ratio((double W, double H) d) => Math.Max(d.W, d.H) / Math.Min(d.W, d.H);

    private static readonly System.Text.RegularExpressions.Regex DimensionRegex = new(
        @"(\d+(?:\.\d+)?)\s*(cm|mm|inch|in)?\s*[x*]\s*(\d+(?:\.\d+)?)\s*(cm|mm|inch|in)?",
        System.Text.RegularExpressions.RegexOptions.Compiled);

    /// <summary>First W x H in the name, converted to cm (inch x2.54,
    /// mm /10; a missing unit inherits the other side's, else cm).</summary>
    public static (double W, double H)? ParseDimensions(string name)
    {
        var m = DimensionRegex.Match(name.ToLowerInvariant().Replace('×', 'x'));
        if (!m.Success) return null;
        var unit1 = m.Groups[2].Value;
        var unit2 = m.Groups[4].Value;
        if (unit1.Length == 0) unit1 = unit2;
        if (unit2.Length == 0) unit2 = unit1;
        double ToCm(string value, string unit) => double.Parse(value,
            System.Globalization.CultureInfo.InvariantCulture) * unit switch
            { "inch" or "in" => 2.54, "mm" => 0.1, _ => 1.0 };
        var w = ToCm(m.Groups[1].Value, unit1);
        var h = ToCm(m.Groups[3].Value, unit2);
        return w > 0 && h > 0 ? (w, h) : null;
    }

    /// <summary>Label type = name prefix before the size, normalized
    /// (lowercase, punctuation to spaces, trailing "size" dropped).
    /// "Thermal Transfer PP Label 4 x 6 cm" -> "thermal transfer pp label";
    /// "Thermal Transfer PP matt Label (jewelry label) size 7.2cm x 85 mm"
    /// -> "thermal transfer pp matt label jewelry label" (a different
    /// type). No dimensions in the name -> empty (no type matching).</summary>
    public static string TypeKey(string name)
    {
        var s = name.ToLowerInvariant().Replace('×', 'x');
        var m = DimensionRegex.Match(s);
        if (!m.Success) return "";
        s = s[..m.Index];
        s = System.Text.RegularExpressions.Regex.Replace(s, @"[^a-z0-9]+", " ");
        s = System.Text.RegularExpressions.Regex.Replace(s, @"\s+", " ").Trim();
        while (s == "size" || s.EndsWith(" size")) s = s[..^4].Trim();
        return s;
    }

    /// <summary>Lowercase, strip pack-quantity tokens, punctuation to spaces.
    /// Size numbers (5 x 7.5 cm, 1 x 2 inch) are kept, so different sizes
    /// never match; only pack counts (300/500/1000/2000, Qty/Roll: N,
    /// N Labels/Roll) are removed.</summary>
    public static string NormalizeName(string name)
    {
        var s = name.ToLowerInvariant().Replace('×', 'x');
        s = System.Text.RegularExpressions.Regex.Replace(s, @"qty\s*/\s*roll\s*:?\s*[\d,]+", " ");
        s = System.Text.RegularExpressions.Regex.Replace(s, @"[\d,]+\s*labels?\s*/\s*roll", " ");
        s = System.Text.RegularExpressions.Regex.Replace(s, @"[\d,]+\s*labels?\b", " ");
        s = System.Text.RegularExpressions.Regex.Replace(s, @"\bpack\s+of\s+[\d,]+", " ");
        s = System.Text.RegularExpressions.Regex.Replace(s, @"\b\d{1,3}(,\d{3})+\b", " ");
        s = System.Text.RegularExpressions.Regex.Replace(s, @"\b\d{3,}\b", " ");
        s = System.Text.RegularExpressions.Regex.Replace(s, @"(\d)([a-z])", "$1 $2");
        s = System.Text.RegularExpressions.Regex.Replace(s, @"[^a-z0-9]+", " ");
        return System.Text.RegularExpressions.Regex.Replace(s, @"\s+", " ").Trim();
    }
}

public class ImportService(IProductRepository products, IExcelService excel, ILogRepository logs, ImageBackfillService imageBackfill)
{
    /// <summary>
    /// Migration import (admin Excel export / seed). Upserts by SKU and preserves
    /// every exported field. Used for the one-time migration and Excel update.
    /// </summary>
    public async Task<ImportResult> ImportAsync(Stream stream, string actor, bool isExcel)
    {
        var warnings = new List<string>();
        var incoming = excel.ReadProducts(stream, warnings);
        int created = 0, updated = 0;
        foreach (var inc in incoming)
        {
            var existing = await products.GetBySkuAsync(inc.Sku);
            if (existing == null)
            {
                await products.AddAsync(inc);
                created++;
            }
            else
            {
                CopyAll(inc, existing);
                updated++;
            }
        }
        await logs.AddAuditAsync(new AuditLog
        { Actor = actor, Action = "excel_import", Entity = "Product", EntityKey = "", Details = $"{incoming.Count} rows, {created} created, {updated} updated" });
        await products.SaveAsync();
        var backfill = await imageBackfill.RunAsync(actor);
        foreach (var (sku, fromSku) in backfill.Copied)
            warnings.Add($"Image copied to {sku} from sibling {fromSku}.");
        foreach (var sku in backfill.Ambiguous)
            warnings.Add($"Image for {sku} left empty: multiple different sibling images match.");
        return new ImportResult(incoming.Count, created, updated, warnings);
    }

    private static void CopyAll(Product from, Product to)
    {
        to.Barcode = from.Barcode; to.Section = from.Section; to.SubGroup = from.SubGroup;
        to.Brand = from.Brand; to.NameFull = from.NameFull; to.NameAr = from.NameAr;
        to.Size = from.Size; to.Unit = from.Unit; to.LabelsPerRoll = from.LabelsPerRoll;
        to.ImageUrl = from.ImageUrl; to.StoreProductId = from.StoreProductId;
        to.StoreCategory = from.StoreCategory; to.PriceIncl = from.PriceIncl;
        to.TaxRatePct = from.TaxRatePct; to.DiscountPct = from.DiscountPct;
        to.DealerPrice = from.DealerPrice; to.MinPrice = from.MinPrice; to.CostPrice = from.CostPrice;
        to.Availability = from.Availability; to.IsActive = from.IsActive; to.OnSale = from.OnSale;
        to.SaleUntil = from.SaleUntil; to.IsPinned = from.IsPinned; to.Condition = from.Condition;
        to.Review = from.Review; to.Description = from.Description; to.DescriptionAr = from.DescriptionAr;
        to.Source = from.Source; to.Notes = from.Notes; to.NoteForSales = from.NoteForSales;
        to.Supplier = from.Supplier; to.AtOffice = from.AtOffice; to.AvailableAtSource = from.AvailableAtSource;
        to.UpdatedAt = DateTime.UtcNow;
        foreach (var loc in StockLocations.All)
        {
            var row = to.StockLevels.FirstOrDefault(s => s.Location == loc);
            if (row == null) to.StockLevels.Add(new StockLevel { ProductId = to.Id, Location = loc, Quantity = from.Qty(loc) });
            else row.Quantity = from.Qty(loc);
        }
    }
}

/// <summary>
/// Store sync. Store owns name/brand/image/list price/specs. It NEVER touches
/// stock, minimum, discount, hidden/pinned/on-sale, SKU, or IoT prices.
/// New store product = hidden draft to-review; missing = flagged, never deleted.
/// </summary>
public class SyncService(IProductRepository products, IStoreSyncSource store, ISyncRepository syncRepo)
{
    public async Task<SyncResultDto> RunAsync(CancellationToken ct = default)
    {
        var run = new SyncRun();
        await syncRepo.AddRunAsync(run);
        try
        {
            var remote = await store.FetchAllAsync(ct);
            run.ProductsSeen = remote.Count;
            var local = await products.GetAllAsync(includeHidden: true);
            var byStoreId = local.Where(p => p.StoreProductId != null)
                .GroupBy(p => p.StoreProductId!).ToDictionary(g => g.Key, g => g.First());
            var byName = local.GroupBy(p => p.NameFull.Trim().ToLowerInvariant())
                .ToDictionary(g => g.Key, g => g.First());
            var seenIds = new HashSet<string>();

            foreach (var r in remote)
            {
                seenIds.Add(r.Id);
                Product? p = byStoreId.TryGetValue(r.Id, out var a) ? a
                    : byName.TryGetValue(r.Name.Trim().ToLowerInvariant(), out var b) ? b : null;
                if (p == null)
                {
                    var draft = new Product
                    {
                        Sku = "NUD-SYNC-" + r.Id[..8].ToUpperInvariant(),
                        Section = Sections.Printers, SubGroup = "New from store (to review)",
                        Brand = r.Brand, NameFull = r.Name, ImageUrl = r.ImageUrl,
                        StoreProductId = r.Id, StoreCategory = r.Category, PriceIncl = r.PriceIncl,
                        Description = r.Description, IsActive = false, Availability = "to_confirm",
                        Source = "store_sync", Review = "New from store — to review: set section, stock and minimum price, then show."
                    };
                    foreach (var loc in StockLocations.All)
                        draft.StockLevels.Add(new StockLevel { ProductId = draft.Id, Location = loc, Quantity = 0 });
                    await products.AddAsync(draft);
                    run.Created++;
                    run.Changes.Add(new SyncChange { SyncRunId = run.Id, Sku = draft.Sku, StoreProductId = r.Id, ChangeType = "created_hidden_draft", Details = r.Name });
                    continue;
                }
                var changes = new List<string>();
                if (p.StoreProductId == null) { p.StoreProductId = r.Id; changes.Add("linked store id"); }
                if (p.NameFull != r.Name) { changes.Add($"name: {p.NameFull} → {r.Name}"); p.NameFull = r.Name; }
                if (!string.IsNullOrWhiteSpace(r.Brand) && p.Brand != r.Brand) { p.Brand = r.Brand; changes.Add("brand"); }
                // A manually uploaded image (/uploads/...) is the admin's
                // choice: sync must never overwrite it with the store image.
                var manualImage = p.ImageUrl?.StartsWith("/uploads/", StringComparison.OrdinalIgnoreCase) == true;
                if (!manualImage && !string.IsNullOrWhiteSpace(r.ImageUrl) && p.ImageUrl != r.ImageUrl) { p.ImageUrl = r.ImageUrl; changes.Add("image"); }
                if (r.PriceIncl.HasValue && p.PriceIncl != r.PriceIncl)
                { changes.Add($"price incl: {p.PriceIncl} → {r.PriceIncl}"); p.PriceIncl = r.PriceIncl; }
                if (!string.IsNullOrWhiteSpace(r.Description) && p.Description != r.Description)
                { p.Description = r.Description; changes.Add("specifications"); }
                if (p.MissingFromStore) { p.MissingFromStore = false; changes.Add("back in store"); }
                if (changes.Count > 0)
                {
                    p.UpdatedAt = DateTime.UtcNow;
                    run.Updated++;
                    run.Changes.Add(new SyncChange { SyncRunId = run.Id, Sku = p.Sku, StoreProductId = r.Id, ChangeType = "updated", Details = string.Join("; ", changes) });
                }
            }

            foreach (var p in local.Where(p => p.StoreProductId != null && !seenIds.Contains(p.StoreProductId)))
            {
                if (!p.MissingFromStore)
                {
                    p.MissingFromStore = true;
                    run.Missing++;
                    run.Changes.Add(new SyncChange { SyncRunId = run.Id, Sku = p.Sku, StoreProductId = p.StoreProductId, ChangeType = "missing_from_store", Details = p.NameFull });
                }
            }
            run.Status = "ok";
            run.FinishedAt = DateTime.UtcNow;
            await products.SaveAsync();
        }
        catch (Exception ex)
        {
            run.Status = "failed";
            run.Message = ex.Message;
            run.FinishedAt = DateTime.UtcNow;
            await syncRepo.SaveAsync();
        }
        return new SyncResultDto(run.Id, run.Status, run.ProductsSeen, run.Created, run.Updated, run.Missing, run.Message);
    }
}
