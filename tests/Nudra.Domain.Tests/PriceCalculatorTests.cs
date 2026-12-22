using Nudra.Domain;
using Xunit;

namespace Nudra.Domain.Tests;

public class PriceCalculatorTests
{
    [Theory]
    [InlineData(6.00, 16, 5.17)]   // screenshot: Clear PP label 6.00 incl → 5.17 ex
    [InlineData(10.00, 16, 8.62)]  // owner example: 10 incl = 8.62 ex
    [InlineData(1.00, 16, 0.86)]
    [InlineData(7.00, 16, 6.03)]
    [InlineData(100.00, 0, 100.00)] // tax-exempt
    public void ExTax_MatchesOldAdmin(decimal incl, decimal tax, decimal expected)
        => Assert.Equal(expected, PriceCalculator.ExTax(incl, tax));

    [Fact]
    public void Discount_IsSeparateFromTax_AndCappedAt10()
    {
        Assert.Equal(90.00m, PriceCalculator.DiscountedIncl(100m, 10m));
        Assert.Throws<ArgumentOutOfRangeException>(() => PriceCalculator.DiscountedIncl(100m, 11m));
    }

    [Fact]
    public void LowestPrice_NoMinimumSet_IsDiscountedListPrice()
    {
        Assert.Equal(6.00m, PriceCalculator.LowestPrice(6.00m, 0m, null));
        Assert.Equal(5.00m, PriceCalculator.LowestPrice(6.00m, 0m, 5.00m));
        Assert.Null(PriceCalculator.LowestPrice(null, 0m, null));
    }

    [Fact]
    public void MinimumPrice_IsHardFloor()
    {
        Assert.NotNull(PriceCalculator.ValidateUnitPrice(4.99m, 0m, 5.00m));
        Assert.Null(PriceCalculator.ValidateUnitPrice(5.00m, 0m, 5.00m));
        Assert.Null(PriceCalculator.ValidateUnitPrice(1.00m, 0m, null));
        // No minimum set: floor is list price minus max 10% discount (6.00 -> 5.40).
        Assert.NotNull(PriceCalculator.ValidateUnitPrice(1.00m, 0m, null, 6.00m));
        Assert.Null(PriceCalculator.ValidateUnitPrice(5.40m, 10m, null, 6.00m));
    }

    [Fact]
    public void Configurator_DeploymentIsAlternativeBase_NotAdded()
    {
        var cloud = new SoftwareDeploymentOption { NameEn = "Cloud", MonthlyPrice = 50m, OneTimePrice = 200m };
        var accounting = new SoftwareFeatureModule { NameEn = "Accounting", PricingType = "optional", MonthlyPrice = 20m };
        var totals = PriceCalculator.ConfiguratorTotals(cloud, new[] { (accounting, 1) });
        Assert.Equal(200m, totals.OneTime);
        Assert.Equal(70m, totals.Monthly);
        Assert.Equal(0m, totals.Yearly);
        Assert.False(totals.PriceToConfirm);
    }

    [Fact]
    public void Configurator_PriceEmptyOption_IsPriceToConfirm_NeverZero()
    {
        var localhost = new SoftwareDeploymentOption { NameEn = "Localhost" }; // no prices entered
        var totals = PriceCalculator.ConfiguratorTotals(localhost, Array.Empty<(SoftwareFeatureModule, int)>());
        Assert.True(totals.PriceToConfirm);
    }

    [Fact]
    public void Configurator_PerUserModule_MultipliesByUnits_IncludedIsFree()
    {
        var dep = new SoftwareDeploymentOption { NameEn = "Cloud", YearlyPrice = 1000m };
        var perUser = new SoftwareFeatureModule { NameEn = "Extra user", PricingType = "optional", PricingUnit = "per_user", MonthlyPrice = 5m };
        var included = new SoftwareFeatureModule { NameEn = "Base", PricingType = "included", MonthlyPrice = 99m };
        var totals = PriceCalculator.ConfiguratorTotals(dep, new[] { (perUser, 4), (included, 1) });
        Assert.Equal(20m, totals.Monthly);
        Assert.Equal(1000m, totals.Yearly);
    }
}
