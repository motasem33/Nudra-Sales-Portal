using System.Globalization;
using ClosedXML.Excel;
using Nudra.Application;
using Nudra.Domain;

namespace Nudra.Infrastructure;

/// <summary>
/// Reads/writes the exact 41-column format of the old admin "Export to Excel"
/// (sheet "Inventory"). Empty min/cost/barcode/image/price cells stay empty —
/// nothing is invented. Also accepts the fallback seed CSV (subset of columns).
/// </summary>
public class ExcelService : IExcelService
{
    public static readonly string[] Columns =
    {
        "sku","barcode","section","sub_group","brand","name_full","size","unit","labels_per_roll",
        "image_url","store_product_id","store_category","price_incl_jod","price_ex_jod","tax_rate_pct",
        "discount_pct","price_after_discount_incl_jod","dealer_price_jod","min_price_jod","cost_price_jod",
        "qty_company","qty_warehouse","qty_sahab","total_qty","total_labels_known","availability",
        "active","source","notes","description","name_ar","description_ar","at_office","supplier",
        "available_at_source","note_for_sales","on_sale","sale_until","pinned","condition","review"
    };

    public List<Product> ReadProducts(Stream stream, List<string> warnings)
    {
        using var ms = new MemoryStream();
        stream.CopyTo(ms);
        ms.Position = 0;
        // XLSX is a zip (PK..); anything else is treated as CSV text.
        var isXlsx = ms.Length > 2 && ms.ReadByte() == 'P' && ms.ReadByte() == 'K';
        ms.Position = 0;
        return isXlsx ? ReadXlsx(ms, warnings) : ReadCsv(ms, warnings);
    }

    private static List<Product> ReadXlsx(Stream stream, List<string> warnings)
    {
        using var wb = new XLWorkbook(stream);
        var ws = wb.Worksheets.FirstOrDefault(w => w.Name.Equals("Inventory", StringComparison.OrdinalIgnoreCase))
                 ?? wb.Worksheets.First();
        var rows = ws.RowsUsed().ToList();
        if (rows.Count == 0) return new();
        var header = rows[0].Cells().Select(c => c.GetString().Trim()).ToList();
        var result = new List<Product>();
        foreach (var row in rows.Skip(1))
        {
            var map = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < header.Count; i++)
            {
                var cell = row.Cell(i + 1);
                map[header[i]] = cell.IsEmpty() ? null
                    : cell.DataType == XLDataType.DateTime
                        ? cell.GetDateTime().ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)
                        : cell.GetString().Trim();
            }
            var p = MapRow(map, warnings);
            if (p != null) result.Add(p);
        }
        return result;
    }

    private static List<Product> ReadCsv(Stream stream, List<string> warnings)
    {
        using var reader = new StreamReader(stream);
        var text = reader.ReadToEnd();
        var records = ParseCsv(text);
        if (records.Count == 0) return new();
        var header = records[0].Select(h => h.Trim()).ToList();
        var result = new List<Product>();
        foreach (var rec in records.Skip(1))
        {
            var map = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < header.Count && i < rec.Count; i++)
                map[header[i]] = string.IsNullOrWhiteSpace(rec[i]) ? null : rec[i].Trim();
            var p = MapRow(map, warnings);
            if (p != null) result.Add(p);
        }
        return result;
    }

    private static List<List<string>> ParseCsv(string text)
    {
        var rows = new List<List<string>>(); var row = new List<string>();
        var field = new System.Text.StringBuilder(); bool quoted = false;
        for (int i = 0; i < text.Length; i++)
        {
            var c = text[i];
            if (quoted)
            {
                if (c == '"' && i + 1 < text.Length && text[i + 1] == '"') { field.Append('"'); i++; }
                else if (c == '"') quoted = false;
                else field.Append(c);
            }
            else if (c == '"') quoted = true;
            else if (c == ',') { row.Add(field.ToString()); field.Clear(); }
            else if (c == '\n') { row.Add(field.ToString()); field.Clear(); rows.Add(row); row = new(); }
            else if (c != '\r') field.Append(c);
        }
        if (field.Length > 0 || row.Count > 0) { row.Add(field.ToString()); rows.Add(row); }
        return rows.Where(r => r.Any(f => !string.IsNullOrWhiteSpace(f))).ToList();
    }

    private static string? S(Dictionary<string, string?> m, string k)
        => m.TryGetValue(k, out var v) && !string.IsNullOrWhiteSpace(v) ? v.Trim() : null;
    private static decimal? D(Dictionary<string, string?> m, string k)
        => decimal.TryParse(S(m, k), NumberStyles.Any, CultureInfo.InvariantCulture, out var v) ? v : null;
    private static int I(Dictionary<string, string?> m, string k)
        => int.TryParse(S(m, k), NumberStyles.Any, CultureInfo.InvariantCulture, out var v) ? v : 0;
    private static bool Yes(Dictionary<string, string?> m, string k)
        => string.Equals(S(m, k), "yes", StringComparison.OrdinalIgnoreCase)
           || string.Equals(S(m, k), "true", StringComparison.OrdinalIgnoreCase)
           || S(m, k) == "1";

    private static string NormalizeSection(string? section) => section switch
    {
        null or "" => Sections.Labels,
        "1_Labels_Ribbons" => Sections.Labels,
        "2_Printers_Scanners" => Sections.Printers,
        "3_POS_CashDrawers" => Sections.Pos,
        "4_IoT_Cloud_SaaS_Partners" => Sections.Iot,
        _ => section
    };

    private static Product? MapRow(Dictionary<string, string?> m, List<string> warnings)
    {
        var sku = S(m, "sku");
        if (sku == null) { warnings.Add("Row skipped: empty sku."); return null; }
        var p = new Product
        {
            Sku = sku,
            Barcode = S(m, "barcode"),
            Section = NormalizeSection(S(m, "section")),
            SubGroup = S(m, "sub_group") ?? "",
            Brand = S(m, "brand"),
            NameFull = S(m, "name_full") ?? sku,
            NameAr = S(m, "name_ar"),
            Size = S(m, "size"),
            Unit = S(m, "unit") ?? "piece",
            LabelsPerRoll = int.TryParse(S(m, "labels_per_roll"), out var lpr) ? lpr : null,
            ImageUrl = S(m, "image_url"),
            StoreProductId = S(m, "store_product_id"),
            StoreCategory = S(m, "store_category"),
            PriceIncl = D(m, "price_incl_jod"),
            TaxRatePct = D(m, "tax_rate_pct") ?? 16m,
            DiscountPct = D(m, "discount_pct") ?? 0m,
            DealerPrice = D(m, "dealer_price_jod"),
            MinPrice = D(m, "min_price_jod"),
            CostPrice = D(m, "cost_price_jod"),
            Availability = S(m, "availability") ?? S(m, "status") ?? "to_confirm",
            // "active" yes/no in the admin export; CSV seed has no column → visible.
            IsActive = S(m, "active") == null || Yes(m, "active"),
            OnSale = Yes(m, "on_sale"),
            SaleUntil = DateTime.TryParse(S(m, "sale_until"), CultureInfo.InvariantCulture,
                DateTimeStyles.None, out var su) ? su : null,
            IsPinned = Yes(m, "pinned"),
            Condition = S(m, "condition"),
            Review = S(m, "review"),
            Description = S(m, "description"),
            DescriptionAr = S(m, "description_ar"),
            Source = S(m, "source"),
            Notes = S(m, "notes"),
            NoteForSales = S(m, "note_for_sales"),
            Supplier = S(m, "supplier"),
            AtOffice = S(m, "at_office"),
            AvailableAtSource = S(m, "available_at_source"),
        };
        p.StockLevels.Add(new StockLevel { ProductId = p.Id, Location = StockLocations.Company, Quantity = I(m, "qty_company") });
        p.StockLevels.Add(new StockLevel { ProductId = p.Id, Location = StockLocations.Warehouse, Quantity = I(m, "qty_warehouse") });
        p.StockLevels.Add(new StockLevel { ProductId = p.Id, Location = StockLocations.Sahab, Quantity = I(m, "qty_sahab") });
        return p;
    }

    public byte[] WriteProducts(IReadOnlyList<Product> products)
    {
        using var wb = new XLWorkbook();
        var ws = wb.Worksheets.Add("Inventory");
        for (int i = 0; i < Columns.Length; i++) ws.Cell(1, i + 1).Value = Columns[i];
        ws.Row(1).Style.Font.Bold = true;
        int r = 2;
        foreach (var p in products.OrderBy(p => p.Section).ThenBy(p => p.Sku))
        {
            var values = new Dictionary<string, object?>
            {
                ["sku"] = p.Sku, ["barcode"] = p.Barcode, ["section"] = p.Section,
                ["sub_group"] = p.SubGroup, ["brand"] = p.Brand, ["name_full"] = p.NameFull,
                ["size"] = p.Size, ["unit"] = p.Unit, ["labels_per_roll"] = p.LabelsPerRoll,
                ["image_url"] = p.ImageUrl, ["store_product_id"] = p.StoreProductId,
                ["store_category"] = p.StoreCategory, ["price_incl_jod"] = p.PriceIncl,
                ["price_ex_jod"] = p.PriceIncl.HasValue ? PriceCalculator.ExTax(p.PriceIncl.Value, p.TaxRatePct) : null,
                ["tax_rate_pct"] = p.TaxRatePct, ["discount_pct"] = p.DiscountPct,
                ["price_after_discount_incl_jod"] = p.PriceIncl.HasValue
                    ? PriceCalculator.DiscountedIncl(p.PriceIncl.Value, p.DiscountPct) : null,
                ["dealer_price_jod"] = p.DealerPrice, ["min_price_jod"] = p.MinPrice,
                ["cost_price_jod"] = p.CostPrice,
                ["qty_company"] = p.Qty(StockLocations.Company),
                ["qty_warehouse"] = p.Qty(StockLocations.Warehouse),
                ["qty_sahab"] = p.Qty(StockLocations.Sahab),
                ["total_qty"] = p.TotalQty,
                ["total_labels_known"] = p.LabelsPerRoll.HasValue ? (long)p.LabelsPerRoll.Value * p.TotalQty : null,
                ["availability"] = p.Availability, ["active"] = p.IsActive ? "yes" : "no",
                ["source"] = p.Source, ["notes"] = p.Notes, ["description"] = p.Description,
                ["name_ar"] = p.NameAr, ["description_ar"] = p.DescriptionAr,
                ["at_office"] = p.AtOffice, ["supplier"] = p.Supplier,
                ["available_at_source"] = p.AvailableAtSource, ["note_for_sales"] = p.NoteForSales,
                ["on_sale"] = p.OnSale ? "yes" : "no", ["sale_until"] = p.SaleUntil,
                ["pinned"] = p.IsPinned ? "yes" : "no", ["condition"] = p.Condition,
                ["review"] = p.Review
            };
            for (int i = 0; i < Columns.Length; i++)
            {
                var v = values[Columns[i]];
                if (v == null) continue;
                var cell = ws.Cell(r, i + 1);
                switch (v)
                {
                    case decimal d: cell.Value = d; break;
                    case int n: cell.Value = n; break;
                    case long l: cell.Value = l; break;
                    case DateTime dt: cell.Value = dt; break;
                    default: cell.Value = v.ToString(); break;
                }
            }
            r++;
        }
        ws.Columns().AdjustToContents(1, 40);
        using var ms = new MemoryStream();
        wb.SaveAs(ms);
        return ms.ToArray();
    }
}
