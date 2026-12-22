using System.Text;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.ResponseCompression;
using Microsoft.IdentityModel.Tokens;
using Nudra.Api;
using Nudra.Application;
using Nudra.Domain;
using Nudra.Infrastructure;

var builder = WebApplication.CreateBuilder(args);

// Secrets come from environment variables / user-secrets only:
//   ConnectionStrings__Default, Jwt__Key
builder.Services.AddInfrastructure(builder.Configuration);
builder.Services.AddScoped<AuthService>();
builder.Services.AddScoped<CatalogService>();
builder.Services.AddScoped<AdminProductService>();
builder.Services.AddScoped<SalesOpsService>();
builder.Services.AddScoped<ConfiguratorService>();
builder.Services.AddScoped<ImageBackfillService>();
builder.Services.AddScoped<QuotePdfService>();
builder.Services.AddScoped<ImportService>();
builder.Services.AddScoped<SyncService>();
builder.Services.AddHostedService<SyncBackgroundService>();
builder.Services.AddControllers();
// Speed on free hosting: compress API JSON + static files (catalogue
// 182 KB -> ~25 KB), and cache catalogue responses briefly (below).
builder.Services.AddResponseCompression(o =>
{
    o.EnableForHttps = true;
    o.Providers.Add<BrotliCompressionProvider>();
    o.Providers.Add<GzipCompressionProvider>();
    o.MimeTypes = ResponseCompressionDefaults.MimeTypes.Concat(["application/json"]);
});
builder.Services.AddMemoryCache();
builder.Services.AddEndpointsApiExplorer();

var jwtKey = builder.Configuration["Jwt:Key"];
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(o =>
    {
        o.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            ValidIssuer = builder.Configuration["Jwt:Issuer"] ?? "nudra-sales",
            ValidAudience = builder.Configuration["Jwt:Audience"] ?? "nudra-sales",
            IssuerSigningKey = new SymmetricSecurityKey(
                Encoding.UTF8.GetBytes(string.IsNullOrWhiteSpace(jwtKey) ? "missing-key-configure-Jwt__Key-please-32chars" : jwtKey))
        };
    });
builder.Services.AddAuthorization();

var app = builder.Build();

// --- CLI seed/import path -------------------------------------------------
//   dotnet Nudra.Api.dll --import-excel C:\path\nudra-inventory.xlsx
//   dotnet Nudra.Api.dll --import-csv   C:\path\seed_catalog.csv
if (args.Length >= 2 && args[0].StartsWith("--import"))
{
    using var scope = app.Services.CreateScope();
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    if (db.Database.ProviderName?.Contains("Sqlite") == true) await db.Database.EnsureCreatedAsync();
    else { try { await db.Database.MigrateAsync(); } catch { await db.Database.EnsureCreatedAsync(); } }
    var importer = scope.ServiceProvider.GetRequiredService<ImportService>();
    await using var fs = File.OpenRead(args[1]);
    var result = await importer.ImportAsync(fs, "cli", args[0].Contains("excel"));
    Console.WriteLine($"Imported {result.Rows} rows: {result.Created} created, {result.Updated} updated.");
    foreach (var w in result.Warnings) Console.WriteLine("WARNING: " + w);
    return;
}

// --- Database + first-run seed -------------------------------------------
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    // SQL Server: apply EF migrations. SQLite (local demo only): create from model,
    // because the SQL Server migration uses SQL Server column types.
    if (db.Database.ProviderName?.Contains("Sqlite") == true) await db.Database.EnsureCreatedAsync();
    else { try { await db.Database.MigrateAsync(); } catch { await db.Database.EnsureCreatedAsync(); } }

    if (builder.Configuration.GetValue("Seed:Enabled", true) && !await db.Products.AnyAsync())
    {
        var seedPath = Path.Combine(AppContext.BaseDirectory, "Seed", "seed-products.csv");
        if (File.Exists(seedPath))
        {
            var importer = scope.ServiceProvider.GetRequiredService<ImportService>();
            await using var fs = File.OpenRead(seedPath);
            var result = await importer.ImportAsync(fs, "seed", isExcel: false);
            app.Logger.LogInformation("Seeded {Rows} products from admin export.", result.Rows);
            await SeedConfiguratorDefaults(db);
        }
    }

    // Image backfill (idempotent): fill empty imageUrl from a same-name
    // pack-quantity sibling, else same label type with closest size.
    // Never overwrites.
    var backfill = scope.ServiceProvider.GetRequiredService<ImageBackfillService>();
    var bf = await backfill.RunAsync("system");
    foreach (var (sku, fromSku) in bf.Copied)
        app.Logger.LogInformation("Image backfill: {Sku} copied image from sibling {FromSku}.", sku, fromSku);
    foreach (var sku in bf.Ambiguous)
        app.Logger.LogWarning("Image backfill: {Sku} left empty, multiple different sibling images match.", sku);
}

app.UseResponseCompression();
app.UseAuthentication();
app.UseAuthorization();
app.UseDefaultFiles();
app.UseStaticFiles(new StaticFileOptions
{
    OnPrepareResponse = ctx =>
    {
        // Hashed Vite assets never change: cache hard. index.html must
        // revalidate so a new deploy is picked up immediately.
        ctx.Context.Response.Headers.CacheControl =
            ctx.File.Name == "index.html" ? "no-cache" : "public,max-age=31536000,immutable";
    }
});
app.MapControllers();
app.MapFallbackToFile("index.html"); // React SPA (sales first page + /admin)
app.Run();

/// <summary>
/// IoT/software defaults: localhost + cloud deployment options and ERP feature
/// modules, ALL inactive and price-empty. Admin enters real prices and
/// activates them; until then sales sees "Price to confirm". No invented prices.
/// </summary>
static async Task SeedConfiguratorDefaults(AppDbContext db)
{
    var iot = await db.Products.Where(p => p.Section == Sections.Iot).ToListAsync();
    foreach (var p in iot)
    {
        if (await db.DeploymentOptions.AnyAsync(d => d.ProductId == p.Id)) continue;
        db.DeploymentOptions.AddRange(
            new SoftwareDeploymentOption { ProductId = p.Id, NameEn = "Localhost / On-premise", NameAr = "لوكل هوست", IsActive = false, IsDefault = true, SortOrder = 1 },
            new SoftwareDeploymentOption { ProductId = p.Id, NameEn = "Cloud hosted", NameAr = "كلاود — تخزين سحابي", IsActive = false, SortOrder = 2 });
        db.FeatureModules.AddRange(
            new SoftwareFeatureModule { ProductId = p.Id, NameEn = "Accounting", NameAr = "محاسبة", IsActive = false, SortOrder = 1 },
            new SoftwareFeatureModule { ProductId = p.Id, NameEn = "POS", NameAr = "نقاط بيع", IsActive = false, SortOrder = 2 },
            new SoftwareFeatureModule { ProductId = p.Id, NameEn = "Inventory / Stocktaking", NameAr = "جرد / مخزون", IsActive = false, SortOrder = 3 });
    }
    await db.SaveChangesAsync();
}
