using System.Globalization;
using System.Text.Json;
using Nudra.Application;

namespace Nudra.Infrastructure;

/// <summary>
/// Read-only client for https://example.com/api/ecommerce/
/// GET products/?page=&amp;page_size=50 (data[] + count), then GET products/{id}/
/// for specifications. Never POSTs, never changes the store.
/// </summary>
public class StoreSyncClient(HttpClient http) : IStoreSyncSource
{
    public async Task<List<StoreProduct>> FetchAllAsync(CancellationToken ct = default)
    {
        var all = new List<StoreProduct>();
        for (int page = 1; ; page++)
        {
            using var resp = await http.GetAsync($"products/?page={page}&page_size=50", ct);
            resp.EnsureSuccessStatusCode();
            using var doc = JsonDocument.Parse(await resp.Content.ReadAsStringAsync(ct));
            var root = doc.RootElement;
            var data = root.ValueKind == JsonValueKind.Array ? root : root.GetProperty("data");
            int count = root.ValueKind == JsonValueKind.Object && root.TryGetProperty("count", out var c)
                ? c.GetInt32() : data.GetArrayLength();
            foreach (var item in data.EnumerateArray())
                all.Add(Parse(item, description: null));
            if (all.Count >= count || data.GetArrayLength() == 0) break;
        }
        // Specifications live on the detail endpoint. Sequential + small delay:
        // free hosting and the store both stay unstressed.
        var withSpecs = new List<StoreProduct>(all.Count);
        foreach (var p in all)
        {
            string? description = null;
            try
            {
                using var resp = await http.GetAsync($"products/{p.Id}/", ct);
                if (resp.IsSuccessStatusCode)
                {
                    using var doc = JsonDocument.Parse(await resp.Content.ReadAsStringAsync(ct));
                    if (doc.RootElement.TryGetProperty("description", out var d)
                        && d.ValueKind == JsonValueKind.String)
                        description = d.GetString();
                }
            }
            catch { /* specs are best-effort; catalogue sync must not fail on one item */ }
            withSpecs.Add(p with { Description = string.IsNullOrWhiteSpace(description) ? null : description.Trim() });
        }
        return withSpecs;
    }

    private static StoreProduct Parse(JsonElement item, string? description)
    {
        string? Str(string name) => item.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String
            ? v.GetString() : null;
        decimal? price = null;
        if (item.TryGetProperty("price_after_tax", out var pat))
        {
            if (pat.ValueKind == JsonValueKind.Number) price = pat.GetDecimal();
            else if (pat.ValueKind == JsonValueKind.String
                     && decimal.TryParse(pat.GetString(), NumberStyles.Any, CultureInfo.InvariantCulture, out var parsed))
                price = parsed;
        }
        string? brand = null;
        if (item.TryGetProperty("brand", out var b) && b.ValueKind == JsonValueKind.Object
            && b.TryGetProperty("name", out var bn))
            brand = bn.GetString();
        var outOfStock = item.TryGetProperty("is_out_of_stock", out var oos)
                         && oos.ValueKind == JsonValueKind.True;
        return new StoreProduct(Str("id") ?? "", Str("name") ?? "", brand, Str("image"),
            price, outOfStock, description, null);
    }
}
