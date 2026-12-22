namespace Nudra.Domain;

/// <summary>
/// The single place pricing arithmetic lives (blueprint §3-S).
/// Price incl. tax is canonical; ex-tax = incl / (1 + tax%); discount 0–10% is
/// separate from tax; minimum price is a hard floor with no override.
/// All amounts JOD, 2 decimal places, MidpointRounding.AwayFromZero.
/// </summary>
public static class PriceCalculator
{
    public static decimal Round(decimal v) => Math.Round(v, 2, MidpointRounding.AwayFromZero);

    public static decimal ExTax(decimal incl, decimal taxRatePct)
        => taxRatePct == 0 ? Round(incl) : Round(incl / (1m + taxRatePct / 100m));

    public static decimal InclFromEx(decimal ex, decimal taxRatePct)
        => Round(ex * (1m + taxRatePct / 100m));

    public static decimal DiscountedIncl(decimal incl, decimal discountPct)
    {
        if (discountPct < 0 || discountPct > 10m)
            throw new ArgumentOutOfRangeException(nameof(discountPct), "Discount must be 0–10%.");
        return Round(incl * (1m - discountPct / 100m));
    }

    /// <summary>Lowest price sales may quote: the minimum if set, else discounted list price.</summary>
    public static decimal? LowestPrice(decimal? priceIncl, decimal discountPct, decimal? minPrice)
    {
        if (minPrice.HasValue) return Round(minPrice.Value);
        if (!priceIncl.HasValue) return null;
        return DiscountedIncl(priceIncl.Value, discountPct);
    }

    /// <summary>Server-side floor validation. Returns an error message, or null when valid.</summary>
    public static string? ValidateUnitPrice(decimal unitPriceIncl, decimal discountPct, decimal? minPrice, decimal? listPriceIncl = null)
    {
        if (unitPriceIncl < 0) return "Price cannot be negative.";
        if (discountPct < 0 || discountPct > 10m) return "Discount must be between 0 and 10%.";
        // Floor: the minimum price if set; otherwise the list price with the
        // maximum 10% discount applied (matches "Lowest price (no minimum set)").
        var floor = minPrice ?? (listPriceIncl.HasValue ? Round(listPriceIncl.Value * 0.90m) : (decimal?)null);
        if (floor.HasValue && Round(unitPriceIncl) < Round(floor.Value))
            return $"Price {Round(unitPriceIncl):0.00} JOD is below the lowest allowed price {Round(floor.Value):0.00} JOD.";
        return null;
    }

    public record ConfigTotals(decimal OneTime, decimal Monthly, decimal Yearly, bool PriceToConfirm);

    /// <summary>
    /// IoT/software configurator totals. Deployment price is an alternative base
    /// (localhost OR cloud — never added together). One-time / monthly / yearly
    /// are kept separate. Any selected option with no price at all makes the
    /// whole configuration "price to confirm" — never 0.00, never guessed.
    /// </summary>
    public static ConfigTotals ConfiguratorTotals(
        SoftwareDeploymentOption? deployment,
        IEnumerable<(SoftwareFeatureModule Module, int Units)> selected)
    {
        decimal one = 0, mon = 0, yr = 0;
        bool toConfirm = false;
        if (deployment != null)
        {
            if (deployment.OneTimePrice == null && deployment.MonthlyPrice == null && deployment.YearlyPrice == null)
                toConfirm = true;
            one += deployment.OneTimePrice ?? 0;
            mon += deployment.MonthlyPrice ?? 0;
            yr += deployment.YearlyPrice ?? 0;
            one += deployment.SetupFee ?? 0;
        }
        foreach (var (m, units) in selected)
        {
            if (m.PricingType == "included") continue;
            if (m.OneTimePrice == null && m.MonthlyPrice == null && m.YearlyPrice == null)
            { toConfirm = true; continue; }
            var n = m.PricingUnit == "flat" ? 1 : Math.Max(1, units);
            one += (m.OneTimePrice ?? 0) * n;
            mon += (m.MonthlyPrice ?? 0) * n;
            yr += (m.YearlyPrice ?? 0) * n;
        }
        return new ConfigTotals(Round(one), Round(mon), Round(yr), toConfirm);
    }
}
