using Microsoft.Extensions.Caching.Memory;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Nudra.Application;
using Nudra.Domain;

namespace Nudra.Api;

[ApiController]
[Route("api/[controller]")]
public abstract class ApiBase : ControllerBase
{
    protected string Actor => User.FindFirstValue(ClaimTypes.Email) ?? "sales (no login)";
    protected IActionResult Fail(AppException ex) => BadRequest(new { error = ex.Message });
}

[Route("api/auth")]
public class AuthController(AuthService auth) : ApiBase
{
    [HttpGet("setup-status")] public async Task<IActionResult> SetupStatus() => Ok(await auth.StatusAsync());

    /// <summary>First-run admin setup; closes after the first admin is created.</summary>
    [HttpPost("setup-admin")]
    public async Task<IActionResult> SetupAdmin(CreateAccountRequest r)
    { try { return Ok(await auth.CreateAdminAsync(r)); } catch (AppException ex) { return Fail(ex); } }

    [HttpPost("login")]
    public async Task<IActionResult> Login(LoginRequest r)
    { try { return Ok(await auth.LoginAsync(r)); } catch (AppException ex) { return Fail(ex); } }

    [Authorize(Roles = "Admin")]
    [HttpPost("sales-login")]
    public async Task<IActionResult> SalesLogin(CreateAccountRequest r)
    { try { await auth.SetSalesLoginAsync(r); return Ok(new { ok = true }); } catch (AppException ex) { return Fail(ex); } }
}

/// <summary>Sales catalogue. Open directly (owner decision: first page is sales,
/// no login); hidden items never returned. Admin stays login-only.</summary>
[AllowAnonymous]
[Route("api/catalog")]
public class CatalogController(CatalogService catalog, ConfiguratorService configurator, IMemoryCache cache) : ApiBase
{
    [HttpGet]
    public async Task<IActionResult> Get([FromQuery] string? search, [FromQuery] string? section,
        [FromQuery] string? subGroup, [FromQuery] bool saleOnly, [FromQuery] string? availability,
        [FromQuery] string? location, [FromQuery] string? size, [FromQuery] string sort = "featured")
    {
        // 10-second shared cache: 10 salespeople refreshing together hit
        // the database once. Stock changes show within 10 seconds.
        var key = $"catalog:{search}|{section}|{subGroup}|{saleOnly}|{availability}|{location}|{size}|{sort}";
        var result = await cache.GetOrCreateAsync(key, async entry =>
        {
            entry.AbsoluteExpirationRelativeToNow = TimeSpan.FromSeconds(10);
            return await catalog.GetAsync(new CatalogQuery(search, section, subGroup, saleOnly, availability, location, size, sort));
        });
        return Ok(result);
    }

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> GetOne(Guid id)
    { try { return Ok(await catalog.GetVisibleAsync(id)); } catch (AppException ex) { return Fail(ex); } }

    [HttpGet("{id:guid}/configurator")]
    public async Task<IActionResult> Configurator(Guid id)
    { try { return Ok(await configurator.GetAsync(id, admin: User.IsInRole("Admin"))); } catch (AppException ex) { return Fail(ex); } }

    [HttpPost("{id:guid}/configure")]
    public async Task<IActionResult> Configure(Guid id, ConfigureRequest r)
    { try { return Ok(await configurator.ConfigureAsync(id, r)); } catch (AppException ex) { return Fail(ex); } }
}

[AllowAnonymous]
[Route("api/sales")]
public class SalesController(SalesOpsService ops, IQuoteRepository quotes, QuotePdfService quotePdf,
    ILogRepository logs) : ApiBase
{
    [HttpPost("record")]
    public async Task<IActionResult> Record(RecordSaleRequest r)
    { try { return Ok(await ops.RecordSaleAsync(r, Actor)); } catch (AppException ex) { return Fail(ex); } }

    [HttpPost("quotes")]
    public async Task<IActionResult> CreateQuote(QuoteRequest r)
    { try { return Ok(await ops.CreateQuoteAsync(r, Actor)); } catch (AppException ex) { return Fail(ex); } }

    // Quote PDF in the owner's proposal-template design. The quote GUID is
    // unguessable and the sales page is open by owner decision, so this is
    // anonymous like quote creation; quotes are never listed anonymously.
    [HttpGet("quotes/{id:guid}/pdf")]
    public async Task<IActionResult> QuotePdf(Guid id, [FromQuery] string? lang = "ar")
    {
        var result = await quotePdf.GenerateAsync(id, lang);
        return result == null ? NotFound()
            : File(result.Value.Pdf, "application/pdf", result.Value.FileName);
    }

    /// <summary>Custom/external price quote PDF from the sales page.
    /// Anonymous like the rest of sales (owner decision: sales page open,
    /// no login); same validation/audit as the admin endpoint.</summary>
    [HttpPost("custom-quote/pdf")]
    [RequestSizeLimit(30_000_000)]
    public Task<IActionResult> CustomQuotePdf(CustomQuoteRequest r, [FromQuery] string? lang = "ar")
        => CustomQuotePdfEndpoint.HandleAsync(this, r, lang, Actor, quotePdf, logs);

    [Authorize(Roles = "Admin")]
    [HttpGet("quotes")] public async Task<IActionResult> Quotes() => Ok(await quotes.GetAllAsync());
    [Authorize(Roles = "Admin")]
    [HttpGet("quotes/{id:guid}")] public async Task<IActionResult> Quote(Guid id)
        => await quotes.GetByIdAsync(id) is { } q ? Ok(q) : NotFound();
}

[Authorize(Roles = "Admin")]
[Route("api/admin")]
public class AdminController(AdminProductService admin, IProductRepository products,
    ILogRepository logs, IExcelService excel, ImportService importer, SyncService sync,
    ISyncRepository syncRepo, ISettingsRepository settings, IConfiguratorRepository config,
    IWebHostEnvironment env, QuotePdfService quotePdf) : ApiBase
{
    [HttpGet("stats")] public async Task<IActionResult> Stats() => Ok(await admin.StatsAsync());

    /// <summary>Custom/external price quote PDF: staff price any item from
    /// another company in the proposal-template design. Stateless — the
    /// form (incl. optional base64 images) comes in the request, nothing
    /// is stored; generation is audit-logged.</summary>
    [HttpPost("custom-quote/pdf")]
    [RequestSizeLimit(30_000_000)]
    public Task<IActionResult> CustomQuotePdf(CustomQuoteRequest r, [FromQuery] string? lang = "ar")
        => CustomQuotePdfEndpoint.HandleAsync(this, r, lang, Actor, quotePdf, logs);

    [HttpGet("products")]
    public async Task<IActionResult> Products([FromQuery] string? search, [FromQuery] string? section,
        [FromQuery] string? subGroup, [FromQuery] string? availability, [FromQuery] string? location,
        [FromQuery] string? extraFilter)
        => Ok(await admin.ListAsync(new AdminQuery(search, section, subGroup, availability, location, extraFilter)));

    /// <summary>Product image upload (admin only, whole controller is).
    /// Stores under wwwroot/uploads/products with a unique name and returns
    /// the site-relative URL to save into Product.ImageUrl. The folder is
    /// created at runtime so update zips never need to ship (or wipe) it.</summary>
    [HttpPost("products/image")]
    [RequestSizeLimit(6_000_000)]
    public async Task<IActionResult> UploadProductImage(IFormFile file)
    {
        if (file == null || file.Length == 0)
            return BadRequest(new { error = "Choose an image file." });
        if (file.Length > 5_000_000)
            return BadRequest(new { error = "Image is too large (max 5 MB)." });
        var ext = Path.GetExtension(file.FileName).ToLowerInvariant();
        var allowed = new Dictionary<string, string>
        {
            [".jpg"] = "image/jpeg", [".jpeg"] = "image/jpeg",
            [".png"] = "image/png", [".webp"] = "image/webp", [".gif"] = "image/gif",
        };
        if (!allowed.TryGetValue(ext, out var contentType) ||
            !string.Equals(file.ContentType, contentType, StringComparison.OrdinalIgnoreCase))
            return BadRequest(new { error = "Only JPG, PNG, WebP or GIF images are allowed." });

        var webRoot = env.WebRootPath ?? Path.Combine(env.ContentRootPath, "wwwroot");
        var dir = Path.Combine(webRoot, "uploads", "products");
        Directory.CreateDirectory(dir);
        var name = $"{Guid.NewGuid():N}{ext}";
        await using (var fs = System.IO.File.Create(Path.Combine(dir, name)))
            await file.CopyToAsync(fs);
        return Ok(new { imageUrl = $"/uploads/products/{name}" });
    }

    [HttpPost("products")]
    public async Task<IActionResult> Create(ProductUpsert u)
    { try { return Ok(await admin.CreateAsync(u, Actor)); } catch (AppException ex) { return Fail(ex); } }

    [HttpPut("products/{id:guid}")]
    public async Task<IActionResult> Update(Guid id, ProductUpsert u)
    { try { return Ok(await admin.UpdateAsync(id, u, Actor)); } catch (AppException ex) { return Fail(ex); } }

    [HttpPost("products/{id:guid}/stock")]
    public async Task<IActionResult> Stock(Guid id, StockAdjustRequest r)
    { try { return Ok(await admin.AdjustStockAsync(id, r, Actor)); } catch (AppException ex) { return Fail(ex); } }

    [HttpPost("products/{id:guid}/toggle/{flag}")]
    public async Task<IActionResult> Toggle(Guid id, string flag)
    { try { return Ok(await admin.ToggleAsync(id, flag, Actor)); } catch (AppException ex) { return Fail(ex); } }

    [HttpDelete("products/{id:guid}")]
    public async Task<IActionResult> Delete(Guid id, [FromBody] DeleteRequest r)
    { try { await admin.DeleteAsync(id, r, Actor); return Ok(new { ok = true }); } catch (AppException ex) { return Fail(ex); } }

    [HttpGet("sales-log")] public async Task<IActionResult> SalesLog() => Ok(await logs.GetSalesAsync());
    [HttpGet("change-history")] public async Task<IActionResult> ChangeHistory() => Ok(await logs.GetAuditAsync());

    [HttpGet("export-excel")]
    public async Task<IActionResult> ExportExcel()
    {
        var all = await products.GetAllAsync(includeHidden: true);
        var bytes = excel.WriteProducts(all);
        return File(bytes, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
            $"nudra-inventory-{DateTime.UtcNow:yyyy-MM-dd}.xlsx");
    }

    /// <summary>Excel update / migration import: upserts by SKU, exact 41-column format.</summary>
    [HttpPost("import-excel")]
    [RequestSizeLimit(20_000_000)]
    public async Task<IActionResult> ImportExcel(IFormFile file)
    {
        if (file == null || file.Length == 0) return BadRequest(new { error = "Choose the Excel export file." });
        try
        {
            await using var stream = file.OpenReadStream();
            return Ok(await importer.ImportAsync(stream, Actor, isExcel: true));
        }
        catch (AppException ex) { return Fail(ex); }
    }

    [HttpPost("sync-now")]
    public async Task<IActionResult> SyncNow(CancellationToken ct) => Ok(await sync.RunAsync(ct));

    [HttpGet("sync-runs")] public async Task<IActionResult> SyncRuns() => Ok(await syncRepo.GetRunsAsync());

    [HttpGet("settings/sync-interval")]
    public async Task<IActionResult> GetSyncInterval()
        => Ok(new { minutes = int.TryParse(await settings.GetAsync("sync_interval_minutes"), out var m) ? m : 30 });

    [HttpPut("settings/sync-interval")]
    public async Task<IActionResult> SetSyncInterval([FromBody] SyncIntervalRequest r)
    {
        if (r.Minutes < 5) return BadRequest(new { error = "Minimum sync interval is 5 minutes." });
        await settings.SetAsync("sync_interval_minutes", r.Minutes.ToString());
        await settings.SaveAsync();
        return Ok(new { minutes = r.Minutes });
    }

    // --- IoT/software pricing admin (deployment options + feature modules) ---
    [HttpPost("products/{id:guid}/deployments")]
    public async Task<IActionResult> AddDeployment(Guid id, DeploymentDto d)
    {
        var o = new SoftwareDeploymentOption
        {
            ProductId = id, NameEn = d.NameEn, NameAr = d.NameAr, Description = d.Description,
            OneTimePrice = d.OneTimePrice, MonthlyPrice = d.MonthlyPrice, YearlyPrice = d.YearlyPrice,
            SetupFee = d.SetupFee, MinPrice = d.MinPrice, IncludedUsers = d.IncludedUsers,
            IncludedBranches = d.IncludedBranches, IncludedStorage = d.IncludedStorage,
            IsActive = d.IsActive, IsDefault = d.IsDefault, SortOrder = d.SortOrder
        };
        await config.AddDeploymentAsync(o);
        await config.SaveAsync();
        return Ok(o);
    }

    [HttpPut("deployments/{id:guid}")]
    public async Task<IActionResult> UpdateDeployment(Guid id, DeploymentDto d)
    {
        var o = await config.GetDeploymentAsync(id);
        if (o == null) return NotFound();
        o.NameEn = d.NameEn; o.NameAr = d.NameAr; o.Description = d.Description;
        o.OneTimePrice = d.OneTimePrice; o.MonthlyPrice = d.MonthlyPrice; o.YearlyPrice = d.YearlyPrice;
        o.SetupFee = d.SetupFee; o.MinPrice = d.MinPrice; o.IncludedUsers = d.IncludedUsers;
        o.IncludedBranches = d.IncludedBranches; o.IncludedStorage = d.IncludedStorage;
        o.IsActive = d.IsActive; o.IsDefault = d.IsDefault; o.SortOrder = d.SortOrder;
        await config.SaveAsync();
        return Ok(o);
    }

    [HttpDelete("deployments/{id:guid}")]
    public async Task<IActionResult> DeleteDeployment(Guid id)
    {
        var o = await config.GetDeploymentAsync(id);
        if (o == null) return NotFound();
        config.RemoveDeployment(o);
        await config.SaveAsync();
        return Ok(new { ok = true });
    }

    [HttpPost("products/{id:guid}/modules")]
    public async Task<IActionResult> AddModule(Guid id, ModuleDto d)
    {
        var m = new SoftwareFeatureModule
        {
            ProductId = id, NameEn = d.NameEn, NameAr = d.NameAr, Description = d.Description,
            Kind = d.Kind, PricingType = d.PricingType, PricingUnit = d.PricingUnit,
            OneTimePrice = d.OneTimePrice, MonthlyPrice = d.MonthlyPrice, YearlyPrice = d.YearlyPrice,
            MinPrice = d.MinPrice, IsActive = d.IsActive, DefaultSelected = d.DefaultSelected, SortOrder = d.SortOrder
        };
        await config.AddModuleAsync(m);
        await config.SaveAsync();
        return Ok(m);
    }

    [HttpPut("modules/{id:guid}")]
    public async Task<IActionResult> UpdateModule(Guid id, ModuleDto d)
    {
        var m = await config.GetModuleAsync(id);
        if (m == null) return NotFound();
        m.NameEn = d.NameEn; m.NameAr = d.NameAr; m.Description = d.Description; m.Kind = d.Kind;
        m.PricingType = d.PricingType; m.PricingUnit = d.PricingUnit;
        m.OneTimePrice = d.OneTimePrice; m.MonthlyPrice = d.MonthlyPrice; m.YearlyPrice = d.YearlyPrice;
        m.MinPrice = d.MinPrice; m.IsActive = d.IsActive; m.DefaultSelected = d.DefaultSelected; m.SortOrder = d.SortOrder;
        await config.SaveAsync();
        return Ok(m);
    }

    [HttpDelete("modules/{id:guid}")]
    public async Task<IActionResult> DeleteModule(Guid id)
    {
        var m = await config.GetModuleAsync(id);
        if (m == null) return NotFound();
        config.RemoveModule(m);
        await config.SaveAsync();
        return Ok(new { ok = true });
    }
}

public record SyncIntervalRequest(int Minutes);

/// <summary>Shared custom/external quote PDF handling for the admin tab
/// and the open sales page: identical validation, template and audit.</summary>
public static class CustomQuotePdfEndpoint
{
    public static async Task<IActionResult> HandleAsync(ControllerBase c, CustomQuoteRequest r,
        string? lang, string actor, QuotePdfService quotePdf, ILogRepository logs)
    {
        IActionResult Bad(string error) => c.BadRequest(new { error });
        if (r.Items == null || r.Items.Count == 0)
            return Bad("Add at least one item.");
        foreach (var item in r.Items)
        {
            if (string.IsNullOrWhiteSpace(item.Name))
                return Bad("Every item needs a name.");
            if (item.Quantity < 1)
                return Bad("Quantity must be at least 1.");
            if (item.UnitPrice < 0)
                return Bad("Unit price cannot be negative.");
            if (!string.IsNullOrWhiteSpace(item.ImageBase64))
            {
                var raw = item.ImageBase64.Contains(',')
                    ? item.ImageBase64[(item.ImageBase64.IndexOf(',') + 1)..] : item.ImageBase64;
                byte[] bytes;
                try { bytes = Convert.FromBase64String(raw); }
                catch { return Bad("Item image is not valid."); }
                if (bytes.Length > 5_000_000)
                    return Bad("Item image is too large (max 5 MB).");
                var isImage = bytes.Length > 4 && (
                    (bytes[0] == 0xFF && bytes[1] == 0xD8) ||                       // JPEG
                    (bytes[0] == 0x89 && bytes[1] == 0x50 && bytes[2] == 0x4E) ||  // PNG
                    (bytes[0] == 0x47 && bytes[1] == 0x49 && bytes[2] == 0x46) ||  // GIF
                    (bytes[0] == 0x52 && bytes[1] == 0x49 && bytes[2] == 0x46));   // WebP (RIFF)
                if (!isImage)
                    return Bad("Only JPG, PNG, WebP or GIF images are allowed.");
            }
        }
        var (pdf, fileName) = quotePdf.GenerateCustom(r, lang);
        var total = r.Items.Sum(i => i.Quantity * i.UnitPrice);
        await logs.AddAuditAsync(new AuditLog
        {
            Actor = actor, Action = "custom_quote_pdf", Entity = "CustomQuote",
            EntityKey = (r.ProposedTo ?? "").Trim(),
            Details = $"{r.Items.Count} item(s), total {total:0.00} JOD, lang {(lang == "en" ? "en" : "ar")}"
        });
        await logs.SaveAsync();
        return c.File(pdf, "application/pdf", fileName);
    }
}
