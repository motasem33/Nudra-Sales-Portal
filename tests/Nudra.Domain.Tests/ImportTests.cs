using Nudra.Domain;
using Nudra.Infrastructure;
using Xunit;

namespace Nudra.Domain.Tests;

/// <summary>
/// Verifies the importer against the shipped demo seed CSV
/// (generic sample products only — no real catalogue data).
/// </summary>
public class ImportTests
{
    private static string FindFile(params string[] relativeParts)
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null)
        {
            var candidate = Path.Combine(new[] { dir.FullName }.Concat(relativeParts).ToArray());
            if (File.Exists(candidate)) return candidate;
            dir = dir.Parent;
        }
        throw new FileNotFoundException(string.Join("/", relativeParts));
    }

    private static void AssertCounts(List<Product> products)
    {
        Assert.Equal(3, products.Count);
        Assert.Equal(3, products.Count(p => p.IsActive));
        Assert.Equal(3, products.Select(p => p.Sku).Distinct().Count());
        var label = products.Single(p => p.Sku == "DEMO-LBL-001");
        Assert.Equal(10, label.Qty(StockLocations.Company));
        Assert.Equal(5.80m, label.PriceIncl);
    }

    [Fact]
    public void ShippedSeedCsv_ImportsDemoProducts()
    {
        var path = FindFile("src", "Nudra.Api", "Seed", "seed-products.csv");
        var warnings = new List<string>();
        using var fs = File.OpenRead(path);
        var products = new ExcelService().ReadProducts(fs, warnings);
        AssertCounts(products);
    }

    [Fact]
    public void ExcelExport_RoundTripsAll41Columns()
    {
        var path = FindFile("src", "Nudra.Api", "Seed", "seed-products.csv");
        var warnings = new List<string>();
        List<Product> products;
        using (var fs = File.OpenRead(path))
            products = new ExcelService().ReadProducts(fs, warnings);
        var bytes = new ExcelService().WriteProducts(products);
        using var ms = new MemoryStream(bytes);
        var roundTripped = new ExcelService().ReadProducts(ms, warnings);
        AssertCounts(roundTripped);
    }
}
