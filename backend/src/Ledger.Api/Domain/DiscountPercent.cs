namespace Ledger.Api.Domain;

public static class DiscountPercent
{
    /// <summary>0 to 100 inclusive, with at most 2 decimal places (15, 12.5 and 12.25 are fine; 12.345 is not).</summary>
    public static bool IsValid(decimal value) =>
        value is >= 0m and <= 100m && decimal.Round(value, 2) == value;
}
