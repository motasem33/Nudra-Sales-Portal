using System.Reflection;
using System.Text.RegularExpressions;
using Nudra.Application;
using Nudra.Domain;
using QuestPDF.Drawing;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace Nudra.Api;

/// <summary>
/// Renders a price quote as a PDF in the owner's proposal-template design:
/// white A4, Nudra logo top-left, navy title, meta rows, blue-gradient items
/// table (RTL), totals, notes, closing, geometric corner shapes.
/// Arabic shaped RTL with embedded Noto Sans Arabic (OFL); numbers Latin;
/// product names stay English as-is.
/// </summary>
public class QuotePdfService(IQuoteRepository quotes, IProductRepository products)
{
    private const string Navy = "#16324f";
    private const string Blue = "#2e6da4";
    private const string LightBlue = "#eaf2f9";
    private const string Grey = "#666666";
    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(4) };
    private static bool _fontsRegistered;
    private static readonly object FontLock = new();

    public async Task<(byte[] Pdf, string FileName)?> GenerateAsync(Guid quoteId, string? lang = "ar")
    {
        var en = string.Equals(lang, "en", StringComparison.OrdinalIgnoreCase);
        string S(string ar, string english) => en ? english : ar;
        var currency = en ? "JOD" : "دينار";
        var quote = await quotes.GetByIdAsync(quoteId);
        if (quote == null) return null;

        // Join items to products for image + specs; download thumbnails
        // server-side with a short timeout, skip gracefully on any failure.
        var rows = new List<Row>();
        foreach (var item in quote.Items.OrderBy(i => i.SkuSnapshot))
        {
            Product? product = item.ProductId.HasValue
                ? await products.GetByIdAsync(item.ProductId.Value) : null;
            rows.Add(new Row(item, product, null));
        }
        await Task.WhenAll(rows.Select(async r =>
        {
            if (!string.IsNullOrWhiteSpace(r.Product?.ImageUrl))
                r.Image = await TryDownloadAsync(r.Product.ImageUrl);
        }));

        RegisterFonts();
        var logo = LoadAsset("nudra-logo.png");
        var cornerBottom = LoadAsset("nudra-corner-shape.png");
        var cornerTop = LoadAsset("nudra-corner-shape-top.png");
        var pdf = Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Size(PageSizes.A4);
                page.Margin(36);
                page.PageColor(Colors.White);
                if (en) page.ContentFromLeftToRight();
                else page.ContentFromRightToLeft();
                page.DefaultTextStyle(x => x.FontFamily("Noto Sans Arabic").FontSize(10)
                    .FontColor("#222222"));

                // Exact geometric corner shape from the owner's template,
                // extracted as an image: bottom-right as-is, top-right
                // flipped vertically, bleeding off the page edges like the
                // template. Background layer, so content stays on top.
                page.Background().Layers(layers =>
                {
                    layers.PrimaryLayer().ExtendHorizontal().ExtendVertical().Text("").FontSize(1);
                    if (cornerTop != null)
                        layers.Layer().AlignTop().AlignRight().TranslateX(20)
                            .Width(128).Image(cornerTop).FitWidth();
                    if (cornerBottom != null)
                        layers.Layer().AlignBottom().AlignRight().TranslateX(14)
                            .Width(156).Image(cornerBottom).FitWidth();
                });

                page.Header().Column(col =>
                {
                    col.Item().Row(row =>
                    {
                        // Logo top-left (full logo with margins, never clipped:
                        // fixed width, natural aspect, padded header row),
                        // title block on the right in both languages.
                        if (en)
                        {
                            if (logo != null)
                                row.ConstantItem(150).PaddingRight(12)
                                    .AlignMiddle().Image(logo).FitWidth();
                            row.RelativeItem().AlignMiddle().Column(c =>
                            {
                                c.Item().AlignRight().Text("Price Quote")
                                    .FontSize(26).Bold().FontColor(Navy);
                                c.Item().AlignRight()
                                    .Text($"Quote No: {quote.QuoteNumber}")
                                    .FontSize(10).FontColor(Grey);
                            });
                        }
                        else
                        {
                            row.RelativeItem().AlignMiddle().Column(c =>
                            {
                                c.Item().Text("عرض سعر").FontSize(26).Bold().FontColor(Navy);
                                c.Item().Text($"رقم العرض: {quote.QuoteNumber}")
                                    .FontSize(10).FontColor(Grey);
                            });
                            if (logo != null)
                                row.ConstantItem(150).PaddingLeft(12)
                                    .AlignMiddle().Image(logo).FitWidth();
                        }
                    });
                    col.Item().PaddingTop(8).LineHorizontal(2).LineColor(Navy);
                });

                page.Content().PaddingTop(8).Column(col =>
                {
                    col.Spacing(10);

                    // Meta rows
                    col.Item().Column(meta =>
                    {
                        meta.Spacing(2);
                        Meta(meta, S("التاريخ", "Date"), quote.CreatedAt.ToString("dd/MM/yyyy"), en);
                        var proposedTo = string.IsNullOrWhiteSpace(quote.CustomerCompany)
                            ? quote.CustomerName
                            : $"{quote.CustomerCompany} — {quote.CustomerName}";
                        Meta(meta, S("مقدّم إلى", "Proposed to"), proposedTo, en);
                        if (!string.IsNullOrWhiteSpace(quote.CustomerPhone))
                            Meta(meta, S("الهاتف", "Phone"), quote.CustomerPhone!, en, ltr: true);
                        var preparedBy = string.IsNullOrWhiteSpace(quote.CreatedBy)
                            || quote.CreatedBy.Contains("no login") ? "Sales" : quote.CreatedBy;
                        Meta(meta, S("إعداد", "Prepared by"), preparedBy, en);
                        Meta(meta, S("البريد", "Email"), "sales@example.com", en, ltr: true);
                        Meta(meta, S("للتواصل", "Contact"), "+962 7 0000 0000", en, ltr: true);
                    });

                    // Section heading with navy vertical bar
                    col.Item().Row(row =>
                    {
                        row.ConstantItem(5).Background(Navy);
                        var heading = row.RelativeItem();
                        heading = en ? heading.PaddingLeft(8) : heading.PaddingRight(8);
                        heading.Text(S("بنود عرض السعر", "Quote Items"))
                            .FontSize(14).Bold().FontColor(Navy);
                    });

                    // Items table (RTL: first column is rightmost)
                    col.Item().Table(table =>
                    {
                        table.ColumnsDefinition(c =>
                        {
                            c.ConstantColumn(28);   // #
                            c.ConstantColumn(62);   // image
                            c.RelativeColumn(4);    // item + specs
                            c.ConstantColumn(52);   // qty
                            c.ConstantColumn(82);   // unit price
                            c.ConstantColumn(92);   // total
                        });

                        table.Header(header =>
                        {
                            // Blue gradient header: cell shades run dark navy
                            // (right, RTL start) to medium blue (left).
                            var titles = en
                                ? new[] { "#", "Image", "Item & Specifications", "Quantity", "Unit Price", "Total (JOD)" }
                                : new[] { "#", "الصورة", "البند والمواصفات", "الكمية", "سعر الوحدة", "المجموع (دينار)" };
                            var shades = new[]
                                { "#16324f", "#1b3d5f", "#20486f", "#25537f", "#2a5e8f", "#2e6da4" };
                            for (var i = 0; i < titles.Length; i++)
                                header.Cell().Background(shades[i]).Padding(6)
                                    .AlignCenter().Text(titles[i]).Bold()
                                    .FontColor(Colors.White).FontSize(10);
                        });

                        var index = 0;
                        foreach (var r in rows)
                        {
                            index++;
                            var bg = index % 2 == 0 ? LightBlue : "#ffffff";
                            table.Cell().Background(bg).Padding(6).AlignCenter()
                                .Text(index.ToString()).FontColor(Grey);
                            var imgCell = table.Cell().Background(bg).Padding(4);
                            if (r.Image != null) imgCell.Width(54).Height(48).Image(r.Image).FitArea();
                            else imgCell.AlignCenter().Text("—").FontColor(Grey);
                            table.Cell().Background(bg).Padding(6).Column(c =>
                            {
                                if (en) c.Item().Text(r.Item.NameSnapshot).Bold().FontSize(10);
                                else c.Item().ContentFromLeftToRight().AlignRight()
                                    .Text(r.Item.NameSnapshot).Bold().FontSize(10);
                                var sub = SubText(r);
                                if (!string.IsNullOrWhiteSpace(sub))
                                    c.Item().Text(sub).FontSize(8.5f).FontColor(Grey);
                            });
                            table.Cell().Background(bg).Padding(6).AlignCenter()
                                .Text(r.Item.Quantity.ToString()).Bold();
                            table.Cell().Background(bg).Padding(6).AlignCenter().Column(c =>
                            {
                                c.Item().AlignCenter().Text($"{Money(r.Item.UnitPriceIncl)} {currency}")
                                    .Bold().FontColor(Navy);
                                if (r.Item.DiscountPct > 0)
                                    c.Item().AlignCenter()
                                        .Text(en ? $"{r.Item.DiscountPct:0.#}% discount"
                                            : $"خصم {r.Item.DiscountPct:0.#} بالمئة")
                                        .FontSize(8).FontColor(Grey);
                            });
                            table.Cell().Background(bg).Padding(6).AlignCenter()
                                .Text($"{Money(r.Item.LineTotalIncl)} {currency}")
                                .Bold().FontColor(Navy);
                        }
                    });

                    // Totals block
                    col.Item().Row(totalsRow =>
                    {
                        if (en) totalsRow.RelativeItem();
                        totalsRow.ConstantItem(280).Column(totals =>
                        {
                        TotalRow(totals, S("المجموع قبل الضريبة", "Subtotal before tax"), quote.SubtotalExTax, false, currency: currency);
                        TotalRow(totals, S("ضريبة المبيعات", "Sales tax"), quote.TaxTotal, false, currency: currency);
                        totals.Item().Background(Navy).Padding(7).Row(row =>
                        {
                            row.RelativeItem().Text(S("المجموع شامل الضريبة", "Total incl. tax"))
                                .Bold().FontColor(Colors.White);
                            row.AutoItem().Text($"{Money(quote.TotalIncl)} {currency}")
                                .Bold().FontColor(Colors.White);
                        });
                        if (quote.MonthlyTotal > 0)
                            TotalRow(totals, S("شهرياً", "Monthly"), quote.MonthlyTotal, false, currency: currency);
                        if (quote.YearlyTotal > 0)
                            TotalRow(totals, S("سنوياً", "Yearly"), quote.YearlyTotal, false, currency: currency);
                        TotalRow(totals, S("صلاحية العرض", "Quote validity"), null, false,
                            en ? $"{quote.ValidityDays} days" : $"{quote.ValidityDays} يوم");
                        });
                    });

                    // Notes
                    col.Item().Column(notes =>
                    {
                        notes.Spacing(3);
                        notes.Item().Text(S("ملاحظات:", "Notes:")).Bold().FontColor(Navy);
                        notes.Item().Text(S("الأسعار بالدينار الأردني وتشمل ضريبة المبيعات.",
                            "Prices are in Jordanian Dinars and include sales tax."));
                        notes.Item().Text(en
                            ? $"This quote is valid for {quote.ValidityDays} days from its issue date."
                            : $"هذا العرض صالح لمدة {quote.ValidityDays} يوم من تاريخ إصداره.");
                        if (!string.IsNullOrWhiteSpace(quote.Notes))
                            notes.Item().Text(quote.Notes!);
                    });

                    col.Item().PaddingTop(6).Column(close =>
                    {
                        close.Item().Text(S("مع خالص التحيات،", "With best regards,"));
                        close.Item().Text(S("مؤسسة الندرة للتكنولوجيا", "Nudra Technology"))
                            .Bold().FontColor(Navy);
                    });
                });

            });
        }).GeneratePdf();

        return (pdf, $"quote-{quote.QuoteNumber}-{(en ? "en" : "ar")}.pdf");
    }

    /// <summary>Custom/external quote: staff price any item from another
    /// company. Same template design as the stored-quote PDF, stateless —
    /// nothing is persisted, items come straight from the request.</summary>
    public (byte[] Pdf, string FileName) GenerateCustom(CustomQuoteRequest req, string? lang = "ar")
    {
        var en = string.Equals(lang, "en", StringComparison.OrdinalIgnoreCase);
        string S(string ar, string english) => en ? english : ar;
        RegisterFonts();
        var logo = LoadAsset("nudra-logo.png");
        var cornerBottom = LoadAsset("nudra-corner-shape.png");
        var cornerTop = LoadAsset("nudra-corner-shape-top.png");
        var date = string.IsNullOrWhiteSpace(req.Date) ? DateTime.Now.ToString("dd/MM/yyyy") : req.Date.Trim();
        var grandTotal = req.Items.Sum(i => i.Quantity * i.UnitPrice);

        var pdf = Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Size(PageSizes.A4);
                page.Margin(36);
                page.PageColor(Colors.White);
                if (en) page.ContentFromLeftToRight();
                else page.ContentFromRightToLeft();
                page.DefaultTextStyle(x => x.FontFamily("Noto Sans Arabic").FontSize(10)
                    .FontColor("#222222"));

                page.Background().Layers(layers =>
                {
                    layers.PrimaryLayer().ExtendHorizontal().ExtendVertical().Text("").FontSize(1);
                    if (cornerTop != null)
                        layers.Layer().AlignTop().AlignRight().TranslateX(20)
                            .Width(128).Image(cornerTop).FitWidth();
                    if (cornerBottom != null)
                        layers.Layer().AlignBottom().AlignRight().TranslateX(14)
                            .Width(156).Image(cornerBottom).FitWidth();
                });

                page.Content().Column(col =>
                {
                    col.Spacing(10);

                    // Logo top-left in both languages (as the sample)
                    col.Item().ContentFromLeftToRight().Row(row =>
                    {
                        if (logo != null)
                            row.ConstantItem(170).Image(logo).FitWidth();
                        row.RelativeItem();
                    });

                    if (!string.IsNullOrWhiteSpace(req.Title))
                        col.Item().AlignCenter().Text(req.Title.Trim())
                            .FontSize(17).Bold().FontColor(Navy);

                    // Meta: Date/Proposed to one side, Prepared by/email/phone
                    // the other (mirrored for English)
                    col.Item().PaddingTop(6).Row(row =>
                    {
                        void Left(ColumnDescriptor c)
                        {
                            c.Spacing(4);
                            c.Item().ContentFromLeftToRight().Text(t => { t.Span("Date :").FontSize(9).FontColor(Grey); t.Span(date).FontSize(10); });
                            c.Item().ContentFromLeftToRight().Text(t =>
                            {
                                t.Span("Proposed to: ").Bold().FontColor(Navy);
                                t.Span(req.ProposedTo ?? "").Bold();
                            });
                        }
                        void Right(ColumnDescriptor c)
                        {
                            c.Spacing(4);
                            if (!string.IsNullOrWhiteSpace(req.PreparedBy))
                                c.Item().Text(t =>
                                {
                                    t.Span("Prepared by: ").Bold().FontColor(Navy);
                                    t.Span(req.PreparedBy!.Trim());
                                });
                            if (!string.IsNullOrWhiteSpace(req.Email))
                                c.Item().ContentFromLeftToRight().Text(req.Email.Trim());
                            if (!string.IsNullOrWhiteSpace(req.Phone))
                                c.Item().ContentFromLeftToRight().Text(req.Phone.Trim());
                        }
                        if (en)
                        {
                            row.RelativeItem().Column(Left);
                            row.ConstantItem(200).Column(Right);
                        }
                        else
                        {
                            row.ConstantItem(200).Column(Right);
                            row.RelativeItem().Column(Left);
                        }
                    });

                    if (!string.IsNullOrWhiteSpace(req.SectionHeading))
                        col.Item().PaddingTop(4).Row(row =>
                        {
                            row.ConstantItem(5).Background(Navy);
                            var heading = row.RelativeItem();
                            heading = en ? heading.PaddingLeft(8) : heading.PaddingRight(8);
                            heading.Text(req.SectionHeading.Trim())
                                .FontSize(15).Bold().FontColor(Navy);
                        });

                    col.Item().Table(table =>
                    {
                        table.ColumnsDefinition(c =>
                        {
                            c.ConstantColumn(28);   // #
                            c.ConstantColumn(86);   // image
                            c.RelativeColumn(4);    // item + specs
                            c.ConstantColumn(58);   // qty
                            c.ConstantColumn(76);   // unit price
                            c.ConstantColumn(82);   // total
                        });

                        table.Header(header =>
                        {
                            var titles = en
                                ? new[] { "#", "Image", "Item & Specifications", "Quantity", "Unit Price (JOD)", "Total (JOD)" }
                                : new[] { "#", "الصورة", "البند والمواصفات", "الكمية", "سعر الوحدة (دينار)", "الإجمالي (دينار)" };
                            var shades = new[]
                                { "#16324f", "#1b3d5f", "#20486f", "#25537f", "#2a5e8f", "#2e6da4" };
                            for (var i = 0; i < titles.Length; i++)
                                header.Cell().Background(shades[i]).Padding(6)
                                    .AlignCenter().Text(titles[i]).Bold()
                                    .FontColor(Colors.White).FontSize(10);
                        });

                        var index = 0;
                        foreach (var item in req.Items)
                        {
                            index++;
                            table.Cell().BorderBottom(0.5f).BorderColor("#d7e3ef").Padding(6)
                                .AlignCenter().Text(index.ToString()).FontColor(Grey);
                            var imgCell = table.Cell().BorderBottom(0.5f).BorderColor("#d7e3ef").Padding(4);
                            var img = DecodeImage(item.ImageBase64);
                            if (img != null) imgCell.Width(78).Height(56).Image(img).FitArea();
                            else imgCell.AlignCenter().Text("—").FontColor(Grey);
                            table.Cell().BorderBottom(0.5f).BorderColor("#d7e3ef").Padding(6).Column(c =>
                            {
                                c.Spacing(2);
                                c.Item().AlignCenter().Text(item.Name.Trim())
                                    .Bold().FontSize(11).FontColor(Navy);
                                if (!string.IsNullOrWhiteSpace(item.Model))
                                    c.Item().AlignCenter().Text(item.Model.Trim())
                                        .Bold().FontSize(10).FontColor(Navy);
                                foreach (var line in Lines(item.Specifications))
                                    c.Item().Row(r =>
                                    {
                                        r.ConstantItem(12).AlignCenter().Text("•")
                                            .FontColor(Blue).Bold();
                                        r.RelativeItem().Text(line).FontSize(9.5f);
                                    });
                            });
                            table.Cell().BorderBottom(0.5f).BorderColor("#d7e3ef").Padding(6)
                                .AlignCenter().Text(item.Quantity.ToString());
                            table.Cell().BorderBottom(0.5f).BorderColor("#d7e3ef").Padding(6)
                                .AlignCenter().Text(Money(item.UnitPrice)).Bold().FontSize(11);
                            table.Cell().BorderBottom(0.5f).BorderColor("#d7e3ef").Padding(6)
                                .AlignCenter().Text(Money(item.Quantity * item.UnitPrice))
                                .Bold().FontSize(11);
                        }
                    });

                    // Grand total
                    col.Item().Row(row =>
                    {
                        if (en) row.RelativeItem();
                        row.ConstantItem(240).Background(Navy).Padding(7).Row(r =>
                        {
                            r.RelativeItem().Text(S("الإجمالي", "Grand total"))
                                .Bold().FontColor(Colors.White);
                            r.AutoItem().Text($"{Money(grandTotal)} {S("دينار", "JOD")}")
                                .Bold().FontColor(Colors.White);
                        });
                    });

                    var notes = Lines(req.Notes);
                    if (notes.Count > 0)
                        col.Item().PaddingTop(4).Column(c =>
                        {
                            c.Spacing(4);
                            foreach (var note in notes)
                                c.Item().Row(r =>
                                {
                                    r.ConstantItem(14).AlignCenter().Text("•")
                                        .FontColor(Blue).Bold();
                                    r.RelativeItem().Text(note);
                                });
                        });

                    col.Item().PaddingTop(8).Column(close =>
                    {
                        close.Spacing(2);
                        close.Item().Text(S("مع خالص التحيات،", "With best regards,"));
                        close.Item().Text(S("مؤسسة الندرة للتكنولوجيا", "Nudra Technology"))
                            .Bold().FontColor(Navy);
                    });
                });
            });
        }).GeneratePdf();

        return (pdf, $"custom-quote-{(en ? "en" : "ar")}.pdf");
    }

    private static List<string> Lines(string? text) =>
        (text ?? "").Split('\n').Select(l => l.Trim().TrimStart('•', '-', ' '))
            .Where(l => l.Length > 0).ToList();

    private static byte[]? DecodeImage(string? base64)
    {
        if (string.IsNullOrWhiteSpace(base64)) return null;
        try
        {
            var raw = base64.Contains(',') ? base64[(base64.IndexOf(',') + 1)..] : base64;
            var bytes = Convert.FromBase64String(raw);
            return bytes.Length is > 0 and <= 5_000_000 ? bytes : null;
        }
        catch { return null; }
    }

    private sealed class Row(QuoteItem item, Product? product, byte[]? image)
    {
        public QuoteItem Item { get; } = item;
        public Product? Product { get; } = product;
        public byte[]? Image { get; set; } = image;
    }

    private static void Meta(ColumnDescriptor col, string label, string value,
        bool en, bool ltr = false) =>
        col.Item().Row(row =>
        {
            row.ConstantItem(92).Text($"{label}:").Bold().FontColor(Navy);
            if (ltr && !en) row.RelativeItem().ContentFromLeftToRight().AlignRight().Text(value);
            else row.RelativeItem().Text(value);
        });

    private static void TotalRow(ColumnDescriptor col, string label, decimal? amount,
        bool bold, string? textValue = null, string currency = "دينار") =>
        col.Item().PaddingVertical(3).Row(row =>
        {
            row.RelativeItem().Text(label).FontColor(Grey);
            var value = textValue ?? $"{Money(amount ?? 0)} {currency}";
            var t = row.AutoItem().Text(value).FontColor(Navy);
            if (bold) t.Bold();
        });

    private static string Money(decimal v) => v.ToString("#,##0.00");

    private static string SubText(Row r)
    {
        var parts = new List<string> { r.Item.SkuSnapshot };
        var desc = r.Product?.Description;
        if (!string.IsNullOrWhiteSpace(desc))
        {
            desc = Regex.Replace(desc, "<[^>]+>", " ");
            desc = Regex.Replace(desc, @"\s+", " ").Trim();
            if (desc.Length > 120) desc = desc[..120].TrimEnd() + "…";
            if (desc.Length > 0) parts.Add(desc);
        }
        else if (!string.IsNullOrWhiteSpace(r.Product?.DescriptionAr))
        {
            parts.Add(r.Product.DescriptionAr!.Trim());
        }
        return string.Join(" · ", parts);
    }

    private static async Task<byte[]?> TryDownloadAsync(string url)
    {
        try
        {
            using var resp = await Http.GetAsync(url);
            if (!resp.IsSuccessStatusCode) return null;
            if (resp.Content.Headers.ContentLength is > 2_000_000) return null;
            var bytes = await resp.Content.ReadAsByteArrayAsync();
            return bytes.Length is > 0 and <= 2_000_000 ? bytes : null;
        }
        catch { return null; }
    }

    private static byte[]? LoadAsset(string fileName)
    {
        var asm = Assembly.GetExecutingAssembly();
        var name = asm.GetManifestResourceNames()
            .FirstOrDefault(n => n.EndsWith(fileName, StringComparison.OrdinalIgnoreCase));
        if (name == null) return null;
        using var stream = asm.GetManifestResourceStream(name);
        if (stream == null) return null;
        using var ms = new MemoryStream();
        stream.CopyTo(ms);
        return ms.ToArray();
    }

    private static void RegisterFonts()
    {
        lock (FontLock)
        {
            if (_fontsRegistered) return;
            QuestPDF.Settings.License = LicenseType.Community;
            foreach (var file in new[] { "NotoSansArabic-Regular.ttf", "NotoSansArabic-Bold.ttf" })
            {
                var bytes = LoadAsset(file);
                if (bytes != null) FontManager.RegisterFont(new MemoryStream(bytes));
            }
            _fontsRegistered = true;
        }
    }
}

public record CustomQuoteItem(string Name, string? Model, string? Specifications,
    string? ImageBase64, int Quantity, decimal UnitPrice);

public record CustomQuoteRequest(string? Title, string? SectionHeading,
    string? ProposedTo, string? PreparedBy, string? Email, string? Phone,
    string? Date, List<CustomQuoteItem> Items, string? Notes);
